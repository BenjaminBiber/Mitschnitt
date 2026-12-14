using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Tests.Fakes;

namespace Mitschnitt.Core.Tests.Claude;

public sealed class ClaudeCheckServiceTests : IDisposable
{
    private const string ClaudePath = @"C:\Tools\claude.exe";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _settings;

    public ClaudeCheckServiceTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "home"));
        _settings = new SettingsStore(Path.Combine(_root, "settings.json"));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string ProfileDirectory(string name) => Path.Combine(_root, "home", ".mcacc", "profiles", name, "claude");

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    private ClaudeCheckService Service(IClaudeProcessStarter starter, bool installed = true) => new(
        _settings,
        new ClaudeProfileLocator(Path.Combine(_root, "home")),
        new ClaudeExecutableLocator(_ => null, path => installed && path == ClaudePath, OperatingSystem.IsWindows()),
        starter,
        calls: null,
        Path.Combine(_root, "work"));

    private void UseExecutable() => _settings.Save(new AppSettings { Claude = new ClaudeSettings { ExecutablePath = ClaudePath } });

    private static FakeClaudeProcessStarter Answering(string probeStdout, int exitCode = 0, string version = "2.1.302 (Claude Code)") =>
        new(info => info.Arguments is ["--version"]
            ? new FakeClaudeProcess(version)
            : new FakeClaudeProcess(probeStdout, exitCode: exitCode));

    [Fact]
    public void Konten_Standard_zuerst_dann_MCACC_Profile()
    {
        Directory.CreateDirectory(ProfileDirectory("privat"));

        var options = Service(Answering("")).Profiles();

        Assert.Equal(
            [new ClaudeProfileOption("standard", "Standard-Anmeldung", true), new ClaudeProfileOption("privat", "privat", false)],
            options);
    }

    [Fact]
    public void Schluessel_wird_zum_Konto_aufgeloest()
    {
        Directory.CreateDirectory(ProfileDirectory("privat"));
        var service = Service(Answering(""));

        Assert.Equal(ClaudeProfile.Standard, service.Resolve("standard"));
        Assert.Equal(ClaudeProfile.Standard, service.Resolve(null));
        Assert.Equal(ProfileDirectory("privat"), service.Resolve("PRIVAT")!.ConfigDirectory);
        Assert.Null(service.Resolve("fehlt"));
    }

    [Fact]
    public async Task Erfolgreiche_Pruefung_mit_Profil_setzt_CLAUDE_CONFIG_DIR()
    {
        Directory.CreateDirectory(ProfileDirectory("privat"));
        UseExecutable();
        var starter = Answering(ClaudeFixtures.Response(false, """{"ok":true}""", structuredJson: """{"ok":true}"""));

        var check = await Service(starter).CheckAsync("privat", Token);

        Assert.True(check.Ok);
        Assert.Equal("Ok", check.Status);
        Assert.Equal("privat", check.Profile);
        Assert.Equal("2.1.302", check.Version);
        Assert.Null(check.Hint);
        Assert.Equal(ProfileDirectory("privat"), starter.Started[1].Profile.ConfigDirectory);
    }

    [Fact]
    public async Task Fehlende_Anmeldung_erklaert_den_Login()
    {
        UseExecutable();

        var check = await Service(Answering(ClaudeFixtures.Load("auth-error.json"), exitCode: 1)).CheckAsync(null, Token);

        Assert.False(check.Ok);
        Assert.Equal("Auth", check.Status);
        Assert.Equal("standard", check.Profile);
        Assert.Contains("nicht angemeldet", check.Message);
        Assert.Contains("/login", check.Hint);
    }

    [Fact]
    public async Task Fehlendes_Programm_nennt_Installation()
    {
        var starter = Answering("");

        var check = await Service(starter, installed: false).CheckAsync(null, Token);

        Assert.False(check.Ok);
        Assert.Equal("NotInstalled", check.Status);
        Assert.Contains("nicht gefunden", check.Message);
        Assert.Contains("installieren", check.Hint);
        Assert.Empty(starter.Started);
    }

    [Fact]
    public async Task Alte_Version_verlangt_Aktualisierung()
    {
        UseExecutable();

        var check = await Service(Answering("", version: "2.0.9")).CheckAsync(null, Token);

        Assert.False(check.Ok);
        Assert.Contains("zu alt", check.Message);
        Assert.Contains("claude update", check.Hint);
    }

    [Fact]
    public async Task Unbekanntes_Konto_wird_nicht_geprueft()
    {
        var starter = Answering("");

        var check = await Service(starter).CheckAsync("gibtsnicht", Token);

        Assert.False(check.Ok);
        Assert.Contains("„gibtsnicht“ gibt es nicht", check.Message);
        Assert.Empty(starter.Started);
    }

    [Theory]
    [InlineData(ClaudeOutcomeKind.UsageLimit, "Nutzungslimit")]
    [InlineData(ClaudeOutcomeKind.Timeout, "nicht rechtzeitig")]
    [InlineData(ClaudeOutcomeKind.SchemaError, "nicht wie erwartet")]
    public void Jede_Klassifikation_hat_Text_und_Anleitung(ClaudeOutcomeKind kind, string message)
    {
        var check = ClaudeCheckService.Describe(new ClaudePreflightResult("2.1.302", kind, "roh"), "standard", null);

        Assert.False(check.Ok);
        Assert.Contains(message, check.Message);
        Assert.False(string.IsNullOrWhiteSpace(check.Hint));
        Assert.Equal("roh", check.Detail);
    }

    [Fact]
    public void Unbekannte_Option_gilt_als_veraltete_Version()
    {
        var result = new ClaudePreflightResult("2.1.231", ClaudeOutcomeKind.Error, "error: unknown option '--restricted'");

        var check = ClaudeCheckService.Describe(result, "standard", null);

        Assert.False(check.Ok);
        Assert.Contains("2.1.231", check.Message);
        Assert.Contains("claude update", check.Hint);
        Assert.Equal("error: unknown option '--restricted'", check.Detail);
    }

    [Fact]
    public async Task Zu_alte_Version_nennt_Mindestversion_und_Aktualisierung_ohne_Probeanfrage()
    {
        UseExecutable();
        var starter = Answering("", version: "2.1.231 (Claude Code)");

        var check = await Service(starter).CheckAsync(null, Token);

        Assert.False(check.Ok);
        Assert.Equal("Claude Code 2.1.231 ist zu alt, nötig ist mindestens 2.1.259.", check.Message);
        Assert.Contains("2.1.259", check.Hint);
        Assert.Contains("claude update", check.Hint);
        Assert.Contains("brew upgrade --cask claude-code", check.Hint);
        Assert.Single(starter.Started);
    }

    [Fact]
    public void Unbekannte_Option_bleibt_auch_bei_aktueller_Version_als_Rueckfall_erkannt()
    {
        var result = new ClaudePreflightResult("2.1.302", ClaudeOutcomeKind.Error, "error: unknown option '--neu'");

        var check = ClaudeCheckService.Describe(result, "standard", null);

        Assert.Equal("Claude Code 2.1.302 kennt nicht alle Optionen, die Mitschnitt braucht.", check.Message);
        Assert.Contains("2.1.259", check.Hint);
    }
}
