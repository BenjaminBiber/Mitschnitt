using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Claude;

/// <summary>
/// Kontenwahl und Vorprüfung für Ersteinrichtung, Einstellungen und <c>PRECHECK</c>: findet Standard-Login und
/// MCACC-Profile, sucht das <c>claude</c>-Programm und übersetzt die Klassifikation in Text und Anleitung.
/// </summary>
public sealed class ClaudeCheckService : IClaudeCheck
{
    /// <summary>Schlüssel des Standard-Logins in <c>settings.claude.profile</c>.</summary>
    public const string StandardKey = "standard";

    private readonly SettingsStore _settings;
    private readonly ClaudeProfileLocator _profiles;
    private readonly ClaudeExecutableLocator _executables;
    private readonly IClaudeProcessStarter _starter;
    private readonly ClaudeCallRepository? _calls;
    private readonly string _workingDirectory;
    private readonly TimeProvider _time;

    /// <summary>Erzeugt den Dienst.</summary>
    /// <param name="settings">Einstellungen mit Konto und Programmpfad.</param>
    /// <param name="profiles">Sucher für Konten.</param>
    /// <param name="executables">Sucher für das Programm.</param>
    /// <param name="starter">Prozessstarter.</param>
    /// <param name="calls">Buchung des Probeaufrufs; <c>null</c> bucht nicht.</param>
    /// <param name="workingDirectory">Arbeitsordner des Probeaufrufs.</param>
    /// <param name="time">Uhr.</param>
    public ClaudeCheckService(
        SettingsStore settings,
        ClaudeProfileLocator profiles,
        ClaudeExecutableLocator executables,
        IClaudeProcessStarter starter,
        ClaudeCallRepository? calls,
        string workingDirectory,
        TimeProvider? time = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _executables = executables ?? throw new ArgumentNullException(nameof(executables));
        _starter = starter ?? throw new ArgumentNullException(nameof(starter));
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);
        _calls = calls;
        _workingDirectory = workingDirectory;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Wählbare Konten: Standard-Login zuerst, dann MCACC-Profile.</summary>
    public IReadOnlyList<ClaudeProfileOption> Profiles() =>
        [.. _profiles.FindProfiles().Select(p => p.ConfigDirectory is null
            ? new ClaudeProfileOption(StandardKey, "Standard-Anmeldung", true)
            : new ClaudeProfileOption(p.Name, p.Name, false))];

    /// <summary>Konto zum Schlüssel oder <c>null</c>, wenn es kein solches Profil gibt.</summary>
    public ClaudeProfile? Resolve(string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Trim().Equals(StandardKey, StringComparison.OrdinalIgnoreCase))
        {
            return ClaudeProfile.Standard;
        }

        return _profiles.FindProfiles()
            .FirstOrDefault(p => p.ConfigDirectory is not null && p.Name.Equals(key.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc />
    public async Task<ClaudeCheck> CheckAsync(string? profile, CancellationToken cancellationToken)
    {
        var settings = _settings.Load();
        var key = string.IsNullOrWhiteSpace(profile) ? settings.Claude.Profile : profile.Trim();
        var account = Resolve(key);
        if (account is null)
        {
            return new ClaudeCheck
            {
                Ok = false,
                Status = nameof(ClaudeOutcomeKind.Error),
                Profile = key,
                Message = $"Das Claude-Konto „{key}“ gibt es nicht.",
                Hint = "Ein anderes Konto wählen oder das MCACC-Profil unter %USERPROFILE%\\.mcacc\\profiles anlegen.",
            };
        }

        var keyName = account.ConfigDirectory is null ? StandardKey : account.Name;
        Directory.CreateDirectory(_workingDirectory);
        var runner = new ClaudeCliRunner(_executables.Locate(settings.Claude.ExecutablePath), account, _starter, _calls, _time);
        var result = await runner.CheckAsync(_workingDirectory, cancellationToken).ConfigureAwait(false);
        return Describe(result, keyName, account.ConfigDirectory);
    }

    /// <summary>Übersetzt das Ergebnis der Vorprüfung in Text und Anleitung.</summary>
    public static ClaudeCheck Describe(ClaudePreflightResult result, string profile, string? configDirectory)
    {
        ArgumentNullException.ThrowIfNull(result);
        var account = configDirectory is null ? "der Standard-Anmeldung" : $"dem Konto „{profile}“";
        var (message, hint) = result.Kind switch
        {
            ClaudeOutcomeKind.Ok => ($"Claude {result.Version} antwortet mit {account}.", null),
            ClaudeOutcomeKind.NotInstalled => (
                "Claude Code wurde nicht gefunden.",
                "Claude Code installieren (claude.com/claude-code) oder in Einstellungen › Claude den Pfad zum Programm claude angeben, dann erneut prüfen."),
            ClaudeOutcomeKind.Auth => (
                $"Claude ist mit {account} nicht angemeldet.",
                configDirectory is null
                    ? "Ein Terminal öffnen, „claude“ starten und mit „/login“ anmelden, dann erneut prüfen."
                    : $"Ein Terminal öffnen, CLAUDE_CONFIG_DIR auf „{configDirectory}“ setzen, „claude“ starten und mit „/login“ anmelden, dann erneut prüfen."),
            ClaudeOutcomeKind.UsageLimit => (
                "Das Nutzungslimit des Claude-Abos ist gerade erreicht.",
                "Später erneut prüfen – das Limit setzt sich nach einigen Stunden zurück."),
            ClaudeOutcomeKind.Timeout => (
                "Claude hat nicht rechtzeitig geantwortet.",
                "Internetverbindung prüfen und erneut versuchen."),
            _ when result.Version is not null && IsTooOld(result.Version) => (
                $"Claude Code {result.Version} ist zu alt, nötig ist mindestens {ClaudeCliRunner.MinimumVersion}.",
                UpdateHint),
            _ when IsUnknownOption(result.Message) => (
                $"Claude Code {result.Version} kennt nicht alle Optionen, die Mitschnitt braucht.",
                UpdateHint),
            _ => (
                "Claude hat die Probeanfrage nicht wie erwartet beantwortet.",
                "Im Terminal „claude“ starten und prüfen, ob es ohne Fehlermeldung antwortet; dann erneut prüfen."),
        };

        return new ClaudeCheck
        {
            Ok = result.Kind == ClaudeOutcomeKind.Ok,
            Status = result.Kind.ToString(),
            Profile = profile,
            Version = result.Version,
            Message = message,
            Hint = hint,
            Detail = result.Kind == ClaudeOutcomeKind.Ok ? null : result.Message,
        };
    }

    /// <summary>
    /// <c>true</c>, wenn <c>claude</c> ein Argument aus contracts/claude-aufruf.md nicht kennt – ein Zeichen für eine
    /// veraltete Version, die die Mindestversion zwar erfüllt, aber neuere Schalter noch nicht hat.
    /// </summary>
    public static bool IsUnknownOption(string? message) =>
        message is not null && message.Contains("unknown option", StringComparison.OrdinalIgnoreCase);

    private static string UpdateHint =>
        $"Claude Code auf mindestens Version {ClaudeCliRunner.MinimumVersion} aktualisieren („claude update“, bei Homebrew " +
        "„brew upgrade --cask claude-code“), dann erneut prüfen.";

    private static bool IsTooOld(string version) =>
        Version.TryParse(version, out var parsed) && parsed < ClaudeCliRunner.MinimumVersion;
}
