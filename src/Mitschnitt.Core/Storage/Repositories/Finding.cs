namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zeile aus <c>findings</c> – ein Fundstück.</summary>
public sealed record Finding
{
    /// <summary>ID; 0 vor dem Einfügen.</summary>
    public long Id { get; init; }

    /// <summary>Quelle; null bei Tipps.</summary>
    public long? SourceId { get; init; }

    /// <summary>Kanal des Suchauftrags, der das Fundstück lieferte, sonst null.</summary>
    public long? ChannelId { get; init; }

    /// <summary>Kennung, eindeutig je Quelle.</summary>
    public required string ExternalId { get; init; }

    /// <summary>Adresse.</summary>
    public required string Url { get; init; }

    /// <summary>Titel.</summary>
    public required string Title { get; init; }

    /// <summary>Text, höchstens 4.000 Zeichen.</summary>
    public required string Text { get; init; }

    /// <summary>Autor.</summary>
    public string? Author { get; init; }

    /// <summary>Veröffentlichung; ohne Datum nie „zu alt“.</summary>
    public DateTimeOffset? PublishedAt { get; init; }

    /// <summary>Punkte, Sterne oder Likes+Reposts.</summary>
    public long? Engagement { get; init; }

    /// <summary>Abrufweg.</summary>
    public required FetchPath FetchPath { get; init; }

    /// <summary>Vorschaubild.</summary>
    public string? ImageUrl { get; init; }

    /// <summary>Zugeordneter Kandidat.</summary>
    public long? CandidateId { get; init; }

    /// <summary>Erstmals gesehen.</summary>
    public required DateTimeOffset FirstSeenAt { get; init; }
}
