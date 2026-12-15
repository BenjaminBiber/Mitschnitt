namespace Mitschnitt.Core.Interests;

/// <summary>
/// Vorlagen für Themenkanäle: Name, Blickwinkel und Kacheln. Sie wirken nur beim Anlegen eines Kanals (Seeder,
/// <c>ChannelCatalog</c>) und ordnen ihm über seinen Vorlagenschlüssel den Themenkatalog <c>source-catalog.json</c> zu
/// (<see cref="SourceCatalogData"/>). Was zur Laufzeit gilt, steht in der Tabelle <c>channels</c>.
/// </summary>
public static class TopicAreas
{
    /// <summary>Schlüssel des Bereichs KI.</summary>
    public const string Ki = "ki";

    /// <summary>Schlüssel des Bereichs Tech.</summary>
    public const string Tech = "tech";

    /// <summary>Schlüssel des Bereichs Landwirtschaft.</summary>
    public const string Agrar = "agrar";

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
            ]),
    ];

    /// <summary>Bereich zum Schlüssel oder null.</summary>
    public static TopicArea? Find(string? key) =>
        string.IsNullOrWhiteSpace(key) ? null : All.FirstOrDefault(a => string.Equals(a.Key, key.Trim(), StringComparison.OrdinalIgnoreCase));
}
