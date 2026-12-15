using System.IO;
using System.Net.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Hosting;
using Mitschnitt.Core.Overview;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Projects;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Telegram;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Host.Hosting;

/// <summary>
/// Verdrahtet den Lauf (contracts/pipeline-schritte.md): alle Schritte von <c>PRECHECK</c> bis <c>FINALIZE</c>, Quellen,
/// den Claude-Aufrufer aus den Einstellungen und die Hintergrunddienste für Fortsetzung, Zeitplan und Projekt-Steckbriefe.
/// </summary>
public static class PipelineServices
{
    private static readonly TimeSpan _httpTimeout = TimeSpan.FromSeconds(60);

    /// <summary>Registriert Lauf, Quellen und Hintergrunddienste; Repositories und Einstellungen kommen aus dem Host.</summary>
    public static IServiceCollection AddPipeline(this IServiceCollection services, AppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        services.AddSingleton(_ => SourceHttp.Create(_httpTimeout, $"Mitschnitt/{AppVersion.Current}"));
        services.AddSingleton(_ => new PromptLibrary());
        services.AddSingleton<ClaudeCallGate>();
        services.AddSingleton<IClaudeRunner>(sp => new SettingsClaudeRunner(
            sp.GetRequiredService<SettingsStore>(),
            sp.GetRequiredService<ClaudeCheckService>().Resolve,
            sp.GetRequiredService<ClaudeExecutableLocator>(),
            sp.GetRequiredService<IClaudeProcessStarter>(),
            sp.GetRequiredService<ClaudeCallRepository>(),
            sp.GetRequiredService<TimeProvider>()));

        AddSources(services);
        AddSteps(services, paths);
        AddBackgroundServices(services, paths);
        return services;
    }

    private static void AddSources(IServiceCollection services)
    {
        services.AddSingleton<ISource>(sp => new HackerNewsSource(Http(sp), Time(sp)));
        services.AddSingleton<ISource>(sp => new GitHubSource(
            Http(sp),
            Time(sp),
            _ => Task.FromResult(sp.GetRequiredService<ISecretStore>().Get(SecretsEditor.GitHubService))));
        services.AddSingleton<ISource>(sp => new YouTubeFeedSource(Http(sp), Time(sp)));
        services.AddSingleton<ISource>(sp => new FeedSource(Http(sp), Time(sp), sp.GetRequiredService<ISecretStore>().Get));
        services.AddSingleton<ISourceProbe>(sp => new SourceProbe(Http(sp)));
        services.AddSingleton<ISource>(sp => new PageWatchSource(Http(sp), Time(sp)));
        services.AddSingleton(sp => new RedditApiSource(Http(sp), sp.GetRequiredService<ISecretStore>(), Time(sp)));
        services.AddSingleton<IPreviewImageResolver>(sp => new PreviewImageResolver(Http(sp)));
        services.AddSingleton(sp => new CharacterBudget(sp.GetRequiredService<UsageLedgerRepository>(), Time(sp)));
    }

