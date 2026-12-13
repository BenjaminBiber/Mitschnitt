using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Selection;

public sealed class InterestWeightsTests
{
    private static readonly Dictionary<long, double> Weights = new() { [1] = 1.2, [2] = 1.5, [3] = 1.5 };
    private static readonly HashSet<long> Deselected = [7, 5];

    [Fact]
    public void Abgewaehlt_ist_0_5() => Assert.Equal(0.5, InterestWeights.Deselected);

    [Theory]
    [InlineData(1.0, null, RatingValue.Up, 1.1)]
    [InlineData(1.0, null, RatingValue.Down, 0.85)]
    [InlineData(1.1, RatingValue.Up, RatingValue.Down, 0.85)]
    [InlineData(1.1, RatingValue.Up, null, 1.0)]
    [InlineData(1.95, null, RatingValue.Up, 2.0)]
    [InlineData(0.3, null, RatingValue.Down, 0.2)]
    public void Wendet_Bewertungen_an(double weight, RatingValue? previous, RatingValue? next, double expected) =>
        Assert.Equal(expected, InterestWeights.ApplyFeedback(weight, previous, next));

    [Fact]
    public void Nimmt_das_hoechste_Gewicht_bei_Gleichstand_die_kleinere_ID() =>
        Assert.Equal(new InterestAssignment(1.5, 2), InterestWeights.InterestOf([3, 1, 2, 7], Weights, Deselected));

    [Fact]
    public void Nur_abgewaehlt_gibt_0_5_und_die_kleinste_abgewaehlte_ID() =>
        Assert.Equal(new InterestAssignment(0.5, 5), InterestWeights.InterestOf([7, 5], Weights, Deselected));

    [Fact]
    public void Ohne_Thema_gibt_1_0() =>
        Assert.Equal(new InterestAssignment(1.0, null), InterestWeights.InterestOf([], Weights, Deselected));
}
