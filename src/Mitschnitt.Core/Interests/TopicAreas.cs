using System.Text;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Interests;

/// <summary>
/// Die Themenbereiche der App. Ein Bereich bündelt Kacheln, ein Quellen-Paket und den Blickwinkel, mit dem die Prompts
/// Kandidaten bewerten und Folgen schreiben. Die Prompts selbst nennen kein Fachgebiet; es kommt aus <see cref="Profile"/>.
/// </summary>
public static class TopicAreas
{
    /// <summary>Schlüssel des Bereichs KI.</summary>
    public const string Ki = "ki";

    /// <summary>Schlüssel des Bereichs Tech.</summary>
    public const string Tech = "tech";

    /// <summary>Schlüssel des Bereichs Landwirtschaft.</summary>
    public const string Agrar = "agrar";

    /// <summary>Text für <c>{{profile}}</c>, solange kein Thema ausgewählt ist.</summary>
    public const string EmptyProfile = "(Der Hörer hat noch keine Themen ausgewählt; bewerte nach allgemeinem Neuigkeitswert.)";

    /// <summary>Alle Bereiche in Anzeigereihenfolge.</summary>
    public static IReadOnlyList<TopicArea> All { get; } =
    [
        new(Ki, "KI",
            "Modelle, Agenten und Werkzeuge rund um künstliche Intelligenz.",
            "Der Hörer ist Entwickler und nutzt KI-Werkzeuge täglich. Ihn interessiert, was er selbst ausprobieren oder in eigene Projekte einbauen kann.",
            [
                ("Claude Code und Skills", "Claude Code, Skills, Subagenten, Hooks und Plugins"),
                ("MCP-Server", "Model Context Protocol: neue Server, Clients und Spezifikationen"),
                ("KI-Agenten und Frameworks", "Agentische Systeme, Orchestrierung und Agent-Frameworks"),
                ("Neue Modelle", "Neue Sprachmodelle und Modellversionen großer Anbieter"),
                ("Lokale Modelle", "Modelle, die lokal oder auf eigener Hardware laufen"),
                ("Prompting und Kontext", "Prompting, Kontext-Engineering, Caching und Gedächtnis"),
                ("KI in .NET und C#", "KI-Bibliotheken, SDKs und Beispiele für .NET und C#"),
                ("Web-Entwicklung mit KI", "KI-gestützte Web-Entwicklung, Frontend und Backend"),
                ("Sprach- und Audio-KI", "Sprachsynthese, Spracherkennung, Musik und Audiomodelle"),
                ("Bild- und Video-KI", "Bild- und Videogenerierung sowie -bearbeitung"),
                ("Automatisierung und Workflows", "Automatisierung von Abläufen, Workflow-Werkzeuge und Integrationen"),
                ("Entwicklerwerkzeuge", "Editoren, IDEs, CLIs und Werkzeuge für Entwickler"),
                ("Forschung und Paper", "Wissenschaftliche Arbeiten und Forschungsergebnisse zu KI"),
                ("Sicherheit und Evals", "Sicherheit, Prompt-Injection, Benchmarks und Evaluierung"),
                ("Open-Source-Projekte", "Neue und bemerkenswerte Open-Source-Projekte rund um KI"),
                ("KI-Produkte und Start-ups", "Produkte, Finanzierungen und Start-ups im KI-Umfeld"),
            ],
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
            ]),
        new(Tech, "Tech",
            "Software, Hardware und Netz jenseits von KI.",
            "Der Hörer ist technisch versiert und arbeitet als Softwareentwickler. Ihn interessieren Neuerungen, die seine Arbeit oder seine Geräte betreffen, nicht Börsen- oder Personalmeldungen.",
            [
                ("Programmiersprachen und Frameworks", "Neue Versionen und Entwicklungen bei Sprachen, Laufzeiten und Frameworks"),
                (".NET und C#", "Neuigkeiten zu .NET, C#, ASP.NET und dem Umfeld"),
                ("Web-Plattform", "Browser, Web-Standards, Frontend- und Backend-Technik"),
                ("Cloud und Infrastruktur", "Cloud-Dienste, Container, Betrieb und Hosting"),
                ("IT-Sicherheit", "Sicherheitslücken, Angriffe, Updates und Schutzmaßnahmen"),
                ("Hardware und Chips", "Prozessoren, Grafikkarten, Rechner und Speicher"),
                ("Smartphones und Gadgets", "Neue Geräte, Betriebssysteme und Zubehör"),
                ("Open Source", "Bemerkenswerte Open-Source-Projekte und Entscheidungen in ihren Gemeinschaften"),
                ("Selbst gehostet und Homelab", "Dienste und Werkzeuge für den eigenen Server zu Hause"),
                ("3D-Druck und Maker", "3D-Drucker, Elektronik-Bastelei und Maker-Projekte"),
                ("Netzpolitik und Regulierung", "Gesetze, Urteile und Regeln, die Technik und Netz betreffen"),
                ("Tech-Unternehmen", "Produkte und Strategie großer Technikfirmen"),
            ],
            [
                Entry(SourceType.HnStories, "100", "Hacker News (über 100 Punkte)"),
                Entry(SourceType.Feed, "https://www.heise.de/rss/heise-atom.xml", "heise online"),
                Entry(SourceType.Feed, "https://rss.golem.de/rss.php?feed=ATOM1.0", "Golem.de"),
                Entry(SourceType.Feed, "https://feeds.arstechnica.com/arstechnica/index", "Ars Technica"),
                Entry(SourceType.Feed, "https://www.theverge.com/rss/index.xml", "The Verge"),
                Entry(SourceType.Feed, "https://devblogs.microsoft.com/dotnet/feed/", ".NET Blog"),
                Entry(SourceType.Reddit, "programming", "r/programming"),
                Entry(SourceType.Reddit, "dotnet", "r/dotnet"),
                Entry(SourceType.Reddit, "selfhosted", "r/selfhosted"),
            ]),
        new(Agrar, "Landwirtschaft",
            "Ackerbau, Tierhaltung, Landtechnik, Märkte und Agrarpolitik.",
            "Der Hörer hat mit landwirtschaftlichen Betrieben in Deutschland zu tun. Ihn interessiert, was sich für die Praxis auf dem Betrieb ändert: Technik, Preise, Regeln und Förderung.",
            [
                ("Landtechnik", "Traktoren, Maschinen und Geräte, Neuheiten der Hersteller"),
                ("Smart Farming und Agrarsoftware", "Digitale Werkzeuge, Sensorik, Precision Farming und Betriebssoftware"),
                ("Ackerbau und Pflanzenschutz", "Anbau, Sorten, Düngung und Pflanzenschutz"),
                ("Tierhaltung", "Rind, Schwein, Geflügel: Haltung, Fütterung und Tiergesundheit"),
                ("Milchwirtschaft", "Milchviehhaltung, Melktechnik und Milchmarkt"),
                ("Agrarpolitik und Förderung", "GAP, Bundes- und Landespolitik, Förderprogramme und Anträge"),
                ("Märkte und Preise", "Erzeugerpreise für Getreide, Milch und Fleisch, Betriebsmittelkosten"),
                ("Düngung und Boden", "Düngeverordnung, Bodenfruchtbarkeit und Humus"),
                ("Erneuerbare Energien auf dem Hof", "Biogas, Photovoltaik, Agri-PV und Wind"),
                ("Ökolandbau", "Ökologischer Landbau, Umstellung und Bio-Markt"),
                ("Wetter und Klima", "Witterung, Erntefolgen und Anpassung an den Klimawandel"),
                ("Forst und Jagd", "Waldbau, Holzmarkt und Jagd"),
            ],
            [
                Entry(SourceType.Feed, "https://www.agrarheute.com/rss", "agrarheute"),
                Entry(SourceType.PageWatch, "https://www.topagrar.com/", "top agrar"),
                Entry(SourceType.PageWatch, "https://www.bmleh.de/DE/Home/home_node.html", "Bundeslandwirtschaftsministerium"),
                Entry(SourceType.PageWatch, "https://www.bauernverband.de/pressemitteilungen", "Deutscher Bauernverband"),
                Entry(SourceType.PageWatch, "https://www.dlg.org/de/landwirtschaft/", "DLG Landwirtschaft"),
                Entry(SourceType.Reddit, "farming", "r/farming"),
                Entry(SourceType.Reddit, "agriculture", "r/agriculture"),
            ]),
    ];

    /// <summary>Bereich zum Schlüssel oder null.</summary>
    public static TopicArea? Find(string? key) =>
        string.IsNullOrWhiteSpace(key) ? null : All.FirstOrDefault(a => string.Equals(a.Key, key.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Alle vorgegebenen Kacheln aller Bereiche; keine ist ausgewählt.</summary>
    public static IReadOnlyList<Interest> Tiles() =>
    [
        .. All.SelectMany(area => area.Tiles.Select(tile =>
            new Interest { Name = tile.Name, Description = tile.Description, Predefined = true, Area = area.Key })),
    ];

    /// <summary>
    /// Hörerprofil für die Prompts: je Bereich mit mindestens einem ausgewählten Thema der Blickwinkel und die gewählten
    /// Themen; eigene Themen ohne Bereich stehen am Ende. Abgewählte Themen kommen nicht vor.
    /// </summary>
    public static string Profile(IEnumerable<Interest> interests)
    {
        ArgumentNullException.ThrowIfNull(interests);
        var selected = interests.Where(i => i.Selected).ToList();
        if (selected.Count == 0)
        {
            return EmptyProfile;
        }

        var text = new StringBuilder();
        foreach (var area in All)
        {
            var topics = selected.Where(i => Find(i.Area) == area).ToList();
            if (topics.Count > 0)
            {
                text.Append("- Bereich ").Append(area.Name).Append(": ").Append(area.Audience)
                    .Append(" Gewählte Themen: ").Append(Names(topics)).Append(".\n");
            }
        }

        var other = selected.Where(i => Find(i.Area) is null).ToList();
        if (other.Count > 0)
        {
            text.Append("- Weitere Themen des Hörers: ").Append(Names(other)).Append(".\n");
        }

        return text.ToString().TrimEnd('\n');
    }

    private static string Names(IEnumerable<Interest> topics) => string.Join("; ", topics.Select(t =>
        string.IsNullOrWhiteSpace(t.Description) || t.Predefined
            ? QuoteBlock.Escape(t.Name)
            : $"{QuoteBlock.Escape(t.Name)} ({QuoteBlock.Escape(t.Description)})"));

    private static Source Entry(SourceType type, string value, string label, bool showcase = false) =>
        new() { Type = type, Value = value, Label = label, IsShowcaseSource = showcase };
}
