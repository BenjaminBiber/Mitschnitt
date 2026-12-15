using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Overview;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>overview.tip</c> <c>{candidateId}</c>: merkt eine Meldung als Tipp für die nächste Folge vor.</summary>
public sealed class OverviewTipHandler(OverviewFeedback feedback) : IBridgeHandler
{
    public string Type => "overview.tip";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var tip = feedback.AddTip(BridgePayload.RequireId(payload, "candidateId"));
        return Task.FromResult<object?>(new { Item = TipsListHandler.ToView(tip) });
    }
}
