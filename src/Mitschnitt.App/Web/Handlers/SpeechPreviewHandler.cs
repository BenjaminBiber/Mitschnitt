using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Speech;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>speech.preview</c> <c>{text, speech?}</c>: Hörprobe beider Stimmen als <c>audioUrl</c>.</summary>
public sealed class SpeechPreviewHandler(SpeechPreview preview) : IBridgeHandler
{
    public string Type => "speech.preview";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return await preview.CreateAsync(payload, cancellationToken);
    }
}
