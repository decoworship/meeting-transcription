using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Envio;
using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>O painel do projeto que outras pessoas leem, sem o PulseMeet.</summary>
public sealed class PainelCompartilhadoTests : IDisposable
{
    private readonly string _raiz = Directory.CreateTempSubdirectory("painel-testes").FullName;
    public void Dispose() => Directory.Delete(_raiz, recursive: true);

    private static readonly NomesDosLados Nomes = new("Acme Bebidas", "Casa");
    private static readonly DateTimeOffset Agora = DateTimeOffset.Parse("2026-10-30T09:15:00-03:00");

    private static RegistroDoProjeto Registro(Action<ArquivoDoProjeto>? mexer = null)
    {
        var a = new ArquivoDoProjeto { Cliente = "Acme Bebidas", Projeto = "Portal de Pedidos" };
        mexer?.Invoke(a);
        return RegistroDoProjeto.Montar(ProjetoDeExemplo.Atas(), a);
    }

    [Fact]
    public void OPainelTrazAsAbertasPorLadoEAvisaQueEReescrito()
    {
        string html = PainelCompartilhado.Html(Registro(), "Acme Bebidas", "Portal de Pedidos", Nomes, Agora);

        Assert.StartsWith("<!doctype html>", html);
        Assert.Contains("Pendências — Acme Bebidas › Portal de Pedidos", html);
        Assert.Contains("Atualizado em 30/10/2026 às 09:15 pelo PulseMeet.", html);
        Assert.Contains("o que for mudado aqui se perde", html);
        Assert.Contains("A reunião de 28/10 ainda não foi conferida; este painel vai até 21/10.", html);
        Assert.Contains("vencida há 7 dias", html);
        Assert.Contains("sem data", html);
        Assert.True(html.IndexOf("Acme Bebidas</h2>") < html.IndexOf("Casa</h2>"));
        Assert.Contains("Montar o painel de ruptura", html);          // concluída há menos de 30 dias
        Assert.DoesNotContain("Só no rascunho", html);
    }

    [Fact]
    public void SemAtaConferidaOPainelDizQueAindaNaoHaNadaEmVezDeParecerVazio()
    {
        var soRascunho = ProjetoDeExemplo.Atas().Where(a => a.Reuniao == ProjetoDeExemplo.R3);
        var r = RegistroDoProjeto.Montar(soRascunho, new ArquivoDoProjeto());

        string html = PainelCompartilhado.Html(r, "Acme Bebidas", "Portal de Pedidos", Nomes, Agora);

        Assert.Contains("Este projeto ainda não tem ata conferida.", html);
    }

    [Fact]
    public void NotaInternaEFalaCitadaNaoSaemEOTextoVaiEscapado()
    {
        var r = Registro(a =>
        {
            a.Acontecimentos.Add(new() { Em = "2026-10-27T09:00:00-03:00", Reuniao = ProjetoDeExemplo.R1, Item = "i2",
                                         Tipo = "nota", Texto = "segredo interno" });
            a.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Rever <script>alert(1)</script> & \"aspas\"",
                                Lado = "nosso", CriadoEm = "2026-10-20T09:00:00-03:00" });
        });

        string html = PainelCompartilhado.Html(r, "Acme Bebidas", "Portal de Pedidos", Nomes, Agora);

        Assert.DoesNotContain("segredo interno", html);
        Assert.DoesNotContain("fala de", html);
        Assert.DoesNotContain("<script>alert", html);
        Assert.Contains("Rever &lt;script&gt;alert(1)&lt;/script&gt; &amp; &quot;aspas&quot;", html);
        Assert.DoesNotContain("http", html);                          // nada de fora
    }

    [Fact]
    public void APlanilhaAbreTemUmaLinhaPorPendenciaEEstaBemFormada()
    {
        string destino = Path.Combine(_raiz, "painel.xlsx");
        var r = Registro(a => a.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Rever <b> & \"aspas\"",
                                                  Lado = "nosso", CriadoEm = "2026-10-20T09:00:00-03:00" }));

        PainelCompartilhado.Xlsx(r, Nomes, Agora, destino);

        using var zip = System.IO.Compression.ZipFile.OpenRead(destino);
        Assert.Equal(["[Content_Types].xml", "_rels/.rels", "xl/_rels/workbook.xml.rels", "xl/workbook.xml", "xl/worksheets/sheet1.xml"],
                     zip.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal));

        using var leitor = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var folha = System.Xml.Linq.XDocument.Parse(leitor.ReadToEnd());        // bem formada, ou lança
        var linhas = folha.Descendants().Where(e => e.Name.LocalName == "row").ToList();

        Assert.Equal(2 + 4, linhas.Count);                                      // aviso, títulos, 2 do cliente, 2 nossas
        string[] Celulas(int i) => [.. linhas[i].Descendants().Where(e => e.Name.LocalName == "t").Select(e => e.Value)];
        Assert.Equal(["Lado", "O que", "Responsável", "Prazo", "Data do prazo", "Situação", "Desde", "Cobrada em"], Celulas(1));
        Assert.Equal(["Acme Bebidas", "Enviar a base atualizada", "Carla", "sexta", "23/10/2026", "vencida há 7 dias", "14/10/2026", "2"], Celulas(2));
        Assert.Contains("Rever <b> & \"aspas\"", linhas.SelectMany(l => l.Descendants()).Select(e => e.Value));
    }

    private void GravarOProjeto()
    {
        foreach (var a in ProjetoDeExemplo.Atas())
        {
            string pasta = AcervoTests.Gravar(_raiz, a.Reuniao, a.Titulo, cliente: "Acme Bebidas",
                                              projeto: "Portal de Pedidos", ata: "x");
            a.Conferencia!.Salvar(pasta);
        }
    }

    [Fact]
    public void AtualizarEscreveOsDoisArquivosComONomeDoProjeto()
    {
        GravarOProjeto();
        string destino = Directory.CreateDirectory(Path.Combine(_raiz, "_saida")).FullName;

        Assert.True(PainelCompartilhado.Atualizar(_raiz, "Acme Bebidas", "Portal de Pedidos", destino, Nomes, Agora));

        Assert.Equal(["Pendências - Acme Bebidas - Portal de Pedidos.html", "Pendências - Acme Bebidas - Portal de Pedidos.xlsx"],
                     Directory.GetFiles(destino).Select(Path.GetFileName).Order());
        Assert.Equal("Pendências - A-B Testes - Operação- SP", PainelCompartilhado.NomeBase("A/B Testes", "Operação: SP"));
    }

    [Fact]
    public void SemPastaOuComArquivoTravadoNaoLancaENaoEscreve()
    {
        GravarOProjeto();
        Assert.False(PainelCompartilhado.Atualizar(_raiz, "Acme Bebidas", "Portal de Pedidos", null, Nomes, Agora));
        Assert.False(PainelCompartilhado.Atualizar(_raiz, "Acme Bebidas", "Portal de Pedidos",
                                                   Path.Combine(_raiz, "não-existe"), Nomes, Agora));

        string destino = Directory.CreateDirectory(Path.Combine(_raiz, "_saida")).FullName;
        // Um diretório no lugar do arquivo: não dá para trocar, como um .xlsx aberto no Excel.
        Directory.CreateDirectory(Path.Combine(destino, "Pendências - Acme Bebidas - Portal de Pedidos.xlsx"));
        Assert.False(PainelCompartilhado.Atualizar(_raiz, "Acme Bebidas", "Portal de Pedidos", destino, Nomes, Agora));
    }
}
