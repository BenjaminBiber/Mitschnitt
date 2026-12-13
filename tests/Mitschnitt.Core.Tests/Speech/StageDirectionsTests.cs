using Mitschnitt.Core.Speech;

namespace Mitschnitt.Core.Tests.Speech;

public sealed class StageDirectionsTests
{
    [Theory]
    [InlineData("[lacht] Das ist neu.", "Das ist neu.")]
    [InlineData("Wirklich [skeptisch]? Ja [aufgeregt] wirklich!", "Wirklich? Ja wirklich!")]
    [InlineData("Ohne   Hinweise.", "Ohne Hinweise.")]
    [InlineData("[seufzt]", "")]
    public void Entfernt_Regiehinweise(string input, string expected)
    {
        Assert.Equal(expected, StageDirections.Strip(input));
    }
}
