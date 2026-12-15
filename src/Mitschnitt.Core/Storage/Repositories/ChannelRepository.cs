using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>channels</c>.</summary>
public sealed class ChannelRepository(Database database) : RepositoryBase(database)
{
    private const string Columns =
        "id, name, perspective, template_key, priority, active, position, min_score, freshness_days, max_overview_items, max_briefs, " +
        "search_enabled, search_last_success_at, search_last_error, created_at";

    /// <summary>Fügt einen Kanal am Ende der Reihenfolge ein und gibt seine ID zurück.</summary>
    public long Add(Channel channel) => Insert(
        "INSERT INTO channels (name, perspective, template_key, priority, active, position, min_score, freshness_days, max_overview_items, " +
        "max_briefs, search_enabled, created_at) VALUES ($name, $perspective, $template, $priority, $active, " +
        "(SELECT ifnull(max(position), 0) + 1 FROM channels), $min, $fresh, $items, $briefs, $search, $created) RETURNING id;",
        [.. Parameters(channel), ("$created", channel.CreatedAt)]);

    /// <summary>Liest einen Kanal oder null.</summary>
    public Channel? Get(long id) => QuerySingle($"SELECT {Columns} FROM channels WHERE id = $id;", Map, ("$id", id));

    /// <summary>Alle Kanäle in Anzeigereihenfolge.</summary>
    public IReadOnlyList<Channel> List() => Query($"SELECT {Columns} FROM channels ORDER BY position, id;", Map);

    /// <summary>Aktive Kanäle in Anzeigereihenfolge.</summary>
    public IReadOnlyList<Channel> ListActive() => Query($"SELECT {Columns} FROM channels WHERE active = 1 ORDER BY position, id;", Map);

    /// <summary>Schreibt alle änderbaren Felder zurück; Reihenfolge und Ergebnis des Suchauftrags bleiben.</summary>
    public bool Update(Channel channel) => Execute(
        "UPDATE channels SET name = $name, perspective = $perspective, template_key = $template, priority = $priority, active = $active, " +
        "min_score = $min, freshness_days = $fresh, max_overview_items = $items, max_briefs = $briefs, search_enabled = $search WHERE id = $id;",
        [.. Parameters(channel), ("$id", channel.Id)]) == 1;

    /// <summary>Hält das Ergebnis des Suchauftrags fest; ein Fehler lässt den letzten Erfolg stehen.</summary>
    public bool RecordSearch(long id, DateTimeOffset at, string? error) => Execute(
        "UPDATE channels SET search_last_success_at = CASE WHEN $error IS NULL THEN $at ELSE search_last_success_at END, " +
        "search_last_error = $error WHERE id = $id;",
        ("$at", at), ("$error", error), ("$id", id)) == 1;

    /// <summary>Löscht einen Kanal samt Stichworten, Quellenzuordnungen und Kanalmeldungen.</summary>
    public bool Delete(long id) => Execute("DELETE FROM channels WHERE id = $id;", ("$id", id)) == 1;

    private static (string, object?)[] Parameters(Channel channel) =>
    [
        ("$name", channel.Name), ("$perspective", channel.Perspective), ("$template", channel.TemplateKey), ("$priority", channel.Priority),
        ("$active", channel.Active), ("$min", channel.MinScore), ("$fresh", channel.FreshnessDays), ("$items", channel.MaxOverviewItems),
        ("$briefs", channel.MaxBriefs), ("$search", channel.SearchEnabled),
    ];

    private static Channel Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        Name = reader.Text("name"),
        Perspective = reader.TextOrNull("perspective"),
        TemplateKey = reader.TextOrNull("template_key"),
        Priority = reader.Enum<ChannelPriority>("priority"),
        Active = reader.Bool("active"),
        Position = reader.Int("position"),
        MinScore = reader.IntOrNull("min_score"),
        FreshnessDays = reader.IntOrNull("freshness_days"),
        MaxOverviewItems = reader.IntOrNull("max_overview_items"),
        MaxBriefs = reader.IntOrNull("max_briefs"),
        SearchEnabled = reader.Bool("search_enabled"),
        SearchLastSuccessAt = reader.TimeOrNull("search_last_success_at"),
        SearchLastError = reader.TextOrNull("search_last_error"),
        CreatedAt = reader.Time("created_at"),
    };
}
