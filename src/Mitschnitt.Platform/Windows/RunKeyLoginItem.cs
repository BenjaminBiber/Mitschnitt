using Mitschnitt.Core.Hosting;
using Mitschnitt.Host.Abstractions;

namespace Mitschnitt.Platform.Windows;

/// <summary>Autostart unter Windows über den Run-Schlüssel (<see cref="AutostartService"/>).</summary>
public sealed class RunKeyLoginItem(AutostartService autostart) : ILoginItem
{
    /// <inheritdoc />
    public void Apply(bool enabled) => autostart.Apply(enabled);
}
