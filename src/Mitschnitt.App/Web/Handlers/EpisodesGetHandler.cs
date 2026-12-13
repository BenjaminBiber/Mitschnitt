using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Episodes;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>episodes.get</c> <c>{id}</c>: Folge mit Themen, Skript und Audio-URL.</summary>
public sealed class EpisodesGetHandler(EpisodeArchive archive) : IBridgeHandler
{
    public string Type => "episodes.get";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var id = BridgePayload.RequireId(payload);
        var episode = archive.Get(id) ?? throw new BridgeException(BridgeErrorCodes.NotFound, "Diese Folge gibt es nicht mehr.");
        return Task.FromResult<object?>(episode);
    }
}
