using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Settings;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>secrets.status</c>: je Dienst nur „hinterlegt ja/nein“, nie der Wert.</summary>
public sealed class SecretsStatusHandler(SecretsEditor editor) : IBridgeHandler
{
    public string Type => "secrets.status";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Items = editor.Status() });
    }
}
