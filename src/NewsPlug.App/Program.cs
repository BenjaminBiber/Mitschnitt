using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NewsPlug.App.Platform;
using NewsPlug.App.Shell;
using NewsPlug.App.Tray;
using NewsPlug.App.Web;
using NewsPlug.App.Web.Handlers;
using NewsPlug.Core.Abstractions;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Hosting;
using Serilog;
using Serilog.Events;
using Velopack;

namespace NewsPlug.App;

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
        paths.EnsureCreated();
        Log.Logger = CreateLogger(paths);
        try
        {
            Log.Information("NewsPlug {Version} startet (Hintergrund: {Background}).", AppVersion.Current, options.Background);
            using var host = CreateHost(args, paths, options);
            host.StartAsync().GetAwaiter().GetResult();

            var app = new App(host.Services, instance, options);
            app.InitializeComponent();
            var exitCode = app.Run();

            host.StopAsync(_stopTimeout).GetAwaiter().GetResult();
            Log.Information("NewsPlug beendet (Code {ExitCode}).", exitCode);
            return exitCode;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "NewsPlug ist abgestürzt.");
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
                Path.Combine(paths.Logs, "newsplug-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }

    private static IHost CreateHost(string[] args, AppPaths paths, CommandLineOptions options)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Logging.ClearProviders();
        builder.Logging.AddSerilog(dispose: false);

        builder.Services.AddSingleton(paths);
        builder.Services.AddSingleton(options);
        builder.Services.AddSingleton<BridgeDispatcher>();
        builder.Services.AddSingleton<IBridgeHandler, AppVersionHandler>();
        builder.Services.AddSingleton<WebViewHost>();
        builder.Services.AddSingleton<MainWindow>();
        builder.Services.AddSingleton<TrayIconService>();
        builder.Services.AddSingleton<TrayNotifier>();
        builder.Services.AddSingleton<INotifier>(sp => sp.GetRequiredService<TrayNotifier>());
        builder.Services.AddSingleton<ISecretStore, DpapiSecretStore>();
        builder.Services.AddSingleton<IPowerEvents, PowerEvents>();
        return builder.Build();
    }
}
