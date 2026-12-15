using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Sources;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Channels;

/// <summary>Baut <see cref="ChannelScope"/> aus dem aktuellen Stand von Datenbank und Einstellungen.</summary>
public sealed class ChannelScopeFactory(
    ChannelRepository channels,
    SourceChannelRepository sourceChannels,
    SourceRepository sources,
    SettingsStore settings,
    SourceBlockRepository? blocks = null,
    TimeProvider? time = null)
{
    private readonly ChannelRepository _channels = channels ?? throw new ArgumentNullException(nameof(channels));
    private readonly SourceChannelRepository _sourceChannels = sourceChannels ?? throw new ArgumentNullException(nameof(sourceChannels));
    private readonly SourceRepository _sources = sources ?? throw new ArgumentNullException(nameof(sources));
    private readonly SettingsStore _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    /// <summary>Aktueller Stand.</summary>
    public ChannelScope Create() => new(
        _channels.List(), _sourceChannels.BySource(), _sources.List(), SourceBlocklist.Load(blocks), _settings.Load(), _time.GetUtcNow());
}
