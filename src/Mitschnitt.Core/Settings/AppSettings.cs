namespace Mitschnitt.Core.Settings;

/// <summary>Inhalt von <c>settings.json</c> (Schema: contracts/settings.schema.json).</summary>
public sealed record AppSettings
{
    /// <summary>Aktuelle Schema-Version der Einstellungsdatei.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Schema-Version der Datei.</summary>
    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>Hauptschalter.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Mit Windows starten.</summary>
    public bool Autostart { get; init; } = true;

    /// <summary>Einrichtung abgeschlossen.</summary>
    public bool OnboardingCompleted { get; init; }

    /// <summary>Kassette und Spieler als 3D-Modell; aus heißt flache 2D-Kassetten ohne WebGL, für schwächere Rechner.</summary>
    public bool Cassette3d { get; init; } = true;

    /// <summary>Material-Ansicht: Kassette und Spieler in 3D mit Farbe und Licht statt als reine Tintenzeichnung.</summary>
    public bool MaterialMode { get; init; }

    /// <summary>Zeitplan der Folgen.</summary>
    public ScheduleSettings Schedule { get; init; } = new();

    /// <summary>Höchstalter von Neuigkeiten in Tagen (1–30).</summary>
    public int FreshnessDays { get; init; } = 7;

    /// <summary>Höchstzahl Themen je Folge (1–10).</summary>
    public int MaxTopics { get; init; } = 6;

    /// <summary>Plätze für Projekt-Vorstellungen (0–10, höchstens <see cref="MaxTopics"/>).</summary>
    public int ShowcaseSlots { get; init; } = 2;

    /// <summary>
    /// Altbestand aus der Zeit vor den Themenkanälen: Wichtigkeit je Vorlage. <c>ChannelPriorityImport</c> übernimmt sie
    /// einmalig nach <c>channels.priority</c>; danach wertet sie nichts mehr aus.
    /// </summary>
    public Dictionary<string, AreaPriority> AreaPriorities { get; init; } = [];

    /// <summary>Mindestpunktzahl (0–100).</summary>
    public int MinScore { get; init; } = 60;

    /// <summary>Höchstlänge des Dialogs in Sekunden (60–1200).</summary>
    public int MaxDialogueSeconds { get; init; } = 360;

    /// <summary>Höchstlänge des Abschlusses in Sekunden (0–180).</summary>
    public int MaxClosingSeconds { get; init; } = 60;

    /// <summary>Höchstzahl Zeichen je Folge (500–20000).</summary>
    public int MaxEpisodeChars { get; init; } = 6200;

    /// <summary>Höchstzahl der Kurzmeldungen je Kanal und Folge (0–10).</summary>
    public int MaxBriefs { get; init; } = 3;

    /// <summary>Überblick je Kanal.</summary>
    public OverviewSettings Overview { get; init; } = new();

    /// <summary>Modelle je Schritt.</summary>
    public ModelSettings Models { get; init; } = new();

    /// <summary>Aufruf des <c>claude</c>-Prozesses.</summary>
    public ClaudeSettings Claude { get; init; } = new();

    /// <summary>Sprachausgabe.</summary>
    public SpeechSettings Speech { get; init; } = new();

    /// <summary>Ausgabeordner für die MP3-Kopie; leer heißt kein Export.</summary>
    public string? OutputFolder { get; init; }

    /// <summary>Kostengrenzen.</summary>
    public LimitSettings Limits { get; init; } = new();

    /// <summary>Grenzen für die X-API.</summary>
    public XApiSettings XApi { get; init; } = new();

    /// <summary>Zustellung über Telegram.</summary>
    public TelegramSettings Telegram { get; init; } = new();
}
