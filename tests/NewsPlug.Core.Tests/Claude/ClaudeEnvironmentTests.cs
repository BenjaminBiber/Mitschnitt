using NewsPlug.Core.Claude;

namespace NewsPlug.Core.Tests.Claude;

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

    [Fact]
    public void Setzt_CLAUDE_CONFIG_DIR_fuer_mcacc_Profil()
    {
        var env = Environment();

        ClaudeEnvironment.Apply(env, new ClaudeProfile("privat", @"C:\Users\u\.mcacc\profiles\privat\claude"));

        Assert.Equal(@"C:\Users\u\.mcacc\profiles\privat\claude", env[ClaudeEnvironment.ConfigDirVariable]);
        Assert.False(env.ContainsKey("ANTHROPIC_API_KEY"));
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
