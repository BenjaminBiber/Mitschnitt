namespace Mitschnitt.Core.Hosting;

/// <summary>
/// Ordner und Dateien der App (plan.md › Storage): unter Windows <c>%AppData%\Mitschnitt</c>, auf dem Mac
/// <c>~/Library/Application Support/Mitschnitt</c> (beides liefert <see cref="Environment.SpecialFolder.ApplicationData"/>).
/// </summary>
public sealed class AppPaths
{
    /// <summary>Früherer Name des Datenordners.</summary>
    public const string LegacyFolderName = "NewsPlug";

    /// <summary>Früherer Name der Datenbankdatei.</summary>
    public const string LegacyDatabaseName = "newsplug.db";

    /// <summary>Pfade unterhalb von <paramref name="root"/>.</summary>
    public AppPaths(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        Root = root;
    }

    /// <summary>Datenordner, Standard <c>%AppData%\Mitschnitt</c> bzw. <c>~/Library/Application Support/Mitschnitt</c>.</summary>
    public string Root { get; }

    /// <summary>Serilog-Dateien.</summary>
    public string Logs =>Path.Combine(Root, "logs");

    /// <summary>Audio der Folgen; in der Oberfläche unter der Medienadresse der Hülle (<see cref="Episodes.MediaUrl"/>).</summary>
    public string Media => Path.Combine(Root, "media");

    /// <summary>Arbeitsordner der <c>claude</c>-Aufrufe.</summary>
    public string Work => Path.Combine(Root, "work");

    /// <summary>Benutzerdatenordner des WebView (WebView2 unter Windows).</summary>
    public string WebView => Path.Combine(Root, "webview");

    /// <summary>Einstellungsdatei.</summary>
    public string Settings => Path.Combine(Root, "settings.json");

    /// <summary>SQLite-Datenbank.</summary>
    public string Database => Path.Combine(Root, "mitschnitt.db");

    /// <summary>DPAPI-verschlüsselte Schlüssel (nur Windows; auf dem Mac liegen sie im Schlüsselbund).</summary>
    public string Secrets =>Path.Combine(Root, "secrets.dat");

    /// <summary>Pfade für den angemeldeten Nutzer.</summary>
    public static AppPaths ForCurrentUser()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return new AppPaths(Path.Combine(appData, "Mitschnitt"));
    }

    /// <summary>Datenordner aus der Zeit, als die App technisch noch „NewsPlug“ hieß.</summary>
    public static string LegacyRootForCurrentUser()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, LegacyFolderName);
    }

    /// <summary>
    /// Übernimmt einen Datenordner des Vorgängers: verschiebt <paramref name="legacyRoot"/> nach <see cref="Root"/>,
    /// solange dort noch nichts liegt, und benennt die Datenbank um. Liefert true, wenn etwas übernommen wurde.
    /// Hält der Vorgänger die Dateien noch offen, wirft der Aufruf <see cref="IOException"/>.
    /// </summary>
    public bool AdoptLegacy(string legacyRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(legacyRoot);
        var adopted = false;
        if (Directory.Exists(legacyRoot) && !Directory.Exists(Root))
        {
            Directory.Move(legacyRoot, Root);
            adopted = true;
        }

        if (!Directory.Exists(Root))
        {
            return adopted;
        }

        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var legacy = Path.Combine(Root, LegacyDatabaseName + suffix);
            var current = Database + suffix;
            if (File.Exists(legacy) && !File.Exists(current))
            {
                File.Move(legacy, current);
                adopted = true;
            }
        }

        return adopted;
    }

    /// <summary>
    /// Start-Reihenfolge für den Datenordner: erst den Vorgänger aus <paramref name="legacyRoot"/> übernehmen (falls
    /// angegeben), dann die Ordner anlegen. Umgekehrt fände <see cref="AdoptLegacy"/> schon einen Datenordner vor und
    /// übernähme nichts. Liefert true, wenn etwas übernommen wurde.
    /// </summary>
    /// <exception cref="IOException">Der Vorgänger hält seine Dateien noch offen.</exception>
    public bool Prepare(string? legacyRoot)
    {
        var adopted = legacyRoot is not null && AdoptLegacy(legacyRoot);
        EnsureCreated();
        return adopted;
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
