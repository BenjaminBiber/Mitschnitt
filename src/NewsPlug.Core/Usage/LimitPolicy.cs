using NewsPlug.Core.Settings;
using NewsPlug.Core.Storage.Repositories;

namespace NewsPlug.Core.Usage;

/// <summary>Monatslimits und Warnschwelle der kostenpflichtigen Dienste.</summary>
public sealed class LimitPolicy(LimitSettings settings)
{
    /// <summary>Monatslimit eines Dienstes (Credits bzw. USD).</summary>
    public double Limit(UsageService service) => service switch
    {
        UsageService.Elevenlabs => settings.ElevenLabsCreditsPerMonth,
        UsageService.XApi => (double)settings.XUsdPerMonth,
        _ => throw new ArgumentOutOfRangeException(nameof(service), service, null),
    };

    /// <summary>Warnschwelle in Prozent des Monatslimits.</summary>
    public int WarnAtPercent => settings.WarnAtPercent;

    /// <summary>Verbrauch, ab dem gewarnt wird.</summary>
    public double WarnThreshold(UsageService service) => Limit(service) * settings.WarnAtPercent / 100.0;

    /// <summary>Ob <paramref name="amount"/> zusätzlich zum Verbrauch <paramref name="used"/> ins Limit passt.</summary>
    public bool Allows(UsageService service, double used, double amount) => amount >= 0 && used + amount <= Limit(service);

    /// <summary>Restkontingent bei Verbrauch <paramref name="used"/>, nie negativ.</summary>
    public double Remaining(UsageService service, double used) => Math.Max(0, Limit(service) - used);
}
