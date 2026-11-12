using MeetingApp.Nucleo;
using MeetingRecorder.Core;
using Xunit;

namespace MeetingRecorder.Tests;

public sealed class ConfiguracoesTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(),
        "cfg-" + Guid.NewGuid().ToString("N")[..8]);

    public ConfiguracoesTests() => Directory.CreateDirectory(_dir);
    public void Dispose() => Directory.Delete(_dir, recursive: true);
    private string Caminho => Path.Combine(_dir, "settings.json");

    [Fact]
    public void LeOFormatoDoGravadorPython()
    {
        // Os dois coexistem durante a Fase 1: quem trocar de um para o outro não
        // pode ter que reconfigurar nada.
        File.WriteAllText(Caminho, """
            {
              "mic_index": null,
              "loopback_index": 3,
              "output_dir": "D:\\gravacoes",
              "start_muted": true,
              "use_calendar": false
            }
            """);

        var c = Configuracoes.Carregar(Caminho);
        Assert.Null(c.MicIndex);
        Assert.Equal(3, c.LoopbackIndex);
        Assert.Equal(@"D:\gravacoes", c.OutputDir);
        Assert.True(c.StartMuted);
        Assert.False(c.UseCalendar);
        // Chave que o Python não conhece: assume o padrão em vez de falhar.
        Assert.True(c.Notifications);
    }

    [Fact]
    public void ArquivoIlegivelCaiNosPadroesEmVezDeFalhar()
    {
        // settings.json corrompido não pode impedir uma gravação.
        File.WriteAllText(Caminho, "{ isto não é json");
        var c = Configuracoes.Carregar(Caminho);
        Assert.True(c.UseCalendar);
        Assert.True(c.Notifications);
    }

    [Fact]
    public void ArquivoInexistenteCaiNosPadroes()
    {
        var c = Configuracoes.Carregar(Path.Combine(_dir, "nao-existe.json"));
        Assert.True(c.Notifications);
        Assert.False(c.StartMuted);
    }

    [Fact]
    public void SalvaEReleSemPerder()
    {
        var c = new Configuracoes
        {
            MicIndex = 1, LoopbackIndex = 2, OutputDir = @"C:\x",
            StartMuted = true, UseCalendar = false, Notifications = false,
        };
        c.Salvar(Caminho);

        var lida = Configuracoes.Carregar(Caminho);
        Assert.Equal(1, lida.MicIndex);
        Assert.Equal(2, lida.LoopbackIndex);
        Assert.Equal(@"C:\x", lida.OutputDir);
        Assert.True(lida.StartMuted);
        Assert.False(lida.UseCalendar);
        Assert.False(lida.Notifications);
    }

    [Fact]
    public void IdsDeDispositivoNaoSobrescrevemOsIndicesDoPython()
    {
        // mic_index é índice do PyAudio; mic_id é identificador WASAPI. Escrever
        // um no outro faria o gravador Python capturar o dispositivo errado
        // enquanto os dois coexistem.
        File.WriteAllText(Caminho, """
            { "mic_index": 7, "loopback_index": 3 }
            """);

        var c = Configuracoes.Carregar(Caminho);
        c.MicId = "{0.0.1.00000000}.{abc}";
        c.Salvar(Caminho);

        var relida = Configuracoes.Carregar(Caminho);
        Assert.Equal(7, relida.MicIndex);
        Assert.Equal(3, relida.LoopbackIndex);
        Assert.Equal("{0.0.1.00000000}.{abc}", relida.MicId);
    }

    [Fact]
    public void ATelaNasceSemGravarEOMonitorEscolhidoVolta()
    {
        // Vídeo é opcional: quem nunca escolheu um monitor não grava a tela.
        Assert.Null(Configuracoes.Carregar(Path.Combine(_dir, "nao-existe.json")).MonitorDaTela);

        new Configuracoes { MonitorDaTela = @"\\.\DISPLAY2" }.Salvar(Caminho);
        Assert.Equal(@"\\.\DISPLAY2", Configuracoes.Carregar(Caminho).MonitorDaTela);
        Assert.Contains("\"screen_monitor\"", File.ReadAllText(Caminho));
    }

    [Fact]
    public void NaoDeixaArquivoTemporarioParaTras()
    {
        new Configuracoes().Salvar(Caminho);
        Assert.False(File.Exists(Caminho + ".tmp"));
    }

    [Theory]
    [InlineData("Casa Analytics", "casa.com.br", "Casa Analytics")]
    [InlineData("  ", "casa.com.br", "Casa")]
    [InlineData("", "", "")]
    public void ONomeDaCasaVemDoCampoOuDoPrimeiroDominio(string nome, string dominio, string esperado)
    {
        var cfg = new ConfiguracoesDoApp { NomeDaEmpresa = nome, DominiosDaCasa = dominio.Length > 0 ? [dominio] : [] };
        Assert.Equal(esperado, cfg.NomeDaCasa());
    }
}
