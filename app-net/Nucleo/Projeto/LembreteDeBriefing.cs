using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MeetingApp.Nucleo.Projeto;

/// <summary>
/// Um evento da agenda já ligado ao projeto dele. Campos próprios, e não o
/// <c>Evento</c> da agenda: o núcleo não depende do projeto da agenda.
/// </summary>
public sealed record EventoDoProjeto(string Id, string Titulo, DateTimeOffset Inicio, string Cliente, string Projeto);

/// <summary>O que dizer pela bandeja, e de que evento.</summary>
public sealed record AvisoDeBriefing(string Chave, string Cliente, string Projeto, string Titulo,
                                     DateTimeOffset Inicio, string Texto);

/// <summary>
/// Quem avisar na véspera de uma reunião, e uma vez só (desenho do briefing, §7).
/// </summary>
/// <remarks>
/// A decisão é pura, para a suíte alcançar; quem lê a agenda e avisa é a ponte.
/// A partir das 17h do dia anterior, os de amanhã; a qualquer hora, os de hoje
/// que ainda não começaram — o app pode não ter estado aberto na véspera. Um
/// aviso por evento, para sempre (o arquivo dos avisados sobrevive ao reinício),
/// e um por projeto no dia.
/// </remarks>
public static class LembreteDeBriefing
{
    public const int HoraDaVespera = 17;

    public static string CaminhoPadrao => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".meeting-transcription", "briefing-avisados.json");

    public static IReadOnlyList<AvisoDeBriefing> Decidir(DateTimeOffset agora, IEnumerable<EventoDoProjeto> hoje,
        IEnumerable<EventoDoProjeto> amanha, IReadOnlySet<string> jaAvisados)
    {
        var candidatos = new List<(EventoDoProjeto E, string Quando)>();
        candidatos.AddRange(hoje.Where(e => e.Inicio > agora).Select(e => (e, "Hoje")));
        if (agora.Hour >= HoraDaVespera) candidatos.AddRange(amanha.Select(e => (e, "Amanhã")));

        var avisos = new List<AvisoDeBriefing>();
        var projetosDoDia = new HashSet<string>();
        foreach (var (e, quando) in candidatos.OrderBy(x => x.E.Inicio))
        {
            string dia = e.Inicio.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string chave = $"{e.Id}@{dia}";
            if (jaAvisados.Contains(chave)) continue;
            if (!projetosDoDia.Add($"{ArquivoDoProjeto.Chave(e.Cliente)}--{ArquivoDoProjeto.Chave(e.Projeto)}@{dia}")) continue;
            avisos.Add(new AvisoDeBriefing(chave, e.Cliente, e.Projeto, e.Titulo, e.Inicio,
                $"{quando}, {e.Inicio:HH:mm} — {e.Projeto}. O briefing está pronto."));
        }
        return avisos;
    }

    /// <summary>As chaves já avisadas; vazio se o arquivo não existe ou é ilegível.</summary>
    public static HashSet<string> LerAvisados(string? caminho = null)
    {
        try
        {
            string c = caminho ?? CaminhoPadrao;
            if (File.Exists(c) && JsonSerializer.Deserialize(File.ReadAllText(c), AvisadosJson.Default.ListString) is { } lista)
                return [.. lista];
        }
        catch (Exception)
        {
            // Ilegível: no pior caso, um aviso repetido.
        }
        return [];
    }

    /// <summary>Escreve num <c>.tmp</c> e troca; guarda as 200 últimas.</summary>
    public static void GuardarAvisados(IEnumerable<string> chaves, string? caminho = null)
    {
        string c = caminho ?? CaminhoPadrao;
        Directory.CreateDirectory(Path.GetDirectoryName(c)!);
        var lista = chaves.Distinct().TakeLast(200).ToList();
        string tmp = c + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(lista, AvisadosJson.Default.ListString));
        File.Move(tmp, c, overwrite: true);
    }
}

[JsonSerializable(typeof(List<string>))]
internal sealed partial class AvisadosJson : JsonSerializerContext;
