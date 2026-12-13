using Mitschnitt.Core.Claude;

namespace Mitschnitt.Core.Tests.Claude;

public class ClaudeExecutableLocatorTests
{
    private static readonly Dictionary<string, string?> _windowsEnv = new()
    {
        ["PATH"] = string.Join(';', @"C:\bin1", @"C:\bin2"),
        ["USERPROFILE"] = @"C:\Users\u",
        ["APPDATA"] = @"C:\Users\u\AppData\Roaming",
    };

    private static readonly Dictionary<string, string?> _macEnv = new()
    {
        ["PATH"] = "/usr/bin:/bin",
        ["HOME"] = "/Users/u",
    };

    [Fact]
    public void Eingestellter_Pfad_hat_Vorrang()
    {
        var locator = Windows(@"D:\tools\claude.exe", Path.Combine(@"C:\bin1", "claude.exe"));

        Assert.Equal(@"D:\tools\claude.exe", locator.Locate(@"D:\tools\claude.exe"));
    }

    [Fact]
    public void Fehlender_eingestellter_Pfad_ergibt_null()
    {
        var locator = Windows(Path.Combine(@"C:\bin1", "claude.exe"));

        Assert.Null(locator.Locate(@"D:\fehlt\claude.exe"));
    }

    [Fact]
    public void Findet_in_PATH_in_Reihenfolge()
    {
        var locator = Windows(Path.Combine(@"C:\bin2", "claude.exe"), Path.Combine(@"C:\bin1", "claude.cmd"));

        Assert.Equal(Path.Combine(@"C:\bin1", "claude.cmd"), locator.Locate());
    }

    [Fact]
    public void Findet_in_local_bin()
    {
        var expected = Path.Combine(@"C:\Users\u", ".local", "bin", "claude.exe");

        Assert.Equal(expected, Windows(expected).Locate());
    }

    [Fact]
    public void Findet_in_npm()
    {
        var expected = Path.Combine(@"C:\Users\u\AppData\Roaming", "npm", "claude.cmd");

        Assert.Equal(expected, Windows(expected).Locate());
    }

    [Fact]
    public void Nicht_gefunden_ergibt_null()
    {
        Assert.Null(Windows().Locate());
        Assert.Null(Mac().Locate());
    }

    [Fact]
    public void Mac_findet_in_PATH_vor_festen_Orten()
    {
        var inPath = Path.Combine("/bin", "claude");
        var locator = Mac(inPath, Path.Combine("/opt/homebrew/bin", "claude"));

        Assert.Equal(inPath, locator.Locate());
    }

    [Theory]
    [InlineData("/Users/u", ".local", "bin")]
    [InlineData("/Users/u", ".claude", "local")]
    [InlineData("/opt/homebrew/bin")]
    [InlineData("/usr/local/bin")]
    public void Mac_findet_an_festen_Orten_ohne_PATH(params string[] directory)
    {
        // Path.Combine wie im Sucher: Unter Windows trennt es mit „\“, der Test läuft auf beiden Systemen.
        var expected = Path.Combine([.. directory, "claude"]);
        var env = new Dictionary<string, string?> { ["HOME"] = "/Users/u" };
        var locator = new ClaudeExecutableLocator(name => env.GetValueOrDefault(name), new[] { expected }.Contains, isWindows: false);

        Assert.Equal(expected, locator.Locate());
    }

    [Fact]
    public void Mac_sucht_keine_exe()
    {
        Assert.Null(Mac("/usr/bin/claude.exe", "/usr/bin/claude.cmd").Locate());
    }

    [Fact]
    public void Mac_fragt_zusaetzliche_Ordner_zuletzt()
    {
        var expected = Path.Combine("/Users/u/.nvm/bin", "claude");
        var locator = new ClaudeExecutableLocator(
            name => _macEnv.GetValueOrDefault(name),
            new[] { expected }.Contains,
            isWindows: false,
            () => ["/Users/u/.nvm/bin"]);

        Assert.Equal(expected, locator.Locate());
    }

    private static ClaudeExecutableLocator Windows(params string[] existing) =>
        new(name => _windowsEnv.GetValueOrDefault(name), existing.Contains, isWindows: true);

    private static ClaudeExecutableLocator Mac(params string[] existing) =>
        new(name => _macEnv.GetValueOrDefault(name), existing.Contains, isWindows: false);
}
