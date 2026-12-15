using Microsoft.Data.Sqlite;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Storage;

public sealed class ProfileRepositoryTests : TempDatabase
{
    [Fact]
    public void Interessen_anlegen_auswaehlen_gewichten()
    {
        var repository = new InterestRepository(Database);
        var channel = Database.AddChannel();
        var agents = repository.Add(new Interest { ChannelId = channel, Name = "Agents", Predefined = true, Selected = true });
        var other = repository.Add(new Interest { ChannelId = channel, Name = "Robotik", Description = "Hardware" });

        var interest = repository.Get(agents)!;
        Assert.True(interest.Predefined);
        Assert.Equal(1.0, interest.Weight);
        Assert.Equal([agents], repository.ListSelected().Select(i => i.Id));

        Assert.True(repository.SetWeight(agents, 1.4));
        Assert.Equal(1.4, repository.Get(agents)!.Weight);
        Assert.Throws<SqliteException>(() => repository.SetWeight(agents, 2.5));

        Assert.True(repository.Update(repository.Get(other)! with { Selected = true }));
        Assert.Equal(2, repository.ListSelected().Count);
        Assert.Throws<SqliteException>(() => repository.Add(new Interest { ChannelId = channel, Name = "Agents" }));
        Assert.True(repository.Delete(other));
        Assert.Single(repository.List());
    }

    [Fact]
    public void Projekte_Steckbrief_aendert_Notizen_nicht()
    {
        var repository = new ProjectRepository(Database);
        var id = repository.Add(new Project { Name = "Mitschnitt", Path = "C:\\p\\mitschnitt", Notes = "Bitte Fokus auf Audio" });
        repository.Add(new Project { Name = "Alt", Path = "C:\\p\\alt", Enabled = false });

        var project = repository.Get(id)!;
        Assert.Equal(BriefStatus.Pending, project.BriefStatus);
        Assert.Equal(["Alt", "Mitschnitt"], repository.List().Select(p => p.Name));
        Assert.Equal([id], repository.ListEnabled().Select(p => p.Id));

        Assert.True(repository.SetBrief(id, "{\"purpose\":\"x\"}", BriefStatus.Ready, T0, "abc"));
        project = repository.Get(id)!;
        Assert.Equal(BriefStatus.Ready, project.BriefStatus);
        Assert.Equal(T0, project.BriefUpdatedAt);
        Assert.Equal("abc", project.SnapshotHash);
        Assert.Equal("Bitte Fokus auf Audio", project.Notes);

        Assert.True(repository.Update(project with { BriefStatus = BriefStatus.Stale }));
        Assert.Equal(BriefStatus.Stale, repository.Get(id)!.BriefStatus);
        Assert.Throws<SqliteException>(() => repository.Add(new Project { Name = "Doppelt", Path = "C:\\p\\mitschnitt" }));
        Assert.True(repository.Delete(id));
        Assert.Null(repository.Get(id));
    }

    [Fact]
    public void Aussprachen_unterscheiden_Gross_und_Kleinschreibung()
    {
        var repository = new PronunciationRepository(Database);
        var upper = repository.Add(new Pronunciation { Term = "GPT", Spoken = "G P T" });
        repository.Add(new Pronunciation { Term = "gpt", Spoken = "g p t", Enabled = false });
        Assert.Throws<SqliteException>(() => repository.Add(new Pronunciation { Term = "GPT", Spoken = "x" }));

        Assert.Equal(2, repository.List().Count);
        Assert.Equal(["GPT"], repository.ListEnabled().Select(p => p.Term));

        Assert.True(repository.Update(repository.Get(upper)! with { Spoken = "Dschi Pi Ti" }));
        Assert.Equal("Dschi Pi Ti", repository.Get(upper)!.Spoken);
        Assert.True(repository.Delete(upper));
        Assert.Single(repository.List());
    }
}
