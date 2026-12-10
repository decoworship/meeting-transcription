using MeetingApp.Nucleo.Atas;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>As ações da pessoa na conferência, sem tela.</summary>
public sealed class RevisaoDaAtaTests : IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("revisao-testes").FullName;
    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private static readonly NomesDosLados Nomes = new("Acme Bebidas", "Casa");
    private static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-10-21T12:15:00-03:00");
    private static MudancaDaConferencia M(string acao, string? item = null) => new() { Acao = acao, Item = item };

    [Fact]
    public void APrimeiraAcaoMarcaOComecoEAprovarMarcaOItem()
    {
        var c = ConferenciaTests.Exemplo();
        RevisaoDaAta.Aplicar(c, M("aprovar", "i1"), T0);
        RevisaoDaAta.Aplicar(c, M("aprovar", "i2"), T0.AddMinutes(1));

        Assert.Equal(T0.ToString("o"), c.ComecouEm);
        Assert.Equal("aprovado", c.Itens[0].Revisao);
    }

    [Fact]
    public void ItemQueNaoExisteMaisERecusadoENaoCaiEmOutro()
    {
        var c = ConferenciaTests.Exemplo();
        var e = Assert.Throws<InvalidOperationException>(() => RevisaoDaAta.Aplicar(c, M("tirar", "i9"), T0));

        Assert.Contains("não existe mais", e.Message);
        Assert.All(c.Itens.Take(4), i => Assert.Equal("a_conferir", i.Revisao));
    }

    [Fact]
    public void AConfirmarNaoSeAprovaGanhaDestino()
    {
        var c = ConferenciaTests.Exemplo();
        Assert.Throws<InvalidOperationException>(() => RevisaoDaAta.Aplicar(c, M("aprovar", "i4"), T0));

        RevisaoDaAta.Aplicar(c, new() { Acao = "corrigir", Item = "i4", Tipo = "pendente",
            Texto = "Confirmar a média de três meses", Lado = "cliente" }, T0);

        Assert.Equal(("pendente", "corrigido", "cliente"), (c.Itens[3].Tipo, c.Itens[3].Revisao, c.Itens[3].Lado));
    }

    [Fact]
    public void ConcluirPedeOsSuspeitosUmAUmEAprovaORestoEmBloco()
    {
        var c = ConferenciaTests.Exemplo();
        Assert.Equal(3, RevisaoDaAta.Bloqueios(c).Count);   // i3 com aviso, i3 sem lado, i4 a confirmar
        Assert.Throws<InvalidOperationException>(() => RevisaoDaAta.Aplicar(c, M("concluir"), T0));

        RevisaoDaAta.Aplicar(c, new() { Acao = "corrigir", Item = "i3", Lado = "nosso", Prazo = "" }, T0);
        RevisaoDaAta.Aplicar(c, M("tirar", "i4"), T0);
        RevisaoDaAta.Aplicar(c, M("concluir"), T0.AddMinutes(4));

        Assert.Equal("conferida", c.Estado);
        Assert.Equal(T0.AddMinutes(4).ToString("o"), c.ConcluidaEm);
        Assert.Equal(["aprovado", "aprovado", "corrigido", "retirado", "retirado"], c.Itens.Select(i => i.Revisao));
    }

    [Fact]
    public void AdicionarEntraAprovadoSemFalaEComIdNovo()
    {
        var c = ConferenciaTests.Exemplo();
        RevisaoDaAta.Aplicar(c, new() { Acao = "adicionar", Tipo = "pendente", Texto = "Enviar o material apresentado",
            Lado = "nosso", Responsavel = "Bruno" }, T0);

        var novo = c.Itens[^1];
        Assert.Equal(("i6", "manual", "aprovado"), (novo.Id, novo.Origem, novo.Revisao));
        Assert.Empty(novo.Falas);
        Assert.Empty(c.Proposta);   // a ação não escreve na proposta original
    }

    [Fact]
    public void EditarDepoisDeConferidaNaoVoltaParaRascunho()
    {
        var c = ConferenciaTests.Exemplo();
        c.Estado = "conferida";
        RevisaoDaAta.Aplicar(c, new() { Acao = "corrigir", Item = "i1", Texto = "600 caixas por mês." }, T0);
        Assert.Equal("conferida", c.Estado);
    }

    [Fact]
    public void NaPastaAAcaoGravaDerivaENaoMexeNaData()
    {
        var c = ConferenciaTests.Exemplo();
        c.Salvar(_pasta);
        ArquivosDaAta.Derivar(_pasta, c, Nomes, manterData: false);
        string md = Path.Combine(_pasta, "ata.md");
        var antes = new DateTime(2026, 10, 21, 15, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(md, antes);

        RevisaoDaAta.AplicarNaPasta(_pasta, M("aprovar", "i3"), Nomes, T0);

        Assert.Contains("- Lista das lojas novas: 28/10/2026", File.ReadAllText(md));
        Assert.Equal(antes, File.GetLastWriteTimeUtc(md));
        Assert.Equal("aprovado", Conferencia.Ler(_pasta)!.Itens[2].Revisao);
    }

    [Fact]
    public void SeOAtaMdNaoPodeSerEscritoAAcaoFicaNoRegistro()
    {
        ConferenciaTests.Exemplo().Salvar(_pasta);
        Directory.CreateDirectory(Path.Combine(_pasta, "ata.md"));   // um ata.md que não se escreve

        Assert.ThrowsAny<Exception>(() => RevisaoDaAta.AplicarNaPasta(_pasta, M("aprovar", "i1"), Nomes, T0));
        Assert.Equal("aprovado", Conferencia.Ler(_pasta)!.Itens[0].Revisao);
    }

    [Fact]
    public void MarcarComoEnviadaGuardaComoEParaQuemESoOAppDizGmail()
    {
        var c = ConferenciaTests.Exemplo();
        c.Estado = "conferida";

        RevisaoDaAta.Aplicar(c, new() { Acao = "enviada", Modo = "mailto", Para = ["carla@acme.com"] }, T0);

        Assert.Equal(("mailto", "carla@acme.com"), (c.Envios[0].Modo, c.Envios[0].Para![0]));
        Assert.Throws<InvalidOperationException>(() => RevisaoDaAta.Aplicar(c, new() { Acao = "enviada", Modo = "gmail" }, T0));
    }

    [Fact]
    public void EnviadaSoDepoisDeConferidaEGuardaOTextoDaquelaHora()
    {
        var c = ConferenciaTests.Exemplo();
        c.Salvar(_pasta);
        Assert.Throws<InvalidOperationException>(() => RevisaoDaAta.AplicarNaPasta(_pasta, M("enviada"), Nomes, T0));

        c.Estado = "conferida";
        c.Salvar(_pasta);
        File.WriteAllText(Path.Combine(_pasta, "ata-email.md"), "a que foi antes\n");
        var depois = RevisaoDaAta.AplicarNaPasta(_pasta, M("enviada"), Nomes, T0);

        Assert.Equal(("manual", T0.ToString("o")), (depois.Envios[0].Modo, depois.Envios[0].Em));
        Assert.Equal(File.ReadAllText(Path.Combine(_pasta, "ata.md")), File.ReadAllText(Path.Combine(_pasta, "ata-email.md")));
        Assert.Equal("a que foi antes\n", File.ReadAllText(Path.Combine(_pasta, "ata-email.anterior.md")));
    }

    [Fact]
    public void APropostaDoClaudeTrazOsTresGruposEOMotivo()
    {
        var turnos = AtaDeFormalizacao.Turnos(FormalizacaoDeExemplo.Segmentos());
        var ext = new AtaDeFormalizacao.Extracao(
            [new("Corte de volume", "500 caixas por mês.", [3]), new("Próxima reunião", "quinta, 23/10", [10])],
            [new("Margem por cliente", "Carla", "hoje", [4, 7]) { Lado = "cliente" },
             new("Lista das lojas novas", "", "", [9]) { Lado = "talvez" }])
        {
            AConfirmar = [new("O cálculo usa a média de três meses", "é uma explicação de como funciona hoje", [8])],
        };

        var c = Conferencia.DoClaude(ext, [], turnos, "", T0);

        Assert.Equal(["resolvido", "pendente", "pendente", "a_confirmar"], c.Itens.Select(i => i.Tipo));
        Assert.Equal(2, c.Itens[1].Falas.Count);
        Assert.Equal("", c.Itens[2].Lado);                       // valor de fora não entra
        Assert.Equal("é uma explicação de como funciona hoje", c.Itens[3].Motivo);
        Assert.Equal(("quinta, 23/10", "claude"), (c.ProximaReuniao, c.EscritaPor));
    }

    [Fact]
    public void UsarAPropostaArquivaOQueHaviaESomeComOArquivo()
    {
        var atual = ConferenciaTests.Exemplo();
        atual.Estado = "conferida";
        atual.Salvar(_pasta);
        ArquivosDaAta.Derivar(_pasta, atual, Nomes, manterData: false);
        var proposta = ConferenciaTests.Exemplo();
        proposta.EscritaPor = "claude";
        proposta.Itens.RemoveAt(4);
        proposta.SalvarComoProposta(_pasta);

        var usada = RevisaoDaAta.UsarProposta(_pasta, Nomes);

        Assert.Equal(("claude", "rascunho", 4), (usada.EscritaPor, usada.Estado, usada.Itens.Count));
        Assert.Equal("conferida", Conferencia.Ler(_pasta, Conferencia.ArquivoAnterior)!.Estado);
        Assert.True(File.Exists(Path.Combine(_pasta, "ata.anterior.md")));
        Assert.False(File.Exists(Path.Combine(_pasta, Conferencia.ArquivoDaProposta)));
    }

    [Fact]
    public void SemPropostaUsarRecusaEDescartarNaoReclama()
    {
        Assert.Throws<InvalidOperationException>(() => RevisaoDaAta.UsarProposta(_pasta, Nomes));
        RevisaoDaAta.DescartarProposta(_pasta);
    }

    [Fact]
    public void AAberturaSemProvaPrecisaSerVistaAntesDeConcluir()
    {
        // A abertura vai ao cliente e não cita fala: ninguém a confere sozinho.
        var c = ConferenciaTests.Exemplo();
        c.Abertura = "A rodada preliminar ficou com 312 lojas.";
        Assert.Contains("A abertura ainda não foi vista", RevisaoDaAta.Bloqueios(c));

        RevisaoDaAta.Aplicar(c, M("aprovar-abertura"), T0);
        Assert.Equal("aprovado", c.AberturaRevisao);
        Assert.DoesNotContain("A abertura ainda não foi vista", RevisaoDaAta.Bloqueios(c));
    }

    [Fact]
    public void CorrigirOuTirarAAberturaContaComoVista()
    {
        var c = ConferenciaTests.Exemplo();
        c.Abertura = "Texto do modelo.";
        RevisaoDaAta.Aplicar(c, new() { Acao = "cabecalho", Abertura = "Texto da pessoa." }, T0);
        Assert.Equal(("Texto da pessoa.", "corrigido"), (c.Abertura, c.AberturaRevisao));

        var d = ConferenciaTests.Exemplo();
        d.Abertura = "Texto do modelo.";
        RevisaoDaAta.Aplicar(d, new() { Acao = "cabecalho", Abertura = "" }, T0);
        Assert.DoesNotContain("A abertura ainda não foi vista", RevisaoDaAta.Bloqueios(d));
    }

    [Fact]
    public void SemAberturaNaoHaOQueVer()
    {
        var c = ConferenciaTests.Exemplo();
        Assert.DoesNotContain("A abertura ainda não foi vista", RevisaoDaAta.Bloqueios(c));
        Assert.Throws<InvalidOperationException>(() => RevisaoDaAta.Aplicar(c, M("aprovar-abertura"), T0));
    }

    [Fact]
    public void LigarConfirmaEDesligarApaga()
    {
        var c = ConferenciaTests.Exemplo();
        c.Itens[0].Liga = new() { Reuniao = "2026-10-14_11-30-00", Item = "i2", Como = "fecha", TextoDoAlvo = "Enviar a base" };

        RevisaoDaAta.Aplicar(c, new() { Acao = "ligar", Item = "i1", ReuniaoAlvo = "2026-10-14_11-30-00",
                                        ItemAlvo = "i2", Como = "fecha" }, T0);
        Assert.True(c.Itens[0].Liga!.Confirmada);
        Assert.Equal("Enviar a base", c.Itens[0].Liga!.TextoDoAlvo);
        Assert.Equal("a_conferir", c.Itens[0].Revisao);

        RevisaoDaAta.Aplicar(c, new() { Acao = "desligar", Item = "i1" }, T0);
        Assert.Null(c.Itens[0].Liga);
        Assert.Throws<InvalidOperationException>(() => RevisaoDaAta.Aplicar(c,
            new() { Acao = "ligar", Item = "i1", ReuniaoAlvo = "x", ItemAlvo = "i2", Como = "talvez" }, T0));
    }

    [Theory]
    [InlineData("2026-10-23", "2026-10-23")]
    [InlineData("", null)]
    public void ADataDoPrazoSoEntraNoFormatoCerto(string enviada, string? esperada)
    {
        var c = ConferenciaTests.Exemplo();
        RevisaoDaAta.Aplicar(c, new() { Acao = "corrigir", Item = "i2", PrazoEm = enviada }, T0);
        Assert.Equal(esperada, c.Itens[1].PrazoEm);
        Assert.Throws<InvalidOperationException>(() => RevisaoDaAta.Aplicar(c,
            new() { Acao = "corrigir", Item = "i2", PrazoEm = "23/10" }, T0));
    }

    [Fact]
    public void MudarOPrazoDitoLimpaADataQueEraDoAntigo()
    {
        var c = ConferenciaTests.Exemplo();
        c.Itens[1].PrazoEm = "2026-10-21";
        RevisaoDaAta.Aplicar(c, new() { Acao = "corrigir", Item = "i2", Prazo = "sexta" }, T0);
        Assert.Null(c.Itens[1].PrazoEm);
    }

    [Fact]
    public void ConfirmarADataDoPrazoNaoContaComoCorrecao()
    {
        // A régua da conferência conta "corrigido" como erro do modelo; pôr a data
        // de um prazo que ele leu certo não é corrigir nada.
        var c = ConferenciaTests.Exemplo();
        RevisaoDaAta.Aplicar(c, new() { Acao = "prazo-em", Item = "i2", PrazoEm = "2026-10-23" }, T0);
        Assert.Equal(("2026-10-23", "a_conferir"), (c.Itens[1].PrazoEm, c.Itens[1].Revisao));

        RevisaoDaAta.Aplicar(c, new() { Acao = "prazo-em", Item = "i2", PrazoEm = "" }, T0);
        Assert.Null(c.Itens[1].PrazoEm);
        Assert.Throws<InvalidOperationException>(() =>
            RevisaoDaAta.Aplicar(c, new() { Acao = "prazo-em", Item = "i2", PrazoEm = "sexta" }, T0));
    }
}
