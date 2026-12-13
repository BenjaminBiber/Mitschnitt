using Mitschnitt.Core.Updates;

namespace Mitschnitt.Host.Tests.Fakes;

/// <summary>Läuft nicht aus dem Installer: sucht nie.</summary>
public sealed class NotInstalledUpdateClient : IUpdateClient
{
    public bool IsInstalled => false;

    public Task<AvailableUpdate?> CheckAsync(CancellationToken cancellationToken) => Task.FromResult<AvailableUpdate?>(null);

    public Task DownloadAsync(AvailableUpdate update, Action<int> progress, CancellationToken cancellationToken) => Task.CompletedTask;

    public void ApplyAndRestart()
    {
    }
}
