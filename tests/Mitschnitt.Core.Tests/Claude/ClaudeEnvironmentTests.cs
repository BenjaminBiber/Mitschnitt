using Mitschnitt.Core.Claude;

namespace Mitschnitt.Core.Tests.Claude;

public class ClaudeEnvironmentTests
{
    [Fact]
    public void Entfernt_Schluessel_Variablen_und_behaelt_den_Rest()
    {
        var env = Environment();

        ClaudeEnvironment.Apply(env, ClaudeProfile.Standard);

        foreach (var name in ClaudeEnvironment.RemovedVariables)
        {
            Assert.False(env.ContainsKey(name), name);
        }

        Assert.False(env.ContainsKey("anthropic_api_key"));
        Assert.False(env.ContainsKey(ClaudeEnvironment.ConfigDirVariable));
        Assert.Equal(@"C:\bin", env["PATH"]);
    }

    [Theory]
    [InlineData("ANTHROPIC_CUSTOM_HEADERS")]
    [InlineData("ANTHROPIC_FOUNDRY_API_KEY")]
    [InlineData("anthropic_model")]
    [InlineData("CLAUDE_CODE_USE_MANTLE")]
    [InlineData("AWS_BEARER_TOKEN_BEDROCK")]
    public void Entfernt_alle_Anbieter_und_Schluessel_Variablen_nach_Praefix(string name)
    {
        var env = Environment();
        env[name] = "geheim";
        env["CLAUDE_CODE_MAX_OUTPUT_TOKENS"] = "1000";

        ClaudeEnvironment.Apply(env, ClaudeProfile.Standard);

        Assert.False(env.ContainsKey(name), name);
        Assert.Equal("1000", env["CLAUDE_CODE_MAX_OUTPUT_TOKENS"]);
    }

    [Fact]
    public void Setzt_CLAUDE_CONFIG_DIR_fuer_mcacc_Profil()
    {
        var env = Environment();

        ClaudeEnvironment.Apply(env, new ClaudeProfile("privat", @"C:\Users\u\.mcacc\profiles\privat\claude"));

        Assert.Equal(@"C:\Users\u\.mcacc\profiles\privat\claude", env[ClaudeEnvironment.ConfigDirVariable]);
        Assert.False(env.ContainsKey("ANTHROPIC_API_KEY"));
    }

    [Fact]
    public void PATH_wird_um_fehlende_Verzeichnisse_ergaenzt()
    {
        var env = new Dictionary<string, string?> { ["PATH"] = "/usr/bin:/bin" };

        ClaudeEnvironment.AppendPath(env, ["/opt/homebrew/bin", "/usr/bin", "", "/Users/b/.local/bin"], ':');

        Assert.Equal("/usr/bin:/bin:/opt/homebrew/bin:/Users/b/.local/bin", env["PATH"]);
    }

    [Fact]
    public void PATH_entsteht_wenn_er_fehlt_und_bleibt_ohne_Zusatz_gleich()
    {
        var empty = new Dictionary<string, string?>();
        ClaudeEnvironment.AppendPath(empty, ["/a"], ':');
        Assert.Equal("/a", empty["PATH"]);

        var windows = new Dictionary<string, string?> { ["Path"] = @"C:in" };
        ClaudeEnvironment.AppendPath(windows, [], ';');
        Assert.Equal(@"C:in", windows["Path"]);
        Assert.Single(windows);
    }

    private static Dictionary<string, string?> Environment()
    {
        var env = new Dictionary<string, string?>
        {
            ["PATH"] = @"C:\bin",
            ["anthropic_api_key"] = "x",
            [ClaudeEnvironment.ConfigDirVariable] = @"C:\alt",
        };
        foreach (var name in ClaudeEnvironment.RemovedVariables)
        {
            env[name] = "geheim";
        }

        return env;
    }
}
