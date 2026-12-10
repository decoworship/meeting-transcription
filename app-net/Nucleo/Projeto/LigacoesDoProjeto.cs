using MeetingApp.Nucleo.Atas;

namespace MeetingApp.Nucleo.Projeto;

/// <summary>
/// A ligação da ata nova ao que já existe no projeto, sugerida por semelhança
/// de palavras — o caminho sem modelo.
/// </summary>
/// <remarks>
/// <b>Sempre por confirmar.</b> A sugestão grava a ligação com
/// <c>Confirmada = false</c>, e ligação não confirmada não vira acontecimento: o
/// app nunca fecha, cobra ou revê um item sozinho. A pessoa confirma ou desfaz na
/// tela de conferência (desenho das pendências do projeto, §5).
/// </remarks>
public static class LigacoesDoProjeto
{
    /// <summary>Daqui para cima, a sugestão aparece.</summary>
    public const double Corte = 0.5;

    /// <summary>Jaccard sobre as palavras de quatro letras ou mais, sem acento e em minúscula.</summary>
    public static double Semelhanca(string a, string b)
    {
        var pa = Palavras(a);
        var pb = Palavras(b);
        if (pa.Count == 0 || pb.Count == 0) return 0;
        return (double)pa.Intersect(pb).Count() / pa.Union(pb).Count();
    }

    private static HashSet<string> Palavras(string texto)
    {
        var palavras = new HashSet<string>();
        var atual = new System.Text.StringBuilder();
        foreach (char c in AtaDeFormalizacao.SemAcento(texto ?? "") + " ")
        {
            if (char.IsLetterOrDigit(c)) { atual.Append(c); continue; }
            if (atual.Length >= 4) palavras.Add(atual.ToString());
            atual.Clear();
        }
        return palavras;
    }

    /// <summary>
    /// Para cada item que não está fora e não tem ligação, o item aberto do
    /// registro mais parecido. Devolve quantas sugeriu.
    /// </summary>
    /// <remarks>
    /// Pendente sobre pendência continua; resolvido sobre pendência fecha;
    /// resolvido sobre decisão revisa. Pendente sobre decisão não se liga.
    /// </remarks>
    public static int Sugerir(Conferencia c, RegistroDoProjeto registro)
    {
        int sugeridas = 0;
        var abertos = registro.Itens.Where(i => i.Aberto).ToList();
        foreach (var item in c.Itens)
        {
            if (item.Fora || item.Liga is not null || item.Tipo == ItemDaConferencia.AConfirmar) continue;
            bool resolvido = item.Tipo == ItemDaConferencia.Resolvido;
            var candidatos = resolvido ? abertos : abertos.Where(i => i.Tipo == ItemDoProjeto.Pendencia);
            var melhor = candidatos
                .Select(alvo => (Alvo: alvo, Nota: Semelhanca(item.Texto, alvo.Texto)))
                .Where(x => x.Nota >= Corte)
                .OrderByDescending(x => x.Nota).ThenByDescending(x => x.Alvo.NasceuEm)
                .FirstOrDefault();
            if (melhor.Alvo is null) continue;

            item.Liga = new LigacaoDoItem
            {
                Reuniao = melhor.Alvo.Reuniao, Item = melhor.Alvo.Item, Confirmada = false,
                TextoDoAlvo = melhor.Alvo.Texto,
                Como = !resolvido ? LigacaoDoItem.Continua
                    : melhor.Alvo.Tipo == ItemDoProjeto.Pendencia ? LigacaoDoItem.Fecha : LigacaoDoItem.Revisa,
            };
            sugeridas++;
        }
        return sugeridas;
    }

    /// <summary>
    /// A sugestão sobre a ata de uma pasta, contra o registro do projeto dela sem
    /// ela mesma. Sem cliente ou projeto, nada. Nunca lança: é um conforto, e não
    /// pode derrubar a geração da ata.
    /// </summary>
    public static void SugerirNaPasta(string raiz, string pasta)
    {
        try
        {
            var c = Conferencia.Ler(pasta);
            if (c is null) return;
            var vinculo = DadosDaReuniao.Ler(pasta);
            if (vinculo.Cliente is not { Length: > 0 } cliente || vinculo.Projeto is not { Length: > 0 } projeto) return;
            var registro = LeitorDoProjeto.Ler(raiz, cliente, projeto, semAReuniao: Path.GetFileName(pasta));
            if (Sugerir(c, registro) > 0) c.Salvar(pasta);
        }
        catch (Exception)
        {
            // Sem sugestão, a pessoa liga à mão na conferência.
        }
    }
}
