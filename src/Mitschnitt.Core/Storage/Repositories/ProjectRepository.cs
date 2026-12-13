using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>projects</c>.</summary>
public sealed class ProjectRepository(Database database) : RepositoryBase(database)
{
    private const string Columns = "id, name, path, enabled, brief, notes, brief_status, brief_updated_at, snapshot_hash";

    /// <summary>Fügt ein Projekt ein und gibt seine ID zurück.</summary>
    public long Add(Project project) => Insert(
        "INSERT INTO projects (name, path, enabled, brief, notes, brief_status, brief_updated_at, snapshot_hash) " +
        "VALUES ($name, $path, $enabled, $brief, $notes, $status, $updated, $hash) RETURNING id;",
        Parameters(project));

    /// <summary>Liest ein Projekt oder null.</summary>
    public Project? Get(long id) => QuerySingle($"SELECT {Columns} FROM projects WHERE id = $id;", Map, ("$id", id));

    /// <summary>Alle Projekte nach Name.</summary>
    public IReadOnlyList<Project> List() => Query($"SELECT {Columns} FROM projects ORDER BY name, id;", Map);

    /// <summary>Eingeschaltete Projekte nach Name.</summary>
    public IReadOnlyList<Project> ListEnabled() => Query($"SELECT {Columns} FROM projects WHERE enabled = 1 ORDER BY name, id;", Map);

    /// <summary>Schreibt alle Felder zurück.</summary>
    public bool Update(Project project) => Execute(
        "UPDATE projects SET name = $name, path = $path, enabled = $enabled, brief = $brief, notes = $notes, brief_status = $status, " +
        "brief_updated_at = $updated, snapshot_hash = $hash WHERE id = $id;",
        [.. Parameters(project), ("$id", project.Id)]) == 1;

    /// <summary>Setzt den Steckbrief samt Zustand; die Notizen des Nutzers bleiben unberührt.</summary>
    public bool SetBrief(long id, string? brief, BriefStatus status, DateTimeOffset? updatedAt, string? snapshotHash) => Execute(
        "UPDATE projects SET brief = $brief, brief_status = $status, brief_updated_at = $updated, snapshot_hash = $hash WHERE id = $id;",
        ("$brief", brief), ("$status", status), ("$updated", updatedAt), ("$hash", snapshotHash), ("$id", id)) == 1;

    /// <summary>Entfernt ein Projekt samt Steckbrief und Notizen.</summary>
    public bool Delete(long id) => Execute("DELETE FROM projects WHERE id = $id;", ("$id", id)) == 1;

    private static (string, object?)[] Parameters(Project project) =>
    [
        ("$name", project.Name), ("$path", project.Path), ("$enabled", project.Enabled), ("$brief", project.Brief),
        ("$notes", project.Notes), ("$status", project.BriefStatus), ("$updated", project.BriefUpdatedAt), ("$hash", project.SnapshotHash),
    ];

    private static Project Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        Name = reader.Text("name"),
        Path = reader.Text("path"),
        Enabled = reader.Bool("enabled"),
        Brief = reader.TextOrNull("brief"),
        Notes = reader.TextOrNull("notes"),
        BriefStatus = reader.Enum<BriefStatus>("brief_status"),
        BriefUpdatedAt = reader.TimeOrNull("brief_updated_at"),
        SnapshotHash = reader.TextOrNull("snapshot_hash"),
    };
}
