using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Pipeline;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>status.get</c>: Hauptschalter, nächster Termin, aktiver und letzter Lauf, neueste Folge.</summary>
public sealed class StatusGetHandler(AppStatusService status) : IBridgeHandler
{
    public string Type => "status.get";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(status.Get());
    }
}
