namespace Mitschnitt.Core.Claude;

/// <summary>Findet Standard-Login und MCACC-Profile unter <c>~/.mcacc/profiles/*/claude</c>.</summary>
public sealed class ClaudeProfileLocator
{
    private readonly string _userProfileDirectory;

    /// <summary>Erzeugt den Sucher für das Benutzerverzeichnis des aktuellen Nutzers.</summary>
    public ClaudeProfileLocator()
        : this(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))
    {
    }

    /// <summary>Erzeugt den Sucher für ein bestimmtes Benutzerverzeichnis (Tests).</summary>
    public ClaudeProfileLocator(string userProfileDirectory)
    {
        _userProfileDirectory = userProfileDirectory;
    }

    /// <summary>Standard-Login zuerst, danach MCACC-Profile nach Namen sortiert.</summary>
    public IReadOnlyList<ClaudeProfile> FindProfiles()
    {
        var profiles = new List<ClaudeProfile> { ClaudeProfile.Standard };
        var root = Path.Combine(_userProfileDirectory, ".mcacc", "profiles");
        if (!Directory.Exists(root))
        {
            return profiles;
        }

        profiles.AddRange(Directory.EnumerateDirectories(root)
            .Select(directory => new { Name = Path.GetFileName(directory), Config = Path.Combine(directory, "claude") })
            .Where(p => Directory.Exists(p.Config))
            .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
            .Select(p => new ClaudeProfile(p.Name, p.Config)));
        return profiles;
    }
}
