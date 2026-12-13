using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mitschnitt.App.Hosting;
using Mitschnitt.App.Platform;
using Mitschnitt.App.Shell;
using Mitschnitt.App.Tray;
using Mitschnitt.App.Updates;
using Mitschnitt.App.Web;
using Mitschnitt.App.Web.Handlers;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Episodes;
using Mitschnitt.Core.Hosting;
using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Tips;
using Mitschnitt.Core.Onboarding;
using Mitschnitt.Core.Projects;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Scheduling;
using Mitschnitt.Core.Selection;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Storage.Seed;
using Mitschnitt.Core.Updates;
using Mitschnitt.Core.Usage;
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
        builder.Services.AddSingleton<INetworkStatus, SystemNetworkStatus>();
        builder.Services.AddPipeline(paths);
        builder.Services.AddSingleton<RunCheckpointStore>();
        builder.Services.AddSingleton<RunLock>();
        builder.Services.AddSingleton<ProgressReporter>();
        builder.Services.AddSingleton<RunOrchestrator>();
        builder.Services.AddSingleton<RunLauncher>();
        builder.Services.AddSingleton<RunDetails>();
        builder.Services.AddSingleton<SourceRepository>();
        builder.Services.AddSingleton<FindingRepository>();
        builder.Services.AddSingleton<SourceCatalog>();
        builder.Services.AddSingleton<EpisodeArchive>();
        builder.Services.AddSingleton(_ => new ScheduleCalculator(TimeProvider.System));
        builder.Services.AddSingleton<TipRepository>();
        builder.Services.AddSingleton(sp => new TipService(sp.GetRequiredService<TipRepository>(), sp.GetRequiredService<FindingRepository>()));
        builder.Services.AddSingleton<IBridgeHandler, TipsListHandler>();
        builder.Services.AddSingleton<IBridgeHandler, TipsAddHandler>();
        builder.Services.AddSingleton<IBridgeHandler, TipsDeleteHandler>();
        builder.Services.AddSingleton<UsageLedgerRepository>();
        builder.Services.AddSingleton<InterestCatalog>();
        builder.Services.AddSingleton(sp => CreateStatusService(sp));
        builder.Services.AddSingleton(sp =>
        {
            var settings = sp.GetRequiredService<SettingsStore>();
            return new LimitPolicy(() => settings.Load().Limits);
        });
        builder.Services.AddSingleton<UsageLedger>();
        builder.Services.AddSingleton<UsageWarningNotifier>();
        builder.Services.AddSingleton<UsageMonthReader>();
        builder.Services.AddSingleton<BridgeDispatcher>();
        builder.Services.AddSingleton<IBridgeHandler, AppVersionHandler>();
        builder.Services.AddSingleton<IBridgeHandler, StatusGetHandler>();
        builder.Services.AddSingleton<IBridgeHandler, RunStartHandler>();
        builder.Services.AddSingleton<IBridgeHandler, RunRetryHandler>();
        builder.Services.AddSingleton<IBridgeHandler, RunsGetHandler>();
        builder.Services.AddSingleton<IBridgeHandler, EpisodesListHandler>();
        builder.Services.AddSingleton<IBridgeHandler, EpisodesGetHandler>();
        builder.Services.AddSingleton<IBridgeHandler, EpisodesDeleteHandler>();
        builder.Services.AddSingleton<IBridgeHandler, EpisodesOpenFolderHandler>();
        builder.Services.AddSingleton<CandidateRepository>();
        builder.Services.AddSingleton<InterestWeighting>();
        builder.Services.AddSingleton<IBridgeHandler, RatingsSetHandler>();
        builder.Services.AddSingleton<SettingsEditor>();
        builder.Services.AddSingleton<SecretsEditor>();
        builder.Services.AddSingleton<PronunciationRepository>();
        builder.Services.AddSingleton<PronunciationEditor>();
        builder.Services.AddSingleton<IAudioEncoder, MediaFoundationAudioEncoder>();
        builder.Services.AddSingleton<SpeechSynthesizerFactory>();
        builder.Services.AddSingleton<ISpeechVoices>(sp => sp.GetRequiredService<SpeechSynthesizerFactory>());
        builder.Services.AddSingleton(sp => new SpeechPreview(
            sp.GetRequiredService<SettingsStore>(),
            sp.GetRequiredService<PronunciationRepository>(),
            sp.GetRequiredService<SpeechSynthesizerFactory>().Create,
            paths.Media,
            sp.GetRequiredService<TimeProvider>()));
        builder.Services.AddSingleton<IBridgeHandler, SettingsGetHandler>();
        builder.Services.AddSingleton<IBridgeHandler, SettingsSaveHandler>();
        builder.Services.AddSingleton<IBridgeHandler, SecretsStatusHandler>();
        builder.Services.AddSingleton<IBridgeHandler, SecretsSetHandler>();
        builder.Services.AddSingleton<IBridgeHandler, SecretsClearHandler>();
        builder.Services.AddSingleton<IBridgeHandler, PronunciationsListHandler>();
        builder.Services.AddSingleton<IBridgeHandler, PronunciationsAddHandler>();
        builder.Services.AddSingleton<IBridgeHandler, PronunciationsUpdateHandler>();
        builder.Services.AddSingleton<IBridgeHandler, PronunciationsDeleteHandler>();
        builder.Services.AddSingleton<IBridgeHandler, SpeechPreviewHandler>();
        builder.Services.AddSingleton<IBridgeHandler, UsageMonthHandler>();
        builder.Services.AddSingleton<IBridgeHandler, SourcesListHandler>();
        builder.Services.AddSingleton<IBridgeHandler, SourcesAddHandler>();
        builder.Services.AddSingleton<IBridgeHandler, SourcesUpdateHandler>();
        builder.Services.AddSingleton<IBridgeHandler, SourcesToggleHandler>();
        builder.Services.AddSingleton<IBridgeHandler, SourcesDeleteHandler>();
        builder.Services.AddSingleton<ProjectRepository>();
        // Ohne registrierte IBriefRefreshQueue meldet „Jetzt aktualisieren“ UNAVAILABLE.
        builder.Services.AddSingleton(sp => new ProjectCatalog(sp.GetRequiredService<ProjectRepository>(), sp.GetService<IBriefRefreshQueue>()));
        builder.Services.AddSingleton<IBridgeHandler, ProjectsListHandler>();
        builder.Services.AddSingleton<IBridgeHandler, ProjectsPickFolderHandler>();
        builder.Services.AddSingleton<IBridgeHandler, ProjectsAddHandler>();
        builder.Services.AddSingleton<IBridgeHandler, ProjectsRemoveHandler>();
        builder.Services.AddSingleton<IBridgeHandler, ProjectsRefreshBriefHandler>();
        builder.Services.AddSingleton<IBridgeHandler, ProjectsSaveNotesHandler>();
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
        builder.Services.AddSingleton<IUpdateClient, UpdateService>();
        builder.Services.AddSingleton(sp => new UpdateCoordinator(
            sp.GetRequiredService<IUpdateClient>(),
            AppVersion.Current,
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<ILogger<UpdateCoordinator>>()));
        builder.Services.AddSingleton<IBridgeHandler, UpdateGetHandler>();
        builder.Services.AddSingleton<IBridgeHandler, UpdateCheckHandler>();
        builder.Services.AddSingleton<IBridgeHandler, UpdateInstallHandler>();
        builder.Services.AddSingleton<WebViewHost>();
        builder.Services.AddSingleton<RunEventForwarder>();
        builder.Services.AddSingleton<UsageEventForwarder>();
        builder.Services.AddSingleton<MainWindow>();
        builder.Services.AddSingleton<TrayIconService>();
        builder.Services.AddSingleton<TrayController>();
        builder.Services.AddSingleton<IRunKeyStore, RegistryRunKeyStore>();
        builder.Services.AddSingleton(sp => new AutostartService(sp.GetRequiredService<IRunKeyStore>(), Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Mitschnitt.exe")));
        builder.Services.AddSingleton<TrayNotifier>();
        builder.Services.AddSingleton<INotifier>(sp => sp.GetRequiredService<TrayNotifier>());
        builder.Services.AddSingleton<ISecretStore, DpapiSecretStore>();
        builder.Services.AddSingleton<IPowerEvents, PowerEvents>();
        return builder.Build();
    }

    private static AppStatusService CreateStatusService(IServiceProvider services)
    {
        var calculator = services.GetRequiredService<ScheduleCalculator>();
        var ledgerRepository = services.GetRequiredService<UsageLedgerRepository>();
        var claudeCalls = services.GetRequiredService<ClaudeCallRepository>();
        var time = services.GetRequiredService<TimeProvider>();
        return new AppStatusService(
            services.GetRequiredService<SettingsStore>(),
            services.GetRequiredService<RunRepository>(),
            services.GetRequiredService<EpisodeRepository>(),
            services.GetRequiredService<EpisodeArchive>(),
            services.GetRequiredService<ProgressReporter>(),
            settings => calculator.NextOccurrence(settings.Schedule, time.GetUtcNow()),
            settings =>
            {
                var policy = new LimitPolicy(settings.Limits);
                return MonthUsageInfo.Create(new UsageLedger(ledgerRepository, claudeCalls, policy, time), policy);
            },
            services.GetRequiredService<TipRepository>());
    }

    private static Database OpenDatabase(AppPaths paths)
    {
        var database = new Database(paths.Database);
        database.Initialize();
        new DatabaseSeeder(database).Apply();
        return database;
    }
}
