using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Usage;

/// <summary>Monatslimits und Warnschwelle der kostenpflichtigen Dienste.</summary>
public sealed class LimitPolicy
{
    private readonly Func<LimitSettings> _settings;

    /// <summary>Feste Limits, z. B. für einen einzelnen Lauf oder Tests.</summary>
    public LimitPolicy(LimitSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = () => settings;
    }

    /// <summary>Limits, die bei jeder Prüfung neu gelesen werden; geänderte Einstellungen gelten ohne Neustart.</summary>
    public LimitPolicy(Func<LimitSettings> settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    /// <summary>Monatslimit eines Dienstes (Credits bzw. USD).</summary>
    public double Limit(UsageService service)
    {
        var settings = _settings();
        return service switch
        {
            UsageService.Elevenlabs => settings.ElevenLabsCreditsPerMonth,
            UsageService.XApi => (double)settings.XUsdPerMonth,
            _ => throw new ArgumentOutOfRangeException(nameof(service), service, null),
        };
    }

    /// <summary>Warnschwelle in Prozent des Monatslimits.</summary>
    public int WarnAtPercent => _settings().WarnAtPercent;

    /// <summary>Verbrauch, ab dem gewarnt wird.</summary>
    public double WarnThreshold(UsageService service) => Limit(service) * WarnAtPercent / 100.0;

    /// <summary>Ob <paramref name="amount"/> zusätzlich zum Verbrauch <paramref name="used"/> ins Limit passt.</summary>
    public bool Allows(UsageService service, double used, double amount) => amount >= 0 && used + amount <= Limit(service);

    /// <summary>Restkontingent bei Verbrauch <paramref name="used"/>, nie negativ.</summary>
    public double Remaining(UsageService service, double used) => Math.Max(0, Limit(service) - used);
}
