using Mitschnitt.Core.Claude;

namespace Mitschnitt.Core.Tests.Claude;

public sealed class ClaudeProfileLocatorTests : IDisposable
{
    private readonly string _home = Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"));

    public ClaudeProfileLocatorTests()
    {
        Directory.CreateDirectory(_home);
    }

    public void Dispose()
    {
        Directory.Delete(_home, recursive: true);
    }

    [Fact]
    public void Ohne_mcacc_nur_Standard()
    {
        var profiles = new ClaudeProfileLocator(_home).FindProfiles();

        Assert.Equal([ClaudeProfile.Standard], profiles);
    }

    [Fact]
    public void Findet_mcacc_Profile_mit_claude_Ordner()
    {
        var profiles = Path.Combine(_home, ".mcacc", "profiles");
        Directory.CreateDirectory(Path.Combine(profiles, "privat", "claude"));
        Directory.CreateDirectory(Path.Combine(profiles, "arbeit", "claude"));
        Directory.CreateDirectory(Path.Combine(profiles, "leer"));

        var found = new ClaudeProfileLocator(_home).FindProfiles();

        Assert.Equal(
            [
                ClaudeProfile.Standard,
                new ClaudeProfile("arbeit", Path.Combine(profiles, "arbeit", "claude")),
                new ClaudeProfile("privat", Path.Combine(profiles, "privat", "claude")),
            ],
            found);
    }
}
