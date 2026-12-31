using MeetingRecorder.Capture;
using MeetingRecorder.Core;
using NAudio.CoreAudioApi;

namespace MeetingApp.App.Bandeja;

/// <summary>
/// A metade do gravador que só existe no Windows: WASAPI, o vídeo da tela e a
/// janela da reunião.
/// </summary>
/// <remarks>
/// Separada em 30/12/2026, quando o app ganhou a versão para macOS. O que está
/// em <c>Gravador.cs</c> compila nos dois; a metade do Mac é
/// <c>AppMac/Gravador.Mac.cs</c>, com os mesmos nomes.
/// </remarks>
internal sealed partial class Gravador
{
    /// <summary>Abre as duas faixas em <paramref name="pasta"/>, sem iniciar.</summary>
    private void AbrirFaixas(string pasta)
    {
        var enumerador = new MMDeviceEnumerator();
        var alto = Escolhido(enumerador, DataFlow.Render, Cfg.LoopbackId, Role.Multimedia);
        var micDev = Escolhido(enumerador, DataFlow.Capture, Cfg.MicId, Role.Communications);

        _capturas.Add(new WasapiTrackCapture(alto, true,
            Path.Combine(pasta, "system.wav"), "system"));
        _capturas.Add(new WasapiTrackCapture(micDev, false,
            Path.Combine(pasta, "mic.wav"), "mic"));
    }

    /// <summary>
    /// O dispositivo salvo nas configurações, ou o padrão do Windows.
    /// </summary>
    /// <remarks>
    /// Cair no padrão quando o dispositivo salvo sumiu é deliberado: fixar um
    /// headset específico e ele estar desconectado não pode impedir a gravação —
    /// gravar pelo alto-falante do notebook é muito melhor que não gravar.
    /// </remarks>
    private static MMDevice Escolhido(MMDeviceEnumerator e, DataFlow fluxo,
                                      string? id, Role papel)
    {
        if (id is not null)
        {
            try
            {
                var d = e.GetDevice(id);
                if (d.State == DeviceState.Active) return d;
            }
            catch { /* sumiu; cai no padrão */ }
        }
        return e.GetDefaultAudioEndpoint(fluxo, papel);
    }

    private static string AvisoDeQueda(FaixaCapturada c) => $"Dispositivo de '{c.Stats.Nome}' desconectado.";

    private bool QuerAExtensao =>
        Cfg.SincronizarMuteNoNavegador || Estado.Gravando
        || Cfg.MonitorDaTela is JanelaDaReuniao.Fonte or FonteAutomatica.Fonte;

    private GravadorDeTela? _tela;

    /// <summary>A tela está sendo gravada em vídeo agora.</summary>
    public bool GravandoTela => _tela is not null;

    /// <summary>
    /// A janela da reunião de onde o print sai, ou nulo — o monitor em foco.
    /// </summary>
    /// <remarks>
    /// Com o vídeo de uma fonte de reunião ligado, é a janela que ele grava
    /// (<c>_tela.Alvo</c> tem precedência: é a mesma decisão). Sem ele, ou com o
    /// vídeo num monitor fixo — que não procura reunião nenhuma —, procura agora
    /// no navegador e no Zoom, pelas mesmas regras do vídeo; com as duas abertas
    /// decide <see cref="FonteAutomatica.EscolherParaOPrint"/>. Gravando, com ou
    /// sem vídeo, o print procura a reunião (desenho da revisão, §5.3).
    /// </remarks>
    public AlvoDoPrint? AcharAlvoDoPrint()
    {
        // Com vídeo da reunião, o print é a mesma decisão dele.
        if (_tela is { DaReuniao: true } tela) return tela.Alvo;
        if (!Estado.Gravando) return null;
        try
        {
            // Sem vídeo da reunião ninguém olha a janela a cada quadro: procura
            // agora, uma vez.
            // Chamado da thread da UI, a mesma que escreve _abaDaReuniao.
            var aba = _abaDaReuniao;
            IntPtr hwnd = IntPtr.Zero;
            bool abaPronta = false;   // achada e sem aviso: dá para copiar agora
            if (aba is not null && JanelaDaBusca.DoNavegador(aba.Titulo) is { } j)
            {
                hwnd = j.Hwnd;
                abaPronta = JanelaDaReuniao.Aviso(JanelaDaReuniao.Decidir(
                    aba, true, Nativo.Win32.IsIconic(hwnd), Nativo.JanelasDoNavegador.Titulo(hwnd))) is null;
            }

            var (situacao, zoomHwnd) = JanelaDaBusca.DoZoom();
            bool zoomPronto = zoomHwnd != IntPtr.Zero && ReuniaoDoZoom.Aviso(situacao) is null;

            // A regra vê o que está ABERTO, com ou sem aviso, como o vídeo faz: uma
            // reunião fora da frente ou minimizada continua sendo uma reunião, e se
            // ela some da conta a agenda deixa de desempatar e o print sai da outra.
            // O aviso só vale depois de escolher: na dúvida, o monitor.
            var escolha = FonteAutomatica.EscolherParaOPrint(
                aba is not null ? aba.App ?? "meet" : null,
                situacao != SituacaoDoZoom.Esperando,
                Evento?.Plataforma,
                JanelaDaBusca.QualEstaNaFrente(hwnd, zoomHwnd));
            AlvoDoPrint? alvo = escolha switch
            {
                EscolhaAutomatica.Navegador when abaPronta => new AlvoDoPrint(hwnd, false),
                EscolhaAutomatica.Zoom when zoomPronto
                    => new AlvoDoPrint(zoomHwnd, DaTela: situacao != SituacaoDoZoom.Reuniao),
                _ => null,
            };
            MeetingApp.Nucleo.Registro.Escrever("tela", alvo is null ? "print: o monitor em foco"
                : escolha == EscolhaAutomatica.Zoom ? "print: a reunião do Zoom" : "print: a reunião do navegador");
            return alvo;
        }
        catch (Exception e)
        {
            MeetingApp.Nucleo.Registro.Escrever("tela", $"print: não achou a reunião ({e.Message}); o monitor em foco");
            return null;
        }
    }

