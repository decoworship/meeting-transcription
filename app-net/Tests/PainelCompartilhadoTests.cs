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
}
