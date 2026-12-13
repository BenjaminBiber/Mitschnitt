using System.Text.Json.Nodes;

namespace Mitschnitt.Core.Settings;

/// <summary>Hebt ältere Fassungen von <c>settings.json</c> auf <see cref="AppSettings.CurrentSchemaVersion"/>.</summary>
public static class SettingsMigrations
{
    /// <summary>
    /// Migriert das JSON-Objekt an Ort und Stelle. Fehlt <c>schemaVersion</c>, gilt Version 1.
    /// </summary>
    /// <exception cref="InvalidDataException">Die Version ist unbekannt oder neuer als diese App.</exception>
    public static void Migrate(JsonObject root)
    {
        var version = root["schemaVersion"]?.GetValue<int>() ?? 1;
        if (version < 1 || version > AppSettings.CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Unbekannte Schema-Version {version} in settings.json.");
        }

        // Künftige Schritte: while (version < Current) { ...; version++; }
        root["schemaVersion"] = AppSettings.CurrentSchemaVersion;
    }
}
