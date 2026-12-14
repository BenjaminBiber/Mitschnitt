using Mitschnitt.Core.Hosting;

namespace Mitschnitt.Core.Tests.Hosting;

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
        Assert.Equal(Path.Combine(root, "mitschnitt.db"), paths.Database);
        Assert.Equal(Path.Combine(root, "secrets.dat"), paths.Secrets);
    }

    [Fact]
    public void Standard_liegt_unter_AppData_Mitschnitt()
    {
        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Mitschnitt");

        Assert.Equal(expected, AppPaths.ForCurrentUser().Root);
    }

    [Fact]
    public void AdoptLegacy_verschiebt_Ordner_und_benennt_Datenbank_um()
    {
        var parent = Path.Combine(Path.GetTempPath(), "mitschnitt-adopt-" + Guid.NewGuid().ToString("N"));
        try
        {
            var legacy = Path.Combine(parent, "NewsPlug");
            Directory.CreateDirectory(Path.Combine(legacy, "media"));
            File.WriteAllText(Path.Combine(legacy, "newsplug.db"), "db");
            File.WriteAllText(Path.Combine(legacy, "newsplug.db-wal"), "wal");
            File.WriteAllText(Path.Combine(legacy, "settings.json"), "{}");
            var paths = new AppPaths(Path.Combine(parent, "Mitschnitt"));

            Assert.True(paths.AdoptLegacy(legacy));

            Assert.False(Directory.Exists(legacy));
            Assert.Equal("db", File.ReadAllText(paths.Database));
            Assert.Equal("wal", File.ReadAllText(paths.Database + "-wal"));
            Assert.True(File.Exists(paths.Settings));
            Assert.True(Directory.Exists(paths.Media));
            Assert.False(paths.AdoptLegacy(legacy));
        }
        finally
        {
            if (Directory.Exists(parent))
            {
                Directory.Delete(parent, true);
            }
        }
    }

    [Fact]
    public void AdoptLegacy_laesst_vorhandene_Daten_in_Ruhe()
    {
        var parent = Path.Combine(Path.GetTempPath(), "mitschnitt-adopt-" + Guid.NewGuid().ToString("N"));
        try
        {
            var legacy = Path.Combine(parent, "NewsPlug");
            Directory.CreateDirectory(legacy);
            File.WriteAllText(Path.Combine(legacy, "newsplug.db"), "alt");
            var paths = new AppPaths(Path.Combine(parent, "Mitschnitt"));
            paths.EnsureCreated();
            File.WriteAllText(paths.Database, "neu");

            Assert.False(paths.AdoptLegacy(legacy));

            Assert.Equal("neu", File.ReadAllText(paths.Database));
            Assert.True(Directory.Exists(legacy));
        }
        finally
        {
            if (Directory.Exists(parent))
            {
                Directory.Delete(parent, true);
            }
        }
    }

    [Fact]
    public void Prepare_uebernimmt_den_Vorgaenger_vor_dem_Anlegen_der_Ordner()
    {
        var parent = Path.Combine(Path.GetTempPath(), "mitschnitt-adopt-" + Guid.NewGuid().ToString("N"));
        try
        {
            var legacy = Path.Combine(parent, "NewsPlug");
            Directory.CreateDirectory(Path.Combine(legacy, "media", "episodes"));
            File.WriteAllText(Path.Combine(legacy, "newsplug.db"), "db");
            File.WriteAllText(Path.Combine(legacy, "media", "episodes", "1.mp3"), "mp3");
            var paths = new AppPaths(Path.Combine(parent, "Mitschnitt"));

            Assert.True(paths.Prepare(legacy));

            Assert.False(Directory.Exists(legacy));
            Assert.Equal("db", File.ReadAllText(paths.Database));
            Assert.Equal("mp3", File.ReadAllText(Path.Combine(paths.Media, "episodes", "1.mp3")));
            Assert.True(Directory.Exists(paths.Logs));
            Assert.True(Directory.Exists(paths.WebView));
        }
        finally
        {
            if (Directory.Exists(parent))
            {
                Directory.Delete(parent, true);
            }
        }
    }

    [Fact]
    public void Prepare_ohne_Vorgaenger_legt_nur_die_Ordner_an()
    {
        var root = Path.Combine(Path.GetTempPath(), "mitschnitt-paths-" + Guid.NewGuid().ToString("N"));
        try
        {
            var paths = new AppPaths(root);

            Assert.False(paths.Prepare(null));

            Assert.True(Directory.Exists(paths.Media));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [Fact]
    public void EnsureCreated_legt_die_Ordner_an()
    {
        var root = Path.Combine(Path.GetTempPath(), "mitschnitt-paths-" + Guid.NewGuid().ToString("N"));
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
