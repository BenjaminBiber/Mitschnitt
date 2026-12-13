namespace Mitschnitt.Core.Updates;

/// <summary>Zugriff auf die Release-Quelle und den Installer (Velopack mit GitHub Releases).</summary>
public interface IUpdateClient
{
    /// <summary><c>true</c>, wenn die App über den Installer läuft; nur dann sind Updates möglich.</summary>
    bool IsInstalled { get; }

    /// <summary>Fragt die Quelle nach einer neueren Version; <c>null</c>, wenn die App aktuell ist.</summary>
    Task<AvailableUpdate?> CheckAsync(CancellationToken cancellationToken);

    /// <summary>Lädt die gefundene Version herunter und meldet den Fortschritt in Prozent.</summary>
    Task DownloadAsync(AvailableUpdate update, Action<int> progress,CancellationToken cancellationToken);

    /// <summary>Beendet die App, installiert das geladene Update und startet die App neu.</summary>
    void ApplyAndRestart();
}