    private static void AddSteps(IServiceCollection services, AppPaths paths)
    {
        services.AddSingleton<IRunStep, PrecheckStep>();
        services.AddSingleton<IRunStep>(sp => new CollectDirectStep(
            sp.GetRequiredService<SourceRepository>(),
            sp.GetRequiredService<FindingRepository>(),
            sp.GetServices<ISource>(),
            sp.GetRequiredService<RedditApiSource>(),
            Time(sp),
            sp.GetRequiredService<SourceBlockRepository>(),
            sp.GetRequiredService<ChannelScopeFactory>()));
        services.AddSingleton<IRunStep>(sp => new CollectWebStep(
            Settings(sp),
            sp.GetRequiredService<SourceRepository>(),
            sp.GetRequiredService<FindingRepository>(),
            Claude(sp),
            Prompts(sp),
            Work(paths, "collect-web"),
            sp.GetRequiredService<RedditApiSource>(),
            Time(sp),
            sp.GetRequiredService<SourceBlockRepository>(),
            sp.GetRequiredService<ChannelScopeFactory>(),
            sp.GetRequiredService<ChannelRepository>(),
            sp.GetRequiredService<InterestRepository>()));
        services.AddSingleton<IRunStep>(sp => new CollectXApiStep(
            Settings(sp),
            sp.GetRequiredService<SourceRepository>(),
            sp.GetRequiredService<FindingRepository>(),
            Http(sp),
            sp.GetRequiredService<ISecretStore>(),
            sp.GetRequiredService<UsageLedger>(),
            Time(sp),
            sp.GetRequiredService<SourceBlockRepository>(),
            sp.GetRequiredService<ChannelScopeFactory>()));
        services.AddSingleton<IRunStep>(sp => new MergeStep(
            sp.GetRequiredService<SourceRepository>(),
            sp.GetRequiredService<FindingRepository>(),
            sp.GetRequiredService<CandidateRepository>(),
            sp.GetRequiredService<TipRepository>(),
            sp.GetRequiredService<ChannelScopeFactory>(),
            Time(sp),
            sp.GetRequiredService<SourceBlockRepository>()));
        services.AddSingleton<IRunStep>(sp => new PrefilterStep(
            Settings(sp),
            sp.GetRequiredService<ChannelScopeFactory>(),
            sp.GetRequiredService<CandidateRepository>(),
            sp.GetRequiredService<FindingRepository>(),
            sp.GetRequiredService<ChannelItemRepository>(),
            sp.GetRequiredService<InterestRepository>(),
            sp.GetRequiredService<RatingRepository>(),
            sp.GetRequiredService<EpisodeTopicRepository>(),
            Claude(sp),
            Prompts(sp),
            Work(paths, "prefilter"),
            Time(sp)));
        services.AddSingleton<IRunStep>(sp => new SelectStep(
            Settings(sp),
            sp.GetRequiredService<CandidateRepository>(),
            sp.GetRequiredService<FindingRepository>(),
            sp.GetRequiredService<ChannelRanking>(),
            sp.GetRequiredService<ChannelScopeFactory>(),
            sp.GetRequiredService<EpisodeRepository>(),
            sp.GetRequiredService<EpisodeTopicRepository>(),
            sp.GetRequiredService<CharacterBudget>(),
            Time(sp)));
        services.AddSingleton<IRunStep>(sp => new AnalyzeStep(
            Settings(sp),
            sp.GetRequiredService<CandidateRepository>(),
            sp.GetRequiredService<FindingRepository>(),
            sp.GetRequiredService<EpisodeTopicRepository>(),
            sp.GetRequiredService<TipRepository>(),
            Claude(sp),
            Prompts(sp),
            sp.GetRequiredService<IPreviewImageResolver>(),
            Work(paths, "analyze"),
            profiles: sp.GetRequiredService<ChannelProfile>(),
            blocks: sp.GetRequiredService<SourceBlockRepository>()));
        services.AddSingleton<IRunStep>(sp => new SuggestStep(
            Settings(sp),
            sp.GetRequiredService<ProjectRepository>(),
            sp.GetRequiredService<EpisodeTopicRepository>(),
            Claude(sp),
            Prompts(sp),
            Work(paths, "suggest")));
        services.AddSingleton<IRunStep>(sp => new ScriptStep(
            Settings(sp),
            sp.GetRequiredService<EpisodeRepository>(),
            sp.GetRequiredService<EpisodeTopicRepository>(),
            Claude(sp),
            Prompts(sp),
            Work(paths, "script"),
            profiles: sp.GetRequiredService<ChannelProfile>()));
        services.AddSingleton<IRunStep>(sp => new SpeechStep(
            Settings(sp),
            sp.GetRequiredService<EpisodeRepository>(),
            sp.GetRequiredService<PronunciationRepository>(),
            sp.GetRequiredService<ISpeechVoices>(),
            sp.GetRequiredService<UsageLedgerRepository>(),
            paths.Media,
            paths.Work,
            Time(sp)));
        services.AddSingleton<IRunStep>(sp => new FinalizeStep(
            Settings(sp),
            sp.GetRequiredService<EpisodeRepository>(),
            sp.GetRequiredService<EpisodeTopicRepository>(),
            sp.GetRequiredService<CandidateRepository>(),
            sp.GetRequiredService<FindingRepository>(),
            sp.GetRequiredService<TipRepository>(),
            sp.GetRequiredService<INotifier>(),
            paths.Media,
            Time(sp),
            [sp.GetRequiredService<TelegramService>()]));
    }

    private static void AddBackgroundServices(IServiceCollection services, AppPaths paths)
    {
        // Je Dienst eine Instanz: als Singleton für die App, dieselbe als Hintergrunddienst für den Host.
        services.AddSingleton<PipelineHostedService>();
        services.AddHostedService(sp => sp.GetRequiredService<PipelineHostedService>());
        services.AddSingleton<SchedulerHostedService>();
        services.AddHostedService(sp => sp.GetRequiredService<SchedulerHostedService>());

        services.AddSingleton(sp => new BriefService(
            sp.GetRequiredService<ProjectRepository>(),
            Claude(sp),
            Prompts(sp),
            new ProjectSnapshotBuilder(),
            paths.Work,
            () => Settings(sp).Load().Models.Brief,
            Time(sp),
            sp.GetRequiredService<ILogger<BriefService>>()));
        services.AddSingleton(sp => new SourceSuggestionService(
            Claude(sp),
            Prompts(sp),
            sp.GetRequiredService<SourceRepository>(),
            sp.GetRequiredService<InterestRepository>(),
            sp.GetRequiredService<ChannelRepository>(),
            sp.GetRequiredService<ISourceProbe>(),
            paths.Work,
            () => Settings(sp).Load().Models.WebSearch,
            sp.GetRequiredService<ISourceSuggestionFilter>(),
            gate: sp.GetRequiredService<ClaudeCallGate>()));
        services.AddSingleton<BriefRefreshHostedService>();
        services.AddSingleton<IBriefRefreshQueue>(sp => sp.GetRequiredService<BriefRefreshHostedService>());
        services.AddHostedService(sp => sp.GetRequiredService<BriefRefreshHostedService>());
    }

    private static string Work(AppPaths paths, string step) => Path.Combine(paths.Work, step);

    private static HttpClient Http(IServiceProvider services) => services.GetRequiredService<HttpClient>();

    private static TimeProvider Time(IServiceProvider services) => services.GetRequiredService<TimeProvider>();

    private static SettingsStore Settings(IServiceProvider services) => services.GetRequiredService<SettingsStore>();

    private static IClaudeRunner Claude(IServiceProvider services) => services.GetRequiredService<IClaudeRunner>();

    private static PromptLibrary Prompts(IServiceProvider services) => services.GetRequiredService<PromptLibrary>();
}
