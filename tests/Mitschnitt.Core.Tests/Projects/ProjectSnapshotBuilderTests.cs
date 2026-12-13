using Mitschnitt.Core.Projects;

namespace Mitschnitt.Core.Tests.Projects;

public sealed class ProjectSnapshotBuilderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mitschnitt-snap-" + Guid.NewGuid().ToString("N"));
    private readonly string _project;
    private readonly string _target;

    public ProjectSnapshotBuilderTests()
    {
        _project = Path.Combine(_root, "project");
        _target = Path.Combine(_root, "target");
        Directory.CreateDirectory(_project);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    private void Write(string relative, string content)
    {
        var path = Path.Combine(_project, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private void WriteBytes(string relative, byte[] content)
    {
        var path = Path.Combine(_project, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }

    [Fact]
    public void Uebernimmt_Dokumente_Projektdateien_und_Quellen()
    {
        Write("README.md", "# Demo");
        Write("CLAUDE.md", "regeln");
        Write("docs/guide/intro.md", "intro");
        Write("docs/bild.txt", "kein md");
        Write("specs/001/spec.md", "spec");
        Write("specs/001/tasks.md", "tasks");
        Write("src/App/App.csproj", "<Project />");
        Write("src/App/Program.cs", "class P {}");
        Write("package.json", "{}");
        Write("appsettings.json", "{}");

        var snapshot = new ProjectSnapshotBuilder().Build(_project, _target);

        Assert.Equal(
            new[] { "CLAUDE.md", "README.md", "docs/guide/intro.md", "package.json", "specs/001/spec.md", "src/App/App.csproj", "src/App/Program.cs" },
            snapshot.Files);
        Assert.True(File.Exists(Path.Combine(_target, "src", "App", "Program.cs")));
        Assert.Equal(64, snapshot.Hash.Length);
    }

    [Fact]
    public void Schliesst_Geheimnisse_BuildOrdner_und_Binaerdateien_aus()
    {
        Write("README.md", "# Demo");
        Write(".env", "KEY=1");
        Write(".env.local", "KEY=2");
        Write("certs/server.pem", "x");
        Write("src/my-secrets.cs", "x");
        Write("src/appsettings.Development.json", "{}");
        Write("src/settings.local.json", "{}");
        Write(".npmrc", "token");
        Write("node_modules/lib/index.js", "x");
        Write("bin/Debug/a.cs", "x");
        Write("obj/b.cs", "x");
        Write(".git/config", "x");
        WriteBytes("src/blob.js", new byte[] { 1, 2, 0, 3 });
        Write("src/ok.js", "ok");

        var snapshot = new ProjectSnapshotBuilder().Build(_project, _target);

        Assert.Equal(new[] { "README.md", "src/ok.js" }, snapshot.Files);
        var tree = File.ReadAllText(Path.Combine(_target, ProjectSnapshotBuilder.TreeFileName));
        Assert.DoesNotContain(".env", tree);
        Assert.DoesNotContain("node_modules", tree);
        Assert.DoesNotContain("obj/", tree);
        Assert.Contains("src/blob.js", tree);
        Assert.False(File.Exists(Path.Combine(_target, ".env")));
    }

    [Fact]
    public void Groessenlimits_greifen()
    {
        Write("src/big.cs", new string('a', 21 * 1024));
        for (var i = 0; i < 5; i++)
        {
            Write($"src/many/f{i}.cs", "x");
        }

        Write("lib/one.cs", "y");

        var snapshot = new ProjectSnapshotBuilder(maxSourceFiles: 3).Build(_project, _target);

        Assert.DoesNotContain("src/big.cs", snapshot.Files);
        Assert.Equal(new[] { "src/many/f0.cs", "src/many/f1.cs", "src/many/f2.cs" }, snapshot.Files);
    }

    [Fact]
    public void Gesamtlimit_greift()
    {
        Write("a/one.cs", new string('a', 600));
        Write("a/two.cs", new string('b', 600));

        var snapshot = new ProjectSnapshotBuilder(maxTotalBytes: 1000).Build(_project, _target);

        Assert.Equal(new[] { "a/one.cs" }, snapshot.Files);
        Assert.Equal(600, snapshot.TotalBytes);
    }

    [Fact]
    public void Hash_ist_stabil_und_aendert_sich_mit_Inhalt()
    {
        Write("README.md", "v1");
        var first = new ProjectSnapshotBuilder().Build(_project, Path.Combine(_root, "t1")).Hash;
        var second = new ProjectSnapshotBuilder().Build(_project, Path.Combine(_root, "t2")).Hash;
        Write("README.md", "v2");
        var third = new ProjectSnapshotBuilder().Build(_project, Path.Combine(_root, "t3")).Hash;

        Assert.Equal(first, second);
        Assert.NotEqual(first, third);
    }

    [Theory]
    [InlineData("appsettings.json", false)]
    [InlineData("appsettings.Production.json", true)]
    [InlineData("id_rsa.pub", true)]
    [InlineData("db-credentials.txt", true)]
    [InlineData("cert.PFX", true)]
    [InlineData("Program.cs", false)]
    public void Erkennt_Geheimnis_Muster(string name, bool expected)
    {
        Assert.Equal(expected, ProjectSnapshotBuilder.IsSecret(name));
    }
}
