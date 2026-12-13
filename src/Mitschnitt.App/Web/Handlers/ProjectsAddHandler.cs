using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Projects;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>projects.add</c> <c>{path, name?}</c>: trägt den Ordner ein und fordert den Steckbrief an.</summary>
public sealed class ProjectsAddHandler(ProjectCatalog catalog) : IBridgeHandler
{
    public string Type => "projects.add";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(catalog.Add(BridgePayload.OptionalString(payload, "path"), BridgePayload.OptionalString(payload, "name")));
}
