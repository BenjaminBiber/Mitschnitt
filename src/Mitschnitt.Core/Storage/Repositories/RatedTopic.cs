namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Titel eines bewerteten Themenbeitrags mit seiner Bewertung.</summary>
public sealed record RatedTopic(string Title, RatingValue Value);
