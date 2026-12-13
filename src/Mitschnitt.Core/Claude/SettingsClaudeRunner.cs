using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Claude;

/// <summary>
/// <see cref="IClaudeRunner"/> der App: liest Konto (<c>settings.claude.profile</c>) und Programmpfad
/// (<c>settings.claude.executablePath</c>) bei jedem Aufruf neu, damit ein in den Einstellungen gewechseltes Konto ohne
/// Neustart gilt, und reicht den Aufruf an <see cref="ClaudeCliRunner"/> weiter.
/// </summary>
public sealed class SettingsClaudeRunner : IClaudeRunner
{
    private readonly SettingsStore _settings;
    private readonly Func<string?, ClaudeProfile?> _resolveProfile;
    private readonly ClaudeExecutableLocator _executables;
    private readonly IClaudeProcessStarter _starter;
    private readonly ClaudeCallRepository? _calls;
    private readonly TimeProvider _time;

    /// <summary>Erzeugt den Runner.</summary>
    /// <param name="settings">Einstellungen mit Konto und Programmpfad.</param>
    /// <param name="resolveProfile">Schlüssel des Kontos zum Konto, z. B. <see cref="ClaudeCheckService.Resolve"/>.</param>
    /// <param name="executables">Findet das <c>claude</c>-Programm.</param>
    /// <param name="starter">Prozessstarter.</param>
    /// <param name="calls">Buchung in <c>claude_calls</c>; <c>null</c> bucht nicht.</param>
    /// <param name="time">Uhr; Standard ist die Systemuhr.</param>
    public SettingsClaudeRunner(
        SettingsStore settings,
        Func<string?, ClaudeProfile?> resolveProfile,
        ClaudeExecutableLocator executables,
        IClaudeProcessStarter starter,
        ClaudeCallRepository? calls,
        TimeProvider? time = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _resolveProfile = resolveProfile ?? throw new ArgumentNullException(nameof(resolveProfile));
        _executables = executables ?? throw new ArgumentNullException(nameof(executables));
        _starter = starter ?? throw new ArgumentNullException(nameof(starter));
        _calls = calls;
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public Task<ClaudeOutcome> RunAsync(ClaudeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var claude = _settings.Load().Claude;
        var profile = _resolveProfile(claude.Profile);
        if (profile is null)
        {
            return Task.FromResult(new ClaudeOutcome
            {
                Kind = ClaudeOutcomeKind.Error,
                Message = $"Das Claude-Konto „{claude.Profile}“ gibt es nicht – bitte in den Einstellungen ein anderes wählen.",
            });
        }

        var runner = new ClaudeCliRunner(_executables.Locate(claude.ExecutablePath), profile, _starter, _calls, _time);
        return runner.RunAsync(request, cancellationToken);
    }
}
