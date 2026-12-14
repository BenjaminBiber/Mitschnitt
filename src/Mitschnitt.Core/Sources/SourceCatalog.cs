using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Quellen für die Oberfläche: Liste mit letztem Abruf, Fehler und Abrufweg, Anlegen und Ändern mit Prüfung je Typ,
/// Ein-/Ausschalten und Löschen. Fehler sind <see cref="BridgeException"/> (VALIDATION, NOT_FOUND, CONFLICT).
/// </summary>
public sealed class SourceCatalog(SourceRepository sources, FindingRepository findings)
{
    private readonly SourceRepository _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly FindingRepository _findings = findings ?? throw new ArgumentNullException(nameof(findings));

    /// <summary>Alle Quellen, nach Typ (Reihenfolge von <see cref="SourceType"/>) und Anzeigename.</summary>
    public IReadOnlyList<SourceView> List()
    {
        var paths = _findings.LatestFetchPathBySource();
        return
        [
            .. _sources.List()
                .OrderBy(s => s.Type)
                .ThenBy(s => s.Label ?? s.Value, StringComparer.CurrentCultureIgnoreCase)
                .Select(s => ToView(s, paths.TryGetValue(s.Id, out var path) ? path : null)),
        ];
    }

    /// <summary>Legt eine eingeschaltete Quelle an.</summary>
    public SourceView Add(string? type, SourceInput input)
    {
        var sourceType = SourceValidator.ParseType(type);
        var value = SourceValidator.NormalizeValue(sourceType, input.Value);
        EnsureUnique(sourceType, value, exceptId: null);
        var source = new Source
        {
            Type = sourceType,
            Value = value,
            Label = SourceValidator.NormalizeLabel(input.Label),
            IsShowcaseSource = input.IsShowcaseSource ?? SourceValidator.DefaultShowcase(sourceType, value),
            Enabled = true,
        };
        var id = _sources.Add(source);
        return ToView(source with { Id = id }, null);
    }

    /// <summary>Ändert Wert, Anzeigename und Showcase; ein neuer Wert setzt Cursor und Fehler zurück.</summary>
    public SourceView Update(long id, SourceInput input)
    {
        var source = Require(id);
        var value = SourceValidator.NormalizeValue(source.Type, input.Value);
        EnsureUnique(source.Type, value, exceptId: id);
        var changed = value != source.Value;
        var updated = source with
        {
            Value = value,
            Label = SourceValidator.NormalizeLabel(input.Label),
            IsShowcaseSource = input.IsShowcaseSource ?? source.IsShowcaseSource,
            Cursor = changed ? null : source.Cursor,
            LastError = changed ? null : source.LastError,
        };
        _sources.Update(updated);
        return ToView(updated, changed ? null : LatestPath(id));
    }

    /// <summary>Schaltet eine Quelle an oder aus.</summary>
    public SourceView SetEnabled(long id, bool enabled)
    {
        var updated = Require(id) with { Enabled = enabled };
        _sources.Update(updated);
        return ToView(updated, LatestPath(id));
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
    /// Legt mehrere Quellen an (eingeschaltet), z. B. übernommene Vorschläge. Jeder Wert wird erst geprüft und bereinigt;
    /// ist einer ungültig, wird nichts angelegt. Schon vorhandene Quellen und Dubletten innerhalb der Anfrage werden
    /// übersprungen (Vergleich über <see cref="SourceKey"/>).
    /// </summary>
    /// <exception cref="BridgeException"><c>VALIDATION</c> mit dem Namen des ungültigen Eintrags.</exception>
    public AddManyResult AddMany(IEnumerable<SourceCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var prepared = new List<Source>();
        foreach (var candidate in candidates)
        {
            try
            {
                var type = SourceValidator.ParseType(candidate.Type);
                var value = SourceValidator.NormalizeValue(type, candidate.Value);
                prepared.Add(new Source
                {
                    Type = type,
                    Value = value,
                    Label = SourceValidator.NormalizeLabel(candidate.Label),
                    IsShowcaseSource = candidate.IsShowcaseSource ?? SourceValidator.DefaultShowcase(type, value),
                    Enabled = true,
                });
            }
            catch (BridgeException ex)
            {
                var name = string.IsNullOrWhiteSpace(candidate.Label) ? candidate.Value : candidate.Label;
                throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“: {ex.Message}");
            }
        }

        var seen = _sources.List().Select(SourceKey.Of).ToHashSet();
        var added = 0;
        foreach (var source in prepared)
        {
            if (seen.Add(SourceKey.Of(source)))
            {
                _sources.Add(source);
                added++;
            }
        }

        return new AddManyResult(added, prepared.Count - added);
    }

    /// <summary>Üblicher Abrufweg eines Typs (spec.md › FR-001a, FR-002).</summary>
    public static FetchPath DefaultFetchPath(SourceType type) =>
        type is SourceType.Reddit or SourceType.XAccount or SourceType.XSearch ? FetchPath.WebSearch : FetchPath.Direct;

    private Source Require(long id) => _sources.Get(id) ?? throw NotFound();

    private FetchPath? LatestPath(long id) => _findings.LatestFetchPathBySource().TryGetValue(id, out var path) ? path : null;

    private void EnsureUnique(SourceType type, string value, long? exceptId)
    {
        var key = SourceKey.Of(type, value);
        if (_sources.List().Any(s => s.Id != exceptId && SourceKey.Of(s) == key))
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Diese Quelle gibt es schon.");
        }
    }

    private static BridgeException NotFound() => new(BridgeErrorCodes.NotFound, "Diese Quelle gibt es nicht mehr.");

    private static SourceView ToView(Source source, FetchPath? lastPath) => new()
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
    };
}
