using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Overview;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>overview.rate</c> <c>{candidateId, channelId, value: UP|DOWN|null, reason?}</c>: bewertet eine Meldung im
/// Überblick; <c>reason</c> gilt nur zu <c>DOWN</c>.
/// </summary>
public sealed class OverviewRateHandler(OverviewFeedback feedback) : IBridgeHandler
{
    public string Type => "overview.rate";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var candidateId = BridgePayload.RequireId(payload, "candidateId");
        var value = BridgePayload.RequireNullableEnum<RatingValue>(payload, "value");
        var reason = value == RatingValue.Down ? BridgePayload.OptionalText(payload, "reason", Rating.MaxReasonLength) : null;
        feedback.Rate(candidateId, BridgePayload.OptionalId(payload, "channelId"), value, reason);
        return Task.FromResult<object?>(new
        {
            CandidateId = candidateId, Rating = value is { } v ? DbValue.FromEnum(v) : null, RatingReason = reason,
        });
    }
}
