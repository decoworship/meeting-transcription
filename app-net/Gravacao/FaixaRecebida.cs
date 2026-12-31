using System.Collections.Concurrent;

namespace MeetingRecorder.Core;

/// <summary>
/// Uma faixa cujo áudio chega de fora do processo, em blocos mono.
/// </summary>
/// <remarks>
/// <para>
/// É a <c>WasapiTrackCapture</c> sem o WASAPI. No Mac quem fala com o
/// microfone e com o ScreenCaptureKit é a casca em Swift — é ela que tem a
/// permissão do sistema —, e os blocos chegam aqui por um pipe. A aritmética é a
/// mesma e na mesma ordem: estatísticas, <see cref="StreamingResampler"/>,
/// <see cref="DriftAnchor"/> contra o relógio de parede, e silêncio quando nada
/// chega. Está copiada, e não extraída, porque a captura do Windows é código
/// que não se reabre (CLAUDE.md).
/// </para>
/// <para>
/// <b>O que ela tem de próprio é o atraso do pipe.</b> Com o Mac ocupado, os
/// blocos param e chegam depois todos juntos. Lido como falta de áudio, isso
/// punha silêncio no meio da palavra e descartava a fala que vinha em seguida:
/// 78 buracos em 30 s de conversa, medidos na máquina virtual do GitHub com a
/// legenda ligada. Um bloco pode chegar tarde, mas nunca cedo; então o que diz
/// onde a faixa está é o <b>menor</b> atraso do último segundo, e só falta áudio
/// quando nenhum bloco dele chegou em dia.
/// </para>
/// <para>
/// <b>Uma thread por faixa.</b> Quem entrega o bloco é a thread que lê o pipe, e
/// é por ela que passam também os cliques da janela: um disco lento não pode
/// segurá-la.
/// </para>
/// </remarks>
public sealed class FaixaRecebida : IDisposable
{
    private readonly BlockingCollection<(float[] Mono, long Chegada)> _fila = [];
    private readonly CrashSafeWavWriter _writer;
    private readonly DriftAnchor _ancora = new();
    private readonly StreamingResampler _resampler;
    private readonly TrackStats _stats;
    private readonly Queue<(long Chegada, long Atraso)> _atrasos = [];
    private Thread? _thread;
    private PacketTimeline? _linha;
    private long _origem;
    private bool _parada;

    public FaixaRecebida(string caminhoWav, string nome, string nomeDispositivo, int taxa = 48_000)
    {
        _stats = new TrackStats { Nome = nome };
        _writer = new CrashSafeWavWriter(caminhoWav);
        _resampler = new StreamingResampler(taxa);
        NomeDispositivo = nomeDispositivo;
        TaxaNativa = taxa;
    }

    public string NomeDispositivo { get; }
    public int TaxaNativa { get; }
    public TrackStats Stats => _stats;

    /// <summary>Mudo escreve silêncio, não interrompe a escrita.</summary>
    public volatile bool Mudo;
    public volatile bool Desconectado;
    public volatile bool FalhaDeEscrita;
    public volatile float Nivel;
    public string? MotivoDaFalha { get; private set; }

    /// <summary>Agora, em unidades de 100 ns, na escala da linha do tempo.</summary>
    public static long QpcAgora() =>
        (long)(System.Diagnostics.Stopwatch.GetTimestamp()
               * (double)PacketTimeline.QpcPorSegundo / System.Diagnostics.Stopwatch.Frequency);

    /// <param name="origem">A mesma para as duas faixas: é o que as alinha.</param>
    public void Iniciar(long origem)
    {
        _origem = origem;
        _linha = new PacketTimeline(origem);
        _thread = new Thread(Laco) { IsBackground = true, Name = $"faixa-{_stats.Nome}" };
        _thread.Start();
    }

    /// <summary>Um bloco mono, na <see cref="TaxaNativa"/>. Não bloqueia.</summary>
    /// <param name="chegada">Quando ele chegou. Sem ela, agora.</param>
    public void Receber(float[] mono, long? chegada = null)
    {
        if (mono.Length == 0) return;
        try { _fila.Add((mono, chegada ?? QpcAgora())); }
        catch (InvalidOperationException) { /* chegou depois de parar */ }
    }

    /// <summary>
    /// A captura desta faixa morreu. A outra continua, e esta segue sendo
    /// preenchida com silêncio para as duas terminarem do mesmo tamanho. Se o
    /// áudio voltar a chegar (o fone foi religado), ela deixa de estar caída.
    /// </summary>
    public void Desconectar(string motivo)
    {
        MotivoDaFalha = motivo;
        // Pela fila, como um bloco vazio: o áudio que chegou antes da queda ainda
        // pode estar nela, e não pode passar por áudio que voltou.
        try { _fila.Add(([], QpcAgora())); }
        catch (InvalidOperationException) { /* caiu depois de parar */ }
    }

    private void Marcar(bool caida)
    {
        _stats.Desconectado = Desconectado = caida;
        if (caida) Nivel = 0f;
    }

