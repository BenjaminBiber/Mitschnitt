using System.Globalization;
using System.Text.Json;
using Mitschnitt.Core.Episodes;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Speech;
using Mitschnitt.Core.Storage.Repositories;
using Mitschnitt.Core.Usage;

namespace Mitschnitt.Core.Pipeline.Steps;

/// <summary>
/// Schritt 10 <c>SPEECH</c> (contracts/pipeline-schritte.md): vertont das Skript der Folge in Abschnitten
/// (<see cref="ScriptChunker"/>, Element-Checkpoint <c>chunk:&lt;n&gt;</c>) und verkettet sie zu einer MP3 unter <c>media/</c>.
/// Der Schlussblock spricht Stimme A. Die Stimme wird einmal je Lauf gewählt (Checkpoint <c>voice</c>, research.md › R9):
/// ElevenLabs, wenn eingestellt, eingerichtet und das Monatskontingent für das ganze Skript reicht, sonst die Windows-Stimme.
/// Scheitert ElevenLabs unterwegs, wird die ganze Folge mit der Windows-Stimme vertont (Checkpoint <c>fallback</c>), damit
/// sie mit einer Stimme klingt; bezahlte Abschnitte werden nicht wiederholt. Ohne jede Stimme bleibt die Folge ohne Audio.
/// </summary>
public sealed class SpeechStep : IRunStep
{
    /// <summary>Element-Checkpoint der gewählten Stimme.</summary>
    public const string VoiceItem = "voice";

    /// <summary>Element-Checkpoint des Wechsels auf die Ersatzstimme.</summary>
    public const string FallbackItem = "fallback";

    /// <summary>Unterordner der Folgen unter <c>media/</c>.</summary>
    public const string MediaSubfolder = "episodes";

    /// <summary>Hinweis, wenn ElevenLabs eingestellt, aber kein Schlüssel hinterlegt ist.</summary>
    public const string NotConfiguredNote = "ElevenLabs ist nicht eingerichtet – Ersatzstimme (Windows) genutzt.";

    /// <summary>Hinweis, wenn das ElevenLabs-Kontingent für die Folge nicht reicht.</summary>
    public const string QuotaNote = "ElevenLabs-Kontingent reicht nicht für diese Folge – Ersatzstimme (Windows) genutzt.";

    /// <summary>Hinweis, wenn ElevenLabs unterwegs scheitert und die Folge mit der Ersatzstimme vertont wird.</summary>
    public const string FallbackNote = "Die Folge wurde mit der Ersatzstimme (Windows) vertont.";

    /// <summary>Hinweis, wenn keine Stimme verfügbar ist.</summary>
    public const string NoVoiceNote = "Keine Stimme verfügbar – die Folge hat keine Audio, das Skript steht als Text in der App.";

    private readonly SettingsStore _settings;
    private readonly EpisodeRepository _episodes;
    private readonly PronunciationRepository _pronunciations;
    private readonly ISpeechVoices _voices;
    private readonly UsageLedgerRepository _ledger;
    private readonly string _mediaFolder;
    private readonly string _workFolder;
    private readonly TimeProvider _time;

    /// <summary>Erstellt den Schritt; Abschnitte liegen bis zur Verkettung unter <c>&lt;workFolder&gt;/&lt;Lauf&gt;/speech</c>.</summary>
    public SpeechStep(
        SettingsStore settings,
        EpisodeRepository episodes,
        PronunciationRepository pronunciations,
        ISpeechVoices voices,
        UsageLedgerRepository ledger,
        string mediaFolder,
        string workFolder,
        TimeProvider? time = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mediaFolder);
        ArgumentException.ThrowIfNullOrWhiteSpace(workFolder);
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _episodes = episodes ?? throw new ArgumentNullException(nameof(episodes));
        _pronunciations = pronunciations ?? throw new ArgumentNullException(nameof(pronunciations));
        _voices = voices ?? throw new ArgumentNullException(nameof(voices));
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _mediaFolder = mediaFolder;
        _workFolder = workFolder;
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public string Name => PipelineSteps.Speech;

