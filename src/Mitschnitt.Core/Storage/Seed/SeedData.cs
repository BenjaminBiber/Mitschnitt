using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Storage.Seed;

/// <summary>Startwerte aus research.md › R14 (Themenkacheln, Quellen) und › R8 (Aussprache).</summary>
public static class SeedData
{
    /// <summary>Die 16 Themenkacheln; beim ersten Start ist keine ausgewählt (Ersteinrichtung: mindestens 3).</summary>
    public static IReadOnlyList<Interest> Interests { get; } =
    [
        Tile("Claude Code und Skills", "Claude Code, Skills, Subagenten, Hooks und Plugins"),
        Tile("MCP-Server", "Model Context Protocol: neue Server, Clients und Spezifikationen"),
        Tile("KI-Agenten und Frameworks", "Agentische Systeme, Orchestrierung und Agent-Frameworks"),
        Tile("Neue Modelle", "Neue Sprachmodelle und Modellversionen großer Anbieter"),
        Tile("Lokale Modelle", "Modelle, die lokal oder auf eigener Hardware laufen"),
        Tile("Prompting und Kontext", "Prompting, Kontext-Engineering, Caching und Gedächtnis"),
        Tile("KI in .NET und C#", "KI-Bibliotheken, SDKs und Beispiele für .NET und C#"),
        Tile("Web-Entwicklung mit KI", "KI-gestützte Web-Entwicklung, Frontend und Backend"),
        Tile("Sprach- und Audio-KI", "Sprachsynthese, Spracherkennung, Musik und Audiomodelle"),
        Tile("Bild- und Video-KI", "Bild- und Videogenerierung sowie -bearbeitung"),
        Tile("Automatisierung und Workflows", "Automatisierung von Abläufen, Workflow-Werkzeuge und Integrationen"),
        Tile("Entwicklerwerkzeuge", "Editoren, IDEs, CLIs und Werkzeuge für Entwickler"),
        Tile("Forschung und Paper", "Wissenschaftliche Arbeiten und Forschungsergebnisse zu KI"),
        Tile("Sicherheit und Evals", "Sicherheit, Prompt-Injection, Benchmarks und Evaluierung"),
        Tile("Open-Source-Projekte", "Neue und bemerkenswerte Open-Source-Projekte rund um KI"),
        Tile("KI-Produkte und Start-ups", "Produkte, Finanzierungen und Start-ups im KI-Umfeld"),
    ];

    /// <summary>Die Startquellen; YouTube-Kanäle sind nicht voreingestellt.</summary>
    public static IReadOnlyList<Source> Sources { get; } =
    [
        Entry(SourceType.HnStories, "100", "Hacker News (über 100 Punkte)"),
        Entry(SourceType.HnShow, "30", "Show HN (über 30 Punkte)", showcase: true),
        Entry(SourceType.Reddit, "ClaudeAI", "r/ClaudeAI"),
        Entry(SourceType.Reddit, "LocalLLaMA", "r/LocalLLaMA"),
        Entry(SourceType.Reddit, "AI_Agents", "r/AI_Agents"),
        Entry(SourceType.Feed, "https://openai.com/news/rss.xml", "OpenAI News"),
        Entry(SourceType.Feed, "https://blog.google/technology/ai/rss/", "Google AI Blog"),
        Entry(SourceType.Feed, "https://simonwillison.net/atom/everything/", "Simon Willison"),
        Entry(SourceType.Feed, "https://github.blog/changelog/feed/", "GitHub Changelog"),
        Entry(SourceType.PageWatch, "https://www.anthropic.com/news", "Anthropic News"),
        Entry(SourceType.GithubSearch, "topic:claude-code", "GitHub: claude-code", showcase: true),
        Entry(SourceType.GithubSearch, "topic:mcp-server", "GitHub: mcp-server", showcase: true),
        Entry(SourceType.GithubSearch, "topic:ai-agents", "GitHub: ai-agents", showcase: true),
        Entry(SourceType.GithubSearch, "\"built with claude\" in:description,readme", "GitHub: built with Claude", showcase: true),
        Entry(SourceType.GithubSearch, "\"made with claude\" in:description,readme", "GitHub: made with Claude", showcase: true),
        Entry(SourceType.XAccount, "AnthropicAI", "@AnthropicAI"),
        Entry(SourceType.XAccount, "claudeai", "@claudeai"),
        Entry(SourceType.XAccount, "OpenAI", "@OpenAI"),
        Entry(SourceType.XAccount, "GoogleDeepMind", "@GoogleDeepMind"),
        Entry(SourceType.XAccount, "simonw", "@simonw"),
        Entry(
            SourceType.XSearch,
            "(\"built with Claude\" OR \"made with Claude\" OR \"built with Claude Code\") has:links -is:retweet -is:reply",
            "X: built with Claude",
            showcase: true),
    ];

    /// <summary>Aussprache-Startliste (Begriff → Sprechform).</summary>
    public static IReadOnlyList<Pronunciation> Pronunciations { get; } =
    [
        new() { Term = "Claude", Spoken = "Klod" },
        new() { Term = "Anthropic", Spoken = "Anthropik" },
        new() { Term = "GitHub", Spoken = "Gitthab" },
        new() { Term = "MCP", Spoken = "Em Tse Pe" },
    ];

    private static Interest Tile(string name, string description) =>
        new() { Name = name, Description = description, Predefined = true };

    private static Source Entry(SourceType type, string value, string label, bool showcase = false) =>
        new() { Type = type, Value = value, Label = label, IsShowcaseSource = showcase };
}
