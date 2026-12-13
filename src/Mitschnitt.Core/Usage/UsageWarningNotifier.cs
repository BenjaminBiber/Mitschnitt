using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Pipeline;

namespace Mitschnitt.Core.Usage;

/// <summary>
/// Zeigt die Warnung bei 80 % eines Monatslimits als Benachrichtigung (spec FR-049, contracts/ui-contract.md › Limit 80 %).
/// Fällig ist sie höchstens einmal je Monat und Dienst; das entscheidet <see cref="UsageLedger"/>.
/// </summary>
public sealed class UsageWarningNotifier : IDisposable
{
    private readonly UsageLedger _ledger;
    private readonly INotifier _notifier;
    private readonly ILogger<UsageWarningNotifier> _logger;
    private bool _started;

    /// <summary>Erstellt den Melder; erst <see cref="Start"/> verbindet ihn mit dem Verbrauchsbuch.</summary>
    public UsageWarningNotifier(UsageLedger ledger, INotifier notifier, ILogger<UsageWarningNotifier>? logger = null)
    {
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _notifier = notifier ?? throw new ArgumentNullException(nameof(notifier));
        _logger = logger ?? NullLogger<UsageWarningNotifier>.Instance;
    }

    /// <summary>Beginnt mit dem Melden; mehrfacher Aufruf schadet nicht.</summary>
    public void Start()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        _ledger.WarningDue += OnWarningDue;
    }

    /// <inheritdoc />
    public void Dispose() => _ledger.WarningDue -= OnWarningDue;

    private void OnWarningDue(object? sender, UsageStatus status)
    {
        try
        {
            _notifier.Show(RunNotifications.UsageWarning(status));
        }
        catch (Exception ex)
        {
            // Ein Fehler beim Melden darf die Buchung nicht stören.
            _logger.LogWarning(ex, "Benachrichtigung zur Warnschwelle von {Service} nicht gezeigt.", status.Service);
        }
    }
}
