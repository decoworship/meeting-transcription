namespace MeetingApp.Nucleo.Atas;

/// <summary>
/// Os arquivos que saem do <c>conferencia.json</c>: <c>ata.md</c>,
/// <c>ata.json</c> e <c>ata.observacoes.md</c>.
/// </summary>
/// <remarks>
/// <para>
/// Derivados a cada mudança, para que o Copiar, o Exportar, o <c>ler_ata</c> do
/// MCP e a lista de reuniões continuem funcionando sem saber da conferência.
/// </para>
/// <para>
/// <b>A data do <c>ata.md</c>.</b> O aviso de "ata desatualizada" compara a data
/// dele com a da transcrição. Nenhuma ação da conferência faz a ata ter visto
/// uma correção da transcrição, então nenhuma muda essa data — a mesma regra que
/// o <c>Pendencias.MarcarNoArquivo</c> segue. Só gerar de novo e usar uma
/// proposta escrevem data nova.
/// </para>
/// </remarks>
public static class ArquivosDaAta
{
    public static void Derivar(string pasta, Conferencia c, NomesDosLados nomes, bool manterData)
    {
        var ata = c.ParaAta(nomes);
        string md = Path.Combine(pasta, "ata.md");
        DateTime? data = manterData && File.Exists(md) ? File.GetLastWriteTimeUtc(md) : null;

        string tmp = md + ".tmp";
        File.WriteAllText(tmp, AtaDeFormalizacao.Markdown(ata));
        File.Move(tmp, md, overwrite: true);
        if (data is { } d) File.SetLastWriteTimeUtc(md, d);

        File.WriteAllText(Path.Combine(pasta, "ata.json"), ata.ParaJson());

        // A ata vai por e-mail ao cliente: a conferência fica fora dela, sempre.
        string obs = Path.Combine(pasta, GeracaoDeAta.ArquivoDeObservacoes);
        if (AtaDeFormalizacao.Observacoes(ata) is { } texto)
            File.WriteAllText(obs, texto);
        else if (File.Exists(obs))
            File.Delete(obs);
    }

    /// <summary>
    /// Guarda a ata e a conferência de antes de gerar de novo: <c>ata.md</c> é
    /// copiado para <c>ata.anterior.md</c>, e <c>conferencia.json</c> é movido
    /// para <c>conferencia.anterior.json</c>.
    /// </summary>
    public static void Arquivar(string pasta)
    {
        string md = Path.Combine(pasta, "ata.md");
        if (File.Exists(md))
            File.Copy(md, Path.Combine(pasta, GeracaoDeAta.ArquivoAnterior), overwrite: true);
        ArquivarConferencia(pasta);
    }

    /// <summary>Só a conferência, para o caminho comum, que guarda o <c>ata.md</c> por conta própria.</summary>
    public static void ArquivarConferencia(string pasta)
    {
        string conf = Path.Combine(pasta, Conferencia.NomeDoArquivo);
        if (File.Exists(conf))
            File.Move(conf, Path.Combine(pasta, Conferencia.ArquivoAnterior), overwrite: true);
    }
}
