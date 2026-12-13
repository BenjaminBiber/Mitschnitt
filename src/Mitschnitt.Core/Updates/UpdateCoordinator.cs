using Microsoft.Extensions.Logging;

namespace Mitschnitt.Core.Updates;

/// <summary>
/// Steuert „Nach Updates suchen“, Herunterladen und Installieren über <see cref="IUpdateClient"/> und hält den
/// Zustand für die Oberfläche. Ein Vorgang zur Zeit; weitere Aufrufe liefern den laufenden Zustand zurück.
/// </summary>
public sealed class UpdateCoordinator
{
    private static readonly UpdateStatus[] _checkFrom = [UpdateStatus.Idle, UpdateStatus.UpToDate, UpdateStatus.Available, UpdateStatus.Error];
    private static readonly UpdateStatus[] _installFrom = [UpdateStatus.Available, UpdateStatus.Error];

    private readonly IUpdateClient _client;
    private readonly TimeProvider _time;
    private readonly ILogger<UpdateCoordinator> _logger;
    private readonly object _gate = new();
    private UpdateState _state;
    private AvailableUpdate? _available;

    /// <summary>Erzeugt den Dienst; <paramref name="currentVersion"/> ist die installierte Version.</summary>
    public UpdateCoordinator(IUpdateClient client, string currentVersion, TimeProvider time, ILogger<UpdateCoordinator> logger)
    {
        _client = client;
        _time = time;
        _logger = logger;
        _state = new UpdateState(client.IsInstalled ? UpdateStatus.Idle : UpdateStatus.NotInstalled, currentVersion);
    }

    /// <summary>Wird bei jeder Änderung des Zustands ausgelöst (auf beliebigem Thread).</summary>
    public event EventHandler<UpdateState>? Changed;

    /// <summary>Aktueller Zustand.</summary>
    public UpdateState State
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    /// <summary>Sucht nach einer neueren Version; fängt Netzfehler ab und meldet sie im Zustand.</summary>
    public async Task<UpdateState> CheckAsync(CancellationToken cancellationToken)
    {
        if (!TryBegin(UpdateStatus.Checking, _checkFrom, out var previous))
        {
            return previous;
        }

        try
        {
            var update = await _client.CheckAsync(cancellationToken).ConfigureAwait(false);
            _available = update;
            var checkedAt = _time.GetUtcNow();
            return Set(update is null
                ? previous with { Status = UpdateStatus.UpToDate, AvailableVersion = null, Notes = null, Error = null, CheckedAt = checkedAt }
                : previous with { Status = UpdateStatus.Available, AvailableVersion = update.Version, Notes = update.Notes, Error = null, CheckedAt = checkedAt });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Set(previous);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Suche nach Updates fehlgeschlagen.");
            return Set(previous with { Status = UpdateStatus.Error, Error = $"Die Suche nach Updates ist fehlgeschlagen: {ex.Message}" });
        }
    }

    /// <summary>Lädt die gefundene Version und startet die App mit ihr neu. Ohne gefundenes Update ändert sich nichts.</summary>
    public async Task<UpdateState> InstallAsync(CancellationToken cancellationToken)
    {
        if (_available is not { } update || !TryBegin(UpdateStatus.Downloading, _installFrom, out var previous))
        {
            return State;
        }

        try
        {
            await _client.DownloadAsync(update, percent => SetProgress(Math.Clamp(percent, 0, 100)), cancellationToken).ConfigureAwait(false);
            Set(previous with { Status = UpdateStatus.Ready, Progress = 100 });
            _logger.LogInformation("Update {Version} geladen, App wird neu gestartet.", update.Version);
            _client.ApplyAndRestart();
            return State;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return Set(previous with { Status = UpdateStatus.Available, Progress = 0 });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Update {Version} konnte nicht installiert werden.", update.Version);
            return Set(previous with { Status = UpdateStatus.Error, Progress = 0, Error = $"Das Update konnte nicht installiert werden: {ex.Message}" });
        }
    }

    /// <summary>Wechselt in <paramref name="next"/>, wenn der Zustand einer der <paramref name="allowed"/> ist; sonst bleibt er.</summary>
    private bool TryBegin(UpdateStatus next, UpdateStatus[] allowed, out UpdateState previous)
    {
        UpdateState started;
        lock (_gate)
        {
            previous = _state;
            if (!allowed.Contains(_state.Status))
            {
                return false;
            }

            started = _state with { Status = next, Progress = 0, Error = null };
            _state = started;
        }

        Changed?.Invoke(this, started);
        return true;
    }

    private void SetProgress(int percent)
    {
        UpdateState updated;
        lock (_gate)
        {
            if (_state.Status != UpdateStatus.Downloading)
            {
                return;
            }

            updated = _state with { Progress = percent };
            _state = updated;
        }

        Changed?.Invoke(this, updated);
    }

    private UpdateState Set(UpdateState state)
    {
        lock (_gate)
        {
            _state = state;
        }

        Changed?.Invoke(this, state);
        return state;
    }
}
