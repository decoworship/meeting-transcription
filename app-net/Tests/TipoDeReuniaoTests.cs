using MeetingApp.Nucleo;
using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>
/// O tipo de reunião no vínculo — cliente › projeto › tipo — e juntar projetos que
/// eram tipos disfarçados (dono, 13/11/2026: "Faturamento B2B" e "Faturamento B2B
/// semanal" são um projeto só, com duas reuniões diferentes).
/// </summary>
public sealed class TipoDeReuniaoTests : IDisposable
{
    private readonly string _raiz = Directory.CreateTempSubdirectory("tipo-reuniao").FullName;
    public void Dispose() => Directory.Delete(_raiz, recursive: true);

    [Fact]
    public void OTipoMandaNaSerieEPassaPorCimaDaAgenda()
    {
        string pasta = AcervoTests.Gravar(_raiz, "2026-10-21_11-30-00", "Sherlock Diário", cliente: "Vivo", projeto: "Faturamento B2B");
        Assert.StartsWith("titulo:", SerieDaReuniao.Ler(pasta)!.Chave);

        new DadosDaReuniao { Cliente = "Vivo", Projeto = "Faturamento B2B", Tipo = "Diária" }.Salvar(pasta);

        Assert.Equal(("tipo:diaria", "Diária"), (SerieDaReuniao.Ler(pasta)!.Chave, SerieDaReuniao.Ler(pasta)!.Nome));
        Assert.Equal("Diária", DadosDaReuniao.Ler(pasta).Tipo);
    }

    [Fact]
    public void ReunioesDoMesmoTipoSaoUmaSerieMesmoComTitulosDiferentes()
    {
        var atas = ProjetoDeExemplo.Atas();
        atas[0] = atas[0] with { Serie = new SerieDaReuniao("tipo:semanal", "Semanal") };
        atas[1] = atas[1] with { Serie = new SerieDaReuniao("tipo:semanal", "Semanal") };
        // Mesmo título de uma reunião com tipo, mas sem tipo: não se junta a ela.
        atas[2] = atas[2] with { Serie = SerieDaReuniao.De(null, "Semanal") };

        var r = RegistroDoProjeto.Montar(atas, new ArquivoDoProjeto());

        Assert.Equal(2, r.Series.Single(s => s.Chave == "tipo:semanal").Reunioes);
        Assert.Equal(2, r.Series.Count);
    }

    [Fact]
    public void JuntarLevaAsReunioesComOTipoEOQueAconteceuForaDeReuniao()
    {
        string a = AcervoTests.Gravar(_raiz, "2026-10-14_10-00-00", "Semanal", cliente: "Vivo", projeto: "Faturamento B2B semanal");
        string b = AcervoTests.Gravar(_raiz, "2026-10-21_10-00-00", "Semanal", cliente: "vivo", projeto: "faturamento b2b SEMANAL");
        string c = AcervoTests.Gravar(_raiz, "2026-10-22_09-00-00", "Diária", cliente: "Vivo", projeto: "Faturamento B2B");
        new DadosDaReuniao { Cliente = "Vivo", Projeto = "Faturamento B2B semanal", Tipo = "Comitê" }.Salvar(b);

        var origem = ArquivoDoProjeto.Ler(_raiz, "Vivo", "Faturamento B2B semanal");
        origem.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Da semanal", Lado = "nosso", CriadoEm = "2026-10-01T09:00:00-03:00" });
        origem.Acontecimentos.Add(new() { Em = "2026-10-02T09:00:00-03:00", Reuniao = "", Item = "m1", Tipo = "nota", Texto = "nota da m1" });
        origem.Salvar(_raiz);
        var destino = ArquivoDoProjeto.Ler(_raiz, "Vivo", "Faturamento B2B");
        destino.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Da diária", Lado = "nosso", CriadoEm = "2026-10-01T09:00:00-03:00" });
        destino.Salvar(_raiz);

        var cadastro = new Projetos(Path.Combine(_raiz, "projects.json"));
        cadastro.Salvar("Vivo", "Faturamento B2B semanal", new PreferenciasDoProjeto { InitialPrompt = "Sherlock, Kenan" });
        cadastro.Salvar("Vivo", "Faturamento B2B", new PreferenciasDoProjeto { InitialPrompt = "Sherlock, B2B" });

        int movidas = JuncaoDeProjetos.Juntar(_raiz, cadastro, ("Vivo", "Faturamento B2B semanal"), ("Vivo", "Faturamento B2B"), "Semanal");

        Assert.Equal(2, movidas);
        Assert.Equal(("Faturamento B2B", "Semanal"), (DadosDaReuniao.Ler(a).Projeto, DadosDaReuniao.Ler(a).Tipo));
        Assert.Equal("Comitê", DadosDaReuniao.Ler(b).Tipo);                  // quem já tinha tipo fica com ele
        Assert.Null(DadosDaReuniao.Ler(c).Tipo);                             // a do destino não muda

        var junto = ArquivoDoProjeto.Ler(_raiz, "Vivo", "Faturamento B2B");
        Assert.Equal(["m1", "m2"], junto.Itens.Select(i => i.Id));            // o m1 da origem virou m2
        Assert.Equal(("m2", "nota da m1"), (junto.Acontecimentos[0].Item, junto.Acontecimentos[0].Texto));
        Assert.False(File.Exists(ArquivoDoProjeto.Caminho(_raiz, "Vivo", "Faturamento B2B semanal")));

        Assert.DoesNotContain("Faturamento B2B semanal", cadastro.ListarProjetos("Vivo"));
        Assert.Equal("Sherlock, B2B, Kenan", cadastro.Preferencias("Vivo", "Faturamento B2B")!.InitialPrompt);
    }

