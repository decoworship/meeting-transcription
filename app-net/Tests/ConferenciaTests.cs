using MeetingApp.Nucleo;
using MeetingApp.Nucleo.Atas;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>O registro da conferência: ler, salvar e a ata que sai dele.</summary>
public sealed class ConferenciaTests : IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("conf-testes").FullName;
    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private static readonly NomesDosLados Nomes = new("Acme Bebidas", "Casa");

    internal static Conferencia Exemplo() => new()
    {
        EscritaPor = "local", Modelo = "qwen3-4b", CriadaEm = "2026-10-21T12:10:00-03:00",
        ProximaReuniao = "quinta, 23/10",
        Itens =
        [
            new() { Id = "i1", Tipo = "resolvido", Tema = "Corte de volume", Texto = "500 caixas por mês.",
                    Falas = [new() { Inicio = 14, Fim = 18, Falante = "Bruno Teles", Texto = "Fechado, 500 caixas por mês." }] },
            new() { Id = "i2", Tipo = "pendente", Texto = "Margem por cliente", Responsavel = "Carla",
                    Prazo = "hoje", Lado = "cliente" },
            new() { Id = "i3", Tipo = "pendente", Texto = "Lista das lojas novas", Prazo = "28/10/2026",
                    Avisos = [new() { Tipo = "prazo", Texto = "O prazo \"28/10/2026\" não aparece perto das falas citadas." }] },
            new() { Id = "i4", Tipo = "a_confirmar", Texto = "O cálculo usa a média de três meses",
                    Motivo = "é uma explicação de como funciona hoje" },
            new() { Id = "i5", Tipo = "resolvido", Tema = "Rateio", Texto = "Seguimos com o de 2025.", Revisao = "retirado" },
        ],
    };

    [Fact]
    public void SalvaELeDeVoltaComAcentoLiteral()
    {
        Exemplo().Salvar(_pasta);
        string bruto = File.ReadAllText(Path.Combine(_pasta, "conferencia.json"));
        var lida = Conferencia.Ler(_pasta)!;

        Assert.Contains("\"versao\": 1", bruto);
        Assert.Contains("500 caixas por mês.", bruto);          // sem \u00ea
        Assert.Equal("rascunho", lida.Estado);
        Assert.Equal(5, lida.Itens.Count);
        Assert.Equal(14, lida.Itens[0].Falas[0].Inicio);
        Assert.False(File.Exists(Path.Combine(_pasta, "conferencia.json.tmp")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ isto não é json")]
    [InlineData("{\"versao\": 2, \"itens\": []}")]
    public void ArquivoIlegivelOuDeVersaoFuturaNaoELido(string conteudo)
    {
        File.WriteAllText(Path.Combine(_pasta, "conferencia.json"), conteudo);
        Assert.Null(Conferencia.Ler(_pasta));
        Assert.Null(Conferencia.EstadoNoDisco(_pasta));
    }

    [Fact]
    public void AAtaDoRascunhoTemDuasListasESoDuas()
    {
        string md = Exemplo().Markdown(Nomes).Replace("\r\n", "\n");

        Assert.Equal("""
            **Resolvidos em reunião**

            - Corte de volume: 500 caixas por mês.

            **Pendentes**

            - Margem por cliente: Carla, hoje
            - Lista das lojas novas
            - Confirmar: O cálculo usa a média de três meses

            Próxima reunião: quinta, 23/10

            """.Replace("\r\n", "\n"), md);
    }

    [Fact]
    public void OPrazoComAvisoSoEntraDepoisDeVisto()
    {
        var c = Exemplo();
        c.Itens[2].Revisao = "aprovado";
        Assert.Contains("- Lista das lojas novas: 28/10/2026", c.Markdown(Nomes));
    }

    [Fact]
    public void SemNomeAAtaDizOLadoPelaEmpresa()
    {
        var c = Exemplo();
        c.Itens[2].Lado = "nosso";
        c.Itens[1].Responsavel = "";
        string md = c.Markdown(Nomes);

        Assert.Contains("- Margem por cliente: Acme Bebidas, hoje", md);
        Assert.Contains("- Lista das lojas novas: Casa", md);
        Assert.DoesNotContain("Casa", Exemplo().Markdown(NomesDosLados.Nenhum));
    }

    [Fact]
    public void ACopiaDosItensNaoDivideNadaComOsOriginais()
    {
        var c = Exemplo();
        var copia = c.CopiaDosItens();
        copia[0].Falas[0].Texto = "outro";
        Assert.Equal("Fechado, 500 caixas por mês.", c.Itens[0].Falas[0].Texto);
    }

    private static (AtaDeFormalizacao.Extracao, IReadOnlyList<string>, IReadOnlyList<AtaDeFormalizacao.Turno>) Conferida()
    {
        var turnos = AtaDeFormalizacao.Turnos(FormalizacaoDeExemplo.Segmentos());
        var (conf, obs) = AtaDeFormalizacao.Conferir(
            AtaDeFormalizacao.LerExtracao(FormalizacaoDeExemplo.Extracao), turnos, FormalizacaoDeExemplo.Contexto());
        return (conf, obs, turnos);
    }

    [Fact]
    public void ORascunhoLocalGuardaAFalaDeCadaItem()
    {
        var (conf, obs, turnos) = Conferida();
        var c = Conferencia.DoLocal(conf, AtaDeFormalizacao.LerEscrita(FormalizacaoDeExemplo.Escrita), obs, turnos,
            FormalizacaoDeExemplo.Contexto(), "qwen3-4b", DateTimeOffset.Parse("2026-10-21T12:10:00-03:00"));

        Assert.Equal(["i1", "i2", "i3", "i4"], c.Itens.Select(i => i.Id));
        Assert.Equal(("resolvido", "Corte de volume"), (c.Itens[0].Tipo, c.Itens[0].Tema));
        Assert.Equal((14d, 18d, "Bruno Teles"), (c.Itens[0].Falas[0].Inicio, c.Itens[0].Falas[0].Fim, c.Itens[0].Falas[0].Falante));
        Assert.Equal(("Carla", "hoje", "cliente"), (c.Itens[1].Responsavel, c.Itens[1].Prazo, c.Itens[1].Lado));
        Assert.Equal(("28/10/2026", ""), (c.Itens[2].Prazo, c.Itens[2].Lado));
        Assert.Contains(c.Itens[2].Avisos, a => a.Tipo == "prazo");
        // O que a escrita engoliu fica no registro, fora da ata, para a pessoa trazer de volta.
        Assert.Equal(("Cálculo", "retirado"), (c.Itens[3].Tema, c.Itens[3].Revisao));
        Assert.Contains(c.Itens[3].Avisos, a => a.Tipo == "escrita");
        Assert.Equal("quinta, 23/10", c.ProximaReuniao);
        Assert.Equal(4, c.Proposta.Count);
        Assert.Equal("local", c.EscritaPor);
    }

    [Fact]
    public async Task GerarAFormalizacaoEscreveORegistroEDerivaOsArquivos()
    {
        File.WriteAllText(Path.Combine(_pasta, "ata.md"), "ata velha\n");
        Exemplo().Salvar(_pasta);
        var dados = new ResultadoDaTranscricao { Duration = 54, Segments = FormalizacaoDeExemplo.Segmentos() };

        await GeracaoDeAta.GerarAsync(_pasta, ModelosDeAta.Buscar(AtaDeFormalizacao.Id)!, dados,
            FormalizacaoDeExemplo.Contexto() with { Casa = "Casa" }, (_, _, _, _, _) => throw new InvalidOperationException(),
            null, CancellationToken.None, FormatoDaAta.Classico, FormalizacaoDeExemplo.Abrir(), "qwen3-4b");

        var c = Conferencia.Ler(_pasta)!;
        Assert.Equal(("local", "qwen3-4b", "rascunho"), (c.EscritaPor, c.Modelo, c.Estado));
        Assert.Equal("ata velha\n", File.ReadAllText(Path.Combine(_pasta, "ata.anterior.md")));
        Assert.Equal(5, Conferencia.Ler(_pasta, Conferencia.ArquivoAnterior)!.Itens.Count);
        Assert.Equal(c.Markdown(new NomesDosLados("Acme Bebidas", "Casa")), File.ReadAllText(Path.Combine(_pasta, "ata.md")));
        Assert.Contains("Prazo fora da ata", File.ReadAllText(Path.Combine(_pasta, "ata.observacoes.md")));
        Assert.True(File.Exists(Path.Combine(_pasta, "ata.json")));
    }

    [Fact]
    public async Task GerarOutroTipoArquivaAConferencia()
    {
        Exemplo().Salvar(_pasta);
        var dados = new ResultadoDaTranscricao { Duration = 54, Segments = FormalizacaoDeExemplo.Segmentos() };
        GeracaoDeAta.Motor motor = (_, _, _, _, _) => Task.FromResult(new AtaGerada { Resumo = "x" });

        await GeracaoDeAta.GerarAsync(_pasta, ModelosDeAta.Buscar("cliente-update")!, dados,
            FormalizacaoDeExemplo.Contexto(), motor, null, CancellationToken.None);

        Assert.False(File.Exists(Path.Combine(_pasta, "conferencia.json")));
        Assert.True(File.Exists(Path.Combine(_pasta, "conferencia.anterior.json")));
    }

    [Fact]
    public void DerivarComManterDataNaoMexeNaDataDoAtaMd()
    {
        string md = Path.Combine(_pasta, "ata.md");
        File.WriteAllText(md, "x");
        var antes = new DateTime(2026, 10, 21, 15, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(md, antes);

        ArquivosDaAta.Derivar(_pasta, Exemplo(), Nomes, manterData: true);

        Assert.Equal(antes, File.GetLastWriteTimeUtc(md));
        Assert.StartsWith("**Resolvidos em reunião**", File.ReadAllText(md));
    }

    [Fact]
    public void PessoaDeLadoDesconhecidoDeixaOPendenteSemLado()
    {
        // Sem e-mail na agenda não se sabe o lado, e a ata não inventa um: o
        // pendente fica sem lado, e é isso que impede concluir sem a pessoa ver.
        var ctx = FormalizacaoDeExemplo.Contexto() with
        {
            Pessoas = [new Pessoa("Carla Nunes", null, null)],
        };
        var turnos = AtaDeFormalizacao.Turnos(FormalizacaoDeExemplo.Segmentos());
        var (conf, obs) = AtaDeFormalizacao.Conferir(
            AtaDeFormalizacao.LerExtracao(FormalizacaoDeExemplo.Extracao), turnos, ctx);

        var c = Conferencia.DoLocal(conf, AtaDeFormalizacao.LerEscrita(FormalizacaoDeExemplo.Escrita), obs, turnos,
            ctx, "", DateTimeOffset.Parse("2026-10-21T12:10:00-03:00"));

        Assert.Equal(("Carla", ""), (c.Itens[1].Responsavel, c.Itens[1].Lado));
        Assert.Contains(RevisaoDaAta.Bloqueios(c), b => b.Contains("Margem por cliente") && b.Contains("sem lado"));
    }

    [Fact]
    public void OsIdsContinuamDeOndeAConferenciaAnteriorParou()
    {
        var anterior = Exemplo();                        // i1..i5
        var nova = Exemplo();
        nova.Proposta = nova.CopiaDosItens();

        nova.ContinuarOsIdsDe(anterior);

        Assert.Equal(["i6", "i7", "i8", "i9", "i10"], nova.Itens.Select(i => i.Id));
        Assert.Equal(["i6", "i7", "i8", "i9", "i10"], nova.Proposta.Select(i => i.Id));
        nova.ContinuarOsIdsDe(null);                     // sem anterior, nada muda
        Assert.Equal("i6", nova.Itens[0].Id);
    }

    [Fact]
    public async Task RefazerAFormalizacaoNaoReaproveitaId()
    {
        Exemplo().Salvar(_pasta);                        // i1..i5 no disco
        var dados = new ResultadoDaTranscricao { Duration = 54, Segments = FormalizacaoDeExemplo.Segmentos() };
        await GeracaoDeAta.GerarAsync(_pasta, ModelosDeAta.Buscar(AtaDeFormalizacao.Id)!, dados,
            FormalizacaoDeExemplo.Contexto(), (_, _, _, _, _) => throw new InvalidOperationException(),
            null, CancellationToken.None, FormatoDaAta.Classico, FormalizacaoDeExemplo.Abrir());

        Assert.Equal(["i6", "i7", "i8", "i9"], Conferencia.Ler(_pasta)!.Itens.Select(i => i.Id));
    }
}
