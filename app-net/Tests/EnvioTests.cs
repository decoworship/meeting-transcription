using MeetingApp.Nucleo.Envio;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>Quem recebe, o assunto e o link <c>mailto:</c>.</summary>
public sealed class EnvioTests : IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("envio-testes").FullName;
    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private void Meta(string emails) => File.WriteAllText(Path.Combine(_pasta, "meta.json"),
        "{\"meeting\":{\"title\":\"Semanal\",\"attendees\":[\"Zeca\",\"Bruno Teles\",\"Carla Nunes\"]"
        + (emails.Length > 0 ? ",\"attendee_emails\":[" + emails + "]" : "") + "}}");

    [Fact]
    public void OsDestinatariosSaemSoDosEmailsSemODonoESemRepetir()
    {
        Meta("\"bruno@casa.com\",\"Carla@acme.com\",\"carla@acme.com\",\"DONO@casa.com\",\"sala 3\",\"a@b\"");

        Assert.Equal(["bruno@casa.com", "Carla@acme.com"], Destinatarios.DaReuniao(_pasta, "dono@casa.com"));
    }

    [Fact]
    public void SemEmailsNadaEDeduzidoDosNomes()
    {
        Meta("");
        Assert.Empty(Destinatarios.DaReuniao(_pasta, "dono@casa.com"));
        File.Delete(Path.Combine(_pasta, "meta.json"));
        Assert.Empty(Destinatarios.DaReuniao(_pasta, "dono@casa.com"));
    }

    [Theory]
    [InlineData("a@b.com", true)]
    [InlineData("a@b.com?bcc=x@y.com", false)]
    [InlineData("a@b.com\r\nBcc: x@y.com", false)]
    [InlineData("a b@c.com", false)]
    [InlineData("a@@b.com", false)]
    [InlineData("", false)]
    public void SoPassaOQueEUmEnderecoESoUm(string email, bool esperado) =>
        Assert.Equal(esperado, Destinatarios.Valido(email));

    [Fact]
    public void OAssuntoFicaNumaLinhaSo()
    {
        var dia = new DateTime(2026, 10, 21, 11, 30, 0);
        Assert.Equal("Ata — Semanal do Portal — 21/10/2026", LinkDeEmail.Assunto("ata", "Semanal do Portal", dia));
        Assert.Equal("Ata — Semanal Bcc: x@y.com — 21/10/2026", LinkDeEmail.Assunto("ata", "Semanal\r\nBcc: x@y.com", dia));
        Assert.Equal("Briefing — reunião — 21/10/2026", LinkDeEmail.Assunto("briefing", " ", dia));
    }

    [Fact]
    public void OLinkLevaDestinatariosEAssuntoEscapados()
    {
        var (link, fora) = LinkDeEmail.Mailto(["bruno@casa.com", "carla@acme.com"], "Ata — Semanal & Cia — 21/10/2026");

        Assert.Equal("mailto:bruno@casa.com,carla@acme.com?subject=Ata%20%E2%80%94%20Semanal%20%26%20Cia%20%E2%80%94%2021%2F10%2F2026", link);
        Assert.Empty(fora);
    }

    [Fact]
    public void OLinkQueNaoCabeDeixaDeForaOsUltimosEDizQuais()
    {
        var muitos = Enumerable.Range(0, 120).Select(i => $"pessoa{i:000}@empresa-cliente.com.br").ToList();
        var (link, fora) = LinkDeEmail.Mailto(muitos, "Ata");

        Assert.True(link.Length <= LinkDeEmail.Maximo);
        Assert.NotEmpty(fora);
        Assert.Equal("pessoa119@empresa-cliente.com.br", fora[^1]);
        Assert.Equal(120, fora.Count + link.Split(',').Length);
    }
}
