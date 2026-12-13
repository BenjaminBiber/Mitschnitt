using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Episodes;
using Mitschnitt.Core.Hosting;
using Mitschnitt.Desktop.Composition;
using Mitschnitt.Desktop.Content;
using Mitschnitt.Desktop.Services;
using Mitschnitt.Host;
using Mitschnitt.Host.Composition;
using Mitschnitt.Host.Content;
using Serilog;
using Serilog.Events;
using Velopack;

namespace Mitschnitt.Desktop;

/// <summary>
/// Einstieg: Velopack-Hooks, Single-Instance, Logging, Generic Host, Avalonia (plan-mac-windows.md › 4.2). Endet der
/// Dienst-Host (Abmelden, Herunterfahren, SIGTERM), endet auch die Fensterschleife; endet die Fensterschleife, stoppt
/// der Host (Befund 12.3 Nr. 2).
/// </summary>
public static class Program
{
    /// <summary>Eigener Datenordner statt des Standards, z. B. zum Entwickeln (plan-mac-windows.md › 12.3 Nr. 5).</summary>
    public const string DataFolderVariable = "MITSCHNITT_DATA_DIR";

    private static readonly TimeSpan _sendTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan _stopTimeout = TimeSpan.FromSeconds(10);

    [STAThread]
    public static int Main(string[] args)
    {
        VelopackApp.Build().Run();

        var options = CommandLineOptions.Parse(args);
        var custom = Environment.GetEnvironmentVariable(DataFolderVariable);
        var paths = string.IsNullOrWhiteSpace(custom) ? AppPaths.ForCurrentUser() : new AppPaths(Path.GetFullPath(custom));

        // Windows: derselbe Mutex wie die WPF-App, sodass nie beide laufen. Sonst: Sperrdatei im Datenordner.
        paths.EnsureCreated();
        using var instance = new SingleInstance(
            SingleInstance.NameForCurrentUser(),
            OperatingSystem.IsWindows() ? null : paths.Root);
        if (!instance.TryAcquire())
        {
            if (options.CommandForRunningInstance is { } command)
            {
                instance.SendAsync(command, _sendTimeout, CancellationToken.None).GetAwaiter().GetResult();
            }

            return 0;
        }

        var adopted = false;
        if (OperatingSystem.IsWindows() && string.IsNullOrWhiteSpace(custom))
        {
            adopted = paths.AdoptLegacy(AppPaths.LegacyRootForCurrentUser());
        }

        Log.Logger = CreateLogger(paths);
        try
        {
            if (adopted)
            {
                Log.Information("Daten des Vorgängers NewsPlug nach {Root} übernommen.", paths.Root);
            }

            Log.Information("Mitschnitt {Version} startet (Avalonia, Hintergrund: {Background}, Daten: {Root}).",
                AppVersion.Current, options.Background, paths.Root);
            // Asynchron entsorgt (unten): Der lokale Server kennt nur DisposeAsync.
            var host = CreateHost(args, paths, options);
            var content = host.Services.GetRequiredService<IContentSource>();
            MediaUrl.UseBase(content.MediaBase);
            host.StartAsync().GetAwaiter().GetResult();

            var lifetime = host.Services.GetRequiredService<DesktopAppLifetime>();
            using var stopping = host.Services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping.Register(() =>
            {
                Log.Information("Dienst-Host endet, Mitschnitt wird beendet.");
                lifetime.Shutdown();
            });

            var exitCode = AppBuilder.Configure(() => new App(host.Services, instance, options))
                .UsePlatformDetect()
                .With(new MacOSPlatformOptions { ShowInDock = !options.Background })
                .LogToTrace()
                .StartWithClassicDesktopLifetime(args);

            Log.Information("Fensterschleife beendet (Code {ExitCode}), stoppe Dienste.", exitCode);
            // Avalonias Synchronisationskontext läuft nicht mehr; Fortsetzungen dorthin kämen nie an.
            SynchronizationContext.SetSynchronizationContext(null);
            Task.Run(async () =>
            {
                await content.DisposeAsync();
                await host.StopAsync(_stopTimeout);
                await ((IAsyncDisposable)host).DisposeAsync();
            }).GetAwaiter().GetResult();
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
        builder.Services.AddMitschnittDesktop(
            paths,
            customDataFolder: !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(DataFolderVariable)),
            contentMode: WebViewContentModes.FromEnvironment());
        return builder.Build();
    }
}
