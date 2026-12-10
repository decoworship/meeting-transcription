using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MeetingApp.Nucleo.Atas;

namespace MeetingApp.Nucleo.Projeto;

/// <summary>Algo que aconteceu com um item fora de reunião: a pessoa o concluiu numa terça qualquer.</summary>
public sealed class AcontecimentoDoProjeto
{
    [JsonPropertyName("em")] public string Em { get; set; } = "";

    /// <summary>O id da reunião em que o item nasceu; vazio para item manual.</summary>
    [JsonPropertyName("reuniao")] public string Reuniao { get; set; } = "";
    [JsonPropertyName("item")] public string Item { get; set; } = "";

    /// <summary><c>concluida</c>, <c>cancelada</c>, <c>reaberta</c>, <c>prazo</c>, <c>responsavel</c> ou <c>nota</c>.</summary>
    [JsonPropertyName("tipo")] public string Tipo { get; set; } = "";
    [JsonPropertyName("prazo")] public string? Prazo { get; set; }
    [JsonPropertyName("prazo_em")] public string? PrazoEm { get; set; }
    [JsonPropertyName("responsavel")] public string? Responsavel { get; set; }
    [JsonPropertyName("lado")] public string? Lado { get; set; }

    /// <summary>A nota interna. Nunca sai do app.</summary>
    [JsonPropertyName("texto")] public string? Texto { get; set; }
}

/// <summary>Um item acrescentado na página do projeto, sem reunião e sem fala.</summary>
public sealed class ItemManual
{
    /// <summary><c>m1</c>, <c>m2</c>…</summary>
    [JsonPropertyName("id")] public string Id { get; set; } = "";

    /// <summary><c>pendente</c> ou <c>resolvido</c>.</summary>
    [JsonPropertyName("tipo")] public string Tipo { get; set; } = ItemDaConferencia.Pendente;
    [JsonPropertyName("tema")] public string Tema { get; set; } = "";
    [JsonPropertyName("texto")] public string Texto { get; set; } = "";
    [JsonPropertyName("lado")] public string Lado { get; set; } = "";
    [JsonPropertyName("responsavel")] public string Responsavel { get; set; } = "";
    [JsonPropertyName("prazo")] public string Prazo { get; set; } = "";
    [JsonPropertyName("prazo_em")] public string? PrazoEm { get; set; }
    [JsonPropertyName("criado_em")] public string CriadoEm { get; set; } = "";

    /// <summary><c>manual</c> (acrescentado na página) ou <c>claude</c> (aceito do estado que ele propôs).</summary>
    [JsonPropertyName("origem")] public string Origem { get; set; } = "manual";

    /// <summary>A reunião de onde o item saiu, quando se sabe: dá o atalho e o <i>Ouvir</i>.</summary>
    [JsonPropertyName("reuniao")] public string? Reuniao { get; set; }
    [JsonPropertyName("falas")] public List<FalaCitada> Falas { get; set; } = [];
}

/// <summary>
/// O que acontece com as pendências de um projeto <b>fora de reunião</b>: um
/// arquivo por projeto, em <c>&lt;gravações&gt;/_projetos/</c>.
/// </summary>
/// <remarks>
/// <para>
/// Só isso mora aqui. Os itens moram onde nasceram, no <c>conferencia.json</c> de
/// cada reunião, e o registro do projeto é derivado deles — este arquivo não é
/// um segundo cadastro (desenho das pendências do projeto, §4.3).
/// </para>
/// <para>
/// Dentro da pasta das gravações porque é a que tem backup e sincronização. A
/// subpasta não tem <c>meta.json</c>, e por isso a lista de reuniões e o acervo
/// do MCP já a ignoram.
/// </para>
/// </remarks>
public sealed class ArquivoDoProjeto
{
    public const string Pasta = "_projetos";

    [JsonPropertyName("versao")] public int Versao { get; set; } = 1;
    [JsonPropertyName("cliente")] public string Cliente { get; set; } = "";
    [JsonPropertyName("projeto")] public string Projeto { get; set; } = "";
    [JsonPropertyName("itens")] public List<ItemManual> Itens { get; set; } = [];
    [JsonPropertyName("acontecimentos")] public List<AcontecimentoDoProjeto> Acontecimentos { get; set; } = [];

    /// <summary>
    /// Um arquivo só por projeto, qualquer que seja a caixa, o acento ou o
    /// caractere que não cabe em nome de arquivo ("A/B Testes").
    /// </summary>
    public static string Caminho(string raiz, string cliente, string projeto) =>
        Path.Combine(raiz, Pasta, $"{Chave(cliente)}--{Chave(projeto)}.json");

