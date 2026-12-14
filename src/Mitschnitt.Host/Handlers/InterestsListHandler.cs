using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>interests.list</c>: alle Themen (Kacheln zuerst) mit Auswahl, Gewicht und Bereich, dazu die
/// Themenbereiche mit dem Stand ihrer Quellenvorschläge für die gewählten Themen (<c>suggestTotal</c>, <c>suggestMissing</c>).
/// </summary>
public sealed class InterestsListHandler(InterestCatalog catalog, SourceSuggestions sources) : IBridgeHandler
{
    public string Type => "interests.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var areas = TopicAreas.All.Select(area =>
        {
            var (total, missing) = sources.AreaState(area);
            return new { area.Key, area.Name, area.Description, SuggestTotal = total, SuggestMissing = missing };
        });
        return Task.FromResult<object?>(new { Items = catalog.List(), Areas = areas.ToList() });
    }
}
