using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Episodes;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>episodes.list</c>: alle Folgen als Karten, neueste zuerst.</summary>
public sealed class EpisodesListHandler(EpisodeArchive archive) : IBridgeHandler
{
    public string Type => "episodes.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Items = archive.List() });
    }
}
