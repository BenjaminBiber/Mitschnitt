using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Interests;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>interests.list</c>: alle Themen (Kacheln zuerst) mit Auswahl und Gewicht.</summary>
public sealed class InterestsListHandler(InterestCatalog catalog) : IBridgeHandler
{
    public string Type => "interests.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Items = catalog.List() });
    }
}
