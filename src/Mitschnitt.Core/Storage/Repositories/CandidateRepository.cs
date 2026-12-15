using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>candidates</c>.</summary>
public sealed class CandidateRepository(Database database) : RepositoryBase(database)
{
    private const string Columns = "id, topic_key, run_id, kind, origin, score, interest_ids, update_of_candidate_id, status, reject_reason, " +
        "sentence, scored_at, scored_run_id, scored_channel_ids, duplicate_of_candidate_id";

    /// <summary>Fügt einen Kandidaten ein und gibt seine ID zurück.</summary>
    public long Add(Candidate candidate) => Insert(
        "INSERT INTO candidates (topic_key, run_id, kind, origin, score, interest_ids, update_of_candidate_id, status, reject_reason) " +
        "VALUES ($key, $run, $kind, $origin, $score, $interests, $updateOf, $status, $reason) RETURNING id;",
        ("$key", candidate.TopicKey), ("$run", candidate.RunId), ("$kind", candidate.Kind), ("$origin", candidate.Origin),
        ("$score", candidate.Score), ("$interests", candidate.InterestIds), ("$updateOf", candidate.UpdateOfCandidateId),
        ("$status", candidate.Status), ("$reason", candidate.RejectReason));

    /// <summary>Liest einen Kandidaten oder null.</summary>
    public Candidate? Get(long id) => QuerySingle($"SELECT {Columns} FROM candidates WHERE id = $id;", Map, ("$id", id));

    /// <summary>Liest einen Kandidaten über seinen Themenschlüssel oder null.</summary>
    public Candidate? GetByTopicKey(string topicKey) =>
        QuerySingle($"SELECT {Columns} FROM candidates WHERE topic_key = $key;", Map, ("$key", topicKey));

    /// <summary>Kandidaten eines Laufs, optional nur mit <paramref name="status"/>.</summary>
    public IReadOnlyList<Candidate> ListByRun(long runId, CandidateStatus? status = null) => Query(
        $"SELECT {Columns} FROM candidates WHERE run_id = $run AND ($status IS NULL OR status = $status) ORDER BY id;",
        Map, ("$run", runId), ("$status", status));

    /// <summary>
    /// Automatisch gefundene Meldungen im Zustand <paramref name="status"/> mit mindestens einem Fundstück, das ab
    /// <paramref name="since"/> erschien (ohne Datum: erstmals gesehen wurde), neueste zuerst.
    /// </summary>
    public IReadOnlyList<Candidate> ListFresh(CandidateStatus status, DateTimeOffset since, int limit = int.MaxValue) => Query(
        $"SELECT {Columns} FROM candidates c WHERE c.status = $status AND c.origin = 'AUTO' AND EXISTS (SELECT 1 FROM findings f " +
        "WHERE f.candidate_id = c.id AND ifnull(f.published_at, f.first_seen_at) >= $since) ORDER BY c.id DESC LIMIT $limit;",
        Map, ("$status", status), ("$since", since), ("$limit", limit));

    /// <summary>Noch offener Update-Kandidat (<c>key#u…</c>) zu einem behandelten Themenschlüssel oder null.</summary>
    public Candidate? GetOpenUpdate(string topicKey) => QuerySingle(
        $"SELECT {Columns} FROM candidates WHERE substr(topic_key, 1, length($prefix)) = $prefix AND status IN ('NEW', 'SCORED') " +
        "ORDER BY id DESC LIMIT 1;", Map, ("$prefix", topicKey + "#u"));

