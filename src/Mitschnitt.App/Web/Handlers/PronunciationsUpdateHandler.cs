using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Speech;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>pronunciations.update</c> <c>{id, term, spoken, enabled?}</c>, auch zum An- und Ausschalten.</summary>
public sealed class PronunciationsUpdateHandler(PronunciationEditor editor) : IBridgeHandler
{
    public string Type => "pronunciations.update";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(editor.Update(payload));
    }
}
