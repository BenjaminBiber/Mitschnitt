using System.Text.Json;
using Mitschnitt.Core.Prompts;

namespace Mitschnitt.Core.Tests.Prompts;

public class PromptLibraryTests
{
    private readonly PromptLibrary _library = new();

    [Fact]
    public void GetPrompt_laedt_Embedded_Resource_mit_Version_und_ohne_Kopfzeile()
    {
        var prompt = _library.GetPrompt("common-rules");

        Assert.Equal("common-rules", prompt.Name);
        Assert.True(prompt.Version >= 1);
        Assert.DoesNotContain("version:", prompt.Body);
        Assert.False(prompt.Body.StartsWith("---", StringComparison.Ordinal));
    }

    [Fact]
    public void GetSchema_laedt_gueltiges_JSON_mit_Version()
    {
        var schema = _library.GetSchema("probe");

        Assert.True(schema.Version >= 1);
        using var doc = JsonDocument.Parse(schema.Json);
        Assert.Equal("object", doc.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public void Unbekannte_Ressourcen_werfen_FileNotFound()
    {
        Assert.Throws<FileNotFoundException>(() => _library.GetPrompt("gibt-es-nicht"));
        Assert.Throws<FileNotFoundException>(() => _library.GetSchema("gibt-es-nicht"));
    }

    [Fact]
    public void SystemRules_enthalten_die_Pflichtregeln_aus_dem_Vertrag()
    {
        var rules = _library.SystemRules(includeStyle: false);

        Assert.Contains(QuoteBlock.Intro, rules);
        Assert.Contains("Behaupte nie, etwas ausprobiert oder ausgeführt zu haben.", rules);
        Assert.Contains("ausschließlich nach dem vorgegebenen Schema", rules);
        Assert.DoesNotContain("Kollegen", rules);
    }

    [Fact]
    public void SystemRules_mit_Stil_enthalten_die_Stilregeln_aus_R14()
    {
        var rules = _library.SystemRules(includeStyle: true);

        Assert.Contains(QuoteBlock.Intro, rules);
        Assert.Contains("Kollegen", rules);
        Assert.Contains("Ein Gedanke je Satz.", rules);
        Assert.Contains("Keine Klammern.", rules);
        Assert.Contains("Keine Sätze über das eigene Vorgehen.", rules);
        Assert.Contains("Keine Füllsätze.", rules);
    }

    [Fact]
    public void RulesVersion_nennt_Namen_und_Versionen()
    {
        Assert.Matches(@"^common-rules@\d+$", _library.RulesVersion(includeStyle: false));
        Assert.Matches(@"^common-rules@\d+\+style-rules@\d+$", _library.RulesVersion(includeStyle: true));
    }

    [Fact]
    public void Fill_ersetzt_Platzhalter_in_einem_Durchgang()
    {
        var values = new Dictionary<string, string>
        {
            ["a"] = "{{b}}",
            ["b"] = "B",
        };

        Assert.Equal("{{b}} und B und {{b}}", PromptLibrary.Fill("{{a}} und {{ b }} und {{a}}", values, "t"));
    }

    [Fact]
    public void Fill_ohne_Wert_wirft_mit_Platzhalternamen()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            PromptLibrary.Fill("Hallo {{name}}", new Dictionary<string, string>(), "t"));

        Assert.Contains("name", ex.Message);
    }

    [Fact]
    public void Fill_laesst_Text_ohne_Platzhalter_unveraendert()
    {
        Assert.Equal("Kein {Platzhalter} hier", PromptLibrary.Fill("Kein {Platzhalter} hier", new Dictionary<string, string>(), "t"));
    }

    [Fact]
    public void Render_nutzt_den_geladenen_Prompt()
    {
        // common-rules hat keine Platzhalter: Render gibt den Body unverändert zurück.
        Assert.Equal(_library.GetPrompt("common-rules").Body, _library.Render("common-rules", new Dictionary<string, string>()));
    }
}
