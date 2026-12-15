using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Sources;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Pipeline;

/// <summary>Privater Feed von der Einrichtung bis zum Kandidaten im Lauf; die Adresse taucht nirgends im Klartext auf.</summary>
public sealed class PrivateFeedRunTests : TempDatabase
{
    private const string Secret = "https://beispiel.substack.com/feed?token=GEHEIM-123456";

    private readonly FakeTimeProvider _time = new(T0);
    private readonly MemorySecretStore _secrets = new();
    private HttpStatusCode _status = HttpStatusCode.OK;

    public PrivateFeedRunTests() => Database.AddChannel();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private RunRepository Runs => new(Database);

    private SourceRepository Sources => new(Database);

    private RunCheckpointStore Checkpoints => new(new RunStepRepository(Database), _time);

    private async Task<RunStartResult> RunAsync(FakeHttpHandler http)
    {
        var feed = new FeedSource(http.Client(), _time, _secrets.Get);
        IRunStep[] steps =
        [
            new CollectDirectStep(Sources, new FindingRepository(Database), [feed], null, _time),
            new MergeStep(Sources, new FindingRepository(Database), new CandidateRepository(Database), new TipRepository(Database),
                Database.Scopes(new SettingsStore(Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"), "settings.json")), _time), _time),
            new DummyStep(PipelineSteps.Prefilter),
        ];
        var orchestrator = new RunOrchestrator(steps, Runs, Checkpoints, new RunLock(Runs), new ProgressReporter(), time: _time);
        return await orchestrator.StartAsync(new RunRequest { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-7) }, Token)
            .WaitAsync(TimeSpan.FromSeconds(10), Token);
    }

    private FakeHttpHandler Http() => new(request => _status == HttpStatusCode.OK
        ? FakeHttpHandler.Ok(PrivateFeedTests.Rss)
        : throw new HttpRequestException($"Antwort {(int)_status} von {request.RequestUri}", null, _status));

    [Fact]
    public async Task Privater_Feed_liefert_einen_Kandidaten_ohne_die_Adresse_zu_speichern()
    {
        var http = Http();
        var catalog = new SourceCatalog(Sources, new FindingRepository(Database), _secrets);
        var view = await catalog.AddPrivateFeedAsync(Secret, "Abo-Newsletter", Token);

        var result = await RunAsync(http);

        Assert.Equal(Secret, http.Requests.Single().RequestUri!.AbsoluteUri);
        using var merge = JsonDocument.Parse(Checkpoints.Get(result.RunId!.Value, PipelineSteps.Merge)!.Output!);
        Assert.Single(merge.RootElement.GetProperty("candidates").EnumerateArray());
        var candidate = Assert.Single(new CandidateRepository(Database).ListByRun(result.RunId.Value));
        Assert.Equal(CandidateOrigin.Auto, candidate.Origin);
        Assert.Contains("ausgabe-12", candidate.TopicKey, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("GEHEIM", Sources.Get(view.Id)!.Value + Sources.Get(view.Id)!.Cursor, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fehler_landet_ohne_Adresse_in_Quelle_und_Laufhinweis()
    {
        var catalog = new SourceCatalog(Sources, new FindingRepository(Database), _secrets);
        var view = await catalog.AddPrivateFeedAsync(Secret, "Abo-Newsletter", Token);
        _status = HttpStatusCode.Unauthorized;

        var result = await RunAsync(Http());

        var error = Sources.Get(view.Id)!.LastError;
        Assert.NotNull(error);
        Assert.Contains("401", error, StringComparison.Ordinal);
        Assert.DoesNotContain("GEHEIM", error, StringComparison.Ordinal);
        Assert.DoesNotContain("GEHEIM", Runs.Get(result.RunId!.Value)!.Notes, StringComparison.Ordinal);
        Assert.Contains("Abo-Newsletter", Runs.Get(result.RunId.Value)!.Notes, StringComparison.Ordinal);
    }
}
