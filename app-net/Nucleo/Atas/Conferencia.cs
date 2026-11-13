using System.Text.Json;
using System.Text.Json.Serialization;

namespace MeetingApp.Nucleo.Atas;

/// <summary>
/// Uma fala que sustenta um item: guardada pelo tempo e pelo texto.
/// </summary>
/// <remarks>
/// <b>Não pelo número da linha.</b> O <c>L12</c> da extração muda quando alguém
/// corrige a transcrição ou reatribui um falante; o instante no áudio não muda.
/// É o que mantém o <i>Ouvir</i> funcionando depois de uma correção.
/// </remarks>
public sealed class FalaCitada
{
    [JsonPropertyName("inicio")] public double Inicio { get; set; }
    [JsonPropertyName("fim")] public double Fim { get; set; }
    [JsonPropertyName("falante")] public string Falante { get; set; } = "";
    [JsonPropertyName("texto")] public string Texto { get; set; } = "";
}

/// <summary>O que a conferência automática achou num item. Ver <see cref="AtaDeFormalizacao.Aviso"/>.</summary>
public sealed class AvisoDoItem
{
    [JsonPropertyName("tipo")] public string Tipo { get; set; } = "";
    [JsonPropertyName("texto")] public string Texto { get; set; } = "";
}

/// <summary>
/// A ata saiu: quando, por onde, para quem.
/// </summary>
/// <remarks>
/// Um fato com data, e não uma marca solta: no passo 1 o envio é marcado à mão
/// (<c>"manual"</c>); o passo 4 preenche o mesmo lugar quando o e-mail sair de
/// dentro do app (<c>"mailto"</c>, <c>"gmail"</c>).
/// </remarks>
public sealed class EnvioDaAta
{
    [JsonPropertyName("em")] public string Em { get; set; } = "";
    [JsonPropertyName("modo")] public string Modo { get; set; } = "manual";
    [JsonPropertyName("para")] public List<string>? Para { get; set; }
    [JsonPropertyName("id_da_mensagem")] public string? IdDaMensagem { get; set; }
}

/// <summary>Um item da ata de formalização, com a prova e o estado na revisão.</summary>
public sealed class ItemDaConferencia
{
    public const string Resolvido = "resolvido", Pendente = "pendente", AConfirmar = "a_confirmar";

    public const string AConferir = "a_conferir", Aprovado = "aprovado", Corrigido = "corrigido",
                        Retirado = "retirado";

    /// <summary><c>"i1"</c>, <c>"i2"</c>… Nunca reaproveitado: a tela aponta por ele.</summary>
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("tipo")] public string Tipo { get; set; } = Resolvido;
    [JsonPropertyName("tema")] public string Tema { get; set; } = "";
    [JsonPropertyName("texto")] public string Texto { get; set; } = "";

    /// <summary><c>"nosso"</c>, <c>"cliente"</c>, ou vazio quando não se sabe.</summary>
    [JsonPropertyName("lado")] public string Lado { get; set; } = "";
    [JsonPropertyName("responsavel")] public string Responsavel { get; set; } = "";
    [JsonPropertyName("prazo")] public string Prazo { get; set; } = "";

    /// <summary>
    /// A data do prazo, <c>AAAA-MM-DD</c>, só depois de a pessoa a confirmar.
    /// </summary>
    /// <remarks>
    /// O <see cref="Prazo"/> é como foi dito ("sexta"); a data é o que deixa o
    /// passo 2 dizer "vencida". Nunca se inventa: sem confirmação, a pendência
    /// fica "sem data".
    /// </remarks>
    [JsonPropertyName("prazo_em")] public string? PrazoEm { get; set; }

    /// <summary>O item de uma ata anterior do projeto que este continua, fecha ou revisa.</summary>
    [JsonPropertyName("liga")] public LigacaoDoItem? Liga { get; set; }

    /// <summary>No a confirmar: por que não é decisão, em uma frase.</summary>
    [JsonPropertyName("motivo")] public string Motivo { get; set; } = "";
    [JsonPropertyName("falas")] public List<FalaCitada> Falas { get; set; } = [];
    [JsonPropertyName("avisos")] public List<AvisoDoItem> Avisos { get; set; } = [];
    [JsonPropertyName("revisao")] public string Revisao { get; set; } = AConferir;

    /// <summary><c>"modelo"</c>, ou <c>"manual"</c> quando a pessoa o acrescentou.</summary>
    [JsonPropertyName("origem")] public string Origem { get; set; } = "modelo";

    [JsonIgnore] public bool Visto => Revisao != AConferir;
    [JsonIgnore] public bool Fora => Revisao == Retirado;
}

