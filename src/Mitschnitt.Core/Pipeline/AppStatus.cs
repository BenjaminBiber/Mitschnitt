using Mitschnitt.Core.Episodes;
using Mitschnitt.Core.Overview;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Core.Pipeline;

/// <summary>Antwort von <c>status.get</c>: Grundlage der Kopfzeile und der Übersicht (contracts/webview-bridge.md › Status).</summary>
public sealed record AppStatus
{
    /// <summary>Hauptschalter „Mitschnitt aktiv“.</summary>
    public required bool Enabled { get; init; }

    /// <summary>Ersteinrichtung abgeschlossen.</summary>
    public required bool OnboardingCompleted { get; init; }

    /// <summary>Nächster Termin; null, solange kein Zeitplan bekannt ist oder der Hauptschalter aus ist.</summary>
    public DateTimeOffset? NextRunAt { get; init; }

    /// <summary>Laufender oder pausierter Lauf mit aktuellem Schritt, sonst null.</summary>
    public RunProgressPayload? ActiveRun { get; init; }

    /// <summary>Zuletzt begonnener Podcast-Lauf oder null.</summary>
    public LastRunInfo? LastRun { get; init; }

    /// <summary>Neueste Folge oder null.</summary>
    public EpisodeSummary? LatestEpisode { get; init; }

    /// <summary>Monatsverbrauch oder null, wenn er nicht ermittelt werden kann.</summary>
    public MonthUsageInfo? Usage { get; init; }

    /// <summary>Anzahl offener Tipps.</summary>
    public int OpenTips { get; init; }

    /// <summary>Zahl der aktiven Kanäle; ohne einen sammelt kein Lauf etwas.</summary>
    public int ActiveChannels { get; init; }

    /// <summary>Stand des Überblicks oder null, wenn er nicht ermittelt werden kann.</summary>
    public OverviewStatus? Overview { get; init; }
}
