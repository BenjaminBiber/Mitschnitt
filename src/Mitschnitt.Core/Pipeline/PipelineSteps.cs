namespace Mitschnitt.Core.Pipeline;

/// <summary>Namen und Reihenfolge der Schritte (contracts/pipeline-schritte.md); Wert von <c>run_steps.step</c>.</summary>
public static class PipelineSteps
{
    /// <summary>0 – Vorprüfung: Claude, Netz, Onboarding, Hauptschalter.</summary>
    public const string Precheck = "PRECHECK";

    /// <summary>1 – Direkt abgefragte Quellen.</summary>
    public const string CollectDirect = "COLLECT_DIRECT";

    /// <summary>2 – Reddit und X über die Websuche.</summary>
    public const string CollectWeb = "COLLECT_WEB";

    /// <summary>3 – X-API als Ersatz je Quelle.</summary>
    public const string CollectXApi = "COLLECT_X_API";

    /// <summary>4 – Fundstücke zu Kandidaten zusammenführen.</summary>
    public const string Merge = "MERGE";

    /// <summary>5 – Vorbewertung.</summary>
    public const string Prefilter = "PREFILTER";

    /// <summary>6 – Auswahl der Themen.</summary>
    public const string Select = "SELECT";

    /// <summary>7 – Analyse je Thema.</summary>
    public const string Analyze = "ANALYZE";

    /// <summary>8 – Vorschläge für Projekte.</summary>
    public const string Suggest = "SUGGEST";

    /// <summary>9 – Skript.</summary>
    public const string Script = "SCRIPT";

    /// <summary>10 – Vertonung.</summary>
    public const string Speech = "SPEECH";

    /// <summary>11 – Abschluss: Status, Export, Benachrichtigung.</summary>
    public const string Finalize = "FINALIZE";

    /// <summary>Alle Schritte in Ausführungsreihenfolge.</summary>
    public static IReadOnlyList<string> Order { get; } =
    [
        Precheck, CollectDirect, CollectWeb, CollectXApi, Merge, Prefilter, Select, Analyze, Suggest, Script, Speech, Finalize,
    ];
}