/// <summary>
/// A ligação de um item a um item de uma ata anterior do mesmo projeto.
/// </summary>
/// <remarks>
/// Proposta pelo Claude ou por semelhança de palavras, e só vale depois que a
/// pessoa a confirma: o app nunca fecha, cobra ou revê um item sozinho.
/// </remarks>
public sealed class LigacaoDoItem
{
    public const string Continua = "continua", Fecha = "fecha", Revisa = "revisa";

    /// <summary>O id da reunião do item ligado (o nome da pasta).</summary>
    [JsonPropertyName("reuniao")] public string Reuniao { get; set; } = "";
    [JsonPropertyName("item")] public string Item { get; set; } = "";

    /// <summary><c>continua</c>, <c>fecha</c> ou <c>revisa</c>.</summary>
    [JsonPropertyName("como")] public string Como { get; set; } = Continua;
    [JsonPropertyName("confirmada")] public bool Confirmada { get; set; }

    /// <summary>O texto do item ligado quando a ligação foi proposta: diz à pessoa com o que se ligou.</summary>
    [JsonPropertyName("texto_do_alvo")] public string TextoDoAlvo { get; set; } = "";

    public static bool ComoValido(string? como) => como is Continua or Fecha or Revisa;
}

/// <summary>Como a ata chama cada lado quando o pendente não tem nome.</summary>
/// <param name="Cliente">O cliente do vínculo.</param>
/// <param name="Casa">O nome da empresa de quem grava (Ajustes › Atas).</param>
public sealed record NomesDosLados(string? Cliente, string? Casa)
{
    public static readonly NomesDosLados Nenhum = new(null, null);

    public static NomesDosLados De(ContextoDaReuniao ctx) =>
        new(ctx.Cliente is { Length: > 0 } c ? c : null, ctx.Casa.Length > 0 ? ctx.Casa : null);
}

/// <summary>
/// O <c>conferencia.json</c>: a fonte da ata de formalização.
/// </summary>
/// <remarks>
/// <para>
/// O <c>ata.md</c> e o <c>ata.json</c> continuam existindo e são <b>derivados
/// daqui</b>, reescritos a cada mudança — assim o Copiar, o Exportar, o
/// <c>ler_ata</c> do MCP e a lista de reuniões continuam funcionando sem saber
/// da conferência. Ver o desenho da ata conferida, §5.
/// </para>
/// <para>
/// <b>A proposta original fica intocada</b> em <see cref="Proposta"/>: é ela
/// contra os itens que diz o que a pessoa aprovou, corrigiu, tirou e
/// acrescentou — a régua do §9, sem trabalho a mais.
/// </para>
/// </remarks>
public sealed class Conferencia
{
    public const string NomeDoArquivo = "conferencia.json", ArquivoAnterior = "conferencia.anterior.json",
                        ArquivoDaProposta = "proposta-do-claude.json";

    public const string Rascunho = "rascunho", Conferida = "conferida";

    /// <summary>A versão do formato que este código entende.</summary>
    public const int VersaoAtual = 1;

    [JsonPropertyName("versao")] public int Versao { get; set; } = VersaoAtual;

    /// <summary><c>"local"</c> ou <c>"claude"</c>.</summary>
    [JsonPropertyName("escrita_por")] public string EscritaPor { get; set; } = "local";
    [JsonPropertyName("modelo")] public string Modelo { get; set; } = "";
    [JsonPropertyName("criada_em")] public string CriadaEm { get; set; } = "";
    [JsonPropertyName("estado")] public string Estado { get; set; } = Rascunho;

