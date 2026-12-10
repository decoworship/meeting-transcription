using MeetingApp.Nucleo;
using MeetingApp.Nucleo.Atas;

namespace MeetingApp.Tests;

/// <summary>Uma reunião inventada com tudo o que a conferência mexe. Nenhum dado de cliente real.</summary>
internal static class FormalizacaoDeExemplo
{
    private static SegmentoFinal S(double t, string quem, string texto) =>
        new() { Start = t, End = t + 4, Speaker = quem, Text = " " + texto };

    public static List<SegmentoFinal> Segmentos() =>
    [
        S(0, "Bruno Teles", "Bom dia. Antes da pauta, o piloto precisa estar no ar até dia 20."),  // L1
        S(8, "Carla Nunes", "Certo. Sobre o corte, eu acho que 500 caixas."),                      // L2
        S(14, "Bruno Teles", "Fechado, 500 caixas por mês."),                                      // L3
        S(20, "Diego Prado", "Carla, consegue me mandar a margem por cliente até amanhã?"),        // L4
        S(26, "Carla Nunes", "Deixa eu ver aqui."),                                                // L5
        S(30, "Diego Prado", "É importante para o plano."),                                        // L6
        S(34, "Carla Nunes", "Mando isso hoje."),                                                  // L7
        S(38, "Bruno Teles", "Hoje o cálculo usa a média de três meses."),                         // L8
        S(44, "Carla Nunes", "A lista das lojas novas eu vejo com o comercial."),                  // L9
        S(50, "Bruno Teles", "Então a próxima fica para quinta, dia 23."),                         // L10
    ];

    public static ContextoDaReuniao Contexto() => new()
    {
        Titulo = "Semanal do Portal de Pedidos", Cliente = "Acme Bebidas", Projeto = "Portal de Pedidos",
        Data = "2026-10-21T11:30:00-03:00", DuracaoS = 54,
        Convidados = ["Bruno Teles", "Diego Prado", "Carla Nunes"],
        Pessoas =
        [
            new Pessoa("Bruno Teles", "casa.com", true), new Pessoa("Diego Prado", "casa.com", true),
            new Pessoa("Carla Nunes", "acme.com", false),
        ],
        Falantes = ["Bruno Teles", "Carla Nunes", "Diego Prado"],
    };

    /// <summary>Um item sem fala (cai), um prazo que ninguém disse, uma logística, uma próxima reunião.</summary>
    public const string Extracao = """
        {"resolvidos":[
          {"tema":"Corte","decisao":"500 caixas por mês","linhas":[3]},
          {"tema":"Cálculo","decisao":"Usa a média de três meses","linhas":[8]},
          {"tema":"Próxima reunião","decisao":"quinta, dia 23","linhas":[10]},
          {"tema":"Rateio","decisao":"Seguimos com o de 2025","linhas":[99]}],
         "pendentes":[
          {"o_que":"Margem por cliente","responsavel":"Carla","prazo":"hoje","linhas":[4]},
          {"o_que":"Lista das lojas novas","responsavel":"","prazo":"28/10/2026","linhas":[9]},
          {"o_que":"Enviar a ata da reunião","responsavel":"Bruno","prazo":"","linhas":[10]}]}
        """;

    /// <summary>A escrita deixa o "Cálculo" de fora, como o modelo de verdade faz ao juntar.</summary>
    public const string Escrita = """
        {"abertura":"","resolvidos":[
          {"n":1,"tema":"Corte de volume","texto":"500 caixas por mês."},
          {"n":3,"tema":"Próxima reunião","texto":"quinta, 23/10"}],
         "pendentes":[{"n":1,"texto":"Margem por cliente"},{"n":2,"texto":"Lista das lojas novas"}],
         "proxima_reuniao":""}
        """;

    private sealed class Sessao(string resposta, List<string>? vistos) : ISessaoDoMotor
    {
        public Task<string> PerguntarAsync(string prompt, CancellationToken ct)
        {
            vistos?.Add(prompt);
            return Task.FromResult(resposta);
        }
        public void Dispose() { }
    }

    public static GeracaoDeAta.AbrirSessao Abrir(List<string>? vistos = null) =>
        (sistema, _, _, _, _, _) => Task.FromResult<ISessaoDoMotor>(new Sessao(
            sistema == AtaDeFormalizacao.SistemaDaExtracao ? Extracao : Escrita, vistos));
}
