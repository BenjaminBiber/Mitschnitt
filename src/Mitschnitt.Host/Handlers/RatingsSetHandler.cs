using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>ratings.set</c> <c>{episodeTopicId, value: UP|DOWN|null, reason?}</c>: speichert die Bewertung eines
/// Themenbeitrags, nimmt eine frühere Wirkung auf die Interessengewichte zurück; <c>null</c> entfernt die Bewertung.
/// <c>reason</c> (höchstens 300 Zeichen) gilt nur zu <c>DOWN</c>.
/// </summary>
public sealed class RatingsSetHandler(InterestWeighting weighting, TimeProvider time) : IBridgeHandler
{
    public string Type => "ratings.set";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var topicId = BridgePayload.RequireId(payload, "episodeTopicId");
        var value = BridgePayload.RequireNullableEnum<RatingValue>(payload, "value");
        var reason = value == RatingValue.Down ? BridgePayload.OptionalText(payload, "reason", Rating.MaxReasonLength) : null;
        if (!weighting.Rate(topicId, value, time.GetUtcNow(), reason))
        {
            throw new BridgeException(BridgeErrorCodes.NotFound, "Dieses Thema gibt es nicht mehr.");
        }

        return Task.FromResult<object?>(new
        {
            EpisodeTopicId = topicId, Rating = value is { } v ? DbValue.FromEnum(v) : null, RatingReason = reason,
        });
    }
}
