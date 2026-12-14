using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Storage.Seed;

/// <summary>Startwerte: Themenkacheln und Quellen aus <see cref="TopicAreas"/>, Aussprache aus research.md › R8.</summary>
public static class SeedData
{
    /// <summary>Die Themenkacheln aller Bereiche; beim ersten Start ist keine ausgewählt (Ersteinrichtung: mindestens 3).</summary>
    public static IReadOnlyList<Interest> Interests { get; } = TopicAreas.Tiles();

    /// <summary>Die Startquellen: das Quellen-Paket des Bereichs KI. YouTube-Kanäle sind nicht voreingestellt.</summary>
    public static IReadOnlyList<Source> Sources { get; } = TopicAreas.Find(TopicAreas.Ki)!.Sources;

    /// <summary>
    /// Aussprache, die nach der ersten Version dazukam. Bestehende Installationen bekommen sie einmalig nachgetragen
    /// (<see cref="DatabaseSeeder"/>); ein gleichnamiger Eintrag des Nutzers bleibt.
    /// </summary>
    public static IReadOnlyList<Pronunciation> LaterPronunciations { get; } =
    [
        new() { Term = "Qwen", Spoken = "Kwenn" },
    ];

    /// <summary>Aussprache-Startliste (Begriff → Sprechform).</summary>
    public static IReadOnlyList<Pronunciation> Pronunciations { get; } =
    [
        new() { Term = "Claude", Spoken = "Klod" },
        new() { Term = "Anthropic", Spoken = "Anthropik" },
        new() { Term = "GitHub", Spoken = "Gitthab" },
        new() { Term = "MCP", Spoken = "Em Tse Pe" },
        .. LaterPronunciations,
    ];
}
