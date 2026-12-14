using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Quellen für die Oberfläche: Liste mit letztem Abruf, Fehler und Abrufweg, Anlegen und Ändern mit Prüfung je Typ,
/// Ein-/Ausschalten und Löschen. Gesperrtes (<paramref name="blocks"/>, spec.md › FR-056) wird markiert, nicht aus Paketen
/// angelegt und beim Anlegen mit <c>BLOCKED</c> abgewiesen, außer die Eingabe hebt die Sperre auf.
/// Fehler sind <see cref="BridgeException"/> (VALIDATION, NOT_FOUND, CONFLICT, BLOCKED).
/// </summary>
public sealed class SourceCatalog(SourceRepository sources, FindingRepository findings, SourceBlockRepository? blocks = null)
{
    private readonly SourceRepository _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly FindingRepository _findings = findings ?? throw new ArgumentNullException(nameof(findings));
    private readonly SourceBlockRepository? _blocks = blocks;

    /// <summary>Alle Quellen, nach Typ (Reihenfolge von <see cref="SourceType"/>) und Anzeigename.</summary>
    public IReadOnlyList<SourceView> List()
    {
        var paths = _findings.LatestFetchPathBySource();
        var blocklist = SourceBlocklist.Load(_blocks);
        return
        [
            .. _sources.List()
                .OrderBy(s => s.Type)
                .ThenBy(s => s.Label ?? s.Value, StringComparer.CurrentCultureIgnoreCase)
                .Select(s => ToView(s, paths.TryGetValue(s.Id, out var path) ? path : null, blocklist)),
        ];
    }

    /// <summary>Legt eine eingeschaltete Quelle an; eine gesperrte nur mit <see cref="SourceInput.Unblock"/>.</summary>
    /// <exception cref="BridgeException"><c>BLOCKED</c>, wenn eine Sperre die Quelle trifft.</exception>
    public SourceView Add(string? type, SourceInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var sourceType = SourceValidator.ParseType(type);
        var value = SourceValidator.NormalizeValue(sourceType, input.Value);
        EnsureUnique(sourceType, value, exceptId: null);
        EnsureNotBlocked(new Source { Type = sourceType, Value = value }, input.Unblock);
        var source = new Source
        {
            Type = sourceType,
            Value = value,
            Label = SourceValidator.NormalizeLabel(input.Label),
            IsShowcaseSource = input.IsShowcaseSource ?? SourceValidator.DefaultShowcase(sourceType, value),
            Enabled = true,
        };
        var id = _sources.Add(source);
        return ToView(source with { Id = id }, null, SourceBlocklist.Load(_blocks));
    }

    /// <summary>Ändert Wert, Anzeigename und Showcase; ein neuer Wert setzt Cursor und Fehler zurück.</summary>
    /// <exception cref="BridgeException"><c>BLOCKED</c>, wenn eine Sperre den neuen Wert trifft.</exception>
    public SourceView Update(long id, SourceInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var source = Require(id);
        var value = SourceValidator.NormalizeValue(source.Type, input.Value);
        EnsureUnique(source.Type, value, exceptId: id);
        var changed = value != source.Value;
        if (changed || input.Unblock)
        {
            EnsureNotBlocked(source with { Value = value }, input.Unblock);
        }

        var updated = source with
        {
            Value = value,
            Label = SourceValidator.NormalizeLabel(input.Label),
            IsShowcaseSource = input.IsShowcaseSource ?? source.IsShowcaseSource,
            Cursor = changed ? null : source.Cursor,
            LastError = changed ? null : source.LastError,
        };
        _sources.Update(updated);
        return ToView(updated, changed ? null : LatestPath(id), SourceBlocklist.Load(_blocks));
    }

    /// <summary>Schaltet eine Quelle an oder aus.</summary>
    public SourceView SetEnabled(long id, bool enabled)
    {
        var updated = Require(id) with { Enabled = enabled };
        _sources.Update(updated);
        return ToView(updated, LatestPath(id), SourceBlocklist.Load(_blocks));
    }