    /// <summary>A primeira ação da pessoa: é daqui que se mede o tempo da conferência.</summary>
    [JsonPropertyName("comecou_em")] public string? ComecouEm { get; set; }
    [JsonPropertyName("concluida_em")] public string? ConcluidaEm { get; set; }
    [JsonPropertyName("envios")] public List<EnvioDaAta> Envios { get; set; } = [];
    [JsonPropertyName("abertura")] public string Abertura { get; set; } = "";

    /// <summary>
    /// Se a pessoa viu a abertura: <c>a_conferir</c>, <c>aprovado</c> ou <c>corrigido</c>.
    /// </summary>
    /// <remarks>
    /// A abertura vai ao cliente e não cita fala — no caminho do Claude é texto
    /// livre da proposta, sem conferência automática. Ela não sai do
    /// <c>ata.md</c> do rascunho (a ata local tem de sair igual à de antes), mas
    /// concluir não passa sem alguém a ter visto.
    /// </remarks>
    [JsonPropertyName("abertura_revisao")] public string AberturaRevisao { get; set; } = ItemDaConferencia.AConferir;
    [JsonPropertyName("proxima_reuniao")] public string ProximaReuniao { get; set; } = "";
    [JsonPropertyName("itens")] public List<ItemDaConferencia> Itens { get; set; } = [];
    [JsonPropertyName("observacoes")] public List<string> Observacoes { get; set; } = [];
    [JsonPropertyName("proposta")] public List<ItemDaConferencia> Proposta { get; set; } = [];

    // ------------------------------------------------------------------ disco

    /// <summary>
    /// O registro da pasta, ou nulo se não existe, é ilegível ou é de uma versão
    /// futura. <b>Nunca lança</b>: a lista de reuniões passa por aqui.
    /// </summary>
    public static Conferencia? Ler(string pasta, string arquivo = NomeDoArquivo)
    {
        try
        {
            string caminho = Path.Combine(pasta, arquivo);
            if (!File.Exists(caminho)) return null;
            var lida = JsonSerializer.Deserialize(File.ReadAllText(caminho), ConferenciaJson.Default.Conferencia);
            return lida is null || lida.Versao > VersaoAtual ? null : lida;
        }
        catch (Exception)
        {
            // Ilegível é como não existir: a aba abre o ata.md como ata antiga.
            return null;
        }
    }

    public static Conferencia? LerProposta(string pasta) => Ler(pasta, ArquivoDaProposta);

    /// <summary><c>"rascunho"</c>, <c>"conferida"</c>, ou nulo. Nunca lança.</summary>
    public static string? EstadoNoDisco(string pasta) => Ler(pasta)?.Estado;

    /// <summary>Escreve num <c>.tmp</c> e troca, como o <c>Pendencias</c> faz com o <c>ata.md</c>.</summary>
    public void Salvar(string pasta) => Gravar(pasta, NomeDoArquivo);

    public void SalvarComoProposta(string pasta) => Gravar(pasta, ArquivoDaProposta);

    private void Gravar(string pasta, string arquivo)
    {
        string caminho = Path.Combine(pasta, arquivo);
        string tmp = caminho + ".tmp";
        File.WriteAllText(tmp, ParaJson());
        File.Move(tmp, caminho, overwrite: true);
    }

    public string ParaJson() => JsonSerializer.Serialize(this, ConferenciaJson.Default.Conferencia);

    /// <summary>
    /// Os ids continuam de onde a conferência anterior parou: soma o maior
    /// número de id dela a todos os ids daqui, nos itens e na proposta.
    /// </summary>
    /// <remarks>
    /// Uma ata refeita depois de alimentar o registro do projeto não pode ter
    /// um "i2" que seja outro item: o "fecha o i2" de uma reunião posterior
    /// passaria a apontar outra coisa, em silêncio.
    /// </remarks>
    public void ContinuarOsIdsDe(Conferencia? anterior)
    {
        int base_ = anterior?.MaiorNumeroDeId() ?? 0;
        if (base_ == 0) return;
        foreach (var i in Itens.Concat(Proposta))
            if (NumeroDoId(i.Id) is { } n) i.Id = "i" + (n + base_);
    }

