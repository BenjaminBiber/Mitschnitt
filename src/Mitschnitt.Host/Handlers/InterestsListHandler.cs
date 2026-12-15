using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Interests;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>interests.list</c>: alle Themen (Kacheln zuerst) mit Auswahl, Gewicht und Kanal, dazu die Kanäle.</summary>
public sealed class InterestsListHandler(InterestCatalog catalog, ChannelCatalog channels) : IBridgeHandler
{
    public string Type => "interests.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(new { Items = catalog.List(), Channels = channels.List() });
}
