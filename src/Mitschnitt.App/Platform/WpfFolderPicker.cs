using System.Windows;
using Microsoft.Win32;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.App.Platform;

/// <summary>Ordnerdialog von WPF, mit dem Hauptfenster als Besitzer, wenn es sichtbar ist.</summary>
public sealed class WpfFolderPicker : IFolderPicker
{
    /// <inheritdoc />
    public async Task<string?> PickFolderAsync(string title, CancellationToken cancellationToken)
    {
        var application = Application.Current ?? throw new InvalidOperationException("Keine WPF-Anwendung.");
        return await application.Dispatcher.InvokeAsync(() =>
        {
            var dialog = new OpenFolderDialog { Title = title, Multiselect = false };
            var owner = application.MainWindow is { IsVisible: true } window ? window : null;
            var picked = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
            return picked == true ? dialog.FolderName : null;
        });
    }
}