    public static string Chave(string nome)
    {
        var sb = new StringBuilder();
        foreach (char c in AtaDeFormalizacao.SemAcento(nome ?? ""))
            sb.Append(char.IsAsciiLetterOrDigit(c) ? c : '-');
        string chave = string.Join('-', sb.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
        return chave.Length > 0 ? chave : "sem-nome";
    }

    /// <summary>O arquivo do projeto, ou um vazio se não existe, é ilegível ou está preso por outro processo. Não lança por falha de leitura.</summary>
    public static ArquivoDoProjeto Ler(string raiz, string cliente, string projeto)
    {
        try
        {
            if (TentarLer(Caminho(raiz, cliente, projeto), out var lido) && lido is not null) return lido;
        }
        // Preso por outro processo, ou sem permissão: para mostrar, é como vazio.
        // O TentarLer deixa estes subirem, porque quem apaga depois de ler não
        // pode confundir "não consegui abrir" com "não é um arquivo nosso".
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return new ArquivoDoProjeto { Cliente = cliente?.Trim() ?? "", Projeto = projeto?.Trim() ?? "" };
    }

    /// <summary>
    /// Falso só quando o arquivo existe e não se consegue lê-lo — corrompido, ou
    /// de uma versão mais nova. Não existir é verdadeiro, com <paramref name="lido"/> nulo.
    /// </summary>
    /// <remarks>
    /// O <see cref="Ler"/> trata os dois casos como "vazio", que é o certo para
    /// mostrar; quem vai <b>apagar</b> o arquivo depois de ler precisa saber a
    /// diferença, senão apaga bytes que não leu (<see cref="JuncaoDeProjetos"/>).
    /// <para>
    /// Só o <b>formato</b> é "ilegível": JSON quebrado ou tipo que não é o nosso.
    /// Um <see cref="IOException"/> (o arquivo preso por outro processo, a rede
    /// que caiu) sobe: o arquivo pode estar são, e tratá-lo como ilegível o
    /// mandaria para <c>.nao-lido-*</c> por um problema que passa.
    /// </para>
    /// </remarks>
    internal static bool TentarLer(string caminho, out ArquivoDoProjeto? lido)
    {
        lido = null;
        try
        {
            if (!File.Exists(caminho)) return true;
            // Ilegível é como não existir para quem mostra: o que veio das atas continua lá.
            lido = JsonSerializer.Deserialize(File.ReadAllText(caminho), ProjetoJson.Default.ArquivoDoProjeto) is { Versao: <= 1 } a
                ? a : null;
            return lido is not null;
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Escreve num <c>.tmp</c> e troca; cria a pasta.</summary>
    public void Salvar(string raiz)
    {
        string caminho = Caminho(raiz, Cliente, Projeto);
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        string tmp = caminho + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, ProjetoJson.Default.ArquivoDoProjeto));
        File.Move(tmp, caminho, overwrite: true);
    }

    /// <summary>
    /// A reunião mudou de projeto: os acontecimentos dos itens dela vão junto, e
    /// não ficam órfãos no arquivo do projeto antigo.
    /// </summary>
    public static void MoverAcontecimentos(string raiz, (string Cliente, string Projeto) de,
                                           (string Cliente, string Projeto) para, string idDaReuniao)
    {
        if (Caminho(raiz, de.Cliente, de.Projeto) == Caminho(raiz, para.Cliente, para.Projeto)) return;
        var origem = Ler(raiz, de.Cliente, de.Projeto);
        var mover = origem.Acontecimentos.Where(a => a.Reuniao == idDaReuniao).ToList();
        if (mover.Count == 0) return;

        var destino = Ler(raiz, para.Cliente, para.Projeto);
        destino.Acontecimentos.AddRange(mover);
        destino.Salvar(raiz);
        origem.Acontecimentos.RemoveAll(a => a.Reuniao == idDaReuniao);
        origem.Salvar(raiz);
    }
}

/// <summary>
/// O serializador gerado em compilação para os arquivos de projeto. Mesmo molde
/// do <c>ConferenciaJson</c>: o app é publicado com <c>PublishTrimmed</c>.
/// </summary>
[JsonSourceGenerationOptions(
    UseStringEnumConverter = false,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ArquivoDoProjeto))]
[JsonSerializable(typeof(EstadoPropostoDoProjeto))]
internal sealed partial class ProjetoJsonBase : JsonSerializerContext;

internal static class ProjetoJson
{
    public static readonly ProjetoJsonBase Default = new(new JsonSerializerOptions
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    });
}
