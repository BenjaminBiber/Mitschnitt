using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Fakes;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Claude;

public sealed class ClaudeCliRunnerTests : TempDatabase
{
    private const string ClaudePath = @"C:\Tools\claude.exe";

    private readonly FakeTimeProvider _time = new(T0);
    private readonly ClaudeCallRepository _calls;

    public ClaudeCliRunnerTests()
    {
        _calls = new ClaudeCallRepository(Database);
    }

    private static string WorkingDirectory { get; } = Path.Combine(Path.GetTempPath(), "mitschnitt-tests-work");

    private ClaudeCliRunner Runner(IClaudeProcessStarter starter, string? path = ClaudePath, ClaudeProfile? profile = null) =>
        new(path, profile ?? ClaudeProfile.Standard, starter, _calls, _time);

    private static ClaudeRequest Request(string schema = ClaudeFixtures.StadtSchema, TimeSpan? timeout = null) => new()
    {
        Step = "prefilter",
        ItemKey = "topic-7",
        Model = "haiku",
        Tools = ClaudeTools.Web,
        SystemPrompt = "Regeln",
        Prompt = "Nenne eine Stadt – mit Umlaut ä.",
        JsonSchema = schema,
        WorkingDirectory = WorkingDirectory,
        Timeout = timeout ?? TimeSpan.FromMinutes(10),
        Effort = "low",
    };

    private IReadOnlyList<ClaudeCallRecord> Booked() => _calls.ListBetween(T0.AddDays(-1), T0.AddDays(1));

    [Fact]
    public async Task Ok_liefert_Ergebnis_schreibt_stdin_und_bucht_Verbrauch()
    {
        var starter = FakeClaudeProcessStarter.Returning(ClaudeFixtures.Load("schema-ok.json"));
        var profile = new ClaudeProfile("arbeit", @"C:\Users\x\.mcacc\profiles\arbeit\claude");

        var outcome = await Runner(starter, profile: profile).RunAsync(Request(), TestContext.Current.CancellationToken);

        Assert.Equal(ClaudeOutcomeKind.Ok, outcome.Kind);
        Assert.Equal("""{"stadt":"Berlin"}""", outcome.StructuredJson);
        Assert.Equal("""{"stadt":"Berlin"}""", outcome.RawResult);
        Assert.Null(outcome.Message);

        var start = Assert.Single(starter.Started);
        Assert.Equal(ClaudePath, start.FileName);
        Assert.Equal(WorkingDirectory, start.WorkingDirectory);
        Assert.Equal(profile, start.Profile);
        Assert.Equal(
            ClaudeArguments.Build("haiku", ClaudeTools.Web, ClaudeFixtures.StadtSchema, "Regeln", "low"), start.Arguments);
        var process = Assert.Single(starter.Processes);
        Assert.Equal("Nenne eine Stadt – mit Umlaut ä.", process.Input);
        Assert.True(process.InputClosed);
        Assert.True(process.Disposed);
        Assert.False(process.Killed);

        var call = Assert.Single(Booked());
        Assert.Equal(new ClaudeCallRecord
        {
            Id = call.Id, RunId = null, Step = "prefilter", ItemKey = "topic-7", Model = "haiku", InputTokens = 2, OutputTokens = 56,
            CacheReadTokens = 2858, CacheCreationTokens = 379, WebSearches = 0, WebFetches = 0, ReportedCostUsd = 0.00013258,
            DurationMs = 665, NumTurns = 2, Outcome = ClaudeCallOutcome.Ok, At = T0,
        }, call);
    }

    [Fact]
    public async Task Websuchen_werden_gebucht()
    {
        var starter = FakeClaudeProcessStarter.Returning(ClaudeFixtures.Load("websearch-ok.json"));
        const string schema = """{"type":"object","required":["posts"],"properties":{"posts":{"type":"array"}}}""";

        var outcome = await Runner(starter).RunAsync(Request(schema), TestContext.Current.CancellationToken);

        Assert.Equal(ClaudeOutcomeKind.Ok, outcome.Kind);
        Assert.Equal(1, Assert.Single(Booked()).WebSearches);
    }

