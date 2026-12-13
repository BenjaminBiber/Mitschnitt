using System.Windows;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.App.Web;

/// <summary>
/// Leitet die Warnung bei Erreichen der Schwelle als Bridge-Ereignis <c>usage.warning</c> an die Oberfläche weiter
/// (contracts/webview-bridge.md › Ereignisse). Gebucht wird auf dem Thread des Laufs; gesendet wird auf dem UI-Thread.
/// </summary>
public sealed class UsageEventForwarder : IDisposable
{
    private readonly UsageLedger _ledger;
    private readonly WebViewHost _webView;
    private readonly ILogger<UsageEventForwarder> _logger;
    private bool _started;

    public UsageEventForwarder(UsageLedger ledger, WebViewHost webView, ILogger<UsageEventForwarder> logger)
    {
        _ledger = ledger;
        _webView = webView;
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
            Application.Current?.Dispatcher.BeginInvoke(() => _webView.PostEvent("usage.warning", payload));
        }
        catch (Exception ex)
        {
            // Ein Fehler beim Melden darf die Buchung nicht stören.
            _logger.LogWarning(ex, "Warnung für {Service} konnte nicht gemeldet werden.", status.Service);
        }
    }
}
