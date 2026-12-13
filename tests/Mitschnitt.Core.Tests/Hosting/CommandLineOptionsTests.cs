using Mitschnitt.Core.Hosting;

namespace Mitschnitt.Core.Tests.Hosting;

public sealed class CommandLineOptionsTests
{
    [Fact]
    public void Ohne_Argumente_wird_das_Fenster_gezeigt()
    {
        var options = CommandLineOptions.Parse([]);

        Assert.False(options.Background);
        Assert.False(options.RunNow);
        Assert.Equal(InstanceCommand.Show, options.CommandForRunningInstance);
    }

    [Fact]
    public void Background_startet_ohne_Fenster_und_stoert_die_laufende_Instanz_nicht()
    {
        var options = CommandLineOptions.Parse(["--background"]);

        Assert.True(options.Background);
        Assert.Null(options.CommandForRunningInstance);
    }

    [Fact]
    public void RunNow_wird_an_die_laufende_Instanz_gegeben()
    {
        var options = CommandLineOptions.Parse(["--RUN-NOW"]);

        Assert.True(options.RunNow);
        Assert.Equal(InstanceCommand.RunNow, options.CommandForRunningInstance);
    }

    [Fact]
    public void Unbekannte_Argumente_und_Velopack_Hooks_werden_ignoriert()
    {
        var options = CommandLineOptions.Parse(["--veloapp-updated", "1.0.0", "--irgendwas"]);

        Assert.False(options.Background);
        Assert.False(options.RunNow);
        Assert.Equal(InstanceCommand.Show, options.CommandForRunningInstance);
    }
}
