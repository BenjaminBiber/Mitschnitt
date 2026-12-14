namespace Mitschnitt.Core.Sources;

/// <summary>Sperre für die Oberfläche; Art als Spaltentext, z. B. <c>DOMAIN</c>.</summary>
public sealed record SourceBlockView
{
    /// <summary>ID.</summary>
    public required long Id { get; init; }

    /// <summary>Art: <c>DOMAIN</c>, <c>X_ACCOUNT</c>, <c>SUBREDDIT</c> oder <c>GITHUB_OWNER</c>.</summary>
    public required string Kind { get; init; }

    /// <summary>Normalisierter Wert.</summary>
    public required string Value { get; init; }

    /// <summary>Angelegt.</summary>
    public required DateTimeOffset CreatedAt { get; init; }
}
