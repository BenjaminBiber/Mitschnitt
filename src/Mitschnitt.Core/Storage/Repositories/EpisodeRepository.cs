using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>episodes</c>.</summary>
public sealed class EpisodeRepository(Database database) : RepositoryBase(database)
{
    private const string Columns =
        "id, run_id, kind, title, hook, script, audio_file, audio_voice, duration_seconds, export_path, export_status, notes, created_at, missing_channels";

    /// <summary>Legt eine Folge an und gibt ihre ID zurück.</summary>
    public long Add(Episode episode) => Insert(
        "INSERT INTO episodes (run_id, kind, title, hook, script, audio_file, audio_voice, duration_seconds, export_path, export_status, notes, created_at, missing_channels) " +
        "VALUES ($run, $kind, $title, $hook, $script, $audio, $voice, $duration, $exportPath, $exportStatus, $notes, $created, $missing) RETURNING id;",
        ("$run", episode.RunId), ("$kind", episode.Kind), ("$title", episode.Title), ("$hook", episode.Hook), ("$script", episode.Script),
        ("$audio", episode.AudioFile), ("$voice", episode.AudioVoice), ("$duration", episode.DurationSeconds),
        ("$exportPath", episode.ExportPath), ("$exportStatus", episode.ExportStatus), ("$notes", episode.Notes), ("$created", episode.CreatedAt),
        ("$missing", JsonSerializer.Serialize(episode.MissingChannels)));

    /// <summary>Liest eine Folge oder null.</summary>
    public Episode? Get(long id) => QuerySingle($"SELECT {Columns} FROM episodes WHERE id = $id;", Map, ("$id", id));

    /// <summary>Folge eines Laufs oder null.</summary>
    public Episode? GetByRun(long runId) => QuerySingle($"SELECT {Columns} FROM episodes WHERE run_id = $run;", Map, ("$run", runId));

    /// <summary>Alle Folgen, neueste zuerst.</summary>
    public IReadOnlyList<Episode> List() => Query($"SELECT {Columns} FROM episodes ORDER BY created_at DESC, id DESC;", Map);

    /// <summary>Hält Titel, Hook und Skript-JSON fest.</summary>
    public bool SetScript(long id, string title, string hook, string script) => Execute(
        "UPDATE episodes SET title = $title, hook = $hook, script = $script WHERE id = $id;",
        ("$title", title), ("$hook", hook), ("$script", script), ("$id", id)) == 1;

    /// <summary>Ändert Art und Titel, z. B. zur Flaute, wenn die Analyse alle Themen verworfen hat.</summary>
    public bool SetKind(long id, EpisodeKind kind, string title) => Execute(
        "UPDATE episodes SET kind = $kind, title = $title WHERE id = $id;",
        ("$kind", kind), ("$title", title), ("$id", id)) == 1;

    /// <summary>Hält die Audiodatei fest.</summary>
    public bool SetAudio(long id, string? audioFile, AudioVoice? voice, int? durationSeconds) => Execute(
        "UPDATE episodes SET audio_file = $audio, audio_voice = $voice, duration_seconds = $duration WHERE id = $id;",
        ("$audio", audioFile), ("$voice", voice), ("$duration", durationSeconds), ("$id", id)) == 1;

    /// <summary>Hält das Ergebnis des Exports fest.</summary>
    public bool SetExport(long id, string? exportPath, ExportStatus status, string? notes) => Execute(
        "UPDATE episodes SET export_path = $path, export_status = $status, notes = $notes WHERE id = $id;",
        ("$path", exportPath), ("$status", status), ("$notes", notes), ("$id", id)) == 1;

    /// <summary>Löscht eine Folge samt Themenbeiträgen und Bewertungen; Tipps verlieren nur den Verweis.</summary>
    public bool Delete(long id) => Execute("DELETE FROM episodes WHERE id = $id;", ("$id", id)) == 1;

    private static Episode Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        RunId = reader.Long("run_id"),
        Kind = reader.Enum<EpisodeKind>("kind"),
        Title = reader.Text("title"),
        Hook = reader.Text("hook"),
        Script = reader.Text("script"),
        AudioFile = reader.TextOrNull("audio_file"),
        AudioVoice = reader.EnumOrNull<AudioVoice>("audio_voice"),
        DurationSeconds = reader.IntOrNull("duration_seconds"),
        ExportPath = reader.TextOrNull("export_path"),
        ExportStatus = reader.EnumOrNull<ExportStatus>("export_status"),
        Notes = reader.TextOrNull("notes"),
        CreatedAt = reader.Time("created_at"),
        MissingChannels = JsonSerializer.Deserialize<List<string>>(reader.Text("missing_channels")) ?? [],
    };
}
