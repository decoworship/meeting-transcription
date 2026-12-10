namespace MeetingApp.Nucleo.Projeto;

/// <summary>
/// Junta um projeto em outro: as reuniões, o que aconteceu fora de reunião e o
/// vocabulário — e o nome do que some vira o tipo de reunião.
/// </summary>
/// <remarks>
/// <para>
/// <b>Por que existe</b> (dono, 13/11/2026): para separar tipos de reunião ele
/// criava projetos à parte — "Faturamento B2B" e "Faturamento B2B semanal",
/// "Agentes" e "Agentes (Interno)" —, e as pendências de um não se ligavam às do
/// outro. Com o tipo no vínculo, eles são um projeto só; isto desfaz a
/// duplicação num gesto, em vez de reunião por reunião.
/// </para>
/// <para>
/// O que muda no disco: o <c>reuniao.json</c> de cada reunião da origem, o
/// arquivo do projeto em <c>_projetos/</c> (os itens manuais da origem ganham
/// ids que não colidem) e o cadastro de clientes. As atas e as conferências não
/// mudam — o registro é derivado delas, e passa a sair junto.
/// </para>
/// </remarks>
public static class JuncaoDeProjetos
{
    /// <summary>O que a tela mostra quando um arquivo não deixou terminar a junção.</summary>
    public const string ArquivoEmUso =
        "Algumas reuniões não puderam ser juntadas (um arquivo estava em uso). Tente juntar de novo.";

    /// <param name="tipo">O tipo das reuniões da origem que ainda não têm um. Nulo, ficam sem.</param>
    /// <returns>Quantas reuniões mudaram de projeto.</returns>
    /// <exception cref="InvalidOperationException">
    /// Pedido inválido, ou um arquivo em uso (<see cref="ArquivoEmUso"/>): o que já
    /// foi religado fica, e juntar de novo termina o que faltou sem duplicar nada.
    /// </exception>
    public static int Juntar(string raiz, Projetos cadastro, (string Cliente, string Projeto) de,
                             (string Cliente, string Projeto) para, string? tipo)
    {
        // Um arquivo preso (o OneDrive sincronizando, o app aberto em outra tela)
        // não pode chegar à tela como a mensagem crua do .NET, em inglês.
        try { return JuntarNoDisco(raiz, cadastro, de, para, tipo); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(ArquivoEmUso, e);
        }
    }

