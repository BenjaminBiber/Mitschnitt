using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Channels;

/// <summary>
/// Themenkanäle für die Oberfläche: anlegen (frei oder aus einer Vorlage), ändern, pausieren, Quellen zuordnen, löschen.
/// Fehler sind <see cref="BridgeException"/> (VALIDATION, NOT_FOUND).
/// </summary>
public sealed class ChannelCatalog(
    ChannelRepository channels,
    InterestRepository interests,
    SourceRepository sources,
    SourceChannelRepository sourceChannels,
    SourceBlockRepository? blocks = null,
    TimeProvider? time = null,
    SourceSuggestions? suggestions = null)
{
    /// <summary>Längster erlaubter Name.</summary>
    public const int MaxNameLength = 60;

    /// <summary>Längster erlaubter Blickwinkel.</summary>
    public const int MaxPerspectiveLength = 600;

    private readonly ChannelRepository _channels = channels ?? throw new ArgumentNullException(nameof(channels));
    private readonly InterestRepository _interests = interests ?? throw new ArgumentNullException(nameof(interests));
    private readonly SourceRepository _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly SourceChannelRepository _sourceChannels = sourceChannels ?? throw new ArgumentNullException(nameof(sourceChannels));
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>Alle Kanäle in Anzeigereihenfolge.</summary>
    public IReadOnlyList<ChannelView> List() => Views(_channels.List());

    /// <summary>Vorlagen für neue Kanäle; mit Vermerk, ob schon ein Kanal daraus entstanden ist.</summary>
    public IReadOnlyList<ChannelTemplate> Templates()
    {
        var used = _channels.List().Select(c => c.TemplateKey).OfType<string>().ToHashSet(StringComparer.Ordinal);
        return [.. TopicAreas.All.Select(a => new ChannelTemplate(a.Key, a.Name, a.Description, used.Contains(a.Key)))];
    }

    /// <summary>
    /// Legt einen aktiven Kanal an. Mit <paramref name="templateKey"/> kommen Name, Blickwinkel und Kacheln aus der Vorlage,
    /// soweit nicht angegeben; die Kacheln sind noch nicht gewählt.
    /// </summary>
    public ChannelView Add(string? name, string? perspective, string? templateKey = null)
    {
        TopicArea? template = null;
        if (!string.IsNullOrWhiteSpace(templateKey))
        {
            template = TopicAreas.Find(templateKey) ?? throw new BridgeException(BridgeErrorCodes.Validation, "Diese Vorlage gibt es nicht.");
        }

        var clean = CleanName(string.IsNullOrWhiteSpace(name) ? template?.Name : name);
        EnsureUnique(clean, exceptId: null);
        var id = _channels.Add(new Channel
        {
            Name = clean,
            Perspective = CleanPerspective(string.IsNullOrWhiteSpace(perspective) ? template?.Audience : perspective),
            TemplateKey = template?.Key,
            CreatedAt = _time.GetUtcNow(),
        });
        foreach (var tile in template?.Tiles ?? [])
        {
            _interests.Add(new Interest { ChannelId = id, Name = tile.Name, Description = tile.Description, Predefined = true });
        }

        return View(id);
    }

    /// <summary>Ändert Name, Blickwinkel, Schwellen und Suchauftrag.</summary>
    public ChannelView Update(long id, ChannelInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var current = Require(id);
        var name = CleanName(input.Name);
        EnsureUnique(name, exceptId: id);
        Range(input.MinScore, 0, 100, "Die Mindestpunktzahl");
        Range(input.FreshnessDays, 1, 30, "Das Höchstalter in Tagen");
        Range(input.MaxOverviewItems, 1, 50, "Die Zahl der Meldungen im Überblick");
        Range(input.MaxBriefs, 0, 10, "Die Zahl der Kurzmeldungen");
        _channels.Update(current with
        {
            Name = name,
            Perspective = CleanPerspective(input.Perspective),
            MinScore = input.MinScore,
            FreshnessDays = input.FreshnessDays,
            MaxOverviewItems = input.MaxOverviewItems,
            MaxBriefs = input.MaxBriefs,
            SearchEnabled = input.SearchEnabled,
        });
        return View(id);
    }

    /// <summary>Setzt die Wichtigkeit.</summary>
    public ChannelView SetPriority(long id, ChannelPriority priority)
    {
        _channels.Update(Require(id) with { Priority = priority });
        return View(id);
    }

    /// <summary>Pausiert einen Kanal oder setzt ihn fort; seine Meldungen und Einstellungen bleiben.</summary>
    public ChannelView SetActive(long id, bool active)
    {
        _channels.Update(Require(id) with { Active = active });
        return View(id);
    }

    /// <summary>Ordnet dem Kanal genau diese Quellen zu.</summary>
    public ChannelView SetSources(long id, IReadOnlyCollection<long> sourceIds)
    {
        ArgumentNullException.ThrowIfNull(sourceIds);
        Require(id);
        var known = _sources.List().Select(s => s.Id).ToHashSet();
        if (sourceIds.Any(s => !known.Contains(s)))
        {
            throw new BridgeException(BridgeErrorCodes.NotFound, "Eine der Quellen gibt es nicht mehr.");
        }

        _sourceChannels.SetForChannel(id, sourceIds);
        return View(id);
    }

    /// <summary>
    /// Löscht einen Kanal mit Stichworten und Kanalmeldungen. Quellen bleiben und verlieren nur diese Zuordnung, Folgen
    /// bleiben unverändert.
    /// </summary>
    public void Delete(long id)
    {
        if (!_channels.Delete(id))
        {
            throw NotFound();
        }
    }

    private ChannelView View(long id) => Views([Require(id)])[0];

    private IReadOnlyList<ChannelView> Views(IReadOnlyList<Channel> channels)
    {
        var blocklist = SourceBlocklist.Load(blocks);
        var usable = _sources.ListEnabled().Where(s => !blocklist.IsBlocked(s)).ToList();
        var assigned = _sourceChannels.BySource();
        return
        [
            .. channels.Select(channel =>
            {
                var (total, missing) = suggestions?.ChannelState(channel.Id) ?? (0, 0);
                return ChannelView.From(channel, usable, assigned) with { SuggestTotal = total, SuggestMissing = missing };
            }),
        ];
    }

    private Channel Require(long id) => _channels.Get(id) ?? throw NotFound();

    private void EnsureUnique(string name, long? exceptId)
    {
        if (_channels.List().Any(c => c.Id != exceptId && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BridgeException(BridgeErrorCodes.Validation, $"Es gibt schon einen Kanal „{name}“.");
        }
    }

    private static string CleanName(string? name)
    {
        var clean = name?.ReplaceLineEndings(" ").Trim() ?? string.Empty;
        return clean.Length switch
        {
            0 => throw new BridgeException(BridgeErrorCodes.Validation, "Bitte einen Namen eingeben."),
            > MaxNameLength => throw new BridgeException(BridgeErrorCodes.Validation, $"Der Name darf höchstens {MaxNameLength} Zeichen lang sein."),
            _ => clean,
        };
    }

    private static string? CleanPerspective(string? perspective)
    {
        var clean = perspective?.Trim();
        if (string.IsNullOrEmpty(clean))
        {
            return null;
        }

        return clean.Length <= MaxPerspectiveLength
            ? clean
            : throw new BridgeException(BridgeErrorCodes.Validation, $"Der Blickwinkel darf höchstens {MaxPerspectiveLength} Zeichen lang sein.");
    }

    private static void Range(int? value, int min, int max, string label)
    {
        if (value < min || value > max)
        {
            throw new BridgeException(BridgeErrorCodes.Validation, $"{label} muss zwischen {min} und {max} liegen.");
        }
    }

    private static BridgeException NotFound() => new(BridgeErrorCodes.NotFound, "Diesen Kanal gibt es nicht mehr.");
}
