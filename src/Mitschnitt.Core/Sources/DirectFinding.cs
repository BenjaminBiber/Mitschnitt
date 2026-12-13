using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>Erzeugt Fundstücke direkt abgefragter Quellen (<see cref="FetchPath.Direct"/>).</summary>
public static class DirectFinding
{
    /// <summary>Fundstück der Quelle mit gekürztem Text und Abrufzeitpunkt <paramref name="now"/>.</summary>
    public static Finding Create(
        Source source,
        string externalId,
        string url,
        string title,
        string? text,
        string? author,
        DateTimeOffset? publishedAt,
        long? engagement,
        DateTimeOffset now) => new()
    {
        SourceId = source.Id,
        ExternalId = externalId,
        Url = url,
        Title = title,
        Text = text is null ? string.Empty : text.Length <= SourceText.MaxTextLength ? text : text[..SourceText.MaxTextLength],
        Author = author,
        PublishedAt = publishedAt,
        Engagement = engagement,
        FetchPath = FetchPath.Direct,
        FirstSeenAt = now,
    };
}
