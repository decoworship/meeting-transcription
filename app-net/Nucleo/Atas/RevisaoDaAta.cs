using System.Text.Json.Serialization;

namespace MeetingApp.Nucleo.Atas;

/// <summary>Uma ação da pessoa na tela de conferência, como a ponte a recebe.</summary>
/// <remarks>
/// <see cref="Acao"/> é <c>aprovar</c>, <c>corrigir</c>, <c>tirar</c>,
/// <c>repor</c>, <c>adicionar</c>, <c>cabecalho</c>, <c>aprovar-abertura</c>,
/// <c>ligar</c>, <c>desligar</c>, <c>prazo-em</c>,
/// <c>concluir</c> ou <c>enviada</c>. Os outros campos são nulos quando não mudam.
/// </remarks>
public sealed class MudancaDaConferencia
{
    [JsonPropertyName("acao")] public string? Acao { get; set; }
    [JsonPropertyName("item")] public string? Item { get; set; }
    [JsonPropertyName("tipo")] public string? Tipo { get; set; }
    [JsonPropertyName("tema")] public string? Tema { get; set; }
    [JsonPropertyName("texto")] public string? Texto { get; set; }
    [JsonPropertyName("lado")] public string? Lado { get; set; }
    [JsonPropertyName("responsavel")] public string? Responsavel { get; set; }
    [JsonPropertyName("prazo")] public string? Prazo { get; set; }
    [JsonPropertyName("abertura")] public string? Abertura { get; set; }
    [JsonPropertyName("proxima_reuniao")] public string? ProximaReuniao { get; set; }

    /// <summary>A data do prazo, <c>AAAA-MM-DD</c>; vazio limpa.</summary>
    [JsonPropertyName("prazo_em")] public string? PrazoEm { get; set; }
    [JsonPropertyName("reuniao_alvo")] public string? ReuniaoAlvo { get; set; }
    [JsonPropertyName("item_alvo")] public string? ItemAlvo { get; set; }

    /// <summary><c>continua</c>, <c>fecha</c> ou <c>revisa</c>.</summary>
    [JsonPropertyName("como")] public string? Como { get; set; }

    /// <summary>
    /// Na ação <c>enviada</c>: <c>manual</c> (o padrão) ou <c>mailto</c>. O
    /// <c>gmail</c> só o app escreve, com a confirmação do Gmail na mão; vindo
    /// da tela, é recusado.
    /// </summary>
    [JsonPropertyName("modo")] public string? Modo { get; set; }

    /// <summary>Na ação <c>enviada</c>: para quem foi.</summary>
    [JsonPropertyName("para")] public List<string>? Para { get; set; }
}

/// <summary>
/// As ações da pessoa sobre o <c>conferencia.json</c>: aprovar, corrigir,
/// tirar, repor, acrescentar, concluir e marcar como enviada.
/// </summary>
/// <remarks>
/// <para>
/// Toda a regra mora aqui, onde a suíte alcança; a ponte só repassa. Todo erro
/// é <see cref="InvalidOperationException"/> com a frase que a tela mostra.
/// </para>
/// <para>
/// <b>Concluir</b> pede um a um só o que é suspeito — item com aviso e item a
/// confirmar — e aprova o resto em bloco. É o que mantém a conferência rápida
/// sem deixar passar justamente o item suspeito (desenho da ata conferida, §6).
/// </para>
/// </remarks>
public static class RevisaoDaAta
{
    public const string ArquivoDoEmail = "ata-email.md", EmailAnterior = "ata-email.anterior.md";

