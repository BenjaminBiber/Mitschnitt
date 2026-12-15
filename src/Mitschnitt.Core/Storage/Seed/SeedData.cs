using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Storage.Seed;

/// <summary>
/// Startwerte: Aussprache aus research.md › R8; Kanäle und Kacheln kommen aus <c>TopicAreas</c>. Quellen gibt es keine
/// voreingestellten; sie entstehen aus den gewählten Themen (Themenkatalog, research.md › R16).
/// </summary>
public static class SeedData
{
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
