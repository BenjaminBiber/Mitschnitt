namespace Mitschnitt.Host.Abstractions;

/// <summary>Zeigt eine Datei im Dateimanager des Systems (Explorer, Finder).</summary>
public interface IFileRevealer
{
    /// <summary>
    /// Öffnet den Dateimanager und markiert <paramref name="path"/>; ist es ein Ordner oder fehlt die Datei, öffnet er
    /// den Ordner.
    /// </summary>
    /// <exception cref="InvalidOperationException">Der Dateimanager ließ sich nicht öffnen.</exception>
    void Reveal(string path);
}