    [Fact]
    public async Task Verletztes_Schema_ist_SchemaError_mit_Hinweis()
    {
        var starter = FakeClaudeProcessStarter.Returning(ClaudeFixtures.Load("schema-ok.json"));
        const string schema = """{"type":"object","required":["land"],"properties":{"land":{"type":"string"}},"additionalProperties":false}""";

        var outcome = await Runner(starter).RunAsync(Request(schema), TestContext.Current.CancellationToken);

        Assert.Equal(ClaudeOutcomeKind.SchemaError, outcome.Kind);
        Assert.Equal("$.land: fehlt; $.stadt: nicht erlaubt", outcome.Message);
        Assert.Equal("""{"stadt":"Berlin"}""", outcome.StructuredJson);
        Assert.Equal(ClaudeCallOutcome.SchemaError, Assert.Single(Booked()).Outcome);
    }

    [Fact]
    public async Task Fehlendes_Ergebnis_ist_SchemaError()
    {
        var starter = FakeClaudeProcessStarter.Returning(ClaudeFixtures.Response(false, "Berlin"));

        var outcome = await Runner(starter).RunAsync(Request(), TestContext.Current.CancellationToken);

        Assert.Equal(ClaudeOutcomeKind.SchemaError, outcome.Kind);
        Assert.Null(outcome.StructuredJson);
        Assert.Equal("Berlin", outcome.RawResult);
    }

    [Fact]
    public async Task Anmeldefehler_aus_Fixture_ist_Auth()
    {
        var starter = FakeClaudeProcessStarter.Returning(ClaudeFixtures.Load("auth-error.json"), exitCode: 1);

        var outcome = await Runner(starter).RunAsync(Request(), TestContext.Current.CancellationToken);

        Assert.Equal(ClaudeOutcomeKind.Auth, outcome.Kind);
        Assert.Equal("Not logged in · Please run /login", outcome.Message);
        var call = Assert.Single(Booked());
        Assert.Equal(ClaudeCallOutcome.Auth, call.Outcome);
        Assert.Equal(62, call.DurationMs);
    }

    [Theory]
    [InlineData("Failed to authenticate: OAuth session expired. Please run /login")]
    [InlineData("Invalid API key · Please run /login")]
    public async Task Weitere_Anmeldefehler_sind_Auth(string result)
    {
        var starter = FakeClaudeProcessStarter.Returning(ClaudeFixtures.Response(true, result), exitCode: 1);

        var outcome = await Runner(starter).RunAsync(Request(), TestContext.Current.CancellationToken);

        Assert.Equal(ClaudeOutcomeKind.Auth, outcome.Kind);
    }

    [Theory]
    [InlineData(429, "API Error: 429")]
    [InlineData(null, "Claude AI usage limit reached|1765400000")]
    [InlineData(null, "5-hour limit reached ∙ resets 3pm")]
    public async Task Limit_ist_UsageLimit(int? status, string result)
    {
        var starter = FakeClaudeProcessStarter.Returning(ClaudeFixtures.Response(true, result, status), exitCode: 1);

        var outcome = await Runner(starter).RunAsync(Request(), TestContext.Current.CancellationToken);

        Assert.Equal(ClaudeOutcomeKind.UsageLimit, outcome.Kind);
        Assert.Equal(ClaudeCallOutcome.UsageLimit, Assert.Single(Booked()).Outcome);
    }

    [Fact]
    public async Task Anderer_Fehler_ist_Error()
    {
        var starter = FakeClaudeProcessStarter.Returning(ClaudeFixtures.Response(true, "API Error: 500 Internal server error", 500), exitCode: 1);

        var outcome = await Runner(starter).RunAsync(Request(), TestContext.Current.CancellationToken);

        Assert.Equal(ClaudeOutcomeKind.Error, outcome.Kind);
        Assert.Equal("API Error: 500 Internal server error", outcome.Message);
        Assert.Equal(ClaudeCallOutcome.Error, Assert.Single(Booked()).Outcome);
    }

    [Theory]
    [InlineData("", "error: unknown option '--restricted'", ClaudeOutcomeKind.Error, "error: unknown option '--restricted'")]
    [InlineData("", "", ClaudeOutcomeKind.Error, "claude endete mit Exit-Code 1 ohne Ausgabe.")]
    [InlineData("kaputt", "Not logged in · Please run /login", ClaudeOutcomeKind.Auth, "Not logged in · Please run /login")]
    [InlineData("", "Rate limit exceeded", ClaudeOutcomeKind.UsageLimit, "Rate limit exceeded")]
    public async Task Unlesbare_Ausgabe_wird_ueber_stderr_klassifiziert(string stdout, string stderr, ClaudeOutcomeKind kind, string message)
    {
        var starter = FakeClaudeProcessStarter.Returning(stdout, stderr, exitCode: 1);

        var outcome = await Runner(starter).RunAsync(Request(), TestContext.Current.CancellationToken);

        Assert.Equal(kind, outcome.Kind);
        Assert.Equal(message, outcome.Message);
        Assert.Equal(ClaudeUsage.Empty with { DurationMs = 0 }, outcome.Usage);
    }

