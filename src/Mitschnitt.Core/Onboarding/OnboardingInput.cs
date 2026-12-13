namespace Mitschnitt.Core.Onboarding;

/// <summary>Eingaben von <c>onboarding.complete</c>.</summary>
public sealed record OnboardingInput
{
    /// <summary>Claude-Konto: <c>standard</c> oder MCACC-Profil.</summary>
    public string? ClaudeProfile { get; init; }

    /// <summary>Sprachdienst: <c>elevenlabs</c> oder <c>windows</c>; null behält die Einstellung.</summary>
    public string? SpeechProvider { get; init; }

    /// <summary>Neuer ElevenLabs-Schlüssel; null oder leer lässt den hinterlegten unverändert.</summary>
    public string? ElevenLabsKey { get; init; }

    /// <summary>Ausgabeordner; null oder leer heißt kein Export.</summary>
    public string? OutputFolder { get; init; }
}
