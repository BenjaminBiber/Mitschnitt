using Mitschnitt.Core.Speech;

namespace Mitschnitt.Core.Tests.Speech;

public sealed class ScriptChunkerTests
{
    private static DialogueTurn Turn(DialogueSpeaker speaker, int length) => new(speaker, new string('x', length));

    [Fact]
    public void Kurzer_Dialog_bleibt_ein_Abschnitt()
    {
        var chunks = ScriptChunker.Split([Turn(DialogueSpeaker.A, 500), Turn(DialogueSpeaker.B, 500)]);

        Assert.Single(chunks);
        Assert.Equal(2, chunks[0].Count);
    }

    [Fact]
    public void Teilt_an_Sprecherwechseln_hoechstens_2000_Zeichen()
    {
        var turns = Enumerable.Range(0, 10).Select(i => Turn(i % 2 == 0 ? DialogueSpeaker.A : DialogueSpeaker.B, 700)).ToList();

        var chunks = ScriptChunker.Split(turns);

        Assert.Equal(5, chunks.Count);
        Assert.All(chunks, c => Assert.True(c.Sum(t => t.Text.Length) <= ScriptChunker.MaxChunkChars));
        // Beiträge bleiben ganz und in Reihenfolge.
        Assert.Equal(turns, chunks.SelectMany(c => c));
    }

    [Fact]
    public void Genau_2000_Zeichen_passen_in_einen_Abschnitt()
    {
        var chunks = ScriptChunker.Split([Turn(DialogueSpeaker.A, 1000), Turn(DialogueSpeaker.B, 1000), Turn(DialogueSpeaker.A, 1)]);

        Assert.Equal(2, chunks.Count);
        Assert.Equal(2000, chunks[0].Sum(t => t.Text.Length));
    }

    [Fact]
    public void Ueberlanger_Beitrag_wird_an_Satzgrenzen_geteilt()
    {
        var sentence = new string('a', 899) + ".";
        var text = string.Join(" ", Enumerable.Repeat(sentence, 5));

        var chunks = ScriptChunker.Split([new DialogueTurn(DialogueSpeaker.B, text)]);

        Assert.All(chunks, c => Assert.True(c.Sum(t => t.Text.Length) <= ScriptChunker.MaxChunkChars));
        var parts = chunks.SelectMany(c => c).ToList();
        Assert.All(parts, p => Assert.Equal(DialogueSpeaker.B, p.Speaker));
        Assert.All(parts, p => Assert.EndsWith(".", p.Text));
        Assert.Equal(text, string.Join(" ", parts.Select(p => p.Text)));
    }

    [Fact]
    public void Leere_Beitraege_entfallen()
    {
        Assert.Empty(ScriptChunker.Split([new DialogueTurn(DialogueSpeaker.A, "  ")]));
    }
}
