using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Interests;

/// <summary>
/// Themen (Stichworte der Kanäle) für die Oberfläche: Kacheln an/aus, eigene Themen anlegen, bearbeiten und löschen.
/// Namen sind je Kanal eindeutig (ohne Beachtung der Groß-/Kleinschreibung); die vorgegebenen Kacheln lassen sich nur an- und abwählen.
/// </summary>
public sealed class InterestCatalog(InterestRepository interests, ChannelRepository channels)
{
    /// <summary>Längster erlaubter Name.</summary>
    public const int MaxNameLength = 80;

    /// <summary>Längste erlaubte Beschreibung.</summary>
    public const int MaxDescriptionLength = 300;

    private readonly InterestRepository _interests = interests ?? throw new ArgumentNullException(nameof(interests));

    private readonly ChannelRepository _channels = channels ?? throw new ArgumentNullException(nameof(channels));

    /// <summary>Alle Themen: vorgegebene Kacheln zuerst, dann eigene, jeweils nach ID.</summary>
    public IReadOnlyList<Interest> List() => [.. _interests.List().OrderByDescending(i => i.Predefined).ThenBy(i => i.Id)];

    /// <summary>Legt ein eigenes Thema in einem Kanal an; es ist zunächst ausgewählt.</summary>
    /// <exception cref="BridgeException"><c>VALIDATION</c> bei leerem, zu langem oder doppeltem Namen.</exception>
    public Interest Add(long channelId, string? name, string? description)
    {
        var cleanName = CleanName(name);
        var cleanDescription = CleanDescription(description);
        var channel = RequireChannel(channelId);
        EnsureUnique(channel, cleanName, exceptId: null);
        var interest = new Interest { ChannelId = channel, Name = cleanName, Description = cleanDescription, Selected = true };
        return interest with { Id = _interests.Add(interest) };
    }

    /// <summary>Ändert Name und Beschreibung eines eigenen Themas und verschiebt es auf Wunsch in einen anderen Kanal.</summary>
    /// <exception cref="BridgeException"><c>NOT_FOUND</c>, <c>CONFLICT</c> bei vorgegebenen Kacheln, <c>VALIDATION</c> bei ungültigem Namen.</exception>
    public Interest Update(long id, string? name, string? description, long? channelId = null)
    {
        var current = Require(id);
        if (current.Predefined)
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Vorgegebene Themen lassen sich nicht bearbeiten – nur an- oder abwählen.");
        }

        var cleanName = CleanName(name);
        var cleanDescription = CleanDescription(description);
        var channel = channelId is { } target ? RequireChannel(target) : current.ChannelId;
        EnsureUnique(channel, cleanName, exceptId: id);
        var updated = current with { Name = cleanName, Description = cleanDescription, ChannelId = channel };
        _interests.Update(updated);
        return updated;
    }

    /// <summary>Wählt ein Thema an oder ab.</summary>
    /// <exception cref="BridgeException"><c>NOT_FOUND</c>, wenn es das Thema nicht gibt.</exception>
    public Interest SetSelected(long id, bool selected)
    {
        var updated = Require(id) with { Selected = selected };
        _interests.Update(updated);
        return updated;
    }

    /// <summary>Löscht ein eigenes Thema.</summary>
    /// <exception cref="BridgeException"><c>NOT_FOUND</c>, <c>CONFLICT</c> bei vorgegebenen Kacheln.</exception>
    public void Delete(long id)
    {
        if (Require(id).Predefined)
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Vorgegebene Themen lassen sich nicht löschen – nur abwählen.");
        }

        _interests.Delete(id);
    }

    private Interest Require(long id) =>
        _interests.Get(id) ?? throw new BridgeException(BridgeErrorCodes.NotFound, "Dieses Thema gibt es nicht mehr.");

    private void EnsureUnique(long channelId, string name, long? exceptId)
    {
        if (_interests.ListByChannel(channelId).Any(i => i.Id != exceptId && string.Equals(i.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BridgeException(BridgeErrorCodes.Validation, $"Es gibt in diesem Kanal schon ein Thema „{name}“.");
        }
    }

    private static string CleanName(string? name)
    {
        var clean = name?.Trim() ?? string.Empty;
        if (clean.Length == 0)
        {
            throw new BridgeException(BridgeErrorCodes.Validation, "Bitte einen Namen eingeben.");
        }

        if (clean.Length > MaxNameLength)
        {
            throw new BridgeException(BridgeErrorCodes.Validation, $"Der Name darf höchstens {MaxNameLength} Zeichen lang sein.");
        }

        return clean;
    }

    private long RequireChannel(long channelId) => _channels.Get(channelId)?.Id
        ?? throw new BridgeException(BridgeErrorCodes.Validation, "Diesen Kanal gibt es nicht mehr.");

    private static string? CleanDescription(string? description)
    {
        var clean = description?.Trim();
        if (string.IsNullOrEmpty(clean))
        {
            return null;
        }

        if (clean.Length > MaxDescriptionLength)
        {
            throw new BridgeException(BridgeErrorCodes.Validation, $"Die Beschreibung darf höchstens {MaxDescriptionLength} Zeichen lang sein.");
        }

        return clean;
    }
}
