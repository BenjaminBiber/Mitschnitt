using Microsoft.Extensions.Logging;
using Mitschnitt.Host.Abstractions;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Host.Events;

/// <summary>
/// Leitet die Warnung bei Erreichen der Schwelle als Bridge-Ereignis <c>usage.warning</c> an die Oberfläche weiter
/// (contracts/webview-bridge.md › Ereignisse). Gebucht wird auf dem Thread des Laufs; zugestellt wird auf dem UI-Thread der Hülle (<see cref="IUiEvents"/>).
/// </summary>
public sealed class UsageEventForwarder : IDisposable
{
    private readonly UsageLedger _ledger;
    private readonly IUiEvents _events;
    private readonly ILogger<UsageEventForwarder> _logger;
    private bool _started;

    public UsageEventForwarder(UsageLedger ledger, IUiEvents events, ILogger<UsageEventForwarder> logger)
    {
        _ledger = ledger;
        _events = events;
        _logger = logger;
    }

    /// <summary>Beginnt mit dem Weiterleiten; mehrfacher Aufruf schadet nicht.</summary>
    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        _ledger.WarningDue += OnWarningDue;
    }

    public void Dispose()
    {
        _ledger.WarningDue -= OnWarningDue;
    }

    private void OnWarningDue(object? sender, UsageStatus status)
    {
        try
        {
            var payload = UsageWarningPayload.From(status);
            _events.Post("usage.warning", payload);
        }
        catch (Exception ex)
        {
            // Ein Fehler beim Melden darf die Buchung nicht stören.
            _logger.LogWarning(ex, "Warnung für {Service} konnte nicht gemeldet werden.", status.Service);
        }
    }
}
