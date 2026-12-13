namespace Mitschnitt.Core.Settings;

/// <summary>Modell je Verarbeitungsschritt.</summary>
public sealed record ModelSettings
{
    /// <summary>Vorfilter.</summary>
    public string Prefilter { get; init; } = "haiku";

    /// <summary>Websuche.</summary>
    public string WebSearch { get; init; } = "sonnet";

    /// <summary>Analyse der Quellen.</summary>
    public string Analyze { get; init; } = "sonnet";

    /// <summary>Vorschläge.</summary>
    public string Suggest { get; init; } = "sonnet";

    /// <summary>Briefing.</summary>
    public string Brief { get; init; } = "sonnet";

    /// <summary>Skript der Folge.</summary>
    public string Script { get; init; } = "opus";
}
