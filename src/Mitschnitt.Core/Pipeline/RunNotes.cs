using System.Text.Json;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

/// <summary>Hinweise eines Laufs als JSON-Liste in <c>runs.notes</c>; jede Änderung wird sofort gespeichert, gleiche Hinweise nur einmal.</summary>
public sealed class RunNotes
{
    private readonly RunRepository _runs;
    private readonly long _runId;
    private readonly List<string> _items;
    private readonly Lock _gate = new();

    /// <summary>Liest die Hinweise aus <paramref name="json"/>; ungültiges JSON zählt als leere Liste.</summary>
    public RunNotes(RunRepository runs, long runId, string? json)
    {
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
        _runId = runId;
        _items = Parse(json);
    }

    /// <summary>Alle Hinweise in Reihenfolge.</summary>
    public IReadOnlyList<string> Items
    {
        get
        {
            lock (_gate)
            {
                return [.. _items];
            }
        }
    }

    /// <summary>Fügt einen Hinweis hinzu und speichert die Liste.</summary>
    public void Add(string note)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(note);
        lock (_gate)
        {
            if (_items.Contains(note))
            {
                return;
            }

            _items.Add(note);
            _runs.SetNotes(_runId, JsonSerializer.Serialize(_items));
        }
    }

    /// <summary>Liest die Hinweise aus <c>runs.notes</c>; ungültiges JSON zählt als leere Liste.</summary>
    public static IReadOnlyList<string> Read(string? json) => Parse(json);

    private static List<string> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
