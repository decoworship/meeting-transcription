using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Projeto;

namespace MeetingApp.Tests;

/// <summary>Três reuniões inventadas do mesmo projeto, a terceira ainda em rascunho.</summary>
internal static class ProjetoDeExemplo
{
    public const string R1 = "2026-10-14_11-30-00", R2 = "2026-10-21_11-30-00", R3 = "2026-10-28_11-30-00";

    private static ItemDaConferencia Item(string id, string tipo, string texto, string lado = "",
        string responsavel = "", string prazo = "", string? prazoEm = null, LigacaoDoItem? liga = null) => new()
    {
        Id = id, Tipo = tipo, Texto = texto, Tema = tipo == "resolvido" ? "Tema " + id : "", Lado = lado,
        Responsavel = responsavel, Prazo = prazo, PrazoEm = prazoEm, Liga = liga, Revisao = "aprovado",
        Falas = [new() { Inicio = 60, Fim = 66, Falante = "Bruno Teles", Texto = "fala de " + id }],
    };

    private static LigacaoDoItem Liga(string reuniao, string item, string como, bool confirmada = true) =>
        new() { Reuniao = reuniao, Item = item, Como = como, Confirmada = confirmada };

    private static AtaDoProjeto Ata(string id, string estado, params ItemDaConferencia[] itens) => new(
        id, DateTime.ParseExact(id, "yyyy-MM-dd_HH-mm-ss", null), "Semanal",
        new Conferencia { Estado = estado, Itens = [.. itens] }, TemAta: true);

    public static List<AtaDoProjeto> Atas() =>
    [
        Ata(R1, "conferida",
            Item("i1", "resolvido", "Corte de 500 caixas por mês."),
            Item("i2", "pendente", "Enviar a base atualizada", "cliente", "Carla", "quinta", "2026-10-15"),
            Item("i3", "pendente", "Montar o painel de ruptura", "nosso", "Bruno")),
        Ata(R2, "conferida",
            Item("i1", "pendente", "Enviar a base atualizada", "cliente", "Carla", "sexta", "2026-10-23", Liga(R1, "i2", "continua")),
            Item("i2", "resolvido", "Corte de 400 caixas por mês.", liga: Liga(R1, "i1", "revisa")),
            Item("i3", "resolvido", "O painel de ruptura foi entregue.", liga: Liga(R1, "i3", "fecha")),
            Item("i4", "pendente", "Definir o rateio", "cliente", liga: Liga(R1, "i2", "continua", confirmada: false)),
            Item("i5", "pendente", "Item sem alvo", "nosso", liga: Liga(R1, "i99", "fecha"))),
        Ata(R3, "rascunho", Item("i1", "pendente", "Só no rascunho", "nosso")),
    ];
}
