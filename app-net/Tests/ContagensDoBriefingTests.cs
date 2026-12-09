using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

public sealed class ContagensDoBriefingTests
{
    private static ItemDaConferencia Item(string id, string tipo, string texto, string lado = "", string? prazoEm = null, LigacaoDoItem? liga = null) => new()
    {
        Id = id, Tipo = tipo, Texto = texto, Lado = lado, PrazoEm = prazoEm, Liga = liga, Revisao = "aprovado",
    };

    private static AtaDoProjeto Ata(string id, params ItemDaConferencia[] itens) => new(
        id, DateTime.ParseExact(id, "yyyy-MM-dd_HH-mm-ss", null), "Semanal",
        new Conferencia { Estado = "conferida", Itens = [.. itens] }, TemAta: true);

    [Fact]
    public void ContaVencidasAbertasDosDoisLadosEAUltimaConferida()
    {
        var atas = new List<AtaDoProjeto>
        {
            Ata("2026-11-16_11-00-00",
                Item("c1", "pendente", "Enviar a base", "cliente", "2026-11-20"),
                Item("c2", "pendente", "Definir o rateio", "cliente", "2026-12-20"),
                Item("c3", "pendente", "Sem prazo", "cliente"),
                Item("n1", "pendente", "Montar o painel", "nosso"),
                Item("n2", "pendente", "Revisar o contrato", "nosso"),
                Item("n3", "pendente", "Já entregue", "nosso")),
            Ata("2026-11-30_11-00-00",
                Item("r1", "resolvido", "Entregue.", liga: new() { Reuniao = "2026-11-16_11-00-00", Item = "n3", Como = "fecha", Confirmada = true })),
        };

        var c = ContagensDoBriefing.De(RegistroDoProjeto.Montar(atas, new ArquivoDoProjeto()), new DateOnly(2026, 12, 1));

        Assert.Equal(new ContagensDoBriefing(1, 3, 2, "30/11"), c);
    }

    [Fact]
    public void RegistroVazioDaZeroESemData()
    {
        var c = ContagensDoBriefing.De(RegistroDoProjeto.Montar([], new ArquivoDoProjeto()), new DateOnly(2026, 12, 1));

        Assert.Equal(new ContagensDoBriefing(0, 0, 0, ""), c);
    }
}
