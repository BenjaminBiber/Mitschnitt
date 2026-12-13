using System.Threading.Channels;
using Mitschnitt.Core.Hosting;

namespace Mitschnitt.Core.Tests.Hosting;

public sealed class SingleInstanceTests
{
    private readonly string _name = "Mitschnitt.Test." + Guid.NewGuid().ToString("N");

    [Fact]
    public void Erste_Instanz_bekommt_den_Mutex_die_zweite_nicht()
    {
        using var first = new SingleInstance(_name);
        using var second = new SingleInstance(_name);

        Assert.True(first.TryAcquire());
        Assert.False(RunOnOtherThread(second.TryAcquire));
    }

    [Fact]
    public void Nach_Freigabe_bekommt_eine_neue_Instanz_den_Mutex()
    {
        using (var first = new SingleInstance(_name))
        {
            Assert.True(first.TryAcquire());
        }

        using var second = new SingleInstance(_name);
        Assert.True(RunOnOtherThread(second.TryAcquire));
    }

    [Fact]
    public async Task Befehl_der_zweiten_Instanz_erreicht_die_erste()
    {
        using var first = new SingleInstance(_name);
        Assert.True(first.TryAcquire());
        var received = Channel.CreateUnbounded<InstanceCommand>();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var listening = first.ListenAsync(command => received.Writer.TryWrite(command), cts.Token);

        using var second = new SingleInstance(_name);
        Assert.True(await second.SendAsync(InstanceCommand.Show, TimeSpan.FromSeconds(5), cts.Token));
        Assert.True(await second.SendAsync(InstanceCommand.RunNow, TimeSpan.FromSeconds(5), cts.Token));

        Assert.Equal(InstanceCommand.Show, await received.Reader.ReadAsync(cts.Token));
        Assert.Equal(InstanceCommand.RunNow, await received.Reader.ReadAsync(cts.Token));

        await cts.CancelAsync();
        await listening;
    }

    [Fact]
    public async Task Senden_ohne_laufende_Instanz_meldet_false()
    {
        using var lonely = new SingleInstance(_name);

        Assert.False(await lonely.SendAsync(InstanceCommand.Show, TimeSpan.FromMilliseconds(200), CancellationToken.None));
    }

    [Fact]
    public void Name_fuer_den_Nutzer_enthaelt_keine_Pfadzeichen()
    {
        var name = SingleInstance.NameForCurrentUser();

        Assert.StartsWith("Mitschnitt.", name);
        Assert.DoesNotContain('\\', name);
        Assert.DoesNotContain('/', name);
    }

    [Fact]
    public void Kurzer_Pipe_Name_passt_in_einen_Unix_Socket_Pfad()
    {
        var name = SingleInstance.ShortPipeName(SingleInstance.NameForCurrentUser(), "/Users/jemand/Library/Application Support/Mitschnitt");

        Assert.Matches("^mitschnitt-[0-9a-f]{16}$", name);
        Assert.True(Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + name).Length <= 104);
    }

    [Fact]
    public void Kurzer_Pipe_Name_unterscheidet_Datenordner()
    {
        Assert.NotEqual(SingleInstance.ShortPipeName("Mitschnitt.u", "/a"), SingleInstance.ShortPipeName("Mitschnitt.u", "/b"));
    }

    [Theory]
    [InlineData("show", InstanceCommand.Show)]
    [InlineData("run-now", InstanceCommand.RunNow)]
    public void Befehle_lassen_sich_hin_und_zurueck_wandeln(string text, InstanceCommand command)
    {
        Assert.Equal(text, SingleInstance.Format(command));
        Assert.Equal(command, SingleInstance.Parse(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("delete-all")]
    [InlineData(null)]
    public void Unbekannter_Befehl_wird_verworfen(string? text)
    {
        Assert.Null(SingleInstance.Parse(text));
    }

    private static bool RunOnOtherThread(Func<bool> action)
    {
        var result = false;
        var thread = new Thread(() => result = action());
        thread.Start();
        thread.Join();
        return result;
    }
}
