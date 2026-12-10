using System.Globalization;

namespace MeetingApp.Nucleo.Projeto;

/// <summary>
/// Os números que o cartão do briefing da véspera mostra em chips. Calculados
/// no núcleo, e não pela página: "vencida" é regra de produto e já mora no
/// <see cref="Briefing"/>, que é quem a usa para dizer atraso no texto.
/// </summary>
/// <param name="UltimaConferida">"dd/MM" da última ata conferida, ou vazio se não há.</param>
public sealed record ContagensDoBriefing(int VencidasDoCliente, int AbertasDoCliente, int AbertasNossas, string UltimaConferida)
{
    public static ContagensDoBriefing De(RegistroDoProjeto r, DateOnly hoje) => new(
        r.Abertas("cliente").Count(i => Briefing.Vencida(i, hoje)),
        r.Abertas("cliente").Count(),
        r.Abertas("nosso").Count(),
        r.Conferidas.Count > 0 ? r.Conferidas[^1].Quando.ToString("dd/MM", CultureInfo.InvariantCulture) : "");
}
