using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Projects;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>projects.list</c>: <c>{items: Projekt[]}</c> nach Name.</summary>
public sealed class ProjectsListHandler(ProjectCatalog catalog) : IBridgeHandler
{
    public string Type => "projects.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(new { Items = catalog.List() });
}
