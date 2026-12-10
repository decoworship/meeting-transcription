using System.Diagnostics;
using System.Text.Json;
using MeetingApp.Nucleo;
using MeetingApp.Nucleo.Atas;

namespace MeetingApp.Cli;

/// <summary>
/// Gera a ata de uma gravação já transcrita, pela linha de comando.
/// </summary>
/// <remarks>
/// Existe pelo mesmo motivo que o pipeline de transcrição tem um modo de linha
/// de comando: provar o caminho inteiro <b>antes de existir tela</b>. Foi assim
/// na Fase 2, e é o que permite medir o motor de ata contra reunião real sem
/// clicar em nada.
///
///   Sidecar.exe --ata "C:\...\2026-08-13_14-30-15" --tipo cliente-update
/// </remarks>
public static class GeradorDeAta
{
    public static async Task<int> ExecutarAsync(string pasta, string tipoId, string? modelo,
                                                FormatoDaAta formato, CancellationToken ct)
    {
        string arquivo = Path.Combine(pasta, "transcricao.json");
        if (!File.Exists(arquivo))
        {
            Console.Error.WriteLine($"{pasta} não tem transcricao.json — transcreva primeiro.");
            return 2;
        }

        var tipo = ModelosDeAta.Buscar(tipoId);
        if (tipo is null)
        {
            Console.Error.WriteLine(
                $"tipo desconhecido: {tipoId}\ntipos: "
                + string.Join(", ", ModelosDeAta.Todos().Select(m => m.Id)));
            return 2;
        }

        var dados = ResultadoDaTranscricao.DeJson(await File.ReadAllTextAsync(arquivo, ct));
        if (dados is null)
        {
            Console.Error.WriteLine("transcrição ilegível.");
            return 2;
        }

        // O mesmo contexto que o app monta, com título e vocabulário: é esta ata
        // que as ferramentas de medição leem. Ver Nucleo/Atas/GeracaoDeAta.cs.
        var cfgDoApp = ConfiguracoesDoApp.Carregar();
        var ctx = GeracaoDeAta.Contexto(pasta, dados, cfgDoApp.DominiosDaCasa, new Projetos(),
            cfgDoApp.NomeDaCasa());

        var roteiro = RoteiroDeFatos.De(dados.Segments);
        string prompt = PromptDeAta.Montar(tipo, ctx, dados.Segments, roteiro, formato);

        var caminhos = CaminhosDoMotorDeAta.AoLadoDoExecutavel(modelo);
        Console.WriteLine($"reunião  {Path.GetFileName(pasta)} · {ctx.DuracaoS / 60:F0} min · "
                          + $"{dados.Segments.Count} trechos");
        Console.WriteLine($"tipo     {tipo.Nome}{(tipo.DoUsuario ? " (do usuário)" : "")}");
        Console.WriteLine($"formato  {(formato == FormatoDaAta.PorTema ? "por tema" : "clássico")}");
        Console.WriteLine($"prompt   {prompt.Length:N0} chars · roteiro com {roteiro.Count} fatos");

        // O dimensionamento agora depende do modelo e da placa, e não só do
        // relógio — então imprimir aqui exige ler o GGUF, o que só vale se ele
        // estiver mesmo no lugar. Sem ele, o GerarAsync abaixo já diz o que falta.
        if (File.Exists(caminhos.Modelo))
        {
            var meta = MetadadosDoGguf.Ler(caminhos.Modelo);
            Console.WriteLine($"modelo   {meta.Nome} · {meta.Camadas} camadas · "
                              + $"contexto máximo {meta.ContextoMaximo:N0}");
        }

        var motor = new MotorDeAta(caminhos);
        var relogio = Stopwatch.StartNew();

        var ata = await GeracaoDeAta.GerarAsync(pasta, tipo, dados, ctx, motor.GerarAsync,
            p => Console.WriteLine($"  {p.Etapa}: {p.Texto}"), ct, formato, motor.AbrirSessaoAsync,
            modelo ?? cfgDoApp.ModeloDeAta);

        Console.WriteLine($"gerou em {relogio.Elapsed.TotalSeconds:F0} s: "
                          + $"{ata.Secoes.Count} seções, {ata.Decisoes.Count} decisões, "
                          + $"{ata.Acoes.Count} ações");
        Console.WriteLine(ata.Observacoes.Count > 0
            ? $"verificador: {ata.Observacoes.Count} observação(ões) — ver o fim da ata"
            : "verificador: nada a corrigir");

        string destino = Path.Combine(pasta, "ata.md");
        Console.WriteLine($"\n{destino}");
        return 0;
    }
}
