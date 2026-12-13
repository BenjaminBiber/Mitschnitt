using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Tests.Fakes;

namespace Mitschnitt.Core.Tests.Claude;

public sealed class SettingsClaudeRunnerTests : IDisposable
{
    private const string ClaudePath = @"C:\Tools\claude.exe";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _settings;
    private readonly ClaudeProfile _arbeit = new("arbeit", @"C:\Users\x\.mcacc\profiles\arbeit\claude");

    public SettingsClaudeRunnerTests()
    {
        Directory.CreateDirectory(_root);
        _settings = new SettingsStore(Path.Combine(_root, "settings.json"));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    private SettingsClaudeRunner Runner(IClaudeProcessStarter starter) => new(
        _settings,
        key => key switch
        {
            "standard" => ClaudeProfile.Standard,
            "arbeit" => _arbeit,
            _ => null,
        },
        new ClaudeExecutableLocator(_ => null, path => path == ClaudePath, OperatingSystem.IsWindows()),
        starter,
        calls: null);

    private ClaudeRequest Request() => new()
    {
        Step = "prefilter",
        Model = "haiku",
        Prompt = "Nenne eine Stadt.",
        JsonSchema = ClaudeFixtures.StadtSchema,
        WorkingDirectory = _root,
        Timeout = TimeSpan.FromMinutes(1),
    };

    private void Use(string profile) =>
        _settings.Save(new AppSettings { Claude = new ClaudeSettings { Profile = profile, ExecutablePath = ClaudePath } });

    [Fact]
    public async Task Konto_und_Programmpfad_kommen_aus_den_Einstellungen()
    {
        Use("arbeit");
        var starter = FakeClaudeProcessStarter.Returning(ClaudeFixtures.Load("schema-ok.json"));

        var outcome = await Runner(starter).RunAsync(Request(), Token);

        Assert.Equal(ClaudeOutcomeKind.Ok, outcome.Kind);
        var start = Assert.Single(starter.Started);
        Assert.Equal(ClaudePath, start.FileName);
        Assert.Equal(_arbeit, start.Profile);
    }

    [Fact]
    public async Task Gewechseltes_Konto_gilt_ab_dem_naechsten_Aufruf()
    {
        Use("standard");
        var starter = FakeClaudeProcessStarter.Returning(ClaudeFixtures.Load("schema-ok.json"));
        var runner = Runner(starter);

        await runner.RunAsync(Request(), Token);
        Use("arbeit");
        await runner.RunAsync(Request(), Token);

        Assert.Equal([ClaudeProfile.Standard, _arbeit], starter.Started.Select(s => s.Profile));
    }

    [Fact]
    public async Task Unbekanntes_Konto_ist_ein_Fehler_ohne_Prozessstart()
    {
        Use("weg");
        var starter = FakeClaudeProcessStarter.Returning(ClaudeFixtures.Load("schema-ok.json"));

        var outcome = await Runner(starter).RunAsync(Request(), Token);

        Assert.Equal(ClaudeOutcomeKind.Error, outcome.Kind);
        Assert.Contains("„weg“", outcome.Message, StringComparison.Ordinal);
        Assert.Empty(starter.Started);
    }
}
