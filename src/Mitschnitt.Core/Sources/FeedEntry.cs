namespace Mitschnitt.Core.Sources;

/// <summary>Ein Eintrag aus einem RSS- oder Atom-Feed.</summary>
public sealed record FeedEntry(string Id, string Url, string Title, string Text, string? Author, DateTimeOffset? Published);
