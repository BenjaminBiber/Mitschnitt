using Microsoft.Extensions.DependencyInjection;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Updates;
using Mitschnitt.Content;
using Mitschnitt.Desktop.Content;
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
using Mitschnitt.Core.Claude;
using Mitschnitt.Host.Speech;
using Mitschnitt.Platform.MacOS;
#endif

namespace Mitschnitt.Desktop.Composition;

/// <summary>Plattformdienste und Hülle der Avalonia-App; ergänzt <c>AddMitschnittHost</c>.</summary>
public static class DesktopServices
{
#if DEBUG
    private const bool IsDebugBuild = true;
#else
    private const bool IsDebugBuild = false;
#endif

    /// <summary>Ordner der gebündelten Oberfläche neben der Programmdatei.</summary>
    public static string WwwRoot => Path.Combine(AppContext.BaseDirectory, "Web", "wwwroot");

    /// <summary>
    /// Ob die Hülle den Autostart-Eintrag der echten Installation pflegt: nicht im Entwicklungsbuild und nicht mit
    /// eigenem Datenordner (wie <c>MacLoginItem.ExecutableFor</c> auf dem Mac).
    /// </summary>
    public static bool ManagesLoginItem(bool isDebugBuild, bool customDataFolder) => !isDebugBuild && !customDataFolder;

    /// <summary>Meldet Hülle und Plattformdienste an.</summary>
    /// <param name="services">Dienste.</param>
    /// <param name="paths">Datenordner.</param>
    /// <param name="customDataFolder">Eigener Datenordner (<c>MITSCHNITT_DATA_DIR</c>): Autostart und Schlüsselbund-Eintrag der
    /// echten Installation bleiben dann unberührt.</param>
    /// <param name="contentMode">Inhaltsquelle; <see cref="WebViewContentMode.FolderMapping"/> nur unter Windows.</param>
    public static IServiceCollection AddMitschnittDesktop(
        this IServiceCollection services,
        AppPaths paths,
        bool customDataFolder = false,
        WebViewContentMode contentMode = WebViewContentMode.LocalServer)
    {
        ArgumentNullException.ThrowIfNull(paths);

        // Hülle
        services.AddSingleton<DesktopAppLifetime>();
#if MITSCHNITT_WINDOWS
        if (contentMode == WebViewContentMode.FolderMapping)
        {
            services.AddSingleton<IContentSource>(sp =>
                new FolderMappedContent(WwwRoot, paths.Media, sp.GetRequiredService<ILogger<FolderMappedContent>>()));
        }
        else
#endif
        {
            services.AddSingleton<IContentSource>(sp =>
                new LocalContentServer(WwwRoot, paths.Media, sp.GetRequiredService<ILogger<LocalContentServer>>()));
        }

        services.AddSingleton<WebViewBridge>();
        services.AddSingleton<IUiEvents, AvaloniaUiEvents>();
        services.AddSingleton<IFolderPicker, AvaloniaFolderPicker>();
        services.AddSingleton<MainWindow>();
        services.AddSingleton<TrayController>();
        services.AddSingleton<IUpdateClient, UpdateService>();

#if MITSCHNITT_WINDOWS
        services.AddSingleton<ISecretStore, DpapiSecretStore>();
        services.AddSingleton<IAudioEncoder, MediaFoundationAudioEncoder>();
        services.AddSingleton<ISystemVoice, WindowsSystemVoice>();
        services.AddSingleton<IFileRevealer, ExplorerFileRevealer>();
        if (ManagesLoginItem(IsDebugBuild, customDataFolder))
        {
            services.AddSingleton<IRunKeyStore, RegistryRunKeyStore>();
            services.AddSingleton(sp => new AutostartService(
                sp.GetRequiredService<IRunKeyStore>(),
                Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Mitschnitt.exe")));
            services.AddSingleton<ILoginItem, RunKeyLoginItem>();
        }
        else
        {
            services.AddSingleton<ILoginItem, NoLoginItem>();
        }

        services.AddSingleton<IPowerEvents, PowerEvents>();
        services.AddSingleton<IDockIcon, NoDockIcon>();

        services.AddSingleton(sp => new WindowsToastNotifier(
            Path.Combine(AppContext.BaseDirectory, "Assets", "app.png"),
            sp.GetRequiredService<ILogger<WindowsToastNotifier>>()));
        services.AddSingleton<INotifier>(sp => sp.GetRequiredService<WindowsToastNotifier>());
        services.AddSingleton<INotificationNavigation>(sp => sp.GetRequiredService<WindowsToastNotifier>());
#else
        services.AddSingleton<IProcessRunner, SystemProcessRunner>();
        services.AddSingleton<ISecretStore>(sp => new KeychainSecretStore(
            sp.GetRequiredService<IProcessRunner>(),
            KeychainSecretStore.AccountFor(paths.Root, isDefaultRoot: !customDataFolder),
            sp.GetRequiredService<ILogger<KeychainSecretStore>>()));
        services.AddSingleton<ISystemVoice, NoSystemVoice>();
        services.AddSingleton<IFileRevealer, MacFileRevealer>();
        services.AddSingleton<ILoginItem>(sp => new MacLoginItem(
            MacLoginItem.UserLaunchAgents,
            MacLoginItem.ExecutableFor(Environment.ProcessPath, IsDebugBuild, customDataFolder),
            sp.GetRequiredService<ILogger<MacLoginItem>>()));
        services.AddSingleton<IPowerEvents, NoPowerEvents>();
        services.AddSingleton<IDockIcon, MacDockIcon>();
        services.AddSingleton<INotifier, MacNotifier>();
        services.AddSingleton<IClaudePathSource, LoginShellPath>();
#endif
        return services;
    }
}
