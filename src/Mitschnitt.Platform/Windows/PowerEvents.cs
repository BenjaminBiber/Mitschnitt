using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using Mitschnitt.Core.Abstractions;

namespace Mitschnitt.Platform.Windows;

/// <summary>Leitet Ruhezustand, Aufwachen, Anmeldung und Entsperren aus <see cref="SystemEvents"/> weiter.</summary>
public sealed class PowerEvents : IPowerEvents, IDisposable
{
    private readonly ILogger<PowerEvents> _logger;

    public PowerEvents(ILogger<PowerEvents> logger)
    {
        _logger = logger;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;
    }

    public event EventHandler? Resumed;

    public event EventHandler? Suspending;

    public void Dispose()
    {
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        switch (e.Mode)
        {
            case PowerModes.Resume:
                _logger.LogInformation("Rechner ist aus dem Ruhezustand zurück.");
                Resumed?.Invoke(this, EventArgs.Empty);
                break;
            case PowerModes.Suspend:
                _logger.LogInformation("Rechner geht in den Ruhezustand.");
                Suspending?.Invoke(this, EventArgs.Empty);
                break;
        }
    }

    private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLogon or SessionSwitchReason.SessionUnlock)
        {
            _logger.LogDebug("Sitzung aktiv ({Reason}).", e.Reason);
            Resumed?.Invoke(this, EventArgs.Empty);
        }
    }
}
