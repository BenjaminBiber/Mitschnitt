using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Projects;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>projects.saveNotes</c> <c>{id, notes}</c>: speichert die Notizen; der Steckbrief bleibt.</summary>
public sealed class ProjectsSaveNotesHandler(ProjectCatalog catalog) : IBridgeHandler
{
    public string Type => "projects.saveNotes";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(catalog.SaveNotes(BridgePayload.RequireId(payload), BridgePayload.OptionalString(payload, "notes")));
}
