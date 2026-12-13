using System.Windows;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.App.Web;

/// <summary>Stellt Bridge-Ereignisse über den WPF-Dispatcher an die <see cref="WebViewHost"/> zu.</summary>
public sealed class WpfUiEvents(WebViewHost webView) : IUiEvents
{
    /// <inheritdoc />
    public void Post(string type, object? payload) =>
        Application.Current?.Dispatcher.BeginInvoke(() => webView.PostEvent(type, payload));
}