    /// <summary>O que impede concluir, na ordem dos itens. Vazio, pode concluir.</summary>
    public static IReadOnlyList<string> Bloqueios(Conferencia c)
    {
        var bloqueios = new List<string>();
        if (c.Abertura.Trim().Length > 0 && c.AberturaRevisao == ItemDaConferencia.AConferir)
            bloqueios.Add("A abertura ainda não foi vista");
        foreach (var i in c.Itens.Where(i => !i.Fora))
        {
            if (i.Tipo == ItemDaConferencia.AConfirmar)
                bloqueios.Add($"«{i.Texto}» ainda está a confirmar");
            if (i.Revisao == ItemDaConferencia.AConferir && i.Avisos.Count > 0)
                bloqueios.Add($"«{i.Texto}» tem aviso e ainda não foi visto");
            if (i.Tipo == ItemDaConferencia.Pendente && i.Lado.Trim().Length == 0)
                bloqueios.Add($"«{i.Texto}» está sem lado");
        }
        return bloqueios;
    }

    public static void Aplicar(Conferencia c, MudancaDaConferencia m, DateTimeOffset agora)
    {
        string acao = m.Acao ?? "";
        // Valida antes de marcar o começo: uma ação recusada não é a primeira ação.
        switch (acao)
        {
            case "aprovar":
            {
                var item = Item(c, m.Item);
                if (item.Tipo == ItemDaConferencia.AConfirmar)
                    throw new InvalidOperationException("um item a confirmar precisa de destino: resolvido, pendente ou fora");
                Comecar(c, agora);
                item.Revisao = ItemDaConferencia.Aprovado;
                break;
            }
            case "corrigir":
            {
                var item = Item(c, m.Item);
                if (m.Tipo is { } tipo && tipo != ItemDaConferencia.Resolvido && tipo != ItemDaConferencia.Pendente)
                    throw new InvalidOperationException("o item só pode ser resolvido ou pendente");
                if (m.Lado is { } lado && !LadoValido(lado))
                    throw new InvalidOperationException("o lado é nosso ou do cliente");
                if (m.Texto is { } texto && texto.Trim().Length == 0)
                    throw new InvalidOperationException("o item precisa de texto");
                if (m.PrazoEm is { } data && data.Trim().Length > 0 && !DataValida(data.Trim()))
                    throw new InvalidOperationException("a data do prazo é AAAA-MM-DD");
                Comecar(c, agora);
                if (m.Tipo is not null) item.Tipo = m.Tipo;
                if (m.Tema is not null) item.Tema = m.Tema.Trim();
                if (m.Texto is not null) item.Texto = m.Texto.Trim();
                if (m.Lado is not null) item.Lado = m.Lado.Trim();
                if (m.Responsavel is not null) item.Responsavel = m.Responsavel.Trim();
                if (m.Prazo is not null && m.Prazo.Trim() != item.Prazo)
                {
                    item.Prazo = m.Prazo.Trim();
                    // A data confirmada era do prazo antigo.
                    if (m.PrazoEm is null) item.PrazoEm = null;
                }
                if (m.PrazoEm is not null) item.PrazoEm = m.PrazoEm.Trim() is { Length: > 0 } d ? d : null;
                item.Revisao = ItemDaConferencia.Corrigido;
                break;
            }
            case "tirar":
            {
                var item = Item(c, m.Item);
                Comecar(c, agora);
                item.Revisao = ItemDaConferencia.Retirado;
                break;
            }
            case "repor":
            {
                var item = Item(c, m.Item);
                if (!item.Fora) throw new InvalidOperationException("só um item tirado pode voltar");
                Comecar(c, agora);
                item.Revisao = ItemDaConferencia.AConferir;
                break;
            }
            case "adicionar":
            {
                string tipo = m.Tipo ?? "";
                if (tipo != ItemDaConferencia.Resolvido && tipo != ItemDaConferencia.Pendente)
                    throw new InvalidOperationException("o item só pode ser resolvido ou pendente");
                if ((m.Texto ?? "").Trim().Length == 0)
                    throw new InvalidOperationException("o item precisa de texto");
                if (m.Lado is { } lado && !LadoValido(lado))
                    throw new InvalidOperationException("o lado é nosso ou do cliente");
                Comecar(c, agora);
                int maior = c.Itens.Select(i => i.Id.StartsWith('i') && int.TryParse(i.Id[1..], out int n) ? n : 0)
                    .DefaultIfEmpty(0).Max();
                c.Itens.Add(new ItemDaConferencia
                {
                    Id = "i" + (maior + 1), Tipo = tipo, Tema = (m.Tema ?? "").Trim(), Texto = m.Texto!.Trim(),
                    Lado = (m.Lado ?? "").Trim(), Responsavel = (m.Responsavel ?? "").Trim(),
                    Prazo = (m.Prazo ?? "").Trim(), Origem = "manual", Revisao = ItemDaConferencia.Aprovado,
                });
                break;
            }
            case "ligar":
            {
                var item = Item(c, m.Item);
                if (m.ReuniaoAlvo is not { Length: > 0 } || m.ItemAlvo is not { Length: > 0 })
                    throw new InvalidOperationException("diga a reunião e o item que este continua");
                if (!LigacaoDoItem.ComoValido(m.Como))
                    throw new InvalidOperationException("a ligação continua, fecha ou revisa o item");
                Comecar(c, agora);
                string texto = item.Liga is { } antes && antes.Reuniao == m.ReuniaoAlvo && antes.Item == m.ItemAlvo
                    ? antes.TextoDoAlvo : "";
                item.Liga = new LigacaoDoItem
                {
                    Reuniao = m.ReuniaoAlvo, Item = m.ItemAlvo, Como = m.Como!, Confirmada = true, TextoDoAlvo = texto,
                };
                break;
            }
            case "prazo-em":
            {
                // Só a data de um prazo que foi dito: não corrige o item, e por
                // isso não muda a revisão — a régua conta "corrigido" como erro.
                var item = Item(c, m.Item);
                string data = (m.PrazoEm ?? "").Trim();
                if (data.Length > 0 && !DataValida(data))
                    throw new InvalidOperationException("a data do prazo é AAAA-MM-DD");
                Comecar(c, agora);
                item.PrazoEm = data.Length > 0 ? data : null;
                break;
            }
            case "desligar":
            {
                var item = Item(c, m.Item);
                Comecar(c, agora);
                item.Liga = null;
                break;
            }
            case "aprovar-abertura":
                if (c.Abertura.Trim().Length == 0)
                    throw new InvalidOperationException("esta ata não tem abertura");
                Comecar(c, agora);
                c.AberturaRevisao = ItemDaConferencia.Aprovado;
                break;
            case "cabecalho":
                Comecar(c, agora);
                if (m.Abertura is not null)
                {
                    // Escrita pela pessoa, ou tirada por ela: vista, nos dois casos.
                    c.Abertura = m.Abertura.Trim();
                    c.AberturaRevisao = ItemDaConferencia.Corrigido;
                }
                if (m.ProximaReuniao is not null) c.ProximaReuniao = m.ProximaReuniao.Trim();
                break;
            case "concluir":
            {
                if (Bloqueios(c) is { Count: > 0 } bloqueios)
                    throw new InvalidOperationException(bloqueios[0]);
                Comecar(c, agora);
                foreach (var i in c.Itens.Where(i => i.Revisao == ItemDaConferencia.AConferir))
                    i.Revisao = ItemDaConferencia.Aprovado;
                c.Estado = Conferencia.Conferida;
                c.ConcluidaEm = agora.ToString("o");
                break;
            }
            case "enviada":
                if (c.Estado != Conferencia.Conferida)
                    throw new InvalidOperationException("só a ata conferida pode ser marcada como enviada");
                string modo = m.Modo ?? "manual";
                if (modo != "manual" && modo != "mailto")
                    throw new InvalidOperationException("a ata só pode ser marcada como enviada à mão ou pelo programa de e-mail");
                Comecar(c, agora);
                var para = (m.Para ?? []).Select(e => e.Trim()).Where(Envio.Destinatarios.Valido).ToList();
                c.Envios.Add(new EnvioDaAta { Em = agora.ToString("o"), Modo = modo, Para = para.Count > 0 ? para : null });
                break;
            default:
                throw new InvalidOperationException($"ação desconhecida: {acao}");
        }
    }

