namespace MeetingApp.Nucleo.Envio;

/// <summary>
/// Quem recebe a ata ou o briefing de uma reunião: os e-mails que a agenda
/// guardou, e só eles.
/// </summary>
/// <remarks>
/// <para>
/// <b>Os nomes nunca viram e-mail.</b> O <c>meta.json</c> guarda
/// <c>attendees</c> e <c>attendee_emails</c> como listas paralelas, e elas já
/// saíram desalinhadas (o <c>GRA-2</c> do BACKLOG). Casar nome com e-mail por
/// posição mandaria a ata para a pessoa errada; a reunião sem e-mails volta
/// com a lista vazia, e a tela pede que a pessoa os escreva.
/// </para>
/// <para>
/// O endereço vem da agenda, que é de fora. <see cref="Valido"/> recusa tudo o
/// que poderia virar um segundo destinatário ou um parâmetro novo no
/// <c>mailto:</c> — vírgula, <c>?</c>, <c>&amp;</c>, quebra de linha.
/// </para>
/// </remarks>
public static class Destinatarios
{
    /// <summary>
    /// Os <c>attendee_emails</c> da reunião, na ordem, sem o do dono, sem
    /// repetição (sem olhar caixa), e só o que <see cref="Valido"/> aceita.
    /// </summary>
    public static List<string> DaReuniao(string pasta, string emailDoDono)
    {
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(emailDoDono)) vistos.Add(emailDoDono.Trim());

        var saida = new List<string>();
        foreach (string bruto in ConvidadosDaAgenda.Ler(pasta).Emails)
        {
            string email = bruto.Trim();
            if (Valido(email) && vistos.Add(email)) saida.Add(email);
        }
        return saida;
    }

    /// <summary>
    /// Um <c>@</c> só, com algo dos dois lados e um ponto depois dele; sem
    /// espaço, vírgula, ponto e vírgula, <c>&lt;</c>, <c>&gt;</c>, aspas,
    /// <c>?</c>, <c>&amp;</c> nem caractere de controle.
    /// </summary>
    public static bool Valido(string? email)
    {
        if (string.IsNullOrEmpty(email)) return false;
        foreach (char c in email)
            if (char.IsControl(c) || char.IsWhiteSpace(c) || ",;<>\"?&".Contains(c)) return false;

        int arroba = email.IndexOf('@');
        if (arroba <= 0 || arroba != email.LastIndexOf('@')) return false;

        string dominio = email[(arroba + 1)..];
        int ponto = dominio.IndexOf('.');
        return ponto > 0 && ponto < dominio.Length - 1;
    }
}
