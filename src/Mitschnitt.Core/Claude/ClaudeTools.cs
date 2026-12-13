namespace Mitschnitt.Core.Claude;

/// <summary>Werkzeug-Freigabe eines Claude-Aufrufs (contracts/claude-aufruf.md).</summary>
public enum ClaudeTools
{
    /// <summary>Keine Werkzeuge.</summary>
    None,

    /// <summary><c>WebSearch,WebFetch</c>.</summary>
    Web,

    /// <summary><c>Read,Glob,Grep</c> im Arbeitsordner.</summary>
    ReadOnlyFiles,
}
