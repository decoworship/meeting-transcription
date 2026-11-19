using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace MeetingApp.Nucleo;

/// <summary>As preferências de transcrição guardadas por projeto.</summary>
/// <remarks>
/// Os nomes das chaves são os do app Python, e não os nossos: o arquivo é o
/// mesmo, e enquanto os dois convivem quem editar num tem que ser lido pelo
/// outro. Ver <c>src/web/projects.py</c>, <c>SETTINGS_KEYS</c>.
/// </remarks>
public sealed class PreferenciasDoProjeto
{
    [JsonPropertyName("language")] public string? Language { get; set; }
    [JsonPropertyName("model_size")] public string? ModelSize { get; set; }
    [JsonPropertyName("engine")] public string? Engine { get; set; }
    [JsonPropertyName("diarization")] public bool? Diarization { get; set; }

    [JsonPropertyName("condition_on_previous_text")]
    public bool? ConditionOnPreviousText { get; set; }

    [JsonPropertyName("diar_model")] public string? DiarModel { get; set; }

    /// <summary>
    /// O vocabulário do projeto.
    /// </summary>
    /// <remarks>
    /// Continua chamado <c>initial_prompt</c> no arquivo por compatibilidade,
    /// mas há duas gerações de decisão em cima disso: o app atual já o envia
    /// como <c>hotwords</c>, e a correção fonética a jusante tirou o teto de
    /// 224 tokens que ele tinha. Renomear a chave quebraria o app Python, que
    /// ainda é a ferramenta de produção.
    /// </remarks>
    [JsonPropertyName("initial_prompt")] public string? InitialPrompt { get; set; }

    /// <summary>
    /// O tipo de ata padrão das reuniões do projeto: o id de um modelo de ata.
    /// </summary>
    /// <remarks>
    /// Vazio é "o padrão do app", e não nulo: nulo não se escreve
    /// (<c>WhenWritingNull</c>), então voltar ao padrão nunca chegaria ao disco.
    /// O preparo não manda esta chave, e a mescla do <see cref="Projetos.Salvar"/>
    /// a preserva. Ver o plano 4a do redesenho de UI.
    /// </remarks>
    [JsonPropertyName("tipo_de_ata")] public string? TipoDeAta { get; set; }

    /// <summary>Avisar pela bandeja, na véspera da reunião deste projeto, que o briefing está pronto. Nasce desligado.</summary>
    [JsonPropertyName("lembrar_briefing")] public bool? LembrarBriefing { get; set; }

    /// <summary>
    /// Manter o painel de pendências deste projeto na pasta compartilhada
    /// (Ajustes › Geral). Nasce desligado: nada de reunião vai para lugar novo
    /// sem a pessoa marcar.
    /// </summary>
    [JsonPropertyName("compartilhar_painel")] public bool? CompartilharPainel { get; set; }
}

