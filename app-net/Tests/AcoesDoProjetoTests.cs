using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>O que a pessoa faz com as pendências fora de reunião.</summary>
public sealed class AcoesDoProjetoTests
{
    private static readonly DateTimeOffset T = DateTimeOffset.Parse("2026-10-27T09:00:00-03:00");
    private static (ArquivoDoProjeto, RegistroDoProjeto) Cena()
    {
        var a = new ArquivoDoProjeto { Cliente = "Acme Bebidas", Projeto = "Portal de Pedidos" };
        return (a, RegistroDoProjeto.Montar(ProjetoDeExemplo.Atas(), a));
    }
    private static string Base => $"{ProjetoDeExemplo.R1}#i2";

    [Fact]
    public void ConcluirViraAcontecimentoEORegistroRefeitoMostra()
    {
        var (a, r) = Cena();
        AcoesDoProjeto.Aplicar(a, r, new() { Acao = "concluir", Ref = Base }, T);

        var e = Assert.Single(a.Acontecimentos);
        Assert.Equal((ProjetoDeExemplo.R1, "i2", "concluida", T.ToString("o")), (e.Reuniao, e.Item, e.Tipo, e.Em));
        Assert.Equal("concluida", RegistroDoProjeto.Montar(ProjetoDeExemplo.Atas(), a).Achar(Base)!.Estado);
    }

    [Fact]
    public void SoSeConcluiOQueEstaAbertoESoSeReabreOQueFechou()
    {
        var (a, r) = Cena();
        string painel = $"{ProjetoDeExemplo.R1}#i3", decisao = $"{ProjetoDeExemplo.R2}#i2";

        Assert.Throws<InvalidOperationException>(() => AcoesDoProjeto.Aplicar(a, r, new() { Acao = "concluir", Ref = painel }, T));
        Assert.Throws<InvalidOperationException>(() => AcoesDoProjeto.Aplicar(a, r, new() { Acao = "reabrir", Ref = Base }, T));
        Assert.Throws<InvalidOperationException>(() => AcoesDoProjeto.Aplicar(a, r, new() { Acao = "cancelar", Ref = decisao }, T));
        Assert.Throws<InvalidOperationException>(() => AcoesDoProjeto.Aplicar(a, r, new() { Acao = "concluir", Ref = "nada#i1" }, T));
        AcoesDoProjeto.Aplicar(a, r, new() { Acao = "reabrir", Ref = painel }, T);
        Assert.Single(a.Acontecimentos);
    }

    [Fact]
    public void AdicionarCriaOItemManualComIdProprio()
    {
        var (a, r) = Cena();
        AcoesDoProjeto.Aplicar(a, r, new() { Acao = "adicionar", Tipo = "pendente", Texto = "Renovar o contrato", Lado = "nosso" }, T);
        AcoesDoProjeto.Aplicar(a, r, new() { Acao = "adicionar", Tipo = "resolvido", Tema = "Escopo", Texto = "Fica fora o aplicativo." }, T);

        Assert.Equal(["m1", "m2"], a.Itens.Select(i => i.Id));
        Assert.Empty(a.Acontecimentos);
        Assert.Throws<InvalidOperationException>(() => AcoesDoProjeto.Aplicar(a, r,
            new() { Acao = "adicionar", Tipo = "pendente", Texto = "Sem lado" }, T));
    }

    [Fact]
    public void ANotaPedeTextoEFicaNoItem()
    {
        var (a, r) = Cena();
        Assert.Throws<InvalidOperationException>(() => AcoesDoProjeto.Aplicar(a, r, new() { Acao = "nota", Ref = Base, Texto = " " }, T));
        AcoesDoProjeto.Aplicar(a, r, new() { Acao = "nota", Ref = Base, Texto = "ela pediu mais uma semana" }, T);

        var passo = RegistroDoProjeto.Montar(ProjetoDeExemplo.Atas(), a).Achar(Base)!.Historia[^1];
        Assert.Equal(("nota", "ela pediu mais uma semana"), (passo.Tipo, passo.Detalhe));
    }
}
