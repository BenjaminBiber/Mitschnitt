using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Episodes;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>episodes.delete</c> <c>{id}</c>: löscht die Folge im Archiv; der Ausgabeordner bleibt unberührt.</summary>
public sealed class EpisodesDeleteHandler(EpisodeArchive archive) : IBridgeHandler
{
    public string Type => "episodes.delete";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var id = BridgePayload.RequireId(payload);
        if (!archive.Delete(id))
        {
            throw new BridgeException(BridgeErrorCodes.NotFound, "Diese Folge gibt es nicht mehr.");
        }

        return Task.FromResult<object?>(new { Id = id });
    }
}
