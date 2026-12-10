using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using MeetingApp.Nucleo.Atas;

namespace MeetingApp.Nucleo.Projeto;

/// <summary>Um item do estado que o Claude propôs para um projeto.</summary>
public sealed class ItemProposto
{
    /// <summary><c>pendente</c> ou <c>resolvido</c>.</summary>
    [JsonPropertyName("tipo")] public string Tipo { get; set; } = ItemDaConferencia.Pendente;
    [JsonPropertyName("tema")] public string Tema { get; set; } = "";
    [JsonPropertyName("texto")] public string Texto { get; set; } = "";
    [JsonPropertyName("lado")] public string Lado { get; set; } = "";
    [JsonPropertyName("responsavel")] public string Responsavel { get; set; } = "";
    [JsonPropertyName("prazo")] public string Prazo { get; set; } = "";
    [JsonPropertyName("prazo_em")] public string? PrazoEm { get; set; }

    /// <summary>Pendente: <c>aberta</c>, <c>concluida</c> ou <c>cancelada</c>. Resolvido: <c>vigente</c>.</summary>
    [JsonPropertyName("estado")] public string Estado { get; set; } = "aberta";

    /// <summary>O dia em que nasceu, <c>AAAA-MM-DD</c>.</summary>
    [JsonPropertyName("desde")] public string Desde { get; set; } = "";

    /// <summary>O dia em que foi entregue ou cancelado, <c>AAAA-MM-DD</c>.</summary>
    [JsonPropertyName("fechou_em")] public string? FechouEm { get; set; }

    /// <summary>A reunião de onde saiu, quando o Claude a achou no acervo.</summary>
    [JsonPropertyName("reuniao")] public string? Reuniao { get; set; }
    [JsonPropertyName("falas")] public List<FalaCitada> Falas { get; set; } = [];

    /// <summary>O que a gravação da proposta achou e não corrigiu ("citação não encontrada").</summary>
    [JsonPropertyName("avisos")] public List<string> Avisos { get; set; } = [];
}

/// <summary>
/// O estado de um projeto em andamento, proposto pelo Claude: o que está aberto,
/// o que já foi entregue, as decisões vigentes — à espera de a pessoa aceitar.
/// </summary>
/// <remarks>
/// <para>
/// <b>Para os projetos que rodam há muito tempo</b> (dono, 13/11/2026). Conferir
/// reunião por reunião custaria horas num projeto de 45 reuniões; o Claude, que
/// já conhece o projeto, propõe o estado de uma vez, e a pessoa aprova numa tela
/// só. É a semeadura que o desenho das pendências deixou em aberto (§10, pergunta 2).
/// </para>
/// <para>
/// <b>O mesmo cuidado da proposta de ata:</b> o processo do Claude grava só este
/// arquivo, ao lado do arquivo do projeto, e nunca o registro. O que vira item é
/// o que a pessoa marcou, no app. Os aceitos entram como itens do projeto de
/// origem <c>claude</c>, na data em que nasceram, e o entregue já concluído.
/// </para>
/// </remarks>
public sealed class EstadoPropostoDoProjeto
{
    [JsonPropertyName("versao")] public int Versao { get; set; } = 1;
    [JsonPropertyName("cliente")] public string Cliente { get; set; } = "";
    [JsonPropertyName("projeto")] public string Projeto { get; set; } = "";
    [JsonPropertyName("criada_em")] public string CriadaEm { get; set; } = "";
    [JsonPropertyName("itens")] public List<ItemProposto> Itens { get; set; } = [];

    public static string Caminho(string raiz, string cliente, string projeto) =>
        Path.Combine(raiz, ArquivoDoProjeto.Pasta,
            $"{ArquivoDoProjeto.Chave(cliente)}--{ArquivoDoProjeto.Chave(projeto)}.proposta-do-claude.json");

    /// <summary>A proposta do projeto, ou nulo. Nunca lança.</summary>
    public static EstadoPropostoDoProjeto? Ler(string raiz, string cliente, string projeto)
    {
        try
        {
            string caminho = Caminho(raiz, cliente, projeto);
            if (!File.Exists(caminho)) return null;
            var lida = JsonSerializer.Deserialize(File.ReadAllText(caminho), ProjetoJson.Default.EstadoPropostoDoProjeto);
            return lida is { Versao: <= 1 } ? lida : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Escreve num <c>.tmp</c> e troca. Uma proposta nova substitui a anterior.</summary>
    public void Salvar(string raiz)
    {
        string caminho = Caminho(raiz, Cliente, Projeto);
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        string tmp = caminho + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, ProjetoJson.Default.EstadoPropostoDoProjeto));
        File.Move(tmp, caminho, overwrite: true);
    }

    /// <summary>
    /// Os itens marcados (pela posição na proposta) viram itens do projeto, e a
    /// proposta some. Devolve quantos entraram.
    /// </summary>
    public static int Aceitar(string raiz, string cliente, string projeto, IReadOnlyList<int> marcados, DateTimeOffset agora)
    {
        var proposta = Ler(raiz, cliente, projeto)
            ?? throw new InvalidOperationException("não há proposta do Claude para este projeto");
        var arquivo = ArquivoDoProjeto.Ler(raiz, cliente, projeto);
        int maior = arquivo.Itens.Select(i => i.Id.StartsWith('m') && int.TryParse(i.Id.AsSpan(1), out int n) ? n : 0)
            .DefaultIfEmpty(0).Max();

        int aceitos = 0;
        foreach (int k in marcados.Distinct().Order())
        {
            if (k < 0 || k >= proposta.Itens.Count) continue;
            var p = proposta.Itens[k];
            string id = "m" + (++maior);
            string desde = Dia(p.Desde) ?? agora.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            arquivo.Itens.Add(new ItemManual
            {
                Id = id, Origem = "claude",
                Tipo = p.Tipo == ItemDaConferencia.Resolvido ? ItemDaConferencia.Resolvido : ItemDaConferencia.Pendente,
                Tema = p.Tema, Texto = p.Texto, Lado = p.Lado, Responsavel = p.Responsavel, Prazo = p.Prazo,
                PrazoEm = Dia(p.PrazoEm), CriadoEm = desde + "T00:00:00", Reuniao = p.Reuniao, Falas = p.Falas,
            });
            if (p.Tipo == ItemDaConferencia.Pendente && p.Estado is "concluida" or "cancelada")
            {
                // No fim do dia em que fechou: depois de qualquer reunião daquele dia.
                string fechou = Dia(p.FechouEm) ?? desde;
                arquivo.Acontecimentos.Add(new AcontecimentoDoProjeto
                {
                    Em = fechou + "T23:59:59", Reuniao = "", Item = id, Tipo = p.Estado,
                    Texto = "trazido pelo Claude",
                });
            }
            aceitos++;
        }
        arquivo.Salvar(raiz);
        Descartar(raiz, cliente, projeto);
        return aceitos;
    }

    /// <summary>Apaga a proposta, e não reclama se ela não existe.</summary>
    public static void Descartar(string raiz, string cliente, string projeto)
    {
        // File.Exists antes: sem a pasta _projetos, File.Delete lança.
        string caminho = Caminho(raiz, cliente, projeto);
        if (File.Exists(caminho)) File.Delete(caminho);
    }

    private static string? Dia(string? texto) =>
        DateOnly.TryParseExact(texto ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
}
