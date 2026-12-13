using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Episodes;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>episodes.openFolder</c> <c>{id}</c>: zeigt die MP3 der Folge im Dateimanager.</summary>
public sealed class EpisodesOpenFolderHandler(EpisodeArchive archive, IFileRevealer revealer) : IBridgeHandler
{
    public string Type => "episodes.openFolder";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var id = BridgePayload.RequireId(payload);
        var location = archive.Location(id) ?? throw new BridgeException(BridgeErrorCodes.NotFound, "Diese Folge gibt es nicht mehr.");
        try
        {
            revealer.Reveal(location);
        }
        catch (InvalidOperationException)
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, "Der Dateimanager konnte nicht geöffnet werden.");
        }

        return Task.FromResult<object?>(new { Path = location });
    }
}
