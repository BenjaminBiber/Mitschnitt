using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Onboarding;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>onboarding.state</c>: Stand der Ersteinrichtung zum Vorbelegen des Assistenten.</summary>
public sealed class OnboardingStateHandler(OnboardingService onboarding) : IBridgeHandler
{
    public string Type => "onboarding.state";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(onboarding.State());
    }
}