    /// <summary>
    /// O vídeo da tela, na mesma origem das faixas. Nunca impede o áudio.
    /// </summary>
    /// <remarks>
    /// Depois das faixas, e não antes: abrir o codificador leva uns dois
    /// segundos, e eles não podem atrasar o primeiro pacote de áudio. O vídeo
    /// começa um pouco depois, e o <c>tela.json</c> diz quanto.
    /// </remarks>
    private void IniciarTela(long origem)
    {
        if (Cfg.MonitorDaTela is not { Length: > 0 } id || PastaAtual is null) return;
        try
        {
            FonteDaTela fonte;
            if (id == JanelaDaReuniao.Fonte)
            {
                var (l, a) = TamanhoDoQuadro();
                fonte = new FonteDaJanelaDaReuniao(() => _abaDaReuniao, l, a);
            }
            else if (id == FonteAutomatica.Fonte)
            {
                var (l, a) = TamanhoDoQuadro();
                fonte = new FonteDaReuniaoAberta(() => _abaDaReuniao, () => Evento?.Plataforma, l, a);
            }
            else if (id == ReuniaoDoZoom.Fonte)
            {
                var (l, a) = TamanhoDoQuadro();
                fonte = new FonteDoZoom(l, a);
            }
            else if (Nativo.Monitores.Achar(id) is { } monitor)
            {
                fonte = new FonteDoMonitor(monitor);
            }
            else
            {
                Avisar("A tela escolhida para gravar não está ligada; gravando só o áudio.",
                       Win32Aviso.Atencao, sempre: true);
                return;
            }
            _tela = new GravadorDeTela(fonte, PastaAtual, origem);
            _tela.Iniciar();
        }
        catch (Exception e)
        {
            _tela = null;
            MeetingApp.Nucleo.Registro.Escrever("tela", $"não foi possível começar: {e.Message}");
        }
    }

    /// <summary>
    /// O quadro das fontes de janela: o tamanho do monitor principal, até 1920
    /// de largura. A janela muda de tamanho durante a reunião, e o vídeo não pode.
    /// </summary>
    private static (int Largura, int Altura) TamanhoDoQuadro()
    {
        var principal = Nativo.Monitores.Listar().FirstOrDefault();
        int l = principal?.Largura ?? 1920, a = principal?.Altura ?? 1080;
        return l > 1920 ? (1920, (int)Math.Round(a * 1920.0 / l)) : (l, a);
    }

    private void PararTela()
    {
        if (_tela is not { } tela) return;
        _tela = null;
        try
        {
            tela.Dispose();
            if (tela.Falha is not null)
                Avisar($"O vídeo da tela parou antes da gravação: {tela.Falha}", Win32Aviso.Atencao, sempre: true);
        }
        catch (Exception e)
        {
            MeetingApp.Nucleo.Registro.Escrever("tela", $"não foi possível fechar: {e.Message}");
        }
    }
}

/// <summary>Os tipos de balão, para o Gravador não depender do Win32.</summary>
internal static class Win32Aviso
{
    public const uint Info = Nativo.Win32.NIIF_INFO;
    public const uint Atencao = Nativo.Win32.NIIF_WARNING;
    public const uint Erro = Nativo.Win32.NIIF_ERROR;
}
