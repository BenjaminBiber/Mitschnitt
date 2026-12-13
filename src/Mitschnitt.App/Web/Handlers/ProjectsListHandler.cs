using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Projects;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>projects.list</c>: <c>{items: Projekt[]}</c> nach Name.</summary>
public sealed class ProjectsListHandler(ProjectCatalog catalog) : IBridgeHandler
{
    public string Type => "projects.list";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(new { Items = catalog.List() });
}
