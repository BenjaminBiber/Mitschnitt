using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>candidates</c>.</summary>
public sealed class CandidateRepository(Database database) : RepositoryBase(database)
{
    private const string Columns = "id, topic_key, run_id, kind, origin, score, interest_ids, update_of_candidate_id, status, reject_reason";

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
    /// Bewertete, nicht gewählte Kandidaten früherer Läufe ab <paramref name="minScore"/>, beste zuerst, höchstens
    /// <paramref name="limit"/>; Kandidaten zum Nachholen (research.md › R14).
    /// </summary>
    public IReadOnlyList<Candidate> ListLeftovers(long currentRunId, int minScore, int limit) => Query(
        $"SELECT {Columns} FROM candidates WHERE status = 'SCORED' AND origin = 'AUTO' AND run_id <> $run AND score >= $min " +
        "ORDER BY score DESC, id DESC LIMIT $limit;",
        Map, ("$run", currentRunId), ("$min", minScore), ("$limit", limit));

    /// <summary>Setzt die Punktzahl, die Interessen und den Zustand <see cref="CandidateStatus.Scored"/>.</summary>
    public bool SetScore(long id, int score, string interestIds) => Execute(
        "UPDATE candidates SET score = $score, interest_ids = $interests, status = 'SCORED' WHERE id = $id;",
        ("$score", score), ("$interests", interestIds), ("$id", id)) == 1;

    /// <summary>Setzt den Zustand; <paramref name="rejectReason"/> nur bei Ablehnung.</summary>
    public bool SetStatus(long id, CandidateStatus status, string? rejectReason = null) => Execute(
        "UPDATE candidates SET status = $status, reject_reason = $reason WHERE id = $id;",
        ("$status", status), ("$reason", rejectReason), ("$id", id)) == 1;

    /// <summary>Übernimmt das Ergebnis des Vorsortierens (Punktzahl, Art, Interessen, Update-Verweis, Zustand).</summary>
    public bool SetPrefilter(long id, int score, CandidateKind kind, string interestIds, long? updateOf, CandidateStatus status, string? rejectReason) => Execute(
        "UPDATE candidates SET score = $score, kind = $kind, interest_ids = $interests, " +
        "update_of_candidate_id = coalesce($updateOf, update_of_candidate_id), status = $status, reject_reason = $reason WHERE id = $id;",
        ("$score", score), ("$kind", kind), ("$interests", interestIds), ("$updateOf", updateOf), ("$status", status),
        ("$reason", rejectReason), ("$id", id)) == 1;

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
    };
}
