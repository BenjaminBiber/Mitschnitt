using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Onboarding;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>
/// Bridge-Anfrage <c>onboarding.complete</c> <c>{claudeProfile, speechProvider, elevenLabsKey?, outputFolder?}</c>:
/// prüft mindestens 3 Themen, speichert die Eingaben und schließt die Ersteinrichtung ab.
/// </summary>
public sealed class OnboardingCompleteHandler(OnboardingService onboarding) : IBridgeHandler
{
    public string Type => "onboarding.complete";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var input = new OnboardingInput
        {
            ClaudeProfile = BridgePayload.OptionalString(payload, "claudeProfile"),
            SpeechProvider = BridgePayload.OptionalString(payload, "speechProvider"),
            ElevenLabsKey = BridgePayload.OptionalString(payload, "elevenLabsKey"),
            OutputFolder = BridgePayload.OptionalString(payload, "outputFolder"),
        };
        return Task.FromResult<object?>(onboarding.Complete(input));
    }
}
