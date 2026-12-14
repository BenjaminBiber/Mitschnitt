using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Sperrliste für die Oberfläche: ansehen, hinzufügen (auch für eine bestehende Quelle) und aufheben.
/// Fehler sind <see cref="BridgeException"/> (VALIDATION, NOT_FOUND, CONFLICT).
/// </summary>
public sealed class SourceBlockCatalog(SourceBlockRepository blocks, SourceRepository sources, TimeProvider? time = null)
{
    private readonly SourceBlockRepository _blocks = blocks ?? throw new ArgumentNullException(nameof(blocks));
    private readonly SourceRepository _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>Alle Sperren nach Art und Wert.</summary>
    public IReadOnlyList<SourceBlockView> List() => [.. _blocks.List().Select(ToView)];

    /// <summary>Aktueller Schnappschuss der Sperrliste.</summary>
    public SourceBlocklist Snapshot() => new(_blocks.List());

    /// <summary>Sperrt einen Wert; Dublette → <c>CONFLICT</c>.</summary>
    public SourceBlockView Add(string? kind, string? value)
    {
        var blockKind = SourceBlockNormalizer.ParseKind(kind);
        return Insert(blockKind, SourceBlockNormalizer.Normalize(blockKind, value));
    }

    /// <summary>Sperrt Konto bzw. Domain einer bestehenden Quelle (siehe <see cref="BlockFor"/>).</summary>
    public SourceBlockView AddForSource(long sourceId)
    {
        var source = _sources.Get(sourceId) ?? throw new BridgeException(BridgeErrorCodes.NotFound, "Diese Quelle gibt es nicht mehr.");
        var (kind, value) = BlockFor(source)
            ?? throw new BridgeException(BridgeErrorCodes.Validation, "Diese Quelle lässt sich nicht sperren; schalte sie aus oder lösche sie.");
        return Insert(kind, value);
    }

    /// <summary>Hebt eine Sperre auf.</summary>
    public void Remove(long id)
    {
        if (!_blocks.Delete(id))
        {
            throw new BridgeException(BridgeErrorCodes.NotFound, "Diese Sperre gibt es nicht mehr.");
        }
    }

    /// <summary>Hebt alle Sperren auf, die <paramref name="source"/> treffen, und gibt ihre Zahl zurück.</summary>
    public int RemoveMatching(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var removed = 0;
        while (Snapshot().Match(source) is { } block && _blocks.Delete(block.Id))
        {
            removed++;
        }

        return removed;
    }

    /// <summary>
    /// Was „Quelle sperren“ an einer Quelle sperrt: Subreddit, X-Konto oder Domain der Feed- bzw. Seitenadresse;
    /// null für Hacker News, Suchen und YouTube-Kanäle.
    /// </summary>
    public static (SourceBlockKind Kind, string Value)? BlockFor(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.Type switch
        {
            SourceType.Reddit => (SourceBlockKind.Subreddit, SourceBlockNormalizer.Normalize(SourceBlockKind.Subreddit, source.Value)),
            SourceType.XAccount => (SourceBlockKind.XAccount, SourceBlockNormalizer.Normalize(SourceBlockKind.XAccount, source.Value)),
            SourceType.Feed or SourceType.PageWatch when SourceBlockNormalizer.Domain(source.Value) is { } domain => (SourceBlockKind.Domain, domain),
            _ => null,
        };
    }

    private SourceBlockView Insert(SourceBlockKind kind, string value)
    {
        var block = new SourceBlock { Kind = kind, Value = value, CreatedAt = _time.GetUtcNow() };
        var id = _blocks.Add(block) ?? throw new BridgeException(BridgeErrorCodes.Conflict, "Das ist schon gesperrt.");
        return ToView(block with { Id = id });
    }

    private static SourceBlockView ToView(SourceBlock block) => new()
    {
        Id = block.Id,
        Kind = DbValue.FromEnum(block.Kind),
        Value = block.Value,
        CreatedAt = block.CreatedAt,
    };
}
