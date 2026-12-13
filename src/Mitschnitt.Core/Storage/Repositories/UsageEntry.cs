namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>usage_ledger</c> – Buchung eines kostenpflichtigen Dienstes.</summary>
public sealed record UsageEntry
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Dienst.</summary>
    public required UsageService Service { get; init; }

    /// <summary>Monat <c>YYYY-MM</c> in Ortszeit.</summary>
    public required string Month { get; init; }

    /// <summary>Credits bzw. USD.</summary>
    public required double Amount { get; init; }

    /// <summary>Art der Buchung.</summary>
    public required UsageEntryKind Kind { get; init; }

    /// <summary>Lauf.</summary>
    public long? RunId { get; init; }

    /// <summary>Beschreibung.</summary>
    public string? Detail { get; init; }

    /// <summary>Zeitpunkt.</summary>
    public required DateTimeOffset At { get; init; }
}
