using System.Text.Json;
using NewsPlug.Core.Bridge;
using NewsPlug.Core.Claude;
using NewsPlug.Core.Settings;

namespace NewsPlug.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>claude.profiles</c>: Standard-Login und MCACC-Profile samt gewähltem Konto.</summary>
public sealed class ClaudeProfilesHandler(ClaudeCheckService claude, SettingsStore settings) : IBridgeHandler
{
    public string Type => "claude.profiles";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        return Task.FromResult<object?>(new { Items = claude.Profiles(), Selected = settings.Load().Claude.Profile });
    }
}
