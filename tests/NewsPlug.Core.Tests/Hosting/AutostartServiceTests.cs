using NewsPlug.Core.Hosting;
using NewsPlug.Core.Tests.Fakes;

namespace NewsPlug.Core.Tests.Hosting;

public sealed class AutostartServiceTests
{
    private const string Exe = @"C:\Users\u\AppData\Local\NewsPlug\current\NewsPlug.exe";

    private readonly FakeRunKeyStore _runKey = new();

    [Fact]
    public void Einschalten_legt_Eintrag_mit_background_an()
    {
        var service = new AutostartService(_runKey, Exe);

        service.Apply(true);

        Assert.Equal($"\"{Exe}\" --background", _runKey.Entries["NewsPlug"]);
        Assert.True(service.IsEnabled);
    }

    [Fact]
    public void Ausschalten_entfernt_den_Eintrag()
    {
        _runKey.Entries["NewsPlug"] = "alt";
        var service = new AutostartService(_runKey, Exe);

        service.Apply(false);

        Assert.False(service.IsEnabled);
        service.Apply(false);
    }

    [Fact]
    public void Richtiger_Eintrag_wird_nicht_neu_geschrieben_falscher_korrigiert()
    {
        var service = new AutostartService(_runKey, Exe);
        _runKey.Entries["NewsPlug"] = service.Command;

        service.Apply(true);
        Assert.Equal(0, _runKey.Writes);

        _runKey.Entries["NewsPlug"] = @"""C:\alt\NewsPlug.exe"" --background";
        service.Apply(true);
        Assert.Equal(service.Command, _runKey.Entries["NewsPlug"]);
    }
}