    [Fact]
    public async Task Zeitgrenze_beendet_Prozessbaum_und_ist_Timeout()
    {
        var starter = new FakeClaudeProcessStarter(_ => new FakeClaudeProcess(hang: true));

        var task = Runner(starter).RunAsync(Request(timeout: TimeSpan.FromMinutes(15)), TestContext.Current.CancellationToken);
        Assert.False(task.IsCompleted);
        _time.Advance(TimeSpan.FromMinutes(15));
        var outcome = await task;

        Assert.Equal(ClaudeOutcomeKind.Timeout, outcome.Kind);
        Assert.Equal("Zeitgrenze von 15 min überschritten, Prozess beendet.", outcome.Message);
        var process = Assert.Single(starter.Processes);
        Assert.True(process.Killed);
        Assert.True(process.Disposed);
        var call = Assert.Single(Booked());
        Assert.Equal(ClaudeCallOutcome.Timeout, call.Outcome);
        Assert.Equal(15 * 60 * 1000, call.DurationMs);
        Assert.Equal(T0, call.At);
    }

    [Fact]
    public async Task Abbruch_beendet_Prozessbaum_ohne_Buchung()
    {
        var starter = new FakeClaudeProcessStarter(_ => new FakeClaudeProcess(hang: true));
        using var cancellation = new CancellationTokenSource();

        var task = Runner(starter).RunAsync(Request(), cancellation.Token);
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.True(Assert.Single(starter.Processes).Killed);
        Assert.Empty(Booked());
    }

    [Fact]
    public async Task Fehlendes_Programm_ist_NotInstalled_ohne_Start_und_Buchung()
    {
        var starter = FakeClaudeProcessStarter.Returning("");

        var outcome = await Runner(starter, path: null).RunAsync(Request(), TestContext.Current.CancellationToken);

        Assert.Equal(ClaudeOutcomeKind.NotInstalled, outcome.Kind);
        Assert.Equal("claude wurde nicht gefunden.", outcome.Message);
        Assert.Empty(starter.Started);
        Assert.Empty(Booked());
    }

    [Fact]
    public async Task Nicht_startbarer_Prozess_ist_NotInstalled()
    {
        var outcome = await Runner(FakeClaudeProcessStarter.Failing()).RunAsync(Request(), TestContext.Current.CancellationToken);

        Assert.Equal(ClaudeOutcomeKind.NotInstalled, outcome.Kind);
        Assert.StartsWith("claude ließ sich nicht starten:", outcome.Message);
        Assert.Empty(Booked());
    }

    [Fact]
    public async Task Verbotene_Argumente_werden_nie_gestartet()
    {
        var starter = FakeClaudeProcessStarter.Returning("");
        var request = Request() with { Effort = "max" };

        await Assert.ThrowsAsync<ArgumentException>(() => Runner(starter).RunAsync(request, TestContext.Current.CancellationToken));
        Assert.Empty(starter.Started);
    }

    [Fact]
    public async Task Vorpruefung_liest_Version_und_bucht_Probeaufruf()
    {
        var starter = new FakeClaudeProcessStarter(info => info.Arguments is ["--version"]
            ? new FakeClaudeProcess("2.1.302 (Claude Code)\n")
            : new FakeClaudeProcess(ClaudeFixtures.Response(false, """{"ok":true}""", structuredJson: """{"ok":true}""")));

        var result = await Runner(starter).CheckAsync(WorkingDirectory, TestContext.Current.CancellationToken);

        Assert.Equal(new ClaudePreflightResult("2.1.302", ClaudeOutcomeKind.Ok, null), result);
        Assert.Equal(2, starter.Started.Count);
        var probe = starter.Started[1].Arguments;
        Assert.Equal("haiku", probe[probe.ToList().IndexOf("--model") + 1]);
        Assert.Equal("", probe[probe.ToList().IndexOf("--tools") + 1]);
        Assert.DoesNotContain("--allowedTools", probe);
        var call = Assert.Single(Booked());
        Assert.Equal(ClaudeCliRunner.PreflightStep, call.Step);
        Assert.Null(call.RunId);
    }

