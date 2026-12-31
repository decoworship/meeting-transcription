using System.Diagnostics;

namespace MeetingApp.App.Nativo;

/// <summary>
/// O pouco que a ponte pede ao sistema, num lugar só.
/// </summary>
/// <remarks>
/// O <c>Ponte.cs</c> compila também no Mac (<c>AppMac/</c>), que tem a própria
/// versão desta classe, com os mesmos nomes.
/// </remarks>
internal static class Plataforma
{
    /// <summary>Abre o Explorer com o arquivo selecionado.</summary>
    public static void MostrarArquivo(string caminho) => Explorer($"/select,\"{caminho}\"");

    public static void AbrirPasta(string pasta) => Explorer($"\"{pasta}\"");

    private static void Explorer(string argumentos) =>
        Process.Start(new ProcessStartInfo("explorer.exe", argumentos) { UseShellExecute = true });

    /// <summary>O que dá para gravar em vídeo.</summary>
    // As janelas de reunião primeiro: são a escolha de quem grava reunião, e os
    // monitores são o caminho para todo o resto.
    public static List<DispositivoResumo> Telas() =>
    [
        new DispositivoResumo
        {
            Id = MeetingRecorder.Core.FonteAutomatica.Fonte,
            Nome = "Automático: a reunião que estiver aberta",
        },
        new DispositivoResumo
        {
            Id = MeetingRecorder.Core.JanelaDaReuniao.Fonte,
            Nome = "A janela da reunião (Meet, Teams ou Zoom no navegador)",
        },
        new DispositivoResumo
        {
            Id = MeetingRecorder.Core.ReuniaoDoZoom.Fonte,
            Nome = "A janela da reunião (Zoom)",
        },
        .. Nativo.Monitores.Listar().Select((m, i) => new DispositivoResumo
        {
            Id = m.Id, Nome = Nativo.Monitores.Nome(m, i), Padrao = m.Principal,
        }),
    ];

    /// <summary>Confere que dá para escrever, antes de aceitar a pasta.</summary>
    /// <remarks>
    /// Também usada pela tela do Gravador: a mesma pasta pode ser escolhida dos
    /// dois lados, e um dos dois aceitando o que o outro recusa seria pior que
    /// não conferir em nenhum.
    /// </remarks>
    public static bool PodeEscrever(string pasta, out string? erro)
    {
        try
        {
            Directory.CreateDirectory(pasta);
            string teste = Path.Combine(pasta, ".gravador-teste");
            File.WriteAllText(teste, "ok");
            File.Delete(teste);
            erro = null;
            return true;
        }
        catch (Exception e)
        {
            erro = e.Message;
            return false;
        }
    }
}