/// <summary>
/// Clientes, projetos e as preferências de cada um.
/// </summary>
/// <remarks>
/// <para>
/// Mesmo arquivo e mesmo formato do app Python
/// (<c>~/.meeting-transcription/projects.json</c>), porque os dois convivem
/// durante a migração e quem cadastrar um cliente num tem que vê-lo no outro.
/// </para>
/// <para>
/// A escrita é feita sobre o JSON existente, com <see cref="JsonNode"/> em vez
/// de um objeto tipado: assim nenhuma chave que este código não modela — as que
/// o app Python vier a acrescentar — se perde no caminho. É a mesma decisão do
/// token do Google no gravador.
/// </para>
/// </remarks>
public sealed class Projetos
{
    public static string CaminhoPadrao => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".meeting-transcription", "projects.json");

    private readonly string _caminho;
    private JsonNode _raiz;

    public Projetos(string? caminho = null)
    {
        _caminho = caminho ?? CaminhoPadrao;
        _raiz = Carregar(_caminho);
    }

    private static JsonNode Carregar(string caminho)
    {
        try
        {
            if (File.Exists(caminho) &&
                JsonNode.Parse(File.ReadAllText(caminho)) is JsonObject o &&
                o["clients"] is JsonObject)
                return o;
        }
        catch (Exception)
        {
            // Arquivo ilegível não pode impedir de transcrever: cai no vazio, e
            // o primeiro salvamento reescreve. Mesma postura do settings.json.
        }
        return new JsonObject { ["clients"] = new JsonObject() };
    }

    private JsonObject Clientes => (JsonObject)_raiz["clients"]!;

    /// <summary>Os clientes, em ordem alfabética.</summary>
    public List<string> ListarClientes() =>
        [.. Clientes.Select(p => p.Key).Order(StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>Os projetos de um cliente, em ordem alfabética.</summary>
    public List<string> ListarProjetos(string cliente)
    {
        if (Clientes[cliente] is not JsonObject c || c["projects"] is not JsonObject p)
            return [];
        return [.. p.Select(x => x.Key).Order(StringComparer.CurrentCultureIgnoreCase)];
    }

    /// <summary>
    /// As preferências de um tipo de reunião do projeto, já com o que ele herda:
    /// o tipo sobrepõe só o que escolheu. Sem tipo, ou tipo sem nada próprio, são
    /// as do projeto.
    /// </summary>
    /// <remarks>
    /// <b>O vocabulário é sempre o do projeto</b>: os termos são compartilhados
    /// entre a diária e a semanal, e o preparo grava de volta no projeto o
    /// vocabulário que mostra — um termo de um tipo ali vazaria para todos.
    /// </remarks>
    public PreferenciasDoProjeto? Preferencias(string cliente, string projeto, string? tipo)
    {
        var doProjeto = Preferencias(cliente, projeto);
        if (doProjeto is null || tipo is not { Length: > 0 } || PreferenciasDoTipo(cliente, projeto, tipo) is not { } t)
            return doProjeto;
        return new PreferenciasDoProjeto
        {
            Language = t.Language ?? doProjeto.Language,
            ModelSize = t.ModelSize ?? doProjeto.ModelSize,
            Engine = t.Engine ?? doProjeto.Engine,
            Diarization = t.Diarization ?? doProjeto.Diarization,
            ConditionOnPreviousText = t.ConditionOnPreviousText ?? doProjeto.ConditionOnPreviousText,
            DiarModel = t.DiarModel ?? doProjeto.DiarModel,
            TipoDeAta = t.TipoDeAta ?? doProjeto.TipoDeAta,
            InitialPrompt = doProjeto.InitialPrompt,
            LembrarBriefing = doProjeto.LembrarBriefing,
            CompartilharPainel = doProjeto.CompartilharPainel,
        };
    }

    /// <summary>Só o que o tipo de reunião sobrepõe, sem herança — o que a tela de Ajustes mostra.</summary>
    public PreferenciasDoProjeto? PreferenciasDoTipo(string cliente, string projeto, string tipo) =>
        NoDoTipo(cliente, projeto, tipo, criar: false) is { } no
            ? no.Deserialize(ProjetosJson.Default.PreferenciasDoProjeto) : null;

    /// <summary>Os tipos de reunião que têm parâmetros próprios neste projeto.</summary>
    public List<string> ListarTipos(string cliente, string projeto) =>
        Clientes[cliente] is JsonObject c && c["projects"] is JsonObject ps && ps[projeto] is JsonObject s
            && s["tipos"] is JsonObject tipos
            ? [.. tipos.Select(x => x.Key).Order(StringComparer.CurrentCultureIgnoreCase)]
            : [];

    /// <summary>
    /// Grava o que um tipo de reunião sobrepõe. Como no <see cref="Salvar"/>: texto
    /// vazio limpa a chave (volta a herdar do projeto), nulo não mexe.
    /// </summary>
    public void SalvarTipo(string cliente, string projeto, string tipo, PreferenciasDoProjeto prefs)
    {
        if (string.IsNullOrWhiteSpace(tipo)) return;
        if (Preferencias(cliente, projeto) is null) Salvar(cliente, projeto, new PreferenciasDoProjeto());
        if (NoDoTipo(cliente, projeto, tipo.Trim(), criar: true) is not { } alvo) return;

        var novo = JsonSerializer.SerializeToNode(prefs, ProjetosJson.Default.PreferenciasDoProjeto)!.AsObject();
        novo.Remove("initial_prompt");   // o vocabulário é do projeto
        foreach (var (chave, valor) in novo)
        {
            if (valor is JsonValue v && v.TryGetValue(out string? texto) && texto.Length == 0)
                alvo.Remove(chave);
            else
                alvo[chave] = valor?.DeepClone();
        }
        Gravar();
    }

    /// <summary>O nó do tipo dentro do projeto, achado sem olhar caixa nem acento.</summary>
    private JsonObject? NoDoTipo(string cliente, string projeto, string tipo, bool criar)
    {
        if (Clientes[cliente] is not JsonObject c || c["projects"] is not JsonObject ps || ps[projeto] is not JsonObject s)
            return null;
        if (s["tipos"] is not JsonObject tipos)
        {
            if (!criar) return null;
            tipos = new JsonObject();
            s["tipos"] = tipos;
        }
        string chave = Atas.AtaDeFormalizacao.SemAcento(tipo).Trim();
        foreach (var (nome, no) in tipos)
            if (Atas.AtaDeFormalizacao.SemAcento(nome).Trim() == chave && no is JsonObject o) return o;
        if (!criar) return null;
        var novo = new JsonObject();
        tipos[tipo.Trim()] = novo;
        return novo;
    }

    public PreferenciasDoProjeto? Preferencias(string cliente, string projeto)
    {
        if (Clientes[cliente] is not JsonObject c
            || c["projects"] is not JsonObject ps
            || ps[projeto] is not JsonObject s)
            return null;

        return s.Deserialize(ProjetosJson.Default.PreferenciasDoProjeto);
    }

    /// <summary>
    /// Grava as preferências, criando cliente e projeto se ainda não existem.
    /// </summary>
    /// <remarks>
    /// Criar por escrita, e não por um "novo cliente" separado, é o que permite
    /// digitar um nome inédito no campo e sair transcrevendo — que é como o app
    /// Python funciona e o que o usuário pediu para manter.
    /// </remarks>
    public void Salvar(string cliente, string projeto, PreferenciasDoProjeto prefs)
    {
        if (string.IsNullOrWhiteSpace(cliente) || string.IsNullOrWhiteSpace(projeto)) return;

        if (Clientes[cliente] is not JsonObject c)
        {
            c = new JsonObject { ["projects"] = new JsonObject() };
            Clientes[cliente] = c;
        }
        if (c["projects"] is not JsonObject ps)
        {
            ps = new JsonObject();
            c["projects"] = ps;
        }

        // Sobre o que já existia: o app Python pode ter escrito chaves que este
        // código não conhece, e sobrescrever o objeto inteiro as apagaria.
        var alvo = ps[projeto] as JsonObject ?? new JsonObject();
        var novo = JsonSerializer.SerializeToNode(prefs, ProjetosJson.Default.PreferenciasDoProjeto)!
            .AsObject();
        // Texto vazio é "limpar": Ajustes › Clientes o manda quando se tira o
        // último termo, se volta a "Detectar sozinho" ou a "Padrão do app". Nulo
        // não chega aqui (WhenWritingNull) e continua sendo "não mexi" — é o que
        // o preparo manda para as chaves que não conhece, como tipo_de_ata. Quem
        // lê já trata a chave ausente como não definida (CorrecaoDaLegenda,
        // Pipeline, o preparo), e o app Python também (projects.py).
        foreach (var (chave, valor) in novo)
        {
            if (valor is JsonValue v && v.TryGetValue(out string? texto) && texto.Length == 0)
                alvo.Remove(chave);
            else
                alvo[chave] = valor?.DeepClone();
        }
        ps[projeto] = alvo;

        Gravar();
    }

    /// <summary>Renomeia um cliente, levando os projetos dele junto.</summary>
    /// <remarks>
    /// Move o nó inteiro em vez de recriá-lo campo a campo: assim as chaves que
    /// o app Python escreve e este código não modela vão junto, que é a mesma
    /// razão de o <see cref="Salvar"/> mesclar em vez de sobrescrever.
    /// </remarks>
    /// <returns>Falso se o cliente não existe, ou se o nome novo já está em uso.</returns>
    public bool RenomearCliente(string de, string para)
    {
        if (string.IsNullOrWhiteSpace(para) || de == para) return false;
        if (Clientes[de] is not JsonObject no) return false;
        if (Clientes[para] is not null) return false;

        Clientes.Remove(de);
        Clientes[para] = no.DeepClone();
        Gravar();
        return true;
    }

    public bool RenomearProjeto(string cliente, string de, string para)
    {
        if (string.IsNullOrWhiteSpace(para) || de == para) return false;
        if (Clientes[cliente] is not JsonObject c || c["projects"] is not JsonObject ps)
            return false;
        if (ps[de] is not JsonObject no || ps[para] is not null) return false;

        ps.Remove(de);
        ps[para] = no.DeepClone();
        Gravar();
        return true;
    }

    /// <summary>
    /// Apaga um cliente e todos os projetos dele.
    /// </summary>
    /// <remarks>
    /// Some com o cadastro, e <b>não</b> com as transcrições: elas moram junto
    /// das gravações e guardam o nome do cliente dentro de si. Apagar aqui é
    /// esquecer o vocabulário e as preferências, não perder reunião.
    /// </remarks>
    public bool ApagarCliente(string cliente)
    {
        if (Clientes[cliente] is null) return false;
        Clientes.Remove(cliente);
        Gravar();
        return true;
    }

    public bool ApagarProjeto(string cliente, string projeto)
    {
        if (Clientes[cliente] is not JsonObject c || c["projects"] is not JsonObject ps)
            return false;
        if (ps[projeto] is null) return false;

        ps.Remove(projeto);
        Gravar();
        return true;
    }

    private void Gravar()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_caminho))!);

        // Escrita atômica: um desligamento no meio não pode deixar o cadastro
        // pela metade.
        string tmp = _caminho + ".tmp";
        File.WriteAllText(tmp, _raiz.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }));
        File.Move(tmp, _caminho, overwrite: true);
        _raiz = Carregar(_caminho);
    }
}

[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(PreferenciasDoProjeto))]
internal sealed partial class ProjetosJson : JsonSerializerContext;
