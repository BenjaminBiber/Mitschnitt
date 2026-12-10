using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Interests;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>interests.list</c>: alle Themen (Kacheln zuerst) mit Auswahl und Gewicht.</summary>
public sealed class InterestsListHandler(InterestCatalog catalog) : IBridgeHandler
{
    public string Type => "interests.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Items = catalog.List() });
    }
}
