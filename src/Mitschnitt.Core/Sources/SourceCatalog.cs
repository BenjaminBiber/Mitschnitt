using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Quellen für die Oberfläche: Liste mit letztem Abruf, Fehler und Abrufweg, Anlegen und Ändern mit Prüfung je Typ,
/// Ein-/Ausschalten und Löschen, private Feeds (<see cref="PrivateFeed"/>) mit Adresse im Schlüsselspeicher. Gesperrtes
/// (<paramref name="blocks"/>, spec.md › FR-059) wird markiert, nicht gesammelt übernommen und beim Anlegen mit
/// <c>BLOCKED</c> abgewiesen, außer die Eingabe hebt die Sperre auf.
/// Fehler sind <see cref="BridgeException"/> (VALIDATION, NOT_FOUND, CONFLICT, BLOCKED).
/// </summary>
public sealed class SourceCatalog(
    SourceRepository sources,
    FindingRepository findings,
    ISecretStore? secrets = null,
    ISourceProbe? probe = null,
    SourceBlockRepository? blocks = null,
    SourceChannelRepository? sourceChannels = null,
    ChannelRepository? channels = null,
    TimeProvider? time = null)
{
    private readonly SourceRepository _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly FindingRepository _findings = findings ?? throw new ArgumentNullException(nameof(findings));
    private readonly ISecretStore? _secrets = secrets;
    private readonly ISourceProbe? _probe = probe;
    private readonly SourceBlockRepository? _blocks = blocks;
    private readonly TimeProvider _time = time ?? TimeProvider.System;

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
            CreatedAt = _time.GetUtcNow(),
        };
        var channelIds = CheckChannels(input.ChannelIds);
        var id = _sources.Add(source);
        Assign(id, channelIds);
        return ToView(source with { Id = id }, null, SourceBlocklist.Load(_blocks));
    }

    /// <summary>
    /// Ändert Wert, Anzeigename und Showcase; ein neuer Wert setzt Cursor und Fehler zurück. Bei einem privaten Feed
    /// bleibt der Verweis; die Adresse ändert <see cref="ReplacePrivateFeedAsync"/>.
    /// </summary>
    /// <exception cref="BridgeException"><c>BLOCKED</c>, wenn eine Sperre den neuen Wert trifft.</exception>
    public SourceView Update(long id, SourceInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var source = Require(id);
        if (PrivateFeed.IsReference(source.Value))
        {
            var renamed = source with
            {
                Label = SourceValidator.NormalizeLabel(input.Label) ?? source.Label,
                IsShowcaseSource = input.IsShowcaseSource ?? source.IsShowcaseSource,
            };
            _sources.Update(renamed);
            return ToView(renamed, LatestPath(id));
        }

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

    /// <summary>Ordnet eine Quelle genau diesen Kanälen zu; leer heißt für alle.</summary>
    /// <exception cref="BridgeException"><c>NOT_FOUND</c> (Quelle), <c>VALIDATION</c> (Kanal).</exception>
    public SourceView SetChannels(long id, IReadOnlyList<long> channelIds)
    {
        var source = Require(id);
        Assign(id, CheckChannels(channelIds), replace: true);
        return ToView(source, LatestPath(id), SourceBlocklist.Load(_blocks));
    }

    /// <summary>Schaltet eine Quelle an oder aus.</summary>
    public SourceView SetEnabled(long id, bool enabled)
    {
        var updated = Require(id) with { Enabled = enabled };
        _sources.Update(updated);
        return ToView(updated, LatestPath(id), SourceBlocklist.Load(_blocks));
    }

    /// <summary>Löscht eine Quelle; ihre Fundstücke bleiben ohne Quelle erhalten. Ein privater Feed nimmt seine Adresse mit.</summary>
    public void Delete(long id)
    {
        var source = _sources.Get(id);
        if (!_sources.Delete(id))
        {
            throw NotFound();
        }

        if (source is not null && PrivateFeed.IsReference(source.Value))
        {
            _secrets?.Clear(PrivateFeed.SecretService(source.Value));
        }
    }

    /// <summary>
    /// Legt einen privaten Feed an (bezahlter Newsletter): prüft die Adresse und ob der Feed lesbar ist, legt sie im
    /// Schlüsselspeicher ab und speichert in der Datenbank nur den Verweis. Der Anzeigename ist Pflicht.
    /// </summary>
    /// <exception cref="BridgeException"><c>VALIDATION</c> (Adresse, Name, Feed nicht lesbar), <c>CONFLICT</c> (gibt es schon).</exception>
    public async Task<SourceView> AddPrivateFeedAsync(
        string? url, string? label, CancellationToken cancellationToken = default, IReadOnlyList<long>? channelIds = null)
    {
        var secrets = RequireSecrets();
        var name = SourceValidator.NormalizeLabel(label)
            ?? throw new BridgeException(BridgeErrorCodes.Validation, "Bitte einen Anzeigenamen eintragen, z. B. den Namen des Newsletters.");
        var checkedChannels = CheckChannels(channelIds);
        var address = await CheckPrivateUrlAsync(url, exceptId: null, cancellationToken).ConfigureAwait(false);

        var reference = PrivateFeed.NewReference();
        var service = PrivateFeed.SecretService(reference);
        secrets.Set(service, address);
        var source = new Source { Type = SourceType.Feed, Value = reference, Label = name, Enabled = true, CreatedAt = _time.GetUtcNow() };
        try
        {
            var id = _sources.Add(source);
            Assign(id, checkedChannels);
            return ToView(source with { Id = id }, null);
        }
        catch
        {
            secrets.Clear(service);
            throw;
        }
    }

    /// <summary>Ersetzt die Adresse eines privaten Feeds (z. B. nach neuem Abo); Cursor und Fehler beginnen neu.</summary>
    /// <exception cref="BridgeException"><c>NOT_FOUND</c>, <c>VALIDATION</c>, <c>CONFLICT</c>.</exception>
    public async Task<SourceView> ReplacePrivateFeedAsync(long id, string? url, CancellationToken cancellationToken = default)
    {
        var secrets = RequireSecrets();
        var source = Require(id);
        if (!PrivateFeed.IsReference(source.Value))
        {
            throw new BridgeException(BridgeErrorCodes.Validation, "Diese Quelle ist kein privater Feed.");
        }

        var address = await CheckPrivateUrlAsync(url, exceptId: id, cancellationToken).ConfigureAwait(false);
        secrets.Set(PrivateFeed.SecretService(source.Value), address);
        var updated = source with { Cursor = null, LastError = null };
        _sources.Update(updated);
        return ToView(updated, null);
    }

    private async Task<string> CheckPrivateUrlAsync(string? url, long? exceptId, CancellationToken cancellationToken)
    {
        var address = SourceValidator.NormalizeValue(SourceType.Feed, url);
        EnsureNotBlocked(new Source { Type = SourceType.Feed, Value = address }, unblock: false);
        var key = SourceKey.Of(SourceType.Feed, address);
        foreach (var other in _sources.List().Where(s => s.Type == SourceType.Feed && s.Id != exceptId))
        {
            var otherAddress = PrivateFeed.IsReference(other.Value) ? _secrets?.Get(PrivateFeed.SecretService(other.Value)) : other.Value;
            if (otherAddress is not null && SourceKey.Of(SourceType.Feed, otherAddress) == key)
            {
                throw new BridgeException(BridgeErrorCodes.Conflict, $"Diesen Feed gibt es schon: „{other.Label ?? "ohne Namen"}“.");
            }
        }

        if (_probe is not null)
        {
            var result = await _probe.ProbeAsync(SourceType.Feed, address, cancellationToken).ConfigureAwait(false);
            if (!result.Ok)
            {
                throw new BridgeException(BridgeErrorCodes.Validation, "Feed nicht lesbar: " + PrivateFeed.Redact(result.Message, address));
            }
        }

        return address;
    }

    private ISecretStore RequireSecrets() =>
        _secrets ?? throw new InvalidOperationException("Private Feeds brauchen den Schlüsselspeicher.");

    /// <summary>
    /// Legt mehrere Quellen an (eingeschaltet), z. B. übernommene Vorschläge. Jeder Wert wird erst geprüft und bereinigt;
    /// ist einer ungültig, wird nichts angelegt. Schon vorhandene Quellen und Dubletten innerhalb der Anfrage werden
    /// übersprungen (Vergleich über <see cref="SourceKey"/>).
    /// </summary>
    /// <exception cref="BridgeException"><c>VALIDATION</c> mit dem Namen des ungültigen Eintrags.</exception>
    public AddManyResult AddMany(IEnumerable<SourceCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        var prepared = new List<(Source Source, IReadOnlyList<long> Channels)>();
        foreach (var candidate in candidates)
        {
            try
            {
                var type = SourceValidator.ParseType(candidate.Type);
                var value = SourceValidator.NormalizeValue(type, candidate.Value);
                prepared.Add((new Source
                {
                    Type = type,
                    Value = value,
                    Label = SourceValidator.NormalizeLabel(candidate.Label),
                    IsShowcaseSource = candidate.IsShowcaseSource ?? SourceValidator.DefaultShowcase(type, value),
                    Enabled = true,
                    CreatedAt = _time.GetUtcNow(),
                }, CheckChannels(candidate.ChannelIds)));
            }
            catch (BridgeException ex)
            {
                var name = string.IsNullOrWhiteSpace(candidate.Label) ? candidate.Value : candidate.Label;
                throw new BridgeException(BridgeErrorCodes.Validation, $"„{name}“: {ex.Message}");
            }
        }

        var seen = _sources.List().Select(SourceKey.Of).ToHashSet();
        var blocklist = SourceBlocklist.Load(_blocks);
        var added = 0;
        foreach (var (source, channelIds) in prepared)
        {
            if (!blocklist.IsBlocked(source) && seen.Add(SourceKey.Of(source)))
            {
                Assign(_sources.Add(source), channelIds);
                added++;
            }
        }

        return new AddManyResult(added, prepared.Count - added);
    }

    private IReadOnlyList<long> CheckChannels(IReadOnlyList<long>? channelIds)
    {
        if (channelIds is null || channelIds.Count == 0)
        {
            return [];
        }

        var known = channels?.List().Select(c => c.Id).ToHashSet() ?? [];
        return channelIds.All(known.Contains)
            ? channelIds
            : throw new BridgeException(BridgeErrorCodes.Validation, "Einen der Kanäle gibt es nicht mehr.");
    }

    private void Assign(long sourceId, IReadOnlyList<long> channelIds, bool replace = false)
    {
        if (replace || channelIds.Count > 0)
        {
            sourceChannels?.SetForSource(sourceId, channelIds);
        }
    }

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

    private SourceView ToView(Source source, FetchPath? lastPath, SourceBlocklist? blocklist = null) => new()
    {
        Id = source.Id,
        IsPrivate = PrivateFeed.IsReference(source.Value),
        Host = PrivateFeed.IsReference(source.Value) ? PrivateFeed.Host(_secrets?.Get(PrivateFeed.SecretService(source.Value))) : null,
        Type = DbValue.FromEnum(source.Type),
        Value = source.Value,
        Label = source.Label,
        IsShowcaseSource = source.IsShowcaseSource,
        Enabled = source.Enabled,
        LastFetchedAt = source.LastFetchedAt,
        LastError = source.LastError,
        FetchPath = DbValue.FromEnum(DefaultFetchPath(source.Type)),
        LastFetchPath = lastPath is { } path ? DbValue.FromEnum(path) : null,
        ChannelIds = sourceChannels?.ListBySource(source.Id) ?? [],
        Blocked = (blocklist ?? SourceBlocklist.Load(_blocks)).IsBlocked(source),
    };
}
