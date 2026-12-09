using System.Globalization;
using MeetingApp.Nucleo.Atas;

namespace MeetingApp.Nucleo.Projeto;

/// <summary>Uma linha do briefing, como vai sair no texto.</summary>
public sealed record ItemDoBriefing(string Ref, string Texto);

/// <summary>Uma seção do briefing: <c>cliente</c>, <c>nosso</c>, <c>decidido</c>, <c>entregue</c> ou <c>proxima</c>.</summary>
public sealed record SecaoDoBriefing(string Id, string Titulo, IReadOnlyList<ItemDoBriefing> Itens);

/// <summary>
/// O briefing antes de uma reunião: o que está pendente de cada lado, o que se
/// decidiu na última, o que foi entregue desde então, e a próxima reunião.
/// </summary>
/// <remarks>
/// <para>
/// Sem modelo: sai inteiro do registro do projeto, que só tem o que uma pessoa
/// conferiu (desenho do briefing, §4). A nota interna, o item retirado, o
/// rascunho e a fala citada nunca entram — o texto pode ir ao cliente.
/// </para>
/// <para>
/// <b>Por série</b> (passo 2, 13/11/2026): com a série, "a última reunião" é a
/// última daquela série — a diária não fala do que a semanal decidiu como se
/// fosse dela. As pendências abertas são do projeto inteiro: elas atravessam as
/// séries. Os avisos (atraso, prazo vencido) ficam só na tela.
/// </para>
/// </remarks>
public sealed class Briefing
{
    public string Projeto { get; private init; } = "";

    /// <summary>"dd/MM": o dia a que o briefing se refere.</summary>
    public string PosicaoEm { get; private init; } = "";

    /// <summary>Só as seções que têm item, na ordem: cliente, nosso, decidido, entregue, próxima.</summary>
    public IReadOnlyList<SecaoDoBriefing> Secoes { get; private init; } = [];

    /// <summary>O que pode estar errado no briefing. Só para a tela, nunca no texto.</summary>
    public IReadOnlyList<string> Avisos { get; private init; } = [];

    public bool TemOQueDizer => Secoes.Count > 0;

    /// <param name="serie">A chave da série (de <see cref="RegistroDoProjeto.Series"/>), ou nulo para o projeto todo.</param>
    public static Briefing Montar(RegistroDoProjeto r, string projeto, NomesDosLados nomes, DateOnly hoje, string? serie = null)
    {
        var secoes = new List<SecaoDoBriefing>();
        var ultima = serie is null ? r.Conferidas.LastOrDefault() : r.Conferidas.LastOrDefault(a => a.Serie == serie);

        void Pendentes(string lado, string? nome, string semNome)
        {
            var itens = r.Abertas(lado).Select(i => new ItemDoBriefing(i.Ref, LinhaDaPendencia(i, hoje))).ToList();
            if (itens.Count > 0) secoes.Add(new SecaoDoBriefing(lado, nome is { Length: > 0 } ? $"Pendentes — {nome}" : semNome, itens));
        }
        Pendentes("cliente", nomes.Cliente, "Pendentes do cliente");
        Pendentes("nosso", nomes.Casa, "Pendentes do nosso lado");

        if (ultima is not null)
        {
            var decidido = r.Itens
                .Where(i => i.Tipo == ItemDoProjeto.Decisao && i.Estado == "vigente" && i.Reuniao == ultima.Reuniao)
                .Select(i => new ItemDoBriefing(i.Ref, i.Tema.Length > 0 ? $"{i.Tema}: {i.Texto}" : i.Texto)).ToList();
            if (decidido.Count > 0)
                secoes.Add(new SecaoDoBriefing("decidido", $"Decidido na última reunião ({Dm(ultima.Quando)})", decidido));

            var entregue = r.Itens
                .Where(i => i.Tipo == ItemDoProjeto.Pendencia && i.Estado == "concluida" && i.FechouEm > ultima.Quando)
                .OrderBy(i => i.FechouEm).Select(i => new ItemDoBriefing(i.Ref, i.Texto)).ToList();
            if (entregue.Count > 0)
                secoes.Add(new SecaoDoBriefing("entregue", "Entregue desde a última reunião", entregue));

            if (ultima.ProximaReuniao.Length > 0)
                secoes.Add(new SecaoDoBriefing("proxima", "Próxima reunião", [new ItemDoBriefing("proxima", ultima.ProximaReuniao)]));
        }

        var avisos = new List<string>();
        if (r.Conferidas.Count == 0)
        {
            avisos.Add("Este projeto ainda não tem ata conferida.");
        }
        else if (r.NaoConferidas.FirstOrDefault(a => a.Quando > r.VaiAte) is { } falta)
        {
            avisos.Add($"A reunião de {Dm(falta.Quando)} deste projeto ainda não foi conferida. O briefing vai até {Dm(r.VaiAte!.Value)}.");
        }
        int vencidas = r.Itens.Count(i => i.Tipo == ItemDoProjeto.Pendencia && i.Estado == "aberta" && Vencida(i, hoje));
        if (vencidas == 1) avisos.Add("Há 1 pendência com prazo vencido — confira se já foi entregue antes de mandar.");
        else if (vencidas > 1) avisos.Add($"Há {vencidas} pendências com prazo vencido — confira se alguma já foi entregue antes de mandar.");

        return new Briefing
        {
            Projeto = projeto, PosicaoEm = hoje.ToString("dd/MM", CultureInfo.InvariantCulture),
            Secoes = secoes, Avisos = avisos,
        };
    }

    /// <summary>
    /// A regra de "vencida": prazo datado e anterior a hoje. Uma só, porque o
    /// texto do briefing, o aviso e as contagens do cartão têm de concordar.
    /// </summary>
    internal static bool Vencida(ItemDoProjeto i, DateOnly hoje) => i.PrazoEm is { } p && p < hoje;

    private static string LinhaDaPendencia(ItemDoProjeto i, DateOnly hoje)
    {
        string quem = string.Join(", ", new[] { i.Responsavel, i.Prazo }.Where(x => x.Length > 0));
        string linha = quem.Length > 0 ? $"{i.Texto}: {quem}" : i.Texto;
        return Vencida(i, hoje) ? linha + " (vencida)" : linha;
    }

    private static string Dm(DateTime t) => t.ToString("dd/MM", CultureInfo.InvariantCulture);
}
