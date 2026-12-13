using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Storage;

/// <summary>
/// Räumt alte Daten auf (spec.md › FR-046): Fundstücke werden <see cref="FindingRetention"/> nach dem ersten Sehen gelöscht,
/// sofern sie nicht an eine Folge gebunden sind; Arbeitsordner der <c>claude</c>-Aufrufe (<c>work\&lt;lauf&gt;</c>) verschwinden
/// nach einem erfolgreichen Lauf sofort und nach einem Fehler nach <see cref="FailedWorkRetention"/>. Ordner aktiver Läufe
/// bleiben stehen. Andere Ordner unter dem Arbeitsordner (<c>brief</c>, <c>claude-check</c>) gehören nicht zu einem Lauf und
/// werden nicht angefasst.
/// </summary>
public sealed class RetentionService
{
    /// <summary>Wie lange Fundstücke ohne Folgenbezug aufbewahrt werden.</summary>
    public static readonly TimeSpan FindingRetention = TimeSpan.FromDays(90);

    /// <summary>Wie lange Arbeitsordner nach einem Fehler (und ohne bekannten Lauf) aufbewahrt werden.</summary>
    public static readonly TimeSpan FailedWorkRetention = TimeSpan.FromDays(7);

    private readonly FindingRepository _findings;
    private readonly RunRepository _runs;
    private readonly string _workRoot;
    private readonly TimeProvider _time;
    private readonly ILogger<RetentionService> _logger;

    /// <summary>Erstellt den Dienst; <paramref name="workRoot"/> ist <c>AppPaths.Work</c>.</summary>
    public RetentionService(
        FindingRepository findings,
        RunRepository runs,
        string workRoot,
        TimeProvider? time = null,
        ILogger<RetentionService>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(findings);
        ArgumentNullException.ThrowIfNull(runs);
        ArgumentException.ThrowIfNullOrWhiteSpace(workRoot);
        _findings = findings;
        _runs = runs;
        _workRoot = workRoot;
        _time = time ?? TimeProvider.System;
        _logger = logger ?? NullLogger<RetentionService>.Instance;
    }

    /// <summary>Führt beide Aufräumregeln einmal aus.</summary>
    public RetentionResult Sweep()
    {
        var now = _time.GetUtcNow();
        var findings = _findings.DeleteOlderThan(now - FindingRetention);
        var folders = DeleteWorkFolders(now);
        if (findings > 0 || folders > 0)
        {
            _logger.LogInformation("Aufgeräumt: {Findings} Fundstücke, {Folders} Arbeitsordner.", findings, folders);
        }

        return new RetentionResult(findings, folders);
    }

    private int DeleteWorkFolders(DateTimeOffset now)
    {
        if (!Directory.Exists(_workRoot))
        {
            return 0;
        }

        var deleted = 0;
        foreach (var directory in Directory.EnumerateDirectories(_workRoot))
        {
            var name = Path.GetFileName(directory);
            if (!long.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out var runId))
            {
                continue;
            }

            if (IsRemovable(runId, directory, now) && TryDelete(directory))
            {
                deleted++;
            }
        }

        return deleted;
    }

    private bool IsRemovable(long runId, string directory, DateTimeOffset now)
    {
        var failedBefore = now - FailedWorkRetention;
        var run = _runs.Get(runId);
        if (run is null)
        {
            return Directory.GetLastWriteTimeUtc(directory) <= failedBefore.UtcDateTime;
        }

        return run.Status switch
        {
            RunStatus.Succeeded or RunStatus.Partial or RunStatus.Nothing => true,
            RunStatus.Failed or RunStatus.Blocked => (run.FinishedAt ?? run.StartedAt) <= failedBefore,
            _ => false,
        };
    }

    private bool TryDelete(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Arbeitsordner {Directory} konnte nicht gelöscht werden.", directory);
            return false;
        }
    }
}
