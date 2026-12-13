using Mitschnitt.Core.Delivery;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Tests.Speech;

namespace Mitschnitt.Core.Tests.Delivery;

public sealed class EpisodeExporterTests
{
    private static readonly DateOnly Day = new(2026, 12, 8);

    [Theory]
    [InlineData("Skills für alle", "Mitschnitt 2026-12-08 – Skills für alle.mp3")]
    [InlineData("A/B: \"Test\" ?", "Mitschnitt 2026-12-08 – A B Test.mp3")]
    [InlineData("  ", "Mitschnitt 2026-12-08 – Folge.mp3")]
    [InlineData("Ende...", "Mitschnitt 2026-12-08 – Ende.mp3")]
    public void BuildsFileName(string title, string expected) => Assert.Equal(expected, EpisodeExporter.FileName(Day, title));

    [Fact]
    public void LimitsTitleLength()
    {
        var name = EpisodeExporter.FileName(Day, new string('x', 300));
        Assert.Equal("Mitschnitt 2026-12-08 – ".Length + EpisodeExporter.MaxTitleLength + ".mp3".Length, name.Length);
    }

    [Fact]
    public void ReplacesExistingId3TagAndKeepsFrames()
    {
        var frames = Mp3Fixture.Frames(2, 0x44);

        var tagged = Id3Tag.WithTitle(Mp3Fixture.WithId3(frames), "Grüße – Folge");

        Assert.Equal("Grüße – Folge", Id3Tag.ReadTitle(tagged));
        Assert.Equal(frames, tagged[^frames.Length..]);
        Assert.Equal(frames, Mp3Concatenator.Concatenate([tagged]));
        Assert.Null(Id3Tag.ReadTitle(frames));
    }

    [Fact]
    public void ExportsNextToExistingFilesWithCounter()
    {
        var folder = Path.Combine(Path.GetTempPath(), "mitschnitt-export-" + Guid.NewGuid().ToString("N"));
        var source = Path.Combine(folder, "quelle.mp3");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(source, Mp3Fixture.Frames(1, 0x55));
            var output = Path.Combine(folder, "out");

            var first = EpisodeExporter.Export(source, output, Day, "Titel");
            var second = EpisodeExporter.Export(source, output, Day, "Titel");

            Assert.Equal(Path.Combine(output, "Mitschnitt 2026-12-08 – Titel.mp3"), first);
            Assert.Equal(Path.Combine(output, "Mitschnitt 2026-12-08 – Titel (2).mp3"), second);
            Assert.Equal("Titel", Id3Tag.ReadTitle(File.ReadAllBytes(second)));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
