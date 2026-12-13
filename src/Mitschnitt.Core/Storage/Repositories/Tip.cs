namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>tips</c> – ein Tipp des Nutzers.</summary>
public sealed record Tip
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Absolute http(s)-Adresse.</summary>
    public required string Url { get; init; }

    /// <summary>Notiz des Nutzers.</summary>
    public string? Note { get; init; }

    /// <summary>Zustand.</summary>
    public TipStatus Status { get; init; } = TipStatus.Open;

    /// <summary>Folge, in die der Tipp übernommen wurde.</summary>
    public long? EpisodeId { get; init; }

    /// <summary>Grund der Ablehnung.</summary>
    public string? Reason { get; init; }

    /// <summary>Angelegt.</summary>
    public required DateTimeOffset CreatedAt { get; init; }
}
