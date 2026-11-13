using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MeetingApp.Nucleo.Atas;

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
        string? serie = idDoEvento is { Length: > 0 } && Instancia.Match(idDoEvento) is { Success: true } m ? m.Groups[1].Value : null;
        string chaveDoTitulo = Chave(titulo);
        if (serie is null && chaveDoTitulo.Length == 0) return null;

        string? pelaSerie = null, peloTitulo = null;
        if (!Directory.Exists(raiz)) return null;
        // Do nome mais novo para o mais antigo: a primeira que casa é a mais recente.
        foreach (string pasta in Directory.EnumerateDirectories(raiz).OrderByDescending(Path.GetFileName, StringComparer.Ordinal))
        {
            var (evento, tituloDaReuniao) = LerMeta(pasta);
            if (evento is null && tituloDaReuniao is null) continue;
            if (pelaSerie is null && serie is not null && evento is not null
                && Instancia.Match(evento) is { Success: true } e && e.Groups[1].Value == serie && TemProjeto(pasta))
                pelaSerie = pasta;
            if (peloTitulo is null && chaveDoTitulo.Length > 0 && Chave(tituloDaReuniao) == chaveDoTitulo && TemProjeto(pasta))
                peloTitulo = pasta;
            if (pelaSerie is not null) break;
        }

        string? achada = pelaSerie ?? peloTitulo;
        if (achada is null) return null;
        var v = DadosDaReuniao.Ler(achada);
        return new ProjetoDoEvento(v.Cliente!, v.Projeto!, SerieDaReuniao.Ler(achada)?.Chave);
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