    /// <summary>O maior número de id, nos itens e na proposta; zero sem nenhum.</summary>
    public int MaiorNumeroDeId() =>
        Itens.Concat(Proposta).Select(i => NumeroDoId(i.Id) ?? 0).DefaultIfEmpty(0).Max();

    private static int? NumeroDoId(string id) =>
        id.StartsWith('i') && int.TryParse(id.AsSpan(1), out int n) ? n : null;

    /// <summary>
    /// De qual conferência da pasta os ids devem continuar: a atual ou a
    /// anterior, a que foi mais longe. A anterior conta porque outro tipo de
    /// ata gerado por cima arquiva a conferência sem apagar o que ela alimentou.
    /// </summary>
    public static Conferencia? DeOndeContinuar(string pasta)
    {
        var atual = Ler(pasta);
        var anterior = Ler(pasta, ArquivoAnterior);
        return (atual?.MaiorNumeroDeId() ?? 0) >= (anterior?.MaiorNumeroDeId() ?? 0) ? atual : anterior;
    }

    /// <summary>Cópia funda dos itens, por ida e volta no JSON.</summary>
    public List<ItemDaConferencia> CopiaDosItens() =>
        JsonSerializer.Deserialize(
            JsonSerializer.Serialize(Itens, ConferenciaJson.Default.ListItemDaConferencia),
            ConferenciaJson.Default.ListItemDaConferencia) ?? [];

    // ------------------------------------------------------------------ o rascunho local

