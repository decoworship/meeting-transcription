using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>
/// O estado de um projeto em andamento, proposto pelo Claude e aceito pela pessoa
/// numa tela só (dono, 13/11/2026: projetos que rodam há muito tempo).
/// </summary>
public sealed class EstadoPropostoTests : IDisposable
{
    private readonly string _raiz = Directory.CreateTempSubdirectory("estado-proposto").FullName;
    public void Dispose() => Directory.Delete(_raiz, recursive: true);

    private static readonly DateTimeOffset T = DateTimeOffset.Parse("2026-11-13T10:00:00-03:00");

    private EstadoPropostoDoProjeto Proposta() => new()
    {
        Cliente = "Acme Bebidas", Projeto = "Portal de Pedidos", CriadaEm = T.ToString("o"),
        Itens =
        [
            new() { Tipo = "pendente", Texto = "Enviar a base atualizada", Lado = "cliente", Responsavel = "Carla",
                    Estado = "aberta", Desde = "2026-09-02", Reuniao = "2026-09-02_10-00-00",
                    Falas = [new() { Inicio = 60, Fim = 64, Falante = "Diego Prado", Texto = "Carla, manda a base?" }] },
            new() { Tipo = "pendente", Texto = "Montar o painel de ruptura", Lado = "nosso", Estado = "concluida",
                    Desde = "2026-08-20", FechouEm = "2026-09-09" },
            new() { Tipo = "resolvido", Tema = "Corte", Texto = "400 caixas por mês.", Estado = "vigente", Desde = "2026-09-02" },
            new() { Tipo = "pendente", Texto = "Item que a pessoa recusa", Lado = "nosso", Estado = "aberta", Desde = "2026-09-02" },
        ],
    };

    [Fact]
    public void SalvaELeAPropostaAoLadoDoArquivoDoProjetoSemTocarNele()
    {
        Proposta().Salvar(_raiz);

        Assert.Equal(4, EstadoPropostoDoProjeto.Ler(_raiz, "acme bebidas", "portal de pedidos")!.Itens.Count);
        Assert.False(File.Exists(ArquivoDoProjeto.Caminho(_raiz, "Acme Bebidas", "Portal de Pedidos")));
        Assert.EndsWith(".proposta-do-claude.json", EstadoPropostoDoProjeto.Caminho(_raiz, "Acme Bebidas", "Portal de Pedidos"));
    }

    [Fact]
    public void AceitarOsMarcadosViraItensDoClaudeNaDataEmQueNasceramEOEntregueJaConcluido()
    {
        Proposta().Salvar(_raiz);

        int aceitos = EstadoPropostoDoProjeto.Aceitar(_raiz, "Acme Bebidas", "Portal de Pedidos", [0, 1, 2], T);

        Assert.Equal(3, aceitos);
        Assert.Null(EstadoPropostoDoProjeto.Ler(_raiz, "Acme Bebidas", "Portal de Pedidos"));   // a proposta some
        var r = RegistroDoProjeto.Montar([], ArquivoDoProjeto.Ler(_raiz, "Acme Bebidas", "Portal de Pedidos"));

        var base_ = r.Itens.Single(i => i.Texto == "Enviar a base atualizada");
        Assert.Equal(("claude", "aberta", new DateTime(2026, 9, 2)), (base_.Origem, base_.Estado, base_.NasceuEm));
        Assert.Equal("2026-09-02_10-00-00", base_.Historia[0].Reuniao);          // o atalho e o Ouvir
        Assert.Equal("Carla, manda a base?", base_.Historia[0].Falas[0].Texto);

        var painel = r.Itens.Single(i => i.Texto == "Montar o painel de ruptura");
        Assert.Equal(("concluida", new DateTime(2026, 9, 9, 23, 59, 59)), (painel.Estado, painel.FechouEm));
        Assert.Equal("vigente", r.Itens.Single(i => i.Tipo == "decisao").Estado);
        Assert.DoesNotContain(r.Itens, i => i.Texto == "Item que a pessoa recusa");
    }

    [Fact]
    public void AceitarNadaOuDescartarApagaAPropostaENaoMexeNoProjeto()
    {
        Proposta().Salvar(_raiz);
        EstadoPropostoDoProjeto.Descartar(_raiz, "Acme Bebidas", "Portal de Pedidos");
        Assert.Null(EstadoPropostoDoProjeto.Ler(_raiz, "Acme Bebidas", "Portal de Pedidos"));
        Assert.Throws<InvalidOperationException>(() =>
            EstadoPropostoDoProjeto.Aceitar(_raiz, "Acme Bebidas", "Portal de Pedidos", [0], T));
        EstadoPropostoDoProjeto.Descartar(_raiz, "Acme Bebidas", "Portal de Pedidos");   // não reclama
    }

    [Fact]
    public void OsItensAceitosContinuamOsIdsDoProjeto()
    {
        var a = ArquivoDoProjeto.Ler(_raiz, "Acme Bebidas", "Portal de Pedidos");
        a.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Já estava", Lado = "nosso", CriadoEm = "2026-08-01T09:00:00-03:00" });
        a.Salvar(_raiz);
        Proposta().Salvar(_raiz);

        EstadoPropostoDoProjeto.Aceitar(_raiz, "Acme Bebidas", "Portal de Pedidos", [0, 2], T);

        Assert.Equal(["m1", "m2", "m3"], ArquivoDoProjeto.Ler(_raiz, "Acme Bebidas", "Portal de Pedidos").Itens.Select(i => i.Id));
    }
}
