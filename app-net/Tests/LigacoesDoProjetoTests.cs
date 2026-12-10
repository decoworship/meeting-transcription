using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>A ligação sugerida por semelhança de palavras, sempre por confirmar.</summary>
public sealed class LigacoesDoProjetoTests
{
    private static RegistroDoProjeto Registro() =>
        RegistroDoProjeto.Montar(ProjetoDeExemplo.Atas().Take(1), new ArquivoDoProjeto());

    private static ItemDaConferencia Novo(string id, string tipo, string texto) =>
        new() { Id = id, Tipo = tipo, Texto = texto };

    [Fact]
    public void SugereOMaisParecidoEDizComo()
    {
        var c = new Conferencia { Itens =
        [
            Novo("i1", "pendente", "Enviar a base atualizada do pedido"),
            Novo("i2", "resolvido", "O painel de ruptura foi montado"),
            Novo("i3", "resolvido", "Corte de 400 caixas por mês"),
            Novo("i4", "pendente", "Agendar o treinamento do time"),
        ] };

        Assert.Equal(3, LigacoesDoProjeto.Sugerir(c, Registro()));

        Assert.Equal((ProjetoDeExemplo.R1, "i2", "continua", false, "Enviar a base atualizada"),
            (c.Itens[0].Liga!.Reuniao, c.Itens[0].Liga!.Item, c.Itens[0].Liga!.Como, c.Itens[0].Liga!.Confirmada, c.Itens[0].Liga!.TextoDoAlvo));
        Assert.Equal("fecha", c.Itens[1].Liga!.Como);
        Assert.Equal("revisa", c.Itens[2].Liga!.Como);
        Assert.Null(c.Itens[3].Liga);
    }

    [Fact]
    public void NaoMexeEmQuemJaTemLigacaoNemEmQuemEstaFora()
    {
        var c = new Conferencia { Itens =
        [
            Novo("i1", "pendente", "Enviar a base atualizada"),
            Novo("i2", "pendente", "Enviar a base atualizada"),
        ] };
        c.Itens[0].Liga = new() { Reuniao = "x", Item = "i9", Como = "continua", Confirmada = true };
        c.Itens[1].Revisao = "retirado";

        Assert.Equal(0, LigacoesDoProjeto.Sugerir(c, Registro()));
        Assert.Equal("x", c.Itens[0].Liga!.Reuniao);
    }
}
