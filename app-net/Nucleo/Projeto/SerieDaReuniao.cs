using System.Text.Json;
using System.Text.RegularExpressions;
using MeetingApp.Nucleo.Atas;

namespace MeetingApp.Nucleo.Projeto;

/// <summary>
/// A série de uma reunião dentro do projeto: a reunião recorrente da agenda
/// (a diária, a semanal), achada sozinha — nada novo para preencher.
/// </summary>
/// <remarks>
/// <para>
/// <b>Por que existe</b> (dono, 13/11/2026): para separar os tipos de reunião, ele
/// criava projetos à parte ("Faturamento B2B" e "Faturamento B2B semanal"), e aí
/// uma pendência nascida na semanal não se ligava à diária. O projeto é a unidade
/// das pendências; a série é um filtro <b>dentro</b> dele, e nunca junta projetos.
/// </para>
/// <para>
/// O <c>calendar_event_id</c> de uma instância de evento recorrente do Google é
/// <c>&lt;id da série&gt;_&lt;AAAAMMDD&gt;[THHMMSSZ]</c>, e o <c>meta.json</c> já o
/// guarda: a série sai das gravações que existem, sem ler a agenda de novo. Sem
/// esse formato (evento avulso), vale o título normalizado; sem título, a
/// reunião é avulsa.
/// </para>
/// </remarks>
/// <param name="Chave"><c>evento:&lt;id&gt;</c> ou <c>titulo:&lt;título normalizado&gt;</c>.</param>
/// <param name="Nome">O título da reunião.</param>
public sealed record SerieDaReuniao(string Chave, string Nome)
{
    private static readonly Regex Instancia = new(@"^(.+)_\d{8}(T\d{6}Z?)?$", RegexOptions.CultureInvariant);
    private static readonly Regex Espacos = new(@"\s+", RegexOptions.CultureInvariant);

    public static SerieDaReuniao? De(string? idDoEvento, string? titulo)
    {
        string nome = Espacos.Replace(titulo ?? "", " ").Trim();
        if (idDoEvento is { Length: > 0 } && Instancia.Match(idDoEvento.Trim()) is { Success: true } m)
            return new SerieDaReuniao("evento:" + m.Groups[1].Value, nome);
        if (nome.Length == 0) return null;
        return new SerieDaReuniao("titulo:" + AtaDeFormalizacao.SemAcento(nome), nome);
    }

    /// <summary>
    /// O tipo de reunião do vínculo, se a pessoa deu um; senão, do <c>meta.json</c>
    /// da pasta. Nunca lança.
    /// </summary>
    public static SerieDaReuniao? Ler(string pasta)
    {
        try
        {
            // O reuniao.json direto, e não DadosDaReuniao.Ler: sem ele, aquele lê
            // a transcrição inteira atrás do vínculo, e aqui só interessa o tipo.
            string vinculo = Path.Combine(pasta, DadosDaReuniao.NomeDoArquivo);
            if (File.Exists(vinculo))
            {
                using var v = JsonDocument.Parse(File.ReadAllText(vinculo));
                if (Texto(v.RootElement, "tipo") is { } tipo && Espacos.Replace(tipo, " ").Trim() is { Length: > 0 } t)
                    return new SerieDaReuniao("tipo:" + AtaDeFormalizacao.SemAcento(t), t);
            }

            string meta = Path.Combine(pasta, "meta.json");
            if (!File.Exists(meta)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(meta));
            if (!doc.RootElement.TryGetProperty("meeting", out var m) || m.ValueKind != JsonValueKind.Object)
                return null;
            return De(Texto(m, "calendar_event_id"), Texto(m, "title"));
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string? Texto(JsonElement e, string nome) =>
        e.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
