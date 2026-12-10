namespace NewsPlug.Core.Hosting;

/// <summary>Ordner und Dateien der App unter <c>%AppData%\NewsPlug</c> (plan.md › Storage).</summary>
public sealed class AppPaths
{
    /// <summary>Pfade unterhalb von <paramref name="root"/>.</summary>
    public AppPaths(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = root;
    }

    /// <summary>Datenordner, Standard <c>%AppData%\NewsPlug</c>.</summary>
    public string Root { get; }

    /// <summary>Serilog-Dateien.</summary>
    public string Logs =>Path.Combine(Root, "logs");

    /// <summary>Audio der Folgen; in der Oberfläche unter <c>https://media.newsplug.invalid/</c>.</summary>
    public string Media => Path.Combine(Root, "media");

    /// <summary>Arbeitsordner der <c>claude</c>-Aufrufe.</summary>
    public string Work => Path.Combine(Root, "work");

    /// <summary>Benutzerdatenordner der WebView2.</summary>
    public string WebView => Path.Combine(Root, "webview");

    /// <summary>Einstellungsdatei.</summary>
    public string Settings => Path.Combine(Root, "settings.json");

    /// <summary>SQLite-Datenbank.</summary>
    public string Database => Path.Combine(Root, "newsplug.db");

    /// <summary>DPAPI-verschlüsselte Schlüssel.</summary>
    public string Secrets =>Path.Combine(Root, "secrets.dat");

    /// <summary>Pfade für den angemeldeten Nutzer.</summary>
    public static AppPaths ForCurrentUser()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return new AppPaths(Path.Combine(appData, "NewsPlug"));
    }

    /// <summary>Legt alle Ordner an, die beim Start vorhanden sein müssen.</summary>
    public void EnsureCreated()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(Logs);
        Directory.CreateDirectory(Media);
        Directory.CreateDirectory(Work);
        Directory.CreateDirectory(WebView);
    }
}
