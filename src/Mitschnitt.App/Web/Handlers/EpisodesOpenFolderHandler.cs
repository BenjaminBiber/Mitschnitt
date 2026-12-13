using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Episodes;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>episodes.openFolder</c> <c>{id}</c>: zeigt die MP3 der Folge im Explorer.</summary>
public sealed class EpisodesOpenFolderHandler(EpisodeArchive archive) : IBridgeHandler
{
    public string Type => "episodes.openFolder";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var id = BridgePayload.RequireId(payload);
        var location = archive.Location(id) ?? throw new BridgeException(BridgeErrorCodes.NotFound, "Diese Folge gibt es nicht mehr.");
        // Der Explorer erwartet /select,"<Pfad>" in genau dieser Schreibweise, daher kein ArgumentList.
        var arguments = File.Exists(location) ? $"/select,\"{location}\"" : $"\"{location}\"";
        var start = new ProcessStartInfo("explorer.exe", arguments) { UseShellExecute = false };
        try
        {
            using var _ = Process.Start(start);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, "Der Explorer konnte nicht geöffnet werden.");
        }

        return Task.FromResult<object?>(new { Path = location });
    }
}
