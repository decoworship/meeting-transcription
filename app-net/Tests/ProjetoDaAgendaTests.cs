using System.Text.Json.Nodes;
using MeetingApp.Nucleo;
using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>De um evento da agenda ao projeto e à série dele — pela série, e depois pelo título.</summary>
public sealed class ProjetoDaAgendaTests : IDisposable
{
    private readonly string _raiz = Directory.CreateTempSubdirectory("serie-projeto").FullName;
    public void Dispose() => Directory.Delete(_raiz, recursive: true);

    private void Reuniao(string id, string titulo, string? cliente, string? projeto, string? evento = null, string? tipo = null)
    {
        string pasta = Path.Combine(_raiz, id);
        Directory.CreateDirectory(pasta);
        File.WriteAllText(Path.Combine(pasta, "meta.json"), new JsonObject
        {
            ["meeting"] = new JsonObject { ["title"] = titulo, ["calendar_event_id"] = evento },
        }.ToJsonString());
        if (cliente is not null) new DadosDaReuniao { Cliente = cliente, Projeto = projeto, Tipo = tipo }.Salvar(pasta);
    }

    public ProjetoDaAgendaTests()
    {
        Reuniao("2026-10-14_11-30-00", "Semanal - Portal", "Acme Bebidas", "Aplicativo", "abc_20261014T143000Z");
        Reuniao("2026-10-21_11-30-00", "Semanal - Portal", "Acme Bebidas", "Portal de Pedidos", "abc_20261021T143000Z", "Semanal");
        Reuniao("2026-10-28_11-30-00", "Semanal - Portal", null, null, "abc_20261028T143000Z");
        Reuniao("2026-10-22_09-00-00", "Comitê de Preços", "Acme Bebidas", "Preços");
    }

    [Fact]
    public void OEventoDaSerieLevaAoProjetoDaReuniaoMaisRecenteQueTemProjetoEASerieDela()
    {
        var p = ProjetoDaAgenda.Achar(_raiz, "abc_20261104T143000Z", "Outro título")!;
        Assert.Equal(("Acme Bebidas", "Portal de Pedidos", "tipo:semanal"), (p.Cliente, p.Projeto, p.Serie));
    }

    [Theory]
    [InlineData("comitê de preços")]
    [InlineData("Comite de Precos ")]
    [InlineData("Comitê – de Preços")]
    public void SemSerieValeOTituloSemAcentoCaixaNemPontuacao(string titulo) =>
        Assert.Equal(("Acme Bebidas", "Preços"), (ProjetoDaAgenda.Achar(_raiz, "avulso1", titulo)!.Cliente,
                                                  ProjetoDaAgenda.Achar(_raiz, "avulso1", titulo)!.Projeto));

    [Theory]
    [InlineData("zzz_20261104T143000Z", "Reunião nova")]
    [InlineData(null, "")]
    [InlineData(null, null)]
    public void SemSerieNemTituloConhecidoNaoHaProjeto(string? evento, string? titulo) =>
        Assert.Null(ProjetoDaAgenda.Achar(_raiz, evento, titulo));

    [Theory]
    [InlineData("abc_20261104T143000Z", "Outro título")]
    [InlineData("avulso1", "Comitê – de Preços")]
    [InlineData("zzz_20261104T143000Z", "Reunião nova")]
    [InlineData(null, null)]
    public void SobreAsReunioesJaListadasOCasamentoEOMesmoDoDisco(string? evento, string? titulo) =>
        Assert.Equal(ProjetoDaAgenda.Achar(_raiz, evento, titulo),
                     ProjetoDaAgenda.Achar(new MeetingApp.Nucleo.Claude.Acervo(_raiz).Listar(), evento, titulo));
}
