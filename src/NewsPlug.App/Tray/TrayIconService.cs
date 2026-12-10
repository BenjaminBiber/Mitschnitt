using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using NewsPlug.Core.Tray;

namespace NewsPlug.App.Tray;

/// <summary>
/// Tray-Icon nach contracts/ui-contract.md › Tray: Linksklick öffnet das Hauptfenster; Kontextmenü „Öffnen“,
/// „Folge jetzt erzeugen“, „Letzte Folge abspielen“, „Mitschnitt aktiv“, „Nach Updates suchen“, „Beenden“;
/// Tooltip und Icon-Zustand aus <see cref="TrayPresentation"/>.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private TaskbarIcon? _icon;
    private MenuItem? _runNow;
    private MenuItem? _playLatest;
    private MenuItem? _enabled;
    private TrayIconState? _state;

    /// <summary>Linksklick oder „Öffnen“.</summary>
    public event EventHandler? OpenRequested;

    /// <summary>„Folge jetzt erzeugen“.</summary>
    public event EventHandler? RunNowRequested;

    /// <summary>„Letzte Folge abspielen“.</summary>
    public event EventHandler? PlayLatestRequested;

    /// <summary>„Mitschnitt aktiv“ umgeschaltet; Argument ist der neue Wert.</summary>
    public event EventHandler<bool>? EnabledToggled;

    /// <summary>„Nach Updates suchen“.</summary>
    public event EventHandler? UpdateCheckRequested;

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

        _runNow = CreateItem("Folge jetzt erzeugen", () => RunNowRequested?.Invoke(this, EventArgs.Empty));
        _playLatest = CreateItem("Letzte Folge abspielen", () => PlayLatestRequested?.Invoke(this, EventArgs.Empty));
        _playLatest.IsEnabled = false;
        _enabled = new MenuItem { Header = "Mitschnitt aktiv", IsCheckable = true, IsChecked = true };
        _enabled.Click += (_, _) => EnabledToggled?.Invoke(this, _enabled.IsChecked);

        var menu = new ContextMenu();
        menu.Items.Add(CreateItem("Öffnen", () => OpenRequested?.Invoke(this, EventArgs.Empty), isDefault: true));
        menu.Items.Add(_runNow);
        menu.Items.Add(_playLatest);
        menu.Items.Add(new Separator());
        menu.Items.Add(_enabled);
        menu.Items.Add(CreateItem("Nach Updates suchen", () => UpdateCheckRequested?.Invoke(this, EventArgs.Empty)));
        menu.Items.Add(new Separator());
        menu.Items.Add(CreateItem("Beenden", () => ExitRequested?.Invoke(this, EventArgs.Empty)));

        _icon = new TaskbarIcon
        {
            ToolTipText = "Mitschnitt",
            ContextMenu = menu,
            MenuActivation = PopupActivationMode.RightClick,
            NoLeftClickDelay = true,
        };
        SetState(TrayIconState.Normal);
        _icon.TrayLeftMouseUp += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
        _icon.TrayBalloonTipClicked += (_, _) => NotificationClicked?.Invoke(this, EventArgs.Empty);
        _icon.ForceCreate(enablesEfficiencyMode: false);
    }

    /// <summary>Übernimmt Tooltip, Icon-Zustand und Menüzustand; nur auf dem UI-Thread aufrufen.</summary>
    public void Apply(TrayPresentation presentation)
    {
        ArgumentNullException.ThrowIfNull(presentation);
        if (_icon is null)
        {
            return;
        }

        _icon.ToolTipText = presentation.ToolTip;
        _runNow!.IsEnabled = presentation.CanStartRun;
        _playLatest!.IsEnabled = presentation.HasLatestEpisode;
        _enabled!.IsChecked = presentation.Enabled;
        SetState(presentation.State);
    }

    public void Dispose()
    {
        _icon?.Dispose();
        _icon = null;
    }

    private void SetState(TrayIconState state)
    {
        if (_icon is null || _state == state)
        {
            return;
        }

        _state = state;
        _icon.IconSource = CreateIconSource(state);
    }

    private static GeneratedIconSource CreateIconSource(TrayIconState state)
    {
        // Platzhalter bis zum gestalteten Icon unter Assets/: „N“ auf der Farbe des Zustands.
        var (text, background) = state switch
        {
            TrayIconState.Running => ("N", Color.FromRgb(0x16, 0xA3, 0x4A)),
            TrayIconState.Error => ("!", Color.FromRgb(0xDC, 0x26, 0x26)),
            TrayIconState.Disabled => ("N", Color.FromRgb(0x9C, 0xA3, 0xAF)),
            _ => ("N", Color.FromRgb(0x25, 0x63, 0xEB)),
        };
        return new GeneratedIconSource
        {
            Text = text,
            Foreground = Brushes.White,
            Background = new SolidColorBrush(background),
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