    /// <summary>
    /// O registro que a formalização local escreve: o <c>Montar</c> de antes,
    /// produzindo itens com a prova de cada um.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A ordem: os resolvidos que a escrita devolveu, os pendentes que ela
    /// devolveu, os a confirmar (a extração local não os produz hoje), e por
    /// fim <b>o que a escrita deixou de fora</b>, já retirado e com aviso. Não
    /// dá para distinguir junção de esquecimento, então o item não volta à ata
    /// sozinho — duplicaria o juntado —, mas fica à mão para a pessoa o trazer
    /// de volta.
    /// </para>
    /// <para>
    /// <b>A próxima reunião sai da extração, nunca da escrita.</b> A escrita não
    /// cita fala, e foi onde nasceram em 06/11 "adiada para confirmar a
    /// presença", "dia 19" e "sexta" — nenhuma dita. Só entra se houver um
    /// resolvido conferido com esse tema.
    /// </para>
    /// </remarks>
    public static Conferencia DoLocal(
        AtaDeFormalizacao.Extracao conferida, AtaDeFormalizacao.Escrita escrita, IReadOnlyList<string> obs,
        IReadOnlyList<AtaDeFormalizacao.Turno> turnos, ContextoDaReuniao ctx, string modelo, DateTimeOffset agora)
    {
        var porN = new Dictionary<int, AtaDeFormalizacao.Turno>();
        foreach (var t in turnos) porN[t.N] = t;
        List<FalaCitada> Falas(IEnumerable<int> linhas) =>
            [.. linhas.Where(porN.ContainsKey).Select(n => new FalaCitada
            {
                Inicio = porN[n].Inicio, Fim = porN[n].Fim, Falante = porN[n].Falante, Texto = porN[n].Texto,
            })];
        static List<AvisoDoItem> Avisos(IEnumerable<AtaDeFormalizacao.Aviso> avisos) =>
            [.. avisos.Select(a => new AvisoDoItem { Tipo = a.Tipo, Texto = a.Texto })];

        var c = new Conferencia
        {
            EscritaPor = "local", Modelo = modelo, CriadaEm = agora.ToString("o"),
            Abertura = escrita.Abertura.Trim(),
        };
        var observacoes = new List<string>(obs);
        string? proxima = null;

        var vistosR = new HashSet<int>();
        foreach (var (n, tema, texto) in escrita.Resolvidos)
        {
            if (n < 1 || n > conferida.Resolvidos.Count || !vistosR.Add(n)) continue;
            var origem = conferida.Resolvidos[n - 1];
            string t = (tema.Trim().Length > 0 ? tema : origem.Tema).Trim().TrimEnd(':');
            string d = (texto.Trim().Length > 0 ? texto : origem.Decisao).Trim();
            if (EProximaReuniao(origem.Tema)) { proxima ??= d; continue; }
            c.Itens.Add(new ItemDaConferencia
            {
                Tipo = ItemDaConferencia.Resolvido, Tema = t, Texto = d,
                Falas = Falas(origem.Linhas), Avisos = Avisos(origem.Avisos),
            });
        }
        if (proxima is null)
            for (int i = 1; i <= conferida.Resolvidos.Count; i++)
                if (!vistosR.Contains(i) && EProximaReuniao(conferida.Resolvidos[i - 1].Tema))
                {
                    proxima = conferida.Resolvidos[i - 1].Decisao.Trim();
                    vistosR.Add(i);
                    break;
                }

        var vistosP = new HashSet<int>();
        foreach (var (n, texto) in escrita.Pendentes)
        {
            if (n < 1 || n > conferida.Pendentes.Count || !vistosP.Add(n)) continue;
            var p = conferida.Pendentes[n - 1];
            c.Itens.Add(Pendente(p, (texto.Trim().Length > 0 ? texto : p.OQue).Trim().TrimEnd('.')));
        }

        foreach (var a in conferida.AConfirmar)
            c.Itens.Add(new ItemDaConferencia
            {
                Tipo = ItemDaConferencia.AConfirmar, Texto = a.Texto.Trim(), Motivo = a.Motivo.Trim(),
                Falas = Falas(a.Linhas), Avisos = Avisos(a.Avisos),
            });

        if (proxima is { Length: > 0 })
            c.ProximaReuniao = proxima;
        else if (escrita.ProximaReuniao.Trim() is { Length: > 0 } semFonte)
            observacoes.Add($"Próxima reunião fora da ata, porque nenhuma fala citada a sustenta: {semFonte}");

        var engolido = new AvisoDoItem { Tipo = "escrita", Texto = "Juntado a outro item ou deixado de fora na escrita." };
        for (int i = 1; i <= conferida.Resolvidos.Count; i++)
            if (!vistosR.Contains(i))
            {
                var r = conferida.Resolvidos[i - 1];
                observacoes.Add($"Juntado a outro item ou deixado de fora na escrita: {r.Tema}: {r.Decisao}");
                c.Itens.Add(new ItemDaConferencia
                {
                    Tipo = ItemDaConferencia.Resolvido, Tema = r.Tema.Trim().TrimEnd(':'), Texto = r.Decisao.Trim(),
                    Falas = Falas(r.Linhas), Avisos = [.. Avisos(r.Avisos), Copia(engolido)],
                    Revisao = ItemDaConferencia.Retirado,
                });
            }
        for (int i = 1; i <= conferida.Pendentes.Count; i++)
            if (!vistosP.Contains(i))
            {
                var p = conferida.Pendentes[i - 1];
                observacoes.Add($"Juntado a outro item ou deixado de fora na escrita: {p.OQue}");
                var item = Pendente(p, p.OQue.Trim().TrimEnd('.'));
                item.Avisos.Add(Copia(engolido));
                item.Revisao = ItemDaConferencia.Retirado;
                c.Itens.Add(item);
            }

        for (int i = 0; i < c.Itens.Count; i++) c.Itens[i].Id = "i" + (i + 1);
        c.Observacoes = observacoes;
        c.Proposta = c.CopiaDosItens();
        return c;

        ItemDaConferencia Pendente(AtaDeFormalizacao.Pendente p, string texto) => new()
        {
            Tipo = ItemDaConferencia.Pendente, Texto = texto, Responsavel = p.Responsavel.Trim(),
            Prazo = p.Prazo.Trim(), Lado = p.Lado.Length > 0 ? p.Lado : LadoDe(p.Responsavel, ctx),
            Falas = Falas(p.Linhas), Avisos = Avisos(p.Avisos),
        };
    }

