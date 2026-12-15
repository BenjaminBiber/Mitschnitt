namespace Mitschnitt.Core.Sources;

/// <summary>Quelle für den Bereich „Quellen“; Typ und Abrufweg als Spaltentext, z. B. <c>FEED</c>, <c>WEB_SEARCH</c>.</summary>
public sealed record SourceView
{
    /// <summary>ID.</summary>
    public required long Id { get; init; }

    /// <summary>Typ, z. B. <c>REDDIT</c>.</summary>
    public required string Type { get; init; }

    /// <summary>Bereinigter Wert je Typ; bei einem privaten Feed nur der Verweis <c>privat:…</c>.</summary>
    public required string Value { get; init; }

    /// <summary>Privater Feed: die Adresse liegt im Schlüsselspeicher und wird nie angezeigt.</summary>
    public bool IsPrivate { get; init; }

    /// <summary>Nur bei privaten Feeds: Host der Adresse (z. B. <c>beispiel.substack.com</c>) oder null.</summary>
    public string? Host { get; init; }

    /// <summary>Anzeigename oder null.</summary>
    public string? Label { get; init; }

    /// <summary>Fundstücke werden vorab als Showcase-Kandidat markiert.</summary>
    public required bool IsShowcaseSource { get; init; }

    /// <summary>Eingeschaltet.</summary>
    public required bool Enabled { get; init; }

    /// <summary>Letzter Abruf oder null.</summary>
    public DateTimeOffset? LastFetchedAt { get; init; }

    /// <summary>Fehler des letzten Abrufs oder null.</summary>
    public string? LastError { get; init; }

    /// <summary>Üblicher Abrufweg des Typs: <c>DIRECT</c> oder <c>WEB_SEARCH</c> (Reddit, X).</summary>
    public required string FetchPath { get; init; }

    /// <summary>Abrufweg des zuletzt gesehenen Fundstücks oder null.</summary>
    public string? LastFetchPath { get; init; }

    /// <summary>Zugeordnete Kanäle; leer heißt für alle.</summary>
    public IReadOnlyList<long> ChannelIds { get; init; } = [];

    /// <summary>Eine Sperre trifft die Quelle; sie wird bei Läufen übersprungen (spec.md › FR-059).</summary>
    public bool Blocked { get; init; }
}
