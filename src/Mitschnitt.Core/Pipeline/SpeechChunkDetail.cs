using System.Globalization;
using System.Text.Json;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Pipeline;

/// <summary>
/// Kurzbeschreibung eines vertonten Abschnitts (<c>SPEECH</c>/<c>chunk:&lt;n&gt;</c>) für die Laufansicht: Zeichen,
/// Dauer, Stimme. Ein Abschnitt, der für seine Zeichen viel zu lang klingt, wird markiert; das deutet darauf hin, dass der
/// Sprachdienst Text wiederholt oder Eigenes gesprochen hat (Issue #6).
/// </summary>
public static class SpeechChunkDetail
{
    /// <summary>Ab so vielen Sekunden je Zeichen gilt ein Abschnitt als auffällig lang (unter ca. 8 Zeichen/s; üblich sind 14–16).</summary>
    public const double SuspiciousSecondsPerChar = 0.12;

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    /// <summary>Text wie „1.843 Zeichen · 2:05 · ElevenLabs“; null für andere Elemente oder ohne Messwerte.</summary>
    public static string? Describe(string step, string itemKey, string? output)
    {
        if (step != PipelineSteps.Speech || !itemKey.StartsWith("chunk:", StringComparison.Ordinal) || string.IsNullOrEmpty(output))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(output);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("chars", out var c) || !c.TryGetInt32(out var chars)
                || !root.TryGetProperty("seconds", out var s) || !s.TryGetDouble(out var seconds))
            {
                return null;
            }

            var total = (int)Math.Round(seconds, MidpointRounding.AwayFromZero);
            var parts = new List<string>
            {
                $"{chars.ToString("N0", German)} Zeichen",
                $"{total / 60}:{(total % 60).ToString("00", CultureInfo.InvariantCulture)}",
            };
            if (root.TryGetProperty("voice", out var v) && v.ValueKind == JsonValueKind.String)
            {
                parts.Add(v.GetString() == DbValue.FromEnum(AudioVoice.Elevenlabs) ? "ElevenLabs" : "Windows-Stimme");
            }

            if (chars > 0 && seconds / chars > SuspiciousSecondsPerChar)
            {
                parts.Add("auffällig lang");
            }

            return string.Join(" · ", parts);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
