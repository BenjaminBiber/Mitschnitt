using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Channels;

public sealed class ChannelPriorityImportTests : TempDatabase
{
    private readonly SettingsStore _settings = new(Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"), "settings.json"));

    private ChannelRepository Channels => new(Database);

    [Fact]
    public void Uebernimmt_die_bisherige_Wichtigkeit_genau_einmal()
    {
        var agrar = Database.AddChannel("Landwirtschaft", template: "agrar");
        var tech = Database.AddChannel("Tech", template: "tech");
        var ki = Database.AddChannel("KI", template: "ki");
        _settings.Save(new AppSettings { AreaPriorities = new() { ["agrar"] = AreaPriority.High, ["tech"] = AreaPriority.Low } });
        var import = new ChannelPriorityImport(Database, _settings);

        Assert.True(import.Apply());
        Assert.Equal((ChannelPriority.High, ChannelPriority.Low, ChannelPriority.Normal),
            (Channels.Get(agrar)!.Priority, Channels.Get(tech)!.Priority, Channels.Get(ki)!.Priority));

        Channels.Update(Channels.Get(agrar)! with { Priority = ChannelPriority.Low });
        Assert.False(import.Apply());
        Assert.Equal(ChannelPriority.Low, Channels.Get(agrar)!.Priority);
        Assert.Equal(AreaPriority.High, _settings.Load().AreaPriorities["agrar"]);
    }
}
