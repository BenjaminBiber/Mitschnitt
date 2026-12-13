using System.Xml.Linq;
using Microsoft.Extensions.Logging.Abstractions;
using Mitschnitt.Platform.MacOS;

namespace Mitschnitt.Platform.Tests.MacOS;

public sealed class MacLoginItemTests : IDisposable
{
    private const string Bundle = "/Applications/Mitschnitt.app/Contents/MacOS/Mitschnitt";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "mitschnitt-launchagents", Guid.NewGuid().ToString("N"));

    [Fact]
    public void Plist_startet_ohne_Fenster_nur_in_der_grafischen_Sitzung()
    {
        var plist = XDocument.Parse(LaunchAgentPlist.For(LaunchAgentPlist.Label, "/Apps/M & M.app/Contents/MacOS/Mitschnitt"));
        var values = plist.Root!.Element("dict")!.Elements().ToList();
        string After(string key) => values[values.FindIndex(e => e.Name == "key" && e.Value == key) + 1].Value;

        Assert.Equal("de.benjaminbiber.mitschnitt", After("Label"));
        Assert.Equal("Aqua", After("LimitLoadToSessionType"));
        var args = values[values.FindIndex(e => e.Value == "ProgramArguments") + 1].Elements().Select(e => e.Value).ToList();
        Assert.Equal(["/Apps/M & M.app/Contents/MacOS/Mitschnitt", "--background"], args);
    }

    [Fact]
    public void Einschalten_schreibt_und_Ausschalten_entfernt_die_plist()
    {
        var item = new MacLoginItem(_dir, Bundle, NullLogger<MacLoginItem>.Instance);

        item.Apply(true);
        Assert.Contains(Bundle, File.ReadAllText(item.PlistPath), StringComparison.Ordinal);
        item.Apply(true);
        item.Apply(false);

        Assert.False(File.Exists(item.PlistPath));
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public void Ohne_Programmdatei_wird_nichts_angefasst()
    {
        Directory.CreateDirectory(_dir);
        var existing = Path.Combine(_dir, "de.benjaminbiber.mitschnitt.plist");
        File.WriteAllText(existing, "echt");
        var item = new MacLoginItem(_dir, null, NullLogger<MacLoginItem>.Instance);

        item.Apply(false);
        item.Apply(true);

        Assert.Equal("echt", File.ReadAllText(existing));
    }

    [Theory]
    [InlineData(Bundle, false, false, Bundle)]
    [InlineData(Bundle, true, false, null)]
    [InlineData(Bundle, false, true, null)]
    [InlineData("/usr/local/share/dotnet/dotnet", false, false, null)]
    [InlineData("/private/var/folders/x/T/AppTranslocation/ABC/d/Mitschnitt.app/Contents/MacOS/Mitschnitt", false, false, null)]
    [InlineData(null, false, false, null)]
    public void Nur_eine_installierte_App_traegt_sich_ein(string? processPath, bool debug, bool customData, string? expected)
    {
        Assert.Equal(expected, MacLoginItem.ExecutableFor(processPath, debug, customData));
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }
}
