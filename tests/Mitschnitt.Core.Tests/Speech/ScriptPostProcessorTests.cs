using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Speech;

namespace Mitschnitt.Core.Tests.Speech;

public sealed class ScriptPostProcessorTests
{
    private static readonly DialogueTurn Closing = ScriptPostProcessor.ClosingSentence;
    private static readonly DialogueTurn Rest = new(DialogueSpeaker.A, "Ein Skill ist ein Ordner mit Anweisungen.");

    private static DialogueTurn Turn(DialogueSpeaker speaker, int length) => new(speaker, new string('x', length));

    [Fact]
    public void CountsCharsOfAllTurns()
    {
        Assert.Equal(7, ScriptPostProcessor.Chars([Turn(DialogueSpeaker.A, 3), Turn(DialogueSpeaker.B, 4)]));
        Assert.Equal(0, ScriptPostProcessor.Chars([]));
    }

    [Fact]
    public void TrimsAtSpeakerChangeAndAppendsClosing()
    {
        DialogueTurn[] turns = [Turn(DialogueSpeaker.A, 400), Turn(DialogueSpeaker.B, 400), Turn(DialogueSpeaker.A, 400)];
        Assert.Equal([turns[0], Closing], ScriptPostProcessor.Trim(turns, 900, Closing));
    }

    [Fact]
    public void KeepsDialogueWithinBudget()
    {
        DialogueTurn[] turns = [Turn(DialogueSpeaker.A, 400), Turn(DialogueSpeaker.B, 400)];
        Assert.Same(turns, ScriptPostProcessor.Trim(turns, 800, Closing));
    }

    [Fact]
    public void TrimKeepsBudgetIncludingClosing()
    {
        DialogueTurn[] turns = [Turn(DialogueSpeaker.A, 400), Turn(DialogueSpeaker.B, 400), Turn(DialogueSpeaker.A, 400)];
        Assert.True(ScriptPostProcessor.Chars(ScriptPostProcessor.Trim(turns, 820, Closing)) <= 820);
    }

    [Theory]
    [InlineData("Willkommen bei Mitschnitt, heute geht es um Agenten.")]
    [InlineData("Hallo zusammen!")]
    [InlineData("  guten Morgen!")]
    [InlineData("[excited] Hallo zusammen!")]
    public void DetectsGreeting(string text)
    {
        Assert.NotNull(ScriptPostProcessor.OpeningProblem([new DialogueTurn(DialogueSpeaker.B, text), Rest]));
        Assert.Contains("Begrüßung", ScriptPostProcessor.OpeningProblem([new DialogueTurn(DialogueSpeaker.B, text), Rest]), StringComparison.Ordinal);
    }

    [Fact]
    public void RequiresSpeakerBFirst()
    {
        Assert.Contains("Sprecher A", ScriptPostProcessor.OpeningProblem([new DialogueTurn(DialogueSpeaker.A, "Ein Ordner?"), Rest]), StringComparison.Ordinal);
    }

    [Fact]
    public void LimitsHookTo200Chars()
    {
        Assert.Contains("zu lang", ScriptPostProcessor.OpeningProblem([Turn(DialogueSpeaker.B, 250), Rest]), StringComparison.Ordinal);
    }

    [Fact]
    public void AcceptsShortHookAndIgnoresTagsInLength()
    {
        Assert.Null(ScriptPostProcessor.OpeningProblem([new DialogueTurn(DialogueSpeaker.B, "Ein Ordner mit einer Textdatei soll einem Agenten etwas beibringen?"), Rest]));
        Assert.Null(ScriptPostProcessor.OpeningProblem([new DialogueTurn(DialogueSpeaker.B, "[excited] " + new string('x', 190))]));
    }

    [Fact]
    public void ReportsEmptyDialogue()
    {
        Assert.NotNull(ScriptPostProcessor.OpeningProblem([]));
    }

