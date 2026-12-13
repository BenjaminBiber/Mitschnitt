using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Host.Tests.Fakes;

/// <summary>Merkt sich, was gezeigt werden sollte.</summary>
public sealed class RecordingFileRevealer : IFileRevealer
{
    public List<string> Revealed { get; } = [];

    public void Reveal(string path) => Revealed.Add(path);
}
