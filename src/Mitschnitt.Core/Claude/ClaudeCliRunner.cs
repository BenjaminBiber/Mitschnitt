using System.ComponentModel;
using System.Text;
using System.Text.RegularExpressions;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Claude;

/// <summary>
/// Ruft den lokalen <c>claude</c>-Prozess nach contracts/claude-aufruf.md auf: Prompt über stdin, stdout/stderr
/// asynchron, Zeitgrenze mit Beenden des Prozessbaums, Klassifikation und Buchung in <c>claude_calls</c>.
/// </summary>
public sealed partial class ClaudeCliRunner : IClaudeRunner
{
    /// <summary>Schritt-Name des Probeaufrufs in <c>claude_calls</c>.</summary>
    public const string PreflightStep = "preflight";

    /// <summary>
    /// Mindestversion der CLI: die erste, die alle festen Argumente aus contracts/claude-aufruf.md kennt
    /// (<c>--restricted</c> seit 2.1.248, <c>--permission-prompts</c> seit 2.1.259 laut CHANGELOG von Claude Code).
    /// </summary>
    public static Version MinimumVersion { get; } = new(2, 1, 259);

    private const string ProbePrompt = "Antworte ausschließlich mit {\"ok\": true}.";

    private static readonly TimeSpan _versionTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan _probeTimeout = TimeSpan.FromMinutes(2);
    private static readonly Encoding _utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    private readonly string? _executablePath;
    private readonly ClaudeProfile _profile;
    private readonly IClaudeProcessStarter _starter;
    private readonly ClaudeCallRepository? _calls;
    private readonly TimeProvider _time;

