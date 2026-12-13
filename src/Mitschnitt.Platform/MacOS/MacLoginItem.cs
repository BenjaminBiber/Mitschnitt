using Microsoft.Extensions.Logging;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Platform.MacOS;

/// <summary>
/// Autostart als plist in <c>~/Library/LaunchAgents</c>; launchd liest sie bei der nächsten Anmeldung, jetzt wird
/// nichts geladen. macOS zeigt den Eintrag unter Systemeinstellungen › Allgemein › Anmeldeobjekte. Ohne
/// <paramref name="executablePath"/> (Entwicklungsbuild, eigener Datenordner, vorübergehender Ort) wird nichts angefasst.
/// </summary>
public sealed class MacLoginItem(string launchAgentsDir, string? executablePath, ILogger<MacLoginItem> logger) : ILoginItem
{
    /// <summary>Ordner der LaunchAgents des Nutzers.</summary>
    public static string UserLaunchAgents =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents");

    /// <summary>Pfad der plist.</summary>
    public string PlistPath => Path.Combine(launchAgentsDir, LaunchAgentPlist.Label + ".plist");

    /// <summary>
    /// Programmdatei für den LaunchAgent: nur eine installierte App aus einem <c>.app</c>-Bündel, nicht unter App
    /// Translocation, nicht im Entwicklungsbuild und nicht mit eigenem Datenordner (die echte Anmeldung bleibt dann unberührt).
    /// </summary>
    public static string? ExecutableFor(string? processPath, bool isDebugBuild, bool customDataFolder)
    {
        if (isDebugBuild || customDataFolder || string.IsNullOrEmpty(processPath))
        {
            return null;
        }

        if (processPath.Contains("/AppTranslocation/", StringComparison.Ordinal)
            || !processPath.Contains(".app/Contents/MacOS/", StringComparison.Ordinal))
        {
            return null;
        }

        return processPath;
    }

    /// <inheritdoc />
    public void Apply(bool enabled)
    {
        if (executablePath is null)
        {
            logger.LogDebug("Autostart ({Enabled}) nicht angewandt: kein installiertes Bündel.", enabled);
            return;
        }

        if (!enabled)
        {
            if (File.Exists(PlistPath))
            {
                File.Delete(PlistPath);
                logger.LogInformation("Autostart entfernt ({Path}).", PlistPath);
            }

            return;
        }

        var content = LaunchAgentPlist.For(LaunchAgentPlist.Label, executablePath);
        if (File.Exists(PlistPath) && File.ReadAllText(PlistPath) == content)
        {
            return;
        }

        Directory.CreateDirectory(launchAgentsDir);
        var temp = PlistPath + ".tmp";
        File.WriteAllText(temp, content);
        File.Move(temp, PlistPath, overwrite: true);
        logger.LogInformation("Autostart eingerichtet ({Path}).", PlistPath);
    }
}
