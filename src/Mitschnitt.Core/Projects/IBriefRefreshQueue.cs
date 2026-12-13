namespace Mitschnitt.Core.Projects;

/// <summary>Nimmt Wünsche zur Aktualisierung eines Steckbriefs entgegen; abgearbeitet wird im Hintergrund.</summary>
public interface IBriefRefreshQueue
{
    /// <summary>Fordert die Aktualisierung an; <paramref name="force"/> erzwingt einen Claude-Aufruf auch ohne Änderung.</summary>
    void Request(long projectId, bool force = false);
}
