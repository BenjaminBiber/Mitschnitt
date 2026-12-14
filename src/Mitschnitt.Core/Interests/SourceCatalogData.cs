using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Interests;

/// <summary>
/// Der Themenkatalog: vorgeschlagene Quellen je Themenbereich und Kachel aus der eingebetteten Datei
/// <c>Interests/source-catalog.json</c> (research.md › R16). Beim Laden wird geprüft: bekannter Bereich und bekannte
/// Kacheln, gültiger Typ, Wert besteht <see cref="SourceValidator"/> unverändert, keine Dublette je Bereich und jede
/// Kachel aus <see cref="TopicAreas"/> hat mindestens einen eigenen Eintrag. Fehler sind <see cref="InvalidDataException"/>.
/// </summary>
public sealed class SourceCatalogData
{
    private const string ResourceName = "Mitschnitt.Core.Interests.source-catalog.json";

    private static readonly Lazy<SourceCatalogData> _default = new(LoadEmbedded);

    private SourceCatalogData(int version, IReadOnlyList<CatalogEntry> entries)
    {
        Version = version;
        Entries = entries;
    }

    /// <summary>Der eingebettete Katalog.</summary>
    public static SourceCatalogData Default => _default.Value;

    /// <summary>Versionsnummer der Datei.</summary>
    public int Version { get; }

    /// <summary>Alle Einträge in Dateireihenfolge.</summary>
    public IReadOnlyList<CatalogEntry> Entries { get; }

    /// <summary>Liest und prüft einen Katalog aus JSON.</summary>
    /// <param name="json">Inhalt der Datei.</param>
    /// <param name="requireAllTiles">Jede Kachel aus <see cref="TopicAreas"/> braucht einen eigenen Eintrag.</param>
    /// <exception cref="InvalidDataException">Aufbau oder Inhalt ungültig; die Meldung nennt den Eintrag.</exception>
    public static SourceCatalogData Parse(string json, bool requireAllTiles = true)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Themenkatalog ist kein gültiges JSON: {ex.Message}", ex);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("version", out var versionElement) || !versionElement.TryGetInt32(out var version) || version < 1)
            {
                throw new InvalidDataException("Themenkatalog: „version“ fehlt oder ist keine positive Zahl.");
            }

            if (!root.TryGetProperty("entries", out var items) || items.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidDataException("Themenkatalog: „entries“ fehlt oder ist keine Liste.");
            }

            var entries = new List<CatalogEntry>();
            var index = 0;
            foreach (var item in items.EnumerateArray())
            {
                entries.Add(ReadEntry(item, index++));
            }

            Validate(entries, requireAllTiles);
            return new SourceCatalogData(version, entries);
        }
    }

    /// <summary>Einträge eines Bereichs.</summary>
    public IEnumerable<CatalogEntry> ForArea(string areaKey) =>
        Entries.Where(e => string.Equals(e.Area, areaKey, StringComparison.OrdinalIgnoreCase));

    private static SourceCatalogData LoadEmbedded()
    {
        using var stream = typeof(SourceCatalogData).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException($"Eingebettete Ressource {ResourceName} fehlt.");
        using var reader = new StreamReader(stream);
        return Parse(reader.ReadToEnd());
    }

    private static CatalogEntry ReadEntry(JsonElement item, int index)
    {
        string Where() => $"Themenkatalog, Eintrag {index + 1}";

        if (item.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"{Where()}: kein Objekt.");
        }

        string Text(string name)
        {
            if (!item.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
            {
                throw new InvalidDataException($"{Where()}: „{name}“ fehlt oder ist leer.");
            }

            return value.GetString()!.Trim();
        }

        bool Flag(string name) => item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

        var areaKey = Text("area");
        var area = TopicAreas.Find(areaKey) ?? throw new InvalidDataException($"{Where()}: unbekannter Bereich „{areaKey}“.");

        SourceType type;
        try
        {
            type = SourceValidator.ParseType(Text("type"));
        }
        catch (BridgeException)
        {
            throw new InvalidDataException($"{Where()}: unbekannter Typ „{Text("type")}“.");
        }

        var value = Text("value");
        string normalized;
        try
        {
            normalized = SourceValidator.NormalizeValue(type, value);
        }
        catch (BridgeException ex)
        {
            throw new InvalidDataException($"{Where()} ({value}): {ex.Message}");
        }

        if (normalized != value)
        {
            throw new InvalidDataException($"{Where()}: Wert „{value}“ bitte in der bereinigten Form „{normalized}“ eintragen.");
        }

        var tiles = new List<string>();
        if (item.TryGetProperty("tiles", out var tileList))
        {
            if (tileList.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidDataException($"{Where()}: „tiles“ ist keine Liste.");
            }

            foreach (var tile in tileList.EnumerateArray())
            {
                var name = tile.ValueKind == JsonValueKind.String ? tile.GetString()?.Trim() : null;
                var known = area.Tiles.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase)).Name
                    ?? throw new InvalidDataException($"{Where()}: Kachel „{name}“ gibt es im Bereich {area.Name} nicht.");
                if (!tiles.Contains(known))
                {
                    tiles.Add(known);
                }
            }
        }

        var accessText = Text("access");
        var access = accessText.ToLowerInvariant() switch
        {
            "free" => SourceAccess.Free,
            "partial" => SourceAccess.Partial,
            "paid" => SourceAccess.Paid,
            _ => throw new InvalidDataException($"{Where()}: „access“ muss free, partial oder paid sein."),
        };

        return new CatalogEntry
        {
            Area = area.Key,
            Tiles = tiles,
            Type = type,
            Value = value,
            Label = Text("label"),
            Access = access,
            Reason = Text("reason"),
            Showcase = Flag("showcase"),
            Checked = Flag("checked"),
        };
    }

    private static void Validate(IReadOnlyList<CatalogEntry> entries, bool requireAllTiles)
    {
        var duplicate = entries
            .GroupBy(e => (e.Area, SourceKey.Of(e.Type, e.Value)))
            .FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            var first = duplicate.First();
            throw new InvalidDataException($"Themenkatalog: „{first.Label}“ ({first.Value}) steht im Bereich {first.Area} doppelt.");
        }

        if (!requireAllTiles)
        {
            return;
        }

        foreach (var area in TopicAreas.All)
        {
            foreach (var tile in area.Tiles)
            {
                if (!entries.Any(e => e.Area == area.Key && e.Tiles.Contains(tile.Name)))
                {
                    throw new InvalidDataException($"Themenkatalog: Kachel „{tile.Name}“ ({area.Name}) hat keinen Vorschlag.");
                }
            }
        }
    }
}
