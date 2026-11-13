using MeetingApp.Nucleo;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>
/// Os parâmetros por tipo de reunião (dono, 13/11/2026): o tipo herda tudo do
/// projeto e sobrepõe só o que escolheu — a Diária com a ata de daily, a Semanal
/// com a formalização.
/// </summary>
public sealed class PreferenciasDoTipoTests : IDisposable
{
    private readonly string _raiz = Directory.CreateTempSubdirectory("prefs-tipo").FullName;
    public void Dispose() => Directory.Delete(_raiz, recursive: true);

    private Projetos Cadastro()
    {
        var p = new Projetos(Path.Combine(_raiz, "projects.json"));
        p.Salvar("Vivo", "Faturamento B2B", new PreferenciasDoProjeto
            { Language = "pt", TipoDeAta = "cliente-update", InitialPrompt = "Sherlock, B2B", Diarization = true });
        return p;
    }

    [Fact]
    public void OTipoHerdaDoProjetoESobrepoeSoOQueEscolheu()
    {
        var p = Cadastro();
        p.SalvarTipo("Vivo", "Faturamento B2B", "Semanal", new PreferenciasDoProjeto { TipoDeAta = "formalizacao" });

        var semanal = p.Preferencias("Vivo", "Faturamento B2B", "semanal")!;   // sem olhar caixa
        Assert.Equal(("formalizacao", "pt", true, "Sherlock, B2B"),
                     (semanal.TipoDeAta, semanal.Language, semanal.Diarization, semanal.InitialPrompt));
        Assert.Equal("cliente-update", p.Preferencias("Vivo", "Faturamento B2B", "Diária")!.TipoDeAta);
        Assert.Equal("cliente-update", p.Preferencias("Vivo", "Faturamento B2B", null)!.TipoDeAta);
    }

    [Fact]
    public void OProjetoGuardaOsTiposSemPerdelosAoSalvarAsPreferenciasDele()
    {
        var p = Cadastro();
        p.SalvarTipo("Vivo", "Faturamento B2B", "Semanal", new PreferenciasDoProjeto { TipoDeAta = "formalizacao" });
        p.Salvar("Vivo", "Faturamento B2B", new PreferenciasDoProjeto { Language = "en" });

        var relido = new Projetos(Path.Combine(_raiz, "projects.json"));
        Assert.Equal(["Semanal"], relido.ListarTipos("Vivo", "Faturamento B2B"));
        Assert.Equal("formalizacao", relido.PreferenciasDoTipo("Vivo", "Faturamento B2B", "Semanal")!.TipoDeAta);
        Assert.Equal("en", relido.Preferencias("Vivo", "Faturamento B2B", "Semanal")!.Language);
    }

    [Fact]
    public void VoltarAoDoProjetoLimpaASobreposicao()
    {
        var p = Cadastro();
        p.SalvarTipo("Vivo", "Faturamento B2B", "Semanal", new PreferenciasDoProjeto { TipoDeAta = "formalizacao", Language = "en" });
        p.SalvarTipo("Vivo", "Faturamento B2B", "Semanal", new PreferenciasDoProjeto { TipoDeAta = "" });

        var s = p.PreferenciasDoTipo("Vivo", "Faturamento B2B", "Semanal")!;
        Assert.Equal((null, "en"), (s.TipoDeAta, s.Language));
        Assert.Equal("cliente-update", p.Preferencias("Vivo", "Faturamento B2B", "Semanal")!.TipoDeAta);
    }

    [Fact]
    public void RenomearOProjetoLevaOsTipos()
    {
        var p = Cadastro();
        p.SalvarTipo("Vivo", "Faturamento B2B", "Semanal", new PreferenciasDoProjeto { TipoDeAta = "formalizacao" });
        p.RenomearProjeto("Vivo", "Faturamento B2B", "Faturamento");
        Assert.Equal("formalizacao", p.Preferencias("Vivo", "Faturamento", "Semanal")!.TipoDeAta);
    }
}
