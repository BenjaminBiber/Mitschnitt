namespace Mitschnitt.Core.Speech;

/// <summary>Eine Stimme aus dem ElevenLabs-Konto des Nutzers.</summary>
/// <param name="Id">Voice-ID, wie sie in <c>speech.voiceA</c>/<c>voiceB</c> steht.</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="Details">Kurzbeschreibung aus den Angaben des Dienstes (z. B. „weiblich · jung · deutsch“) oder null.</param>
/// <param name="Category">Herkunft laut Dienst, z. B. <c>premade</c>, <c>cloned</c>, <c>generated</c>, <c>professional</c>.</param>
public sealed record ElevenLabsVoice(string Id, string Name, string? Details, string? Category);
