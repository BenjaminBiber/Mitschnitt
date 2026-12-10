using NewsPlug.Core.Hosting;

namespace NewsPlug.Core.Tests.Hosting;

public sealed class AppPathsTests
{
    [Fact]
    public void Pfade_liegen_unter_dem_Datenordner()
    {
        var root = Path.Combine(Path.GetTempPath(), "np-root");
        var paths = new AppPaths(root);

        Assert.Equal(root, paths.Root);
        Assert.Equal(Path.Combine(root, "logs"), paths.Logs);
        Assert.Equal(Path.Combine(root, "media"), paths.Media);
        Assert.Equal(Path.Combine(root, "work"), paths.Work);
        Assert.Equal(Path.Combine(root, "webview"), paths.WebView);
        Assert.Equal(Path.Combine(root, "settings.json"), paths.Settings);
        Assert.Equal(Path.Combine(root, "newsplug.db"), paths.Database);
        Assert.Equal(Path.Combine(root, "secrets.dat"), paths.Secrets);
    }

    [Fact]
    public void Standard_liegt_unter_AppData_NewsPlug()
    {
        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NewsPlug");

        Assert.Equal(expected, AppPaths.ForCurrentUser().Root);
    }

    [Fact]
    public void EnsureCreated_legt_die_Ordner_an()
    {
        var root = Path.Combine(Path.GetTempPath(), "newsplug-paths-" + Guid.NewGuid().ToString("N"));
        try
        {
            var paths = new AppPaths(root);

            paths.EnsureCreated();

            Assert.True(Directory.Exists(paths.Logs));
            Assert.True(Directory.Exists(paths.Media));
            Assert.True(Directory.Exists(paths.Work));
            Assert.True(Directory.Exists(paths.WebView));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }
}
