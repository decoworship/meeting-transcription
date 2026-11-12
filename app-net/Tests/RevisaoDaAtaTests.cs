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
}
