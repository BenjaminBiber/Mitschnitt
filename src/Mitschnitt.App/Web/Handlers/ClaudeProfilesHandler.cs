using System.Text.Json;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Claude;
using Mitschnitt.Core.Settings;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>claude.profiles</c>: Standard-Login und MCACC-Profile samt gewähltem Konto.</summary>
public sealed class ClaudeProfilesHandler(ClaudeCheckService claude, SettingsStore settings) : IBridgeHandler
{
    public string Type => "claude.profiles";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Items = claude.Profiles(), Selected = settings.Load().Claude.Profile });
    }
}
