namespace Mitschnitt.Core.Claude;

/// <summary>Sucht das <c>claude</c>-Programm: Einstellung, dann <c>PATH</c>, <c>%USERPROFILE%\.local\bin</c>, <c>%APPDATA%\npm</c>.</summary>
public sealed class ClaudeExecutableLocator
{
    private static readonly string[] _fileNames = ["claude.exe", "claude.cmd", "claude"];

    private readonly Func<string, string?> _getEnvironmentVariable;
    private readonly Func<string, bool> _fileExists;

    /// <summary>Erzeugt den Sucher mit echter Umgebung und echtem Dateisystem.</summary>
    public ClaudeExecutableLocator()
        : this(Environment.GetEnvironmentVariable, File.Exists)
    {
    }

    /// <summary>Erzeugt den Sucher mit austauschbarer Umgebung und Dateiprüfung (Tests).</summary>
    public ClaudeExecutableLocator(Func<string, string?> getEnvironmentVariable, Func<string, bool> fileExists)
    {
        _getEnvironmentVariable = getEnvironmentVariable;
        _fileExists = fileExists;
    }

    /// <summary>Liefert den Pfad zu <c>claude</c> oder <c>null</c>, wenn nicht gefunden.</summary>
    public string? Locate(string? configuredPath = null)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            return _fileExists(configuredPath) ? configuredPath : null;
        }

        foreach (var directory in SearchDirectories())
        {
            foreach (var fileName in _fileNames)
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
        var path = _getEnvironmentVariable("PATH") ?? "";
        foreach (var directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            yield return directory.Trim('"');
        }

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
    }
}
