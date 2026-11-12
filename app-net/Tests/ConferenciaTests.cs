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
}
