using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Channels;

/// <summary>Wirkung der Wichtigkeit eines Kanals auf die Folge (specs/002-themenkanaele/research.md › K15).</summary>
public static class ChannelPriorities
{
    /// <summary>Faktor auf den Rang beim Vergleich zwischen Kanälen: weniger 0,7, normal 1,0, wichtig 1,4.</summary>
    public static double Factor(ChannelPriority priority) => priority switch
    {
        ChannelPriority.Low => 0.7,
        ChannelPriority.High => 1.4,
        _ => 1.0,
    };

    /// <summary>Vertiefte Meldungen je Folge: weniger 0, normal 1, wichtig 2.</summary>
    public static int DeepSlots(ChannelPriority priority) => priority switch
    {
        ChannelPriority.Low => 0,
        ChannelPriority.High => 2,
        _ => 1,
    };
}
