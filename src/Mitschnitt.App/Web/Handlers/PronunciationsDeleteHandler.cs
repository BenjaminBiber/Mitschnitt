using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Speech;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>pronunciations.delete</c> <c>{id}</c>.</summary>
public sealed class PronunciationsDeleteHandler(PronunciationEditor editor) : IBridgeHandler
{
    public string Type => "pronunciations.delete";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Id = editor.Delete(payload) });
    }
}
