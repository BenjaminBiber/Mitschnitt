using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Selection;

/// <summary>Meldung an ihrem Platz in der Folge. Position 1 ist die erste; genau eine vertiefte ist das Hauptthema.</summary>
public sealed record PlannedItem(long Id, long? ChannelId, TopicDepth Depth, bool IsMain, int Position);
