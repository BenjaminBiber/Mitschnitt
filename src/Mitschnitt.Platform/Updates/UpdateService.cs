using Mitschnitt.Core.Updates;
using Velopack;
using Velopack.Sources;

namespace Mitschnitt.Platform.Updates;

/// <summary>
/// Velopack gegen die GitHub Releases von <c>BenjaminBiber/Mitschnitt</c>. Ohne Installer (Entwicklungsordner)
/// ist <see cref="IsInstalled"/> falsch und es wird nichts abgefragt.
/// </summary>
public sealed class UpdateService : IUpdateClient
{
    /// <summary>Repository mit den Velopack-Releases.</summary>
    public const string RepositoryUrl = "https://github.com/BenjaminBiber/Mitschnitt";

    private readonly UpdateManager _manager = new(new GithubSource(RepositoryUrl, accessToken: null, prerelease: false));
    private UpdateInfo? _pending;

    public bool IsInstalled => _manager.IsInstalled;

    public async Task<AvailableUpdate?> CheckAsync(CancellationToken cancellationToken)
    {
        var info = await _manager.CheckForUpdatesAsync().WaitAsync(cancellationToken).ConfigureAwait(false);
        _pending = info;
        return info is null ? null : new AvailableUpdate(info.TargetFullRelease.Version.ToString(), info.TargetFullRelease.NotesMarkdown);
    }

    public async Task DownloadAsync(AvailableUpdate update, Action<int> progress, CancellationToken cancellationToken)
    {
        var info = _pending ?? throw new InvalidOperationException("Es wurde noch nicht nach Updates gesucht.");
        await _manager.DownloadUpdatesAsync(info, progress, cancellationToken).ConfigureAwait(false);
    }

    public void ApplyAndRestart()
    {
        var info = _pending ?? throw new InvalidOperationException("Es wurde noch nicht nach Updates gesucht.");
        _manager.ApplyUpdatesAndRestart(info.TargetFullRelease);
    }
}
