using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Sources;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>interests.list</c>: alle Themen (Kacheln zuerst) mit Auswahl, Gewicht und Bereich, dazu die
/// Themenbereiche mit dem Stand ihres Quellen-Pakets (<c>packTotal</c>, <c>packMissing</c>).
/// </summary>
public sealed class InterestsListHandler(InterestCatalog catalog, SourceCatalog sources) : IBridgeHandler
{
    public string Type => "interests.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var areas = TopicAreas.All.Select(area =>
        {
            var (total, missing) = sources.PackState(area);
            return new { area.Key, area.Name, area.Description, PackTotal = total, PackMissing = missing };
        });
        return Task.FromResult<object?>(new { Items = catalog.List(), Areas = areas.ToList() });
    }
}
