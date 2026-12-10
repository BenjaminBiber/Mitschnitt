using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Projects;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>projects.add</c> <c>{path, name?}</c>: trägt den Ordner ein und fordert den Steckbrief an.</summary>
public sealed class ProjectsAddHandler(ProjectCatalog catalog) : IBridgeHandler
{
    public string Type => "projects.add";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(catalog.Add(BridgePayload.OptionalString(payload, "path"), BridgePayload.OptionalString(payload, "name")));
}
