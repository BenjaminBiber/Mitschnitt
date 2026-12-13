using Microsoft.Extensions.DependencyInjection;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Updates;
using Mitschnitt.Content;
using Mitschnitt.Core.Hosting;
using Mitschnitt.Desktop.Services;
using Mitschnitt.Desktop.Shell;
using Mitschnitt.Desktop.Tray;
using Mitschnitt.Host.Abstractions;
using Mitschnitt.Host.Content;
using Mitschnitt.Platform.Common;
using Mitschnitt.Platform.Updates;
using Microsoft.Extensions.Logging;
#if MITSCHNITT_WINDOWS
using Mitschnitt.Platform.Windows;
#else
using Mitschnitt.Host.Speech;
using Mitschnitt.Platform.MacOS;
#endif

namespace Mitschnitt.Desktop.Composition;

/// <summary>Plattformdienste und Hülle der Avalonia-App; ergänzt <c>AddMitschnittHost</c>.</summary>
public static class DesktopServices
{
    /// <summary>Ordner der gebündelten Oberfläche neben der Programmdatei.</summary>
    public static string WwwRoot => Path.Combine(AppContext.BaseDirectory, "Web", "wwwroot");

    /// <summary>Meldet Hülle und Plattformdienste an.</summary>
    public static IServiceCollection AddMitschnittDesktop(this IServiceCollection services, AppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        // Hülle
        services.AddSingleton<DesktopAppLifetime>();
        services.AddSingleton<IContentSource>(sp =>
            new LocalContentServer(WwwRoot, paths.Media, sp.GetRequiredService<ILogger<LocalContentServer>>()));
        services.AddSingleton<WebViewBridge>();
        services.AddSingleton<IUiEvents, AvaloniaUiEvents>();
        services.AddSingleton<IFolderPicker, AvaloniaFolderPicker>();
        services.AddSingleton<MainWindow>();
        services.AddSingleton<TrayController>();
        services.AddSingleton<IUpdateClient, UpdateService>();

        // Benachrichtigungen kommen in Schritt 6 (Mac) bzw. 8 (Windows-Toast mit Klickziel).
        services.AddSingleton<INotifier, LogNotifier>();

#if MITSCHNITT_WINDOWS
        services.AddSingleton<ISecretStore, DpapiSecretStore>();
        services.AddSingleton<IAudioEncoder, MediaFoundationAudioEncoder>();
        services.AddSingleton<ISystemVoice, WindowsSystemVoice>();
        services.AddSingleton<IFileRevealer, ExplorerFileRevealer>();
        services.AddSingleton<IRunKeyStore, RegistryRunKeyStore>();
        services.AddSingleton(sp => new AutostartService(
            sp.GetRequiredService<IRunKeyStore>(),
            Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Mitschnitt.exe")));
        services.AddSingleton<ILoginItem, RunKeyLoginItem>();
        services.AddSingleton<IPowerEvents, PowerEvents>();
#else
        // Vorläufig bis Schritt 6: Schlüssel in einer Datei, kein Autostart, kein Finder.
        services.AddSingleton<ISecretStore, DevelopmentSecretStore>();
        services.AddSingleton<ISystemVoice, NoSystemVoice>();
        services.AddSingleton<IFileRevealer, UnavailableFileRevealer>();
        services.AddSingleton<ILoginItem, NoLoginItem>();
        services.AddSingleton<IPowerEvents, NoPowerEvents>();
#endif
        return services;
    }
}
