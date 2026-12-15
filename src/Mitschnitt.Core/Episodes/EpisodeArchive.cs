using System.Text.Json;
using System.Text.Json.Nodes;
using Mitschnitt.Core.Hosting;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Episodes;

/// <summary>
/// Archiv der Folgen für die Oberfläche: Liste, Detail, Löschen und Ablageort. Gelöscht wird nur im Archiv
/// (Datenbank und <c>media/</c>), nie im Ausgabeordner (spec.md › FR-036).
/// </summary>
public sealed class EpisodeArchive(
    EpisodeRepository episodes,
    EpisodeTopicRepository topics,
    RatingRepository ratings,
    RunRepository runs,
    AppPaths paths)
{
    private readonly EpisodeRepository _episodes = episodes ?? throw new ArgumentNullException(nameof(episodes));
    private readonly EpisodeTopicRepository _topics = topics ?? throw new ArgumentNullException(nameof(topics));
    private readonly RatingRepository _ratings = ratings ?? throw new ArgumentNullException(nameof(ratings));
    private readonly RunRepository _runs = runs ?? throw new ArgumentNullException(nameof(runs));
    private readonly AppPaths _paths = paths ?? throw new ArgumentNullException(nameof(paths));

    /// <summary>Alle Folgen, neueste zuerst.</summary>
    public IReadOnlyList<EpisodeSummary> List()
    {
        var counts = _topics.CountByEpisode();
        return [.. _episodes.List().Select(e => Summarize(e, counts.GetValueOrDefault(e.Id)))];
    }

    /// <summary>Die neueste Folge oder null.</summary>
    public EpisodeSummary? Latest()
    {
        var latest = _episodes.List().FirstOrDefault();
        return latest is null ? null : Summarize(latest, _topics.ListByEpisode(latest.Id).Count);
    }

    /// <summary>Folge mit Themen, Skript und Hinweisen oder null.</summary>
    public EpisodeDetail? Get(long id)
    {
        var episode = _episodes.Get(id);
        if (episode is null)
        {
            return null;
        }

        var ratings = _ratings.ListByEpisode(id).ToDictionary(r => r.EpisodeTopicId);
        var topics = _topics.ListByEpisode(id).Select(t => new EpisodeTopicView
        {
            Id = t.Id,
            Position = t.Position,
            Title = t.Title,
            Summary = t.Summary,
            IsMain = t.IsMain,
            IsShowcase = t.IsShowcase,
            IsUpdate = t.IsUpdate,
            UpdateOfEpisodeId = t.UpdateOfEpisodeId,
            IsTip = t.IsTip,
            ImageUrl = t.ImageUrl,
            Facts = ParseArray(t.Facts),
            Background = ParseArray(t.Background),
            OpenQuestions = ParseArray(t.OpenQuestions),
            Links = ParseArray(t.Links),
            SourceUrls = ParseArray(t.SourceUrls),
            Suggestion = ParseNode(t.Suggestion) as JsonObject,
            Rating = ratings.TryGetValue(t.Id, out var rating) ? DbValue.FromEnum(rating.Value) : null,
            RatingReason = ratings.GetValueOrDefault(t.Id)?.Reason,
            ChannelId = t.ChannelId,
            ChannelName = t.ChannelName,
            Depth = DbValue.FromEnum(t.Depth),
        }).ToList();

        var notes = new List<string>();
        if (!string.IsNullOrWhiteSpace(episode.Notes))
        {
            notes.Add(episode.Notes);
        }

        notes.AddRange(RunNotes.Read(_runs.Get(episode.RunId)?.Notes).Where(n => !notes.Contains(n)));

        return new EpisodeDetail
        {
            Episode = Summarize(episode, topics.Count),
            Script = ParseNode(episode.Script) as JsonObject ?? [],
            Topics = topics,
            Notes = notes,
            MissingChannels = episode.MissingChannels,
            ExportPath = episode.ExportPath,
            ExportStatus = episode.ExportStatus is { } status ? DbValue.FromEnum(status) : null,
        };
    }

    /// <summary>Löscht die Folge aus dem Archiv und ihre Audiodatei unter <c>media/</c>; die Kopie im Ausgabeordner bleibt.</summary>
    /// <returns>false, wenn es die Folge nicht gibt.</returns>
    public bool Delete(long id)
    {
        var episode = _episodes.Get(id);
        if (episode is null || !_episodes.Delete(id))
        {
            return false;
        }

        var audio = MediaUrl.FullPath(_paths.Media, episode.AudioFile);
        if (audio is not null && File.Exists(audio))
        {
            File.Delete(audio);
        }

        return true;
    }

    /// <summary>
    /// Datei oder Ordner, den der Explorer zeigen soll: die Kopie im Ausgabeordner, sonst die Audiodatei im Archiv,
    /// sonst der Medienordner. Null, wenn es die Folge nicht gibt.
    /// </summary>
    public string? Location(long id)
    {
        var episode = _episodes.Get(id);
        if (episode is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(episode.ExportPath) && File.Exists(episode.ExportPath))
        {
            return episode.ExportPath;
        }

        var audio = MediaUrl.FullPath(_paths.Media, episode.AudioFile);
        return audio is not null && File.Exists(audio) ? audio : _paths.Media;
    }

    private static EpisodeSummary Summarize(Episode episode, int topicCount) => new()
    {
        Id = episode.Id,
        RunId = episode.RunId,
        Kind = DbValue.FromEnum(episode.Kind),
        Title = episode.Title,
        Hook = episode.Hook,
        CreatedAt = episode.CreatedAt,
        DurationSeconds = episode.DurationSeconds,
        TopicCount = topicCount,
        IsNothing = episode.Kind == EpisodeKind.Nothing,
        UsesFallbackVoice = episode.AudioVoice == AudioVoice.Windows,
        AudioUrl = MediaUrl.For(episode.AudioFile),
    };

    private static JsonArray ParseArray(string? json) => ParseNode(json) as JsonArray ?? [];

    private static JsonNode? ParseNode(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
