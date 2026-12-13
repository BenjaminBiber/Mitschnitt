using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mitschnitt.App.Platform;
using Mitschnitt.App.Shell;
using Mitschnitt.App.Tray;
using Mitschnitt.App.Web;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Hosting;
using Mitschnitt.Core.Updates;
using Mitschnitt.Host;
using Mitschnitt.Host.Abstractions;
using Mitschnitt.Host.Composition;
using Mitschnitt.Platform.Updates;
using Mitschnitt.Platform.Windows;
using Serilog;
using Serilog.Events;
using Velopack;

namespace Mitschnitt.App;

/// <summary>Einstieg: Velopack-Hooks, Single-Instance, Logging, Generic Host, WPF.</summary>
public static class Program
{
    private static readonly TimeSpan _sendTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(10);

    [STAThread]
    public static int Main(string[] args)
    {
        VelopackApp.Build().Run();

        var options = CommandLineOptions.Parse(args);
        using var instance = new SingleInstance(SingleInstance.NameForCurrentUser());
        if (!instance.TryAcquire())
        {
            if (options.CommandForRunningInstance is { } command)
            {
                instance.SendAsync(command, _sendTimeout, CancellationToken.None).GetAwaiter().GetResult();
            }

            return 0;
        }

        var paths = AppPaths.ForCurrentUser();
        bool adopted;
        try
        {
            adopted = paths.AdoptLegacy(AppPaths.LegacyRootForCurrentUser());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Windows.MessageBox.Show(
                $"Die Daten aus „{AppPaths.LegacyRootForCurrentUser()}“ konnten nicht übernommen werden.\n\n" +
                "Bitte das alte NewsPlug beenden (Tray-Symbol → Beenden) und Mitschnitt erneut starten.\n\n" + ex.Message,
                "Mitschnitt", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
            return 1;
        }

        paths.EnsureCreated();
        Log.Logger = CreateLogger(paths);
        try
        {
            if (adopted)
            {
                Log.Information("Daten des Vorgängers NewsPlug nach {Root} übernommen.", paths.Root);
            }

            Log.Information("Mitschnitt {Version} startet (Hintergrund: {Background}).", AppVersion.Current, options.Background);
            using var host = CreateHost(args, paths, options);
            host.StartAsync().GetAwaiter().GetResult();

            var app = new App(host.Services, instance, options);
            app.InitializeComponent();
            var exitCode = app.Run();

            host.StopAsync(_stopTimeout).GetAwaiter().GetResult();
            Log.Information("Mitschnitt beendet (Code {ExitCode}).", exitCode);
            return exitCode;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Mitschnitt ist abgestürzt.");
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    private static Serilog.ILogger CreateLogger(AppPaths paths)
    {
        return new LoggerConfiguration()
#if DEBUG
            .MinimumLevel.Debug()
#else
            .MinimumLevel.Information()
#endif
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.File(
                Path.Combine(paths.Logs, "mitschnitt-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }

    private static IHost CreateHost(string[] args, AppPaths paths, CommandLineOptions options)
    {
        // Voll qualifiziert: „Host“ allein wäre hier der Namensraum Mitschnitt.Host.
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Logging.ClearProviders();
        builder.Logging.AddSerilog(dispose: false);
        builder.Services.AddMitschnittHost(paths, options);

        // Windows-Dienste und die WPF-Hülle.
        builder.Services.AddSingleton<IAudioEncoder, MediaFoundationAudioEncoder>();
        builder.Services.AddSingleton<ISystemVoice, WindowsSystemVoice>();
        builder.Services.AddSingleton<IFileRevealer, ExplorerFileRevealer>();
        builder.Services.AddSingleton<IFolderPicker, WpfFolderPicker>();
        builder.Services.AddSingleton<IUpdateClient, UpdateService>();
        builder.Services.AddSingleton<WebViewHost>();
        builder.Services.AddSingleton<IUiEvents, WpfUiEvents>();
        builder.Services.AddSingleton<MainWindow>();
        builder.Services.AddSingleton<TrayIconService>();
        builder.Services.AddSingleton<TrayController>();
        builder.Services.AddSingleton<IRunKeyStore, RegistryRunKeyStore>();
        builder.Services.AddSingleton(sp => new AutostartService(sp.GetRequiredService<IRunKeyStore>(), Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Mitschnitt.exe")));
        builder.Services.AddSingleton<ILoginItem, RunKeyLoginItem>();
        builder.Services.AddSingleton<TrayNotifier>();
        builder.Services.AddSingleton<INotifier>(sp => sp.GetRequiredService<TrayNotifier>());
        builder.Services.AddSingleton<ISecretStore, DpapiSecretStore>();
        builder.Services.AddSingleton<IPowerEvents, PowerEvents>();
        return builder.Build();
    }
}
