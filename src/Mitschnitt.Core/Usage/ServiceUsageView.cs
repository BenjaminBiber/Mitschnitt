namespace Mitschnitt.Core.Usage;

/// <summary>Verbrauch eines kostenpflichtigen Dienstes in einem Monat gegen sein Limit (<c>usage.month</c>).</summary>
public sealed record ServiceUsageView
{
    /// <summary>Dienst wie <c>usage_ledger.service</c>: <c>ELEVENLABS</c> oder <c>X_API</c>.</summary>
    public required string Service { get; init; }

    /// <summary>Einheit: <c>CREDITS</c> oder <c>USD</c>.</summary>
    public required string Unit { get; init; }

    /// <summary>Verbrauch inklusive offener Vormerkungen.</summary>
    public double Used { get; init; }

    /// <summary>Monatslimit (heutiger Wert, auch bei früheren Monaten).</summary>
    public double Limit { get; init; }

    /// <summary>Verbrauchter Anteil am Limit in Prozent; 0 bei Limit 0.</summary>
    public double Percent { get; init; }

    /// <summary>Warnschwelle in Prozent.</summary>
    public int WarnAtPercent { get; init; }

    /// <summary>Wahr, sobald die Warnschwelle erreicht ist.</summary>
    public bool WarningReached { get; init; }
}
