using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>O que a página do projeto recebe, já calculado no dia.</summary>
public sealed class ProjetoParaTelaTests
{
    [Fact]
    public void ATelaRecebeOsDiasAbertosEVencidosCalculadosNoDia()
    {
        var r = RegistroDoProjeto.Montar(ProjetoDeExemplo.Atas(), new ArquivoDoProjeto());
        var t = ProjetoParaTela.De(r, new DateOnly(2026, 10, 30));

        var base_ = t.Itens.Single(i => i.Ref == $"{ProjetoDeExemplo.R1}#i2");
        Assert.Equal((16, 7, 2), (base_.DiasAberta, base_.DiasVencida, base_.Mencoes));   // nasceu 14/10; venceu 23/10
        Assert.Null(t.Itens.Single(i => i.Texto == "Definir o rateio").DiasVencida);       // sem data: nunca vencida
        Assert.Equal("2026-10-21", t.VaiAte);
        Assert.Equal(ProjetoDeExemplo.R3, t.NaoConferidas[0].Reuniao);
    }

    [Fact]
    public void ATelaRecebeASerieDeCadaItemEAsSeriesDoProjeto()
    {
        var atas = ProjetoDeExemplo.Atas();
        atas[0] = atas[0] with { Serie = new SerieDaReuniao("evento:s", "Semanal") };
        var t = ProjetoParaTela.De(RegistroDoProjeto.Montar(atas, new ArquivoDoProjeto()), new DateOnly(2026, 10, 30));

        Assert.Equal("evento:s", t.Itens.Single(i => i.Ref == $"{ProjetoDeExemplo.R1}#i2").Serie);
        Assert.Null(t.Itens.Single(i => i.Texto == "Definir o rateio").Serie);
        Assert.Equal(("evento:s", "Semanal", 1), (t.Series[0].Chave, t.Series[0].Nome, t.Series[0].Reunioes));
    }
}
