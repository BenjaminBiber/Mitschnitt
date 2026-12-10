using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Selection;
using NewsPlug.Core.Storage.Repositories;

namespace NewsPlug.App.Web.Handlers;

/// <summary>
/// Bridge-Anfrage <c>ratings.set</c> <c>{episodeTopicId, value: UP|DOWN|null}</c>: speichert die Bewertung eines Themenbeitrags,
/// nimmt eine frühere Wirkung auf die Interessengewichte zurück; <c>null</c> entfernt die Bewertung.
/// </summary>
public sealed class RatingsSetHandler(InterestWeighting weighting, TimeProvider time) : IBridgeHandler
{
    public string Type => "ratings.set";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var topicId = BridgePayload.RequireId(payload, "episodeTopicId");
        var value = BridgePayload.RequireNullableEnum<RatingValue>(payload, "value");
        if (!weighting.Rate(topicId, value, time.GetUtcNow()))
        {
            throw new BridgeException(BridgeErrorCodes.NotFound, "Dieses Thema gibt es nicht mehr.");
        }

        return Task.FromResult<object?>(new { EpisodeTopicId = topicId, Rating = value is { } v ? DbValue.FromEnum(v) : null });
    }
}
