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
using NewsPlug.Core.Claude;
using NewsPlug.Core.Episodes;
using NewsPlug.Core.Hosting;
using NewsPlug.Core.Interests;
using NewsPlug.Core.Onboarding;
using NewsPlug.Core.Pipeline;
using NewsPlug.Core.Pipeline.Steps;
using NewsPlug.Core.Settings;
using NewsPlug.Core.Storage;
using NewsPlug.Core.Storage.Repositories;
using NewsPlug.Core.Storage.Seed;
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
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(new SettingsStore(paths.Settings));
        builder.Services.AddSingleton(_ => OpenDatabase(paths));
        builder.Services.AddSingleton<RunRepository>();
        builder.Services.AddSingleton<RunStepRepository>();
        builder.Services.AddSingleton<ClaudeCallRepository>();
        builder.Services.AddSingleton<EpisodeRepository>();
        builder.Services.AddSingleton<EpisodeTopicRepository>();
        builder.Services.AddSingleton<RatingRepository>();
        builder.Services.AddSingleton<InterestRepository>();
        builder.Services.AddSingleton<SourceRepository>();
        builder.Services.AddSingleton<ProjectRepository>();
        builder.Services.AddSingleton<ClaudeProfileLocator>();
        builder.Services.AddSingleton<ClaudeExecutableLocator>();
        builder.Services.AddSingleton<IClaudeProcessStarter, SystemClaudeProcessStarter>();
        builder.Services.AddSingleton(sp => new ClaudeCheckService(
            sp.GetRequiredService<SettingsStore>(),
            sp.GetRequiredService<ClaudeProfileLocator>(),
            sp.GetRequiredService<ClaudeExecutableLocator>(),
            sp.GetRequiredService<IClaudeProcessStarter>(),
            sp.GetRequiredService<ClaudeCallRepository>(),
            Path.Combine(paths.Work, "claude-check"),
            sp.GetRequiredService<TimeProvider>()));
        builder.Services.AddSingleton<IClaudeCheck>(sp => sp.GetRequiredService<ClaudeCheckService>());
        builder.Services.AddSingleton(sp => new OnboardingService(
            sp.GetRequiredService<SettingsStore>(),
            sp.GetRequiredService<InterestRepository>(),
            sp.GetRequiredService<SourceRepository>(),
            sp.GetRequiredService<ProjectRepository>(),
            sp.GetRequiredService<ISecretStore>(),
            sp.GetRequiredService<ClaudeCheckService>().Resolve));
        builder.Services.AddSingleton<IRunStep, PrecheckStep>();
        builder.Services.AddSingleton<RunCheckpointStore>();
        builder.Services.AddSingleton<RunLock>();
        builder.Services.AddSingleton<ProgressReporter>();
        builder.Services.AddSingleton<RunOrchestrator>();
        builder.Services.AddSingleton<RunLauncher>();
        builder.Services.AddSingleton<RunDetails>();
        builder.Services.AddSingleton<EpisodeArchive>();
        builder.Services.AddSingleton<InterestCatalog>();
        builder.Services.AddSingleton<AppStatusService>();
        builder.Services.AddSingleton<BridgeDispatcher>();
        builder.Services.AddSingleton<IBridgeHandler, AppVersionHandler>();
        builder.Services.AddSingleton<IBridgeHandler, StatusGetHandler>();
        builder.Services.AddSingleton<IBridgeHandler, RunStartHandler>();
        builder.Services.AddSingleton<IBridgeHandler, RunsGetHandler>();
        builder.Services.AddSingleton<IBridgeHandler, EpisodesListHandler>();
        builder.Services.AddSingleton<IBridgeHandler, EpisodesGetHandler>();
        builder.Services.AddSingleton<IBridgeHandler, EpisodesDeleteHandler>();
        builder.Services.AddSingleton<IBridgeHandler, EpisodesOpenFolderHandler>();
        builder.Services.AddSingleton<IBridgeHandler, InterestsListHandler>();
        builder.Services.AddSingleton<IBridgeHandler, InterestsAddHandler>();
        builder.Services.AddSingleton<IBridgeHandler, InterestsUpdateHandler>();
        builder.Services.AddSingleton<IBridgeHandler, InterestsDeleteHandler>();
        builder.Services.AddSingleton<IBridgeHandler, InterestsToggleHandler>();
        builder.Services.AddSingleton<IBridgeHandler, OnboardingStateHandler>();
        builder.Services.AddSingleton<IBridgeHandler, OnboardingCompleteHandler>();
        builder.Services.AddSingleton<IBridgeHandler, ClaudeProfilesHandler>();
        builder.Services.AddSingleton<IBridgeHandler, ClaudeCheckHandler>();
        builder.Services.AddSingleton<IBridgeHandler, SpeechVoicesHandler>();
        builder.Services.AddSingleton<IBridgeHandler, OutputFolderPickHandler>();
        builder.Services.AddSingleton<WebViewHost>();
        builder.Services.AddSingleton<RunEventForwarder>();
        builder.Services.AddSingleton<MainWindow>();
        builder.Services.AddSingleton<TrayIconService>();
        builder.Services.AddSingleton<TrayNotifier>();
        builder.Services.AddSingleton<INotifier>(sp => sp.GetRequiredService<TrayNotifier>());
        builder.Services.AddSingleton<ISecretStore, DpapiSecretStore>();
        builder.Services.AddSingleton<IPowerEvents, PowerEvents>();
        return builder.Build();
    }

    private static Database OpenDatabase(AppPaths paths)
    {
        var database = new Database(paths.Database);
        database.Initialize();
        new DatabaseSeeder(database).Apply();
        return database;
    }
}
