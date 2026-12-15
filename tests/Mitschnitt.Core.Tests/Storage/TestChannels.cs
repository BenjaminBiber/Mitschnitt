using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Settings;
using Mitschnitt.Core.Storage;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Storage;

/// <summary>Kurzformen rund um Themenkanäle für Tests.</summary>
internal static class TestChannels
{
    public static long AddChannel(
        this Database database, string name = "Testkanal", ChannelPriority priority = ChannelPriority.Normal, bool active = true,
        string? template = null, string? perspective = null) =>
        new ChannelRepository(database).Add(new Channel
        {
            Name = name, Priority = priority, Active = active, TemplateKey = template, Perspective = perspective,
            CreatedAt = DateTimeOffset.UnixEpoch,
        });

    public static ChannelScopeFactory Scopes(this Database database, SettingsStore settings, TimeProvider time) => new(
        new ChannelRepository(database), new SourceChannelRepository(database), new SourceRepository(database), settings,
        new SourceBlockRepository(database), time);
}
