using System.Text.Json.Nodes;
using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>
/// A série de uma reunião dentro do projeto: a reunião recorrente da agenda, achada
/// pelo que o meta.json já guarda (resposta do dono, 13/11/2026).
/// </summary>
public sealed class SerieDaReuniaoTests : IDisposable
{
    private readonly string _raiz = Directory.CreateTempSubdirectory("serie").FullName;
    public void Dispose() => Directory.Delete(_raiz, recursive: true);

    [Theory]
    [InlineData("2rfkska8ovq_20261110T130000Z", "[Agentes] Sprint semanal", "evento:2rfkska8ovq")]
    [InlineData("2rfkska8ovq_20261117T130000Z", "Sprint semanal (remarcada)", "evento:2rfkska8ovq")]
    [InlineData("abc123_20261110", "Dia inteiro", "evento:abc123")]
    [InlineData("eventoavulso123", "Semanal  -  Beegol ", "titulo:semanal - beegol")]
    [InlineData(null, "Semanal - Beegol", "titulo:semanal - beegol")]
    [InlineData(null, "Sémanal – BEEGOL", "titulo:semanal – beegol")]
    public void ASerieSaiDoEventoRecorrenteOuDoTitulo(string? evento, string titulo, string chave) =>
        Assert.Equal(chave, SerieDaReuniao.De(evento, titulo)!.Chave);

    [Fact]
    public void SemEventoRecorrenteESemTituloAReuniaoEAvulsa() =>
        Assert.Null(SerieDaReuniao.De("avulso", "  "));

    [Fact]
    public void LeDoMetaJsonENuncaLanca()
    {
        string pasta = Path.Combine(_raiz, "r1");
        Directory.CreateDirectory(pasta);
        File.WriteAllText(Path.Combine(pasta, "meta.json"), new JsonObject
        {
            ["meeting"] = new JsonObject { ["title"] = "Semanal", ["calendar_event_id"] = "ser1_20261021T143000Z" },
        }.ToJsonString());

        Assert.Equal(("evento:ser1", "Semanal"), (SerieDaReuniao.Ler(pasta)!.Chave, SerieDaReuniao.Ler(pasta)!.Nome));
        File.WriteAllText(Path.Combine(pasta, "meta.json"), "{ quebrado");
        Assert.Null(SerieDaReuniao.Ler(pasta));
        Assert.Null(SerieDaReuniao.Ler(Path.Combine(_raiz, "nao-existe")));
    }

    [Fact]
    public void ORegistroDizASerieDeCadaItemEAsSeriesDoProjeto()
    {
        var diaria = new SerieDaReuniao("evento:diaria", "Sherlock Diário");
        var semanal = new SerieDaReuniao("evento:semanal", "Reunião Semanal");
        var atas = ProjetoDeExemplo.Atas();
        atas[0] = atas[0] with { Serie = semanal };
        atas[1] = atas[1] with { Serie = diaria };
        atas[2] = atas[2] with { Serie = new SerieDaReuniao("evento:diaria", "Sherlock Diário – Status") };

        var r = RegistroDoProjeto.Montar(atas, new ArquivoDoProjeto());

        // A pendência nasceu na semanal e foi cobrada na diária: é uma só, da semanal.
        Assert.Equal("evento:semanal", r.Achar($"{ProjetoDeExemplo.R1}#i2")!.Serie);
        Assert.Equal("evento:diaria", r.Achar($"{ProjetoDeExemplo.R2}#i4")!.Serie);
        // A diária tem duas reuniões e vem primeiro, com o título da mais recente.
        Assert.Equal([("evento:diaria", "Sherlock Diário – Status", 2), ("evento:semanal", "Reunião Semanal", 1)],
                     r.Series.Select(s => (s.Chave, s.Nome, s.Reunioes)));
    }

    [Fact]
    public void OMesmoEventoOuOMesmoTituloSaoAMesmaSerie()
    {
        // Medido no acervo do dono em 13/11/2026: a semanal de um cliente saiu em três
        // séries — o evento recorrente foi recriado, e o título perdeu o acento.
        var atas = ProjetoDeExemplo.Atas();
        atas[0] = atas[0] with { Serie = SerieDaReuniao.De("velho_20261014T143000Z", "Semanal - Beegol - Uberlândia") };
        atas[1] = atas[1] with { Serie = SerieDaReuniao.De("novo_20261021T143000Z", "Semanal - Beegol - Uberlandia") };
        atas[2] = atas[2] with { Serie = SerieDaReuniao.De("novo_20261028T143000Z", "Semanal (feriado)") };

        var r = RegistroDoProjeto.Montar(atas, new ArquivoDoProjeto());

        var serie = Assert.Single(r.Series);
        Assert.Equal((3, "Semanal (feriado)"), (serie.Reunioes, serie.Nome));
        Assert.Equal(serie.Chave, r.Achar($"{ProjetoDeExemplo.R1}#i2")!.Serie);
        Assert.Equal(serie.Chave, r.Achar($"{ProjetoDeExemplo.R2}#i4")!.Serie);
    }
}
