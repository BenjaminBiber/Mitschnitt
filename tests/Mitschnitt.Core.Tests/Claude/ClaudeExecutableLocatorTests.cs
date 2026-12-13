using Mitschnitt.Core.Claude;

namespace Mitschnitt.Core.Tests.Claude;

public class ClaudeExecutableLocatorTests
{
    private static readonly Dictionary<string, string?> _env = new()
    {
        ["PATH"] = string.Join(Path.PathSeparator, @"C:\bin1", @"C:\bin2"),
        ["USERPROFILE"] = @"C:\Users\u",
        ["APPDATA"] = @"C:\Users\u\AppData\Roaming",
    };

    [Fact]
    public void Eingestellter_Pfad_hat_Vorrang()
    {
        var locator = Create(@"D:\tools\claude.exe", Path.Combine(@"C:\bin1", "claude.exe"));

        Assert.Equal(@"D:\tools\claude.exe", locator.Locate(@"D:\tools\claude.exe"));
    }

    [Fact]
    public void Fehlender_eingestellter_Pfad_ergibt_null()
    {
        var locator = Create(Path.Combine(@"C:\bin1", "claude.exe"));

        Assert.Null(locator.Locate(@"D:\fehlt\claude.exe"));
    }

    [Fact]
    public void Findet_in_PATH_in_Reihenfolge()
    {
        var locator = Create(Path.Combine(@"C:\bin2", "claude.exe"), Path.Combine(@"C:\bin1", "claude.cmd"));

        Assert.Equal(Path.Combine(@"C:\bin1", "claude.cmd"), locator.Locate());
    }

    [Fact]
    public void Findet_in_local_bin()
    {
        var expected = Path.Combine(@"C:\Users\u", ".local", "bin", "claude.exe");

        Assert.Equal(expected, Create(expected).Locate());
    }

    [Fact]
    public void Findet_in_npm()
    {
        var expected = Path.Combine(@"C:\Users\u\AppData\Roaming", "npm", "claude.cmd");

        Assert.Equal(expected, Create(expected).Locate());
    }

    [Fact]
    public void Nicht_gefunden_ergibt_null()
    {
        Assert.Null(Create().Locate());
    }

    private static ClaudeExecutableLocator Create(params string[] existing) =>
        new(name => _env.GetValueOrDefault(name), existing.Contains);
}
