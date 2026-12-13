namespace Mitschnitt.Core.Settings;

/// <summary>Grenzen für die X-API.</summary>
public sealed record XApiSettings
{
    /// <summary>Höchstzahl Posts je Quelle (5–100).</summary>
    public int MaxPostsPerSource { get; init; } = 50;

    /// <summary>Höchstzahl Posts je Lauf (5–1000).</summary>
    public int MaxPostsPerRun { get; init; } = 200;
}
