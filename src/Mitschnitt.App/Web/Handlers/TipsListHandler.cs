using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tips;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>tips.list</c>: alle Tipps, neueste zuerst, mit Zustand, Folge und Grund.</summary>
public sealed class TipsListHandler(TipService service) : IBridgeHandler
{
    public string Type => "tips.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Items = service.List().Select(ToView) });
    }

    /// <summary>Tipp für die Oberfläche; der Zustand als <c>OPEN</c>, <c>TAKEN</c> oder <c>REJECTED</c>.</summary>
    internal static object ToView(Tip tip) => new
    {
        tip.Id, tip.Url, tip.Note, Status = tip.Status.ToString().ToUpperInvariant(), tip.EpisodeId, tip.Reason, tip.CreatedAt,
    };
}
