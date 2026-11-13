using System.Globalization;
using MeetingApp.Nucleo.Atas;

namespace MeetingApp.Nucleo.Projeto;

/// <summary>Uma reunião do projeto como o registro a lê: quando, e a conferência dela.</summary>
/// <param name="TemAta">Tem <c>ata.md</c>, conferida ou não — para dizer até onde o painel vai.</param>
/// <param name="Serie">A reunião recorrente de que ela faz parte, ou nulo se avulsa.</param>
public sealed record AtaDoProjeto(string Reuniao, DateTime Quando, string? Titulo, Conferencia? Conferencia, bool TemAta,
                                  SerieDaReuniao? Serie = null);

/// <summary>Uma ata conferida como o registro a viu: quando, de que série, e a próxima reunião que ela disse.</summary>
public sealed record AtaConferida(string Reuniao, DateTime Quando, string? Serie, string ProximaReuniao);

/// <summary>Uma série do projeto, com o título da reunião mais recente dela.</summary>
public sealed record SerieDoProjeto(string Chave, string Nome, int Reunioes);

/// <summary>Um passo da história de um item.</summary>
/// <param name="Tipo">
/// <c>criado</c>, <c>cobrado</c>, <c>prazo</c>, <c>responsavel</c>, <c>concluido</c>,
/// <c>cancelado</c>, <c>reaberto</c>, <c>revista</c>, <c>revisou</c> ou <c>nota</c>.
/// </param>
/// <param name="Reuniao">A reunião em que aconteceu, ou nulo quando foi fora de reunião.</param>
/// <param name="Falas">As falas da reunião que o sustentam, quando há.</param>
public sealed record Passo(DateTime Em, string Tipo, string? Reuniao, IReadOnlyList<FalaCitada> Falas, string Detalhe);

/// <summary>Uma pendência ou uma decisão do projeto, com a história dela.</summary>
public sealed class ItemDoProjeto
{
    public const string Pendencia = "pendencia", Decisao = "decisao";

    /// <summary>A reunião em que nasceu; vazio para o item acrescentado na página.</summary>
    public string Reuniao { get; init; } = "";
    public string Item { get; init; } = "";

    /// <summary><c>reunião#iN</c>, ou <c>mN</c> para o item manual. É a identidade do item no projeto.</summary>
    public string Ref => Reuniao.Length > 0 ? $"{Reuniao}#{Item}" : Item;
    public string Tipo { get; init; } = Pendencia;

    /// <summary><c>ata</c>, <c>manual</c> ou <c>claude</c>: de onde o item entrou no projeto.</summary>
    public string Origem { get; init; } = "ata";
    public string Tema { get; set; } = "";
    public string Texto { get; set; } = "";
    public string Lado { get; set; } = "";
    public string Responsavel { get; set; } = "";
    public string Prazo { get; set; } = "";
    public DateOnly? PrazoEm { get; set; }

    /// <summary>A chave da série da reunião em que nasceu; nulo para avulsa e item manual.</summary>
    public string? Serie { get; init; }

    /// <summary>Pendência: <c>aberta</c>, <c>concluida</c>, <c>cancelada</c>. Decisão: <c>vigente</c>, <c>revista</c>.</summary>
    public string Estado { get; set; } = "aberta";
    public DateTime NasceuEm { get; init; }
    public DateTime? FechouEm { get; set; }

    /// <summary>1 ao nascer, mais 1 a cada reunião que o cobrou.</summary>
    public int Mencoes { get; set; } = 1;
    public List<Passo> Historia { get; } = [];
    public bool Aberto => Estado is "aberta" or "vigente";
}

/// <summary>Uma ligação ou um acontecimento cujo alvo não existe no registro.</summary>
/// <param name="Alvo">A referência que não se achou (<c>reunião#iN</c>).</param>
public sealed record LigacaoPerdida(string Reuniao, string Item, string Texto, string Alvo);

