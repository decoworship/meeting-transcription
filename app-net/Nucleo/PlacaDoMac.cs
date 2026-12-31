using System.Diagnostics;

namespace MeetingApp.Nucleo;

/// <summary>
/// O chip e a memória de um Mac, perguntados ao <c>sysctl</c>.
/// </summary>
/// <remarks>
/// Em Apple Silicon a GPU e a CPU dividem a mesma memória: não existe "VRAM".
/// O que limita um modelo é o quanto o Metal deixa a GPU prender, que em
/// máquinas de até 16 GB é cerca de dois terços do total — num M1 de 8 GB,
/// ~5,3 GB, e o sistema e a reunião disputam o mesmo espaço.
/// </remarks>
public static class PlacaDoMac
{
    /// <summary>"Apple M1 (Metal, 8 GB)", ou nulo fora de um Mac com Apple Silicon.</summary>
    public static string? Nome()
    {
        if (!OperatingSystem.IsMacOS()) return null;
        string chip = Sysctl("machdep.cpu.brand_string");
        return chip.StartsWith("Apple", StringComparison.Ordinal)
            ? $"{chip} (Metal, {MemoriaTotal() / (1L << 30)} GB)" : null;
    }

    /// <summary>Quanto a GPU pode usar, em bytes. Zero quando não se sabe.</summary>
    public static long MemoriaParaGpu() => ParaGpu(MemoriaTotal());

    internal static long ParaGpu(long total) => total / 3 * 2;

    private static long MemoriaTotal() =>
        long.TryParse(Sysctl("hw.memsize"), out long b) ? b : 0;

    private static string Sysctl(string chave)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("/usr/sbin/sysctl", ["-n", chave])
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
            });
            if (p is null) return "";
            string saida = p.StandardOutput.ReadToEnd().Trim();
            p.WaitForExit(2_000);
            return saida;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException
                                       or InvalidOperationException)
        {
            return "";
        }
    }
}
