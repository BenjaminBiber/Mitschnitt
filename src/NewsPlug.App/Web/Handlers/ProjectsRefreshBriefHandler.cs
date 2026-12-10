using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Projects;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>projects.refreshBrief</c> <c>{id}</c>: fordert sofort einen neuen Steckbrief an.</summary>
public sealed class ProjectsRefreshBriefHandler(ProjectCatalog catalog) : IBridgeHandler
{
    public string Type => "projects.refreshBrief";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(catalog.RefreshBrief(BridgePayload.RequireId(payload)));
}