    /// <summary>
    /// A proposta que o Claude escreve pelo MCP, já passada pela conferência
    /// automática: os textos como vieram, na ordem resolvidos, pendentes, a
    /// confirmar.
    /// </summary>
    /// <remarks>
    /// As falas são resolvidas aqui em tempo e texto: gravada, a proposta não
    /// depende mais da numeração das linhas, que anda quando alguém corrige a
    /// transcrição.
    /// </remarks>
    public static Conferencia DoClaude(
        AtaDeFormalizacao.Extracao conferida, IReadOnlyList<string> obs,
        IReadOnlyList<AtaDeFormalizacao.Turno> turnos, string abertura, DateTimeOffset agora)
    {
        var porN = new Dictionary<int, AtaDeFormalizacao.Turno>();
        foreach (var t in turnos) porN[t.N] = t;
        List<FalaCitada> Falas(IEnumerable<int> linhas) =>
            [.. linhas.Where(porN.ContainsKey).Select(n => new FalaCitada
            {
                Inicio = porN[n].Inicio, Fim = porN[n].Fim, Falante = porN[n].Falante, Texto = porN[n].Texto,
            })];
        static List<AvisoDoItem> Avisos(IEnumerable<AtaDeFormalizacao.Aviso> avisos) =>
            [.. avisos.Select(a => new AvisoDoItem { Tipo = a.Tipo, Texto = a.Texto })];

        var c = new Conferencia
        {
            EscritaPor = "claude", Modelo = "", CriadaEm = agora.ToString("o"), Abertura = abertura.Trim(),
            Observacoes = [.. obs],
        };
        foreach (var r in conferida.Resolvidos)
        {
            if (EProximaReuniao(r.Tema) && c.ProximaReuniao.Length == 0)
            {
                c.ProximaReuniao = r.Decisao.Trim();
                continue;
            }
            c.Itens.Add(new ItemDaConferencia
            {
                Tipo = ItemDaConferencia.Resolvido, Tema = r.Tema.Trim().TrimEnd(':'), Texto = r.Decisao.Trim(),
                Falas = Falas(r.Linhas), Avisos = Avisos(r.Avisos), Liga = r.Liga,
            });
        }
        foreach (var p in conferida.Pendentes)
            c.Itens.Add(new ItemDaConferencia
            {
                Tipo = ItemDaConferencia.Pendente, Texto = p.OQue.Trim(), Responsavel = p.Responsavel.Trim(),
                Prazo = p.Prazo.Trim(), Lado = p.Lado.Trim() is "nosso" or "cliente" ? p.Lado.Trim() : "",
                Falas = Falas(p.Linhas), Avisos = Avisos(p.Avisos), Liga = p.Liga,
            });
        foreach (var a in conferida.AConfirmar)
            c.Itens.Add(new ItemDaConferencia
            {
                Tipo = ItemDaConferencia.AConfirmar, Texto = a.Texto.Trim(), Motivo = a.Motivo.Trim(),
                Falas = Falas(a.Linhas), Avisos = Avisos(a.Avisos),
            });

        for (int i = 0; i < c.Itens.Count; i++) c.Itens[i].Id = "i" + (i + 1);
        c.Proposta = c.CopiaDosItens();
        return c;
    }

    private static AvisoDoItem Copia(AvisoDoItem a) => new() { Tipo = a.Tipo, Texto = a.Texto };

    private static bool EProximaReuniao(string tema) =>
        AtaDeFormalizacao.SemAcento(tema).Trim().TrimEnd(':').StartsWith("proxima reuniao", StringComparison.Ordinal);

