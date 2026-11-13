using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Claude;

namespace MeetingApp.Nucleo.Projeto;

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
    public static RegistroDoProjeto Ler(string raiz, string cliente, string projeto, string? semAReuniao = null)
    {
        var chave = Chave(cliente, projeto);
        var atas = new Acervo(raiz).Listar()
            .Where(r => r.Id != semAReuniao && Chave(r.Cliente ?? "", r.Projeto ?? "") == chave)
            .Select(Ata);
        return RegistroDoProjeto.Montar(atas, ArquivoDoProjeto.Ler(raiz, cliente, projeto));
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
