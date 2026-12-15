using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Episodes;
using Mitschnitt.Core.Hosting;
using Mitschnitt.Core.Interests;
using Mitschnitt.Core.Tips;
using Mitschnitt.Core.Onboarding;
using Mitschnitt.Core.Overview;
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
using Mitschnitt.Core.Telegram;
using Mitschnitt.Core.Updates;
using Mitschnitt.Core.Usage;
using Mitschnitt.Host.Events;
using Mitschnitt.Host.Handlers;
using Mitschnitt.Host.Hosting;
using Mitschnitt.Host.Speech;

namespace Mitschnitt.Host.Composition;

/// <summary>
/// Verdrahtung aller plattformneutralen Dienste: Datenbank, Pipeline, Hintergrunddienste, Bridge-Handler und
/// Ereignis-Weiterleitung. Die Hülle meldet dazu ihre Plattformdienste an: <see cref="ISecretStore"/>,
/// <see cref="INotifier"/>, <see cref="IPowerEvents"/>, <see cref="IUpdateClient"/>,
/// <see cref="Abstractions.IUiEvents"/>, <see cref="Abstractions.IFolderPicker"/>, <see cref="Abstractions.IFileRevealer"/>,
/// <see cref="Abstractions.ILoginItem"/> und <see cref="Abstractions.ISystemVoice"/>.
/// </summary>
public static class MitschnittServices
{
    /// <summary>Meldet die plattformneutralen Dienste an.</summary>
    public static IServiceCollection AddMitschnittHost(this IServiceCollection services, AppPaths paths, CommandLineOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(options);

        services.AddSingleton(paths);
        services.AddSingleton(options);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(new SettingsStore(paths.Settings));
        services.AddSingleton(sp => OpenDatabase(paths, sp.GetRequiredService<SettingsStore>()));
        services.AddSingleton<RunRepository>();
        services.AddSingleton<RunStepRepository>();
        services.AddSingleton<ClaudeCallRepository>();
        services.AddSingleton<EpisodeRepository>();
        services.AddSingleton<EpisodeTopicRepository>();
        services.AddSingleton<RatingRepository>();
        services.AddSingleton<ItemRatingRepository>();
        services.AddSingleton<CoverageRepository>();
        services.AddSingleton<InterestRepository>();
        services.AddSingleton<ChannelRepository>();
        services.AddSingleton<ChannelItemRepository>();
        services.AddSingleton<SourceChannelRepository>();
        services.AddSingleton<ChannelProfile>();
        services.AddSingleton<ChannelScopeFactory>();
        services.AddSingleton<ChannelCatalog>();
        services.AddSingleton<CoverageReader>();
        services.AddSingleton<ChannelRanking>();
        services.AddSingleton<OverviewSchedule>();
        services.AddSingleton<OverviewReader>();
        services.AddSingleton<OverviewFeedback>();
        services.AddSingleton<SourceRepository>();
        services.AddSingleton<ProjectRepository>();
        services.AddSingleton<ClaudeProfileLocator>();
        services.TryAddSingleton<IClaudePathSource, NoClaudePathSource>();
        services.AddSingleton(sp =>
        {
            var path = sp.GetRequiredService<IClaudePathSource>();
            return new ClaudeExecutableLocator(() => path.Directories());
        });
        services.AddSingleton<IClaudeProcessStarter>(sp => new SystemClaudeProcessStarter(sp.GetRequiredService<IClaudePathSource>()));
        services.AddSingleton(sp => new ClaudeCheckService(
            sp.GetRequiredService<SettingsStore>(),
            sp.GetRequiredService<ClaudeProfileLocator>(),
            sp.GetRequiredService<ClaudeExecutableLocator>(),
            sp.GetRequiredService<IClaudeProcessStarter>(),
            sp.GetRequiredService<ClaudeCallRepository>(),
            Path.Combine(paths.Work, "claude-check"),
            sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IClaudeCheck>(sp => sp.GetRequiredService<ClaudeCheckService>());
        services.AddSingleton(sp => new OnboardingService(
            sp.GetRequiredService<SettingsStore>(),
            sp.GetRequiredService<InterestRepository>(),
            sp.GetRequiredService<ChannelRepository>(),
            sp.GetRequiredService<SourceRepository>(),
            sp.GetRequiredService<ProjectRepository>(),
            sp.GetRequiredService<ISecretStore>(),
            sp.GetRequiredService<ClaudeCheckService>().Resolve));
        services.AddSingleton<INetworkStatus, SystemNetworkStatus>();
        services.AddPipeline(paths);
        services.AddSingleton<RunCheckpointStore>();
        services.AddSingleton<RunLock>();
        services.AddSingleton<ProgressReporter>();
        services.AddSingleton<RunOrchestrator>();
        services.AddSingleton<RunLauncher>();
        services.AddSingleton<RunDetails>();
        services.AddSingleton<SourceRepository>();
        services.AddSingleton<FindingRepository>();
        services.AddSingleton<SourceBlockRepository>();
        services.AddSingleton(sp => new SourceBlockCatalog(sp.GetRequiredService<SourceBlockRepository>(), sp.GetRequiredService<SourceRepository>()));
        services.AddSingleton<SourceCatalog>();
        services.TryAddSingleton<ISourceSuggestionFilter>(sp => new BlockedSourceSuggestions(sp.GetRequiredService<SourceBlockRepository>()));
        services.AddSingleton(sp => new SourceSuggestions(
            sp.GetRequiredService<SourceRepository>(),
            sp.GetRequiredService<InterestRepository>(),
            sp.GetRequiredService<ChannelRepository>(),
            sp.GetRequiredService<ISourceSuggestionFilter>()));
        services.AddSingleton<EpisodeArchive>();
        services.AddSingleton(_ => new ScheduleCalculator(TimeProvider.System));
        services.AddSingleton<TipRepository>();
        services.AddSingleton(sp => new TipService(sp.GetRequiredService<TipRepository>(), sp.GetRequiredService<FindingRepository>()));
        services.AddSingleton<IBridgeHandler, TipsListHandler>();
        services.AddSingleton<IBridgeHandler, TipsAddHandler>();
        services.AddSingleton<IBridgeHandler, TipsDeleteHandler>();
        services.AddSingleton<UsageLedgerRepository>();
        services.AddSingleton<InterestCatalog>();
        services.AddSingleton(sp => CreateStatusService(sp));
        services.AddSingleton(sp =>
        {
            var settings = sp.GetRequiredService<SettingsStore>();
            return new LimitPolicy(() => settings.Load().Limits);
        });
        services.AddSingleton<UsageLedger>();
        services.AddSingleton<UsageWarningNotifier>();
        services.AddSingleton<UsageMonthReader>();
        services.AddSingleton<BridgeDispatcher>();
        services.AddSingleton<IBridgeHandler, AppVersionHandler>();
        services.AddSingleton<IBridgeHandler, StatusGetHandler>();
        services.AddSingleton<IBridgeHandler, RunStartHandler>();
        services.AddSingleton<IBridgeHandler, RunRetryHandler>();
        services.AddSingleton<IBridgeHandler, RunsGetHandler>();
        services.AddSingleton<IBridgeHandler, EpisodesListHandler>();
        services.AddSingleton<IBridgeHandler, EpisodesGetHandler>();
        services.AddSingleton<IBridgeHandler, EpisodesDeleteHandler>();
        services.AddSingleton<IBridgeHandler, EpisodesOpenFolderHandler>();
        services.AddSingleton<CandidateRepository>();
        services.AddSingleton<InterestWeighting>();
        services.AddSingleton<IBridgeHandler, RatingsSetHandler>();
        services.AddSingleton<SettingsEditor>();
        services.AddSingleton<SecretsEditor>();
        services.AddSingleton<PronunciationRepository>();
        services.AddSingleton<PronunciationEditor>();
        services.AddSingleton<SpeechSynthesizerFactory>();
        services.AddSingleton<ISpeechVoices>(sp => sp.GetRequiredService<SpeechSynthesizerFactory>());
        services.AddSingleton(sp => new SpeechPreview(
            sp.GetRequiredService<SettingsStore>(),
            sp.GetRequiredService<PronunciationRepository>(),
            sp.GetRequiredService<SpeechSynthesizerFactory>().Create,
            paths.Media,
            sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IBridgeHandler, SettingsGetHandler>();
        services.AddSingleton<IBridgeHandler, SettingsSaveHandler>();
        services.AddSingleton<IBridgeHandler, SecretsStatusHandler>();
        services.AddSingleton<IBridgeHandler, SecretsSetHandler>();
        services.AddSingleton<IBridgeHandler, SecretsClearHandler>();
        services.AddSingleton<IBridgeHandler, PronunciationsListHandler>();
        services.AddSingleton<IBridgeHandler, PronunciationsAddHandler>();
        services.AddSingleton<IBridgeHandler, PronunciationsUpdateHandler>();
        services.AddSingleton<IBridgeHandler, PronunciationsDeleteHandler>();
        services.AddSingleton<IBridgeHandler, SpeechPreviewHandler>();
        services.AddSingleton<IBridgeHandler, UsageMonthHandler>();
        services.AddSingleton<IBridgeHandler, SourcesListHandler>();
        services.AddSingleton<IBridgeHandler, SourcesAddHandler>();
        services.AddSingleton<IBridgeHandler, SourcesAddManyHandler>();
        services.AddSingleton<IBridgeHandler, SourcesSuggestionsHandler>();
        services.AddSingleton<IBridgeHandler, SourcesAddPrivateFeedHandler>();
        services.AddSingleton<IBridgeHandler, SourcesReplacePrivateFeedHandler>();
        services.AddSingleton<IBridgeHandler, SourcesSuggestWithClaudeHandler>();
        services.AddSingleton<IBridgeHandler, SourcesUpdateHandler>();
        services.AddSingleton<IBridgeHandler, SourcesToggleHandler>();
        services.AddSingleton<IBridgeHandler, SourcesDeleteHandler>();
        services.AddSingleton<IBridgeHandler, BlocksListHandler>();
        services.AddSingleton<IBridgeHandler, BlocksAddHandler>();
        services.AddSingleton<IBridgeHandler, BlocksAddForSourceHandler>();
        services.AddSingleton<IBridgeHandler, BlocksRemoveHandler>();
        services.AddSingleton<ProjectRepository>();
        // Ohne registrierte IBriefRefreshQueue meldet „Jetzt aktualisieren“ UNAVAILABLE.
        services.AddSingleton(sp => new ProjectCatalog(sp.GetRequiredService<ProjectRepository>(), sp.GetService<IBriefRefreshQueue>()));
        services.AddSingleton<IBridgeHandler, ProjectsListHandler>();
        services.AddSingleton<IBridgeHandler, ProjectsPickFolderHandler>();
        services.AddSingleton<IBridgeHandler, ProjectsAddHandler>();
        services.AddSingleton<IBridgeHandler, ProjectsRemoveHandler>();
        services.AddSingleton<IBridgeHandler, ProjectsRefreshBriefHandler>();
        services.AddSingleton<IBridgeHandler, ProjectsSaveNotesHandler>();
        services.AddSingleton<IBridgeHandler, InterestsListHandler>();
        services.AddSingleton<IBridgeHandler, InterestsAddHandler>();
        services.AddSingleton<IBridgeHandler, InterestsUpdateHandler>();
        services.AddSingleton<IBridgeHandler, InterestsDeleteHandler>();
        services.AddSingleton<IBridgeHandler, InterestsToggleHandler>();
        services.AddSingleton<IBridgeHandler, ChannelsListHandler>();
        services.AddSingleton<IBridgeHandler, ChannelsAddHandler>();
        services.AddSingleton<IBridgeHandler, ChannelsUpdateHandler>();
        services.AddSingleton<IBridgeHandler, ChannelsSetPriorityHandler>();
        services.AddSingleton<IBridgeHandler, ChannelsSetActiveHandler>();
        services.AddSingleton<IBridgeHandler, ChannelsSetSourcesHandler>();
        services.AddSingleton<IBridgeHandler, ChannelsDeleteHandler>();
        services.AddSingleton<IBridgeHandler, SourcesSetChannelsHandler>();
        services.AddSingleton<IBridgeHandler, SourcesCoverageHandler>();
        services.AddSingleton<IBridgeHandler, OverviewGetHandler>();
        services.AddSingleton<IBridgeHandler, OverviewStartHandler>();
        services.AddSingleton<IBridgeHandler, OverviewRateHandler>();
        services.AddSingleton<IBridgeHandler, OverviewTipHandler>();
        services.AddSingleton<IBridgeHandler, OnboardingStateHandler>();
        services.AddSingleton<IBridgeHandler, OnboardingCompleteHandler>();
        services.AddSingleton<IBridgeHandler, ClaudeProfilesHandler>();
        services.AddSingleton<IBridgeHandler, ClaudeCheckHandler>();
        services.AddSingleton<IBridgeHandler, SpeechVoicesHandler>();
        services.AddSingleton(sp => new ElevenLabsVoiceCatalog(
            sp.GetRequiredService<HttpClient>(), () => sp.GetRequiredService<ISecretStore>().Get(SecretsEditor.ElevenLabsService)));
        services.AddSingleton<IBridgeHandler, SpeechElevenVoicesHandler>();
        services.AddSingleton<IBridgeHandler, OutputFolderPickHandler>();
        services.AddSingleton<ITelegramApi>(sp => new TelegramBotApi(
            sp.GetRequiredService<HttpClient>(), () => sp.GetRequiredService<ISecretStore>().Get(SecretsEditor.TelegramService)));
        services.AddSingleton(sp => new TelegramService(
            sp.GetRequiredService<SettingsStore>(),
            sp.GetRequiredService<ISecretStore>(),
            sp.GetRequiredService<ITelegramApi>(),
            sp.GetRequiredService<EpisodeArchive>(),
            sp.GetRequiredService<EpisodeRepository>(),
            paths.Media,
            sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<IBridgeHandler, TelegramStatusHandler>();
        services.AddSingleton<IBridgeHandler, TelegramConnectHandler>();
        services.AddSingleton<IBridgeHandler, TelegramDisconnectHandler>();
        services.AddSingleton<IBridgeHandler, TelegramTestHandler>();
        services.AddSingleton<IBridgeHandler, TelegramProfileHandler>();
        services.AddSingleton<IBridgeHandler, TelegramSendEpisodeHandler>();
        services.AddSingleton(sp => new UpdateCoordinator(
            sp.GetRequiredService<IUpdateClient>(),
            AppVersion.Current,
            sp.GetRequiredService<TimeProvider>(),
            sp.GetRequiredService<ILogger<UpdateCoordinator>>()));
        services.AddSingleton<IBridgeHandler, UpdateGetHandler>();
        services.AddSingleton<IBridgeHandler, UpdateCheckHandler>();
        services.AddSingleton<IBridgeHandler, UpdateInstallHandler>();
        services.AddSingleton<RunEventForwarder>();
        services.AddSingleton<UsageEventForwarder>();
        return services;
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
            services.GetRequiredService<TipRepository>(),
            services.GetRequiredService<ChannelRepository>(),
            services.GetRequiredService<OverviewReader>().Status);
    }

    private static Database OpenDatabase(AppPaths paths, SettingsStore settings)
    {
        var database = new Database(paths.Database);
        database.Initialize();
        new DatabaseSeeder(database).Apply();
        try
        {
            new ChannelPriorityImport(database, settings).Apply();
        }
        catch (InvalidDataException)
        {
            // Unlesbare Einstellungen meldet die Oberfläche; die Wichtigkeit wird beim nächsten Start übernommen.
        }

        return database;
    }
}