    [Fact]
    public void StripsLeadingGreetings()
    {
        var greeting = new DialogueTurn(DialogueSpeaker.A, "Hallo und willkommen zu Mitschnitt.");
        var hook = new DialogueTurn(DialogueSpeaker.B, "Was kann ein Ordner, was ein Prompt nicht kann?");
        Assert.Equal([hook, Rest], ScriptPostProcessor.StripGreeting([greeting, hook, Rest]));
        DialogueTurn[] clean = [hook, Rest];
        Assert.Same(clean, ScriptPostProcessor.StripGreeting(clean));
        Assert.Equal([greeting], ScriptPostProcessor.StripGreeting([greeting, greeting]));
        Assert.Equal([Turn(DialogueSpeaker.B, 5)], ScriptPostProcessor.StripGreeting([new DialogueTurn(DialogueSpeaker.B, "[excited] Hallo!"), Turn(DialogueSpeaker.B, 5)]));
    }

    [Theory]
    [InlineData("[excited] Stell dir vor! [laughs] Oder? [sighs] Nein.", 2, "[excited] Stell dir vor! [laughs] Oder? Nein.")]
    [InlineData("[flüstert] Hallo [Musik setzt ein] Welt", 2, "Hallo Welt")]
    [InlineData("[EXCITED] Ja", 2, "[excited] Ja")]
    [InlineData("[excited] Ja", 0, "Ja")]
    [InlineData("Gute Frage. Und dann?", 2, "Gute Frage. Und dann?")]
    public void CleansTags(string text, int maxTags, string expected)
    {
        Assert.Equal(expected, ScriptPostProcessor.CleanTags(text, maxTags));
    }

    [Theory]
    [InlineData(SpeechStyle.Lively, 2)]
    [InlineData(SpeechStyle.Natural, 1)]
    [InlineData(SpeechStyle.Neutral, 0)]
    public void LimitsTagsBySpeechStyle(SpeechStyle style, int expected)
    {
        Assert.Equal(expected, ScriptPostProcessor.MaxTags(style));
        var draft = new ScriptDraft("T", "H", [new DialogueTurn(DialogueSpeaker.B, "[curious] a [skeptical] b [sighs] c")], []);
        var result = ScriptPostProcessor.Process(draft, style, 10_000, hasSuggestions: false);
        Assert.Equal(expected, result.Dialogue[0].Text.Count(c => c == '['));
    }

    [Fact]
    public void ProcessRemovesGreetingAndEndsWithClosingSentence()
    {
        var draft = new ScriptDraft("[excited] Titel", "", [
            new DialogueTurn(DialogueSpeaker.A, "Hallo und willkommen!"),
            new DialogueTurn(DialogueSpeaker.B, "Was ist neu?"),
            Rest,
            new DialogueTurn(DialogueSpeaker.B, "Die Links findest du in der App!"),
        ], []);

        var result = ScriptPostProcessor.Process(draft, SpeechStyle.Lively, 10_000, hasSuggestions: false);

        Assert.Equal("Titel", result.Title);
        Assert.Equal("Was ist neu?", result.Hook);
        Assert.Equal([new DialogueTurn(DialogueSpeaker.B, "Was ist neu?"), Rest, Closing], result.Dialogue);
    }

    [Fact]
    public void ProcessKeepsClosingBlockOnlyWithSuggestions()
    {
        var draft = new ScriptDraft("T", "H", [Turn(DialogueSpeaker.B, 10)], ["[amused] Für Projekt X passt der Ansatz."]);

        Assert.Empty(ScriptPostProcessor.Process(draft, SpeechStyle.Lively, 10_000, hasSuggestions: false).Closing);
        Assert.Equal(["Für Projekt X passt der Ansatz."], ScriptPostProcessor.Process(draft, SpeechStyle.Lively, 10_000, hasSuggestions: true).Closing);
    }

    [Fact]
    public void ProcessTrimsWithClosingBlockInsideBudget()
    {
        var draft = new ScriptDraft("T", "H",
            [Turn(DialogueSpeaker.B, 100), Turn(DialogueSpeaker.A, 400), Turn(DialogueSpeaker.B, 400), Turn(DialogueSpeaker.A, 400)],
            [new string('y', 100)]);

        var result = ScriptPostProcessor.Process(draft, SpeechStyle.Neutral, 1000, hasSuggestions: true);

        Assert.True(ScriptPostProcessor.Chars(result.Dialogue) + result.Closing.Sum(c => c.Length) <= 1000);
        Assert.Equal(Closing, result.Dialogue[^1]);
        Assert.Equal(DialogueSpeaker.A, result.Dialogue[^2].Speaker);
    }
}
