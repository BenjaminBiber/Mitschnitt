using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>Standardfilter: lässt jeden Vorschlag durch.</summary>
public sealed class AllowAllSourceSuggestions : ISourceSuggestionFilter
{
    /// <summary>Gemeinsame Instanz.</summary>
    public static AllowAllSourceSuggestions Instance { get; } = new();

    /// <inheritdoc />
    public bool Allows(SourceType type, string normalizedValue) => true;
}
