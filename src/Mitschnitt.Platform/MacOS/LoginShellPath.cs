using Microsoft.Extensions.Logging;
using Mitschnitt.Core.Claude;

namespace Mitschnitt.Platform.MacOS;

/// <summary>
/// PATH der Login-Shell des Nutzers. Eine App aus dem Finder oder einem LaunchAgent bekommt nur
/// <c>/usr/bin:/bin:/usr/sbin:/sbin</c>; <c>claude</c> und dessen <c>node</c> liegen aber oft unter Homebrew,
/// <c>~/.local/bin</c> oder einem Versionsverwalter. Einmal gelesen, mit Frist; Fehler ergeben eine leere Liste.
/// </summary>
public sealed class LoginShellPath(IProcessRunner runner, ILogger<LoginShellPath> logger) : IClaudePathSource
{
    private const string Begin = "__MITSCHNITT_PATH_BEGIN__";
    private const string End = "__MITSCHNITT_PATH_END__";
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(5);
    private readonly Lazy<IReadOnlyList<string>> _directories = new(() => Read(runner, logger));

    /// <inheritdoc />
    public IReadOnlyList<string> Directories() => _directories.Value;

    /// <summary>Argumente für die Shell: Login-Shell, die PATH zwischen Markierungen ausgibt.</summary>
    public static IReadOnlyList<string> Arguments { get; } = ["-l", "-c", $"printf '{Begin}%s{End}' \"$PATH\""];

    /// <summary>Shell des Nutzers; ohne <c>SHELL</c> (LaunchAgent) die zsh.</summary>
    public static string ShellFor(string? shellVariable) =>
        !string.IsNullOrWhiteSpace(shellVariable) && Path.IsPathRooted(shellVariable) ? shellVariable : "/bin/zsh";

    /// <summary>Verzeichnisse aus der Ausgabe; Ausgaben der Anmeldeskripte drumherum werden übergangen.</summary>
    public static IReadOnlyList<string> Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var start = output.LastIndexOf(Begin, StringComparison.Ordinal);
        var end = start < 0 ? -1 : output.IndexOf(End, start, StringComparison.Ordinal);
        if (start < 0 || end < 0)
        {
            return [];
        }

        var path = output[(start + Begin.Length)..end];
        return path.Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(Path.IsPathRooted)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private static IReadOnlyList<string> Read(IProcessRunner runner, ILogger logger)
    {
        var shell = ShellFor(Environment.GetEnvironmentVariable("SHELL"));
        try
        {
            var run = runner.Run(shell, Arguments, null, _timeout);
            var directories = run.TimedOut ? [] : Parse(run.StdOut);
            logger.LogInformation("PATH der Login-Shell {Shell}: {Count} Verzeichnisse.", shell, directories.Count);
            return directories;
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException)
        {
            logger.LogWarning(ex, "PATH der Login-Shell {Shell} nicht lesbar.", shell);
            return [];
        }
    }
}