    /// <summary>Redebeiträge zum Skript-JSON <c>{dialogue, closing?}</c>; der Schlussblock wird Stimme A zugeordnet.</summary>
    public static IReadOnlyList<DialogueTurn> Turns(string script)
    {
        try
        {
            using var document = JsonDocument.Parse(script);
            var root = document.RootElement;
            var turns = new List<DialogueTurn>();
            if (root.ValueKind != JsonValueKind.Object)
            {
                return turns;
            }

            if (root.TryGetProperty("dialogue", out var dialogue) && dialogue.ValueKind == JsonValueKind.Array)
            {
                turns.AddRange(dialogue.EnumerateArray()
                    .Select(t => (Speaker: Text(t, "speaker"), Text: Text(t, "text").Trim()))
                    .Where(t => t.Speaker is "A" or "B" && t.Text.Length > 0)
                    .Select(t => new DialogueTurn(t.Speaker == "A" ? DialogueSpeaker.A : DialogueSpeaker.B, t.Text)));
            }

            if (root.TryGetProperty("closing", out var closing) && closing.ValueKind == JsonValueKind.Array)
            {
                turns.AddRange(closing.EnumerateArray()
                    .Select(c => Text(c, "text").Trim())
                    .Where(t => t.Length > 0)
                    .Select(t => new DialogueTurn(DialogueSpeaker.A, t)));
            }

            return turns;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <inheritdoc />
    public async Task<StepResult> ExecuteAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        var episode = _episodes.GetByRun(context.RunId);
        if (episode is null || episode.Kind == EpisodeKind.Nothing)
        {
            return StepResult.Skipped("Keine Folge zum Vertonen.");
        }

        if (MediaUrl.FullPath(_mediaFolder, episode.AudioFile) is { } existing && File.Exists(existing))
        {
            return StepResult.Done(Output(episode.AudioVoice, episode.AudioFile, episode.DurationSeconds ?? 0, 0));
        }

        var turns = Turns(episode.Script);
        if (turns.Count == 0)
        {
            return StepResult.Skipped("Kein Skript zum Vertonen.");
        }

        var settings = _settings.Load();
        var lexicon = new PronunciationLexicon(_pronunciations.ListEnabled());
        var chunks = ScriptChunker.Split(turns);
        var workFolder = Path.Combine(_workFolder, context.RunId.ToString(CultureInfo.InvariantCulture), "speech");

        var choice = await context.RunItemAsync(VoiceItem, _ =>
            Task.FromResult(StepResult.Done(JsonSerializer.Serialize(new { voice = VoiceName(Choose(context, settings, lexicon, chunks)) }))),
            cancellationToken).ConfigureAwait(false);
        var fallback = context.GetOutput(Name, FallbackItem);
        var voice = fallback is null ? ReadVoice(choice.Output) : ReadVoice(fallback);

        byte[]? mp3 = null;
        if (voice is AudioVoice chosen)
        {
            mp3 = await SynthesizeAsync(context, chosen, settings.Speech, lexicon, chunks, workFolder, cancellationToken).ConfigureAwait(false);
            if (mp3 is null && chosen == AudioVoice.Elevenlabs)
            {
                voice = await FallBackAsync(context, cancellationToken).ConfigureAwait(false);
                mp3 = voice is null
                    ? null
                    : await SynthesizeAsync(context, AudioVoice.Windows, settings.Speech, lexicon, chunks, workFolder, cancellationToken).ConfigureAwait(false);
            }
        }

        if (mp3 is null || mp3.Length == 0)
        {
            context.AddNote(NoVoiceNote);
            _episodes.SetAudio(episode.Id, null, null, null);
            DeleteWorkFolder(workFolder);
            return StepResult.Done(Output(null, null, 0, chunks.Count));
        }

        var relative = $"{MediaSubfolder}/{episode.Id.ToString(CultureInfo.InvariantCulture)}.mp3";
        var path = MediaUrl.FullPath(_mediaFolder, relative)!;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, mp3, cancellationToken).ConfigureAwait(false);
        var seconds = Mp3Duration.Seconds(mp3);
        _episodes.SetAudio(episode.Id, relative, voice, seconds);
        DeleteWorkFolder(workFolder);
        return StepResult.Done(Output(voice, relative, seconds, chunks.Count));
    }

    private AudioVoice? Choose(RunStepContext context, AppSettings settings, PronunciationLexicon lexicon, IReadOnlyList<IReadOnlyList<DialogueTurn>> chunks)
    {
        string? note = null;
        if (settings.Speech.Provider == SpeechProvider.Elevenlabs)
        {
            if (!_voices.ElevenLabsConfigured)
            {
                note = NotConfiguredNote;
            }
            else
            {
                var chars = chunks.SelectMany(c => c).Sum(t => lexicon.Apply(t.Text).Length);
                var month = _time.GetLocalNow().ToString("yyyy-MM", CultureInfo.InvariantCulture);
                var used = _ledger.MonthlyUsage(UsageService.Elevenlabs, month);
                if (new LimitPolicy(settings.Limits).Allows(UsageService.Elevenlabs, used, chars))
                {
                    return AudioVoice.Elevenlabs;
                }

                note = QuotaNote;
            }
        }

        if (!_voices.WindowsAvailable)
        {
            return null;
        }

        if (note is not null)
        {
            context.AddNote(note);
        }

        return AudioVoice.Windows;
    }

    private async Task<AudioVoice?> FallBackAsync(RunStepContext context, CancellationToken cancellationToken)
    {
        var result = await context.RunItemAsync(FallbackItem, _ =>
        {
            AudioVoice? voice = _voices.WindowsAvailable ? AudioVoice.Windows : null;
            if (voice is not null)
            {
                context.AddNote(FallbackNote);
            }

            return Task.FromResult(StepResult.Done(JsonSerializer.Serialize(new { voice = VoiceName(voice) })));
        }, cancellationToken).ConfigureAwait(false);
        return ReadVoice(result.Output);
    }