    private static int JuntarNoDisco(string raiz, Projetos cadastro, (string Cliente, string Projeto) de,
                                     (string Cliente, string Projeto) para, string? tipo)
    {
        string chaveDe = Chave(de.Cliente, de.Projeto), chavePara = Chave(para.Cliente, para.Projeto);
        if (chaveDe == chavePara) throw new InvalidOperationException("é o mesmo projeto");
        if (string.IsNullOrWhiteSpace(para.Cliente) || string.IsNullOrWhiteSpace(para.Projeto))
            throw new InvalidOperationException("diga o cliente e o projeto de destino");
        string? tipoNovo = tipo?.Trim() is { Length: > 0 } t ? t : null;

        // As reuniões: o vínculo de cada uma da origem aponta o destino.
        int movidas = 0;
        if (Directory.Exists(raiz))
            foreach (string pasta in Directory.EnumerateDirectories(raiz))
            {
                if (!File.Exists(Path.Combine(pasta, "meta.json"))) continue;
                var v = DadosDaReuniao.Ler(pasta);
                if (v.Vazio || Chave(v.Cliente ?? "", v.Projeto ?? "") != chaveDe) continue;
                new DadosDaReuniao { Cliente = para.Cliente.Trim(), Projeto = para.Projeto.Trim(), Tipo = v.Tipo ?? tipoNovo }
                    .Salvar(pasta);
                movidas++;
            }

        SomarArquivoDoProjeto(raiz, de, para);
        EstadoPropostoDoProjeto.Descartar(raiz, de.Cliente, de.Projeto);

        // O cadastro: o vocabulário da origem soma ao do destino, e a origem sai.
        var (cOrigem, pOrigem) = NoCadastro(cadastro, de);
        var (cDestino, pDestino) = NoCadastro(cadastro, para);
        var prefsOrigem = cOrigem is null ? null : cadastro.Preferencias(cOrigem, pOrigem!);
        if (prefsOrigem is not null)
        {
            var prefsDestino = cDestino is null ? null : cadastro.Preferencias(cDestino, pDestino!);
            if (prefsDestino is null)
                cadastro.Salvar(para.Cliente.Trim(), para.Projeto.Trim(), prefsOrigem);
            else
            {
                prefsDestino.InitialPrompt = SomarVocabulario(prefsDestino.InitialPrompt, prefsOrigem.InitialPrompt);
                cadastro.Salvar(cDestino!, pDestino!, prefsDestino);
            }
            // O que a origem tinha de diferente do destino vira o parâmetro do tipo:
            // era por isso que ela existia como projeto à parte.
            if (tipoNovo is not null)
            {
                var destino = cadastro.Preferencias(para.Cliente.Trim(), para.Projeto.Trim())
                              ?? (cDestino is null ? null : cadastro.Preferencias(cDestino, pDestino!));
                string? Dif(string? o, string? d) => o is { Length: > 0 } && o != d ? o : null;
                var doTipo = new PreferenciasDoProjeto
                {
                    Language = Dif(prefsOrigem.Language, destino?.Language),
                    ModelSize = Dif(prefsOrigem.ModelSize, destino?.ModelSize),
                    Engine = Dif(prefsOrigem.Engine, destino?.Engine),
                    DiarModel = Dif(prefsOrigem.DiarModel, destino?.DiarModel),
                    TipoDeAta = Dif(prefsOrigem.TipoDeAta, destino?.TipoDeAta),
                    Diarization = prefsOrigem.Diarization is { } d && d != (destino?.Diarization ?? true) ? d : null,
                };
                if ((doTipo.Language ?? doTipo.ModelSize ?? doTipo.Engine ?? doTipo.DiarModel ?? doTipo.TipoDeAta) is not null
                    || doTipo.Diarization is not null)
                    cadastro.SalvarTipo(cDestino ?? para.Cliente.Trim(), pDestino ?? para.Projeto.Trim(), tipoNovo, doTipo);
            }
            cadastro.ApagarProjeto(cOrigem!, pOrigem!);
        }
        return movidas;
    }

