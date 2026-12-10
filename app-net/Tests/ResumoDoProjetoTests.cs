using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

public sealed class ResumoDoProjetoTests
{
    private static ItemDaConferencia Item(string id, string lado, string? prazoEm = null) => new()
    {
        Id = id, Tipo = "pendente", Texto = id, Lado = lado, PrazoEm = prazoEm, Revisao = "aprovado",
    };

    [Fact]
    public void ContaAbertasPorLadoEVencidaDosDoisLados()
    {
        var atas = new List<AtaDoProjeto>
        {
            new("2026-11-16_11-00-00", new DateTime(2026, 11, 16, 11, 0, 0), "Semanal",
                new Conferencia { Estado = "conferida", Itens = [
                    Item("c1", "cliente", "2026-11-20"), Item("c2", "cliente", "2026-12-20"),
                    Item("n1", "nosso", "2026-11-25"), Item("n2", "nosso")] }, TemAta: true),
            new("2026-11-30_11-00-00", new DateTime(2026, 11, 30, 11, 0, 0), "Semanal",
                new Conferencia { Estado = "conferida", Itens = [
                    new() { Id = "r1", Tipo = "resolvido", Texto = "Entregue.", Revisao = "aprovado",
                        Liga = new() { Reuniao = "2026-11-16_11-00-00", Item = "n2", Como = "fecha", Confirmada = true } }] }, TemAta: true),
        };

        var r = ResumoDoProjeto.De(RegistroDoProjeto.Montar(atas, new ArquivoDoProjeto()), new DateOnly(2026, 12, 1));

        Assert.Equal(new ResumoDoProjeto(2, 1, 2), r);
    }

    [Fact]
    public void RegistroVazioDaZeros()
    {
        var r = ResumoDoProjeto.De(RegistroDoProjeto.Montar([], new ArquivoDoProjeto()), new DateOnly(2026, 12, 1));
        Assert.Equal(new ResumoDoProjeto(0, 0, 0), r);
    }

    [Fact]
    public void ProximaPorProjetoFicaComAMaisCedoEIgnoraEventoSemProjeto()
    {
        var t = new DateTimeOffset(2026, 12, 10, 10, 0, 0, TimeSpan.Zero);
        var eventos = new[]
        {
            new EventoParaOPainel("a", "Semanal Ponte", t.AddDays(2)),
            new EventoParaOPainel("b", "Semanal Ponte", t),
            new EventoParaOPainel("c", "Almoço", t.AddHours(-1)),
        };

        var mapa = ResumoDoProjeto.ProximaPorProjeto(eventos,
            e => e.Titulo == "Semanal Ponte" ? new ProjetoDoEvento("Algar", "Ponte", null) : null);

        Assert.Single(mapa);
        Assert.Equal(t, mapa[(ArquivoDoProjeto.Chave("Algar"), ArquivoDoProjeto.Chave("Ponte"))]);
    }
}
