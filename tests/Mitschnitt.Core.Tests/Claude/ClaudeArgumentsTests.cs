using Mitschnitt.Core.Claude;

namespace Mitschnitt.Core.Tests.Claude;

public class ClaudeArgumentsTests
{
    [Fact]
    public void Build_enthaelt_alle_festen_Argumente()
    {
        var args = ClaudeArguments.Build("haiku", ClaudeTools.None, "{}");

        foreach (var flag in new[] { "-p", "--safe-mode", "--restricted", "--strict-mcp-config", "--no-session-persistence" })
        {
            Assert.Contains(flag, args);
        }

        AssertPair(args, "--permission-mode", "dontAsk");
        AssertPair(args, "--permission-prompts", "none");
        AssertPair(args, "--output-format", "json");
        AssertPair(args, "--model", "haiku");
        AssertPair(args, "--json-schema", "{}");
    }

    [Fact]
    public void Ohne_Tools_leere_Liste_und_kein_allowedTools()
    {
        var args = ClaudeArguments.Build("haiku", ClaudeTools.None, "{}");

        AssertPair(args, "--tools", "");
        Assert.DoesNotContain("--allowedTools", args);
    }

    [Theory]
    [InlineData(ClaudeTools.Web, "WebSearch,WebFetch")]
    [InlineData(ClaudeTools.ReadOnlyFiles, "Read,Glob,Grep")]
    public void Tools_werden_auch_als_allowedTools_gesetzt(ClaudeTools tools, string expected)
    {
        var args = ClaudeArguments.Build("sonnet", tools, "{}");

        AssertPair(args, "--tools", expected);
        AssertPair(args, "--allowedTools", expected);
    }

    [Fact]
    public void Gesperrte_Domains_werden_bei_Web_zu_Abrufverboten_samt_Unterdomains()
    {
        var args = ClaudeArguments.Build("sonnet", ClaudeTools.Web, "{}", deniedDomains: ["beispiel.de", "Beispiel.de", "xn--bcher-kva.de"]);

        AssertPair(args, "--disallowedTools",
            "WebFetch(domain:beispiel.de),WebFetch(domain:*.beispiel.de),WebFetch(domain:xn--bcher-kva.de),WebFetch(domain:*.xn--bcher-kva.de)");
        AssertPair(args, "--allowedTools", "WebSearch,WebFetch");
        ClaudeArguments.Validate(args);
    }

    [Theory]
    [InlineData(ClaudeTools.None)]
    [InlineData(ClaudeTools.ReadOnlyFiles)]
    public void Ohne_Web_oder_ohne_Sperren_kein_disallowedTools(ClaudeTools tools)
    {
        Assert.DoesNotContain("--disallowedTools", ClaudeArguments.Build("sonnet", tools, "{}", deniedDomains: ["beispiel.de"]));
        Assert.DoesNotContain("--disallowedTools", ClaudeArguments.Build("sonnet", ClaudeTools.Web, "{}", deniedDomains: []));
    }

    [Theory]
    [InlineData("beispiel.de),Bash(")]
    [InlineData("beispiel.de Bash")]
    [InlineData("*")]
    [InlineData("")]
    public void Ungueltige_Domains_werden_nicht_zu_Regeln(string domain)
    {
        Assert.Equal("", ClaudeArguments.DenyRules([domain]));
    }

    [Fact]
    public void Systemprompt_und_Effort_nur_wenn_angegeben()
    {
        var without = ClaudeArguments.Build("opus", ClaudeTools.None, "{}");
        Assert.DoesNotContain("--append-system-prompt", without);
        Assert.DoesNotContain("--effort", without);

        var with = ClaudeArguments.Build("opus", ClaudeTools.None, "{}", "Rolle", "high");
        AssertPair(with, "--append-system-prompt", "Rolle");
        AssertPair(with, "--effort", "high");
    }

    [Fact]
    public void Unbekannter_Effort_wirft()
    {
        Assert.Throws<ArgumentException>(() => ClaudeArguments.Build("opus", ClaudeTools.None, "{}", effort: "max"));
    }

    [Theory]
    [InlineData("--dangerously-skip-permissions")]
    [InlineData("--allow-dangerously-skip-permissions")]
    [InlineData("--add-dir")]
    [InlineData("--add-dir=C:\\Users")]
    [InlineData("--mcp-config")]
    [InlineData("--plugin-dir")]
    [InlineData("--settings")]
    public void Verbotene_Argumente_werfen(string forbidden)
    {
        var args = new List<string>(ClaudeArguments.Fixed) { forbidden };

        Assert.Throws<InvalidOperationException>(() => ClaudeArguments.Validate(args));
    }

    [Theory]
    [InlineData("--tools", "Bash")]
    [InlineData("--tools", "Read,PowerShell")]
    [InlineData("--allowedTools", "Write")]
    [InlineData("--allowedTools", "Edit(*.cs)")]
    [InlineData("--tools", "NotebookEdit")]
    public void Verbotene_Tools_werfen(string flag, string tools)
    {
        var args = new List<string>(ClaudeArguments.Fixed) { flag, tools };

        Assert.Throws<InvalidOperationException>(() => ClaudeArguments.Validate(args));
    }

    [Theory]
    [InlineData(ClaudeTools.None)]
    [InlineData(ClaudeTools.Web)]
    [InlineData(ClaudeTools.ReadOnlyFiles)]
    public void Gebaute_Argumente_bestehen_Pruefung(ClaudeTools tools)
    {
        ClaudeArguments.Validate(ClaudeArguments.Build("haiku", tools, "{}", "Rolle", "low"));
    }

    private static void AssertPair(IReadOnlyList<string> args, string flag, string value)
    {
        var index = args.ToList().IndexOf(flag);
        Assert.True(index >= 0, $"{flag} fehlt");
        Assert.Equal(value, args[index + 1]);
    }
}
