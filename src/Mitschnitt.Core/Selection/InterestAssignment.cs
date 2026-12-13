namespace Mitschnitt.Core.Selection;

/// <summary>Gewicht und Hauptthema eines Kandidaten.</summary>
public sealed record InterestAssignment(double Weight, long? MainTopicId);
