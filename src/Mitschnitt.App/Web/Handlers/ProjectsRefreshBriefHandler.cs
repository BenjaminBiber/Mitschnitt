using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Projects;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>projects.refreshBrief</c> <c>{id}</c>: fordert sofort einen neuen Steckbrief an.</summary>
public sealed class ProjectsRefreshBriefHandler(ProjectCatalog catalog) : IBridgeHandler
{
    public string Type => "projects.refreshBrief";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(catalog.RefreshBrief(BridgePayload.RequireId(payload)));
}
