using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using H.NotifyIcon;
using H.NotifyIcon.Core;

namespace NewsPlug.App.Tray;

/// <summary>
/// Tray-Icon: Linksklick öffnet das Hauptfenster, Kontextmenü mit „Öffnen“ und „Beenden“
/// (contracts/ui-contract.md › Tray). Weitere Einträge und Icon-Zustände folgen mit Pipeline und Benachrichtigungen.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private TaskbarIcon? _icon;

    /// <summary>Linksklick oder „Öffnen“.</summary>
    public event EventHandler? OpenRequested;

    /// <summary>„Beenden“ im Kontextmenü.</summary>
    public event EventHandler? ExitRequested;

    /// <summary>Klick auf eine Benachrichtigung.</summary>
    public event EventHandler? NotificationClicked;

    /// <summary>Zeigt eine Benachrichtigung; <c>false</c>, wenn das Icon noch nicht angelegt ist.</summary>
    public bool ShowNotification(string title, string message, NotificationIcon icon)
    {
        if (_icon is null)
        {
            return false;
        }

        _icon.ShowNotification(title, message, icon);
        return true;
    }

    /// <summary>Legt das Icon im Infobereich an.</summary>
    public void Show()
    {
        if (_icon is not null)
        {
            return;
        }

        var menu = new ContextMenu();
        menu.Items.Add(CreateItem("Öffnen", () => OpenRequested?.Invoke(this, EventArgs.Empty), isDefault: true));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateItem("Beenden", () => ExitRequested?.Invoke(this, EventArgs.Empty)));

        _icon = new TaskbarIcon
        {
            ToolTipText = "NewsPlug",
            IconSource = CreateIconSource(),
            ContextMenu = menu,
            MenuActivation = PopupActivationMode.RightClick,
            NoLeftClickDelay = true,
        };
        _icon.TrayLeftMouseUp += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
        _icon.TrayBalloonTipClicked += (_, _) => NotificationClicked?.Invoke(this, EventArgs.Empty);
        _icon.ForceCreate(enablesEfficiencyMode: false);
    }

    public void Dispose()
    {
        _icon?.Dispose();
        _icon = null;
    }

    private static GeneratedIconSource CreateIconSource()
    {
        // Platzhalter bis zum gestalteten Icon unter Assets/: „N“ auf Akzentfarbe.
        return new GeneratedIconSource
        {
            Text = "N",
            Foreground = Brushes.White,
            Background = new SolidColorBrush(Color.FromRgb(0x25, 0x63, 0xEB)),
            FontWeight = FontWeights.Bold,
            FontSize = 72,
            CornerRadius = new CornerRadius(20),
        };
    }

    private static MenuItem CreateItem(string header, Action action, bool isDefault = false)
    {
        var item = new MenuItem { Header = header, FontWeight = isDefault ? FontWeights.Bold : FontWeights.Normal };
        item.Click += (_, _) => action();
        return item;
    }
}
