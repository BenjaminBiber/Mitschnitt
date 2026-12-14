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
    public void RemovesRepeatedTurnsLiterallyAndNormalized()
    {
        var first = new DialogueTurn(DialogueSpeaker.A, "Anthropic hat Skills für alle Claude-Pläne freigeschaltet.");
        var other = new DialogueTurn(DialogueSpeaker.B, "Und was genau steckt in so einem Skill drin, technisch gesehen?");
        DialogueTurn[] dialogue =
        [
            first, other, first with { Speaker = DialogueSpeaker.B },
            new(DialogueSpeaker.A, "[excited] anthropic hat Skills für alle Claude-Pläne freigeschaltet!"),
        ];

        var (kept, closing, removed) = ScriptPostProcessor.RemoveRepeats(dialogue, []);

        Assert.Equal([first, other], kept);
        Assert.Empty(closing);
        Assert.Equal(2, removed);
    }

    [Fact]
    public void RemovesClosingThatRepeatsDialogue()
    {
        var turn = new DialogueTurn(DialogueSpeaker.A, "Für dein Projekt lohnt sich ein Blick auf die neuen Skills.");
        string[] closing = ["Für dein Projekt lohnt sich ein Blick auf die neuen Skills.", "Für Mitschnitt passt der neue Cache-Header gut."];

        var result = ScriptPostProcessor.RemoveRepeats([turn], closing);

        Assert.Equal([closing[1]], result.Closing);
        Assert.Equal(1, result.Removed);
    }

    [Fact]
    public void KeepsShortRepeats()
    {
        DialogueTurn[] dialogue = [new(DialogueSpeaker.A, "Genau."), new(DialogueSpeaker.B, "Genau."), new(DialogueSpeaker.A, "Ja.")];

        Assert.Equal(dialogue, ScriptPostProcessor.RemoveRepeats(dialogue, []).Dialogue);
    }

    [Fact]
    public void ProcessDropsRepeatedPassage()
    {
        var a = new DialogueTurn(DialogueSpeaker.B, "Skills sind jetzt für alle da, und das ändert einiges für Teams.");
        var b = new DialogueTurn(DialogueSpeaker.A, "Ein Skill ist ein Ordner mit Anweisungen, Skripten und Beispielen.");
        var draft = new ScriptDraft("T", "H", [a, b, a, b], []);

        var script = ScriptPostProcessor.Process(draft, SpeechStyle.Neutral, 10_000, hasSuggestions: false);

        Assert.Equal([a, b, Closing], script.Dialogue);
        Assert.Equal(2, ScriptPostProcessor.CountRepeats(draft));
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
