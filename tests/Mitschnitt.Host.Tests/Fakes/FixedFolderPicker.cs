using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Host.Tests.Fakes;

/// <summary>Ordnerdialog, der immer denselben Ordner liefert.</summary>
public sealed class FixedFolderPicker(string? folder) : IFolderPicker
{
    public List<string> Titles { get; } = [];

    public Task<string?> PickFolderAsync(string title, CancellationToken cancellationToken)
    {
        Titles.Add(title);
        return Task.FromResult(folder);
    }
}
