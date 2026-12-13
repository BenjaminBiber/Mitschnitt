using Microsoft.Extensions.DependencyInjection;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Hosting;
using Mitschnitt.Core.Updates;
using Mitschnitt.Host.Abstractions;
using Mitschnitt.Host.Composition;
using Mitschnitt.Host.Speech;
using Mitschnitt.Host.Tests.Fakes;

namespace Mitschnitt.Host.Tests.Composition;

/// <summary>Dienst-Container wie in der Hülle, mit Attrappen für alle Plattformdienste und eigenem Datenordner.</summary>
public sealed class TestHost : IDisposable
{
    public TestHost()
    {
        Root = Path.Combine(Path.GetTempPath(), "mitschnitt-host-tests", Guid.NewGuid().ToString("N"));
        Paths = new AppPaths(Root);
        Paths.EnsureCreated();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMitschnittHost(Paths, CommandLineOptions.Parse([]));
        services.AddSingleton<ISecretStore>(Secrets);
        services.AddSingleton<INotifier>(Notifier);
        services.AddSingleton<IPowerEvents, QuietPowerEvents>();
        services.AddSingleton<IUpdateClient, NotInstalledUpdateClient>();
        services.AddSingleton<IUiEvents>(Events);
        services.AddSingleton<IFolderPicker>(Picker);
        services.AddSingleton<IFileRevealer>(Revealer);
        services.AddSingleton<ILoginItem>(LoginItem);
        services.AddSingleton<ISystemVoice, NoSystemVoice>();
        Services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    public string Root { get; }

    public AppPaths Paths { get; }

    public ServiceProvider Services { get; }

    public MemorySecretStore Secrets { get; } = new();

    public NullNotifier Notifier { get; } = new();

    public RecordingUiEvents Events { get; } = new();

    public FixedFolderPicker Picker { get; } = new("/tmp/gewaehlt");

    public RecordingFileRevealer Revealer { get; } = new();

    public RecordingLoginItem LoginItem { get; } = new();

    public void Dispose()
    {
        Services.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
