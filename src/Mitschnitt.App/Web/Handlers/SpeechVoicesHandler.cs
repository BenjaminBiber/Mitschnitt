using System.Text.Json;
using Mitschnitt.App.Platform;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Speech;

namespace Mitschnitt.App.Web.Handlers;

/// <summary>Bridge-Anfrage <c>speech.voices</c>: installierte deutsche Windows-Stimmen und ob ElevenLabs eingerichtet ist.</summary>
public sealed class SpeechVoicesHandler(ISecretStore secrets) : IBridgeHandler
{
    public string Type => "speech.voices";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var windows = WindowsSpeechSynthesizer.GermanVoices()
            .Select(v => new { v.Id, Name = v.DisplayName, v.Language })
            .ToList();
        return Task.FromResult<object?>(new
        {
            Windows = windows,
            ElevenLabsConfigured = secrets.Has(ElevenLabsDialogSynthesizer.SecretService),
        });
    }
}
