using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Pipeline.Steps;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tips;

/// <summary>
/// Tipps des Nutzers (data-model.md › Tipp): anlegen nur mit absoluter http(s)-Adresse, löschen nur solange
/// <c>OPEN</c>. Den nächsten Lauf übernimmt <c>MERGE</c>; <c>ANALYZE</c> lehnt mit Grund ab, eine fertige Folge
/// markiert ihre Tipps über <see cref="MarkTaken"/> als <c>TAKEN</c>.
/// </summary>
public sealed class TipService(TipRepository tips, FindingRepository findings, TimeProvider? time = null)
{
    /// <summary>Längste erlaubte Adresse.</summary>
    public const int MaxUrlLength = 2000;

    /// <summary>Längste erlaubte Notiz.</summary>
    public const int MaxNoteLength = 500;

    private readonly TipRepository _tips = tips ?? throw new ArgumentNullException(nameof(tips));
    private readonly FindingRepository _findings = findings ?? throw new ArgumentNullException(nameof(findings));
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>Alle Tipps, neueste zuerst.</summary>
    public IReadOnlyList<Tip> List() => _tips.List();

    /// <summary>Legt einen offenen Tipp an.</summary>
    /// <exception cref="BridgeException"><c>VALIDATION</c> bei fehlender, relativer oder nicht-http(s)-Adresse oder zu langer Notiz.</exception>
    public Tip Add(string? url, string? note)
    {
        var cleanUrl = ValidateUrl(url);
        var cleanNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (cleanNote is { Length: > MaxNoteLength })
        {
            throw new BridgeException(BridgeErrorCodes.Validation, $"Die Notiz darf höchstens {MaxNoteLength} Zeichen lang sein.");
        }

        var tip = new Tip { Url = cleanUrl, Note = cleanNote, CreatedAt = _time.GetUtcNow() };
        return tip with { Id = _tips.Add(tip) };
    }

    /// <summary>Löscht einen offenen Tipp.</summary>
    /// <exception cref="BridgeException"><c>NOT_FOUND</c>, <c>CONFLICT</c> wenn er schon übernommen oder abgelehnt ist.</exception>
    public void Delete(long id)
    {
        var tip = _tips.Get(id) ?? throw new BridgeException(BridgeErrorCodes.NotFound, "Diesen Tipp gibt es nicht mehr.");
        if (tip.Status != TipStatus.Open || !_tips.DeleteOpen(id))
        {
            throw new BridgeException(BridgeErrorCodes.Conflict, "Nur offene Tipps lassen sich löschen.");
        }
    }

    /// <summary>Markiert die offenen Tipps hinter den Kandidaten einer Folge als <c>TAKEN</c>.</summary>
    /// <returns>Anzahl der übernommenen Tipps.</returns>
    public int MarkTaken(long episodeId, IEnumerable<long> candidateIds)
    {
        ArgumentNullException.ThrowIfNull(candidateIds);
        var taken = 0;
        foreach (var candidateId in candidateIds.Distinct())
        {
            foreach (var finding in _findings.ListByCandidate(candidateId))
            {
                if (MergeStep.TryParseTipExternalId(finding.ExternalId, out var tipId) && _tips.MarkTaken(tipId, episodeId))
                {
                    taken++;
                }
            }
        }

        return taken;
    }

    /// <summary>Prüft eine Tipp-Adresse: absolut, Schema http oder https, mit Host.</summary>
    /// <exception cref="BridgeException"><c>VALIDATION</c>, wenn die Adresse ungültig ist.</exception>
    public static string ValidateUrl(string? url)
    {
        var text = url?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            throw new BridgeException(BridgeErrorCodes.Validation, "Bitte eine Adresse angeben.");
        }

        if (text.Length > MaxUrlLength
            || !Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https")
            || string.IsNullOrEmpty(uri.Host))
        {
            throw new BridgeException(BridgeErrorCodes.Validation, "Die Adresse muss mit http:// oder https:// beginnen und vollständig sein.");
        }

        return text;
    }
}
