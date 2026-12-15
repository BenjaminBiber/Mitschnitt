namespace Mitschnitt.Core.Overview;

/// <summary>Rang einer Meldung in ihrem Kanal (specs/002-themenkanaele/research.md › K8).</summary>
public static class ChannelRank
{
    /// <summary>Zuschlag je weiterem unabhängigem Anbieter.</summary>
    public const double ProviderBonus = 5;

    /// <summary>Höchster Zuschlag für unabhängige Anbieter.</summary>
    public const double MaxProviderBonus = 15;

    /// <summary><c>punktzahl × gewicht + min(15, 5 × (anbieter − 1))</c>.</summary>
    public static double Of(int score, double weight, int providers) =>
        (score * weight) + Math.Min(MaxProviderBonus, ProviderBonus * Math.Max(0, providers - 1));
}
