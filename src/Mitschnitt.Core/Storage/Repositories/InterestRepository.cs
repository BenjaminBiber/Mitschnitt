using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>interests</c>.</summary>
public sealed class InterestRepository(Database database) : RepositoryBase(database)
{
    private const string Columns = "id, name, description, predefined, selected, weight, channel_id";

    /// <summary>Fügt ein Interessenthema ein und gibt seine ID zurück.</summary>
    public long Add(Interest interest) => Insert(
        "INSERT INTO interests (name, description, predefined, selected, weight, channel_id) VALUES ($name, $description, $predefined, $selected, $weight, $channel) RETURNING id;",
        Parameters(interest));

    /// <summary>Liest ein Interessenthema oder null.</summary>
    public Interest? Get(long id) => QuerySingle($"SELECT {Columns} FROM interests WHERE id = $id;", Map, ("$id", id));

    /// <summary>Alle Interessenthemen nach ID.</summary>
    public IReadOnlyList<Interest> List() => Query($"SELECT {Columns} FROM interests ORDER BY id;", Map);

    /// <summary>Ausgewählte Interessenthemen nach ID.</summary>
    public IReadOnlyList<Interest> ListSelected() => Query($"SELECT {Columns} FROM interests WHERE selected = 1 ORDER BY id;", Map);

    /// <summary>Schreibt alle Felder zurück.</summary>
    public bool Update(Interest interest) => Execute(
        "UPDATE interests SET name = $name, description = $description, predefined = $predefined, selected = $selected, weight = $weight, channel_id = $channel WHERE id = $id;",
        [.. Parameters(interest), ("$id", interest.Id)]) == 1;

    /// <summary>Stichworte eines Kanals nach ID.</summary>
    public IReadOnlyList<Interest> ListByChannel(long channelId) =>
        Query($"SELECT {Columns} FROM interests WHERE channel_id = $channel ORDER BY id;", Map, ("$channel", channelId));

    /// <summary>Setzt das Gewicht (0,2–2,0).</summary>
    public bool SetWeight(long id, double weight) =>
        Execute("UPDATE interests SET weight = $weight WHERE id = $id;", ("$weight", weight), ("$id", id)) == 1;

    /// <summary>Löscht ein Interessenthema.</summary>
    public bool Delete(long id) => Execute("DELETE FROM interests WHERE id = $id;", ("$id", id)) == 1;

    private static (string, object?)[] Parameters(Interest interest) =>
    [
        ("$name", interest.Name), ("$description", interest.Description), ("$predefined", interest.Predefined),
        ("$selected", interest.Selected), ("$weight", interest.Weight), ("$channel", interest.ChannelId),
    ];

    private static Interest Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        Name = reader.Text("name"),
        Description = reader.TextOrNull("description"),
        Predefined = reader.Bool("predefined"),
        Selected = reader.Bool("selected"),
        Weight = reader.Double("weight"),
        ChannelId = reader.Long("channel_id"),
    };
}
