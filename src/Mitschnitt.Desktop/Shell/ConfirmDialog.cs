using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Mitschnitt.Desktop.Shell;

/// <summary>Rückfrage mit „OK“ und „Abbrechen“; Abbrechen ist die Vorgabe (Esc, Schließen).</summary>
public sealed class ConfirmDialog : Window
{
    private bool _confirmed;

    private ConfirmDialog(string title, string message, string confirmText)
    {
        Title = title;
        Width = 420;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var confirm = new Button { Content = confirmText };
        confirm.Click += (_, _) =>
        {
            _confirmed = true;
            Close();
        };
        var cancel = new Button { Content = "Abbrechen", IsCancel = true, IsDefault = true };
        cancel.Click += (_, _) => Close();
        Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(24),
            Spacing = 20,
            Children =
            {
                new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { cancel, confirm },
                },
            },
        };
    }

    /// <summary>Fragt nach; über <paramref name="owner"/>, wenn es sichtbar ist, sonst als eigenes Fenster.</summary>
    public static async Task<bool> AskAsync(string title, string message, string confirmText, Window? owner)
    {
        var dialog = new ConfirmDialog(title, message, confirmText);
        if (owner is { IsVisible: true })
        {
            await dialog.ShowDialog(owner);
        }
        else
        {
            var closed = new TaskCompletionSource();
            dialog.Closed += (_, _) => closed.TrySetResult();
            dialog.Show();
            dialog.Activate();
            await closed.Task;
        }

        return dialog._confirmed;
    }
}
