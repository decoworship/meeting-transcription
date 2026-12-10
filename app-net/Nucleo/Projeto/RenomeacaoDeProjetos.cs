using System.Text.Json;
using System.Text.Json.Nodes;

namespace MeetingApp.Nucleo.Projeto;

/// <summary>
/// Renomeia um cliente ou um projeto e leva junto o que guarda o vínculo pelo
/// nome: o <c>reuniao.json</c> de cada reunião, o arquivo do projeto em
/// <c>_projetos/</c> e a proposta do Claude ao lado dele.
/// </summary>
/// <remarks>
/// <para>
/// <b>Por que existe</b> (UI-10, dono, 10/12/2026: "renomear deveria religar as
/// reuniões"). O cadastro sozinho levava o vocabulário e as preferências, e as
/// reuniões ficavam no nome antigo: sumiam das contagens do projeto novo, do
/// "Ver as reuniões deste projeto", e a correção da legenda deixava de achar
/// vocabulário para elas.
/// </para>
/// <para>
/// <b>A ordem é a segurança.</b> Primeiro tudo o que o cadastro recusaria — o
/// nome vazio ou igual, o nome em uso, o alvo que sumiu —, sem tocar em nada;
/// depois o disco; e o cadastro por último. Assim um arquivo preso no meio do
/// disco deixa o cadastro com o nome antigo, e a mesma renomeação, repetida,
/// termina o serviço. Com o cadastro primeiro, o nome antigo já não existia na
/// segunda tentativa, e as reuniões que faltaram ficavam num projeto sem
/// caminho de volta (revisão, 10/12/2026).
/// </para>
/// <para>
/// <b>O que não muda:</b> a transcrição e a ata. A transcrição guarda o
/// cliente e o projeto de quando rodou, mas ela só é lida quando a reunião não
/// tem <c>reuniao.json</c> — e religar escreve um, que passa à frente
/// (<see cref="DadosDaReuniao.Ler"/>). A ata é texto para fora, e o nome que
/// ela cita é o de quando foi escrita.
/// </para>
/// <para>
/// A reunião é do projeto pela mesma comparação da junção
/// (<see cref="JuncaoDeProjetos"/>): <see cref="ArquivoDoProjeto.Chave"/>, que
/// não vê acento nem pontuação.
/// </para>
/// </remarks>
public static class RenomeacaoDeProjetos
{
    /// <summary>O que a tela mostra quando um arquivo não deixou terminar.</summary>
    public const string ArquivoEmUso =
        "Algumas reuniões não puderam ser religadas (um arquivo estava em uso). Tente renomear de novo.";

    /// <returns>Quantas reuniões foram junto para o nome novo.</returns>
    /// <exception cref="InvalidOperationException">
    /// O nome está em uso, ou o projeto não existe mais — e nada mudou. Ou um
    /// arquivo estava em uso (<see cref="ArquivoEmUso"/>): o cadastro ainda tem o
    /// nome antigo, e renomear de novo termina o que faltou.
    /// </exception>
    public static int RenomearProjeto(string raiz, Projetos cadastro, string cliente, string de, string para)
    {
        para = para?.Trim() ?? "";
        var projetos = cadastro.ListarProjetos(cliente);
        if (!projetos.Contains(de))
            throw new InvalidOperationException("não deu para renomear: o projeto não existe mais");
        RecusarNome(projetos, de, para, "projeto");

        int movidas = NoDisco(() =>
        {
            var reunioes = ReunioesOnde(raiz, v => Chave(v.Cliente) == Chave(cliente) && Chave(v.Projeto) == Chave(de));
            LevarArquivos(raiz, (cliente, de), (cliente, para));
            foreach (var (pasta, v) in reunioes)
                new DadosDaReuniao { Cliente = cliente, Projeto = para, Tipo = v.Tipo }.Salvar(pasta);
            return reunioes.Count;
        });
        // Por último: enquanto o cadastro tiver o nome antigo, renomear de novo
        // é possível, e é o que conserta um disco que parou no meio.
        if (!cadastro.RenomearProjeto(cliente, de, para))
            throw new InvalidOperationException("não deu para renomear: já existe um projeto com esse nome, ou o projeto não existe mais");
        return movidas;
    }

