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

    /// <summary>Meldet Hülle und Plattformdienste an.</summary>
    /// <param name="services">Dienste.</param>
    /// <param name="paths">Datenordner.</param>
    /// <param name="customDataFolder">Eigener Datenordner (<c>MITSCHNITT_DATA_DIR</c>): Autostart und Schlüsselbund-Eintrag der
    /// echten Installation bleiben dann unberührt.</param>
    public static IServiceCollection AddMitschnittDesktop(this IServiceCollection services, AppPaths paths, bool customDataFolder = false)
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
        services.AddSingleton<IDockIcon, NoDockIcon>();

        // Toast mit Klickziel kommt mit der Umstellung (plan-mac-windows.md › Schritt 8).
        services.AddSingleton<INotifier, LogNotifier>();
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