    [Fact]
    public async Task Vorpruefung_meldet_Klassifikation_des_Probeaufrufs()
    {
        var starter = new FakeClaudeProcessStarter(info => info.Arguments is ["--version"]
            ? new FakeClaudeProcess("2.2.0 (Claude Code)")
            : new FakeClaudeProcess(ClaudeFixtures.Load("auth-error.json"), exitCode: 1));

        var result = await Runner(starter).CheckAsync(WorkingDirectory, TestContext.Current.CancellationToken);

        Assert.Equal(new ClaudePreflightResult("2.2.0", ClaudeOutcomeKind.Auth, "Not logged in · Please run /login"), result);
    }

    [Fact]
    public async Task Vorpruefung_lehnt_alte_Version_ab()
    {
        var starter = FakeClaudeProcessStarter.Returning("2.0.77 (Claude Code)");

        var result = await Runner(starter).CheckAsync(WorkingDirectory, TestContext.Current.CancellationToken);

        Assert.Equal(ClaudeOutcomeKind.Error, result.Kind);
        Assert.Equal("2.0.77", result.Version);
        Assert.Single(starter.Started);
        Assert.Empty(Booked());
    }

    [Theory]
    [InlineData("2.1.231")]
    [InlineData("2.1.258")]
    public async Task Vorpruefung_lehnt_Version_unter_der_Mindestversion_ohne_Probeaufruf_ab(string version)
    {
        var starter = FakeClaudeProcessStarter.Returning($"{version} (Claude Code)");

        var result = await Runner(starter).CheckAsync(WorkingDirectory, TestContext.Current.CancellationToken);

        Assert.Equal(ClaudeOutcomeKind.Error, result.Kind);
        Assert.Contains("mindestens 2.1.259", result.Message);
        Assert.Single(starter.Started);
        Assert.Empty(Booked());
    }

    [Fact]
    public async Task Vorpruefung_startet_Probeaufruf_ab_der_Mindestversion()
    {
        var starter = new FakeClaudeProcessStarter(info => info.Arguments is ["--version"]
            ? new FakeClaudeProcess("2.1.259 (Claude Code)\n")
            : new FakeClaudeProcess(ClaudeFixtures.Response(false, """{"ok":true}""", structuredJson: """{"ok":true}""")));

        var result = await Runner(starter).CheckAsync(WorkingDirectory, TestContext.Current.CancellationToken);

        Assert.Equal(new ClaudePreflightResult("2.1.259", ClaudeOutcomeKind.Ok, null), result);
        Assert.Equal(2, starter.Started.Count);
    }

    [Fact]
    public async Task Vorpruefung_ohne_Programm_ist_NotInstalled()
    {
        var notFound = await Runner(FakeClaudeProcessStarter.Returning(""), path: null).CheckAsync(WorkingDirectory, TestContext.Current.CancellationToken);
        var notStartable = await Runner(FakeClaudeProcessStarter.Failing()).CheckAsync(WorkingDirectory, TestContext.Current.CancellationToken);

        Assert.Equal(new ClaudePreflightResult(null, ClaudeOutcomeKind.NotInstalled, "claude wurde nicht gefunden."), notFound);
        Assert.Equal(ClaudeOutcomeKind.NotInstalled, notStartable.Kind);
        Assert.Null(notStartable.Version);
    }

    [Fact]
    public async Task Version_mit_Zeitgrenze_wird_beendet()
    {
        var starter = new FakeClaudeProcessStarter(_ => new FakeClaudeProcess(hang: true));

        var task = Runner(starter).GetVersionAsync(WorkingDirectory, TestContext.Current.CancellationToken);
        _time.Advance(TimeSpan.FromSeconds(30));

        Assert.Null(await task);
        Assert.True(Assert.Single(starter.Processes).Killed);
    }

    [Fact]
    public async Task FakeClaudeRunner_liefert_Warteschlange_dann_Antwortfunktion()
    {
        var runner = new FakeClaudeRunner()
            .Enqueue(FakeClaudeRunner.Failure(ClaudeOutcomeKind.SchemaError))
            .RespondWith(r => FakeClaudeRunner.Ok($$"""{"step":"{{r.Step}}"}"""));

        var first = await runner.RunAsync(Request(), TestContext.Current.CancellationToken);
        var second = await runner.RunAsync(Request(), TestContext.Current.CancellationToken);

        Assert.Equal(ClaudeOutcomeKind.SchemaError, first.Kind);
        Assert.Equal("""{"step":"prefilter"}""", second.StructuredJson);
        Assert.Equal(2, runner.Requests.Count);
    }
}
