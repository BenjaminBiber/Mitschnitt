namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>candidates</c> – ein Kandidat für eine Folge.</summary>
public sealed record Candidate
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Themenschlüssel, eindeutig; Update: <c>key#u&lt;runId&gt;</c>.</summary>
    public required string TopicKey { get; init; }

    /// <summary>Lauf, in dem er entstand.</summary>
    public required long RunId { get; init; }

    /// <summary>Art.</summary>
    public required CandidateKind Kind { get; init; }

    /// <summary>Herkunft.</summary>
    public required CandidateOrigin Origin { get; init; }

    /// <summary>Punktzahl 0–100 aus dem Vorsortieren.</summary>
    public int? Score { get; init; }

    /// <summary>JSON-Liste der Interessen-IDs.</summary>
    public string InterestIds { get; init; } = "[]";

    /// <summary>Kandidat, den dieser aktualisiert.</summary>
    public long? UpdateOfCandidateId { get; init; }

    /// <summary>Zustand.</summary>
    public CandidateStatus Status { get; init; } = CandidateStatus.New;

    /// <summary>Grund der Ablehnung.</summary>
    public string? RejectReason { get; init; }

    /// <summary>Ein Satz für Überblick und Kurzmeldung, nur aus dem Quellentext; null, wenn die Quelle nichts hergibt.</summary>
    public string? Sentence { get; init; }

    /// <summary>Zeitpunkt der letzten Einordnung.</summary>
    public DateTimeOffset? ScoredAt { get; init; }

    /// <summary>Lauf der letzten Einordnung.</summary>
    public long? ScoredRunId { get; init; }

    /// <summary>Kanäle, für die schon eingeordnet wurde, auch ohne Treffer.</summary>
    public IReadOnlyList<long> ScoredChannelIds { get; init; } = [];

    /// <summary>Original, wenn diese Meldung eine Dublette ist.</summary>
    public long? DuplicateOfCandidateId { get; init; }
}
