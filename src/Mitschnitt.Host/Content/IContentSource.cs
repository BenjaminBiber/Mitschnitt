namespace Mitschnitt.Host.Content;

/// <summary>
/// Inhaltsquelle der Hülle (docs/plan-mac-windows.md › 3.2): liefert <c>wwwroot</c> und den Medienordner unter einer
/// Adresse aus, die das WebView laden kann. Startet erst, wenn das Fenster zum ersten Mal geöffnet wird, und läuft dann
/// bis zum Beenden.
/// </summary>
public interface IContentSource : IAsyncDisposable
{
    /// <summary>Ursprung der Oberfläche, z. B. <c>http://127.0.0.1:52123</c>; erst nach <see cref="StartAsync"/> gültig.</summary>
    Uri Origin { get; }

    /// <summary>Startseite, die das WebView lädt (mit Zugangskennzeichen); erst nach <see cref="StartAsync"/> gültig.</summary>
    Uri StartUrl { get; }

    /// <summary>Basis der Medienadressen für <see cref="Core.Episodes.MediaUrl.UseBase"/>.</summary>
    string MediaBase { get; }

    /// <summary>Ob die Quelle läuft.</summary>
    bool IsStarted { get; }

    /// <summary>Startet die Quelle; ein zweiter Aufruf tut nichts.</summary>
    Task StartAsync(CancellationToken cancellationToken);
}
