namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>episodes</c> – eine Folge; höchstens eine je Lauf.</summary>
public sealed record Episode
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Lauf.</summary>
    public required long RunId { get; init; }

    /// <summary>Art.</summary>
    public required EpisodeKind Kind { get; init; }

    /// <summary>Titel.</summary>
    public required string Title { get; init; }

    /// <summary>Aufhänger.</summary>
    public required string Hook { get; init; }

    /// <summary>JSON-Skript <c>{dialogue, closing?}</c>.</summary>
    public required string Script { get; init; }

    /// <summary>Relativer Pfad unter <c>media/</c>.</summary>
    public string? AudioFile { get; init; }

    /// <summary>Stimme; null bei reinem Text.</summary>
    public AudioVoice? AudioVoice { get; init; }

    /// <summary>Dauer in Sekunden.</summary>
    public int? DurationSeconds { get; init; }

    /// <summary>Exportziel.</summary>
    public string? ExportPath { get; init; }

    /// <summary>Ergebnis des Exports.</summary>
    public ExportStatus? ExportStatus { get; init; }

    /// <summary>Hinweise zur Folge, z. B. Exportfehler.</summary>
    public string? Notes { get; init; }

    /// <summary>Erstellt.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>Namen der Kanäle, deren Meldungen diesmal keinen Platz fanden.</summary>
    public IReadOnlyList<string> MissingChannels { get; init; } = [];
}