/// <summary>
/// As pendências e as decisões de um projeto, <b>derivadas</b> das atas
/// conferidas e do que aconteceu fora delas.
/// </summary>
/// <remarks>
/// <para>
/// Uma função pura, e nada guardado: os itens moram no <c>conferencia.json</c> de
/// cada reunião, e um segundo arquivo com os mesmos fatos envelheceria no dia em
/// que uma ata fosse refeita por outro caminho (desenho das pendências do
/// projeto, §4.3).
/// </para>
/// <para>
/// <b>Só entra o que saiu de ata conferida</b>, e só ligação confirmada vira
/// acontecimento: o app nunca fecha, cobra ou revê um item sozinho. A ordem é a
/// da data da reunião, e não a da conferência; uma ligação para uma reunião
/// posterior, ou para um item que sumiu, vai para <see cref="Perdidas"/>, e o
/// item nasce como novo — nunca cai em outro.
/// </para>
/// </remarks>
public sealed class RegistroDoProjeto
{
    public IReadOnlyList<ItemDoProjeto> Itens { get; private init; } = [];
    public IReadOnlyList<LigacaoPerdida> Perdidas { get; private init; } = [];

    /// <summary>As reuniões que têm ata e ainda não foram conferidas: o painel não as vê.</summary>
    public IReadOnlyList<AtaDoProjeto> NaoConferidas { get; private init; } = [];

    /// <summary>A data da última ata conferida: até onde o painel vai.</summary>
    public DateTime? VaiAte { get; private init; }

    /// <summary>As atas conferidas, em ordem de data: é delas que o briefing sai.</summary>
    public IReadOnlyList<AtaConferida> Conferidas { get; private init; } = [];

    /// <summary>A próxima reunião que a última ata conferida registrou, ou vazio.</summary>
    public string ProximaReuniaoDita => Conferidas.Count > 0 ? Conferidas[^1].ProximaReuniao : "";

    /// <summary>As séries das reuniões do projeto, da com mais reuniões para a com menos.</summary>
    public IReadOnlyList<SerieDoProjeto> Series { get; private init; } = [];

    public static RegistroDoProjeto Montar(IEnumerable<AtaDoProjeto> atas, ArquivoDoProjeto arquivo)
    {
        var ordenadas = atas.OrderBy(a => a.Quando).ThenBy(a => a.Reuniao, StringComparer.Ordinal).ToList();
        var conferidas = ordenadas.Where(a => a.Conferencia?.Estado == Conferencia.Conferida).ToList();
        var serieDe = JuntarSeries(ordenadas);

        // Tudo o que acontece, numa linha só do tempo. No empate, a ata vem antes
        // do acontecimento: ele é aplicado depois de todas as atas até aquele instante.
        var linha = new List<(DateTime Em, int Ordem, Action Aplicar)>();
        var itens = new Dictionary<string, ItemDoProjeto>();
        var perdidas = new List<LigacaoPerdida>();

        foreach (var m in arquivo.Itens)
        {
            var quando = Relogio(m.CriadoEm) ?? DateTime.MinValue;
            linha.Add((quando, 0, () => Nascer(itens, new ItemDoProjeto
            {
                Reuniao = "", Item = m.Id, NasceuEm = quando, Origem = m.Origem,
                Tipo = m.Tipo == ItemDaConferencia.Resolvido ? ItemDoProjeto.Decisao : ItemDoProjeto.Pendencia,
                Estado = m.Tipo == ItemDaConferencia.Resolvido ? "vigente" : "aberta",
                Tema = m.Tema, Texto = m.Texto, Lado = m.Lado, Responsavel = m.Responsavel, Prazo = m.Prazo,
                PrazoEm = Dia(m.PrazoEm),
            }, m.Reuniao, m.Falas)));
        }
        foreach (var ata in conferidas)
            linha.Add((ata.Quando, 1, () => AplicarAta(ata, serieDe.GetValueOrDefault(ata.Reuniao), itens, perdidas)));
        foreach (var a in arquivo.Acontecimentos)
            linha.Add((Relogio(a.Em) ?? DateTime.MaxValue, 2, () => AplicarAcontecimento(a, itens, perdidas)));

        foreach (var (_, _, aplicar) in linha.OrderBy(x => x.Em).ThenBy(x => x.Ordem))
            aplicar();

        // Estável: cobrado, reaberto e prazo da mesma reunião têm o mesmo
        // instante, e a ordem em que foram aplicados é a que conta.
        foreach (var i in itens.Values)
        {
            var emOrdem = i.Historia.OrderBy(p => p.Em).ToList();
            i.Historia.Clear();
            i.Historia.AddRange(emOrdem);
        }

        return new RegistroDoProjeto
        {
            Itens = [.. itens.Values.OrderBy(i => i.NasceuEm).ThenBy(i => i.Ref, StringComparer.Ordinal)],
            Perdidas = perdidas,
            NaoConferidas = [.. ordenadas.Where(a => a.TemAta && a.Conferencia?.Estado != Conferencia.Conferida)],
            VaiAte = conferidas.Count > 0 ? conferidas[^1].Quando : null,
            Conferidas = [.. conferidas.Select(a => new AtaConferida(a.Reuniao, a.Quando,
                serieDe.GetValueOrDefault(a.Reuniao), a.Conferencia!.ProximaReuniao.Trim()))],
            Series = [.. ordenadas.Where(a => serieDe.ContainsKey(a.Reuniao)).GroupBy(a => serieDe[a.Reuniao])
                .Select(g => new SerieDoProjeto(g.Key, g.Last().Serie!.Nome, g.Count()))
                .OrderByDescending(s => s.Reunioes).ThenBy(s => s.Nome, StringComparer.Ordinal)],
        };
    }