    /// <summary>
    /// O lado de um responsável: o da pessoa da agenda com esse primeiro nome;
    /// senão cliente quando o nome é o do cliente; senão não se sabe.
    /// </summary>
    private static string LadoDe(string responsavel, ContextoDaReuniao ctx)
    {
        string primeiro = AtaDeFormalizacao.SemAcento(responsavel.Trim())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        if (primeiro.Length == 0) return "";
        var pessoa = ctx.Pessoas.FirstOrDefault(x =>
            AtaDeFormalizacao.SemAcento(x.Nome).StartsWith(primeiro, StringComparison.Ordinal));
        // Pessoa.Lado diz "nosso" quando o domínio não é conhecido — bom para a
        // ata de antes, que não tinha como perguntar. Aqui o lado vazio é o que
        // leva a pessoa a decidir: concluir não passa sem ele.
        if (pessoa is not null) return pessoa.DaCasa switch { true => "nosso", false => "cliente", null => "" };
        return AtaDeFormalizacao.SemAcento(ctx.Cliente ?? "").Contains(primeiro) ? "cliente" : "";
    }

    // ------------------------------------------------------------------ a ata

    /// <summary>
    /// A ata que sai do registro: duas listas, e só duas.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>o item retirado não entra;</item>
    /// <item>o a confirmar sai entre os pendentes, como "Confirmar: …" —
    /// <b>nunca sob "Resolvidos"</b> sem que a pessoa o ponha lá (§5.2);</item>
    /// <item>o prazo com aviso fica fora enquanto o item não foi visto: o
    /// rascunho copiado sem conferir não leva prazo que ninguém confirmou
    /// (§5.1);</item>
    /// <item>pendente sem nome sai pelo nome do lado (§5.3).</item>
    /// </list>
    /// </remarks>
    public AtaGerada ParaAta(NomesDosLados nomes)
    {
        var ata = new AtaGerada { Resumo = Abertura.Trim() };
        foreach (var item in Itens.Where(i => !i.Fora))
        {
            switch (item.Tipo)
            {
                case ItemDaConferencia.Resolvido:
                    string tema = item.Tema.Trim().TrimEnd(':'), texto = item.Texto.Trim();
                    ata.Decisoes.Add(tema.Length > 0 ? $"{tema}: {texto}" : texto);
                    break;
                case ItemDaConferencia.Pendente:
                    string resp = item.Responsavel.Trim();
                    if (resp.Length == 0)
                        resp = (item.Lado switch
                        {
                            "cliente" => nomes.Cliente,
                            "nosso" => nomes.Casa,
                            _ => null,
                        } ?? "").Trim();
                    bool prazoSemConferir = item.Revisao == ItemDaConferencia.AConferir
                        && item.Avisos.Any(a => a.Tipo == "prazo");
                    ata.Acoes.Add(new AcaoDaAta
                    {
                        Acao = item.Texto.Trim(),
                        Responsavel = resp,
                        Prazo = prazoSemConferir ? "" : item.Prazo.Trim(),
                        Lado = item.Lado.Length > 0 ? item.Lado : "nosso",
                    });
                    break;
                case ItemDaConferencia.AConfirmar:
                    ata.Acoes.Add(new AcaoDaAta { Acao = "Confirmar: " + item.Texto.Trim() });
                    break;
            }
        }
        if (ProximaReuniao.Trim() is { Length: > 0 } prox)
            ata.Secoes.Add(new SecaoDaAta { Titulo = "Próxima reunião", Texto = prox });
        ata.Observacoes.AddRange(Observacoes);
        return ata;
    }

    public string Markdown(NomesDosLados nomes) => AtaDeFormalizacao.Markdown(ParaAta(nomes));
}

/// <summary>
/// O serializador gerado em compilação para o <c>conferencia.json</c>.
/// </summary>
/// <remarks>
/// <b>Não trocar por <c>JsonSerializer.Serialize&lt;T&gt;</c> com opções</b>: o
/// app é publicado com <c>PublishTrimmed</c>, e a versão por reflexão é erro de
/// build ali (IL2026). Mesmo molde do <c>ReuniaoJson</c>.
/// </remarks>
[JsonSourceGenerationOptions(
    UseStringEnumConverter = false,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(Conferencia))]
[JsonSerializable(typeof(List<ItemDaConferencia>))]
internal sealed partial class ConferenciaJsonBase : JsonSerializerContext;

internal static class ConferenciaJson
{
    public static readonly ConferenciaJsonBase Default = new(new JsonSerializerOptions
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    });
}
