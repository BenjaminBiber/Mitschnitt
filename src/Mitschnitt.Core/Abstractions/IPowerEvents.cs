namespace Mitschnitt.Core.Abstractions;

/// <summary>Energie- und Sitzungsereignisse, nach denen der Zeitplan neu prüft (research.md › Zeitplan).</summary>
public interface IPowerEvents
{
    /// <summary>Rechner ist aus dem Ruhezustand zurück oder die Sitzung wurde entsperrt bzw. angemeldet.</summary>
    event EventHandler? Resumed;

    /// <summary>Rechner geht in den Ruhezustand.</summary>
    event EventHandler? Suspending;
}
