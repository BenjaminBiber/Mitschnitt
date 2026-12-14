using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Speech;

namespace Mitschnitt.Host.Handlers;

/// <summary>Bridge-Anfrage <c>speech.elevenVoices</c>: die Stimmen aus dem ElevenLabs-Konto zur Auswahl für Sprecher A und B.</summary>
public sealed class SpeechElevenVoicesHandler(ElevenLabsVoiceCatalog catalog) : IBridgeHandler
{
    public string Type => "speech.elevenVoices";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return new { Items = await catalog.ListAsync(cancellationToken).ConfigureAwait(false) };
    }
}
