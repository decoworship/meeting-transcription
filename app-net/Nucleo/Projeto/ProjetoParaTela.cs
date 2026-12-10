using System.Globalization;
using System.Text.Json.Serialization;
using MeetingApp.Nucleo.Atas;

namespace MeetingApp.Nucleo.Projeto;

/// <summary>Um passo da história de um item, como a página o recebe.</summary>
public sealed class PassoNaTela
{
    [JsonPropertyName("em")] public string Em { get; init; } = "";
    [JsonPropertyName("tipo")] public string Tipo { get; init; } = "";
    [JsonPropertyName("reuniao")] public string? Reuniao { get; init; }
    [JsonPropertyName("detalhe")] public string Detalhe { get; init; } = "";
    [JsonPropertyName("falas")] public List<FalaCitada> Falas { get; init; } = [];
}

/// <summary>Um item do projeto, como a página o recebe, com os dias já contados.</summary>
public sealed class ItemNaTela
{
    [JsonPropertyName("ref")] public string Ref { get; init; } = "";
    [JsonPropertyName("reuniao")] public string Reuniao { get; init; } = "";
    [JsonPropertyName("serie")] public string? Serie { get; init; }

    /// <summary><c>ata</c>, <c>manual</c> ou <c>claude</c>.</summary>
    [JsonPropertyName("origem")] public string Origem { get; init; } = "ata";
    [JsonPropertyName("tipo")] public string Tipo { get; init; } = "";
    [JsonPropertyName("tema")] public string Tema { get; init; } = "";
    [JsonPropertyName("texto")] public string Texto { get; init; } = "";
    [JsonPropertyName("lado")] public string Lado { get; init; } = "";
    [JsonPropertyName("responsavel")] public string Responsavel { get; init; } = "";
    [JsonPropertyName("prazo")] public string Prazo { get; init; } = "";
    [JsonPropertyName("prazo_em")] public string? PrazoEm { get; init; }
    [JsonPropertyName("estado")] public string Estado { get; init; } = "";
    [JsonPropertyName("nasceu_em")] public string NasceuEm { get; init; } = "";
    [JsonPropertyName("fechou_em")] public string? FechouEm { get; init; }
    [JsonPropertyName("mencoes")] public int Mencoes { get; init; }
    [JsonPropertyName("dias_aberta")] public int DiasAberta { get; init; }

    /// <summary>Há quantos dias o prazo confirmado passou; nulo sem data, em dia, ou fechada.</summary>
    [JsonPropertyName("dias_vencida")] public int? DiasVencida { get; init; }
    [JsonPropertyName("historia")] public List<PassoNaTela> Historia { get; init; } = [];
}

public sealed class PerdidaNaTela
{
    [JsonPropertyName("reuniao")] public string Reuniao { get; init; } = "";
    [JsonPropertyName("item")] public string Item { get; init; } = "";
    [JsonPropertyName("texto")] public string Texto { get; init; } = "";
    [JsonPropertyName("alvo")] public string Alvo { get; init; } = "";
}

public sealed class ReuniaoNaTela
{
    [JsonPropertyName("reuniao")] public string Reuniao { get; init; } = "";
    [JsonPropertyName("quando")] public string Quando { get; init; } = "";
    [JsonPropertyName("titulo")] public string? Titulo { get; init; }
}

public sealed class SerieNaTela
{
    [JsonPropertyName("chave")] public string Chave { get; init; } = "";
    [JsonPropertyName("nome")] public string Nome { get; init; } = "";
    [JsonPropertyName("reunioes")] public int Reunioes { get; init; }
}

/// <summary>O projeto inteiro, como a página o recebe.</summary>
public sealed class ProjetoNaTela
{
    [JsonPropertyName("itens")] public List<ItemNaTela> Itens { get; init; } = [];
    [JsonPropertyName("perdidas")] public List<PerdidaNaTela> Perdidas { get; init; } = [];
    [JsonPropertyName("nao_conferidas")] public List<ReuniaoNaTela> NaoConferidas { get; init; } = [];

    /// <summary>O dia da última ata conferida, <c>AAAA-MM-DD</c>: até onde o painel vai.</summary>
    [JsonPropertyName("vai_ate")] public string? VaiAte { get; init; }
    [JsonPropertyName("series")] public List<SerieNaTela> Series { get; init; } = [];
}

/// <summary>As sugestões do fim da conferência: a data de cada prazo dito, e o que a ata não menciona.</summary>
public sealed class SugestoesDaConferencia
{
    [JsonPropertyName("sugestoes")] public List<SugestaoDePrazo> Sugestoes { get; init; } = [];

    /// <summary>Os itens abertos do projeto que nenhuma ligação desta ata alcança.</summary>
    [JsonPropertyName("abertos")] public List<ItemNaTela> Abertos { get; init; } = [];
}

public sealed class SugestaoDePrazo
{
    [JsonPropertyName("item")] public string Item { get; init; } = "";
    [JsonPropertyName("prazo_em")] public string PrazoEm { get; init; } = "";
}

