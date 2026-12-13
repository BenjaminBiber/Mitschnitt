using Avalonia.Threading;
using Mitschnitt.Desktop.Shell;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Desktop.Services;

/// <summary>Stellt Bridge-Ereignisse über den Avalonia-Dispatcher an die <see cref="WebViewBridge"/> zu.</summary>
public sealed class AvaloniaUiEvents(WebViewBridge bridge) : IUiEvents
{
    /// <inheritdoc />
    public void Post(string type, object? payload) => Dispatcher.UIThread.Post(() => bridge.PostEvent(type, payload));
}
