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
/// <b>A ordem é a segurança.</b> Primeiro o que pode recusar — o nome em uso,
/// o alvo que sumiu —, e o cadastro, que é a última palavra sobre isso; só
/// depois de ele aceitar é que o disco muda. Recusado, nenhum arquivo foi
/// tocado.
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
    /// <returns>Quantas reuniões foram junto para o nome novo.</returns>
    /// <exception cref="InvalidOperationException">O nome está em uso, ou o projeto não existe mais. Nada mudou.</exception>
    public static int RenomearProjeto(string raiz, Projetos cadastro, string cliente, string de, string para)
    {
        para = para?.Trim() ?? "";
        var projetos = cadastro.ListarProjetos(cliente);
        if (!projetos.Contains(de))
            throw new InvalidOperationException("não deu para renomear: o projeto não existe mais");
        RecusarXara(projetos, de, para, "projeto");
        if (!cadastro.RenomearProjeto(cliente, de, para))
            throw new InvalidOperationException("não deu para renomear: já existe um projeto com esse nome, ou o projeto não existe mais");

        var reunioes = ReunioesOnde(raiz, v => Chave(v.Cliente) == Chave(cliente) && Chave(v.Projeto) == Chave(de));
        LevarArquivos(raiz, (cliente, de), (cliente, para));
        foreach (var (pasta, v) in reunioes)
            new DadosDaReuniao { Cliente = cliente, Projeto = para, Tipo = v.Tipo }.Salvar(pasta);
        return reunioes.Count;
    }

    /// <returns>Quantas reuniões foram junto para o nome novo.</returns>
    /// <exception cref="InvalidOperationException">O nome está em uso, ou o cliente não existe mais. Nada mudou.</exception>
    public static int RenomearCliente(string raiz, Projetos cadastro, string de, string para)
    {
        para = para?.Trim() ?? "";
        var clientes = cadastro.ListarClientes();
        if (!clientes.Contains(de))
            throw new InvalidOperationException("não deu para renomear: o cliente não existe mais");
        RecusarXara(clientes, de, para, "cliente");
        // Lidos antes de o cadastro mudar de nome: depois, "de" não lista mais nada.
        var doCadastro = cadastro.ListarProjetos(de);
        if (!cadastro.RenomearCliente(de, para))
            throw new InvalidOperationException("não deu para renomear: já existe um cliente com esse nome, ou o cliente não existe mais");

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
    }

    /// <summary>
    /// Recusa o nome que só difere de outro em caixa, acento ou pontuação.
    /// </summary>
    /// <remarks>
    /// O cadastro aceitaria ("Kenan" e "kênan" são chaves diferentes no JSON),
    /// mas os dois dividiriam o arquivo em <c>_projetos/</c> e as reuniões: seria
    /// uma junção escondida atrás de um renomear. Trocar a caixa ou o acento do
    /// <b>próprio</b> nome passa — é o mesmo projeto, escrito de outro jeito.
    /// A caixa conta aqui, embora a chave a preserve, porque no Windows os
    /// arquivos "Kenan.json" e "kenan.json" são um só.
    /// </remarks>
    private static void RecusarXara(IEnumerable<string> nomes, string de, string para, string oQue)
    {
        string? xara = nomes.FirstOrDefault(n => n != de
            && string.Equals(ArquivoDoProjeto.Chave(n), ArquivoDoProjeto.Chave(para), StringComparison.OrdinalIgnoreCase));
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
            if (!MesmoArquivo(velho, novo) && File.Exists(novo))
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
    private static void Mover(string velho, string novo)
    {
        if (Path.GetFullPath(velho) == Path.GetFullPath(novo)) return;     // só o acento mudou
        if (!MesmoArquivo(velho, novo))
        {
            File.Move(velho, novo, overwrite: true);
            return;
        }
        // Só a caixa mudou: no Windows é o mesmo arquivo, e mover direto para o
        // nome que "já existe" depende do sistema aceitar. Por um nome de passagem
        // funciona nos dois — e se o segundo passo falhar, o arquivo volta.
        string passagem = velho + ".renomeando";
        File.Move(velho, passagem, overwrite: true);
        try { File.Move(passagem, novo); }
        catch (Exception) { File.Move(passagem, velho); throw; }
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

    /// <summary>Os dois caminhos são o mesmo arquivo no Windows, que não vê caixa.</summary>
    private static bool MesmoArquivo(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    private static string Chave(string? nome) => ArquivoDoProjeto.Chave(nome ?? "");
}
