using Mitschnitt.Core.Hosting;
using Mitschnitt.Core.Tests.Fakes;

namespace Mitschnitt.Core.Tests.Hosting;

public sealed class AutostartServiceTests
{
    private const string Exe = @"C:\Users\u\AppData\Local\Mitschnitt\current\Mitschnitt.exe";

    private readonly FakeRunKeyStore _runKey = new();

    [Fact]
    public void Einschalten_legt_Eintrag_mit_background_an()
    {
        var service = new AutostartService(_runKey, Exe);

        service.Apply(true);

        Assert.Equal($"\"{Exe}\" --background", _runKey.Entries["Mitschnitt"]);
        Assert.True(service.IsEnabled);
    }

    [Fact]
    public void Ausschalten_entfernt_den_Eintrag()
    {
        _runKey.Entries["Mitschnitt"] = "alt";
        var service = new AutostartService(_runKey, Exe);

        service.Apply(false);

        Assert.False(service.IsEnabled);
        service.Apply(false);
    }

    [Fact]
    public void Alter_NewsPlug_Eintrag_wird_entfernt()
    {
        _runKey.Entries["NewsPlug"] = @"""C:\alt\NewsPlug.exe"" --background";
        var service = new AutostartService(_runKey, Exe);

        service.Apply(true);

        Assert.False(_runKey.Entries.ContainsKey("NewsPlug"));
        Assert.Equal(service.Command, _runKey.Entries["Mitschnitt"]);
    }

    [Fact]
    public void Richtiger_Eintrag_wird_nicht_neu_geschrieben_falscher_korrigiert()
    {
        var service = new AutostartService(_runKey, Exe);
        _runKey.Entries["Mitschnitt"] = service.Command;

        service.Apply(true);
        Assert.Equal(0, _runKey.Writes);

        _runKey.Entries["Mitschnitt"] = @"""C:\alt\Mitschnitt.exe"" --background";
        service.Apply(true);
        Assert.Equal(service.Command, _runKey.Entries["Mitschnitt"]);
    }
}
