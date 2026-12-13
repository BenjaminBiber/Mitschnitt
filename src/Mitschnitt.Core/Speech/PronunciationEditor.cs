using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Speech;

/// <summary>
/// Bridge-Anfragen <c>pronunciations.list|add|update|delete</c>: pflegt die Aussprache-Liste (data-model.md › pronunciations).
/// Begriffe sind eindeutig mit Groß-/Kleinschreibung.
/// </summary>
public sealed class PronunciationEditor(PronunciationRepository repository)
{
    /// <summary>Höchstlänge von Begriff und Sprechform.</summary>
    public const int MaxLength = 100;

    private readonly Lock _lock = new();

    /// <summary>Alle Einträge nach Begriff.</summary>
    public IReadOnlyList<Pronunciation> List() => repository.List();

    /// <summary>Legt <c>{term, spoken, enabled?}</c> an.</summary>
    /// <exception cref="BridgeException"><c>VALIDATION</c> bei leeren oder zu langen Feldern, <c>CONFLICT</c> bei doppeltem Begriff.</exception>
    public Pronunciation Add(JsonElement? payload)
    {
        var entry = Read(payload, id: 0, enabledFallback: true);
        lock (_lock)
        {
            EnsureUnique(entry);
            return entry with { Id = repository.Add(entry) };
        }
    }

    /// <summary>Ändert <c>{id, term, spoken, enabled?}</c>; ohne <c>enabled</c> bleibt der Schalter, wie er war.</summary>
    /// <exception cref="BridgeException">Wie <see cref="Add"/>; <c>NOT_FOUND</c> bei unbekannter ID.</exception>
    public Pronunciation Update(JsonElement? payload)
    {
        var id = BridgePayload.RequireId(payload);
        lock (_lock)
        {
            var current = repository.Get(id) ?? throw NotFound();
            var entry = Read(payload, id, current.Enabled);
            EnsureUnique(entry);
            return repository.Update(entry) ? entry : throw NotFound();
        }
    }

    /// <summary>Löscht <c>{id}</c>.</summary>
    /// <exception cref="BridgeException"><c>NOT_FOUND</c> bei unbekannter ID.</exception>
    public long Delete(JsonElement? payload)
    {
        var id = BridgePayload.RequireId(payload);
        return repository.Delete(id) ? id : throw NotFound();
    }

    private static Pronunciation Read(JsonElement? payload, long id, bool enabledFallback) => new()
    {
        Id = id,
        Term = BridgePayload.RequireString(payload, "term", MaxLength),
        Spoken = BridgePayload.RequireString(payload, "spoken", MaxLength),
        Enabled = BridgePayload.OptionalBool(payload, "enabled", enabledFallback),
    };

    private void EnsureUnique(Pronunciation entry)
    {
        if (repository.List().Any(p => p.Id != entry.Id && string.Equals(p.Term, entry.Term, StringComparison.Ordinal)))
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, $"Für „{entry.Term}“ gibt es schon eine Aussprache.");
        }
    }

    private static BridgeException NotFound() => new(BridgeErrorCodes.NotFound, "Diese Aussprache gibt es nicht mehr.");
}
