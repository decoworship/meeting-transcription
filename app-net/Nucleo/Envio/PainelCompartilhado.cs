using System.Globalization;
using System.IO.Compression;
using System.Text;
using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Projeto;

namespace MeetingApp.Nucleo.Envio;

/// <summary>
/// As pendências de um projeto num arquivo que outras pessoas leem sem o
/// PulseMeet: uma página HTML e uma planilha, numa pasta que já sincroniza.
/// </summary>
/// <remarks>
/// <para>
/// É o degrau 1 do compartilhamento (§5.1 de
/// <c>docs/superpowers/specs/2026-11-11-envio-e-compartilhamento-design.md</c>):
/// nenhuma permissão nova e nenhum servidor. <b>Uma via só</b> — o app escreve,
/// os outros leem, e o arquivo diz no topo que o que se mudar nele se perde.
/// </para>
/// <para>
/// <b>O que vai para fora é a vista, e só ela</b>: as abertas por lado, as
/// concluídas recentes e as decisões vigentes. Nada de história, de nota
/// interna nem de fala citada, e nada de ata em rascunho — o registro já não
/// as vê. Todo texto é escapado: ele veio de um modelo e de uma pessoa.
/// </para>
/// </remarks>
public static class PainelCompartilhado
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>A página inteira, com o estilo dentro dela e nada de fora.</summary>
    public static string Html(RegistroDoProjeto r, string cliente, string projeto, NomesDosLados nomes,
                              DateTimeOffset agora)
    {
        var hoje = DateOnly.FromDateTime(agora.DateTime);
        string titulo = $"Pendências — {cliente} › {projeto}";
        var sb = new StringBuilder();
        sb.Append("<!doctype html>\n<html lang=\"pt-BR\">\n<head>\n<meta charset=\"utf-8\">\n")
          .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n")
          .Append("<title>").Append(E(titulo)).Append("</title>\n<style>").Append(Estilo).Append("</style>\n</head>\n<body>\n")
          .Append("<h1>").Append(E(titulo)).Append("</h1>\n")
          .Append("<p class=\"aviso\">").Append(E(LinhaDoTopo(agora)))
          .Append(" Este arquivo é reescrito a cada atualização: o que for mudado aqui se perde.</p>\n");

        if (Cobertura(r) is { } cobertura)
            sb.Append("<p class=\"aviso\">").Append(E(cobertura)).Append("</p>\n");

        foreach (var (lado, nome) in Lados(r, nomes))
        {
            var abertas = Abertas(r, lado).ToList();
            if (abertas.Count == 0) continue;
            sb.Append("<h2>Pendentes — ").Append(E(nome)).Append("</h2>\n<table>\n<thead><tr>")
              .Append("<th>O que</th><th>Responsável</th><th>Prazo</th><th>Situação</th><th>Desde</th>")
              .Append("</tr></thead>\n<tbody>\n");
            foreach (var i in abertas)
                sb.Append("<tr><td>").Append(E(i.Texto)).Append("</td><td>").Append(E(i.Responsavel))
                  .Append("</td><td>").Append(E(Prazo(i))).Append("</td><td>").Append(E(Situacao(i, hoje)))
                  .Append("</td><td>").Append(i.NasceuEm.ToString("dd'/'MM", Br)).Append("</td></tr>\n");
            sb.Append("</tbody>\n</table>\n");
        }

        var concluidas = r.Itens.Where(i => i.Tipo == ItemDoProjeto.Pendencia && i.Estado == "concluida"
                                            && i.FechouEm is { } f && DateOnly.FromDateTime(f) >= hoje.AddDays(-30))
                                .OrderByDescending(i => i.FechouEm).ToList();
        if (concluidas.Count > 0)
        {
            sb.Append("<h2>Concluídas nos últimos 30 dias</h2>\n<table>\n<thead><tr><th>O que</th><th>Quando</th></tr></thead>\n<tbody>\n");
            foreach (var i in concluidas)
                sb.Append("<tr><td>").Append(E(i.Texto)).Append("</td><td>")
                  .Append(i.FechouEm!.Value.ToString("dd'/'MM", Br)).Append("</td></tr>\n");
            sb.Append("</tbody>\n</table>\n");
        }

        var decisoes = r.Itens.Where(i => i.Tipo == ItemDoProjeto.Decisao && i.Estado == "vigente").ToList();
        if (decisoes.Count > 0)
        {
            sb.Append("<h2>Decisões vigentes</h2>\n<table>\n<thead><tr><th>Tema</th><th>Decisão</th><th>Desde</th></tr></thead>\n<tbody>\n");
            foreach (var i in decisoes)
                sb.Append("<tr><td>").Append(E(i.Tema)).Append("</td><td>").Append(E(i.Texto)).Append("</td><td>")
                  .Append(i.NasceuEm.ToString("dd'/'MM'/'yyyy", Br)).Append("</td></tr>\n");
            sb.Append("</tbody>\n</table>\n");
        }

        sb.Append("</body>\n</html>\n");
        return sb.ToString();
    }

    /// <summary>
    /// <c>"Pendências - &lt;cliente&gt; - &lt;projeto&gt;"</c>, sem o que o
    /// Windows recusa num nome de arquivo.
    /// </summary>
    /// <remarks>
    /// A lista é escrita aqui, e não <c>Path.GetInvalidFileNameChars()</c>: a
    /// suíte roda em Linux, onde só a barra é inválida, e o arquivo vai para o
    /// Windows.
    /// </remarks>
    public static string NomeBase(string cliente, string projeto)
    {
        static string Limpo(string s) =>
            new([.. s.Trim().Select(c => char.IsControl(c) || "\\/:*?\"<>|".Contains(c) ? '-' : c)]);
        return $"Pendências - {Limpo(cliente)} - {Limpo(projeto)}";
    }

    /// <summary>
    /// Lê o registro do projeto e escreve o HTML e a planilha em
    /// <paramref name="destino"/>, cada um por um <c>.tmp</c> e troca.
    /// Devolve se escreveu os dois.
    /// </summary>
    /// <remarks>
    /// <b>Nunca lança.</b> Ele roda depois de uma ação da pessoa — concluir uma
    /// conferência, fechar uma pendência —, e ela já terminou bem; a pasta que
    /// sumiu (um OneDrive desconectado) ou a planilha aberta no Excel deixam o
    /// painel para a próxima atualização. A pasta que não existe não é criada:
    /// criá-la num disco local daria a impressão de compartilhar o que não
    /// sincroniza.
    /// </remarks>
    public static bool Atualizar(string raiz, string cliente, string projeto, string? destino,
                                 NomesDosLados nomes, DateTimeOffset agora)
    {
        if (destino is not { Length: > 0 } || cliente.Trim().Length == 0 || projeto.Trim().Length == 0)
            return false;
        var temporarios = new List<string>();
        try
        {
            if (!Directory.Exists(destino)) return false;
            var registro = LeitorDoProjeto.Ler(raiz, cliente, projeto);
            string baseDoNome = Path.Combine(destino, NomeBase(cliente, projeto));

            string html = baseDoNome + ".html", xlsx = baseDoNome + ".xlsx";
            temporarios.AddRange([html + ".tmp", xlsx + ".tmp"]);
            File.WriteAllText(html + ".tmp", Html(registro, cliente, projeto, nomes, agora), new UTF8Encoding(false));
            Xlsx(registro, nomes, agora, xlsx + ".tmp");
            File.Move(html + ".tmp", html, overwrite: true);
            File.Move(xlsx + ".tmp", xlsx, overwrite: true);
            return true;
        }
        catch (Exception)
        {
            foreach (string t in temporarios)
                try { File.Delete(t); } catch (Exception) { /* fica para a próxima */ }
            return false;
        }
    }

    /// <summary>
    /// As pendências abertas numa planilha: uma linha por pendência, o cliente
    /// primeiro, para quem quer filtrar e ordenar.
    /// </summary>
    /// <remarks>
    /// Um <c>.xlsx</c> mínimo escrito à mão, como o <c>.docx</c> de
    /// <see cref="Exportacao"/>: tudo texto embutido (<c>inlineStr</c>), sem
    /// estilo nem fórmula — nada que uma célula vinda de fora pudesse ativar.
    /// </remarks>
    public static void Xlsx(RegistroDoProjeto r, NomesDosLados nomes, DateTimeOffset agora, string destino)
    {
        var hoje = DateOnly.FromDateTime(agora.DateTime);
        string topo = LinhaDoTopo(agora) + " Este arquivo é reescrito a cada atualização.";
        if (Cobertura(r) is { } cobertura) topo += " " + cobertura;

        var linhas = new List<string[]>
        {
            new[] { topo },
            new[] { "Lado", "O que", "Responsável", "Prazo", "Data do prazo", "Situação", "Desde", "Cobrada em" },
        };
        foreach (var (lado, nome) in Lados(r, nomes))
            foreach (var i in Abertas(r, lado))
                linhas.Add([nome, i.Texto, i.Responsavel, i.Prazo,
                            i.PrazoEm?.ToString("dd'/'MM'/'yyyy", Br) ?? "", Situacao(i, hoje),
                            i.NasceuEm.ToString("dd'/'MM'/'yyyy", Br), i.Mencoes.ToString(CultureInfo.InvariantCulture)]);

        var folha = new StringBuilder();
        folha.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
             .Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>");
        for (int l = 0; l < linhas.Count; l++)
        {
            folha.Append("<row r=\"").Append(l + 1).Append("\">");
            for (int c = 0; c < linhas[l].Length; c++)
                // Célula vazia sai como texto vazio: as colunas não escorregam.
                folha.Append("<c r=\"").Append((char)('A' + c)).Append(l + 1).Append("\" t=\"inlineStr\"><is><t xml:space=\"preserve\">")
                     .Append(Xml(linhas[l][c])).Append("</t></is></c>");
            folha.Append("</row>");
        }
        folha.Append("</sheetData></worksheet>");

        using var zip = new ZipArchive(File.Create(destino), ZipArchiveMode.Create);
        Escrever(zip, "[Content_Types].xml", TiposDaPlanilha);
        Escrever(zip, "_rels/.rels", RelacoesDoPacote);
        Escrever(zip, "xl/workbook.xml", LivroDaPlanilha);
        Escrever(zip, "xl/_rels/workbook.xml.rels", RelacoesDoLivro);
        Escrever(zip, "xl/worksheets/sheet1.xml", folha.ToString());
    }

    /// <summary>
    /// Escapa para XML e tira o caractere de controle que o XML 1.0 não aceita
    /// — um só deixaria a planilha inteira sem abrir.
    /// </summary>
    private static string Xml(string texto)
    {
        var sb = new StringBuilder(texto.Length);
        foreach (char ch in texto)
            if (ch is '\t' or '\n' or '\r' || ch >= ' ') sb.Append(ch);
        return E(sb.ToString());
    }

    private static void Escrever(ZipArchive zip, string nome, string conteudo)
    {
        using var fluxo = new StreamWriter(zip.CreateEntry(nome).Open(), new UTF8Encoding(false));
        fluxo.Write(conteudo);
    }

    private const string TiposDaPlanilha =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
        + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
        + "<Default Extension=\"xml\" ContentType=\"application/xml\"/>"
        + "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>"
        + "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>"
        + "</Types>";

    private const string RelacoesDoPacote =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
        + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>"
        + "</Relationships>";

    private const string LivroDaPlanilha =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">"
        + "<sheets><sheet name=\"Pendências\" sheetId=\"1\" r:id=\"rId1\"/></sheets>"
        + "</workbook>";

    private const string RelacoesDoLivro =
        "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
        + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
        + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>"
        + "</Relationships>";

    // ------------------------------------------------------------------ partes comuns

    internal static string LinhaDoTopo(DateTimeOffset agora) =>
        $"Atualizado em {agora.ToString("dd'/'MM'/'yyyy", Br)} às {agora.ToString("HH':'mm", Br)} pelo PulseMeet.";

    /// <summary>
    /// A reunião não conferida depois da última conferida: o painel não a vê, e
    /// quem lê precisa saber até onde ele vai. As mesmas frases do briefing.
    /// </summary>
    /// <remarks>
    /// Sem nenhuma ata conferida, diz isso: o painel vazio e calado seria lido
    /// por quem tem o link como "não há pendências".
    /// </remarks>
    internal static string? Cobertura(RegistroDoProjeto r) =>
        r.VaiAte is not { } ate ? "Este projeto ainda não tem ata conferida."
        : r.NaoConferidas.FirstOrDefault(a => a.Quando > ate) is { } falta
            ? $"A reunião de {falta.Quando.ToString("dd'/'MM", Br)} ainda não foi conferida; este painel vai até {ate.ToString("dd'/'MM", Br)}."
            : null;

    /// <summary>
    /// Os lados na ordem do painel: o cliente primeiro, depois o nosso, e por
    /// último o que não tem lado — que a conferência não deixa sair de ata,
    /// mas um item acrescentado na página do projeto pode ter.
    /// </summary>
    internal static IEnumerable<(string Lado, string Nome)> Lados(RegistroDoProjeto r, NomesDosLados nomes)
    {
        yield return ("cliente", nomes.Cliente is { Length: > 0 } c ? c : "Cliente");
        yield return ("nosso", nomes.Casa is { Length: > 0 } n ? n : "Nosso lado");
        yield return ("", "sem lado definido");
    }

    internal static IEnumerable<ItemDoProjeto> Abertas(RegistroDoProjeto r, string lado) =>
        lado.Length > 0
            ? r.Abertas(lado)
            : r.Itens.Where(i => i.Tipo == ItemDoProjeto.Pendencia && i.Estado == "aberta"
                                 && i.Lado is not ("cliente" or "nosso"));

    internal static string Prazo(ItemDoProjeto i) =>
        i.Prazo.Trim().Length > 0 ? i.Prazo.Trim()
        : i.PrazoEm is { } d ? d.ToString("dd'/'MM'/'yyyy", Br) : "";

    internal static string Situacao(ItemDoProjeto i, DateOnly hoje)
    {
        if (i.PrazoEm is not { } prazo) return "sem data";
        int dias = hoje.DayNumber - prazo.DayNumber;
        return dias <= 0 ? "em dia" : dias == 1 ? "vencida há 1 dia" : $"vencida há {dias} dias";
    }

    /// <summary>
    /// <c>&amp;</c>, <c>&lt;</c>, <c>&gt;</c>, <c>"</c> e <c>'</c>, e só eles: o
    /// <c>WebUtility.HtmlEncode</c> também troca cada acento por entidade, e o
    /// arquivo, que é UTF-8, ficaria ilegível para quem o abrir como texto.
    /// </summary>
    internal static string E(string? texto) => (texto ?? "")
        .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
        .Replace("\"", "&quot;").Replace("'", "&#39;");

    // Cores fixas e claras: é um arquivo para qualquer navegador, e não a tela do app.
    private const string Estilo = """

body { font-family: "Segoe UI", system-ui, sans-serif; color: #1f2328; background: #ffffff; margin: 24px auto; max-width: 960px; padding: 0 16px; line-height: 1.45; }
h1 { font-size: 1.5rem; margin: 0 0 8px; }
h2 { font-size: 1.1rem; margin: 28px 0 8px; }
.aviso { color: #59636e; font-size: .9rem; margin: 4px 0; }
table { border-collapse: collapse; width: 100%; font-size: .95rem; }
th, td { text-align: left; vertical-align: top; padding: 6px 8px; border-bottom: 1px solid #d1d9e0; }
th { background: #f6f8fa; font-weight: 600; }
@media print { body { margin: 0; max-width: none; } table, tr { page-break-inside: avoid; } }

""";
}
