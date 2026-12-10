using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>O arquivo do que acontece fora de reunião, por projeto.</summary>
public sealed class ArquivoDoProjetoTests : IDisposable
{
    private readonly string _raiz = Directory.CreateTempSubdirectory("projeto-arq").FullName;
    public void Dispose() => Directory.Delete(_raiz, recursive: true);

    [Theory]
    [InlineData("Acme Bebidas", "Portal de Pedidos", "acme-bebidas--portal-de-pedidos.json")]
    [InlineData("acme bebidas ", "PORTAL  de Pedidos", "acme-bebidas--portal-de-pedidos.json")]
    [InlineData("A/B Testes", "Operação: São Paulo", "a-b-testes--operacao-sao-paulo.json")]
    [InlineData("", "", "sem-nome--sem-nome.json")]
    public void ONomeDoArquivoEUmSoParaOMesmoProjeto(string cliente, string projeto, string esperado) =>
        Assert.Equal(Path.Combine(_raiz, "_projetos", esperado), ArquivoDoProjeto.Caminho(_raiz, cliente, projeto));

    [Fact]
    public void SalvaLeEIlegivelViraVazio()
    {
        var a = ArquivoDoProjeto.Ler(_raiz, "Acme Bebidas", "Portal de Pedidos");
        Assert.Empty(a.Acontecimentos);
        a.Acontecimentos.Add(new() { Em = "2026-10-27T09:00:00-03:00", Reuniao = "2026-10-21_11-30-00",
                                     Item = "i2", Tipo = "concluida" });
        a.Salvar(_raiz);

        Assert.Single(ArquivoDoProjeto.Ler(_raiz, "acme bebidas", "portal de pedidos").Acontecimentos);
        File.WriteAllText(ArquivoDoProjeto.Caminho(_raiz, "Acme Bebidas", "Portal de Pedidos"), "{ quebrado");
        Assert.Empty(ArquivoDoProjeto.Ler(_raiz, "Acme Bebidas", "Portal de Pedidos").Acontecimentos);
    }

    [Fact]
    public void TentarLerSoChamaDeIlegivelOQueNaoEDoNossoFormato()
    {
        string caminho = ArquivoDoProjeto.Caminho(_raiz, "Acme Bebidas", "Portal de Pedidos");
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);

        Assert.True(ArquivoDoProjeto.TentarLer(caminho, out var ausente));   // não existir não é ilegível
        Assert.Null(ausente);

        File.WriteAllText(caminho, "{ quebrado");
        Assert.False(ArquivoDoProjeto.TentarLer(caminho, out _));
        File.WriteAllText(caminho, """{ "versao": 9, "cliente": "x" }""");   // de uma versão mais nova
        Assert.False(ArquivoDoProjeto.TentarLer(caminho, out _));
        File.WriteAllText(caminho, "[1, 2]");                                // JSON são, tipo errado
        Assert.False(ArquivoDoProjeto.TentarLer(caminho, out _));
    }

    [Fact]
    public void ArquivoPresoPorOutroProcessoNaoViraIlegivelMasLerSegueNaoLancando()
    {
        var a = ArquivoDoProjeto.Ler(_raiz, "Acme Bebidas", "Portal de Pedidos");
        a.Acontecimentos.Add(new() { Em = "2026-10-27T09:00:00-03:00", Reuniao = "2026-10-21_11-30-00", Item = "i2", Tipo = "concluida" });
        a.Salvar(_raiz);
        string caminho = ArquivoDoProjeto.Caminho(_raiz, "Acme Bebidas", "Portal de Pedidos");

        using (new FileStream(caminho, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            // O arquivo é são: quem apagaria a origem depois de ler (a junção) recebe o erro de E/S,
            // e não um "ilegível" que o mandaria para .nao-lido-*.
            Assert.ThrowsAny<IOException>(() => ArquivoDoProjeto.TentarLer(caminho, out _));
            // Para mostrar, preso é como vazio, como sempre foi.
            Assert.Empty(ArquivoDoProjeto.Ler(_raiz, "Acme Bebidas", "Portal de Pedidos").Acontecimentos);
        }
        Assert.Single(ArquivoDoProjeto.Ler(_raiz, "Acme Bebidas", "Portal de Pedidos").Acontecimentos);
    }

    [Fact]
    public void QuandoAReuniaoMudaDeProjetoOsAcontecimentosDelaVaoJunto()
    {
        var de = ArquivoDoProjeto.Ler(_raiz, "Acme Bebidas", "Portal de Pedidos");
        de.Acontecimentos.Add(new() { Em = "2026-10-27T09:00:00-03:00", Reuniao = "2026-10-21_11-30-00", Item = "i2", Tipo = "concluida" });
        de.Acontecimentos.Add(new() { Em = "2026-10-27T09:05:00-03:00", Reuniao = "2026-10-14_11-30-00", Item = "i1", Tipo = "nota", Texto = "fica" });
        de.Salvar(_raiz);

        ArquivoDoProjeto.MoverAcontecimentos(_raiz, ("Acme Bebidas", "Portal de Pedidos"),
                                             ("Acme Bebidas", "Aplicativo"), "2026-10-21_11-30-00");

        Assert.Equal("fica", Assert.Single(ArquivoDoProjeto.Ler(_raiz, "Acme Bebidas", "Portal de Pedidos").Acontecimentos).Texto);
        Assert.Equal("i2", Assert.Single(ArquivoDoProjeto.Ler(_raiz, "Acme Bebidas", "Aplicativo").Acontecimentos).Item);
    }
}
