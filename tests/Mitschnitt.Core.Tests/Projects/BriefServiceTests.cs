using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Projects;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Fakes;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Projects;

public sealed class BriefServiceTests : TempDatabase, IDisposable
{
    private const string ValidBrief =
        """{"purpose":"Tray-App für Podcasts","stack":"C#, WPF","structure":"Core und App","openIssues":["Tests fehlen"]}""";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "mitschnitt-brief-" + Guid.NewGuid().ToString("N"));
    private readonly string _projectDir;
    private readonly string _workDir;
    private readonly FakeClaudeRunner _claude = new();
    private readonly FakeTimeProvider _time = new(T0);
    private readonly ProjectRepository _projects;
    private readonly BriefService _service;

    public BriefServiceTests()
    {
        _projectDir = Path.Combine(_root, "projekt");
        _workDir = Path.Combine(_root, "work");
        Directory.CreateDirectory(_projectDir);
        File.WriteAllText(Path.Combine(_projectDir, "README.md"), "# Demo");
        File.WriteAllText(Path.Combine(_projectDir, ".env"), "SECRET=1");
        _projects = new ProjectRepository(Database);
        _service = new BriefService(_projects, _claude, new PromptLibrary(), new ProjectSnapshotBuilder(), _workDir, () => "sonnet", _time);
    }

    private long AddProject(string? notes = "Meine Notiz") =>
        _projects.Add(new Project { Name = "Demo", Path = _projectDir, Notes = notes });

    [Fact]
    public async Task Refresh_StoresBriefAndHash_KeepsNotes()
    {
        var id = AddProject();
        _claude.Enqueue(FakeClaudeRunner.Ok(ValidBrief));

        var result = await _service.RefreshAsync(id, force: false, TestContext.Current.CancellationToken);

        Assert.Equal(BriefStatus.Ready, result.Status);
        var project = _projects.Get(id)!;
        Assert.Equal(BriefStatus.Ready, project.BriefStatus);
        Assert.Equal("Meine Notiz", project.Notes);
        Assert.Equal(T0, project.BriefUpdatedAt);
        Assert.NotNull(project.SnapshotHash);
        Assert.Equal("Tray-App für Podcasts", JsonDocument.Parse(project.Brief!).RootElement.GetProperty("purpose").GetString());
        Assert.False(Directory.Exists(Path.Combine(_workDir, "brief", id.ToString())));
    }

    [Fact]
    public async Task Refresh_UsesReadOnlyToolsInSnapshotFolder()
    {
        var id = AddProject();
        string[]? filesSeen = null;
        _claude.RespondWith(request =>
        {
            filesSeen = Directory.GetFiles(request.WorkingDirectory).Select(Path.GetFileName).ToArray()!;
            return FakeClaudeRunner.Ok(ValidBrief);
        });

        await _service.RefreshAsync(id, force: false, TestContext.Current.CancellationToken);

        var request = Assert.Single(_claude.Requests);
        Assert.Equal(ClaudeTools.ReadOnlyFiles, request.Tools);
        Assert.Equal("brief", request.Step);
        Assert.Equal("sonnet", request.Model);
        Assert.StartsWith(Path.Combine(_workDir, "brief"), request.WorkingDirectory);
        Assert.Contains("README.md", filesSeen!);
        Assert.Contains(ProjectSnapshotBuilder.TreeFileName, filesSeen!);
        Assert.DoesNotContain(".env", filesSeen!);
    }

    [Fact]
    public async Task Refresh_UnchangedHash_SkipsClaudeUnlessForced()
    {
        var id = AddProject();
        _claude.RespondWith(_ => FakeClaudeRunner.Ok(ValidBrief));
        await _service.RefreshAsync(id, force: false, TestContext.Current.CancellationToken);
        _time.Advance(TimeSpan.FromDays(8));

        var result = await _service.RefreshAsync(id, force: false, TestContext.Current.CancellationToken);

        Assert.Equal(BriefStatus.Ready, result.Status);
        Assert.Single(_claude.Requests);
        Assert.Equal(T0.AddDays(8), _projects.Get(id)!.BriefUpdatedAt);

        await _service.RefreshAsync(id, force: true, TestContext.Current.CancellationToken);
        Assert.Equal(2, _claude.Requests.Count);
    }

    [Fact]
    public async Task Refresh_ChangedProject_CallsClaudeAgain()
    {
        var id = AddProject();
        _claude.RespondWith(_ => FakeClaudeRunner.Ok(ValidBrief));
        await _service.RefreshAsync(id, force: false, TestContext.Current.CancellationToken);
        File.WriteAllText(Path.Combine(_projectDir, "README.md"), "# Demo geändert");

        await _service.RefreshAsync(id, force: false, TestContext.Current.CancellationToken);

        Assert.Equal(2, _claude.Requests.Count);
    }

    [Fact]
    public async Task Refresh_MissingFolder_SetsStaleAndKeepsBrief()
    {
        var id = AddProject();
        _claude.Enqueue(FakeClaudeRunner.Ok(ValidBrief));
        await _service.RefreshAsync(id, force: false, TestContext.Current.CancellationToken);
        Directory.Delete(_projectDir, recursive: true);

        var result = await _service.RefreshAsync(id, force: false, TestContext.Current.CancellationToken);

        Assert.Equal(BriefStatus.Stale, result.Status);
        var project = _projects.Get(id)!;
        Assert.Equal(BriefStatus.Stale, project.BriefStatus);
        Assert.NotNull(project.Brief);
        Assert.Equal("Meine Notiz", project.Notes);
    }

    [Fact]
    public async Task Refresh_SchemaErrors_RetriesTwiceThenFailed()
    {
        var id = AddProject();
        _claude.RespondWith(_ => FakeClaudeRunner.Failure(ClaudeOutcomeKind.SchemaError, "purpose fehlt"));

        var result = await _service.RefreshAsync(id, force: false, TestContext.Current.CancellationToken);

        Assert.Equal(BriefStatus.Failed, result.Status);
        Assert.Equal(3, _claude.Requests.Count);
        Assert.Contains("purpose fehlt", _claude.Requests[1].Prompt);
        Assert.Equal(BriefStatus.Failed, _projects.Get(id)!.BriefStatus);
        Assert.Equal("Meine Notiz", _projects.Get(id)!.Notes);
    }

    [Fact]
    public async Task Refresh_ErrorThenOk_RetriesOnce()
    {
        var id = AddProject();
        _claude.Enqueue(FakeClaudeRunner.Failure(ClaudeOutcomeKind.Timeout), FakeClaudeRunner.Ok(ValidBrief));

        var result = await _service.RefreshAsync(id, force: false, TestContext.Current.CancellationToken);

        Assert.Equal(BriefStatus.Ready, result.Status);
        Assert.Equal(2, _claude.Requests.Count);
    }

    [Fact]
    public async Task Refresh_UsageLimit_KeepsStatus()
    {
        var id = AddProject();
        _claude.Enqueue(FakeClaudeRunner.Failure(ClaudeOutcomeKind.UsageLimit));

        var result = await _service.RefreshAsync(id, force: false, TestContext.Current.CancellationToken);

        Assert.Equal(BriefStatus.Pending, result.Status);
        Assert.Equal(ClaudeOutcomeKind.UsageLimit, result.Outcome);
        Assert.Single(_claude.Requests);
        Assert.Equal(BriefStatus.Pending, _projects.Get(id)!.BriefStatus);
    }

    [Fact]
    public void Normalize_TooLong_DropsOpenIssuesUntilFits()
    {
        var issues = Enumerable.Range(0, 8).Select(i => new string('x', 300) + i).ToArray();
        var json = JsonSerializer.Serialize(new
        {
            purpose = new string('p', 1500),
            stack = new string('s', 1000),
            structure = new string('t', 1500),
            openIssues = issues,
        });

        var brief = BriefService.Normalize(json)!;

        Assert.True(brief.Length <= BriefService.MaxBriefLength);
        var count = JsonDocument.Parse(brief).RootElement.GetProperty("openIssues").GetArrayLength();
        Assert.InRange(count, 1, 7);
    }

    [Fact]
    public void Normalize_KeepsUmlautsUnescaped()
    {
        Assert.Contains("für", BriefService.Normalize(ValidBrief));
        Assert.Null(BriefService.Normalize("""{"purpose":"x"}"""));
    }

    [Fact]
    public void IsDue_WeeklyAndPending()
    {
        var ready = new Project { Name = "a", Path = "c:/a", BriefStatus = BriefStatus.Ready, BriefUpdatedAt = T0 };
        Assert.False(BriefService.IsDue(ready, T0.AddDays(6)));
        Assert.True(BriefService.IsDue(ready, T0.AddDays(7)));
        Assert.True(BriefService.IsDue(ready with { BriefStatus = BriefStatus.Pending }, T0));
        Assert.False(BriefService.IsDue(ready with { Enabled = false, BriefStatus = BriefStatus.Pending }, T0));
    }

    [Fact]
    public void Schema_AcceptsValidBrief()
    {
        var schema = new PromptLibrary().GetSchema("brief");
        Assert.Empty(SchemaValidator.Validate(ValidBrief, schema.Json));
    }

    [Fact]
    public async Task Gate_SerializesCallers()
    {
        using var gate = new ClaudeCallGate();
        var first = await gate.EnterAsync(TestContext.Current.CancellationToken);
        Assert.True(gate.IsBusy);
        var second = gate.EnterAsync(TestContext.Current.CancellationToken);
        Assert.False(second.IsCompleted);
        first.Dispose();
        (await second).Dispose();
        Assert.False(gate.IsBusy);
    }

    void IDisposable.Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }

        base.Dispose();
    }
}
