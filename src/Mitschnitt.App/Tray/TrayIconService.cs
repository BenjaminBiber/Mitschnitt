using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using Mitschnitt.Core.Tray;

namespace Mitschnitt.App.Tray;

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

    private const int SmallIconMetric = 49; // SM_CXSMICON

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

        // TaskbarIcon übernimmt das Icon und gibt das vorige beim Wechsel frei; daher je Wechsel neu laden.
        _icon.Icon = LoadIcon(state);
        _state = state;
    }

    private static Icon LoadIcon(TrayIconState state)
    {
        var name = state switch
        {
            TrayIconState.Running => "tray-running",
            TrayIconState.Error => "tray-error",
            TrayIconState.Disabled => "tray-disabled",
            _ => "tray-normal",
        };
        var resource = Application.GetResourceStream(new Uri($"/Assets/{name}.ico", UriKind.Relative))
            ?? throw new InvalidOperationException($"Ressource Assets/{name}.ico fehlt.");
        using (resource.Stream)
        {
            // Die passende Größe für den Infobereich (16 px bei 100 %, 24 px bei 150 % …) statt einer verkleinerten.
            var size = GetSystemMetrics(SmallIconMetric);
            return new Icon(resource.Stream, size, size);
        }
    }

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    private static MenuItem CreateItem(string header, Action action, bool isDefault = false)
    {
        var item = new MenuItem { Header = header, FontWeight = isDefault ? FontWeights.Bold : FontWeights.Normal };
        item.Click += (_, _) => action();
        return item;
    }
}