/// <summary>
/// Do <see cref="RegistroDoProjeto"/> ao que a página recebe, com os dias
/// contados no dia de hoje — a página não faz conta de data.
/// </summary>
public static class ProjetoParaTela
{
    public static ProjetoNaTela De(RegistroDoProjeto r, DateOnly hoje) => new()
    {
        Itens = [.. r.Itens.Select(i => Item(i, hoje))],
        Perdidas = [.. r.Perdidas.Select(p => new PerdidaNaTela { Reuniao = p.Reuniao, Item = p.Item, Texto = p.Texto, Alvo = p.Alvo })],
        NaoConferidas = [.. r.NaoConferidas.Select(a => new ReuniaoNaTela
            { Reuniao = a.Reuniao, Quando = Iso(a.Quando), Titulo = a.Titulo })],
        VaiAte = r.VaiAte?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        Series = [.. r.Series.Select(s => new SerieNaTela { Chave = s.Chave, Nome = s.Nome, Reunioes = s.Reunioes })],
    };

    public static ItemNaTela Item(ItemDoProjeto i, DateOnly hoje)
    {
        var nasceu = DateOnly.FromDateTime(i.NasceuEm);
        var fim = i.FechouEm is { } f ? DateOnly.FromDateTime(f) : hoje;
        int? vencida = i.Tipo == ItemDoProjeto.Pendencia && i.Estado == "aberta" && i.PrazoEm is { } p && p < hoje
            ? hoje.DayNumber - p.DayNumber : null;
        return new ItemNaTela
        {
            Ref = i.Ref, Reuniao = i.Reuniao, Serie = i.Serie, Origem = i.Origem, Tipo = i.Tipo, Tema = i.Tema, Texto = i.Texto,
            Lado = i.Lado, Responsavel = i.Responsavel, Prazo = i.Prazo,
            PrazoEm = i.PrazoEm?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Estado = i.Estado, NasceuEm = Iso(i.NasceuEm), FechouEm = i.FechouEm is { } fe ? Iso(fe) : null,
            Mencoes = i.Mencoes, DiasAberta = Math.Max(0, fim.DayNumber - nasceu.DayNumber), DiasVencida = vencida,
            Historia = [.. i.Historia.Select(p => new PassoNaTela
                { Em = Iso(p.Em), Tipo = p.Tipo, Reuniao = p.Reuniao, Detalhe = p.Detalhe, Falas = [.. p.Falas] })],
        };
    }

    /// <summary>
    /// A data de cada pendente com prazo dito e sem data confirmada, e os itens
    /// abertos do projeto que nenhuma ligação desta ata alcança — o fim da
    /// conferência pergunta deles (desenho das pendências do projeto, §5).
    /// </summary>
    public static SugestoesDaConferencia Sugestoes(Conferencia c, DateOnly diaDaReuniao, RegistroDoProjeto registro,
                                                   DateOnly hoje)
    {
        var alcancados = c.Itens.Where(i => i.Liga is not null && !i.Fora)
            .Select(i => $"{i.Liga!.Reuniao}#{i.Liga.Item}").ToHashSet();
        return new SugestoesDaConferencia
        {
            Sugestoes = [.. c.Itens
                .Where(i => !i.Fora && i.Tipo == ItemDaConferencia.Pendente && i.PrazoEm is null && i.Prazo.Length > 0)
                .Select(i => (i.Id, Data: PrazoDito.Propor(i.Prazo, diaDaReuniao)))
                .Where(x => x.Data is not null)
                .Select(x => new SugestaoDePrazo
                    { Item = x.Id, PrazoEm = x.Data!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) })],
            Abertos = [.. registro.Itens.Where(i => i.Aberto && !alcancados.Contains(i.Ref)).Select(i => Item(i, hoje))],
        };
    }

    private static string Iso(DateTime t) => t.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
}

/// <summary>O briefing como a página o recebe (op <c>briefing</c>).</summary>
public sealed class BriefingNaTela
{
    [JsonPropertyName("projeto")] public string Projeto { get; init; } = "";
    [JsonPropertyName("posicao_em")] public string PosicaoEm { get; init; } = "";
    [JsonPropertyName("secoes")] public List<SecaoDoBriefingNaTela> Secoes { get; init; } = [];
    [JsonPropertyName("avisos")] public List<string> Avisos { get; init; } = [];
    [JsonPropertyName("tem_o_que_dizer")] public bool TemOQueDizer { get; init; }

    public static BriefingNaTela De(Briefing b) => new()
    {
        Projeto = b.Projeto, PosicaoEm = b.PosicaoEm, Avisos = [.. b.Avisos], TemOQueDizer = b.TemOQueDizer,
        Secoes = [.. b.Secoes.Select(s => new SecaoDoBriefingNaTela
        {
            Id = s.Id, Titulo = s.Titulo,
            Itens = [.. s.Itens.Select(i => new ItemDoBriefingNaTela { Ref = i.Ref, Texto = i.Texto })],
        })],
    };
}

public sealed class SecaoDoBriefingNaTela
{
    [JsonPropertyName("id")] public string Id { get; init; } = "";
    [JsonPropertyName("titulo")] public string Titulo { get; init; } = "";
    [JsonPropertyName("itens")] public List<ItemDoBriefingNaTela> Itens { get; init; } = [];
}

public sealed class ItemDoBriefingNaTela
{
    [JsonPropertyName("ref")] public string Ref { get; init; } = "";
    [JsonPropertyName("texto")] public string Texto { get; init; } = "";
}
