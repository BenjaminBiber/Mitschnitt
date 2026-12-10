using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Episodes;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>episodes.list</c>: alle Folgen als Karten, neueste zuerst.</summary>
public sealed class EpisodesListHandler(EpisodeArchive archive) : IBridgeHandler
{
    public string Type => "episodes.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Items = archive.List() });
    }
}
