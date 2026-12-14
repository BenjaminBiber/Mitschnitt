using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>interests.list</c>: alle Themen (Kacheln zuerst) mit Auswahl, Gewicht und Bereich, dazu die
/// Themenbereiche mit ihrer Wichtigkeit (<c>priority</c>: <c>LOW</c>, <c>NORMAL</c>, <c>HIGH</c>) und dem Stand ihrer
/// Quellenvorschläge für die gewählten Themen (<c>suggestTotal</c>, <c>suggestMissing</c>).
/// </summary>
public sealed class InterestsListHandler(InterestCatalog catalog, SourceSuggestions sources, SettingsStore settings) : IBridgeHandler
{
    public string Type => "interests.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var priorities = settings.Load().AreaPriorities;
        var areas = TopicAreas.All.Select(area =>
        {
            var (total, missing) = sources.AreaState(area);
            var priority = DbValue.FromEnum(AreaPriorities.Of(priorities, area.Key));
            return new { area.Key, area.Name, area.Description, Priority = priority, SuggestTotal = total, SuggestMissing = missing };
        });
        return Task.FromResult<object?>(new { Items = catalog.List(), Areas = areas.ToList() });
    }
}