    /// <summary>
    /// Vertont alle Abschnitte und verkettet sie; null, wenn ein Abschnitt scheitert (Grund als Hinweis).
    /// Abschnitte der zuerst gewählten Stimme haben je einen Checkpoint, die Ersatzstimme nach einem Wechsel nicht (kostenlos).
    /// </summary>
    private async Task<byte[]?> SynthesizeAsync(
        RunStepContext context,
        AudioVoice voice,
        SpeechSettings speech,
        PronunciationLexicon lexicon,
        IReadOnlyList<IReadOnlyList<DialogueTurn>> chunks,
        string workFolder,
        CancellationToken cancellationToken)
    {
        ISpeechSynthesizer synthesizer;
        try
        {
            synthesizer = _voices.Create(voice, speech, lexicon);
        }
        catch (InvalidOperationException ex)
        {
            context.AddNote(Describe(voice, ex));
            return null;
        }

        var useCheckpoints = context.GetOutput(Name, FallbackItem) is null;
        var parts = new List<byte[]>();
        for (var index = 0; index < chunks.Count; index++)
        {
            context.ReportItem(index + 1, chunks.Count);
            var chunk = chunks[index];
            var number = index + 1;
            if (!useCheckpoints)
            {
                try
                {
                    parts.Add((await synthesizer.SynthesizeAsync(chunk, context.RunId, cancellationToken).ConfigureAwait(false)).Mp3);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
                {
                    context.AddNote(Describe(voice, ex));
                    return null;
                }

                continue;
            }

            var result = await context.RunItemAsync($"chunk:{number.ToString(CultureInfo.InvariantCulture)}", async token =>
            {
                try
                {
                    var audio = await synthesizer.SynthesizeAsync(chunk, context.RunId, token).ConfigureAwait(false);
                    Directory.CreateDirectory(workFolder);
                    var file = $"chunk-{number.ToString(CultureInfo.InvariantCulture)}.mp3";
                    await File.WriteAllBytesAsync(Path.Combine(workFolder, file), audio.Mp3, token).ConfigureAwait(false);
                    return StepResult.Done(JsonSerializer.Serialize(new { file, voice = VoiceName(voice), credits = audio.Credits }));
                }
                catch (Exception ex) when (ex is not (RunPauseException or RunBlockedException)
                                           && (ex is not OperationCanceledException || !token.IsCancellationRequested))
                {
                    return StepResult.Failed(Describe(voice, ex));
                }
            }, cancellationToken).ConfigureAwait(false);

            if (result.Kind == StepResultKind.Failed)
            {
                context.AddNote(result.Message!);
                return null;
            }

            var path = Path.Combine(workFolder, ReadFile(result.Output));
            if (!File.Exists(path))
            {
                context.AddNote($"Abschnitt {number} der Vertonung fehlt im Arbeitsordner.");
                return null;
            }

            parts.Add(await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false));
        }

        return Mp3Concatenator.Concatenate(parts.Where(p => p.Length > 0));
    }

    private static string Describe(AudioVoice voice, Exception ex)
    {
        if (voice == AudioVoice.Windows)
        {
            return $"Windows-Stimme fehlgeschlagen: {ex.Message}";
        }

        var reason = ex switch
        {
            SpeechQuotaExceededException => "Kontingent erschöpft",
            HttpRequestException { StatusCode: { } code } => $"HTTP {(int)code}",
            HttpRequestException or TaskCanceledException => "nicht erreichbar",
            _ => ex.Message,
        };
        return $"ElevenLabs nicht nutzbar ({reason}).";
    }

    private static string? VoiceName(AudioVoice? voice) => voice is { } v ? DbValue.FromEnum(v) : null;

    private static AudioVoice? ReadVoice(string? output)
    {
        if (output is null)
        {
            return null;
        }

        using var document = JsonDocument.Parse(output);
        return document.RootElement.TryGetProperty("voice", out var v) && v.ValueKind == JsonValueKind.String
            ? DbValue.ToEnum<AudioVoice>(v.GetString()!)
            : null;
    }

    private static string ReadFile(string? output)
    {
        using var document = JsonDocument.Parse(output ?? "{}");
        return document.RootElement.TryGetProperty("file", out var f) && f.ValueKind == JsonValueKind.String ? Path.GetFileName(f.GetString()!) : "";
    }

    private static string Output(AudioVoice? voice, string? file, int seconds, int chunks) =>
        JsonSerializer.Serialize(new { voice = VoiceName(voice), file, seconds, chunks });

    private static string Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : "";

    private static void DeleteWorkFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (IOException)
        {
            // Der Arbeitsordner wird beim nächsten Lauf nicht gebraucht; Reste stören nicht.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
