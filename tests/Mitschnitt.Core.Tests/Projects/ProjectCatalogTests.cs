using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Projects;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Projects;

public sealed class ProjectCatalogTests : TempDatabase, IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mitschnitt-catalog-" + Guid.NewGuid().ToString("N"));
    private readonly string _projectDir;
    private readonly ProjectRepository _projects;
    private readonly RecordingQueue _queue = new();
    private readonly ProjectCatalog _catalog;

    public ProjectCatalogTests()
    {
        _projectDir = Path.Combine(_root, "MeinProjekt");
        Directory.CreateDirectory(_projectDir);
        _projects = new ProjectRepository(Database);
        _catalog = new ProjectCatalog(_projects, _queue);
    }

    [Fact]
    public void Add_UsesFolderName_AndRequestsBrief()
    {
        var view = _catalog.Add(_projectDir + Path.DirectorySeparatorChar);

        Assert.Equal("MeinProjekt", view.Name);
        Assert.Equal(_projectDir, view.Path);
        Assert.Equal("PENDING", view.BriefStatus);
        Assert.Equal([(view.Id, false)], _queue.Requests);
    }

    [Fact]
    public void Add_RejectsRelativeMissingAndDuplicate()
    {
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => _catalog.Add("relativ")).Code);
        Assert.Equal(BridgeErrorCodes.Validation, Assert.Throws<BridgeException>(() => _catalog.Add(Path.Combine(_root, "fehlt"))).Code);
        _catalog.Add(_projectDir);
        Assert.Equal(BridgeErrorCodes.Conflict, Assert.Throws<BridgeException>(() => _catalog.Add(_projectDir.ToUpperInvariant())).Code);
    }

    [Fact]
    public void List_ParsesBrief()
    {
        var id = _catalog.Add(_projectDir).Id;
        _projects.SetBrief(id, """{"purpose":"Zweck","stack":"C#","structure":"Core","openIssues":["A"]}""", BriefStatus.Ready,
            DateTimeOffset.UnixEpoch, "h");

        var view = Assert.Single(_catalog.List());

        Assert.Equal("READY", view.BriefStatus);
        Assert.Equal("Zweck", view.Brief!["purpose"]!.GetValue<string>());
    }

    [Fact]
    public void SaveNotes_KeepsBrief_AndValidatesLength()
    {
        var id = _catalog.Add(_projectDir).Id;
        _projects.SetBrief(id, """{"purpose":"Zweck","stack":"C#","structure":"Core","openIssues":[]}""", BriefStatus.Ready, null, "h");

        var view = _catalog.SaveNotes(id, "  Notiz  ");

        Assert.Equal("Notiz", view.Notes);
        Assert.NotNull(view.Brief);
        Assert.Null(_catalog.SaveNotes(id, " ").Notes);
        Assert.Equal(BridgeErrorCodes.Validation,
            Assert.Throws<BridgeException>(() => _catalog.SaveNotes(id, new string('x', ProjectCatalog.MaxNotesLength + 1))).Code);
    }

    [Fact]
    public void RefreshBrief_ForcesRequest()
    {
        var id = _catalog.Add(_projectDir).Id;

        _catalog.RefreshBrief(id);

        Assert.Equal((id, true), _queue.Requests[^1]);
        Assert.Equal(BridgeErrorCodes.NotFound, Assert.Throws<BridgeException>(() => _catalog.RefreshBrief(id + 99)).Code);
    }

    [Fact]
    public void RefreshBrief_WithoutQueue_IsUnavailable()
    {
        var catalog = new ProjectCatalog(_projects);
        var id = catalog.Add(_projectDir).Id;

        Assert.Equal(BridgeErrorCodes.Unavailable, Assert.Throws<BridgeException>(() => catalog.RefreshBrief(id)).Code);
    }

    [Fact]
    public void Remove_DeletesProject()
    {
        var id = _catalog.Add(_projectDir).Id;

        _catalog.Remove(id);

        Assert.Empty(_catalog.List());
        Assert.Equal(BridgeErrorCodes.NotFound, Assert.Throws<BridgeException>(() => _catalog.Remove(id)).Code);
    }

    void IDisposable.Dispose()
    {
        base.Dispose();
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private sealed class RecordingQueue : IBriefRefreshQueue
    {
        public List<(long Id, bool Force)> Requests { get; } = [];

        public void Request(long projectId, bool force = false) => Requests.Add((projectId, force));
    }
}
