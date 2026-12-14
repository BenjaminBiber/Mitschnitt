using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Mitschnitt.Core.Pipeline;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Tests.Fakes;
using Mitschnitt.Core.Tests.Speech;
using Mitschnitt.Core.Tests.Storage;

namespace Mitschnitt.Core.Tests.Pipeline;

public sealed class SpeechStepTests : TempDatabase, IDisposable
{
    private readonly FakeTimeProvider _time = new(T0);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "mitschnitt-tests", Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _settings;
    private readonly FakeSpeechVoices _voices = new();
    private long _episodeId;

    public SpeechStepTests()
    {
        _settings = new SettingsStore(Path.Combine(_root, "settings.json"));
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string Media => Path.Combine(_root, "media");

    private RunRepository Runs => new(Database);

    private EpisodeRepository Episodes => new(Database);

    private RunCheckpointStore Checkpoints => new(new RunStepRepository(Database), _time);

    void IDisposable.Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }

        Dispose();
    }

    // Drei Beiträge à 1.500 Zeichen ergeben drei Abschnitte; der Schlussblock hängt am letzten.
    private static string Script() => JsonSerializer.Serialize(new
    {
        dialogue = new[]
        {
            new { speaker = "B", text = new string('b', 1500) },
            new { speaker = "A", text = new string('a', 1500) },
            new { speaker = "B", text = "Die Links findest du in der App. " + new string('c', 1460) },
        },
        closing = new[] { new { text = "Für dein Projekt passt das." } },
    });

    private RunOrchestrator Orchestrator() => new(
        [
            new DummyStep(PipelineSteps.Select, (context, _) =>
            {
                _episodeId = Episodes.Add(new Episode
                {
                    RunId = context.RunId, Kind = EpisodeKind.Short, Title = "Skills", Hook = "", Script = Script(), CreatedAt = T0,
                });
                return Task.FromResult(StepResult.Done());
            }),
            new SpeechStep(_settings, Episodes, new PronunciationRepository(Database), _voices, new UsageLedgerRepository(Database),
                Media, Path.Combine(_root, "work"), _time),
        ],
        Runs, Checkpoints, new RunLock(Runs), new ProgressReporter(), time: _time);

    private async Task<RunStartResult> RunAsync(CancellationToken? token = null) =>
        await Orchestrator().StartAsync(new RunRequest { Trigger = RunTrigger.Manual, CollectSince = T0.AddDays(-7) }, token ?? Token)
            .WaitAsync(TimeSpan.FromSeconds(10), Token);

    private string[] Notes(long runId) => [.. RunNotes.Read(Runs.Get(runId)!.Notes)];

    [Fact]
    public async Task VoicesEveryChunkWithElevenLabsAndKeepsACheckpointPerChunk()
    {
        var result = await RunAsync();

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Equal(3, _voices.ElevenLabs.Chunks.Count);
        Assert.Empty(_voices.Windows.Chunks);
        var closing = _voices.ElevenLabs.Chunks[2][^1];
        Assert.Equal(new DialogueTurn(DialogueSpeaker.A, "Für dein Projekt passt das."), closing);
        foreach (var n in new[] { 1, 2, 3 })
        {
            Assert.Equal(RunStepStatus.Done, Checkpoints.Get(result.RunId!.Value, PipelineSteps.Speech, $"chunk:{n}")!.Status);
        }

        var episode = Episodes.Get(_episodeId)!;
        Assert.Equal($"episodes/{_episodeId}.mp3", episode.AudioFile);
        Assert.Equal(AudioVoice.Elevenlabs, episode.AudioVoice);
        Assert.Equal(6 * Mp3Fixture.FrameLength, File.ReadAllBytes(Path.Combine(Media, "episodes", $"{_episodeId}.mp3")).Length);
        Assert.False(Directory.Exists(Path.Combine(_root, "work", result.RunId!.Value.ToString(), "speech")));
    }

    [Fact]
    public async Task UsesWindowsVoiceWhenQuotaIsTooSmall()
    {
        new UsageLedgerRepository(Database).Add(new UsageEntry
        {
            Service = UsageService.Elevenlabs, Month = "2026-03", Amount = 55_000, Kind = UsageEntryKind.Booked, At = T0,
        });

        var result = await RunAsync();

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        Assert.Empty(_voices.ElevenLabs.Chunks);
        Assert.Equal(3, _voices.Windows.Chunks.Count);
        Assert.Contains(SpeechStep.QuotaNote, Notes(result.RunId!.Value));
        Assert.Equal(AudioVoice.Windows, Episodes.Get(_episodeId)!.AudioVoice);
    }

    [Fact]
    public async Task UsesWindowsVoiceWhenElevenLabsIsNotConfigured()
    {
        _voices.ElevenLabsConfigured = false;

        var result = await RunAsync();

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        Assert.Contains(SpeechStep.NotConfiguredNote, Notes(result.RunId!.Value));
        Assert.Equal(AudioVoice.Windows, Episodes.Get(_episodeId)!.AudioVoice);
    }

    [Fact]
    public async Task WindowsProviderNeedsNoNote()
    {
        _settings.Save(_settings.Load() with { Speech = new SpeechSettings { Provider = SpeechProvider.Windows } });

        var result = await RunAsync();

        Assert.Equal(RunStatus.Succeeded, result.FinalStatus);
        Assert.Empty(_voices.ElevenLabs.Chunks);
        Assert.Equal(AudioVoice.Windows, Episodes.Get(_episodeId)!.AudioVoice);
    }

    [Fact]
    public async Task KeepsEpisodeWithoutAudioWhenNoVoiceIsAvailable()
    {
        _voices.ElevenLabsConfigured = false;
        _voices.WindowsAvailable = false;

        var result = await RunAsync();

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        Assert.Contains(SpeechStep.NoVoiceNote, Notes(result.RunId!.Value));
        var episode = Episodes.Get(_episodeId)!;
        Assert.Null(episode.AudioFile);
        Assert.Null(episode.AudioVoice);
        Assert.Contains("Die Links findest du in der App.", episode.Script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SwitchesWholeEpisodeToWindowsWhenElevenLabsFailsHalfway()
    {
        _voices.ElevenLabs.FailFromCall = 2;

        var result = await RunAsync();

        Assert.Equal(RunStatus.Partial, result.FinalStatus);
        Assert.Equal(2, _voices.ElevenLabs.Chunks.Count);
        Assert.Equal(3, _voices.Windows.Chunks.Count);
        var notes = Notes(result.RunId!.Value);
        Assert.Contains("ElevenLabs nicht nutzbar (nicht erreichbar).", notes);
        Assert.Contains(SpeechStep.FallbackNote, notes);
        var episode = Episodes.Get(_episodeId)!;
        Assert.Equal(AudioVoice.Windows, episode.AudioVoice);
        var audio = File.ReadAllBytes(Path.Combine(Media, "episodes", $"{_episodeId}.mp3"));
        Assert.DoesNotContain((byte)0x11, audio.Skip(4).Take(10));
    }

    [Fact]
    public async Task ResumesWithoutPayingAgainForFinishedChunks()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        _voices.ElevenLabs.CancelOnCall = 2;
        _voices.ElevenLabs.Cancellation = cancellation;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(cancellation.Token));
        _voices.ElevenLabs.CancelOnCall = null;

        var resumed = await Orchestrator().ResumeAsync(Token).WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(RunStatus.Succeeded, resumed.FinalStatus);
        Assert.Equal(4, _voices.ElevenLabs.Chunks.Count);
        Assert.Equal(_voices.ElevenLabs.Chunks[1], _voices.ElevenLabs.Chunks[2]);
        Assert.NotNull(Episodes.Get(_episodeId)!.AudioFile);
    }

    // Issue #6: Nach Unterbrechung und Fortsetzung steht jeder Abschnitt genau einmal und in Reihenfolge in der Folge,
    // ohne die Kopf-Frames der Abschnitte.
    [Fact]
    public async Task ResumedEpisodeContainsEveryChunkExactlyOnce()
    {
        _voices.ElevenLabs.FillFromText = true;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        _voices.ElevenLabs.CancelOnCall = 3;
        _voices.ElevenLabs.Cancellation = cancellation;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(cancellation.Token));
        _voices.ElevenLabs.CancelOnCall = null;

        var resumed = await Orchestrator().ResumeAsync(Token).WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(RunStatus.Succeeded, resumed.FinalStatus);
        var audio = File.ReadAllBytes(Path.Combine(Media, "episodes", $"{_episodeId}.mp3"));
        var marks = audio.Chunk(Mp3Fixture.FrameLength).Select(f => (char)f[4]).ToArray();
        Assert.Equal("bbaaDD", new string(marks));
    }

    [Fact]
    public async Task RevoicesRememberedChunkWhenVoiceChangedBeforeResume()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(Token);
        _voices.ElevenLabs.CancelOnCall = 2;
        _voices.ElevenLabs.Cancellation = cancellation;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(cancellation.Token));
        _voices.ElevenLabs.CancelOnCall = null;
        _settings.Save(_settings.Load() with { Speech = _settings.Load().Speech with { VoiceA = "andere-stimme" } });

        var resumed = await Orchestrator().ResumeAsync(Token).WaitAsync(TimeSpan.FromSeconds(10), Token);

        Assert.Equal(RunStatus.Partial, resumed.FinalStatus);
        Assert.Equal(5, _voices.ElevenLabs.Chunks.Count);
        Assert.Equal(_voices.ElevenLabs.Chunks[0], _voices.ElevenLabs.Chunks[2]);
        Assert.Contains(string.Format(System.Globalization.CultureInfo.InvariantCulture, SpeechStep.RevoicedNoteFormat, 1), Notes(resumed.RunId!.Value));
        Assert.Equal(2, Checkpoints.Get(resumed.RunId!.Value, PipelineSteps.Speech, "chunk:1")!.Attempts);
    }

    [Fact]
    public async Task ChunkCheckpointRecordsHashCharsAndSeconds()
    {
        var result = await RunAsync();

        using var output = JsonDocument.Parse(Checkpoints.Get(result.RunId!.Value, PipelineSteps.Speech, "chunk:1")!.Output!);
        var root = output.RootElement;
        Assert.Equal(16, root.GetProperty("hash").GetString()!.Length);
        Assert.Equal(1500, root.GetProperty("chars").GetInt32());
        Assert.Equal(0.1, root.GetProperty("seconds").GetDouble());
        Assert.Equal("ELEVENLABS", root.GetProperty("voice").GetString());
    }

    [Fact]
    public void ChunkHashFollowsSentTextAndVoice()
    {
        IReadOnlyList<DialogueTurn> chunk = [new(DialogueSpeaker.A, "Claude kann das.")];
        var speech = new SpeechSettings();
        var plain = SpeechStep.ChunkHash(AudioVoice.Elevenlabs, speech, chunk, PronunciationLexicon.Empty);

        Assert.Equal(plain, SpeechStep.ChunkHash(AudioVoice.Elevenlabs, speech, [new(DialogueSpeaker.A, "Claude kann das.")], PronunciationLexicon.Empty));
        Assert.NotEqual(plain, SpeechStep.ChunkHash(AudioVoice.Windows, speech, chunk, PronunciationLexicon.Empty));
        Assert.NotEqual(plain, SpeechStep.ChunkHash(AudioVoice.Elevenlabs, speech with { VoiceB = "x" }, chunk, PronunciationLexicon.Empty));
        Assert.NotEqual(plain, SpeechStep.ChunkHash(AudioVoice.Elevenlabs, speech, [new(DialogueSpeaker.B, "Claude kann das.")], PronunciationLexicon.Empty));
        var lexicon = new PronunciationLexicon([new Pronunciation { Term = "Claude", Spoken = "Klohd", Enabled = true }]);
        Assert.NotEqual(plain, SpeechStep.ChunkHash(AudioVoice.Elevenlabs, speech, chunk, lexicon));
    }

    [Fact]
    public void TurnsAppendClosingAsSpeakerA()
    {
        var turns = SpeechStep.Turns("""{"dialogue":[{"speaker":"B","text":"Hallo"},{"speaker":"X","text":"weg"}],"closing":[{"text":"Schluss"}]}""");

        Assert.Equal([new DialogueTurn(DialogueSpeaker.B, "Hallo"), new DialogueTurn(DialogueSpeaker.A, "Schluss")], turns);
        Assert.Empty(SpeechStep.Turns("kein json"));
    }
}