    /// <summary>Löscht eine Quelle; ihre Fundstücke bleiben ohne Quelle erhalten.</summary>
    public void Delete(long id)
    {
        if (!_sources.Delete(id))
        {
            throw NotFound();
        }
    }

    /// <summary>
    /// Wie viele Quellen des Pakets von <paramref name="area"/> es gibt und wie viele davon noch fehlen; gesperrte zählen
    /// weder mit noch als fehlend.
    /// </summary>
    public (int Total, int Missing) PackState(TopicArea area)
    {
        ArgumentNullException.ThrowIfNull(area);
        var existing = _sources.List();
        var offered = PackSources(area, SourceBlocklist.Load(_blocks));
        return (offered.Count, offered.Count(s => !Exists(existing, s)));
    }

    /// <summary>
    /// Legt die noch fehlenden, nicht gesperrten Quellen aus dem Paket eines Themenbereichs an (eingeschaltet) und gibt
    /// ihre Zahl zurück.
    /// </summary>
    /// <exception cref="BridgeException"><c>VALIDATION</c>, wenn es den Bereich nicht gibt.</exception>
    public int AddPack(string? areaKey)
    {
        var area = TopicAreas.Find(areaKey) ?? throw new BridgeException(BridgeErrorCodes.Validation, "Diesen Themenbereich gibt es nicht.");
        var existing = _sources.List();
        var added = 0;
        foreach (var source in PackSources(area, SourceBlocklist.Load(_blocks)).Where(s => !Exists(existing, s)))
        {
            _sources.Add(source with { Enabled = true });
            added++;
        }

        return added;
    }

    private static List<Source> PackSources(TopicArea area, SourceBlocklist blocklist) =>
        [.. area.Sources.Where(s => !blocklist.IsBlocked(s))];

    private void EnsureNotBlocked(Source source, bool unblock)
    {
        if (_blocks is null)
        {
            return;
        }

        while (SourceBlocklist.Load(_blocks).Match(source) is { } block)
        {
            if (!unblock)
            {
                throw new BridgeException(BridgeErrorCodes.Blocked, $"{SourceBlocklist.Display(block)} ist gesperrt.");
            }

            if (!_blocks.Delete(block.Id))
            {
                return;
            }
        }
    }

    private static bool Exists(IReadOnlyList<Source> existing, Source candidate) =>
        existing.Any(s => s.Type == candidate.Type && string.Equals(s.Value, candidate.Value, StringComparison.OrdinalIgnoreCase));

    /// <summary>Üblicher Abrufweg eines Typs (spec.md › FR-001a, FR-002).</summary>
    public static FetchPath DefaultFetchPath(SourceType type) =>
        type is SourceType.Reddit or SourceType.XAccount or SourceType.XSearch ? FetchPath.WebSearch : FetchPath.Direct;

    private Source Require(long id) => _sources.Get(id) ?? throw NotFound();

    private FetchPath? LatestPath(long id) => _findings.LatestFetchPathBySource().TryGetValue(id, out var path) ? path : null;

    private void EnsureUnique(SourceType type, string value, long? exceptId)
    {
        if (_sources.List().Any(s => s.Type == type && s.Id != exceptId && string.Equals(s.Value, value, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Diese Quelle gibt es schon.");
        }
    }

    private static BridgeException NotFound() => new(BridgeErrorCodes.NotFound, "Diese Quelle gibt es nicht mehr.");

    private static SourceView ToView(Source source, FetchPath? lastPath, SourceBlocklist blocklist) => new()
    {
        Id = source.Id,
        Type = DbValue.FromEnum(source.Type),
        Value = source.Value,
        Label = source.Label,
        IsShowcaseSource = source.IsShowcaseSource,
        Enabled = source.Enabled,
        LastFetchedAt = source.LastFetchedAt,
        LastError = source.LastError,
        FetchPath = DbValue.FromEnum(DefaultFetchPath(source.Type)),
        LastFetchPath = lastPath is { } path ? DbValue.FromEnum(path) : null,
        Blocked = blocklist.IsBlocked(source),
    };
}
