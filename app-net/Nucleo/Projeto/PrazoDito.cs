using System.Globalization;
using System.Text.RegularExpressions;
using MeetingApp.Nucleo.Atas;

namespace MeetingApp.Nucleo.Projeto;

/// <summary>
/// A data que um prazo dito quer dizer, proposta à pessoa — e nenhuma quando
/// não dá para saber com segurança.
/// </summary>
/// <remarks>
/// <para>
/// A ata guarda o prazo como foi dito ("sexta", "dia 20"); é a data que deixa o
/// projeto dizer "vencida". Esta régua só <b>propõe</b>: a data vale depois que
/// a pessoa a confirma, e sem confirmação a pendência fica "sem data". Nunca se
/// inventa prazo (desenho das pendências do projeto, §4.4).
/// </para>
/// <para>
/// "Semana que vem" e "depois do carnaval" não dão data: um dia escolhido por
/// nós faria a pendência vencer num dia que ninguém disse.
/// </para>
/// </remarks>
public static class PrazoDito
{
    private static readonly Regex DataCompleta = new(@"\b(\d{1,2})/(\d{1,2})/(\d{2}|\d{4})\b", RegexOptions.CultureInvariant);
    private static readonly Regex DiaMes = new(@"\b(\d{1,2})/(\d{1,2})\b", RegexOptions.CultureInvariant);
    private static readonly Regex Dia = new(@"\bdia (\d{1,2})\b", RegexOptions.CultureInvariant);
    private static readonly Regex Dias = new(@"\b(\d{1,3}) dias?\b", RegexOptions.CultureInvariant);

    private static readonly (string Nome, DayOfWeek Dia)[] Semana =
    [
        ("segunda", DayOfWeek.Monday), ("terca", DayOfWeek.Tuesday), ("quarta", DayOfWeek.Wednesday),
        ("quinta", DayOfWeek.Thursday), ("sexta", DayOfWeek.Friday), ("sabado", DayOfWeek.Saturday),
        ("domingo", DayOfWeek.Sunday),
    ];

    /// <param name="prazo">Como foi dito.</param>
    /// <param name="diaDaReuniao">O dia em que foi dito: é dele que "sexta" e "amanhã" partem.</param>
    public static DateOnly? Propor(string prazo, DateOnly diaDaReuniao)
    {
        string t = AtaDeFormalizacao.SemAcento(prazo ?? "").Trim();
        if (t.Length == 0) return null;

        if (DataCompleta.Match(t) is { Success: true } c)
        {
            int ano = int.Parse(c.Groups[3].Value, CultureInfo.InvariantCulture);
            if (ano < 100) ano += 2000;
            return Data(ano, Int(c, 2), Int(c, 1));
        }
        if (DiaMes.Match(t) is { Success: true } dm)
        {
            if (Data(diaDaReuniao.Year, Int(dm, 2), Int(dm, 1)) is not { } d) return null;
            // Bem antes da reunião, é o do ano que vem ("15/01" dito em outubro).
            return d.DayNumber < diaDaReuniao.DayNumber - 180 ? d.AddYears(1) : d;
        }
        if (Dia.Match(t) is { Success: true } dn)
        {
            int n = Int(dn, 1);
            if (n is < 1 or > 31) return null;
            // O próximo dia N a partir da reunião, inclusive; pula mês sem dia 31.
            var mes = new DateOnly(diaDaReuniao.Year, diaDaReuniao.Month, 1);
            for (int i = 0; i < 3; i++, mes = mes.AddMonths(1))
                if (Data(mes.Year, mes.Month, n) is { } d && d >= diaDaReuniao) return d;
            return null;
        }
        if (Regex.IsMatch(t, @"\bhoje\b")) return diaDaReuniao;
        if (Regex.IsMatch(t, @"\bamanha\b")) return diaDaReuniao.AddDays(1);
        foreach (var (nome, dia) in Semana)
            if (Regex.IsMatch(t, $@"\b{nome}\b"))
            {
                int ate = ((int)dia - (int)diaDaReuniao.DayOfWeek + 7) % 7;
                return diaDaReuniao.AddDays(ate == 0 ? 7 : ate);
            }
        if (Regex.IsMatch(t, @"\bfim do mes\b"))
            return new DateOnly(diaDaReuniao.Year, diaDaReuniao.Month, DateTime.DaysInMonth(diaDaReuniao.Year, diaDaReuniao.Month));
        if (Dias.Match(t) is { Success: true } nd) return diaDaReuniao.AddDays(Int(nd, 1));
        return null;
    }

    private static int Int(Match m, int grupo) => int.Parse(m.Groups[grupo].Value, CultureInfo.InvariantCulture);

    private static DateOnly? Data(int ano, int mes, int dia) =>
        mes is >= 1 and <= 12 && ano is >= 2000 and <= 2100 && dia >= 1 && dia <= DateTime.DaysInMonth(ano, mes)
            ? new DateOnly(ano, mes, dia) : null;
}
