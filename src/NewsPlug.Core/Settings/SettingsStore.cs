using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace NewsPlug.Core.Settings;

/// <summary>
/// Liest und schreibt <c>settings.json</c>. Geschrieben wird atomar über eine temporäre Datei;
/// die vorige Fassung bleibt als <c>settings.json.bak</c> erhalten.
/// </summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _path;

    /// <summary>Erzeugt den Speicher für die angegebene Datei.</summary>
    public SettingsStore(string path)
    {
        _path = path;
    }

    /// <summary>Pfad der Sicherungskopie.</summary>
    public string BackupPath => _path + ".bak";

    /// <summary>
    /// Lädt die Einstellungen. Fehlt die Datei, gelten die Defaults. Ist sie unlesbar,
    /// wird die Sicherungskopie verwendet.
    /// </summary>
    /// <exception cref="InvalidDataException">Weder Datei noch Sicherungskopie sind lesbar.</exception>
    public AppSettings Load()
    {
        if (!File.Exists(_path))
        {
            return File.Exists(BackupPath) ? Read(BackupPath) : new AppSettings();
        }

        try
        {
            return Read(_path);
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or InvalidOperationException or FormatException)
        {
            if (!File.Exists(BackupPath))
            {
                throw new InvalidDataException("settings.json ist unlesbar und es gibt keine Sicherungskopie.", ex);
            }

            return Read(BackupPath);
        }
    }

    /// <summary>Speichert die Einstellungen atomar und behält die vorige Fassung als <c>.bak</c>.</summary>
    public void Save(AppSettings settings)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(_path));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = _path + ".tmp";
        var json = JsonSerializer.Serialize(settings with { SchemaVersion = AppSettings.CurrentSchemaVersion }, _jsonOptions);
        File.WriteAllText(tempPath, json);

        if (File.Exists(_path))
        {
            File.Replace(tempPath, _path, BackupPath);
        }
        else
        {
            File.Move(tempPath, _path);
        }
    }

    private static AppSettings Read(string path)
    {
        var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject
            ?? throw new InvalidDataException($"{path} enthält kein JSON-Objekt.");
        SettingsMigrations.Migrate(root);
        return root.Deserialize<AppSettings>(_jsonOptions)
            ?? throw new InvalidDataException($"{path} ist leer.");
    }
}
