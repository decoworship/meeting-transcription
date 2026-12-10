using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Projeto;

namespace MeetingApp.Nucleo.Claude;

/// <summary>
/// O que escrever a ata de uma reunião pede: quem é de que lado, o vocabulário,
/// as notas. No app, o mesmo <see cref="GeracaoDeAta.Contexto"/> que o modelo
/// local recebe; nos testes, um falso.
/// </summary>
public delegate ContextoDaReuniao FonteDoContexto(string pasta, ResultadoDaTranscricao dados);

/// <summary>
/// O que o MCP oferece: ferramentas, recursos e prompts, todos sobre o acervo.
/// </summary>
/// <remarks>
/// <para>
/// <b>Três peças, três usos</b> (docs/INTEGRACAO-CLAUDE.md §2). Os recursos são
/// para anexar uma reunião sem copiar — aparecem no menu "+" do Claude Desktop.
/// As ferramentas são para o Claude buscar sozinho o que uma tarefa de várias
/// reuniões pede. Os prompts são as tarefas que se repetem, com a instrução já
/// escrita.
/// </para>
/// <para>
/// <b>Tudo devolve texto, e não JSON.</b> Quem lê é um modelo, e uma linha
/// <c>[12:03] Carla Nunes: …</c> custa um terço dos tokens do segmento em JSON e
/// se lê sem esforço.
/// </para>
/// </remarks>
public sealed class FerramentasDoMcp(Acervo acervo, string? caminhoDaReuniaoAberta = null,
                                     FonteDoContexto? contexto = null)
{
    private readonly FonteDoContexto _contexto = contexto ?? ContextoDoApp;

    private static ContextoDaReuniao ContextoDoApp(string pasta, ResultadoDaTranscricao dados)
    {
        var cfg = ConfiguracoesDoApp.Carregar();
        return GeracaoDeAta.Contexto(pasta, dados, cfg.DominiosDaCasa, new Projetos(), cfg.NomeDaCasa());
    }

    /// <summary>O que o Claude lê ao conectar, antes de qualquer ferramenta.</summary>
    public const string Instrucoes =
        "O PulseMeet grava e transcreve as reuniões de quem usa este computador. Cada reunião "
        + "tem um id (o nome da pasta, como 2026-10-22_09-01-36), um cliente e um projeto, e pode "
        + "ter ata, transcrição e notas. A ata é o resumo e serve de índice; a transcrição é a "
        + "fonte de verdade, com o minuto e quem falou. Para tarefas sobre várias reuniões, ache "
        + "as reuniões com listar_reunioes e leia as atas com ler_ata; vá à transcrição (buscar, "
        + "ler_transcricao) para conferir um ponto ou citar o que foi dito. Quando a pessoa disser "
        + "\"esta reunião\" ou \"a reunião aberta\", use reuniao_aberta. Cite a data da reunião de "
        + "onde saiu cada coisa. As atas são escritas por um modelo e podem errar nomes e números; "
        + "ler_ata diz na primeira linha se a ata foi conferida por uma pessoa, e só a conferida é "
        + "confiável. A transcrição também pode errar nomes próprios. Para escrever a ata de uma "
        + "reunião, leia com preparar_ata e proponha com propor_ata: a proposta só vira ata depois "
        + "que a pessoa a confere no PulseMeet.";

    private const string Esquema = "pulsemeet://";

    // ───────────────────────────────────────────────────────── ferramentas

    // O construtor, e não [ … ]: a expressão de coleção também cai no Add<T>
    // genérico (ver Recursos).
    public static JsonArray Definicoes() => new(
        Ferramenta("listar_clientes", "Clientes do PulseMeet",
            "Os clientes com reunião gravada, com os projetos de cada um, quantas reuniões e o "
            + "período. Comece por aqui quando não souber como o nome do cliente está escrito.",
            new JsonObject()),

        Ferramenta("listar_reunioes", "Reuniões do PulseMeet",
            "As reuniões gravadas, da mais antiga para a mais nova, com id, data, título, cliente, "
            + "projeto e se têm ata, transcrição e notas. Cliente e projeto casam por pedaço do "
            + "nome, sem acento.",
            new JsonObject
            {
                ["cliente"] = Campo("string", "Pedaço do nome do cliente."),
                ["projeto"] = Campo("string", "Pedaço do nome do projeto."),
                ["desde"] = Campo("string", "Primeiro dia, AAAA-MM-DD."),
                ["ate"] = Campo("string", "Último dia, AAAA-MM-DD."),
                ["limite"] = Campo("integer", "Quantas reuniões no máximo, as mais novas (padrão 200)."),
            }),

        Ferramenta("ler_ata", "Ler a ata",
            "A ata de uma reunião — resumo, decisões, ações com responsável e prazo, pontos em "
            + "aberto —, com as notas de quem gravou.",
            new JsonObject
            {
                ["reuniao"] = Campo("string", "O id da reunião, ou \"aberta\" para a aberta no PulseMeet."),
            }, "reuniao"),

        Ferramenta("ler_transcricao", "Ler a transcrição",
            "A transcrição de uma reunião, uma fala por linha: [minuto] Falante: texto. Use de e "
            + "ate para ler só um trecho.",
            new JsonObject
            {
                ["reuniao"] = Campo("string", "O id da reunião, ou \"aberta\" para a aberta no PulseMeet."),
                ["de"] = Campo("string", "Onde começar, mm:ss ou hh:mm:ss."),
                ["ate"] = Campo("string", "Onde parar, mm:ss ou hh:mm:ss."),
            }, "reuniao"),

        Ferramenta("buscar", "Buscar nas reuniões",
            "Procura palavras nas atas, nas notas e nas transcrições, sem acento e sem diferenciar "
            + "maiúscula. Acha a fala ou a linha que tem todas as palavras. Devolve da reunião "
            + "mais nova para a mais antiga, com o minuto e quem falou.",
            new JsonObject
            {
                ["termo"] = Campo("string", "As palavras a procurar."),
                ["cliente"] = Campo("string", "Só reuniões deste cliente (pedaço do nome)."),
                ["projeto"] = Campo("string", "Só reuniões deste projeto (pedaço do nome)."),
                ["desde"] = Campo("string", "Primeiro dia, AAAA-MM-DD."),
                ["ate"] = Campo("string", "Último dia, AAAA-MM-DD."),
                ["reuniao"] = Campo("string", "Só nesta reunião (id, ou \"aberta\")."),
                ["limite"] = Campo("integer", "Quantos achados no máximo (padrão 30)."),
            }, "termo"),

        Ferramenta("reuniao_aberta", "Reunião aberta no PulseMeet",
            "A última reunião aberta no app do PulseMeet, e quando ela foi aberta. É \"esta "
            + "reunião\" quando a pessoa não diz qual.",
            new JsonObject()),

        Ferramenta("preparar_ata", "Preparar a ata",
            "Tudo o que escrever a ata de uma reunião pede: as pessoas com o lado de cada uma, o "
            + "vocabulário, as notas, as regras da ata de formalização e a transcrição com as falas "
            + "numeradas. É o primeiro passo de propor_ata.",
            new JsonObject
            {
                ["reuniao"] = Campo("string", "O id da reunião, ou \"aberta\" para a aberta no PulseMeet."),
                ["a_partir_de"] = Campo("integer",
                    "Só para reunião longa: o número da fala de onde continuar, como a resposta anterior pediu."),
            }, "reuniao"),

        Ferramenta("propor_ata", "Propor a ata",
            "Propõe a ata de formalização de uma reunião: resolvidos, pendentes e a confirmar, cada item "
            + "com os números das falas (L) que o sustentam, lidos em preparar_ata. Grava uma proposta que "
            + "a pessoa confere no PulseMeet; não substitui a ata que existe. Item sem fala citada não entra.",
            new JsonObject
            {
                ["reuniao"] = Campo("string", "O id da reunião, ou \"aberta\" para a aberta no PulseMeet."),
                ["versao"] = Campo("string", "A versão que preparar_ata devolveu."),
                ["abertura"] = Campo("string", "Uma frase com o estado do trabalho, só se a reunião a disser."),
                ["resolvidos"] = Lista("O que a reunião fechou, com a concordância dos dois lados.", new JsonObject
                {
                    ["tema"] = Campo("string", "1 a 4 palavras."),
                    ["decisao"] = Campo("string", "A decisão, com os números exatos."),
                    ["linhas"] = Linhas(),
                    ["liga"] = Liga(),
                }),
                ["pendentes"] = Lista("O que alguém ficou de fazer depois da reunião.", new JsonObject
                {
                    ["o_que"] = Campo("string", "Só o que falta, curto."),
                    ["lado"] = new JsonObject
                    {
                        ["type"] = "string", ["enum"] = new JsonArray("nosso", "cliente"),
                        ["description"] = "De que lado está quem faz.",
                    },
                    ["responsavel"] = Campo("string", "O nome, quando a fala o diz; senão vazio."),
                    ["prazo"] = Campo("string", "Só quando foi dito, como foi dito; senão vazio."),
                    ["linhas"] = Linhas(),
                    ["liga"] = Liga(),
                }),
                ["a_confirmar"] = Lista("O que parece decisão e não tem a fala em que o outro lado concorda.",
                    new JsonObject
                    {
                        ["texto"] = Campo("string", "O que parece decidido."),
                        ["motivo"] = Campo("string", "Por que não é decisão, em uma frase."),
                        ["linhas"] = Linhas(),
                    }),
            }, escreve: true, "reuniao", "versao"),

        Ferramenta("listar_pendencias", "Pendências do projeto",
            "O que está aberto num projeto, com quem, desde quando, e quantas vezes foi cobrado: as "
            + "pendências de cada lado e as decisões vigentes. Sai só das atas conferidas por uma pessoa, "
            + "e diz até que reunião vai. Comece por aqui para saber o que ficou pendente.",
            new JsonObject
            {
                ["cliente"] = Campo("string", "Pedaço do nome do cliente."),
                ["projeto"] = Campo("string", "Pedaço do nome do projeto; obrigatório se o cliente tem mais de um."),
                ["estado"] = new JsonObject
                {
                    ["type"] = "string", ["enum"] = new JsonArray("abertas", "todas"),
                    ["description"] = "abertas (o padrão) ou todas, com as concluídas e as decisões revistas.",
                },
            }, "cliente"),

        Ferramenta("propor_estado_do_projeto", "Propor o estado do projeto",
            "Para projeto que já roda há tempo: propõe de uma vez o que está aberto, o que já foi entregue e as "
            + "decisões vigentes, cada item com a reunião de onde saiu e, quando achar, a fala citada. Grava uma "
            + "proposta que a pessoa aprova na aba Projetos do PulseMeet; não muda o projeto sozinha. Não repita o "
            + "que listar_pendencias já mostra.",
            new JsonObject
            {
                ["cliente"] = Campo("string", "Pedaço do nome do cliente."),
                ["projeto"] = Campo("string", "Pedaço do nome do projeto."),
                ["itens"] = Lista("O estado do projeto, um item por pendência ou decisão.", new JsonObject
                {
                    ["tipo"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("pendente", "resolvido") },
                    ["tema"] = Campo("string", "Na decisão, 1 a 4 palavras."),
                    ["texto"] = Campo("string", "A pendência (o que falta) ou a decisão, com os números exatos."),
                    ["lado"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("nosso", "cliente") },
                    ["responsavel"] = Campo("string", "O nome, quando se sabe."),
                    ["prazo"] = Campo("string", "Como foi dito, quando foi dito."),
                    ["estado"] = new JsonObject
                    {
                        ["type"] = "string", ["enum"] = new JsonArray("aberta", "concluida", "cancelada", "vigente"),
                        ["description"] = "Pendente: aberta, concluida ou cancelada. Decisão: vigente.",
                    },
                    ["desde"] = Campo("string", "O dia em que nasceu, AAAA-MM-DD."),
                    ["fechou_em"] = Campo("string", "O dia em que foi entregue ou cancelado, AAAA-MM-DD."),
                    ["reuniao"] = Campo("string", "O id da reunião de onde saiu (o de listar_reunioes)."),
                    ["citacao"] = Campo("string", "Um trecho literal da fala que sustenta o item, nessa reunião."),
                }),
            }, escreve: true, "cliente", "projeto", "itens"));

    /// <summary>Executa uma ferramenta; erro de uso volta como texto, para o modelo corrigir.</summary>
    public JsonObject Chamar(string? nome, JsonObject args)
    {
        Func<JsonObject, string> fazer = nome switch
        {
            "listar_clientes" => _ => ListarClientes(),
            "listar_reunioes" => ListarReunioes,
            "ler_ata" => LerAta,
            "ler_transcricao" => LerTranscricao,
            "buscar" => Buscar,
            "reuniao_aberta" => _ => DescreverAberta(),
            "preparar_ata" => PrepararAta,
            "propor_ata" => ProporAta,
            "listar_pendencias" => ListarPendencias,
            "propor_estado_do_projeto" => ProporEstadoDoProjeto,
            _ => throw new ErroDoMcp(-32602, $"ferramenta desconhecida: {nome}"),
        };

        try
        {
            return Resultado(fazer(args), erro: false);
        }
        catch (ErroDeUso e)
        {
            return Resultado(e.Message, erro: true);
        }
    }

    private string ListarClientes()
    {
        var todas = acervo.Listar();
        var clientes = acervo.Clientes();
        int semCliente = todas.Count(r => r.Cliente is not { Length: > 0 });

        var sb = new StringBuilder();
        sb.AppendLine(clientes.Count == 1 ? "1 cliente com reunião gravada."
                                          : $"{clientes.Count} clientes com reunião gravada.");
        foreach (var c in clientes)
        {
            sb.AppendLine().Append("- ").Append(c.Nome).Append(" — ").Append(Reunioes(c.Reunioes))
              .Append(", de ").Append(c.Primeira.ToString("dd/MM/yyyy"))
              .Append(" a ").AppendLine(c.Ultima.ToString("dd/MM/yyyy"));
            if (c.Projetos.Count > 0)
                sb.Append("  projetos: ")
                  .AppendLine(string.Join(", ", c.Projetos.Select(p => $"{p.Projeto} ({p.Reunioes})")));
        }
        if (semCliente > 0)
            sb.AppendLine().AppendLine($"{Reunioes(semCliente)} sem cliente — aparecem em "
                                       + "listar_reunioes sem filtro.");
        return sb.ToString();
    }

    private string ListarReunioes(JsonObject args)
    {
        var filtro = Filtro(args);
        int limite = Inteiro(args, "limite", 200, 1000);
        var lista = acervo.Listar(filtro);
        string onde = DescreverFiltro(filtro);

        if (lista.Count == 0)
            return $"Nenhuma reunião{onde}. Use listar_clientes para ver os nomes como estão gravados.";

        var sb = new StringBuilder();
        if (lista.Count > limite)
        {
            sb.AppendLine($"{Reunioes(lista.Count)}{onde}; aqui estão as {limite} mais novas. "
                          + "Use desde e ate para ver as outras.");
            lista = lista[^limite..];
        }
        else
        {
            sb.AppendLine($"{Reunioes(lista.Count)}{onde}, da mais antiga para a mais nova.");
        }

        sb.AppendLine();
        foreach (var r in lista) sb.AppendLine(LinhaDaLista(r));
        return sb.ToString();
    }

    /// <summary><c>- id · 22/10/2026 09:00 · Título · 20min 41s · Cliente › Projeto · ata, notas</c></summary>
    private static string LinhaDaLista(ReuniaoNoAcervo r)
    {
        var partes = new List<string>
        {
            r.Id, r.Quando.ToString("dd/MM/yyyy HH:mm"), r.Titulo ?? "(sem título)",
        };
        if (r.DuracaoS > 0) partes.Add(Cabecalho.Duracao(r.DuracaoS));
        if (Acervo.Vinculo(r) is { } v) partes.Add(v);
        partes.Add(OQueTem(r));
        return "- " + string.Join(" · ", partes);
    }

    private static string OQueTem(ReuniaoNoAcervo r)
    {
        var tem = new List<string>();
        if (r.TemAta) tem.Add(r.AtaVelha ? "ata (anterior a uma correção)" : "ata");
        if (r.Transcrita) tem.Add("transcrição");
        if (r.TemNotas) tem.Add("notas");
        return tem.Count > 0 ? string.Join(", ", tem) : "só o áudio, sem transcrição";
    }

    private string LerAta(JsonObject args)
    {
        var r = Reuniao(args);
        if (Acervo.TextoDaAta(r) is { } ata)
            return EstadoDaAta(r) + "\n" + $"id: {r.Id}" + (Acervo.Vinculo(r) is { } v ? $" · {v}" : "")
                   + "\n\n" + ata;

        var sb = new StringBuilder(Acervo.Cabecalho(r)).AppendLine();
        sb.AppendLine(r.Transcrita
            ? "Esta reunião não tem ata. A transcrição existe: use ler_transcricao."
            : "Esta reunião não tem ata nem transcrição — só o áudio.");
        Acervo.AnexarNotas(sb, r);
        return sb.ToString();
    }

    /// <summary>
    /// A primeira linha de <c>ler_ata</c>: se uma pessoa conferiu a ata. É o que
    /// o Claude, e o passo 2, usam para saber em que confiar.
    /// </summary>
    /// <remarks>
    /// Só na ferramenta, e não no recurso <c>…/ata</c>: o recurso é o que se
    /// anexa pelo "+", e continua sendo a ata como está no disco.
    /// </remarks>
    private static string EstadoDaAta(ReuniaoNoAcervo r)
    {
        var c = Conferencia.Ler(r.Pasta);
        if (c is null) return "Estado: escrita por um modelo, sem conferência.";
        if (c.Estado != Conferencia.Conferida) return "Estado: rascunho, não conferida.";
        string linha = $"Estado: conferida em {DiaDoIso(c.ConcluidaEm)}.";
        if (c.Envios.Count > 0) linha += $" Enviada em {DiaDoIso(c.Envios[^1].Em)}.";
        return linha;
    }

    /// <summary>"2026-09-01T11:00:00-03:00" → "01/09/2026", pelo texto: o dia de quem escreveu.</summary>
    private static string DiaDoIso(string? iso) =>
        iso is { Length: >= 10 } && DateOnly.TryParseExact(iso[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                                                            DateTimeStyles.None, out var dia)
            ? dia.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "data desconhecida";

    private string LerTranscricao(JsonObject args)
    {
        var r = Reuniao(args);
        double? de = Instante(args, "de"), ate = Instante(args, "ate");
        if (de is not null && ate is not null && ate <= de)
            throw new ErroDeUso("\"ate\" precisa vir depois de \"de\".");

        return Acervo.TextoDaTranscricao(r, de, ate)
               ?? Acervo.Cabecalho(r) + "\nEsta reunião ainda não foi transcrita — só o áudio existe.";
    }

    private string Buscar(JsonObject args)
    {
        string termo = Arg(args, "termo") ?? throw new ErroDeUso("Diga o que procurar em \"termo\".");
        string? soEm = Arg(args, "reuniao") is not null ? Reuniao(args).Id : null;
        var filtro = Filtro(args);
        int limite = Inteiro(args, "limite", 30, 200);

        var (achados, total) = acervo.Buscar(termo, filtro, soEm, limite);
        string onde = soEm is not null ? $" na reunião {soEm}" : DescreverFiltro(filtro);
        if (total == 0)
            return $"Nada encontrado para \"{termo}\"{onde}. A busca pede todas as palavras na mesma "
                   + "fala; tente menos palavras, ou outra grafia de nome próprio.";

        var sb = new StringBuilder();
        int reunioes = achados.Select(a => a.Reuniao.Id).Distinct().Count();
        sb.Append($"{Ocorrencias(total)} de \"{termo}\"{onde}");
        sb.AppendLine(total > achados.Count
            ? $"; aqui estão as {achados.Count} primeiras, da reunião mais nova para a mais antiga. "
              + "Estreite por cliente, projeto ou data para ver as outras."
            : $", em {Reunioes(reunioes)}.");

        string? atual = null;
        foreach (var a in achados)
        {
            if (a.Reuniao.Id != atual)
            {
                atual = a.Reuniao.Id;
                sb.AppendLine().Append("## ").Append(a.Reuniao.Id).Append(" — ").Append(a.Reuniao.Rotulo);
                if (Acervo.Vinculo(a.Reuniao) is { } v) sb.Append(" (").Append(v).Append(')');
                sb.AppendLine();
            }
            sb.AppendLine(a.Instante is { } t
                ? "- " + Acervo.Linha(new Fala(t, a.Falante, a.Trecho))
                : $"- {a.Fonte}: {a.Trecho}");
        }
        return sb.ToString();
    }

    /// <summary>
    /// A reunião como o modelo local a recebe para a formalização: as pessoas,
    /// o vocabulário, as notas, as regras do tipo e as falas numeradas.
    /// </summary>
    /// <remarks>
    /// A numeração é a do <see cref="AtaDeFormalizacao.Turnos"/>, a mesma da
    /// extração local: é ela que <c>propor_ata</c> resolve de volta em tempo e
    /// texto. Reunião longa para numa fala inteira e diz de onde continuar.
    /// </remarks>
    private string PrepararAta(JsonObject args)
    {
        var r = Reuniao(args);
        var dados = Acervo.Transcricao(r)
            ?? throw new ErroDeUso("Esta reunião ainda não foi transcrita — sem transcrição não há ata.");
        int? aPartirDe = Arg(args, "a_partir_de") is null ? null : Inteiro(args, "a_partir_de", 1, int.MaxValue);
        var turnos = AtaDeFormalizacao.Turnos(dados.Segments);

        var sb = new StringBuilder(Acervo.Cabecalho(r, dados));
        sb.Append("versao: ").AppendLine(Acervo.VersaoDaTranscricao(r) ?? "");
        sb.AppendLine("Mande esta versão de volta em propor_ata.");

        if (aPartirDe is null)
        {
            var ctx = _contexto(r.Pasta, dados);
            sb.AppendLine().AppendLine("## Pessoas");
            foreach (var p in ctx.Pessoas)
                sb.Append("- ").Append(p.Nome).Append(" — ").AppendLine(p.DaCasa switch
                {
                    true => "da casa",
                    false => "do cliente",
                    null => "lado desconhecido",
                });
            if (ctx.Pessoas.Count == 0) sb.AppendLine("A agenda não diz quem esteve, nem de que lado.");
            sb.Append("O cliente é ").Append(ctx.Cliente is { Length: > 0 } c ? c : "(não informado)")
              .Append("; a casa é ").Append(ctx.Casa.Length > 0 ? ctx.Casa : "(não informada)").AppendLine(".");

            if (ctx.Vocabulario.Trim() is { Length: > 0 } voc)
                sb.AppendLine().AppendLine("## Vocabulário do projeto").AppendLine(voc);
            if (ctx.Notas.Trim() is { Length: > 0 } notas)
                sb.AppendLine().AppendLine("## Notas de quem gravou").AppendLine(notas);
            if (ModelosDeAta.Buscar(AtaDeFormalizacao.Id) is { } tipo)
                sb.AppendLine().AppendLine("## Regras deste tipo de ata").AppendLine(tipo.TextoParaPrompt().Trim());

            // O que está aberto no projeto, sem esta reunião: é por estas refs que
            // propor_ata diz o que um item continua, fecha ou revisa.
            var abertos = AbertosDoProjeto(r);
            if (abertos.Count > 0)
            {
                sb.AppendLine().AppendLine("## Itens abertos do projeto");
                sb.AppendLine("Se um item desta reunião continua, fecha ou revisa um destes, diga em \"liga\" "
                              + "no propor_ata. A pessoa confirma a ligação no PulseMeet.");
                foreach (var i in abertos) sb.AppendLine(LinhaDoAberto(i));
            }
        }

        sb.AppendLine().AppendLine("## Transcrição");
        foreach (var t in turnos.Where(t => aPartirDe is null || t.N >= aPartirDe))
        {
            string linha = AtaDeFormalizacao.TextoNumerado([t]);
            if (sb.Length + linha.Length > Acervo.TranscricaoMaxima)
            {
                sb.AppendLine().Append("[a transcrição continua: chame preparar_ata de novo com a_partir_de = ")
                  .Append(t.N).AppendLine("]");
                break;
            }
            sb.Append(linha);
        }
        return sb.ToString();
    }

    /// <summary>
    /// A única ferramenta que escreve, e só num arquivo: <c>proposta-do-claude.json</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Nunca toca no <c>ata.md</c>, no <c>ata.json</c> nem no
    /// <c>conferencia.json</c>.</b> Quem transforma a proposta em rascunho é o
    /// app, por um gesto da pessoa: nada do que ela já tem muda sem isso, e dois
    /// processos nunca escrevem o mesmo arquivo (desenho da ata conferida, §8.2).
    /// </para>
    /// <para>
    /// A entrada vem de um modelo e é lida à mão, com tolerância: o que não é
    /// lista vale lista vazia, item que não é objeto é pulado, número de fala
    /// aceita texto. O que cai sai dito na resposta, para o Claude corrigir a
    /// citação e propor de novo — nunca uma exceção.
    /// </para>
    /// </remarks>
    private string ProporAta(JsonObject args)
    {
        var r = Reuniao(args);
        var dados = Acervo.Transcricao(r)
            ?? throw new ErroDeUso("Esta reunião ainda não foi transcrita — sem transcrição não há ata.");
        string versao = Arg(args, "versao")
            ?? throw new ErroDeUso("Mande em \"versao\" a versão que preparar_ata devolveu.");
        if (versao != Acervo.VersaoDaTranscricao(r))
            throw new ErroDeUso("A transcrição mudou desde que você a leu. Chame preparar_ata de novo e "
                                + "refaça as citações.");

        // As ligações só valem para um item aberto do projeto; a que não vale cai
        // e fica dita, e o item entra sem ela. Entram por confirmar: só a pessoa,
        // no app, transforma uma ligação em acontecimento.
        var abertos = AbertosDoProjeto(r).ToDictionary(i => i.Ref);
        var descartadas = new List<string>();
        LigacaoDoItem? Ligacao(JsonObject o, string texto)
        {
            if (o["liga"] is not JsonObject liga) return null;
            string alvo = Arg(liga, "ref") ?? "";
            string? como = Arg(liga, "como");
            if (!LigacaoDoItem.ComoValido(como))
            {
                descartadas.Add($"Ligação descartada (\"como\" é continua, fecha ou revisa): {texto}");
                return null;
            }
            if (!abertos.TryGetValue(alvo, out var item))
            {
                descartadas.Add($"Ligação descartada (o item {alvo} não está aberto no projeto): {texto}");
                return null;
            }
            return new LigacaoDoItem
            {
                Reuniao = item.Reuniao, Item = item.Item, Como = como!, Confirmada = false, TextoDoAlvo = item.Texto,
            };
        }

        var resolvidos = Objetos(args, "resolvidos")
            .Select(o => new AtaDeFormalizacao.Resolvido(Arg(o, "tema") ?? "", Arg(o, "decisao") ?? "", NumerosDasFalas(o))
                         { Liga = Ligacao(o, Arg(o, "decisao") ?? "") })
            .ToList();
        var pendentes = Objetos(args, "pendentes")
            .Select(o => new AtaDeFormalizacao.Pendente(Arg(o, "o_que") ?? "", Arg(o, "responsavel") ?? "",
                                                        Arg(o, "prazo") ?? "", NumerosDasFalas(o))
                         { Lado = Arg(o, "lado") ?? "", Liga = Ligacao(o, Arg(o, "o_que") ?? "") })
            .ToList();
        var aConfirmar = Objetos(args, "a_confirmar")
            .Select(o => new AtaDeFormalizacao.AConfirmar(Arg(o, "texto") ?? "", Arg(o, "motivo") ?? "", NumerosDasFalas(o)))
            .ToList();
        if (resolvidos.Count + pendentes.Count + aConfirmar.Count == 0)
            throw new ErroDeUso("A proposta não tem nenhum item. Mande resolvidos, pendentes ou a_confirmar, "
                                + "cada um com as linhas que o sustentam.");

        var turnos = AtaDeFormalizacao.Turnos(dados.Segments);
        var (conferida, obs) = AtaDeFormalizacao.Conferir(
            new AtaDeFormalizacao.Extracao(resolvidos, pendentes) { AConfirmar = aConfirmar },
            turnos, _contexto(r.Pasta, dados));
        var proposta = Conferencia.DoClaude(conferida, obs, turnos, Arg(args, "abertura") ?? "", DateTimeOffset.Now);
        proposta.SalvarComoProposta(r.Pasta);

        int Conta(string tipo) => proposta.Itens.Count(i => i.Tipo == tipo);
        int nr = Conta(ItemDaConferencia.Resolvido), np = Conta(ItemDaConferencia.Pendente),
            nc = Conta(ItemDaConferencia.AConfirmar);
        var sb = new StringBuilder();
        sb.Append("Proposta gravada para a reunião ").Append(r.Id).Append(": ")
          .Append(nr == 1 ? "1 resolvido" : $"{nr} resolvidos").Append(", ")
          .Append(np == 1 ? "1 pendente" : $"{np} pendentes").Append(", ")
          .Append(nc).AppendLine(" a confirmar.");

        var comAviso = proposta.Itens.Where(i => i.Avisos.Count > 0).ToList();
        if (comAviso.Count > 0)
        {
            sb.AppendLine().AppendLine("Ficaram com aviso, para a pessoa conferir:");
            foreach (var i in comAviso)
                foreach (var a in i.Avisos)
                    sb.Append("- ").Append(i.Tipo == ItemDaConferencia.Resolvido && i.Tema.Length > 0
                        ? $"{i.Tema}: {i.Texto}" : i.Texto).Append(" — ").AppendLine(a.Texto);
        }
        if (descartadas.Count > 0)
        {
            sb.AppendLine().AppendLine("Ligações que não entraram:");
            foreach (var d in descartadas) sb.Append("- ").AppendLine(d);
        }
        if (obs.Count > 0)
        {
            sb.AppendLine().AppendLine("Ficaram de fora ou foram anotados:");
            foreach (var o in obs) sb.Append("- ").AppendLine(o);
        }
        sb.AppendLine().AppendLine("A proposta ainda não é a ata. Diga à pessoa para abrir a aba Ata desta "
                                   + "reunião no PulseMeet e conferir item por item.");
        return sb.ToString();
    }

    /// <summary>O que está aberto no projeto da reunião, sem ela. Sem projeto, nada.</summary>
    private List<ItemDoProjeto> AbertosDoProjeto(ReuniaoNoAcervo r)
    {
        if (r.Cliente is not { Length: > 0 } && r.Projeto is not { Length: > 0 }) return [];
        try
        {
            return [.. LeitorDoProjeto.Ler(acervo.Raiz, r.Cliente ?? "", r.Projeto ?? "", semAReuniao: r.Id)
                .Itens.Where(i => i.Aberto)];
        }
        catch (Exception)
        {
            return [];
        }
    }

    /// <summary><c>- ref — pendente (cliente, Carla, sexta): texto</c>, ou <c>- ref — decisão: texto</c>.</summary>
    private static string LinhaDoAberto(ItemDoProjeto i)
    {
        if (i.Tipo == ItemDoProjeto.Decisao) return $"- {i.Ref} — decisão: {i.Texto}";
        var partes = new[] { i.Lado, i.Responsavel, i.Prazo }.Where(x => x.Length > 0).ToList();
        return $"- {i.Ref} — pendente" + (partes.Count > 0 ? $" ({string.Join(", ", partes)})" : "") + $": {i.Texto}";
    }

    /// <summary>
    /// As pendências e as decisões de um projeto, do registro derivado das atas
    /// conferidas. <b>A nota interna não aparece</b>: ela nunca sai do app.
    /// </summary>
    private string ListarPendencias(JsonObject args)
    {
        string cliente = Arg(args, "cliente") ?? throw new ErroDeUso("Diga o cliente em \"cliente\".");
        string? projeto = Arg(args, "projeto");
        bool todas = Arg(args, "estado") == "todas";

        var (cl, pr) = ResolverProjeto(cliente, projeto);
        var registro = LeitorDoProjeto.Ler(acervo.Raiz, cl, pr);
        var hoje = DateOnly.FromDateTime(DateTime.Now);

        var sb = new StringBuilder();
        sb.Append("# Pendências — ").Append(cl).Append(" › ").AppendLine(pr);
        sb.AppendLine(registro.VaiAte is { } ate
            ? $"O registro sai das atas conferidas, e vai até a reunião de {ate:dd/MM/yyyy}."
            : "Nenhuma ata deste projeto foi conferida ainda: o registro está vazio. Parta das atas, com ler_ata.");
        foreach (var n in registro.NaoConferidas)
            sb.AppendLine($"A reunião de {n.Quando:dd/MM/yyyy} ainda não foi conferida: o que saiu dela não está aqui.");

        void Secao(string titulo, IEnumerable<ItemDoProjeto> itens)
        {
            var lista = itens.ToList();
            if (lista.Count == 0) return;
            sb.AppendLine().Append("## ").AppendLine(titulo);
            foreach (var i in lista) sb.AppendLine(LinhaDaPendencia(i, hoje));
        }
        bool Pend(ItemDoProjeto i) => i.Tipo == ItemDoProjeto.Pendencia;
        Secao("Pendentes do lado do cliente", registro.Abertas("cliente"));
        Secao("Pendentes do nosso lado", registro.Abertas("nosso"));
        Secao("Pendentes sem lado", registro.Itens.Where(i => Pend(i) && i.Estado == "aberta" && i.Lado is not ("nosso" or "cliente")));
        Secao("Decisões vigentes", registro.Itens.Where(i => !Pend(i) && i.Estado == "vigente"));
        if (todas)
        {
            Secao("Concluídas e canceladas", registro.Itens.Where(i => Pend(i) && i.Estado != "aberta"));
            Secao("Decisões revistas", registro.Itens.Where(i => !Pend(i) && i.Estado == "revista"));
        }
        if (registro.Itens.Count == 0 && registro.VaiAte is not null) sb.AppendLine().AppendLine("Nada registrado.");
        return sb.ToString();
    }

    /// <summary>
    /// O projeto que cliente e projeto (pedaços, sem acento) apontam. Nenhum, ou
    /// mais de um sem dizer qual, é erro de uso — com a lista para escolher.
    /// </summary>
    private (string Cliente, string Projeto) ResolverProjeto(string cliente, string? projeto)
    {
        string c = Acervo.Normalizar(cliente), p = projeto is null ? "" : Acervo.Normalizar(projeto);
        var pares = acervo.Listar()
            .Where(r => r.Cliente is { Length: > 0 } && Acervo.Normalizar(r.Cliente).Contains(c)
                        && (projeto is null || Acervo.Normalizar(r.Projeto ?? "").Contains(p)))
            .GroupBy(r => ArquivoDoProjeto.Chave(r.Cliente!) + "--" + ArquivoDoProjeto.Chave(r.Projeto ?? ""))
            .Select(g => (Cliente: g.Last().Cliente!, Projeto: g.Last().Projeto ?? ""))
            .ToList();
        if (pares.Count == 0)
            throw new ErroDeUso($"Nenhum projeto de cliente \"{cliente}\"" + (projeto is null ? "" : $" e projeto \"{projeto}\"")
                                + ". Use listar_clientes para ver os nomes como estão gravados.");
        if (pares.Count > 1)
            throw new ErroDeUso("Esse nome casa com mais de um projeto; diga qual em \"projeto\":\n"
                                + string.Join("\n", pares.Select(x => $"- {x.Cliente} › {x.Projeto}")));
        return pares[0];
    }

    /// <summary>
    /// O estado de um projeto em andamento, proposto de uma vez. Grava só a
    /// proposta, ao lado do arquivo do projeto; quem a transforma em itens é a
    /// pessoa, na aba Projetos. O que não vale cai, e fica dito na resposta.
    /// </summary>
    private string ProporEstadoDoProjeto(JsonObject args)
    {
        var (cl, pr) = ResolverProjeto(Arg(args, "cliente") ?? throw new ErroDeUso("Diga o cliente em \"cliente\"."),
                                       Arg(args, "projeto"));
        string chave = ArquivoDoProjeto.Chave(cl) + "--" + ArquivoDoProjeto.Chave(pr);
        var proposta = new EstadoPropostoDoProjeto
        {
            Cliente = cl, Projeto = pr, CriadaEm = DateTimeOffset.Now.ToString("o", CultureInfo.InvariantCulture),
        };
        var descartados = new List<string>();
        foreach (var o in Objetos(args, "itens"))
        {
            string texto = Arg(o, "texto") ?? "";
            string tipo = Arg(o, "tipo") ?? "pendente";
            if (texto.Length == 0) { descartados.Add("item sem texto"); continue; }
            if (tipo is not ("pendente" or "resolvido")) { descartados.Add($"tipo desconhecido ({tipo}): {texto}"); continue; }

            var item = new ItemProposto
            {
                Tipo = tipo, Texto = texto, Tema = Arg(o, "tema") ?? "", Responsavel = Arg(o, "responsavel") ?? "",
                Prazo = Arg(o, "prazo") ?? "", Lado = Arg(o, "lado") is "nosso" or "cliente" ? Arg(o, "lado")! : "",
            };
            string estado = Arg(o, "estado") ?? (tipo == "resolvido" ? "vigente" : "aberta");
            item.Estado = tipo == "resolvido" ? "vigente" : estado is "concluida" or "cancelada" ? estado : "aberta";
            if (tipo == "pendente" && item.Lado.Length == 0) item.Avisos.Add("sem lado: diga de quem é ao aceitar");

            // A reunião de origem só vale se é deste projeto; a citação só vale se está nela.
            DateTime? dia = null;
            if (Arg(o, "reuniao") is { } idDaReuniao)
            {
                var r = acervo.Achar(idDaReuniao);
                if (r is null || ArquivoDoProjeto.Chave(r.Cliente ?? "") + "--" + ArquivoDoProjeto.Chave(r.Projeto ?? "") != chave)
                    item.Avisos.Add($"a reunião {idDaReuniao} não é deste projeto, ou não existe");
                else
                {
                    item.Reuniao = r.Id;
                    dia = r.Quando;
                    if (Arg(o, "citacao") is { } citacao)
                    {
                        if (AcharFala(r, citacao) is { } fala) item.Falas.Add(fala);
                        else item.Avisos.Add("a citação não foi achada na transcrição dessa reunião");
                    }
                }
            }
            item.Desde = DiaValido(Arg(o, "desde")) ?? dia?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                         ?? DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (DiaValido(Arg(o, "desde")) is null && dia is null) item.Avisos.Add("sem data de origem: entra com a de hoje");
            item.FechouEm = DiaValido(Arg(o, "fechou_em"));
            if (item.Estado is "concluida" or "cancelada" && item.FechouEm is null)
                item.Avisos.Add("sem data de entrega: entra fechado no dia em que nasceu");
            item.PrazoEm = DiaValido(Arg(o, "prazo_em"));
            proposta.Itens.Add(item);
        }
        if (proposta.Itens.Count == 0)
            throw new ErroDeUso("A proposta não tem nenhum item válido. Cada item precisa de tipo e texto.");
        proposta.Salvar(acervo.Raiz);

        int abertas = proposta.Itens.Count(i => i.Tipo == "pendente" && i.Estado == "aberta");
        int fechadas = proposta.Itens.Count(i => i.Tipo == "pendente" && i.Estado != "aberta");
        int decisoes = proposta.Itens.Count(i => i.Tipo == "resolvido");
        var sb = new StringBuilder();
        sb.Append($"Proposta gravada para {cl} › {pr}: {proposta.Itens.Count} itens ")
          .AppendLine($"({abertas} abertas, {fechadas} entregues ou canceladas, {decisoes} decisões).");
        var comAviso = proposta.Itens.Where(i => i.Avisos.Count > 0).ToList();
        if (comAviso.Count > 0)
        {
            sb.AppendLine().AppendLine("Com aviso:");
            foreach (var i in comAviso) sb.Append("- ").Append(i.Texto).Append(" — ").AppendLine(string.Join("; ", i.Avisos));
        }
        if (descartados.Count > 0)
        {
            sb.AppendLine().AppendLine("Ficaram de fora:");
            foreach (var d in descartados) sb.Append("- ").AppendLine(d);
        }
        sb.AppendLine().AppendLine("A proposta ainda não está no projeto. Diga à pessoa para abrir a aba Projetos do "
                                   + "PulseMeet, entrar no projeto e aceitar os itens que valem.");
        return sb.ToString();
    }

    /// <summary>A fala da reunião que contém o trecho, sem acento e sem caixa.</summary>
    private static Atas.FalaCitada? AcharFala(ReuniaoNoAcervo r, string citacao)
    {
        if (Acervo.Transcricao(r) is not { } dados) return null;
        string alvo = AtaDeFormalizacao.SemAcento(citacao).Trim().TrimEnd('.', ' ');
        if (alvo.Length < 8) return null;
        var t = AtaDeFormalizacao.Turnos(dados.Segments)
            .FirstOrDefault(x => AtaDeFormalizacao.SemAcento(x.Texto).Contains(alvo));
        return t is null ? null : new Atas.FalaCitada { Inicio = t.Inicio, Fim = t.Fim, Falante = t.Falante, Texto = t.Texto };
    }

    private static string? DiaValido(string? texto) =>
        DateOnly.TryParseExact(texto ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null;

    private static string LinhaDaPendencia(ItemDoProjeto i, DateOnly hoje)
    {
        var partes = new List<string> { i.Tipo == ItemDoProjeto.Decisao && i.Tema.Length > 0 ? $"{i.Tema}: {i.Texto}" : i.Texto };
        if (i.Responsavel.Length > 0) partes.Add(i.Responsavel);
        if (i.Prazo.Length > 0 || i.PrazoEm is not null)
        {
            string prazo = i.PrazoEm is { } d ? $"{i.Prazo} ({d:dd/MM})".Trim() : i.Prazo;
            if (i.Estado == "aberta" && i.PrazoEm is { } v && v < hoje)
                prazo += $", vencida há {hoje.DayNumber - v.DayNumber} dias";
            partes.Add("prazo: " + prazo);
        }
        partes.Add($"desde {i.NasceuEm:dd/MM/yyyy}");
        if (i.Mencoes > 1) partes.Add($"cobrada em {i.Mencoes} reuniões");
        if (i.FechouEm is { } f) partes.Add($"{i.Estado} em {f:dd/MM/yyyy}");
        return $"- {i.Ref} — " + string.Join(" · ", partes);
    }

    /// <summary>Os objetos de uma lista; o que não é lista vale vazia, e o que não é objeto é pulado.</summary>
    private static IEnumerable<JsonObject> Objetos(JsonObject args, string chave) =>
        args[chave] is JsonArray lista ? lista.OfType<JsonObject>() : [];

    /// <summary>
    /// Os números das falas citadas: número, ou texto com número ("7", "L7").
    /// O resto, e o que é menor que 1, é jogado fora.
    /// </summary>
    private static List<int> NumerosDasFalas(JsonObject item)
    {
        var numeros = new List<int>();
        if (item["linhas"] is not JsonArray linhas) return numeros;
        foreach (var no in linhas)
        {
            if (no is not JsonValue v) continue;
            double n;
            if (v.TryGetValue<double>(out double d)) n = d;
            else if (v.TryGetValue<string>(out var s)
                     && double.TryParse(s.Trim().TrimStart('L', 'l'), NumberStyles.Float, CultureInfo.InvariantCulture, out double ds))
                n = ds;
            else continue;
            if (n >= 1 && n <= int.MaxValue && n == Math.Floor(n)) numeros.Add((int)n);
        }
        return numeros;
    }

    private string DescreverAberta()
    {
        if (ReuniaoAberta.Ler(caminhoDaReuniaoAberta) is { } marca && acervo.Achar(marca.Id) is { } r)
        {
            var sb = new StringBuilder();
            sb.Append("A última reunião aberta no PulseMeet é a ").Append(r.Id);
            if (marca.AbertaEm > DateTimeOffset.MinValue)
                sb.Append(", aberta em ").Append(marca.AbertaEm.LocalDateTime.ToString("dd/MM/yyyy 'às' HH:mm"));
            sb.AppendLine(".").AppendLine().Append(Acervo.Cabecalho(r));
            sb.Append("Tem: ").AppendLine(OQueTem(r)).AppendLine();
            sb.AppendLine($"Use ler_ata ou ler_transcricao com reuniao = \"{r.Id}\".");
            return sb.ToString();
        }

        var ultima = acervo.Listar().LastOrDefault();
        return "Nenhuma reunião foi aberta no PulseMeet ainda."
               + (ultima is not null
                   ? $" A gravada mais recente é {LinhaDaLista(ultima)[2..]}."
                   : " O acervo está vazio.");
    }

    // ──────────────────────────────────────────────────────────── recursos

    /// <summary>
    /// A ata e a transcrição de cada reunião, da mais nova para a mais antiga,
    /// com a reunião aberta no app em primeiro lugar.
    /// </summary>
    /// <remarks>
    /// O <c>(JsonNode)</c> nos <c>Add</c> não é enfeite: sem ele o compilador
    /// escolhe o <c>Add&lt;T&gt;</c> genérico, que o trimming não garante — o
    /// <c>publicar.sh</c> recusa com IL2026, e os testes passam sem notar.
    /// </remarks>
    public JsonArray Recursos()
    {
        var lista = new JsonArray();
        if (Aberta() is { } aberta)
        {
            if (aberta.TemAta)
                lista.Add((JsonNode)Recurso($"{Esquema}reuniao-aberta/ata", "Reunião aberta no PulseMeet — ata",
                                  aberta.Rotulo, "text/markdown"));
            if (aberta.Transcrita)
                lista.Add((JsonNode)Recurso($"{Esquema}reuniao-aberta/transcricao",
                                  "Reunião aberta no PulseMeet — transcrição", aberta.Rotulo, "text/plain"));
        }

        foreach (var r in Enumerable.Reverse(acervo.Listar()))
        {
            string? sobre = Acervo.Vinculo(r);
            if (r.TemAta)
                lista.Add((JsonNode)Recurso($"{Esquema}reuniao/{r.Id}/ata", $"{r.Rotulo} — ata", sobre, "text/markdown"));
            if (r.Transcrita)
                lista.Add((JsonNode)Recurso($"{Esquema}reuniao/{r.Id}/transcricao", $"{r.Rotulo} — transcrição",
                                  sobre, "text/plain"));
        }
        return lista;
    }

    public static JsonArray ModelosDeRecurso() => new(
        new JsonObject
        {
            ["uriTemplate"] = Esquema + "reuniao/{id}/ata",
            ["name"] = "Ata de uma reunião",
            ["description"] = "A ata, com as notas de quem gravou. O id é o nome da pasta.",
            ["mimeType"] = "text/markdown",
        },
        new JsonObject
        {
            ["uriTemplate"] = Esquema + "reuniao/{id}/transcricao",
            ["name"] = "Transcrição de uma reunião",
            ["description"] = "A transcrição, uma fala por linha, com o minuto e quem falou.",
            ["mimeType"] = "text/plain",
        });

    public JsonObject LerRecurso(string? uri)
    {
        if (uri is null || !uri.StartsWith(Esquema, StringComparison.Ordinal))
            throw new ErroDoMcp(-32602, $"endereço que não é do PulseMeet: {uri}");

        string[] partes = uri[Esquema.Length..].Split('/');
        ReuniaoNoAcervo? r;
        string parte;
        if (partes is ["reuniao-aberta", var p1])
            (r, parte) = (Aberta(), p1);
        else if (partes is ["reuniao", var id, var p2])
            (r, parte) = (acervo.Achar(Uri.UnescapeDataString(id)), p2);
        else
            throw new ErroDoMcp(-32002, $"recurso desconhecido: {uri}");

        if (r is null) throw new ErroDoMcp(-32002, $"reunião não encontrada: {uri}");

        var (texto, tipo) = parte switch
        {
            "ata" => (Acervo.TextoDaAta(r), "text/markdown"),
            "transcricao" => (Acervo.TextoDaTranscricao(r), "text/plain"),
            _ => throw new ErroDoMcp(-32002, $"recurso desconhecido: {uri}"),
        };
        if (texto is null)
            throw new ErroDoMcp(-32002, parte == "ata" ? "esta reunião não tem ata"
                                                       : "esta reunião não foi transcrita");

        return new JsonObject
        {
            ["contents"] = new JsonArray(new JsonObject
            {
                ["uri"] = uri,
                ["mimeType"] = tipo,
                ["text"] = texto,
            }),
        };
    }

    private ReuniaoNoAcervo? Aberta() =>
        ReuniaoAberta.Ler(caminhoDaReuniaoAberta) is { } marca ? acervo.Achar(marca.Id) : null;

    private static JsonObject Recurso(string uri, string nome, string? descricao, string tipo)
    {
        var o = new JsonObject { ["uri"] = uri, ["name"] = nome, ["title"] = nome, ["mimeType"] = tipo };
        if (descricao is not null) o["description"] = descricao;
        return o;
    }

    // ───────────────────────────────────────────────────────────── prompts

    public static JsonArray Prompts() => new(
        DefinicaoDePrompt("timeline", "Linha do tempo de um cliente",
            "O que aconteceu com um cliente ao longo das reuniões: decisões, ações e o que ficou pelo caminho.",
            Argumento("cliente", "O cliente, como está no PulseMeet (ou um pedaço do nome).", true),
            Argumento("projeto", "Só este projeto.", false),
            Argumento("desde", "A partir de que dia, AAAA-MM-DD.", false)),

        DefinicaoDePrompt("follow-up", "E-mail de follow-up",
            "O e-mail para os participantes depois de uma reunião.",
            Argumento("reuniao", "O id da reunião. Vazio, a reunião aberta no PulseMeet.", false)),

        DefinicaoDePrompt("preparar-reuniao", "Preparar a próxima reunião",
            "O que está pendente com um cliente, e uma pauta para a próxima reunião.",
            Argumento("cliente", "O cliente, como está no PulseMeet (ou um pedaço do nome).", true),
            Argumento("projeto", "Só este projeto.", false)),

        DefinicaoDePrompt("organizar-projeto", "Organizar o projeto",
            "Para projeto que já roda há tempo: o estado atual — o que está aberto, o que foi entregue, as decisões — "
            + "proposto ao PulseMeet para a pessoa aprovar.",
            Argumento("cliente", "O cliente, como está no PulseMeet (ou um pedaço do nome).", true),
            Argumento("projeto", "O projeto.", true)),

        DefinicaoDePrompt("fazer-ata", "Fazer a ata",
            "A ata de formalização de uma reunião, proposta ao PulseMeet para a pessoa conferir.",
            Argumento("reuniao", "O id da reunião. Vazio, a reunião aberta no PulseMeet.", false)));

    public static JsonObject Prompt(string? nome, JsonObject args)
    {
        string? Valor(string chave) => Arg(args, chave);
        string Obrigatorio(string chave) =>
            Valor(chave) ?? throw new ErroDoMcp(-32602, $"o prompt {nome} precisa de \"{chave}\"");

        var (descricao, texto) = nome switch
        {
            "timeline" => ("Linha do tempo de um cliente", TextoDaTimeline(
                Obrigatorio("cliente"), Valor("projeto"), Valor("desde"))),
            "follow-up" => ("E-mail de follow-up", TextoDoFollowUp(Valor("reuniao"))),
            "preparar-reuniao" => ("Preparar a próxima reunião", TextoDoPreparo(
                Obrigatorio("cliente"), Valor("projeto"))),
            "fazer-ata" => ("Fazer a ata", TextoDoFazerAta(Valor("reuniao"))),
            "organizar-projeto" => ("Organizar o projeto", TextoDoOrganizar(Obrigatorio("cliente"), Obrigatorio("projeto"))),
            _ => throw new ErroDoMcp(-32602, $"prompt desconhecido: {nome}"),
        };

        return new JsonObject
        {
            ["description"] = descricao,
            ["messages"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["content"] = new JsonObject { ["type"] = "text", ["text"] = texto },
            }),
        };
    }

    /// <summary>
    /// O primeiro passo das tarefas sobre um projeto: o registro das pendências,
    /// que só tem o que uma pessoa conferiu, antes das atas, que podem errar.
    /// </summary>
    private const string PassoDasPendencias =
        "Chame listar_pendencias. Se o projeto tiver atas conferidas, parta do registro e diga que "
        + "partiu dele; senão, parta das atas, como abaixo, e diga isso.";

    private static string TextoDaTimeline(string cliente, string? projeto, string? desde) =>
        $"Monte a linha do tempo do que aconteceu com o cliente {cliente}"
        + (projeto is not null ? $", no projeto {projeto}" : "")
        + (desde is not null ? $", desde {desde}" : "")
        + ", a partir das reuniões gravadas no PulseMeet.\n\n"
        + "1. " + PassoDasPendencias + "\n"
        + "2. Use listar_reunioes com o filtro do cliente para achar as reuniões. Se o nome casar "
        + "com mais de um cliente, diga quais são e pergunte se junto ou separo.\n"
        + "3. Leia a ata de cada uma com ler_ata, em ordem de data. Reunião sem ata: leia a transcrição.\n"
        + "4. De cada reunião, registre a data, o que mudou, as decisões e as ações com responsável e prazo.\n"
        + "5. Acompanhe as ações de uma reunião para a outra: quando uma foi concluída, quando voltou "
        + "a ser cobrada, e quando sumiu sem ninguém dizer que foi feita.\n"
        + "6. Aponte as decisões que foram revistas ou revertidas depois.\n"
        + "7. Quando uma ata parecer errada ou vaga num ponto que importa, confira com buscar ou "
        + "ler_transcricao e cite o minuto.\n\n"
        + "Entregue um resumo de onde o projeto está hoje, a linha do tempo em ordem de data, as "
        + "pendências em aberto e os riscos. Cite a data da reunião em cada item.";

    private static string TextoDoFollowUp(string? reuniao) =>
        "Escreva o e-mail de follow-up da "
        + (reuniao is not null ? $"reunião {reuniao} do PulseMeet"
                               : "reunião aberta no PulseMeet (use reuniao_aberta para saber qual é)")
        + ".\n\nLeia a ata com ler_ata; se ela não bastar para algum ponto, confira na transcrição. "
        + "O e-mail vai para os participantes: agradeça em uma linha, resuma o que foi discutido, "
        + "liste as decisões e as próximas ações com responsável e prazo, e termine com o que ficou "
        + "para a próxima reunião. Escreva direto, e não invente prazo que ninguém disse.";

    private static string TextoDoPreparo(string cliente, string? projeto) =>
        $"Prepare a minha próxima reunião com o cliente {cliente}"
        + (projeto is not null ? $", no projeto {projeto}" : "")
        + ".\n\n" + PassoDasPendencias + "\n\nUse listar_reunioes para achar as últimas reuniões — as três ou quatro mais recentes "
        + "bastam, a menos que algo mais antigo continue em aberto — e leia as atas. Entregue o que "
        + "ficou pendente do nosso lado e do lado deles, o que foi prometido e ainda não foi cumprido, "
        + "as decisões em suspenso, os riscos que apareceram, e uma pauta com as perguntas que vale "
        + "fazer. Cite a data da reunião de onde saiu cada ponto.";

    /// <summary>
    /// O pedido pronto para a ata: as regras da extração de hoje mais o que o
    /// teste de 11/11/2026 ensinou — a conversa antes da pauta, o recap como
    /// lista de conferência, e o que alguém ficou de verificar nunca resolvido.
    /// Ver o desenho da ata conferida, §8.3.
    /// </summary>
    /// <summary>
    /// O pedido para semear um projeto em andamento: o que o Claude já sabe dele,
    /// conferido no acervo, proposto para a pessoa aprovar de uma vez.
    /// </summary>
    private static string TextoDoOrganizar(string cliente, string projeto) =>
        $"Organize o estado atual do projeto {projeto}, do cliente {cliente}, no PulseMeet.\n\n"
        + "1. Chame listar_pendencias com esse cliente e projeto. O que já está lá não se repete.\n"
        + "2. Use listar_reunioes para ver as reuniões do projeto, e leia as atas (ler_ata). Vá à transcrição "
        + "(buscar, ler_transcricao) para conferir um ponto e para achar a fala que sustenta cada item.\n"
        + "3. Junte com o que você já sabe deste projeto de outras conversas, e diga à pessoa o que veio de onde.\n"
        + "4. Monte o estado: as pendências abertas (o que falta, de que lado, com quem, prazo como foi dito), as "
        + "entregues ou canceladas (com o dia em que fecharam) e as decisões vigentes. Uma decisão revista depois "
        + "não entra; entra a que vale hoje.\n"
        + "5. Nada é dado como entregue sem uma fala ou uma ata dizendo que foi entregue. Na dúvida, é aberta.\n"
        + "6. Cada item leva a reunião de onde saiu (o id de listar_reunioes), o dia em que nasceu e, quando "
        + "achar, uma citação literal da fala.\n"
        + "7. Proponha com propor_estado_do_projeto. Se a resposta disser que algo caiu, corrija e proponha de "
        + "novo: uma proposta nova substitui a anterior.\n\n"
        + "Termine dizendo quantos itens propôs em cada grupo, quais ficaram com aviso, e que a pessoa precisa "
        + "aceitar na aba Projetos do PulseMeet — nada entra no projeto sem isso.";

    private static string TextoDoFazerAta(string? reuniao)
    {
        string qual = reuniao is not null
            ? $"reunião {reuniao} do PulseMeet"
            : "reunião aberta no PulseMeet (use reuniao_aberta para saber qual é)";
        return ""
        + "Escreva a ata de formalização da " + qual + ".\n"
        + "\n"
        + "1. Leia a reunião com preparar_ata. Se a transcrição vier cortada, continue com a_partir_de até o fim antes de escrever qualquer coisa.\n"
        + "2. Leia a reunião inteira, inclusive a conversa antes da pauta: prazo e combinado também aparecem ali.\n"
        + "3. Quando alguém recapitular em voz alta o que ficou combinado, use o recap como lista de conferência do que você extraiu.\n"
        + "4. Separe em três grupos:\n"
        + "   - resolvidos: o que a reunião fechou e o outro lado aceitou;\n"
        + "   - pendentes: o que alguém ficou de fazer, enviar, decidir ou confirmar depois;\n"
        + "   - a_confirmar: o que parece decisão mas não tem a fala em que o outro lado concorda. Diga o motivo em uma frase.\n"
        + "5. Explicação de como algo funciona hoje não é decisão. Exemplo não é fato. O que alguém ficou de verificar é pendente ou a confirmar, nunca resolvido.\n"
        + "6. Prazo só quando foi dito, e como foi dito. Se a reunião disse dois, vale o último.\n"
        + "7. Todo pendente tem lado (nosso ou cliente). Responsável pelo nome quando a fala o diz; sem nome, deixe vazio.\n"
        + "8. Mudança de data ou a próxima reunião entra como um resolvido de tema \"Próxima reunião\".\n"
        + "9. Cada item cita em \"linhas\" os números L das falas que o sustentam. Sem fala, o item não existe.\n"
        + "10. Proponha com propor_ata, mandando de volta a versao que preparar_ata deu. Se a resposta disser que algo caiu por citação errada, corrija e proponha de novo.\n"
        + "\n"
        + "Não entregue a ata no chat como se estivesse pronta. Termine dizendo quantos itens propôs em cada grupo, quais ficaram com aviso, e que a pessoa precisa conferir na aba Ata da reunião, no PulseMeet.";
    }

    // ───────────────────────────────────────────────────────── argumentos

    /// <summary>Um erro de quem chamou: volta como texto com <c>isError</c>, para o modelo corrigir.</summary>
    private sealed class ErroDeUso(string mensagem) : Exception(mensagem);

    private ReuniaoNoAcervo Reuniao(JsonObject args)
    {
        string id = Arg(args, "reuniao")
                    ?? throw new ErroDeUso("Diga qual reunião em \"reuniao\" — o id sai de listar_reunioes.");

        if (id is "aberta" or "atual")
            return Aberta() ?? throw new ErroDeUso(
                "Nenhuma reunião foi aberta no PulseMeet ainda. Use listar_reunioes para escolher uma.");

        return acervo.Achar(id) ?? throw new ErroDeUso(
            $"Não há reunião com id \"{id}\". Os ids saem de listar_reunioes — são o nome da pasta, "
            + "como 2026-10-22_09-01-36.");
    }

    private static FiltroDoAcervo Filtro(JsonObject args) =>
        new(Arg(args, "cliente"), Arg(args, "projeto"), Dia(args, "desde"), Dia(args, "ate"));

    private static string DescreverFiltro(FiltroDoAcervo f)
    {
        var partes = new List<string>();
        if (f.Cliente is not null) partes.Add($"cliente \"{f.Cliente}\"");
        if (f.Projeto is not null) partes.Add($"projeto \"{f.Projeto}\"");
        if (f.Desde is { } d) partes.Add($"desde {d:dd/MM/yyyy}");
        if (f.Ate is { } a) partes.Add($"até {a:dd/MM/yyyy}");
        return partes.Count > 0 ? $" ({string.Join(", ", partes)})" : "";
    }

    private static string? Arg(JsonObject args, string chave) =>
        args[chave] switch
        {
            JsonValue v when v.TryGetValue<string>(out var s) => s.Trim() is { Length: > 0 } t ? t : null,
            JsonValue v when v.TryGetValue<double>(out var n) => n.ToString(CultureInfo.InvariantCulture),
            _ => null,
        };

    private static DateOnly? Dia(JsonObject args, string chave)
    {
        if (Arg(args, chave) is not { } texto) return null;
        if (DateOnly.TryParseExact(texto, ["yyyy-MM-dd", "dd/MM/yyyy"], CultureInfo.InvariantCulture,
                                   DateTimeStyles.None, out var dia))
            return dia;
        if (DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.None, out var q))
            return DateOnly.FromDateTime(q.DateTime);
        throw new ErroDeUso($"\"{chave}\" precisa ser uma data AAAA-MM-DD, e veio \"{texto}\".");
    }

    /// <summary><c>12:03</c>, <c>1:02:03</c>, ou um número de minutos.</summary>
    private static double? Instante(JsonObject args, string chave)
    {
        if (Arg(args, chave) is not { } texto) return null;
        if (double.TryParse(texto, NumberStyles.Float, CultureInfo.InvariantCulture, out double minutos))
            return minutos * 60;

        string[] partes = texto.Split(':');
        if (partes.Length is 2 or 3 && partes.All(p => int.TryParse(p, out _)))
        {
            int[] n = [.. partes.Select(int.Parse)];
            return n.Length == 2 ? n[0] * 60 + n[1] : n[0] * 3600 + n[1] * 60 + n[2];
        }
        throw new ErroDeUso($"\"{chave}\" precisa ser mm:ss ou hh:mm:ss, e veio \"{texto}\".");
    }

    private static int Inteiro(JsonObject args, string chave, int padrao, int maximo) =>
        Arg(args, chave) is { } t && double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out double n)
            ? Math.Clamp((int)n, 1, maximo)
            : padrao;

    // ───────────────────────────────────────────────────────── montagem

    private static JsonObject Ferramenta(string nome, string titulo, string descricao,
                                         JsonObject propriedades, params string[] obrigatorios) =>
        Ferramenta(nome, titulo, descricao, propriedades, escreve: false, obrigatorios);

    /// <param name="escreve">
    /// A ferramenta grava no disco. Ela se declara assim — não destrutiva, e
    /// repetir dá o mesmo resultado —, e o Claude Desktop pede permissão à
    /// pessoa para chamá-la.
    /// </param>
    private static JsonObject Ferramenta(string nome, string titulo, string descricao,
                                         JsonObject propriedades, bool escreve, params string[] obrigatorios) => new()
    {
        ["name"] = nome,
        ["title"] = titulo,
        ["description"] = descricao,
        ["inputSchema"] = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = propriedades,
            ["required"] = new JsonArray([.. obrigatorios.Select(o => (JsonNode?)o)]),
        },
        // Só o disco desta máquina. As que só leem o Claude Desktop pode chamar
        // sem pedir confirmação a cada vez, se a pessoa quiser.
        ["annotations"] = escreve
            ? new JsonObject
            {
                ["title"] = titulo,
                ["readOnlyHint"] = false,
                ["destructiveHint"] = false,
                ["idempotentHint"] = true,
                ["openWorldHint"] = false,
            }
            : new JsonObject
            {
                ["title"] = titulo,
                ["readOnlyHint"] = true,
                ["openWorldHint"] = false,
            },
    };

    private static JsonObject Lista(string descricao, JsonObject propriedades) => new()
    {
        ["type"] = "array",
        ["description"] = descricao,
        ["items"] = new JsonObject { ["type"] = "object", ["properties"] = propriedades },
    };

    private static JsonObject Liga() => new()
    {
        ["type"] = "object",
        ["description"] = "Quando o item continua, fecha ou revisa um item aberto do projeto (os de preparar_ata).",
        ["properties"] = new JsonObject
        {
            ["ref"] = Campo("string", "A referência do item aberto, como em preparar_ata."),
            ["como"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray("continua", "fecha", "revisa") },
        },
    };

    private static JsonObject Linhas() => new()
    {
        ["type"] = "array",
        ["description"] = "Os números L das falas que sustentam o item, como em preparar_ata.",
        ["items"] = new JsonObject { ["type"] = "integer" },
    };

    private static JsonObject Campo(string tipo, string descricao) =>
        new() { ["type"] = tipo, ["description"] = descricao };

    private static JsonObject DefinicaoDePrompt(string nome, string titulo, string descricao,
                                     params JsonObject[] argumentos) => new()
    {
        ["name"] = nome,
        ["title"] = titulo,
        ["description"] = descricao,
        ["arguments"] = new JsonArray([.. argumentos]),
    };

    private static JsonObject Argumento(string nome, string descricao, bool obrigatorio) =>
        new() { ["name"] = nome, ["description"] = descricao, ["required"] = obrigatorio };

    private static JsonObject Resultado(string texto, bool erro) => new()
    {
        ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = texto }),
        ["isError"] = erro,
    };

    private static string Reunioes(int n) => n == 1 ? "1 reunião" : $"{n} reuniões";

    private static string Ocorrencias(int n) => n == 1 ? "1 ocorrência" : $"{n} ocorrências";
}
