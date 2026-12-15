namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>channel_items</c> – die Einordnung einer Meldung in einen Kanal.</summary>
public sealed record ChannelItem
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Kanal.</summary>
    public required long ChannelId { get; init; }

    /// <summary>Meldung.</summary>
    public required long CandidateId { get; init; }

    /// <summary>Punktzahl 0–100 aus Sicht des Kanals.</summary>
    public required int Score { get; init; }

    /// <summary>Passende Stichworte des Kanals.</summary>
    public IReadOnlyList<long> InterestIds { get; init; } = [];

    /// <summary>Eingeordnet.</summary>
    public required DateTimeOffset ScoredAt { get; init; }
}