    private void Laco()
    {
        while (!_fila.IsCompleted)
        {
            if (!_fila.TryTake(out var bloco, 10)) PreencherOcioso();
            else if (bloco.Mono.Length == 0) Marcar(caida: true);
            else Processar(bloco.Mono, bloco.Chegada);
        }
    }

    private void Processar(float[] mono, long chegada)
    {
        if (Desconectado) Marcar(caida: false);

        int alvo = (int)Math.Round(mono.Length * (double)CrashSafeWavWriter.TaxaAlvo / TaxaNativa);
        // O carimbo do pacote é a chegada: serve à linha do tempo só para saber
        // que a faixa está viva. Quem corrige o tempo é a âncora, abaixo.
        _linha!.Chegou(chegada, alvo, AnomaliaPacote.Nenhuma, QpcAgora());

        if (Mudo) mono = new float[mono.Length];
        AtualizarEstatisticas(mono);

        var reamostrado = _resampler.Processar(mono);
        if (reamostrado.Length == 0) return;

        // O atraso é contra o que chegou, sem o que a âncora já pôs ou tirou.
        long recebido = _stats.AmostrasEscritas - _ancora.AmostrasLiquidas + reamostrado.Length;
        _atrasos.Enqueue((chegada, PacketTimeline.QpcParaAmostrasEstatico(chegada - _origem) - recebido));
        while (chegada - _atrasos.Peek().Chegada >= PacketTimeline.OciosoMinimo) _atrasos.Dequeue();

        long esperado = recebido + _atrasos.Min(a => a.Atraso);
        long correcao = _ancora.Calcular(esperado, _stats.AmostrasEscritas, reamostrado.Length);
        // Sem outro bloco no último segundo, o que falta é de antes deste: na
        // partida, e quando a captura volta.
        float[] final = correcao == 0 ? reamostrado
            : correcao > 0 && _atrasos.Count == 1 ? [.. new float[correcao], .. reamostrado]
            : DriftAnchor.Aplicar(reamostrado, correcao);

        if (!Escrever(final)) return;
        _stats.AmostrasEscritas += final.Length;
        _stats.CorrecoesDeriva = _ancora.Correcoes;
        _stats.DerivaLiquidaAmostras = _ancora.AmostrasLiquidas;
    }

    private void PreencherOcioso()
    {
        int silencio = _linha!.SilencioAte(QpcAgora());
        if (silencio <= 0) return;

        Nivel = 0f;
        // Pelo filtro, e não direto no arquivo: ele retém os últimos ~10 ms de
        // áudio, que assim saem onde o som parou, e não no fim da gravação.
        var bloco = _resampler.Processar(new float[(int)((long)silencio * TaxaNativa / CrashSafeWavWriter.TaxaAlvo)]);
        if (!Escrever(bloco)) return;
        double s = silencio / (double)CrashSafeWavWriter.TaxaAlvo;
        _stats.AmostrasEscritas += bloco.Length;
        _stats.TotalSilencioS += s;
        _stats.SilencioAtualS += s;
        _stats.MaiorSilencioS = Math.Max(_stats.MaiorSilencioS, _stats.SilencioAtualS);
    }

    private bool Escrever(float[] amostras)
    {
        if (FalhaDeEscrita) return false;
        try
        {
            _writer.Escrever(amostras);
            return true;
        }
        catch (IOException e)
        {
            FalhaDeEscrita = true;
            MotivoDaFalha = $"falha ao escrever: {e.Message}";
            return false;
        }
    }

    private void AtualizarEstatisticas(float[] mono)
    {
        double bloco = mono.Length / (double)TaxaNativa;
        if (Mudo) { _stats.MudoS += bloco; Nivel = 0f; return; }

        double soma = 0;
        foreach (float f in mono) soma += f * f;
        double rms = Math.Sqrt(soma / mono.Length);
        _stats.PicoRms = Math.Max(_stats.PicoRms, rms);
        Nivel = (float)rms;

        if (rms >= 1e-4)
        {
            _stats.JaOuviu = true;
            _stats.SilencioAtualS = 0;
            return;
        }
        _stats.TotalSilencioS += bloco;
        _stats.SilencioAtualS += bloco;
        _stats.MaiorSilencioS = Math.Max(_stats.MaiorSilencioS, _stats.SilencioAtualS);
    }

    public void Parar()
    {
        if (_parada) return;
        _parada = true;
        _fila.CompleteAdding();
        // Sem prazo: o que ainda está na fila é o fim da reunião, e fechar o
        // arquivo com a thread escrevendo nele derruba o núcleo.
        _thread?.Join();

        // A cauda retida no filtro é áudio real: sem drenar, corta a última palavra.
        var cauda = _resampler.Drenar();
        if (cauda.Length > 0 && Escrever(cauda)) _stats.AmostrasEscritas += cauda.Length;
        _writer.Dispose();
    }

    public void Dispose() => Parar();
}
