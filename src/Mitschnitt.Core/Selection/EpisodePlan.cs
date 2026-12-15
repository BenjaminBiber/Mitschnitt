namespace Mitschnitt.Core.Selection;

/// <summary>Aufbau einer Folge: Meldungen in Reihenfolge und Kanäle, deren Meldungen keinen Platz fanden.</summary>
public sealed record EpisodePlan(IReadOnlyList<PlannedItem> Items, IReadOnlyList<long> MissingChannels);