    /// <returns>Quantas reuniões foram junto para o nome novo.</returns>
    /// <exception cref="InvalidOperationException">Como em <see cref="RenomearProjeto"/>.</exception>
    public static int RenomearCliente(string raiz, Projetos cadastro, string de, string para)
    {
        para = para?.Trim() ?? "";
        var clientes = cadastro.ListarClientes();
        if (!clientes.Contains(de))
            throw new InvalidOperationException("não deu para renomear: o cliente não existe mais");
        RecusarNome(clientes, de, para, "cliente");
        var doCadastro = cadastro.ListarProjetos(de);

        int movidas = NoDisco(() =>
        {
            var reunioes = ReunioesOnde(raiz, v => Chave(v.Cliente) == Chave(de));
            // Os arquivos de cada projeto do cliente — os do cadastro e os que só
            // existem nas reuniões (o projeto que saiu do cadastro continua tendo
            // reunião, e o arquivo dele iria ficar órfão no nome antigo).
            var vistos = new HashSet<string>();
            foreach (string projeto in doCadastro.Concat(reunioes.Select(r => r.Vinculo.Projeto ?? "")))
                if (vistos.Add(Chave(projeto)))
                    LevarArquivos(raiz, (de, projeto), (para, projeto));
            foreach (var (pasta, v) in reunioes)
                new DadosDaReuniao { Cliente = para, Projeto = v.Projeto, Tipo = v.Tipo }.Salvar(pasta);
            return reunioes.Count;
        });
        if (!cadastro.RenomearCliente(de, para))
            throw new InvalidOperationException("não deu para renomear: já existe um cliente com esse nome, ou o cliente não existe mais");
        return movidas;
    }