    [Fact]
    public void JuntarUmProjetoNeleMesmoERecusado()
    {
        var cadastro = new Projetos(Path.Combine(_raiz, "projects.json"));
        Assert.Throws<InvalidOperationException>(() =>
            JuncaoDeProjetos.Juntar(_raiz, cadastro, ("Vivo", "B2B"), ("vivo", "b2b"), null));
    }

    [Fact]
    public void JuntarFazOsParametrosDaOrigemViraremOsDoTipo()
    {
        AcervoTests.Gravar(_raiz, "2026-10-14_10-00-00", "Daily", cliente: "Algar", projeto: "Agentes (Interno)");
        var cadastro = new Projetos(Path.Combine(_raiz, "projects.json"));
        cadastro.Salvar("Algar", "Agentes (Interno)", new PreferenciasDoProjeto { TipoDeAta = "daily", Language = "pt" });
        cadastro.Salvar("Algar", "Agentes", new PreferenciasDoProjeto { TipoDeAta = "formalizacao", Language = "pt" });

        JuncaoDeProjetos.Juntar(_raiz, cadastro, ("Algar", "Agentes (Interno)"), ("Algar", "Agentes"), "Interno");

        var doTipo = cadastro.PreferenciasDoTipo("Algar", "Agentes", "Interno")!;
        Assert.Equal(("daily", null), (doTipo.TipoDeAta, doTipo.Language));     // só o que era diferente
        Assert.Equal("formalizacao", cadastro.Preferencias("Algar", "Agentes", null)!.TipoDeAta);
    }

    [Fact]
    public void ArquivoPresoNaJuncaoDaMensagemEmPortuguesEJuntarDeNovoTerminaSemDuplicar()
    {
        string a = AcervoTests.Gravar(_raiz, "2026-10-14_10-00-00", "A", cliente: "Vivo", projeto: "Faturamento B2B semanal");
        var origem = ArquivoDoProjeto.Ler(_raiz, "Vivo", "Faturamento B2B semanal");
        origem.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Da semanal", Lado = "nosso", CriadoEm = "2026-10-01T09:00:00-03:00" });
        origem.Salvar(_raiz);
        var cadastro = new Projetos(Path.Combine(_raiz, "projects.json"));
        cadastro.Salvar("Vivo", "Faturamento B2B semanal", new PreferenciasDoProjeto { InitialPrompt = "Kenan" });
        cadastro.Salvar("Vivo", "Faturamento B2B", new PreferenciasDoProjeto { InitialPrompt = "B2B" });
        string caminho = ArquivoDoProjeto.Caminho(_raiz, "Vivo", "Faturamento B2B semanal");

        using (new FileStream(caminho, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var e = Assert.Throws<InvalidOperationException>(() =>
                JuncaoDeProjetos.Juntar(_raiz, cadastro, ("Vivo", "Faturamento B2B semanal"), ("Vivo", "Faturamento B2B"), "Semanal"));
            Assert.Equal(JuncaoDeProjetos.ArquivoEmUso, e.Message);   // em português, e não o texto cru do .NET
        }
        Assert.Contains("Faturamento B2B semanal", cadastro.ListarProjetos("Vivo"));   // o cadastro não mudou

        JuncaoDeProjetos.Juntar(_raiz, cadastro, ("Vivo", "Faturamento B2B semanal"), ("Vivo", "Faturamento B2B"), "Semanal");

        Assert.Equal(["Da semanal"], ArquivoDoProjeto.Ler(_raiz, "Vivo", "Faturamento B2B").Itens.Select(i => i.Texto));
        Assert.False(File.Exists(caminho));
        Assert.DoesNotContain("Faturamento B2B semanal", cadastro.ListarProjetos("Vivo"));
        Assert.Equal("Faturamento B2B", DadosDaReuniao.Ler(a).Projeto);
    }
}
