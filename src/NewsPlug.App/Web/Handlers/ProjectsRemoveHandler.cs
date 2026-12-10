using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Projects;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>projects.remove</c> <c>{id}</c>: entfernt Projekt, Steckbrief und Notizen.</summary>
public sealed class ProjectsRemoveHandler(ProjectCatalog catalog) : IBridgeHandler
{
    public string Type => "projects.remove";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var id = BridgePayload.RequireId(payload);
        catalog.Remove(id);
        return Task.FromResult<object?>(new { Id = id });
    }
}
