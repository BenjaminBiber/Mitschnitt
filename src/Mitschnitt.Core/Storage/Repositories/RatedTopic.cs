namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Titel eines bewerteten Themenbeitrags mit seiner Bewertung und dem Grund des Hörers (nur bei runter).</summary>
public sealed record RatedTopic(string Title, RatingValue Value, string? Reason = null);
