using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Mitschnitt.Core.Settings;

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

    // Für Eingaben von außen: null in Feldern ohne „?“ (z. B. "schedule": null) ist ein Fehler statt eines späteren Absturzes.
    private static readonly JsonSerializerOptions _strictJsonOptions = new(_jsonOptions) { RespectNullableAnnotations = true };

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

    /// <summary>Einstellungen als JSON-Objekt im Format von <c>settings.json</c> (Enums als Text), z. B. für die Bridge.</summary>
    public static JsonObject ToJson(AppSettings settings)
    {
        return JsonSerializer.SerializeToNode(settings, _jsonOptions)!.AsObject();
    }

    /// <summary>
    /// Liest Einstellungen oder einen Teil davon (z. B. <see cref="SpeechSettings"/>) im Format von <c>settings.json</c>;
    /// fehlende Felder bekommen ihre Defaults.
    /// </summary>
    /// <exception cref="JsonException">Ein Feld hat den falschen Typ oder einen unbekannten Wert.</exception>
    public static T FromJson<T>(JsonElement json)
        where T : class
    {
        return json.Deserialize<T>(_strictJsonOptions) ?? throw new JsonException("Einstellungen fehlen.");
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
