using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Speech;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>pronunciations.list</c>: Aussprache-Liste nach Begriff.</summary>
public sealed class PronunciationsListHandler(PronunciationEditor editor) : IBridgeHandler
{
    public string Type => "pronunciations.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Items = editor.List() });
    }
}
