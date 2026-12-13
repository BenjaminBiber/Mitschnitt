namespace Mitschnitt.Core.Hosting;

/// <summary>Befehl, den ein zweiter Start an die laufende Instanz schickt.</summary>
public enum InstanceCommand
{
    /// <summary>Hauptfenster zeigen und in den Vordergrund holen.</summary>
    Show,

    /// <summary>Lauf sofort starten (<c>--run-now</c>).</summary>
    RunNow,
}
