using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Speech;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>pronunciations.update</c> <c>{id, term, spoken, enabled?}</c>, auch zum An- und Ausschalten.</summary>
public sealed class PronunciationsUpdateHandler(PronunciationEditor editor) : IBridgeHandler
{
    public string Type => "pronunciations.update";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(editor.Update(payload));
    }
}
