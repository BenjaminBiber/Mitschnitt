using Microsoft.Extensions.DependencyInjection;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Hosting;
using Mitschnitt.Core.Updates;
using Mitschnitt.Desktop.Composition;
using Mitschnitt.Host.Abstractions;
using Mitschnitt.Host.Composition;
using Mitschnitt.Host.Content;
using Mitschnitt.Platform.Common;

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

    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    public void Autostart_nur_in_der_echten_Installation(bool isDebugBuild, bool customDataFolder, bool expected)
    {
        Assert.Equal(expected, DesktopServices.ManagesLoginItem(isDebugBuild, customDataFolder));
    }

    [Fact]
    public async Task Eigener_Datenordner_fasst_den_Run_Schluessel_nicht_an()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Run-Schlüssel gibt es nur unter Windows.");
        var paths = new AppPaths(_root);
        paths.EnsureCreated();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMitschnittHost(paths, CommandLineOptions.Parse([]));
        services.AddMitschnittDesktop(paths, customDataFolder: true);
        services.AddSingleton<IUpdateClient, NoUpdates>();

        await using var provider = services.BuildServiceProvider();

        Assert.IsType<NoLoginItem>(provider.GetRequiredService<ILoginItem>());
        Assert.Null(provider.GetService<IRunKeyStore>());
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
