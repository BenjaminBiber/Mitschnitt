using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Host.Tests.Fakes;

/// <summary>Merkt sich Ereignisse an die Oberfläche.</summary>
public sealed class RecordingUiEvents : IUiEvents
{
    public List<(string Type, object? Payload)> Posted { get; } = [];

    public void Post(string type, object? payload) => Posted.Add((type, payload));
}