    /// <summary>As pendências abertas de um lado, mais antigas primeiro.</summary>
    public IEnumerable<ItemDoProjeto> Abertas(string lado) =>
        Itens.Where(i => i.Tipo == ItemDoProjeto.Pendencia && i.Estado == "aberta" && i.Lado == lado);

    public ItemDoProjeto? Achar(string referencia) => Itens.FirstOrDefault(i => i.Ref == referencia);

    // ------------------------------------------------------------------ as atas

    /// <summary>
    /// A série de cada reunião, juntando o que é a mesma série por um de dois
    /// lados: o mesmo evento recorrente, ou o mesmo título sem acento e sem caixa.
    /// </summary>
    /// <remarks>
    /// Medido no acervo do dono em 13/11/2026: a semanal de um cliente saiu em três
    /// séries — o evento recorrente foi recriado, e o título perdeu o acento. Só o
    /// evento parte a série quando ele é recriado; só o título, quando ela é
    /// renomeada. A chave da série juntada é a da reunião mais recente dela.
    /// </remarks>
    private static Dictionary<string, string> JuntarSeries(List<AtaDoProjeto> ordenadas)
    {
        var pai = new Dictionary<string, string>();
        string Raiz(string k)
        {
            while (pai[k] != k) k = pai[k] = pai[pai[k]];
            return k;
        }
        void Unir(string a, string b)
        {
            pai.TryAdd(a, a);
            pai.TryAdd(b, b);
            pai[Raiz(a)] = Raiz(b);
        }

        var comSerie = ordenadas.Where(a => a.Serie is not null).ToList();
        foreach (var a in comSerie)
        {
            string titulo = "titulo:" + AtaDeFormalizacao.SemAcento(a.Serie!.Nome);
            // O tipo que a pessoa deu é a série, e não se junta a uma automática
            // só porque o título coincide.
            if (a.Serie.Nome.Length > 0 && !a.Serie.Chave.StartsWith("tipo:", StringComparison.Ordinal))
                Unir(a.Serie.Chave, titulo);
            else pai.TryAdd(a.Serie.Chave, a.Serie.Chave);
        }

        // A chave de cada grupo: a da série da reunião mais recente dele.
        var nomeDoGrupo = new Dictionary<string, string>();
        foreach (var a in comSerie) nomeDoGrupo[Raiz(a.Serie!.Chave)] = a.Serie.Chave;
        return comSerie.ToDictionary(a => a.Reuniao, a => nomeDoGrupo[Raiz(a.Serie!.Chave)]);
    }

