using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Platform.MacOS;

/// <summary>Zeigt eine Datei im Finder (<c>open -R</c>); einen Ordner oder eine fehlende Datei als Ordner (<c>open</c>).</summary>
public sealed class MacFileRevealer(IProcessRunner runner) : IFileRevealer
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    /// <summary>Argumente für <c>/usr/bin/open</c>.</summary>
    public static IReadOnlyList<string> ArgumentsFor(string path, bool fileExists, string? directory) =>
        fileExists ? ["-R", path] : [directory ?? path];

    /// <inheritdoc />
    public void Reveal(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var full = Path.GetFullPath(path);
        var directory = Directory.Exists(full) ? full : Path.GetDirectoryName(full);
        var run = runner.Run("/usr/bin/open", ArgumentsFor(full, File.Exists(full), directory), null, _timeout);
        if (!run.Succeeded)
        {
            throw new InvalidOperationException($"Der Finder ließ sich nicht öffnen (open endete mit {run.ExitCode}).");
        }
    }
}
