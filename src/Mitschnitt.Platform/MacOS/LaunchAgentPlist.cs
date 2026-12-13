using System.Security;
using Mitschnitt.Core.Hosting;

namespace Mitschnitt.Platform.MacOS;

/// <summary>Der LaunchAgent, der Mitschnitt bei der Anmeldung ohne Fenster startet, nur in einer grafischen Sitzung (nach MCACC).</summary>
public static class LaunchAgentPlist
{
    /// <summary>Kennung des LaunchAgents, gleich der Bundle-ID.</summary>
    public const string Label = "de.benjaminbiber.mitschnitt";

    /// <summary>Inhalt der plist für <paramref name="executablePath"/>.</summary>
    public static string For(string label, string executablePath) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
        <plist version="1.0">
        <dict>
          <key>Label</key>
          <string>{SecurityElement.Escape(label)}</string>
          <key>ProgramArguments</key>
          <array>
            <string>{SecurityElement.Escape(executablePath)}</string>
            <string>{CommandLineOptions.BackgroundSwitch}</string>
          </array>
          <key>RunAtLoad</key>
          <true/>
          <key>LimitLoadToSessionType</key>
          <string>Aqua</string>
          <key>ProcessType</key>
          <string>Interactive</string>
        </dict>
        </plist>

        """.ReplaceLineEndings("\n");
}
