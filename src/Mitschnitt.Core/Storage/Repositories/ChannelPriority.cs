namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Wichtigkeit eines Kanals (<c>channels.priority</c>); Wirkung in <c>ChannelPriorities</c>.</summary>
public enum ChannelPriority
{
    /// <summary>Weniger wichtig: nur Kurzmeldungen.</summary>
    Low,

    /// <summary>Normal.</summary>
    Normal,

    /// <summary>Wichtig.</summary>
    High,
}