    /// <summary>
    /// Lê o registro da pasta, aplica, <b>salva e só então deriva</b> os
    /// arquivos da ata, sem mudar a data do <c>ata.md</c>.
    /// </summary>
    /// <remarks>
    /// Nessa ordem por causa do <c>ata.md</c> aberto no Word ou preso pelo
    /// OneDrive: a ação da pessoa já está no registro quando a derivação falha,
    /// o erro sobe para a tela, e a próxima ação deriva de novo.
    /// </remarks>
    public static Conferencia AplicarNaPasta(string pasta, MudancaDaConferencia m, NomesDosLados nomes,
                                             DateTimeOffset agora)
    {
        var c = Conferencia.Ler(pasta) ?? throw new InvalidOperationException("esta ata não tem conferência");
        Aplicar(c, m, agora);
        c.Salvar(pasta);
        ArquivosDaAta.Derivar(pasta, c, nomes, manterData: true);

        if (m.Acao == "enviada")
        {
            // O texto daquela hora é o gabarito da régua (§9): o que foi ao cliente.
            string email = Path.Combine(pasta, ArquivoDoEmail);
            if (File.Exists(email))
                File.Copy(email, Path.Combine(pasta, EmailAnterior), overwrite: true);
            File.Copy(Path.Combine(pasta, "ata.md"), email, overwrite: true);
        }
        return c;
    }

