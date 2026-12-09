namespace MeetingApp.Nucleo.Projeto;

/// <summary>Um evento da agenda como o painel precisa dele: o núcleo não depende do projeto da agenda.</summary>
public sealed record EventoParaOPainel(string Id, string Titulo, DateTimeOffset Inicio);

/// <summary>
/// As contagens de um projeto para o painel dos projetos, e o casamento da
/// próxima reunião da agenda com cada um.
/// </summary>
/// <param name="Vencidas">Vencidas dos dois lados: o painel agrupa por urgência, e atraso nosso urge tanto quanto o do cliente.</param>
public sealed record ResumoDoProjeto(int AbertasCliente, int AbertasNossas, int Vencidas)
{
    public static ResumoDoProjeto De(RegistroDoProjeto r, DateOnly hoje) => new(
        r.Abertas("cliente").Count(),
        r.Abertas("nosso").Count(),
        // Só o que está aberto atrasa; a regra de "vencida" é a do briefing.
        r.Abertas("cliente").Concat(r.Abertas("nosso")).Count(i => Briefing.Vencida(i, hoje)));

    /// <summary>
    /// A hora da reunião mais cedo de cada projeto, pela chave de
    /// <see cref="ArquivoDoProjeto.Chave"/> de cliente e projeto. Evento que
    /// <paramref name="achar"/> não liga a projeto algum é ignorado.
    /// </summary>
    /// <remarks>O <c>achar</c> entra como função porque o real lê o disco.</remarks>
    public static Dictionary<(string Cliente, string Projeto), DateTimeOffset> ProximaPorProjeto(
        IEnumerable<EventoParaOPainel> eventos, Func<EventoParaOPainel, ProjetoDoEvento?> achar)
    {
        var mapa = new Dictionary<(string, string), DateTimeOffset>();
        foreach (var e in eventos)
        {
            if (achar(e) is not { } p) continue;
            var chave = (ArquivoDoProjeto.Chave(p.Cliente), ArquivoDoProjeto.Chave(p.Projeto));
            if (!mapa.TryGetValue(chave, out var atual) || e.Inicio < atual) mapa[chave] = e.Inicio;
        }
        return mapa;
    }
}
