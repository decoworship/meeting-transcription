using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>Quem avisar na véspera, e uma vez só.</summary>
public sealed class LembreteDeBriefingTests : IDisposable
{
    private readonly string _arquivo = Path.Combine(Path.GetTempPath(), "avisados-" + Guid.NewGuid().ToString("N") + ".json");
    public void Dispose() { if (File.Exists(_arquivo)) File.Delete(_arquivo); }

    private static EventoDoProjeto E(string id, string inicio, string projeto = "Portal de Pedidos") =>
        new(id, "Semanal", DateTimeOffset.Parse(inicio), "Acme Bebidas", projeto);

    private static readonly EventoDoProjeto Amanha = E("abc_1", "2026-11-05T11:30:00-03:00");

    [Fact]
    public void NaVesperaSoDepoisDasDezessete()
    {
        Assert.Empty(LembreteDeBriefing.Decidir(DateTimeOffset.Parse("2026-11-04T16:59:00-03:00"), [], [Amanha], new HashSet<string>()));

        var aviso = Assert.Single(LembreteDeBriefing.Decidir(
            DateTimeOffset.Parse("2026-11-04T17:00:00-03:00"), [], [Amanha], new HashSet<string>()));
        Assert.Equal("Amanhã, 11:30 — Portal de Pedidos. O briefing está pronto.", aviso.Texto);
        Assert.Equal("abc_1@2026-11-05", aviso.Chave);
    }

    [Fact]
    public void NaManhaDoDiaAvisaOQueAVesperaPerdeuEOQueJaComecouNao()
    {
        var agora = DateTimeOffset.Parse("2026-11-05T08:10:00-03:00");
        var passou = E("old", "2026-11-05T07:00:00-03:00", "Preços");

        var avisos = LembreteDeBriefing.Decidir(agora, [Amanha, passou], [], new HashSet<string>());

        Assert.Equal("Hoje, 11:30 — Portal de Pedidos. O briefing está pronto.", Assert.Single(avisos).Texto);
    }

    [Fact]
    public void UmAvisoPorEventoEUmPorProjetoNoDia()
    {
        var agora = DateTimeOffset.Parse("2026-11-04T18:00:00-03:00");
        var segundo = E("abc_2", "2026-11-05T15:00:00-03:00");

        Assert.Single(LembreteDeBriefing.Decidir(agora, [], [Amanha, segundo], new HashSet<string>()));
        Assert.Empty(LembreteDeBriefing.Decidir(agora, [], [Amanha], new HashSet<string> { "abc_1@2026-11-05" }));
    }

    [Fact]
    public void OsAvisadosSobrevivemAoReinicioEArquivoRuimViraVazio()
    {
        LembreteDeBriefing.GuardarAvisados(["a@2026-11-05", "b@2026-11-06"], _arquivo);
        Assert.Equal(2, LembreteDeBriefing.LerAvisados(_arquivo).Count);

        File.WriteAllText(_arquivo, "{ quebrado");
        Assert.Empty(LembreteDeBriefing.LerAvisados(_arquivo));
    }
}