    /// <summary>
    /// A proposta do Claude vira o rascunho: o que havia é arquivado, e o
    /// arquivo da proposta some.
    /// </summary>
    /// <remarks>
    /// É o gesto da pessoa, no app. O processo do MCP só escreve a proposta;
    /// nada do que a pessoa já tem muda sem isto (desenho, §8.2). Escreve data
    /// nova no <c>ata.md</c>: é uma ata nova.
    /// </remarks>
    public static Conferencia UsarProposta(string pasta, NomesDosLados nomes)
    {
        var proposta = Conferencia.LerProposta(pasta)
            ?? throw new InvalidOperationException("não há proposta do Claude para esta reunião");
        // A proposta nasce rascunho, diga o arquivo o que disser: só a pessoa conclui.
        proposta.Estado = Conferencia.Rascunho;
        proposta.ComecouEm = proposta.ConcluidaEm = null;
        proposta.AberturaRevisao = ItemDaConferencia.AConferir;
        proposta.Envios = [];
        proposta.ContinuarOsIdsDe(Conferencia.DeOndeContinuar(pasta));
        ArquivosDaAta.Arquivar(pasta);
        proposta.Salvar(pasta);
        ArquivosDaAta.Derivar(pasta, proposta, nomes, manterData: false);
        File.Delete(Path.Combine(pasta, Conferencia.ArquivoDaProposta));
        return proposta;
    }

    /// <summary>Apaga a proposta, e não reclama se ela não existe.</summary>
    public static void DescartarProposta(string pasta) =>
        File.Delete(Path.Combine(pasta, Conferencia.ArquivoDaProposta));

    private static ItemDaConferencia Item(Conferencia c, string? id) =>
        c.Itens.FirstOrDefault(i => id is not null && i.Id == id)
        ?? throw new InvalidOperationException("este item não existe mais — a ata mudou; abra a ata de novo");

    private static bool DataValida(string data) =>
        DateOnly.TryParseExact(data, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                               System.Globalization.DateTimeStyles.None, out _);

    private static bool LadoValido(string lado) => lado.Trim() is "nosso" or "cliente" or "";

    private static void Comecar(Conferencia c, DateTimeOffset agora) => c.ComecouEm ??= agora.ToString("o");
}
