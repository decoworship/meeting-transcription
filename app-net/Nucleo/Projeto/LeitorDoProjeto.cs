using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Claude;

namespace MeetingApp.Nucleo.Projeto;

/// <summary>Um projeto e o registro dele, como o painel dos projetos o lê.</summary>
public sealed record ProjetoLido(string Cliente, string Projeto, RegistroDoProjeto Registro);

/// <summary>Do acervo no disco ao <see cref="RegistroDoProjeto"/>.</summary>
/// <remarks>
/// O projeto é o par cliente e projeto do vínculo, <b>sem acento e sem caixa</b>:
/// "Acme Bebidas" e "acme bebidas" são o mesmo. Nada é guardado — cada leitura
/// monta o registro de novo; se pesar, o cache entra depois e nunca vira a fonte
/// (desenho das pendências do projeto, §4.3).
/// </remarks>
public static class LeitorDoProjeto
{
    /// <param name="semAReuniao">Uma reunião a deixar de fora — a que está sendo ligada ao resto.</param>
    public static RegistroDoProjeto Ler(string raiz, string cliente, string projeto, string? semAReuniao = null) =>
        Ler(raiz, new Acervo(raiz).Listar(), cliente, projeto, semAReuniao);

    /// <summary>O mesmo, sobre as reuniões já listadas: quem lê vários projetos lista o acervo uma vez só.</summary>
    public static RegistroDoProjeto Ler(string raiz, IEnumerable<ReuniaoNoAcervo> reunioes, string cliente,
                                        string projeto, string? semAReuniao = null)
    {
        var chave = Chave(cliente, projeto);
        var atas = reunioes
            .Where(r => r.Id != semAReuniao && Chave(r.Cliente ?? "", r.Projeto ?? "") == chave)
            .Select(Ata);
        return RegistroDoProjeto.Montar(atas, ArquivoDoProjeto.Ler(raiz, cliente, projeto));
    }

    /// <summary>
    /// Os projetos do cadastro e os que só as gravações conhecem, cada um com o
    /// seu registro, de uma lista de reuniões já lida.
    /// </summary>
    /// <remarks>
    /// <para>
    /// É o painel dos projetos: uma leitura do acervo para todos, e não uma por
    /// projeto. No acervo do dono (251 reuniões, 24 projetos cadastrados, 14
    /// eventos), pelo WSL, foram 268 s contra 17 s (09/12/2026).
    /// </para>
    /// <para>
    /// <b>As gravações também dizem que projetos existem.</b> Apagar um projeto
    /// deixa as reuniões onde estão, renomear religava só o cadastro até o UI-10
    /// (10/12/2026) — e há acervo renomeado antes disso —, e o chip da
    /// reunião aceita um nome que o cadastro não tem: em todos esses casos as
    /// pendências moram num nome que só as gravações conhecem, e contá-las só
    /// pelo cadastro as escondia. O cadastro manda no nome quando os dois
    /// conhecem o projeto; sem cadastro, vale o nome da reunião mais recente.
    /// </para>
    /// </remarks>
    /// <param name="cadastrados">Os projetos do cadastro (<c>projects.json</c>), na ordem em que devem vir.</param>
    public static List<ProjetoLido> PorProjeto(string raiz, IReadOnlyList<ReuniaoNoAcervo> reunioes,
                                               IEnumerable<(string Cliente, string Projeto)> cadastrados)
    {
        var grupos = reunioes
            .Where(r => r.Cliente is { Length: > 0 } || r.Projeto is { Length: > 0 })
            .GroupBy(r => Chave(r.Cliente ?? "", r.Projeto ?? ""))
            .ToDictionary(g => g.Key, g => g.ToList());

        var nomes = new List<(string Chave, string Cliente, string Projeto)>();
        var vistos = new HashSet<string>();
        foreach (var (c, p) in cadastrados)
            if (vistos.Add(Chave(c, p))) nomes.Add((Chave(c, p), c, p));
        foreach (var (chave, g) in grupos)
        {
            if (!vistos.Add(chave)) continue;
            var ultima = g.MaxBy(r => (r.Quando, r.Id))!;
            nomes.Add((chave, ultima.Cliente ?? "", ultima.Projeto ?? ""));
        }

        return [.. nomes.Select(x => new ProjetoLido(x.Cliente, x.Projeto, RegistroDoProjeto.Montar(
            grupos.TryGetValue(x.Chave, out var g) ? g.Select(Ata) : [],
            ArquivoDoProjeto.Ler(raiz, x.Cliente, x.Projeto))))];
    }

    /// <summary>
    /// Para cada reunião com ata conferida, quantas pendências que nasceram nela
    /// continuam abertas no projeto. Nunca lança: um projeto ilegível não entra.
    /// </summary>
    /// <remarks>
    /// <para>
    /// É o número que a lista de reuniões mostra: a formalização não tem caixinha,
    /// e a pendência fechada numa reunião posterior deixa de contar na de origem.
    /// </para>
    /// <para>
    /// <b>Só as pastas com <c>conferencia.json</c> são lidas.</b> A lista chama
    /// isto a cada pedido, e ler o acervo inteiro custou 5,7 s em 210 reuniões
    /// (13/11/2026, pelo WSL): sem <c>reuniao.json</c>, o vínculo sai da
    /// transcrição inteira. Só ata conferida alimenta o registro, e toda ata
    /// conferida tem o arquivo — as outras não mudam a contagem.
    /// </para>
    /// </remarks>
    public static Dictionary<string, int> AbertasPorReuniao(string raiz)
    {
        var abertas = new Dictionary<string, int>();
        var acervo = new Acervo(raiz);
        var conferidas = new List<(ReuniaoNoAcervo Reuniao, AtaDoProjeto Ata)>();
        try
        {
            foreach (string pasta in Directory.EnumerateDirectories(raiz))
            {
                if (!File.Exists(Path.Combine(pasta, Conferencia.NomeDoArquivo))) continue;
                if (acervo.Achar(Path.GetFileName(pasta)) is not { } r) continue;
                if (r.Cliente is not { Length: > 0 } && r.Projeto is not { Length: > 0 }) continue;
                var ata = Ata(r);
                if (ata.Conferencia?.Estado == Conferencia.Conferida) conferidas.Add((r, ata));
            }
        }
        catch (Exception)
        {
            return abertas;
        }

        foreach (var grupo in conferidas.GroupBy(x => Chave(x.Reuniao.Cliente ?? "", x.Reuniao.Projeto ?? "")))
        {
            try
            {
                var primeira = grupo.First().Reuniao;
                var registro = RegistroDoProjeto.Montar(grupo.Select(x => x.Ata),
                    ArquivoDoProjeto.Ler(raiz, primeira.Cliente ?? "", primeira.Projeto ?? ""));
                foreach (var (_, a) in grupo)
                    abertas[a.Reuniao] = registro.Itens.Count(i =>
                        i.Reuniao == a.Reuniao && i.Tipo == ItemDoProjeto.Pendencia && i.Estado == "aberta");
            }
            catch (Exception)
            {
                // Um projeto ilegível não pode esconder a contagem dos outros.
            }
        }
        return abertas;
    }

    private static AtaDoProjeto Ata(ReuniaoNoAcervo r) =>
        new(r.Id, r.Quando, r.Titulo, Conferencia.Ler(r.Pasta), r.TemAta, SerieDaReuniao.Ler(r.Pasta));

    private static string Chave(string cliente, string projeto) =>
        ArquivoDoProjeto.Chave(cliente) + "--" + ArquivoDoProjeto.Chave(projeto);
}