    private static void AplicarAta(AtaDoProjeto ata, string? serie, Dictionary<string, ItemDoProjeto> itens,
                                   List<LigacaoPerdida> perdidas)
    {
        foreach (var item in ata.Conferencia!.Itens)
        {
            if (item.Fora || item.Tipo == ItemDaConferencia.AConfirmar) continue;
            bool decisao = item.Tipo == ItemDaConferencia.Resolvido;
            ItemDoProjeto? revisada = null;

            if (item.Liga is { Confirmada: true } liga)
            {
                string alvoRef = $"{liga.Reuniao}#{liga.Item}";
                if (!itens.TryGetValue(alvoRef, out var alvo))
                {
                    // Alvo que sumiu (ata refeita), ou de uma reunião posterior: o item nasce
                    // como novo e a ligação fica dita, em vez de cair em outro item.
                    perdidas.Add(new LigacaoPerdida(ata.Reuniao, item.Id, item.Texto, alvoRef));
                }
                else
                {
                    switch (liga.Como)
                    {
                        case LigacaoDoItem.Continua:
                            Cobrar(alvo, item, ata);
                            continue;
                        case LigacaoDoItem.Fecha:
                            Fechar(alvo, ata, item);
                            continue;
                        case LigacaoDoItem.Revisa:
                            if (alvo.Tipo == ItemDoProjeto.Decisao)
                            {
                                alvo.Estado = "revista";
                                alvo.FechouEm = ata.Quando;
                                alvo.Historia.Add(new Passo(ata.Quando, "revista", ata.Reuniao, item.Falas, item.Texto));
                                revisada = alvo;
                            }
                            else
                            {
                                // Revisar uma pendência é cobrá-la com outro texto.
                                Cobrar(alvo, item, ata);
                                continue;
                            }
                            break;   // a decisão nova nasce
                    }
                }
            }

            var novo = new ItemDoProjeto
            {
                Reuniao = ata.Reuniao, Item = item.Id, NasceuEm = ata.Quando, Serie = serie,
                Tipo = decisao ? ItemDoProjeto.Decisao : ItemDoProjeto.Pendencia,
                Estado = decisao ? "vigente" : "aberta",
                Tema = item.Tema, Texto = item.Texto, Lado = item.Lado, Responsavel = item.Responsavel,
                Prazo = item.Prazo, PrazoEm = Dia(item.PrazoEm),
            };
            Nascer(itens, novo, ata.Reuniao, item.Falas);
            // O rastreio vai nos dois sentidos: a antiga diz quem a revisou, e a
            // nova diz qual revisou, com a reunião de onde aquela saiu.
            if (revisada is not null)
                novo.Historia.Add(new Passo(ata.Quando, "revisou", revisada.Reuniao, [], revisada.Texto));
        }
    }

    private static void Nascer(Dictionary<string, ItemDoProjeto> itens, ItemDoProjeto novo, string? reuniao,
                               IReadOnlyList<FalaCitada> falas)
    {
        novo.Historia.Add(new Passo(novo.NasceuEm, "criado", reuniao, falas, novo.Texto));
        itens[novo.Ref] = novo;
    }

    /// <summary>
    /// A reunião voltou a falar do item: mais uma menção, e o que mudou nele.
    /// A ordem dos passos é cobrado, reaberto, prazo, responsável.
    /// </summary>
    private static void Cobrar(ItemDoProjeto alvo, ItemDaConferencia item, AtaDoProjeto ata)
    {
        var em = ata.Quando;
        alvo.Mencoes++;
        alvo.Historia.Add(new Passo(em, "cobrado", ata.Reuniao, item.Falas, item.Texto));
        if (alvo.Estado is "concluida" or "cancelada")
        {
            alvo.Estado = "aberta";
            alvo.FechouEm = null;
            alvo.Historia.Add(new Passo(em, "reaberto", ata.Reuniao, [], ""));
        }

        bool prazoMudou = false;
        if (item.Prazo.Trim() is { Length: > 0 } prazo && prazo != alvo.Prazo) { alvo.Prazo = prazo; prazoMudou = true; }
        if (Dia(item.PrazoEm) is { } data && data != alvo.PrazoEm) { alvo.PrazoEm = data; prazoMudou = true; }
        if (prazoMudou)
            alvo.Historia.Add(new Passo(em, "prazo", ata.Reuniao, [], DescreverPrazo(alvo)));

        bool donoMudou = false;
        if (item.Responsavel.Trim() is { Length: > 0 } resp && resp != alvo.Responsavel) { alvo.Responsavel = resp; donoMudou = true; }
        if (item.Lado.Trim() is { Length: > 0 } lado && lado != alvo.Lado) { alvo.Lado = lado; donoMudou = true; }
        if (donoMudou)
            alvo.Historia.Add(new Passo(em, "responsavel", ata.Reuniao, [], DescreverDono(alvo)));
    }

