using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Desktop.Services;

/// <summary>Ordnerdialog des Systems über das Hauptfenster.</summary>
public sealed class AvaloniaFolderPicker(DesktopAppLifetime lifetime) : IFolderPicker
{
    /// <inheritdoc />
    public async Task<string?> PickFolderAsync(string title, CancellationToken cancellationToken)
    {
        return await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var window = lifetime.Window ?? throw new InvalidOperationException("Das Hauptfenster fehlt.");
            var folders = await window.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = title,
                AllowMultiple = false,
            });
            return folders.Count == 0 ? null : folders[0].TryGetLocalPath();
        }).WaitAsync(cancellationToken);
    }
}
