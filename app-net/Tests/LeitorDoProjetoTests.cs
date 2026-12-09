using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>Do acervo ao registro do projeto, e as abertas de cada reunião.</summary>
public sealed class LeitorDoProjetoTests : IDisposable
{
    private readonly string _raiz = Directory.CreateTempSubdirectory("projeto-leitor").FullName;
    public void Dispose() => Directory.Delete(_raiz, recursive: true);

    private void Gravar(AtaDoProjeto a, string cliente, string projeto)
    {
        string pasta = AcervoTests.Gravar(_raiz, a.Reuniao, a.Titulo, cliente: cliente, projeto: projeto, ata: "x");
        a.Conferencia!.Salvar(pasta);
    }

    [Fact]
    public void LeOProjetoSemOlharCaixaNemAcentoEIgnoraOsOutros()
    {
        var atas = ProjetoDeExemplo.Atas();
        Gravar(atas[0], "Acme Bebidas", "Portal de Pedidos");
        Gravar(atas[1], "acme bebidas", "PORTAL DE PEDIDOS");
        Gravar(atas[2], "Acme Bebidas", "Portal de Pedidos");
        AcervoTests.Gravar(_raiz, "2026-10-22_09-00-00", "Outra", cliente: "Acme Bebidas", projeto: "Portal", ata: "x");

        var r = LeitorDoProjeto.Ler(_raiz, "Acme Bebidas", "Portal de Pedidos");

        Assert.Equal(2, r.Achar($"{ProjetoDeExemplo.R1}#i2")!.Mencoes);
        Assert.Single(r.NaoConferidas);                       // a de 28/10; a do projeto "Portal" não é deste
    }

    [Fact]
    public void AsAbertasPorReuniaoContamSoOQueNasceuNela()
    {
        var atas = ProjetoDeExemplo.Atas();
        Gravar(atas[0], "Acme Bebidas", "Portal de Pedidos");
        Gravar(atas[1], "Acme Bebidas", "Portal de Pedidos");
        Gravar(atas[2], "Acme Bebidas", "Portal de Pedidos");

        var abertas = LeitorDoProjeto.AbertasPorReuniao(_raiz);

        Assert.Equal(1, abertas[ProjetoDeExemplo.R1]);        // a base; o painel fechou
        Assert.Equal(2, abertas[ProjetoDeExemplo.R2]);        // o rateio e o item sem alvo
        Assert.False(abertas.ContainsKey(ProjetoDeExemplo.R3));
    }

    [Fact]
    public void OPainelContaOProjetoQueSoAsGravacoesConhecemEMostraOCadastradoSemReuniao()
    {
        // "Portal de Pedidos" foi renomeado para "Portal" no cadastro: as reuniões
        // ficam no nome antigo, e as pendências delas não podem sumir do painel.
        var atas = ProjetoDeExemplo.Atas();
        Gravar(atas[0], "Acme Bebidas", "Portal de Pedidos");
        Gravar(atas[1], "acme bebidas", "PORTAL DE PEDIDOS");
        AcervoTests.Gravar(_raiz, "2026-10-22_09-00-00", "Outra", cliente: "Vivo", projeto: "URA", ata: "x");
        var reunioes = new MeetingApp.Nucleo.Claude.Acervo(_raiz).Listar();

        var lidos = LeitorDoProjeto.PorProjeto(_raiz, reunioes,
            [("Acme Bebidas", "Portal"), ("Vivo", "ura"), ("Vivo", "Sem Reunião")]);

        Assert.Equal([("Acme Bebidas", "Portal"), ("Vivo", "ura"), ("Vivo", "Sem Reunião"), ("acme bebidas", "PORTAL DE PEDIDOS")],
                     lidos.Select(x => (x.Cliente, x.Projeto)));            // o cadastro manda no nome; fora dele, a mais recente
        var antigo = lidos[3].Registro;
        Assert.Equal(3, antigo.Itens.Count(i => i.Tipo == ItemDoProjeto.Pendencia && i.Estado == "aberta"));
        Assert.Equal(ResumoDoProjeto.De(LeitorDoProjeto.Ler(_raiz, "Acme Bebidas", "Portal de Pedidos"), new DateOnly(2026, 12, 1)),
                     ResumoDoProjeto.De(antigo, new DateOnly(2026, 12, 1)));
        Assert.Empty(lidos[0].Registro.Itens);
        Assert.Equal(new ResumoDoProjeto(0, 0, 0), ResumoDoProjeto.De(lidos[2].Registro, new DateOnly(2026, 12, 1)));
    }
}
