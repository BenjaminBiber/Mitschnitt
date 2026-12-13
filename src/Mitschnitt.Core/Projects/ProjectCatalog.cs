using System.Text.Json;
using System.Text.Json.Nodes;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Projects;

/// <summary>
/// Bereich „Projekte“ der Oberfläche: eintragen, auflisten, Notizen speichern, Steckbrief anfordern und entfernen
/// (contracts/webview-bridge.md › Projekte). Fehler werden als <see cref="BridgeException"/> gemeldet.
/// </summary>
public sealed class ProjectCatalog(ProjectRepository projects, IBriefRefreshQueue? refreshQueue = null)
{
    /// <summary>Höchstlänge der Notizen.</summary>
    public const int MaxNotesLength = 4000;

    /// <summary>Alle Projekte nach Name.</summary>
    public IReadOnlyList<ProjectView> List() => [.. projects.List().Select(ToView)];

    /// <summary>Ein Projekt oder <c>NOT_FOUND</c>.</summary>
    public ProjectView Get(long id) => ToView(Require(id));

    /// <summary>Trägt einen vorhandenen absoluten Ordner ein und fordert seinen Steckbrief an.</summary>
    public ProjectView Add(string? path, string? name = null)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path.Trim()))
        {
            throw new BridgeException(BridgeErrorCodes.Validation, "Bitte einen absoluten Ordnerpfad angeben.");
        }

        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim()));
        if (!Directory.Exists(full))
        {
            throw new BridgeException(BridgeErrorCodes.Validation, "Diesen Ordner gibt es nicht.");
        }

        if (projects.List().Any(p => string.Equals(
                Path.TrimEndingDirectorySeparator(p.Path), full, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Dieser Ordner ist schon eingetragen.");
        }

        var displayName = string.IsNullOrWhiteSpace(name) ? Path.GetFileName(full) : name.Trim();
        if (string.IsNullOrEmpty(displayName))
        {
            displayName = full;
        }

        var id = projects.Add(new Project { Name = displayName, Path = full });
        refreshQueue?.Request(id);
        return Get(id);
    }

    /// <summary>Entfernt das Projekt samt Steckbrief und Notizen; Vorschläge in bestehenden Folgen bleiben.</summary>
    public void Remove(long id)
    {
        if (!projects.Delete(id))
        {
            throw NotFound();
        }
    }

    /// <summary>Speichert die Notizen; leerer Text löscht sie. Der Steckbrief bleibt unberührt.</summary>
    public ProjectView SaveNotes(long id, string? notes)
    {
        var project = Require(id);
        var text = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (text is { Length: > MaxNotesLength })
        {
            throw new BridgeException(BridgeErrorCodes.Validation, $"Notizen dürfen höchstens {MaxNotesLength} Zeichen lang sein.");
        }

        projects.Update(project with { Notes = text });
        return Get(id);
    }

    /// <summary>Fordert sofort einen neuen Steckbrief an („Jetzt aktualisieren“).</summary>
    public ProjectView RefreshBrief(long id)
    {
        var project = Require(id);
        if (refreshQueue is null)
        {
            throw new BridgeException(BridgeErrorCodes.Unavailable, "Steckbriefe können gerade nicht aktualisiert werden.");
        }

        refreshQueue.Request(project.Id, force: true);
        return ToView(project);
    }

    private Project Require(long id) => projects.Get(id) ?? throw NotFound();

    private static BridgeException NotFound() => new(BridgeErrorCodes.NotFound, "Dieses Projekt gibt es nicht mehr.");

    private static ProjectView ToView(Project project) => new()
    {
        Id = project.Id,
        Name = project.Name,
        Path = project.Path,
        Enabled = project.Enabled,
        Brief = ParseBrief(project.Brief),
        Notes = project.Notes,
        BriefStatus = project.BriefStatus.ToString().ToUpperInvariant(),
        BriefUpdatedAt = project.BriefUpdatedAt,
    };

    private static JsonObject? ParseBrief(string? brief)
    {
        if (brief is null)
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(brief) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
