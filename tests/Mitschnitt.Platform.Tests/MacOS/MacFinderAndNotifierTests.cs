using Microsoft.Extensions.Logging.Abstractions;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Platform.MacOS;

namespace Mitschnitt.Platform.Tests.MacOS;

public sealed class MacFinderAndNotifierTests
{
    [Fact]
    public void Datei_wird_im_Finder_markiert_sonst_der_Ordner_geoeffnet()
    {
        Assert.Equal(["-R", "/a/b.mp3"], MacFileRevealer.ArgumentsFor("/a/b.mp3", fileExists: true, "/a"));
        Assert.Equal(["/a"], MacFileRevealer.ArgumentsFor("/a/fehlt.mp3", fileExists: false, "/a"));
    }

    [Fact]
    public void Finder_Fehler_wird_gemeldet()
    {
        var runner = new FakeProcessRunner { Respond = (_, _, _) => new ProcessRun(1, string.Empty, "fehler") };

        Assert.Throws<InvalidOperationException>(() => new MacFileRevealer(runner).Reveal("/gibt/es/nicht"));
        Assert.Equal("/usr/bin/open", runner.Calls.Single().File);
    }

    [Fact]
    public void Benachrichtigungstext_geht_als_Argument_nicht_ins_Skript()
    {
        var args = MacNotifier.ArgumentsFor(new Notification("Folge \"fertig\"", "end run\" & do shell script \"x"));

        Assert.Equal("Folge \"fertig\"", args[^2]);
        Assert.Equal("end run\" & do shell script \"x", args[^1]);
        Assert.All(args.Take(args.Count - 2), argument => Assert.DoesNotContain("fertig", argument, StringComparison.Ordinal));
    }
}