    /// <summary>Zahl der Meldungen, die Überblicks-Läufe ab <paramref name="since"/> eingeordnet haben (Tagesobergrenze).</summary>
    public int CountScoredByOverviewSince(DateTimeOffset since) => Convert.ToInt32(Scalar(
        "SELECT COUNT(*) FROM candidates c JOIN runs r ON r.id = c.scored_run_id WHERE r.kind = 'OVERVIEW' AND c.scored_at >= $since;",
        ("$since", since)), System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Setzt die Punktzahl, die Interessen und den Zustand <see cref="CandidateStatus.Scored"/>.</summary>
    public bool SetScore(long id, int score, string interestIds) => Execute(
        "UPDATE candidates SET score = $score, interest_ids = $interests, status = 'SCORED' WHERE id = $id;",
        ("$score", score), ("$interests", interestIds), ("$id", id)) == 1;

    /// <summary>Setzt den Zustand; <paramref name="rejectReason"/> nur bei Ablehnung.</summary>
    public bool SetStatus(long id, CandidateStatus status, string? rejectReason = null) => Execute(
        "UPDATE candidates SET status = $status, reject_reason = $reason WHERE id = $id;",
        ("$status", status), ("$reason", rejectReason), ("$id", id)) == 1;

    /// <summary>
    /// Speichert die Einordnung: Zustand <c>SCORED</c>; Punktzahl, Stichworte, Satz und Update-Verweis aus
    /// <paramref name="candidate"/>. <see cref="Candidate.ScoredChannelIds"/> muss alle bisher bewerteten Kanäle enthalten.
    /// </summary>
    public bool SetClassification(Candidate candidate) => Execute(
        "UPDATE candidates SET status = 'SCORED', reject_reason = NULL, kind = $kind, score = $score, interest_ids = $interests, " +
        "update_of_candidate_id = $updateOf, sentence = $sentence, scored_at = $at, scored_run_id = $run, scored_channel_ids = $channels WHERE id = $id;",
        ("$kind", candidate.Kind), ("$score", candidate.Score), ("$interests", candidate.InterestIds), ("$updateOf", candidate.UpdateOfCandidateId),
        ("$sentence", candidate.Sentence), ("$at", candidate.ScoredAt), ("$run", candidate.ScoredRunId),
        ("$channels", IdList.Format(candidate.ScoredChannelIds)), ("$id", candidate.Id)) == 1;

    /// <summary>
    /// Verwirft eine Meldung als Dublette von <paramref name="originalId"/> und hängt ihre Fundstücke an das Original, damit
    /// es alle Quellen nennt. Die Einordnung zählt für die Tagesobergrenze mit.
    /// </summary>
    public void MarkDuplicate(long id, long originalId, DateTimeOffset scoredAt, long runId) => Execute(
        "UPDATE candidates SET status = 'REJECTED', reject_reason = $reason, duplicate_of_candidate_id = $original, scored_at = $at, " +
        "scored_run_id = $run WHERE id = $id; UPDATE findings SET candidate_id = $original WHERE candidate_id = $id;",
        ("$reason", $"Dublette von Kandidat {originalId}."), ("$original", originalId), ("$at", scoredAt), ("$run", runId), ("$id", id));

    /// <summary>Setzt die Herkunft.</summary>
    public bool SetOrigin(long id, CandidateOrigin origin) => Execute(
        "UPDATE candidates SET origin = $origin WHERE id = $id;", ("$origin", origin), ("$id", id)) == 1;

    private static Candidate Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        TopicKey = reader.Text("topic_key"),
        RunId = reader.Long("run_id"),
        Kind = reader.Enum<CandidateKind>("kind"),
        Origin = reader.Enum<CandidateOrigin>("origin"),
        Score = reader.IntOrNull("score"),
        InterestIds = reader.Text("interest_ids"),
        UpdateOfCandidateId = reader.LongOrNull("update_of_candidate_id"),
        Status = reader.Enum<CandidateStatus>("status"),
        RejectReason = reader.TextOrNull("reject_reason"),
        Sentence = reader.TextOrNull("sentence"),
        ScoredAt = reader.TimeOrNull("scored_at"),
        ScoredRunId = reader.LongOrNull("scored_run_id"),
        ScoredChannelIds = IdList.Parse(reader.Text("scored_channel_ids")),
        DuplicateOfCandidateId = reader.LongOrNull("duplicate_of_candidate_id"),
    };
}
