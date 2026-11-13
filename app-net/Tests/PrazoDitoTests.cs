using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>A data proposta para um prazo dito, e nenhuma quando não é seguro.</summary>
public sealed class PrazoDitoTests
{
    private static readonly DateOnly Terca = new(2026, 10, 20);   // uma terça-feira

    [Theory]
    [InlineData("até 23/10", "2026-10-23")]
    [InlineData("23/10/2026", "2026-10-23")]
    [InlineData("15/01", "2027-01-15")]            // já passou neste ano: é o do ano que vem
    [InlineData("dia 20", "2026-10-20")]
    [InlineData("dia 5", "2026-11-05")]
    [InlineData("hoje", "2026-10-20")]
    [InlineData("amanhã", "2026-10-21")]
    [InlineData("quinta", "2026-10-22")]
    [InlineData("terça-feira", "2026-10-27")]      // dita numa terça: é a próxima
    [InlineData("fim do mês", "2026-10-31")]
    [InlineData("em 3 dias", "2026-10-23")]
    public void PropoeADataQuandoOPrazoDizUma(string prazo, string esperada) =>
        Assert.Equal(DateOnly.Parse(esperada), PrazoDito.Propor(prazo, Terca));

    [Theory]
    [InlineData("")]
    [InlineData("semana que vem")]
    [InlineData("depois do carnaval")]
    [InlineData("31/02")]
    [InlineData("o quanto antes")]
    public void SemSegurancaNaoPropoeNada(string prazo) => Assert.Null(PrazoDito.Propor(prazo, Terca));
}
