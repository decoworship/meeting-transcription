using System.Formats.Tar;
using System.IO.Compression;
using System.Text.RegularExpressions;
using MeetingApp.Nucleo;
using MeetingApp.Nucleo.Atas;
using MeetingApp.Sidecar;
using MeetingRecorder.Core;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>O que a versão de macOS acrescentou e dá para provar sem um Mac.</summary>
public class MacTests : IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("mac").FullName;
    public void Dispose() => Directory.Delete(_pasta, true);

    private static string Raiz()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(d!.FullName, "versao.json"))) d = d.Parent;
        return d.FullName;
    }

    [Fact]
    public void OMacEmbuteOsMesmosRecursosDaInterface()
    {
        // Um recurso a menos no csproj do Mac é uma fonte ou um CSS que só some
        // na tela dele, sem erro nenhum.
        string app = File.ReadAllText(Path.Combine(Raiz(), "app-net/App/MeetingApp.App.csproj"));
        string mac = File.ReadAllText(Path.Combine(Raiz(), "app-net/AppMac/MeetingApp.Mac.csproj"));
        static List<string> Nomes(string s) =>
            [.. Regex.Matches(s, "LogicalName=\"(MeetingApp\\.web\\.[^\"]+)\"").Select(m => m.Groups[1].Value).Order()];

        Assert.NotEmpty(Nomes(app));
        Assert.Equal(Nomes(app), Nomes(mac));
    }

    [Fact]
    public void MetalContaComoPlacaECpuNao()
    {
        Assert.True(new DispositivoDoMotor(false, "Apple M1", null, null, "metal").Acelerado);
        Assert.True(new DispositivoDoMotor(true, "RTX", "12.4", null).Acelerado);
        Assert.False(new DispositivoDoMotor(false, null, null, "sem GPU").Acelerado);
    }

    [Theory]
    [InlineData("ggml_metal_library_compile_all: compiled 'mul_mv' library in 0.166 sec", true)]
    [InlineData("ggml_metal_library_compile_pipeline: compiling pipeline: base = 'x', name = 'x'", true)]
    [InlineData("ggml_metal_library_compile_pipeline: loaded kernel_x  0x1 | th_max = 1", true)]
    [InlineData("ggml_metal_library_compile_pipeline: failed to compile pipeline: base = 'x'", false)]
    [InlineData("ggml_metal_library_compile_all: loaded 34 libraries from embedded data in 20.955 sec", false)]
    [InlineData("parakeet: using metal backend: MTL0", false)]
    public void ORegistroPulaOsShadersENaoAsFalhas(string linha, bool ruido) =>
        Assert.Equal(ruido, MotorSidecar.EhRuido(linha));

    [Fact]
    public async Task OPacoteDeAtaDoMacPerdeAPastaDeCimaEGuardaOsLinks()
    {
        string tar = Tar(
            new PaxTarEntry(TarEntryType.Directory, "llama-x/"),
            Arquivo("llama-x/libllama.0.1.0.dylib", "lib"),
            new PaxTarEntry(TarEntryType.SymbolicLink, "llama-x/libllama.0.dylib") { LinkName = "libllama.0.1.0.dylib" });
        string destino = Path.Combine(_pasta, "bin");

        // Duas vezes: baixar de novo por cima não pode tropeçar nos links.
        for (int i = 0; i < 2; i++)
            await PacoteDoMotorDeAta.ExtrairTarAsync(tar, destino, default);

        Assert.Equal("lib", File.ReadAllText(Path.Combine(destino, "libllama.0.dylib")));
        Assert.Equal("libllama.0.1.0.dylib", new FileInfo(Path.Combine(destino, "libllama.0.dylib")).LinkTarget);
    }

    [Fact]
    public async Task OPacoteDeAtaNaoEscreveForaDoDestino()
    {
        string destino = Path.Combine(_pasta, "bin");
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            PacoteDoMotorDeAta.ExtrairTarAsync(Tar(Arquivo("llama-x/../../fora", "x")), destino, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            PacoteDoMotorDeAta.ExtrairTarAsync(
                Tar(new PaxTarEntry(TarEntryType.SymbolicLink, "llama-x/l") { LinkName = "/etc/passwd" }), destino, default));
        Assert.False(File.Exists(Path.Combine(_pasta, "fora")));
    }

    private static PaxTarEntry Arquivo(string nome, string texto) =>
        new(TarEntryType.RegularFile, nome) { DataStream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(texto)) };

    private string Tar(params TarEntry[] entradas)
    {
        string caminho = Path.Combine(_pasta, Guid.NewGuid() + ".tar.gz");
        using var gz = new GZipStream(File.Create(caminho), CompressionMode.Compress);
        using var tar = new TarWriter(gz);
        foreach (var e in entradas) tar.WriteEntry(e);
        return caminho;
    }

    [Fact]
    public void AFaixaQueCaiuVoltaQuandoOAudioVolta()
    {
        FaixaRecebida Rodar(string nome, Action<FaixaRecebida> f)
        {
            var faixa = new FaixaRecebida(Path.Combine(_pasta, nome), "mic", "Fone");
            faixa.Iniciar(FaixaRecebida.QpcAgora());
            f(faixa);
            faixa.Parar();
            faixa.Desconectar("depois de parar");   // ignorado, sem exceção
            return faixa;
        }
        var bloco = new float[480];

        // O bloco de antes da queda pode ainda estar na fila: não é volta.
        var caiu = Rodar("a.wav", f => { f.Receber(bloco); f.Desconectar("o fone saiu"); });
        Assert.True(caiu.Desconectado && caiu.Stats.Desconectado);

        var voltou = Rodar("b.wav", f => { f.Desconectar("o fone saiu"); f.Receber(bloco); });
        Assert.False(voltou.Desconectado || voltou.Stats.Desconectado);
    }

    /// <summary>
    /// Um tom gravado em blocos de 20 ms, com a hora de chegada de cada um dita
    /// pelo teste. <paramref name="chega"/> recebe o fim do bloco, em ms, e
    /// devolve quando ele chegou; negativo é bloco que nunca veio.
    /// </summary>
    private (FaixaRecebida Faixa, short[] Pcm) GravarTom(int blocos, Func<int, double> chega)
    {
        string wav = Path.Combine(_pasta, Guid.NewGuid() + ".wav");
        var f = new FaixaRecebida(wav, "mic", "Microfone");
        long origem = FaixaRecebida.QpcAgora();
        f.Iniciar(origem);
        for (int i = 0; i < blocos; i++)
        {
            double ms = chega((i + 1) * 20);
            var tom = Enumerable.Range(i * 960, 960).Select(n => 0.5f * MathF.Sin(2 * MathF.PI * 440 * (n % 48_000) / 48_000f));
            if (ms >= 0) f.Receber([.. tom], origem + (long)(ms * 10_000));
        }
        f.Parar();
        return (f, System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(File.ReadAllBytes(wav).AsSpan(44)).ToArray());
    }

    [Fact]
    public void BlocoAtrasadoNaoCortaAFala()
    {
        // Com o Mac ocupado, o que para é a entrega, e não o som: ele vem todo
        // junto logo depois. Tomar isso por falta de áudio punha silêncio no
        // meio da palavra e jogava fora a fala que chegava em seguida.
        var pontual = GravarTom(500, ms => ms);
        var ocupado = GravarTom(500, ms => ms % 1000 is > 100 and < 900 ? ms - ms % 1000 + 900 : ms);

        Assert.Equal(0, ocupado.Faixa.Stats.CorrecoesDeriva);
        Assert.Equal(pontual.Pcm, ocupado.Pcm);
    }

    [Theory]
    [InlineData(600)]
    [InlineData(1500)]
    public void AudioQueFaltouViraSilencio(int buraco)
    {
        // A captura parou de verdade (o fone foi trocado): o que veio depois
        // tem de voltar ao lugar, ou as duas faixas se desencontram.
        var (f, pcm) = GravarTom(500, ms => ms > 4000 && ms <= 4000 + buraco ? -1 : ms);

        Assert.Equal(1, f.Stats.CorrecoesDeriva);
        Assert.InRange(pcm.Length / 16.0, 9_950, 10_050);
        Assert.InRange(f.Stats.DerivaLiquidaAmostras / 16.0, buraco - 50, buraco + 50);
    }

    [Theory]
    [InlineData(1.01)]   // o relógio da placa atrasa
    [InlineData(0.99)]   // e adianta
    public void ADerivaDaPlacaContinuaCorrigida(double ritmo)
    {
        var (f, pcm) = GravarTom(1000, ms => ms * ritmo + (ms % 200 == 0 ? 0 : 70));

        Assert.InRange(pcm.Length / 16.0, 20_000 * ritmo - 60, 20_000 * ritmo + 60);
        Assert.InRange(f.Stats.CorrecoesDeriva, 3, 12);
    }

    [Fact]
    public void AFaixaComecaComOSilencioDaPartidaENaoComUmPedacoDeSom()
    {
        var (f, pcm) = GravarTom(100, ms => ms + 300);

        Assert.Equal(1, f.Stats.CorrecoesDeriva);
        Assert.InRange(Array.FindIndex(pcm, a => a != 0) / 16.0, 280, 310);
    }

    [Fact]
    public void PararEsperaAFilaInteira()
    {
        // Com o Mac ocupado, ainda há áudio na fila quando a pessoa para. Fechar
        // o arquivo por prazo perdia esse fim e derrubava o núcleo, com a thread
        // da faixa escrevendo num arquivo fechado.
        const int minutos = 10;
        var f = new FaixaRecebida(Path.Combine(_pasta, "mic.wav"), "mic", "Microfone") { Mudo = true };
        f.Iniciar(FaixaRecebida.QpcAgora());
        var segundo = new float[48_000];
        for (int i = 0; i < minutos * 60; i++) f.Receber(segundo);
        f.Parar();

        Assert.Equal(minutos * 60, f.Stats.MudoS);
    }

    [Fact]
    public void AFaixaRecebidaMutadaEscreveSilencioENaoPara()
    {
        string wav = Path.Combine(_pasta, "mic.wav");
        var f = new FaixaRecebida(wav, "mic", "Microfone") { Mudo = true };
        var relogio = System.Diagnostics.Stopwatch.StartNew();
        f.Iniciar(FaixaRecebida.QpcAgora());
        var tom = new float[480];
        Array.Fill(tom, 0.3f);
        for (int i = 0; i < 50; i++) { f.Receber(tom); Thread.Sleep(10); }
        f.Parar();
        double decorrido = relogio.Elapsed.TotalSeconds;
        f.Receber(tom);   // atrasado, depois de parar: ignorado, sem exceção

        byte[] dados = File.ReadAllBytes(wav)[44..];
        // Contra o relógio, e não contra um número: com a máquina ocupada as
        // pausas de 10 ms demoram mais, e a faixa acompanha.
        Assert.InRange(dados.Length / 32000.0, 0.35, decorrido + 0.05);
        Assert.All(dados, b => Assert.Equal(0, b));
        Assert.True(f.Stats.MudoS > 0.3);
    }
}
