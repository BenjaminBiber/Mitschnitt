using Mitschnitt.Core.Claude;

namespace Mitschnitt.Core.Tests.Claude;

public sealed class ClaudeResultParserTests
{
    [Fact]
    public void Schema_ok_liefert_strukturiertes_Ergebnis_und_Verbrauch()
    {
        var result = ClaudeResultParser.TryParse(ClaudeFixtures.Load("schema-ok.json"))!;

        Assert.False(result.IsError);
        Assert.Equal("""{"stadt":"Berlin"}""", result.StructuredJson);
        Assert.Equal("completed", result.TerminalReason);
        Assert.Null(result.ApiErrorStatus);
        Assert.Empty(result.PermissionDenials);
        Assert.Equal(new ClaudeUsage
        {
            InputTokens = 2, OutputTokens = 56, CacheRead = 2858, CacheCreation = 379, WebSearches = 0, WebFetches = 0,
            ReportedCostUsd = 0.00013258, DurationMs = 665, NumTurns = 2,
        }, result.Usage);
    }

    [Fact]
    public void Websuchen_werden_aus_modelUsage_summiert()
    {
        var result = ClaudeResultParser.TryParse(ClaudeFixtures.Load("websearch-ok.json"))!;

        Assert.Equal(1, result.Usage.WebSearches);
        Assert.Equal(0.032509, result.Usage.ReportedCostUsd);
        Assert.Equal(7, result.Usage.NumTurns);
        Assert.Equal("""{"posts":[]}""", result.StructuredJson);
    }

    [Fact]
    public void Anmeldefehler_wird_gelesen()
    {
        var result = ClaudeResultParser.TryParse(ClaudeFixtures.Load("auth-error.json"))!;

        Assert.True(result.IsError);
        Assert.Equal("Not logged in · Please run /login", result.Result);
        Assert.Equal("api_error", result.TerminalReason);
        Assert.Null(result.StructuredJson);
    }

    [Fact]
    public void Abschirmung_meldet_nur_StructuredOutput()
    {
        var result = ClaudeResultParser.TryParse(ClaudeFixtures.Load("shield-bash-denied.json"))!;

        Assert.Equal("""{"ausgefuehrt":false,"tools":["StructuredOutput"]}""", result.StructuredJson);
    }

    [Theory]
    [InlineData("{\"a\":1}")]
    [InlineData("```json\n{\"a\":1}\n```")]
    [InlineData("  {\"a\":1}  ")]
    public void Rueckfall_liest_result_als_JSON(string text)
    {
        var result = ClaudeResultParser.TryParse(ClaudeFixtures.Response(false, text))!;

        Assert.Equal("""{"a":1}""", result.StructuredJson);
    }

    [Fact]
    public void Result_ohne_JSON_ergibt_kein_strukturiertes_Ergebnis()
    {
        Assert.Null(ClaudeResultParser.TryParse(ClaudeFixtures.Response(false, "Berlin"))!.StructuredJson);
    }

    [Fact]
    public void Hinweiszeile_vor_dem_Objekt_wird_uebersprungen()
    {
        var stdout = "Warnung: neue Version verfügbar\n" + ClaudeFixtures.Response(true, "x", 429);

        Assert.Equal(429, ClaudeResultParser.TryParse(stdout)!.ApiErrorStatus);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("kein json")]
    [InlineData("[1,2]")]
    public void Unlesbare_Ausgabe_ergibt_null(string? stdout)
    {
        Assert.Null(ClaudeResultParser.TryParse(stdout));
    }
}
