using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Speech;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>pronunciations.list</c>: Aussprache-Liste nach Begriff.</summary>
public sealed class PronunciationsListHandler(PronunciationEditor editor) : IBridgeHandler
{
    public string Type => "pronunciations.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Items = editor.List() });
    }
}
