namespace Mitschnitt.Core.Claude;

/// <summary>
/// Sucht das <c>claude</c>-Programm: Einstellung, dann <c>PATH</c>, dann die üblichen Installationsorte des Systems.
/// Windows: <c>%USERPROFILE%\.local\bin</c>, <c>%APPDATA%\npm</c> mit <c>claude.exe</c>/<c>claude.cmd</c>.
/// macOS/Linux: <c>~/.local/bin</c>, <c>~/.claude/local</c>, <c>/opt/homebrew/bin</c>, <c>/usr/local/bin</c> mit
/// <c>claude</c>; dazu Ordner, die der Aufrufer zusätzlich kennt (etwa den <c>PATH</c> der Anmelde-Shell).
/// </summary>
public sealed class ClaudeExecutableLocator
{
    private static readonly string[] _windowsFileNames = ["claude.exe", "claude.cmd", "claude"];
    private static readonly string[] _unixFileNames = ["claude"];
    private static readonly string[] _unixSystemDirectories = ["/opt/homebrew/bin", "/usr/local/bin"];

    private readonly Func<string, string?> _getEnvironmentVariable;
    private readonly Func<string, bool> _fileExists;
    private readonly bool _isWindows;
    private readonly Func<IEnumerable<string>> _extraDirectories;

    /// <summary>Erzeugt den Sucher mit echter Umgebung und echtem Dateisystem.</summary>
    public ClaudeExecutableLocator()
        : this(Environment.GetEnvironmentVariable, File.Exists, OperatingSystem.IsWindows())
    {
    }

    /// <summary>Erzeugt den Sucher mit echter Umgebung und zusätzlichen Suchordnern, die nach den festen kommen.</summary>
    public ClaudeExecutableLocator(Func<IEnumerable<string>> extraDirectories)
        : this(Environment.GetEnvironmentVariable, File.Exists, OperatingSystem.IsWindows(), extraDirectories)
    {
    }

    /// <summary>Erzeugt den Sucher mit austauschbarer Umgebung, Dateiprüfung und Systemart (Tests).</summary>
    public ClaudeExecutableLocator(
        Func<string, string?> getEnvironmentVariable,
        Func<string, bool> fileExists,
        bool isWindows,
        Func<IEnumerable<string>>? extraDirectories = null)
    {
        _getEnvironmentVariable = getEnvironmentVariable;
        _fileExists = fileExists;
        _isWindows = isWindows;
        _extraDirectories = extraDirectories ?? (() => []);
    }

    /// <summary>Liefert den Pfad zu <c>claude</c> oder <c>null</c>, wenn nicht gefunden.</summary>
    public string? Locate(string? configuredPath = null)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            return _fileExists(configuredPath) ? configuredPath : null;
        }

        var fileNames = _isWindows ? _windowsFileNames : _unixFileNames;
        foreach (var directory in SearchDirectories().Distinct(StringComparer.Ordinal))
        {
            foreach (var fileName in fileNames)
            {
                var candidate = Path.Combine(directory, fileName);
                if (_fileExists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private IEnumerable<string> SearchDirectories()
    {
        var separator = _isWindows ? ';' : ':';
        var path = _getEnvironmentVariable("PATH") ?? "";
        foreach (var directory in path.Split(separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            yield return directory.Trim('"');
        }

        if (_isWindows)
        {
            var userProfile = _getEnvironmentVariable("USERPROFILE");
            if (!string.IsNullOrEmpty(userProfile))
            {
                yield return Path.Combine(userProfile, ".local", "bin");
            }

            var appData = _getEnvironmentVariable("APPDATA");
            if (!string.IsNullOrEmpty(appData))
            {
                yield return Path.Combine(appData, "npm");
            }

            yield break;
        }

        var home = _getEnvironmentVariable("HOME");
        if (!string.IsNullOrEmpty(home))
        {
            yield return Path.Combine(home, ".local", "bin");
            yield return Path.Combine(home, ".claude", "local");
        }

        foreach (var directory in _unixSystemDirectories)
        {
            yield return directory;
        }

        foreach (var directory in _extraDirectories())
        {
            if (!string.IsNullOrWhiteSpace(directory))
            {
                yield return directory;
            }
        }
    }
}
