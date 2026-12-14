using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Speech;

public sealed class PronunciationLexiconTests
{
    private static readonly PronunciationLexicon Lexicon = new(
    [
        new Pronunciation { Term = "Claude", Spoken = "Klohd" },
        new Pronunciation { Term = "Claude Code", Spoken = "Klohd Kohd" },
        new Pronunciation { Term = "MCP", Spoken = "Em Zeh Peh" },
        new Pronunciation { Term = "GitHub", Spoken = "Gitt Habb", Enabled = false },
    ]);

    [Fact]
    public void Ersetzt_ganze_Woerter_laengster_Begriff_zuerst()
    {
        Assert.Equal("Klohd Kohd nutzt Em Zeh Peh, Klohd auch.", Lexicon.Apply("Claude Code nutzt MCP, Claude auch."));
    }

    [Fact]
    public void Beachtet_Gross_Kleinschreibung_und_Wortgrenzen()
    {
        Assert.Equal("claude, Claudette, MCPs", Lexicon.Apply("claude, Claudette, MCPs"));
    }

    [Fact]
    public void Angehaengte_Versionsnummer_gehoert_nicht_zum_Wort()
    {
        var lexicon = new PronunciationLexicon([new Pronunciation { Term = "Qwen", Spoken = "Kwenn" }]);

        Assert.Equal("Kwenn3-Coder schlägt Kwenn2.5, Kwenn auch.", lexicon.Apply("Qwen3-Coder schlägt Qwen2.5, Qwen auch."));
        Assert.Equal("Qwenlong, 3Qwen", lexicon.Apply("Qwenlong, 3Qwen"));
    }

    [Fact]
    public void Ausgeschaltete_Eintraege_greifen_nicht()
    {
        Assert.Equal("GitHub", Lexicon.Apply("GitHub"));
        Assert.Equal("Claude", PronunciationLexicon.Empty.Apply("Claude"));
    }
}
