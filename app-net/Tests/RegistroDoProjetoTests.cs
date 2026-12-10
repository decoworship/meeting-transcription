using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>O registro do projeto, derivado das atas conferidas e do que acontece fora delas.</summary>
public sealed class RegistroDoProjetoTests
{
    private static ArquivoDoProjeto Vazio() => new() { Cliente = "Acme Bebidas", Projeto = "Portal de Pedidos" };
    private static RegistroDoProjeto Registro(ArquivoDoProjeto? a = null) =>
        RegistroDoProjeto.Montar(ProjetoDeExemplo.Atas(), a ?? Vazio());

    [Fact]
    public void APendenciaCobradaDuasVezesApareceUmaVezComOPrazoNovo()
    {
        var base_ = Registro().Achar($"{ProjetoDeExemplo.R1}#i2")!;

        Assert.Equal(("aberta", 2, "sexta", new DateOnly(2026, 10, 23)), (base_.Estado, base_.Mencoes, base_.Prazo, base_.PrazoEm));
        Assert.Equal(["criado", "cobrado", "prazo"], base_.Historia.Select(p => p.Tipo));
        Assert.Equal("fala de i1", base_.Historia[1].Falas[0].Texto);     // a fala da reunião que cobrou
        Assert.Single(Registro().Itens, i => i.Texto == "Enviar a base atualizada");
    }

    [Fact]
    public void FecharConcluiERevisarTrocaADecisaoVigente()
    {
        var r = Registro();
        var painel = r.Achar($"{ProjetoDeExemplo.R1}#i3")!;

        Assert.Equal(("concluida", new DateTime(2026, 10, 21, 11, 30, 0)), (painel.Estado, painel.FechouEm));
        Assert.DoesNotContain(r.Itens, i => i.Texto == "O painel de ruptura foi entregue.");
        Assert.Equal("revista", r.Achar($"{ProjetoDeExemplo.R1}#i1")!.Estado);
        Assert.Equal("vigente", r.Achar($"{ProjetoDeExemplo.R2}#i2")!.Estado);
    }

    [Fact]
    public void LigacaoNaoConfirmadaEAlvoQueSumiuViramItemNovo()
    {
        var r = Registro();

        Assert.Equal("aberta", r.Achar($"{ProjetoDeExemplo.R2}#i4")!.Estado);    // não confirmada: novo
        Assert.Equal("aberta", r.Achar($"{ProjetoDeExemplo.R2}#i5")!.Estado);    // alvo sumiu: novo
        var perdida = Assert.Single(r.Perdidas);
        Assert.Equal((ProjetoDeExemplo.R2, "i5", $"{ProjetoDeExemplo.R1}#i99"), (perdida.Reuniao, perdida.Item, perdida.Alvo));
    }

    [Fact]
    public void ORascunhoNaoEntraEOPainelDizAteOndeVai()
    {
        var r = Registro();

        Assert.DoesNotContain(r.Itens, i => i.Texto == "Só no rascunho");
        Assert.Equal(ProjetoDeExemplo.R3, Assert.Single(r.NaoConferidas).Reuniao);
        Assert.Equal(new DateTime(2026, 10, 21, 11, 30, 0), r.VaiAte);
    }

    [Fact]
    public void AsAbertasSaemPorLadoDaMaisAntigaParaAMaisNova()
    {
        var r = Registro();
        Assert.Equal(["Enviar a base atualizada", "Definir o rateio"], r.Abertas("cliente").Select(i => i.Texto));
        Assert.Equal(["Item sem alvo"], r.Abertas("nosso").Select(i => i.Texto));
    }

    [Fact]
    public void OQueAconteceForaDeReuniaoEntraNaOrdemDoTempo()
    {
        var a = Vazio();
        a.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Renovar o contrato", Lado = "nosso",
                            CriadoEm = "2026-10-10T09:00:00-03:00" });
        a.Acontecimentos.Add(new() { Em = "2026-10-16T09:00:00-03:00", Reuniao = ProjetoDeExemplo.R1, Item = "i2", Tipo = "concluida" });
        a.Acontecimentos.Add(new() { Em = "2026-10-27T09:00:00-03:00", Reuniao = "", Item = "m1", Tipo = "nota", Texto = "falei com o jurídico" });
        a.Acontecimentos.Add(new() { Em = "2026-10-27T09:10:00-03:00", Reuniao = "x", Item = "i1", Tipo = "cancelada" });

        var r = Registro(a);
        var base_ = r.Achar($"{ProjetoDeExemplo.R1}#i2")!;

        // Concluída na quinta, e cobrada de novo na reunião de 21/10: reabriu.
        Assert.Equal("aberta", base_.Estado);
        Assert.Equal(["criado", "concluido", "cobrado", "reaberto", "prazo"], base_.Historia.Select(p => p.Tipo));
        Assert.Equal("falei com o jurídico", r.Achar("m1")!.Historia[^1].Detalhe);
        Assert.Contains(r.Perdidas, p => p.Alvo == "x#i1");
    }

    [Fact]
    public void AOrdemEADaReuniaoENaoADaConferencia()
    {
        var atas = ProjetoDeExemplo.Atas();
        atas.Reverse();                                     // a mais nova chega primeiro
        var r = RegistroDoProjeto.Montar(atas, Vazio());
        Assert.Equal(2, r.Achar($"{ProjetoDeExemplo.R1}#i2")!.Mencoes);
    }

    [Fact]
    public void ADecisaoNovaDizQualEstaRevisou()
    {
        // O rastreio da linha do tempo: abrir a decisão de 400 caixas mostra que ela
        // revisou a de 500, e de onde as duas saíram.
        var nova = Registro().Achar($"{ProjetoDeExemplo.R2}#i2")!;
        Assert.Equal(["criado", "revisou"], nova.Historia.Select(p => p.Tipo));
        Assert.Equal("Corte de 500 caixas por mês.", nova.Historia[1].Detalhe);
        Assert.Equal(ProjetoDeExemplo.R1, nova.Historia[1].Reuniao);
    }
}