    /// <summary>
    /// Os itens manuais da origem passam para o arquivo do destino, com ids
    /// depois dos dele, e o arquivo da origem some.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Também é o que o renomear usa quando o nome novo já tem arquivo — o que
    /// sobrou de um projeto apagado com esse nome (<see cref="RenomeacaoDeProjetos"/>).
    /// </para>
    /// <para>
    /// <b>Três cuidados, porque o fim apaga a origem:</b> o mesmo arquivo dos
    /// dois lados ("Pónte" e "ponte" dão o mesmo caminho, e no Windows a caixa da
    /// pasta também não conta) volta sem tocar em nada — senão seria lido duas
    /// vezes, gravado e apagado, com todos os itens manuais. A <see cref="Juntar"/>
    /// já recusa o mesmo projeto antes; a guarda é para quem chama direto; a origem que não se consegue ler vai para o lado, como
    /// <c>&lt;nome&gt;.nao-lido-&lt;data&gt;.json</c>, em vez de virar "vazio" e
    /// ser apagada; e o item que o destino já tem não entra de novo, para que
    /// repetir depois de uma falha no apagar não duplique a lista.
    /// </para>
    /// </remarks>
    internal static void SomarArquivoDoProjeto(string raiz, (string Cliente, string Projeto) de,
                                               (string Cliente, string Projeto) para)
    {
        string arquivoDaOrigem = ArquivoDoProjeto.Caminho(raiz, de.Cliente, de.Projeto);
        string arquivoDoDestino = ArquivoDoProjeto.Caminho(raiz, para.Cliente, para.Projeto);
        if (string.Equals(Path.GetFullPath(arquivoDaOrigem), Path.GetFullPath(arquivoDoDestino),
                          StringComparison.OrdinalIgnoreCase))
            return;
        // Sem a pasta _projetos, File.Delete lança — e a junção pararia no meio,
        // com as reuniões já movidas e o cadastro por limpar.
        if (!File.Exists(arquivoDaOrigem)) return;
        if (!ArquivoDoProjeto.TentarLer(arquivoDaOrigem, out var origem) || origem is null)
        {
            string ao = Path.ChangeExtension(arquivoDaOrigem, null)
                + $".nao-lido-{DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture)}.json";
            File.Move(arquivoDaOrigem, ao);
            return;
        }

        // O que aconteceu fora de reunião: os itens manuais da origem ganham ids
        // depois dos do destino, e os acontecimentos deles acompanham.
        if (origem.Itens.Count > 0 || origem.Acontecimentos.Count > 0)
        {
            var destino = ArquivoDoProjeto.Ler(raiz, para.Cliente, para.Projeto);
            int maior = destino.Itens.Select(i => Numero(i.Id)).DefaultIfEmpty(0).Max();
            var novoId = new Dictionary<string, string>();
            foreach (var i in origem.Itens)
            {
                var igual = destino.Itens.FirstOrDefault(d => d.Texto == i.Texto && d.CriadoEm == i.CriadoEm && d.Tipo == i.Tipo);
                if (igual is not null) { novoId[i.Id] = igual.Id; continue; }
                novoId[i.Id] = "m" + (++maior);
                i.Id = novoId[i.Id];
                destino.Itens.Add(i);
            }
            foreach (var a in origem.Acontecimentos)
            {
                if (a.Reuniao.Length == 0 && novoId.TryGetValue(a.Item, out var id)) a.Item = id;
                if (destino.Acontecimentos.Any(d => d.Em == a.Em && d.Reuniao == a.Reuniao && d.Item == a.Item
                                                    && d.Tipo == a.Tipo && d.Texto == a.Texto))
                    continue;
                destino.Acontecimentos.Add(a);
            }
            destino.Salvar(raiz);
        }
        File.Delete(arquivoDaOrigem);
    }

    /// <summary>"Sherlock, B2B" + "Sherlock, Kenan" = "Sherlock, B2B, Kenan".</summary>
    public static string? SomarVocabulario(string? destino, string? origem)
    {
        var termos = new List<string>();
        foreach (string t in (destino ?? "").Split(',').Concat((origem ?? "").Split(',')).Select(x => x.Trim()))
            if (t.Length > 0 && !termos.Contains(t, StringComparer.OrdinalIgnoreCase)) termos.Add(t);
        return termos.Count > 0 ? string.Join(", ", termos) : destino;
    }

    /// <summary>O cliente e o projeto como estão escritos no cadastro, sem olhar caixa nem acento.</summary>
    private static (string? Cliente, string? Projeto) NoCadastro(Projetos cadastro, (string Cliente, string Projeto) alvo)
    {
        string? cliente = cadastro.ListarClientes()
            .FirstOrDefault(c => ArquivoDoProjeto.Chave(c) == ArquivoDoProjeto.Chave(alvo.Cliente));
        if (cliente is null) return (null, null);
        string? projeto = cadastro.ListarProjetos(cliente)
            .FirstOrDefault(p => ArquivoDoProjeto.Chave(p) == ArquivoDoProjeto.Chave(alvo.Projeto));
        return projeto is null ? (null, null) : (cliente, projeto);
    }

    private static string Chave(string cliente, string projeto) =>
        ArquivoDoProjeto.Chave(cliente) + "--" + ArquivoDoProjeto.Chave(projeto);

    private static int Numero(string id) => id.StartsWith('m') && int.TryParse(id.AsSpan(1), out int n) ? n : 0;
}
