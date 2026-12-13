namespace Mitschnitt.Core.Onboarding;

/// <summary>Antwort von <c>onboarding.state</c>: alles, was der Assistent zum Vorbelegen und Prüfen braucht.</summary>
public sealed record OnboardingState
{
    /// <summary>Ersteinrichtung abgeschlossen.</summary>
    public required bool Completed { get; init; }

    /// <summary>Mindestzahl ausgewählter Themen.</summary>
    public required int MinInterests { get; init; }

    /// <summary>Zahl der ausgewählten Themen.</summary>
    public required int SelectedInterests { get; init; }

    /// <summary>Gewähltes Claude-Konto (<c>standard</c> oder MCACC-Profil).</summary>
    public required string ClaudeProfile { get; init; }

    /// <summary>Quellen je Typ.</summary>
    public required IReadOnlyList<OnboardingSourceGroup> Sources { get; init; }

    /// <summary>Zahl der eingetragenen Projekte.</summary>
    public required int Projects { get; init; }

    /// <summary>Sprachdienst: <c>elevenlabs</c> oder <c>windows</c>.</summary>
    public required string SpeechProvider { get; init; }

    /// <summary>Ein ElevenLabs-Schlüssel ist hinterlegt (der Wert selbst geht nie über die Bridge).</summary>
    public required bool ElevenLabsConfigured { get; init; }

    /// <summary>Ausgabeordner oder null.</summary>
    public string? OutputFolder { get; init; }
}
