using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Claude;

namespace MeetingApp.Nucleo.Projeto;

/// <summary>O projeto e a série a que um evento da agenda pertence.</summary>
public sealed record ProjetoDoEvento(string Cliente, string Projeto, string? Serie);

/// <summary>
/// De um evento da agenda — a reunião de amanhã — ao projeto dele, para o
/// lembrete saber de que projeto é o briefing.
/// </summary>
/// <remarks>
/// <para>
/// <b>Pela série primeiro:</b> o id de uma instância de evento recorrente é
/// <c>&lt;série&gt;_&lt;data&gt;</c>, o mesmo formato do <c>calendar_event_id</c>
/// que o <c>meta.json</c> de cada gravação guarda. A reunião gravada mais recente
/// da mesma série que tem cliente e projeto diz o projeto. Sem série, o título
/// igual, sem acento, sem caixa e só com letras e dígitos (desenho do briefing, §7).
/// </para>
/// <para>
/// Nada é guardado à parte: o plano previa gravar o id da série no
/// <c>meta.json</c>, e isso mexeria no <c>Gravacao/Meta.cs</c>, que não se reabre.
/// </para>
/// </remarks>
public static class ProjetoDaAgenda
{
    private static readonly Regex Instancia = new(@"^(.+)_\d{8}(T\d{6}Z?)?$", RegexOptions.CultureInvariant);

    public static ProjetoDoEvento? Achar(string raiz, string? idDoEvento, string? titulo)
    {
        if (!Directory.Exists(raiz)) return null;
        // Do nome mais novo para o mais antigo: a primeira que casa é a mais recente.
        string? achada = Escolher(
            Directory.EnumerateDirectories(raiz).OrderByDescending(Path.GetFileName, StringComparer.Ordinal),
            LerMeta, TemProjeto, idDoEvento, titulo);
        if (achada is null) return null;
        var v = DadosDaReuniao.Ler(achada);
        return new ProjetoDoEvento(v.Cliente!, v.Projeto!, SerieDaReuniao.Ler(achada)?.Chave);
    }

    /// <summary>
    /// O mesmo casamento sobre reuniões já lidas (<see cref="Acervo.Listar"/>):
    /// o painel dos projetos lê o acervo uma vez e casa cada evento da semana
    /// nessa lista, em vez de varrer as pastas de novo por evento.
    /// </summary>
    /// <remarks>Do disco, só a série da reunião achada.</remarks>
    public static ProjetoDoEvento? Achar(IEnumerable<ReuniaoNoAcervo> reunioes, string? idDoEvento, string? titulo)
    {
        var achada = Escolher(
            reunioes.OrderByDescending(r => r.Id, StringComparer.Ordinal),
            r => (r.EventoDaAgenda, r.Titulo),
            r => r.Cliente is { Length: > 0 } && r.Projeto is { Length: > 0 },
            idDoEvento, titulo);
        return achada is null ? null
            : new ProjetoDoEvento(achada.Cliente!, achada.Projeto!, SerieDaReuniao.Ler(achada.Pasta)?.Chave);
    }

    /// <summary>
    /// A regra do casamento, uma só para as duas fontes: a reunião mais recente
    /// da série que tem projeto e, sem ela, a mais recente de mesmo título.
    /// </summary>
    /// <param name="doMaisNovo">As reuniões, da mais nova para a mais antiga (pelo nome da pasta).</param>
    private static T? Escolher<T>(IEnumerable<T> doMaisNovo, Func<T, (string? Evento, string? Titulo)> meta,
                                  Func<T, bool> temProjeto, string? idDoEvento, string? titulo) where T : class
    {
        string? serie = idDoEvento is { Length: > 0 } && Instancia.Match(idDoEvento) is { Success: true } m ? m.Groups[1].Value : null;
        string chaveDoTitulo = Chave(titulo);
        if (serie is null && chaveDoTitulo.Length == 0) return null;

        T? pelaSerie = null, peloTitulo = null;
        foreach (var r in doMaisNovo)
        {
            var (evento, tituloDaReuniao) = meta(r);
            if (evento is null && tituloDaReuniao is null) continue;
            if (pelaSerie is null && serie is not null && evento is not null
                && Instancia.Match(evento) is { Success: true } e && e.Groups[1].Value == serie && temProjeto(r))
                pelaSerie = r;
            if (peloTitulo is null && chaveDoTitulo.Length > 0 && Chave(tituloDaReuniao) == chaveDoTitulo && temProjeto(r))
                peloTitulo = r;
            if (pelaSerie is not null) break;
        }
        return pelaSerie ?? peloTitulo;
    }

    private static bool TemProjeto(string pasta)
    {
        var v = DadosDaReuniao.Ler(pasta);
        return v.Cliente is { Length: > 0 } && v.Projeto is { Length: > 0 };
    }

    private static (string? Evento, string? Titulo) LerMeta(string pasta)
    {
        try
        {
            string meta = Path.Combine(pasta, "meta.json");
            if (!File.Exists(meta)) return (null, null);
            using var doc = JsonDocument.Parse(File.ReadAllText(meta));
            if (!doc.RootElement.TryGetProperty("meeting", out var m) || m.ValueKind != JsonValueKind.Object) return (null, null);
            string? Texto(string nome) => m.TryGetProperty(nome, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString() : null;
            return (Texto("calendar_event_id"), Texto("title"));
        }
        catch (Exception)
        {
            return (null, null);
        }
    }

    /// <summary>Sem acento, sem caixa, só letras e dígitos: "Comitê – de Preços" = "comitedeprecos".</summary>
    private static string Chave(string? titulo)
    {
        var sb = new StringBuilder();
        foreach (char c in AtaDeFormalizacao.SemAcento(titulo ?? ""))
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        return sb.ToString();
    }
}
