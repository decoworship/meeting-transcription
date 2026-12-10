using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>O briefing antes da reunião, lido do registro do projeto.</summary>
public sealed class BriefingTests
{
    private static readonly NomesDosLados Nomes = new("Acme Bebidas", "Casa");
    private static readonly DateOnly Hoje = new(2026, 10, 30);

    private static Briefing Do(ArquivoDoProjeto? a = null) => Briefing.Montar(
        RegistroDoProjeto.Montar(ProjetoDeExemplo.Atas(), a ?? new ArquivoDoProjeto()), "Portal de Pedidos", Nomes, Hoje);

    [Fact]
    public void OClienteVemPrimeiroEAVencidaVemMarcada()
    {
        var b = Do();

        Assert.Equal(["cliente", "nosso", "decidido"], b.Secoes.Select(s => s.Id));
        Assert.Equal("Pendentes — Acme Bebidas", b.Secoes[0].Titulo);
        Assert.Equal(["Enviar a base atualizada: Carla, sexta (vencida)", "Definir o rateio"],
                     b.Secoes[0].Itens.Select(i => i.Texto));
        Assert.Equal("Pendentes — Casa", b.Secoes[1].Titulo);
        Assert.Equal("Decidido na última reunião (21/10)", b.Secoes[2].Titulo);
        Assert.Equal(["Tema i2: Corte de 400 caixas por mês."], b.Secoes[2].Itens.Select(i => i.Texto));
        Assert.Equal("30/10", b.PosicaoEm);
    }

    [Fact]
    public void OsAvisosDizemOQuePodeEstarErradoEFicamForaDasSecoes()
    {
        var b = Do();

        Assert.Equal(["A reunião de 28/10 deste projeto ainda não foi conferida. O briefing vai até 21/10.",
                      "Há 1 pendência com prazo vencido — confira se já foi entregue antes de mandar."], b.Avisos);
        Assert.DoesNotContain(b.Secoes.SelectMany(s => s.Itens), i => i.Texto.Contains("conferida"));
    }

    [Fact]
    public void OEntregueEOQueFechouDepoisDaUltimaReuniaoEANotaNaoEntra()
    {
        var a = new ArquivoDoProjeto();
        a.Acontecimentos.Add(new() { Em = "2026-10-27T09:00:00-03:00", Reuniao = ProjetoDeExemplo.R2, Item = "i4", Tipo = "concluida" });
        a.Acontecimentos.Add(new() { Em = "2026-10-27T09:05:00-03:00", Reuniao = ProjetoDeExemplo.R1, Item = "i2", Tipo = "nota", Texto = "segredo interno" });

        var b = Do(a);

        Assert.Equal(["Definir o rateio"], b.Secoes.Single(s => s.Id == "entregue").Itens.Select(i => i.Texto));
        // O painel fechou NA última reunião: já estava na ata dela, e não é "desde".
        Assert.DoesNotContain(b.Secoes.SelectMany(s => s.Itens), i => i.Texto.Contains("painel"));
        Assert.DoesNotContain(b.Secoes.SelectMany(s => s.Itens), i => i.Texto.Contains("segredo"));
    }

    [Fact]
    public void ProjetoSemNadaAbertoTemBriefingVazioESemErro()
    {
        var atas = ProjetoDeExemplo.Atas().Take(1).ToList();
        foreach (var i in atas[0].Conferencia!.Itens) i.Revisao = "retirado";

        var b = Briefing.Montar(RegistroDoProjeto.Montar(atas, new ArquivoDoProjeto()), "Portal de Pedidos", Nomes, Hoje);

        Assert.Empty(b.Secoes);
        Assert.False(b.TemOQueDizer);
        Assert.Empty(b.Avisos);
    }

    [Fact]
    public void SemAtaConferidaOBriefingDizIsso()
    {
        var b = Briefing.Montar(RegistroDoProjeto.Montar([], new ArquivoDoProjeto()), "Portal de Pedidos", Nomes, Hoje);
        Assert.Equal(["Este projeto ainda não tem ata conferida."], b.Avisos);
    }

    [Fact]
    public void AProximaReuniaoSoEntraSeAUltimaAtaARegistrou()
    {
        var atas = ProjetoDeExemplo.Atas();
        atas[1].Conferencia!.ProximaReuniao = "quinta, 05/11";
        var b = Briefing.Montar(RegistroDoProjeto.Montar(atas, new ArquivoDoProjeto()), "Portal de Pedidos", Nomes, Hoje);

        Assert.Equal("quinta, 05/11", b.Secoes[^1].Itens.Single().Texto);
        Assert.DoesNotContain(Do().Secoes, s => s.Id == "proxima");
    }

    [Fact]
    public void ComSerieODecididoEOEntregueContamDaUltimaReuniaoDela()
    {
        // A diária não fala do que a semanal decidiu ontem como "na última reunião".
        var atas = ProjetoDeExemplo.Atas();
        atas[0] = atas[0] with { Serie = new SerieDaReuniao("tipo:semanal", "Semanal") };
        atas[1] = atas[1] with { Serie = new SerieDaReuniao("tipo:diaria", "Diária") };
        atas[0].Conferencia!.ProximaReuniao = "quinta, 21/10";
        var r = RegistroDoProjeto.Montar(atas, new ArquivoDoProjeto());

        var semanal = Briefing.Montar(r, "Portal de Pedidos", Nomes, Hoje, "tipo:semanal");

        // O corte de 500 decidido na última semanal foi revisto na diária: não é mais vigente.
        Assert.DoesNotContain(semanal.Secoes, s => s.Id == "decidido");
        // O painel fechou na diária de 21/10, depois da última semanal: é entregue desde então.
        Assert.Contains("Montar o painel de ruptura", semanal.Secoes.Single(s => s.Id == "entregue").Itens.Select(i => i.Texto));
        Assert.Equal("quinta, 21/10", semanal.Secoes[^1].Itens.Single().Texto);
        // As pendências abertas são do projeto inteiro.
        Assert.Contains("Definir o rateio", semanal.Secoes.Single(s => s.Id == "cliente").Itens.Select(i => i.Texto));
    }
}
