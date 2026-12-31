namespace MeetingRecorder.Capture;

/// <summary>Um endpoint de áudio, já com o nome lido.</summary>
public sealed record Dispositivo(string Id, string Nome, bool EhPadrao);

/// <summary>Fotografia dos endpoints ativos num instante.</summary>
public sealed record CatalogoInstantaneo(
    IReadOnlyList<Dispositivo> Entradas,
    IReadOnlyList<Dispositivo> Saidas)
{
    public static readonly CatalogoInstantaneo Vazio = new([], []);
}