    private static void Fechar(ItemDoProjeto alvo, AtaDoProjeto ata, ItemDaConferencia item)
    {
        if (alvo.Tipo == ItemDoProjeto.Decisao)
        {
            alvo.Estado = "revista";
            alvo.FechouEm = ata.Quando;
            alvo.Historia.Add(new Passo(ata.Quando, "revista", ata.Reuniao, item.Falas, item.Texto));
            return;
        }
        alvo.Estado = "concluida";
        alvo.FechouEm = ata.Quando;
        alvo.Historia.Add(new Passo(ata.Quando, "concluido", ata.Reuniao, item.Falas, item.Texto));
    }

    // ------------------------------------------------------------------ fora de reunião

    private static void AplicarAcontecimento(AcontecimentoDoProjeto a, Dictionary<string, ItemDoProjeto> itens,
                                             List<LigacaoPerdida> perdidas)
    {
        string alvoRef = a.Reuniao.Length > 0 ? $"{a.Reuniao}#{a.Item}" : a.Item;
        if (!itens.TryGetValue(alvoRef, out var alvo))
        {
            perdidas.Add(new LigacaoPerdida(a.Reuniao, a.Item, a.Tipo, alvoRef));
            return;
        }
        var em = Relogio(a.Em) ?? DateTime.MinValue;
        switch (a.Tipo)
        {
            case "concluida":
                alvo.Estado = alvo.Tipo == ItemDoProjeto.Decisao ? "revista" : "concluida";
                alvo.FechouEm = em;
                alvo.Historia.Add(new Passo(em, "concluido", null, [], a.Texto ?? ""));
                break;
            case "cancelada":
                alvo.Estado = alvo.Tipo == ItemDoProjeto.Decisao ? "revista" : "cancelada";
                alvo.FechouEm = em;
                alvo.Historia.Add(new Passo(em, "cancelado", null, [], a.Texto ?? ""));
                break;
            case "reaberta":
                alvo.Estado = alvo.Tipo == ItemDoProjeto.Decisao ? "vigente" : "aberta";
                alvo.FechouEm = null;
                alvo.Historia.Add(new Passo(em, "reaberto", null, [], a.Texto ?? ""));
                break;
            case "prazo":
                if (a.Prazo is not null) alvo.Prazo = a.Prazo.Trim();
                if (a.PrazoEm is not null) alvo.PrazoEm = Dia(a.PrazoEm);
                alvo.Historia.Add(new Passo(em, "prazo", null, [], DescreverPrazo(alvo)));
                break;
            case "responsavel":
                if (a.Responsavel is not null) alvo.Responsavel = a.Responsavel.Trim();
                if (a.Lado is not null) alvo.Lado = a.Lado.Trim();
                alvo.Historia.Add(new Passo(em, "responsavel", null, [], DescreverDono(alvo)));
                break;
            case "nota":
                alvo.Historia.Add(new Passo(em, "nota", null, [], a.Texto ?? ""));
                break;
            default:
                perdidas.Add(new LigacaoPerdida(a.Reuniao, a.Item, a.Tipo, alvoRef));
                break;
        }
    }

    // ------------------------------------------------------------------ apoio

    private static string DescreverPrazo(ItemDoProjeto i) =>
        string.Join(" · ", new[] { i.Prazo, i.PrazoEm?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "" }
            .Where(x => x.Length > 0));

    private static string DescreverDono(ItemDoProjeto i) =>
        string.Join(" · ", new[] { i.Responsavel, i.Lado }.Where(x => x.Length > 0));

    private static DateOnly? Dia(string? texto) =>
        DateOnly.TryParseExact(texto ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d : null;

    /// <summary>
    /// O relógio como está escrito, sem converter fuso: o <c>Quando</c> da reunião
    /// também é a hora local de quem gravou.
    /// </summary>
    private static DateTime? Relogio(string? iso) =>
        DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t.DateTime : null;
}