    /// <summary>
    /// A parte do disco, com o erro de arquivo dito em português.
    /// </summary>
    /// <remarks>
    /// Cada passo procura pelo nome antigo e pula o que já foi feito: o que
    /// mudou de nome não é mais achado, e o arquivo que já foi levado não está
    /// mais lá. Por isso repetir a mesma renomeação depois de um arquivo preso
    /// (o OneDrive sincronizando, o app aberto em outra tela) termina o serviço
    /// em vez de duplicá-lo.
    /// </remarks>
    private static int NoDisco(Func<int> fazer)
    {
        try { return fazer(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(ArquivoEmUso, e);
        }
    }

    /// <summary>
    /// As recusas do cadastro, feitas antes de tudo — o cadastro só é escrito no
    /// fim, e uma recusa lá deixaria o disco já mexido.
    /// </summary>
    private static void RecusarNome(IEnumerable<string> nomes, string de, string para, string oQue)
    {
        if (para.Length == 0)
            throw new InvalidOperationException($"não deu para renomear: o {oQue} precisa de um nome");
        if (para == de)
            throw new InvalidOperationException("não deu para renomear: o nome novo é igual ao de agora");
        RecusarXara(nomes, de, para, oQue);
    }

    /// <summary>
    /// Recusa o nome que só difere de outro em caixa, acento ou pontuação.
    /// </summary>
    /// <remarks>
    /// O cadastro aceitaria ("Kenan" e "kênan" são chaves diferentes no JSON),
    /// mas os dois dividiriam o arquivo em <c>_projetos/</c> e as reuniões: seria
    /// uma junção escondida atrás de um renomear. Trocar a caixa ou o acento do
    /// <b>próprio</b> nome passa — é o mesmo projeto, escrito de outro jeito, e
    /// a chave (minúscula e sem acento) dá o mesmo arquivo.
    /// </remarks>
    private static void RecusarXara(IEnumerable<string> nomes, string de, string para, string oQue)
    {
        string? xara = nomes.FirstOrDefault(n => n != de
            && ArquivoDoProjeto.Chave(n) == ArquivoDoProjeto.Chave(para));
        if (xara is null) return;
        throw new InvalidOperationException(xara == para
            ? $"não deu para renomear: já existe um {oQue} com esse nome"
            : $"não deu para renomear: já existe o {oQue} \"{xara}\", que só difere desse nome em maiúsculas, acentos ou pontuação");
    }

    private static List<(string Pasta, DadosDaReuniao Vinculo)> ReunioesOnde(string raiz, Func<DadosDaReuniao, bool> doAlvo)
    {
        var achadas = new List<(string, DadosDaReuniao)>();
        if (!Directory.Exists(raiz)) return achadas;
        foreach (string pasta in Directory.EnumerateDirectories(raiz))
        {
            if (!File.Exists(Path.Combine(pasta, "meta.json"))) continue;
            var v = DadosDaReuniao.Ler(pasta);
            if (!v.Vazio && doAlvo(v)) achadas.Add((pasta, v));
        }
        return achadas;
    }

    /// <summary>O arquivo do projeto e a proposta do Claude, do par antigo para o novo.</summary>
    private static void LevarArquivos(string raiz, (string Cliente, string Projeto) de, (string Cliente, string Projeto) para)
    {
        string velho = ArquivoDoProjeto.Caminho(raiz, de.Cliente, de.Projeto);
        string novo = ArquivoDoProjeto.Caminho(raiz, para.Cliente, para.Projeto);
        if (File.Exists(velho))
        {
            // O nome novo já tem arquivo — sobra de um projeto apagado com esse
            // nome. Sobrescrevê-lo perderia o que a pessoa anotou nele; soma, como
            // a junção.
            if (velho != novo && File.Exists(novo))
                JuncaoDeProjetos.SomarArquivoDoProjeto(raiz, de, para);
            else
                Mover(velho, novo);
            TrocarNomes(novo, para);
        }

        velho = EstadoPropostoDoProjeto.Caminho(raiz, de.Cliente, de.Projeto);
        novo = EstadoPropostoDoProjeto.Caminho(raiz, para.Cliente, para.Projeto);
        if (File.Exists(velho))
        {
            // Uma proposta que sobrou com o nome novo era de um projeto que não
            // existe mais; a do projeto vivo passa por cima, como uma proposta
            // nova substitui a anterior (EstadoPropostoDoProjeto.Salvar).
            Mover(velho, novo);
            TrocarNomes(novo, para);
        }
    }

    /// <summary>
    /// Move os bytes como estão. Ler e regravar perderia um arquivo que esta
    /// versão não sabe ler — corrompido, ou de uma versão mais nova —, porque a
    /// leitura devolve um vazio no lugar.
    /// </summary>
    /// <remarks>
    /// O caminho sai da chave, que é minúscula e sem acento: trocar só a caixa ou
    /// o acento do nome dá o mesmo caminho, e não há o que mover — só o nome de
    /// dentro, que o <see cref="TrocarNomes"/> troca.
    /// </remarks>
    private static void Mover(string velho, string novo)
    {
        if (velho != novo) File.Move(velho, novo, overwrite: true);
    }

    /// <summary>
    /// Escreve o nome novo dentro do arquivo, sobre o JSON como está: as chaves
    /// que este código não modela ficam. Ilegível, fica como está — o caminho já
    /// diz de quem ele é.
    /// </summary>
    private static void TrocarNomes(string caminho, (string Cliente, string Projeto) para)
    {
        if (!File.Exists(caminho)) return;
        JsonObject? o;
        try { o = JsonNode.Parse(File.ReadAllText(caminho)) as JsonObject; }
        catch (JsonException) { return; }
        if (o is null) return;
        o["cliente"] = para.Cliente;
        o["projeto"] = para.Projeto;
        string tmp = caminho + ".tmp";
        File.WriteAllText(tmp, o.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        }));
        File.Move(tmp, caminho, overwrite: true);
    }

    private static string Chave(string? nome) => ArquivoDoProjeto.Chave(nome ?? "");
}
