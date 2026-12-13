using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>sources.list</c>: alle Quellen nach Typ mit letztem Abruf, Fehler und Abrufweg.</summary>
public sealed class SourcesListHandler(SourceCatalog catalog) : IBridgeHandler
{
    public string Type => "sources.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Items = catalog.List() });
    }
}
