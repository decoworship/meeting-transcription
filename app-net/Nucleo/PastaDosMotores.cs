namespace MeetingApp.Nucleo;

/// <summary>
/// Onde moram os motores e os modelos — uma resposta só, por sistema.
/// </summary>
/// <remarks>
/// <para>
/// No Windows é <c>motores/</c> ao lado do executável, como sempre foi. No Mac o
/// executável mora dentro do <c>PulseMeet.app</c>, e escrever lá dentro invalida
/// a assinatura do pacote — e trocar o app por uma versão nova apagaria os
/// gigabytes de modelo que a pessoa baixou. Por isso, no Mac, a pasta é
/// <c>~/Library/Application Support/PulseMeet/motores</c>.
/// </para>
/// </remarks>
public static class PastaDosMotores
{
    public static string Raiz =>
        Environment.GetEnvironmentVariable("PULSEMEET_MOTORES") is { Length: > 0 } fora
            ? fora
            : OperatingSystem.IsMacOS()
                ? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    "Library", "Application Support", "PulseMeet", "motores")
                : Path.Combine(AppContext.BaseDirectory, "motores");

    /// <summary>O Python embarcado: <c>python.exe</c> no Windows, <c>bin/python3</c> fora dele.</summary>
    public static string Python => OperatingSystem.IsWindows() || !EhUnix(Raiz)
        ? Path.Combine(Raiz, "python", "python.exe")
        : Path.Combine(Raiz, "python", "bin", "python3");

    /// <summary>O nome do servidor do llama.cpp neste sistema.</summary>
    public static string LlamaServer =>
        OperatingSystem.IsMacOS() ? "llama-server" : "llama-server.exe";

    // A suíte roda em Linux e confere os caminhos do Windows; só vale o arranjo
    // do Unix quando ele está mesmo em disco, ou no Mac.
    private static bool EhUnix(string raiz) =>
        OperatingSystem.IsMacOS() || File.Exists(Path.Combine(raiz, "python", "bin", "python3"));
}
