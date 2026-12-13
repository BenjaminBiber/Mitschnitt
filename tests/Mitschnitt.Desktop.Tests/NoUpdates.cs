using Mitschnitt.Core.Updates;

namespace Mitschnitt.Desktop.Tests;

/// <summary>Kein Update-Kanal, wie im Entwicklungsordner.</summary>
public sealed class NoUpdates : IUpdateClient
{
    public bool IsInstalled => false;

    public Task<AvailableUpdate?> CheckAsync(CancellationToken cancellationToken) => Task.FromResult<AvailableUpdate?>(null);

    public Task DownloadAsync(AvailableUpdate update, Action<int> progress, CancellationToken cancellationToken) => Task.CompletedTask;

    public void ApplyAndRestart()
    {
    }
}
