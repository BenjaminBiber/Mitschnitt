using System.Text.Json.Nodes;

namespace Mitschnitt.Core.Projects;

/// <summary>Projekt für die Oberfläche (<c>projects.list</c>); <see cref="BriefStatus"/> wie data-model.md, z. B. <c>READY</c>.</summary>
public sealed record ProjectView
{
    /// <summary>ID.</summary>
    public required long Id { get; init; }

    /// <summary>Name.</summary>
    public required string Name { get; init; }

    /// <summary>Absoluter Ordner.</summary>
    public required string Path { get; init; }

    /// <summary>Eingeschaltet.</summary>
    public required bool Enabled { get; init; }

    /// <summary>Steckbrief <c>{purpose, stack, structure, openIssues}</c> oder null.</summary>
    public JsonObject? Brief { get; init; }

    /// <summary>Notizen des Nutzers.</summary>
    public string? Notes { get; init; }

    /// <summary><c>PENDING</c>, <c>READY</c>, <c>STALE</c> oder <c>FAILED</c>.</summary>
    public required string BriefStatus { get; init; }

    /// <summary>Letzte Aktualisierung bzw. letzter Versuch.</summary>
    public DateTimeOffset? BriefUpdatedAt { get; init; }
}
