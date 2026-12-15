using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Fakes;
using Mitschnitt.Core.Tests.Sources;
using Mitschnitt.Core.Tests.Storage;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Core.Tests.Pipeline;

public sealed class CollectStepsTests : TempDatabase
{
    private const string NoFindings = """{ "findings": [] }""";

    private readonly FakeTimeProvider _time = new(T0);
    private readonly SettingsStore _settings = new(Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"), "settings.json"));
    private readonly string _work = Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"), "collect-web");
    private readonly ProgressReporter _progress = new();
    private readonly MemorySecretStore _secrets = new();
    private readonly FakeClaudeRunner _runner = new();
    private readonly FakeSource _direct;
    private readonly FakeHttpHandler _xHttp;
    private readonly FakeHttpHandler _redditHttp;
    private readonly DummyStep _next = new(PipelineSteps.Prefilter);
    private readonly List<string> _xQueries = [];
    private HttpStatusCode _xStatus = HttpStatusCode.OK;
    private decimal _xLimit = 5;

    public CollectStepsTests()
    {
        Database.AddChannel();
        _direct = new FakeSource([SourceType.Feed, SourceType.HnStories], source => source.Value == "kaputt"
            ? throw new HttpRequestException("HTTP 500")
            : new SourceFetchResult(
                [DirectFinding.Create(source, $"{source.Value}-1", $"https://example.com/{source.Value}/1", "Titel", "Text", null, T0.AddDays(-1), 10, T0)],
                """{"since":1}"""));
        _runner.RespondWith(_ => FakeClaudeRunner.Ok(NoFindings));
        _xHttp = new FakeHttpHandler(request =>
        {
            var query = Uri.UnescapeDataString(request.RequestUri!.Query);
            _xQueries.Add(query);
            if (_xStatus != HttpStatusCode.OK)
            {
                return FakeHttpHandler.Json("{}", _xStatus);
            }

            var id = _xQueries.Count;
            return FakeHttpHandler.Json($$$"""
                {"data":[{"id":"{{{id}}}","text":"Post {{{id}}}","author_id":"42","created_at":"2026-02-28T10:00:00.000Z"}],
                 "includes":{"users":[{"id":"42","username":"jemand"}]},"meta":{"newest_id":"{{{id}}}"}}
                """);
        });
        _redditHttp = new FakeHttpHandler(request => request.RequestUri!.Host == "www.reddit.com"
            ? FakeHttpHandler.Json("""{"access_token":"tok-1","token_type":"bearer","expires_in":86400}""")
            : FakeHttpHandler.Json("""
                {"data":{"children":[{"kind":"t3","data":{"id":"abc","title":"Claude Code","selftext":"Text","is_self":true,
                  "permalink":"/r/ClaudeAI/comments/abc/x/","author":"n1","created_utc":1772272800,"score":512}}]}}
                """));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private RunRepository Runs => new(Database);

    private SourceRepository Sources => new(Database);

    private FindingRepository Findings => new(Database);

    private CandidateRepository Candidates => new(Database);

    private TipRepository Tips => new(Database);

    private SourceBlockRepository Blocks => new(Database);

    private SourceBlock Block(SourceBlockKind kind, string value)
    {
        var block = new SourceBlock { Kind = kind, Value = value, CreatedAt = T0 };
        return block with { Id = Blocks.Add(block)!.Value };
    }

    private RunCheckpointStore Checkpoints => new(new RunStepRepository(Database), _time);

    private static ClaudeOutcome WebHit(string url) => FakeClaudeRunner.Ok($$"""
        { "findings": [ { "url": "{{url}}", "title": "Treffer", "text": "t", "publishedAt": "2026-02-28T10:00:00Z" } ] }
        """);

    private Source AddSource(SourceType type, string value)
    {
        var id = Sources.Add(new Source { Type = type, Value = value, Label = value });
        return Sources.Get(id)!;
    }

    private async Task<RunStartResult> RunAsync()
    {
        var ledger = new UsageLedger(new UsageLedgerRepository(Database), new ClaudeCallRepository(Database),
            new LimitPolicy(new LimitSettings { XUsdPerMonth = _xLimit }), _time);
        var reddit = new RedditApiSource(new HttpClient(_redditHttp), _secrets, _time);
        IRunStep[] steps =
        [
            new CollectDirectStep(Sources, Findings, [_direct], reddit, _time, Blocks),
            new CollectWebStep(_settings, Sources, Findings, _runner, new PromptLibrary(), _work, reddit, _time, Blocks,
                channels: new ChannelRepository(Database), interests: new InterestRepository(Database)),
            new CollectXApiStep(_settings, Sources, Findings, new HttpClient(_xHttp), _secrets, ledger, _time, Blocks),
            new MergeStep(Sources, Findings, Candidates, Tips, Database.Scopes(_settings, _time), _time, Blocks),
            _next,
        ];
        var orchestrator = new RunOrchestrator(steps, Runs, Checkpoints, new RunLock(Runs), _progress, time: _time);
        return await orchestrator.StartAsync(new RunRequest { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-7) }, Token)
            .WaitAsync(TimeSpan.FromSeconds(10), Token);
    }

    private RunStep? Item(RunStartResult result, string step, Source source) =>
        Checkpoints.Get(result.RunId!.Value, step, SourceItems.Key(source));

    private IReadOnlyList<string> Notes(RunStartResult result) => RunNotes.Read(Runs.Get(result.RunId!.Value)!.Notes);

    private List<long> MergedCandidates(RunStartResult result)
    {
        using var document = JsonDocument.Parse(Checkpoints.Get(result.RunId!.Value, PipelineSteps.Merge)!.Output!);
        return [.. document.RootElement.GetProperty("candidates").EnumerateArray().Select(e => e.GetInt64())];
    }

    [Fact]
    public async Task Suchauftrag_sucht_nach_Blickwinkel_und_Stichworten_nur_fuer_seinen_Kanal()
    {
        var channels = new ChannelRepository(Database);
        var search = Database.AddChannel("Hof", perspective: "Kleiner Milchviehbetrieb.");
        channels.Update(channels.Get(search)! with { SearchEnabled = true });
        var paused = Database.AddChannel("Pausiert", active: false);
        channels.Update(channels.Get(paused)! with { SearchEnabled = true });
        new InterestRepository(Database).Add(new Interest { ChannelId = search, Name = "Melkroboter", Selected = true });
        new InterestRepository(Database).Add(new Interest { ChannelId = search, Name = "Weinbau", Selected = false });
        Block(SourceBlockKind.Domain, "gesperrt.example");
        _runner.RespondWith(_ => FakeClaudeRunner.Ok("""
            { "findings": [
              { "url": "https://hersteller.example/neu", "title": "Neu", "text": "t", "publishedAt": "2026-02-28T10:00:00Z" },
              { "url": "https://hersteller.example/alt", "title": "Alt", "text": "t", "publishedAt": "2026-01-01T10:00:00Z" },
              { "url": "ftp://hersteller.example/x", "title": "Kein Web", "text": "t", "publishedAt": "2026-02-28T10:00:00Z" } ] }
            """));

        var result = await RunAsync();

        var request = Assert.Single(_runner.Requests);
        Assert.Equal(($"channel:{search}", ClaudeTools.Web), (request.ItemKey, request.Tools));
        Assert.Equal(["gesperrt.example"], request.DeniedDomains);
        Assert.Contains("<quelle id=\"profil\"", request.Prompt, StringComparison.Ordinal);
        Assert.Contains("Kleiner Milchviehbetrieb. Stichworte: Melkroboter.", request.Prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("Weinbau", request.Prompt, StringComparison.Ordinal);
        var finding = Assert.Single(Findings.ListByCandidate(Assert.Single(MergedCandidates(result))));
        Assert.Equal((search, null, "https://hersteller.example/neu"), (finding.ChannelId!.Value, finding.SourceId, finding.Url));
        var allowed = Database.Scopes(_settings, _time).Create().Allowed([finding]);
        Assert.Equal(search, Assert.Single(allowed).Id);
        Assert.Equal((T0, null), (channels.Get(search)!.SearchLastSuccessAt!.Value, channels.Get(search)!.SearchLastError));
    }

    [Fact]
    public async Task Ausgefallener_Suchauftrag_wird_Hinweis_und_steht_am_Kanal()
    {
        var channels = new ChannelRepository(Database);
        var search = Database.AddChannel("Hof");
        channels.Update(channels.Get(search)! with { SearchEnabled = true });
        AddSource(SourceType.Feed, "a");
        _runner.RespondWith(_ => FakeClaudeRunner.Failure(ClaudeOutcomeKind.Timeout));

        var result = await RunAsync();

        Assert.Equal(RunStatus.Partial, Runs.Get(result.RunId!.Value)!.Status);
        Assert.Contains(Notes(result), n => n.StartsWith("Suchauftrag „Hof“ ausgefallen:", StringComparison.Ordinal));
        Assert.NotNull(channels.Get(search)!.SearchLastError);
        Assert.Null(channels.Get(search)!.SearchLastSuccessAt);
    }

    [Fact]
    public async Task Direkte_Quellen_mit_Checkpoint_je_Quelle_und_Ausfall_als_Hinweis()
    {
        var feed = AddSource(SourceType.Feed, "a");
        var broken = AddSource(SourceType.Feed, "kaputt");
        var hn = AddSource(SourceType.HnStories, "b");

        var result = await RunAsync();

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        Assert.Equal(1, _next.Executions);
        Assert.Equal(RunStepStatus.Done, Item(result, PipelineSteps.CollectDirect, feed)!.Status);
        Assert.Equal(1, SourceItems.Found(Item(result, PipelineSteps.CollectDirect, hn)!.Output));
        Assert.Equal(RunStepStatus.Failed, Item(result, PipelineSteps.CollectDirect, broken)!.Status);
        Assert.Equal([SourceItems.FailureNote(broken, "HTTP 500")], Notes(result));
        Assert.Equal("""{"since":1}""", Sources.Get(feed.Id)!.Cursor);
        Assert.Null(Sources.Get(feed.Id)!.LastError);
        Assert.Equal("HTTP 500", Sources.Get(broken.Id)!.LastError);
        Assert.Equal(RunStepStatus.Skipped, Checkpoints.Get(result.RunId!.Value, PipelineSteps.CollectWeb)!.Status);
        Assert.Equal(RunStepStatus.Skipped, Checkpoints.Get(result.RunId.Value, PipelineSteps.CollectXApi)!.Status);
        Assert.Equal(2, MergedCandidates(result).Count);
        Assert.All(Candidates.ListByRun(result.RunId.Value), c => Assert.Equal(CandidateOrigin.Auto, c.Origin));
    }

    [Fact]
    public async Task Nach_Abo_Limit_werden_erledigte_Quellen_nicht_wiederholt()
    {
        AddSource(SourceType.Feed, "a");
        var reddit = AddSource(SourceType.Reddit, "r/ClaudeAI");
        var x = AddSource(SourceType.XSearch, "claude");
        _runner.Enqueue(WebHit("https://www.reddit.com/r/ClaudeAI/comments/1"), FakeClaudeRunner.Failure(ClaudeOutcomeKind.UsageLimit));
        _runner.RespondWith(_ => WebHit("https://x.com/jemand/status/1"));
        _progress.Changed += (_, p) =>
        {
            if (p.RunStatus == RunStatus.Paused)
            {
                _time.Advance(TimeSpan.FromHours(1));
            }
        };

        var result = await RunAsync();

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Equal(1, _direct.Calls.Values.Single());
        Assert.Equal([SourceItems.Key(reddit), SourceItems.Key(x), SourceItems.Key(x)], _runner.Requests.Select(r => r.ItemKey));
        Assert.Equal(1, Item(result, PipelineSteps.CollectWeb, reddit)!.Attempts);
        Assert.Equal(2, Item(result, PipelineSteps.CollectWeb, x)!.Attempts);
        Assert.Empty(_xQueries);
        Assert.Equal(3, MergedCandidates(result).Count);
    }

    [Fact]
    public async Task Reddit_mit_API_Zugang_direkt_ohne_Websuche()
    {
        _secrets.Set(RedditApiSource.ClientIdService, "id");
        _secrets.Set(RedditApiSource.ClientSecretService, "geheim");
        var reddit = AddSource(SourceType.Reddit, "ClaudeAI");

        var result = await RunAsync();

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Empty(_runner.Requests);
        Assert.Equal(1, SourceItems.Found(Item(result, PipelineSteps.CollectDirect, reddit)!.Output));
        var candidate = Assert.Single(MergedCandidates(result));
        Assert.Equal(FetchPath.RedditApi, Assert.Single(Findings.ListByCandidate(candidate)).FetchPath);
    }

    [Fact]
    public async Task X_API_nur_fuer_X_Quellen_ohne_Treffer_aus_der_Websuche()
    {
        _secrets.Set(XApiSource.SecretService, "bearer");
        var hit = AddSource(SourceType.XSearch, "mit");
        var empty = AddSource(SourceType.XSearch, "leer");
        var failed = AddSource(SourceType.XSearch, "kaputt");
        _runner.RespondWith(request =>
            request.ItemKey == SourceItems.Key(hit) ? WebHit("https://x.com/jemand/status/7")
            : request.ItemKey == SourceItems.Key(failed) ? FakeClaudeRunner.Failure(ClaudeOutcomeKind.Timeout)
            : FakeClaudeRunner.Ok(NoFindings));

        var result = await RunAsync();

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Equal(2, _xQueries.Count);
        Assert.DoesNotContain(_xQueries, q => q.Contains("query=mit", StringComparison.Ordinal));
        Assert.Null(Item(result, PipelineSteps.CollectXApi, hit));
        Assert.Equal(1, SourceItems.Found(Item(result, PipelineSteps.CollectXApi, empty)!.Output));
        Assert.Equal(1, SourceItems.Found(Item(result, PipelineSteps.CollectXApi, failed)!.Output));
        Assert.Equal(RunStepStatus.Failed, Item(result, PipelineSteps.CollectWeb, failed)!.Status);
        Assert.Equal(3, MergedCandidates(result).Count);
        Assert.Contains(MergedCandidates(result), c => Findings.ListByCandidate(c).Single().FetchPath == FetchPath.XApi);
    }

    [Fact]
    public async Task Ohne_X_API_wird_fehlgeschlagene_X_Websuche_zum_Hinweis()
    {
        AddSource(SourceType.Feed, "a");
        var failed = AddSource(SourceType.XAccount, "kaputt");
        AddSource(SourceType.XAccount, "leer");
        _runner.RespondWith(request => request.ItemKey == SourceItems.Key(failed)
            ? FakeClaudeRunner.Failure(ClaudeOutcomeKind.Error, "Websuche abgebrochen.")
            : FakeClaudeRunner.Ok(NoFindings));

        var result = await RunAsync();

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        Assert.Equal([SourceItems.FailureNote(failed, $"Websuche fehlgeschlagen, {CollectXApiStep.NotConfigured}")], Notes(result));
        var xApi = Checkpoints.Get(result.RunId!.Value, PipelineSteps.CollectXApi)!;
        Assert.Equal(RunStepStatus.Skipped, xApi.Status);
        Assert.Equal(CollectXApiStep.NotConfigured, xApi.Error);
        Assert.Empty(_xQueries);
    }

    [Fact]
    public async Task X_API_ohne_Guthaben_wird_mit_Hinweis_uebersprungen()
    {
        _secrets.Set(XApiSource.SecretService, "bearer");
        _xStatus = HttpStatusCode.PaymentRequired;
        var x = AddSource(SourceType.XSearch, "leer");

        var result = await RunAsync();

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        Assert.Equal(1, _next.Executions);
        Assert.Equal(RunStepStatus.Skipped, Item(result, PipelineSteps.CollectXApi, x)!.Status);
        Assert.Contains(Notes(result), n => n.Contains("HTTP 402", StringComparison.Ordinal));
    }

    [Fact]
    public async Task X_Limit_0_Dollar_nur_Websuche_mit_Hinweis_je_leerer_X_Quelle_und_ohne_Buchung()
    {
        // quickstart.md › V13
        _secrets.Set(XApiSource.SecretService, "bearer");
        _xLimit = 0;
        var hit = AddSource(SourceType.XSearch, "mit");
        var empty = AddSource(SourceType.XAccount, "leer");
        _runner.RespondWith(request => request.ItemKey == SourceItems.Key(hit)
            ? WebHit("https://x.com/jemand/status/7")
            : FakeClaudeRunner.Ok(NoFindings));

        var result = await RunAsync();

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        Assert.Empty(_xQueries);
        Assert.Equal(RunStepStatus.Done, Item(result, PipelineSteps.CollectWeb, hit)!.Status);
        Assert.Equal(RunStepStatus.Skipped, Item(result, PipelineSteps.CollectXApi, empty)!.Status);
        Assert.Null(Item(result, PipelineSteps.CollectXApi, hit));
        Assert.Equal(["Quelle „leer“: X-API: Monatslimit reicht nicht."], Notes(result));
        Assert.Empty(new UsageLedgerRepository(Database).List(UsageService.XApi, "2026-03"));
        Assert.Single(MergedCandidates(result));
        Assert.Equal(1, _next.Executions);
    }

    [Fact]
    public async Task Websuche_ohne_Claude_Anmeldung_blockiert_den_Lauf()
    {
        AddSource(SourceType.Reddit, "r/ClaudeAI");
        _runner.RespondWith(_ => FakeClaudeRunner.Failure(ClaudeOutcomeKind.Auth, "Nicht angemeldet."));

        var result = await RunAsync();

        Assert.Equal(RunStatus.Blocked, result.FinalStatus);
        Assert.Equal(0, _next.Executions);
        Assert.Contains("Nicht angemeldet.", Notes(result));
    }

    [Fact]
    public async Task Alle_Quellen_ausgefallen_und_keine_Tipps_beendet_den_Lauf_mit_FAILED()
    {
        var broken = AddSource(SourceType.Feed, "kaputt");
        var reddit = AddSource(SourceType.Reddit, "r/ClaudeAI");
        _runner.RespondWith(_ => FakeClaudeRunner.Failure(ClaudeOutcomeKind.Timeout, "Zeitüberschreitung."));

        var result = await RunAsync();

        Assert.Equal(RunStatus.Failed, result.FinalStatus);
        Assert.Equal(0, _next.Executions);
        Assert.Equal(RunStepStatus.Failed, Checkpoints.Get(result.RunId!.Value, PipelineSteps.Merge)!.Status);
        Assert.Equal(
            [SourceItems.FailureNote(broken, "HTTP 500"), SourceItems.FailureNote(reddit, "Zeitüberschreitung."), $"{PipelineSteps.Merge}: {MergeStep.AllSourcesFailed}"],
            Notes(result));
        Assert.Empty(Candidates.ListByRun(result.RunId.Value));
    }

    [Fact]
    public async Task Ohne_eingeschaltete_Quelle_und_ohne_Tipps_FAILED()
    {
        var result = await RunAsync();

        Assert.Equal(RunStatus.Failed, result.FinalStatus);
        Assert.Contains($"{PipelineSteps.Merge}: {MergeStep.NoSources}", Notes(result));
    }

    [Fact]
    public async Task Offener_Tipp_traegt_den_Lauf_auch_wenn_alle_Quellen_ausfallen()
    {
        AddSource(SourceType.Feed, "kaputt");
        var tipId = Tips.Add(new Tip { Url = "https://example.com/tipp", Note = "Bitte ansehen", CreatedAt = T0 });

        var first = await RunAsync();

        Assert.Equal(RunStatus.Partial, first.FinalStatus);
        Assert.Equal(1, _next.Executions);
        var candidateId = Assert.Single(MergedCandidates(first));
        Assert.Equal(CandidateOrigin.Tip, Candidates.Get(candidateId)!.Origin);
        var finding = Assert.Single(Findings.ListByCandidate(candidateId));
        Assert.Equal(FetchPath.Tip, finding.FetchPath);
        Assert.Null(finding.SourceId);
        Assert.Equal(MergeStep.TipExternalId(tipId), finding.ExternalId);
        Assert.Equal("Bitte ansehen", finding.Text);

        // Bleibt der Tipp offen, nimmt der nächste Lauf denselben Kandidaten wieder auf.
        Candidates.SetStatus(candidateId, CandidateStatus.Scored);
        _time.Advance(TimeSpan.FromDays(3));

        var second = await RunAsync();

        Assert.Equal(RunStatus.Partial, second.FinalStatus);
        Assert.Equal([candidateId], MergedCandidates(second));
        Assert.Equal(CandidateStatus.Scored, Candidates.Get(candidateId)!.Status);
        Assert.Single(Findings.ListByCandidate(candidateId));
    }

    [Fact]
    public async Task Sperrliste_ueberspringt_gesperrte_Quellen_und_verwirft_gesperrte_Fundstuecke()
    {
        var feed = AddSource(SourceType.Feed, "a");
        var reddit = AddSource(SourceType.Reddit, "LocalLLaMA");
        var x = AddSource(SourceType.XSearch, "claude");
        var subreddit = Block(SourceBlockKind.Subreddit, "localllama");
        Block(SourceBlockKind.Domain, "beispiel.de");
        var account = Block(SourceBlockKind.XAccount, "spammer");
        _runner.RespondWith(_ => WebHit("https://x.com/Spammer/status/1"));

        var result = await RunAsync();

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        var request = Assert.Single(_runner.Requests);
        Assert.Equal($"source:{x.Id}", request.ItemKey);
        Assert.Equal(["beispiel.de"], request.DeniedDomains);
        Assert.Null(Item(result, PipelineSteps.CollectWeb, reddit));
        Assert.Contains(SourceItems.BlockedNote(reddit, subreddit), Notes(result));
        Assert.Contains(MergeStep.BlockedNote(1), Notes(result));
        var candidate = Assert.Single(MergedCandidates(result));
        Assert.Equal(feed.Id, Assert.Single(Findings.ListByCandidate(candidate)).SourceId);
        Assert.Null(Findings.Find(x.Id, "https://x.com/Spammer/status/1")!.CandidateId);

        // Nach dem Aufheben verhält sich die Quelle wie zuvor: das zurückgehaltene Fundstück kommt dazu.
        Blocks.Delete(account.Id);
        Blocks.Delete(subreddit.Id);
        _time.Advance(TimeSpan.FromHours(1));

        var second = await RunAsync();

        Assert.DoesNotContain(MergeStep.BlockedNote(1), Notes(second));
        Assert.Contains(_runner.Requests, r => r.ItemKey == $"source:{reddit.Id}");
        Assert.Contains(MergedCandidates(second), id => Findings.ListByCandidate(id).Any(f => f.Url == "https://x.com/Spammer/status/1"));
    }

    [Fact]
    public async Task Tipp_mit_gesperrter_Adresse_wird_abgelehnt()
    {
        AddSource(SourceType.Feed, "a");
        var block = Block(SourceBlockKind.Domain, "beispiel.de");
        var tipId = Tips.Add(new Tip { Url = "https://www.beispiel.de/tipp", CreatedAt = T0 });

        var result = await RunAsync();

        var tip = Tips.Get(tipId)!;
        Assert.Equal(TipStatus.Rejected, tip.Status);
        Assert.Equal(MergeStep.TipBlockedReason(block), tip.Reason);
        Assert.All(MergedCandidates(result), id => Assert.Equal(CandidateOrigin.Auto, Candidates.Get(id)!.Origin));
    }

    [Fact]
    public async Task Sind_alle_Quellen_gesperrt_gilt_keine_als_eingeschaltet()
    {
        AddSource(SourceType.Reddit, "LocalLLaMA");
        Block(SourceBlockKind.Domain, "reddit.com");

        var result = await RunAsync();

        Assert.Equal(RunStatus.Failed, result.FinalStatus);
        Assert.Empty(_runner.Requests);
        Assert.Contains($"{PipelineSteps.Merge}: {MergeStep.NoSources}", Notes(result));
    }
    private long AddLeftover(long runId, int score, CandidateStatus status, DateTimeOffset? published, string url)
    {
        var id = Candidates.Add(new Candidate { TopicKey = $"url:{url}", RunId = runId, Kind = CandidateKind.Tool, Origin = CandidateOrigin.Auto });
        Candidates.SetClassification(Candidates.Get(id)! with { Score = score, ScoredAt = T0, ScoredRunId = runId });
        Candidates.SetStatus(id, status);
        var finding = Findings.AddIfNew(new Finding
        {
            ExternalId = url, Url = url, Title = url, Text = "Text", PublishedAt = published, FetchPath = FetchPath.Direct,
            FirstSeenAt = T0.AddDays(-1),
        })!.Value;
        Findings.AssignCandidate(finding, id);
        return id;
    }

    [Fact]
    public async Task Holt_bewertete_nie_gewaehlte_Kandidaten_frueherer_Laeufe_nach()
    {
        AddSource(SourceType.Feed, "a");
        var earlier = Runs.Add(new Run { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-8), StartedAt = T0.AddDays(-1) });
        Runs.SetStatus(earlier, RunStatus.Succeeded, T0.AddDays(-1));
        var fresh = AddLeftover(earlier, 70, CandidateStatus.Scored, T0.AddDays(-2), "https://agrar.example/horsch");
        var undated = AddLeftover(earlier, 60, CandidateStatus.Scored, null, "https://agrar.example/ohne-datum");
        var weak = AddLeftover(earlier, 59, CandidateStatus.Scored, T0.AddDays(-1), "https://agrar.example/schwach");
        var old = AddLeftover(earlier, 90, CandidateStatus.Scored, T0.AddDays(-8), "https://agrar.example/alt");
        var covered = AddLeftover(earlier, 90, CandidateStatus.Covered, T0.AddDays(-1), "https://agrar.example/behandelt");
        var pending = AddLeftover(earlier, 0, CandidateStatus.New, T0.AddDays(-1), "https://agrar.example/offen");

        var result = await RunAsync();

        var merged = MergedCandidates(result);
        Assert.Contains(fresh, merged);
        Assert.Contains(undated, merged);
        // Über die Mindestpunktzahl entscheidet erst SELECT, denn sie gilt je Kanal.
        Assert.Contains(weak, merged);
        Assert.Contains(pending, merged);
        Assert.DoesNotContain(old, merged);
        Assert.DoesNotContain(covered, merged);
        Assert.Equal(CandidateStatus.Scored, Candidates.Get(fresh)!.Status);
        Assert.Equal(CandidateStatus.Scored, Candidates.Get(old)!.Status);
    }
}
