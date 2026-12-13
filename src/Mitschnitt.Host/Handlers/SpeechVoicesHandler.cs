using System.Text.Json;
using Mitschnitt.Core.Abstractions;
using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Speech;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Host.Handlers;

/// <summary>
/// Bridge-Anfrage <c>speech.voices</c>: installierte deutsche Stimmen des Systems (Feld <c>windows</c>, auf dem Mac
/// leer) und ob ElevenLabs eingerichtet ist.
/// </summary>
public sealed class SpeechVoicesHandler(ISecretStore secrets, ISystemVoice systemVoice) : IBridgeHandler
{
    public string Type => "speech.voices";

    public Task<object?> HandleAsync(JsonElement? payload, CancellationToken cancellationToken)
    {
        var windows = systemVoice.GermanVoices()
            .Select(v => new { v.Id, Name = v.DisplayName, v.Language })
            .ToList();
        return Task.FromResult<object?>(new
        {
            Windows = windows,
            ElevenLabsConfigured = secrets.Has(ElevenLabsDialogSynthesizer.SecretService),
        });
    }
}
