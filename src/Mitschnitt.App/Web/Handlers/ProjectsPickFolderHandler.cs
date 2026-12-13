using System.Text.Json;
using System.Windows;
using Microsoft.Win32;
using Mitschnitt.Core.Bridge;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>projects.pickFolder</c>: nativer Ordnerdialog; <c>{path}</c> oder <c>{path: null}</c> bei Abbruch.</summary>
public sealed class ProjectsPickFolderHandler : IBridgeHandler
{
    public string Type => "projects.pickFolder";

    public async Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var application = Application.Current ?? throw new BridgeException(BridgeErrorCodes.Unavailable, "Der Ordnerdialog ist gerade nicht verfügbar.");
        var path = await application.Dispatcher.InvokeAsync(() =>
        {
            var dialog = new OpenFolderDialog { Title = "Projektordner wählen", Multiselect = false };
            var owner = application.MainWindow is { IsVisible: true } window ? window : null;
            var picked = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
            return picked == true ? dialog.FolderName : null;
        });
        return new { Path = path };
    }
}
