using Mitschnitt.Core.Claude;

namespace Mitschnitt.Core.Tests.Fakes;

/// <summary>
/// <see cref="IClaudeRunner"/> für Tests der Schritte: liefert zuerst die eingereihten Ergebnisse,
/// danach die Antwortfunktion, und hält alle Anfragen fest.
/// </summary>
public sealed class FakeClaudeRunner : IClaudeRunner
{
    private readonly Queue<ClaudeOutcome> _outcomes = new();
    private Func<ClaudeRequest, ClaudeOutcome>? _respond;

    /// <summary>Alle Anfragen in Reihenfolge.</summary>
    public List<ClaudeRequest> Requests { get; } = [];

    /// <summary>Erfolgreiches Ergebnis mit strukturiertem JSON.</summary>
    public static ClaudeOutcome Ok(string structuredJson) =>
        new() { Kind = ClaudeOutcomeKind.Ok, StructuredJson = structuredJson, RawResult = structuredJson };

    /// <summary>Fehlschlag der angegebenen Klasse.</summary>
    public static ClaudeOutcome Failure(ClaudeOutcomeKind kind, string? message = null) =>
        new() { Kind = kind, Message = message ?? kind.ToString() };

    /// <summary>Reiht Ergebnisse für die nächsten Aufrufe ein.</summary>
    public FakeClaudeRunner Enqueue(params ClaudeOutcome[] outcomes)
    {
        foreach (var outcome in outcomes)
        {
            _outcomes.Enqueue(outcome);
        }

        return this;
    }

    /// <summary>Antwort für alle Aufrufe, sobald die Warteschlange leer ist.</summary>
    public FakeClaudeRunner RespondWith(Func<ClaudeRequest, ClaudeOutcome> respond)
    {
        _respond = respond;
        return this;
    }

    public Task<ClaudeOutcome> RunAsync(ClaudeRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Requests.Add(request);
        if (_outcomes.TryDequeue(out var outcome))
        {
            return Task.FromResult(outcome);
        }

        return _respond is not null
            ? Task.FromResult(_respond(request))
            : throw new InvalidOperationException($"FakeClaudeRunner: kein Ergebnis für Schritt '{request.Step}' hinterlegt.");
    }
}
