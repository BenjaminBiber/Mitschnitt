using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Speech;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>pronunciations.add</c> <c>{term, spoken, enabled?}</c>; <c>CONFLICT</c> bei doppeltem Begriff.</summary>
public sealed class PronunciationsAddHandler(PronunciationEditor editor) : IBridgeHandler
{
    public string Type => "pronunciations.add";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(editor.Add(payload));
    }
}