    /// <summary>Erzeugt den Runner.</summary>
    /// <param name="executablePath">Pfad aus <see cref="ClaudeExecutableLocator"/>; <c>null</c> ergibt <see cref="ClaudeOutcomeKind.NotInstalled"/>.</param>
    /// <param name="profile">Konto für <c>CLAUDE_CONFIG_DIR</c>.</param>
    /// <param name="starter">Prozessstarter.</param>
    /// <param name="calls">Buchung in <c>claude_calls</c>; <c>null</c> bucht nicht.</param>
    /// <param name="time">Uhr für Zeitgrenze, Dauer und Buchungszeit.</param>
    public ClaudeCliRunner(
        string? executablePath, ClaudeProfile profile, IClaudeProcessStarter starter, ClaudeCallRepository? calls, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(starter);
        _executablePath = string.IsNullOrWhiteSpace(executablePath) ? null : executablePath;
        _profile = profile;
        _starter = starter;
        _calls = calls;
        _time = time ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public async Task<ClaudeOutcome> RunAsync(ClaudeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var arguments = ClaudeArguments.Build(request.Model, request.Tools, request.JsonSchema, request.SystemPrompt, request.Effort,
            request.DeniedDomains);
        var startedAt = _time.GetUtcNow();
        var startTimestamp = _time.GetTimestamp();

        var process = Start(arguments, request.WorkingDirectory, out var startError);
        if (process is null)
        {
            return new ClaudeOutcome { Kind = ClaudeOutcomeKind.NotInstalled, Message = startError };
        }

        ClaudeOutcome outcome;
        using (process)
        {
            var finished = await RunProcessAsync(process, request.Prompt, request.Timeout, cancellationToken).ConfigureAwait(false);
            outcome = finished is { } output
                ? ClaudeOutcomeClassifier.Classify(output.Stdout, output.Stderr, process.ExitCode, request.JsonSchema)
                : new ClaudeOutcome
                {
                    Kind = ClaudeOutcomeKind.Timeout,
                    Message = $"Zeitgrenze von {request.Timeout.TotalMinutes:0.#} min überschritten, Prozess beendet.",
                };
        }

        if (outcome.Usage.DurationMs == 0)
        {
            outcome = outcome with
            {
                Usage = outcome.Usage with { DurationMs = (long)_time.GetElapsedTime(startTimestamp).TotalMilliseconds },
            };
        }

        Book(request, outcome, startedAt);
        return outcome;
    }

    /// <summary>Liest <c>claude --version</c>; <c>null</c>, wenn das Programm fehlt, nicht startet oder keine Version meldet.</summary>
    public async Task<string?> GetVersionAsync(string workingDirectory, CancellationToken cancellationToken)
    {
        var process = Start(["--version"], workingDirectory, out _);
        if (process is null)
        {
            return null;
        }

        using (process)
        {
            var output = await RunProcessAsync(process, null, _versionTimeout, cancellationToken).ConfigureAwait(false);
            return output is { } o && VersionPattern().Match(o.Stdout) is { Success: true } match ? match.Value : null;
        }
    }

    /// <summary>
    /// Vorprüfung: <c>claude --version</c> gegen <see cref="MinimumVersion"/> (zu alt: kein Probeaufruf), dann
    /// Probeaufruf mit <c>haiku</c> ohne Werkzeuge.
    /// </summary>
    public async Task<ClaudePreflightResult> CheckAsync(string workingDirectory, CancellationToken cancellationToken)
    {
        var version = await GetVersionAsync(workingDirectory, cancellationToken).ConfigureAwait(false);
        if (version is null)
        {
            return new ClaudePreflightResult(null, ClaudeOutcomeKind.NotInstalled,
                _executablePath is null ? "claude wurde nicht gefunden." : "claude --version lieferte keine Version.");
        }

        if (Version.Parse(version) < MinimumVersion)
        {
            return new ClaudePreflightResult(version, ClaudeOutcomeKind.Error,
                $"claude {version} ist zu alt, nötig ist mindestens {MinimumVersion}.");
        }

        var outcome = await RunAsync(new ClaudeRequest
        {
            Step = PreflightStep,
            Model = "haiku",
            Tools = ClaudeTools.None,
            Prompt = ProbePrompt,
            JsonSchema = new PromptLibrary().GetSchema("probe").Json,
            WorkingDirectory = workingDirectory,
            Timeout = _probeTimeout,
        }, cancellationToken).ConfigureAwait(false);
        return new ClaudePreflightResult(version, outcome.Kind, outcome.Message);
    }

    private IClaudeProcess? Start(IReadOnlyList<string> arguments, string workingDirectory, out string? error)
    {
        error = null;
        if (_executablePath is null)
        {
            error = "claude wurde nicht gefunden.";
            return null;
        }

        try
        {
            Directory.CreateDirectory(workingDirectory);
            return _starter.Start(new ClaudeProcessStartInfo(_executablePath, arguments, workingDirectory, _profile));
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            error = $"claude ließ sich nicht starten: {ex.Message}";
            return null;
        }
    }

    /// <summary>Schreibt den Prompt, liest stdout/stderr und wartet auf das Ende; <c>null</c> bei Zeitgrenze.</summary>
    private async Task<(string Stdout, string Stderr)?> RunProcessAsync(
        IClaudeProcess process, string? prompt, TimeSpan timeout, CancellationToken cancellationToken)
    {
        // Lesen startet vor dem Schreiben, damit volle Puffer den Prozess nicht blockieren.
        var stdoutTask = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var stderrTask = process.StandardError.ReadToEndAsync(CancellationToken.None);
        using var timeoutSource = new CancellationTokenSource(timeout, _time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(timeoutSource.Token, cancellationToken);
        try
        {
            await WriteInputAsync(process, prompt, linked.Token).ConfigureAwait(false);
            await process.WaitForExitAsync(linked.Token).ConfigureAwait(false);
            return (await stdoutTask.ConfigureAwait(false), await stderrTask.ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            process.KillTree();
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
    }

    private static async Task WriteInputAsync(IClaudeProcess process, string? prompt, CancellationToken cancellationToken)
    {
        try
        {
            await using var input = process.StandardInput;
            if (!string.IsNullOrEmpty(prompt))
            {
                await input.WriteAsync(_utf8.GetBytes(prompt), cancellationToken).ConfigureAwait(false);
            }
        }
        catch (IOException)
        {
            // Prozess hat stdin vorzeitig geschlossen; das Ergebnis klärt die Klassifikation.
        }
    }

    private void Book(ClaudeRequest request, ClaudeOutcome outcome, DateTimeOffset at)
    {
        if (_calls is null || ToCallOutcome(outcome.Kind) is not { } callOutcome)
        {
            return;
        }

        var usage = outcome.Usage;
        _calls.Add(new ClaudeCallRecord
        {
            RunId = request.RunId,
            Step = request.Step,
            ItemKey = request.ItemKey,
            Model = request.Model,
            InputTokens = usage.InputTokens,
            OutputTokens = usage.OutputTokens,
            CacheReadTokens = usage.CacheRead,
            CacheCreationTokens = usage.CacheCreation,
            WebSearches = usage.WebSearches,
            WebFetches = usage.WebFetches,
            ReportedCostUsd = usage.ReportedCostUsd,
            DurationMs = usage.DurationMs,
            NumTurns = usage.NumTurns,
            Outcome = callOutcome,
            At = at,
        });
    }

    /// <summary><see cref="ClaudeOutcomeKind.NotInstalled"/> wird nicht gebucht – es lief kein Aufruf.</summary>
    private static ClaudeCallOutcome? ToCallOutcome(ClaudeOutcomeKind kind) => kind switch
    {
        ClaudeOutcomeKind.Ok => ClaudeCallOutcome.Ok,
        ClaudeOutcomeKind.SchemaError => ClaudeCallOutcome.SchemaError,
        ClaudeOutcomeKind.Auth => ClaudeCallOutcome.Auth,
        ClaudeOutcomeKind.UsageLimit => ClaudeCallOutcome.UsageLimit,
        ClaudeOutcomeKind.Timeout => ClaudeCallOutcome.Timeout,
        ClaudeOutcomeKind.Error => ClaudeCallOutcome.Error,
        _ => null,
    };

    [GeneratedRegex(@"\d+\.\d+(\.\d+)?")]
    private static partial Regex VersionPattern();
}
