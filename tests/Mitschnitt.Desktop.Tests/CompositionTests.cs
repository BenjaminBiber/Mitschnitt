using Microsoft.Extensions.DependencyInjection;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Hosting;
using Mitschnitt.Core.Updates;
using Mitschnitt.Desktop.Composition;
using Mitschnitt.Host.Abstractions;
using Mitschnitt.Host.Composition;
using Mitschnitt.Host.Content;

namespace Mitschnitt.Desktop.Tests;

public sealed class CompositionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mitschnitt-desktop-tests", Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task Container_der_Huelle_ist_vollstaendig()
    {
        var paths = new AppPaths(_root);
        paths.EnsureCreated();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMitschnittHost(paths, CommandLineOptions.Parse([]));
        services.AddMitschnittDesktop(paths);

        // Velopack verlangt VelopackApp.Build().Run() vor dem ersten UpdateManager; das macht nur Program.Main.
        services.AddSingleton<IUpdateClient, NoUpdates>();

        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        Assert.NotNull(provider.GetRequiredService<ISecretStore>());
        Assert.NotNull(provider.GetRequiredService<IUiEvents>());
        Assert.NotNull(provider.GetRequiredService<IFolderPicker>());
        Assert.Equal("/media/", provider.GetRequiredService<IContentSource>().MediaBase);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
