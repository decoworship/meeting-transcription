using System.Globalization;
using System.Text;

namespace MeetingApp.Nucleo.Envio;

/// <summary>
/// O assunto e o link <c>mailto:</c> do degrau 1 do envio: o programa de
/// e-mail abre com os destinatários e o assunto, e a pessoa cola o corpo.
/// </summary>
/// <remarks>
/// O corpo não vai no link de propósito: <c>mailto:</c> só leva texto puro e
/// tem limite de tamanho, e a ata perderia o negrito e as listas. Ver o §4.1
/// de <c>docs/superpowers/specs/2026-11-11-envio-e-compartilhamento-design.md</c>.
/// </remarks>
public static class LinkDeEmail
{
    /// <summary>
    /// O tamanho que o link pode ter. O Windows entrega o <c>mailto:</c> ao
    /// programa padrão pela linha de comando, e alguns cortam bem antes dos
    /// 32 mil caracteres dela; 1900 é o que os programas comuns aceitam.
    /// </summary>
    public const int Maximo = 1900;

    /// <summary>
    /// <c>"Ata — &lt;título&gt; — dd/MM/aaaa"</c>, ou <c>"Briefing — …"</c>
    /// para <paramref name="tipo"/> <c>"briefing"</c>. O título vem da agenda,
    /// que é de fora, e fica numa linha só: uma quebra nele viraria cabeçalho
    /// novo na mensagem.
    /// </summary>
    public static string Assunto(string tipo, string? titulo, DateTime quando)
    {
        string rotulo = tipo == "briefing" ? "Briefing" : "Ata";
        string linha = NumaLinha(titulo);
        if (linha.Length == 0) linha = "reunião";
        return $"{rotulo} — {linha} — {quando.ToString("dd'/'MM'/'yyyy", CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// <c>mailto:&lt;a&gt;,&lt;b&gt;?subject=&lt;assunto&gt;</c>, tudo escapado
    /// (o <c>@</c> do endereço fica literal). Se passa de <see cref="Maximo"/>,
    /// saem endereços do fim até caber, e eles voltam em <c>Fora</c> para a
    /// tela mostrar.
    /// </summary>
    public static (string Link, IReadOnlyList<string> Fora) Mailto(IReadOnlyList<string> para, string assunto)
    {
        string sufixo = "?subject=" + Uri.EscapeDataString(NumaLinha(assunto));
        var dentro = para.Select(Endereco).ToList();
        var fora = new List<string>();

        while (dentro.Count > 0 && Montar(dentro, sufixo).Length > Maximo)
        {
            fora.Insert(0, para[dentro.Count - 1]);
            dentro.RemoveAt(dentro.Count - 1);
        }
        return (Montar(dentro, sufixo), fora);
    }

    private static string Montar(List<string> enderecos, string sufixo) =>
        "mailto:" + string.Join(",", enderecos) + sufixo;

    private static string Endereco(string email) =>
        Uri.EscapeDataString(email.Trim()).Replace("%40", "@", StringComparison.Ordinal);

    /// <summary>Quebras e tabulações viram espaço, e espaços seguidos viram um.</summary>
    internal static string NumaLinha(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return "";
        var sb = new StringBuilder(texto.Length);
        bool espaco = false;
        foreach (char c in texto)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                espaco = sb.Length > 0;
                continue;
            }
            if (espaco) sb.Append(' ');
            espaco = false;
            sb.Append(c);
        }
        return sb.ToString();
    }
}
