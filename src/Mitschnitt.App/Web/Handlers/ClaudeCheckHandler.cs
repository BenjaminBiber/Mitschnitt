using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Claude;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>
/// Bridge-Anfrage <c>claude.check</c> <c>{profile?}</c>: Vorprüfung (Version, Probeaufruf mit haiku) für das Konto; das
/// Ergebnis enthält Text und Anleitung für die Oberfläche. Dauert bis zu gut zwei Minuten.
/// </summary>
public sealed class ClaudeCheckHandler(IClaudeCheck claude) : IBridgeHandler
{
    public string Type => "claude.check";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return await claude.CheckAsync(BridgePayload.OptionalString(payload, "profile"), cancellationToken).ConfigureAwait(false);
    }
}
