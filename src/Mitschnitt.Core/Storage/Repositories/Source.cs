namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>sources</c> – eine Quelle.</summary>
public sealed record Source
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Art der Quelle.</summary>
    public required SourceType Type { get; init; }

    /// <summary>Subreddit, Kanal-ID, Feed-URL, Account, Suchanfrage oder Mindestpunkte.</summary>
    public required string Value { get; init; }

    /// <summary>Anzeigename.</summary>
    public string? Label { get; init; }

    /// <summary>Fundstücke werden vorab als Showcase-Kandidat markiert.</summary>
    public bool IsShowcaseSource { get; init; }

    /// <summary>Eingeschaltet.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>JSON-Cursor je Typ.</summary>
    public string? Cursor { get; init; }

    /// <summary>Letzter Abruf.</summary>
    public DateTimeOffset? LastFetchedAt { get; init; }

    /// <summary>Letzter Fehler.</summary>
    public string? LastError { get; init; }

    /// <summary>Letzter erfolgreicher Abruf.</summary>
    public DateTimeOffset? LastSuccessAt { get; init; }

    /// <summary>Angelegt; null bei Quellen aus der Zeit vor den Kanälen.</summary>
    public DateTimeOffset? CreatedAt { get; init; }
}
