using System.Text;
using Mitschnitt.Core.Prompts;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Channels;

/// <summary>
/// Hörerprofil für <c>{{profile}}</c>: je aktivem Kanal Name, Blickwinkel und gewählte Stichworte. Alles davon schreibt der
/// Hörer selbst, deshalb steht es als Daten in einem <c>&lt;quelle&gt;</c>-Block.
/// </summary>
public sealed class ChannelProfile(ChannelRepository channels, InterestRepository interests)
{
    /// <summary>Text, solange kein Kanal aktiv ist.</summary>
    public const string Empty = "(Der Hörer hat noch keinen Themenkanal; bewerte nach allgemeinem Neuigkeitswert.)";

    private readonly ChannelRepository _channels = channels ?? throw new ArgumentNullException(nameof(channels));
    private readonly InterestRepository _interests = interests ?? throw new ArgumentNullException(nameof(interests));

    /// <summary>Profil aus allen aktiven Kanälen, wichtige zuerst.</summary>
    public string ForAll() => Text(_channels.ListActive(), _interests.List());

    /// <summary>Profil nur aus einem Kanal; ohne Kanal oder nach dessen Löschen aus allen aktiven.</summary>
    public string ForChannel(long? channelId) =>
        channelId is { } id && _channels.Get(id) is { } channel ? Text([channel], _interests.ListByChannel(id)) : ForAll();

    /// <summary>Kern ohne Datenbank.</summary>
    public static string Text(IEnumerable<Channel> channels, IReadOnlyList<Interest> interests)
    {
        ArgumentNullException.ThrowIfNull(channels);
        ArgumentNullException.ThrowIfNull(interests);
        var text = new StringBuilder();
        foreach (var channel in channels.OrderByDescending(c => c.Priority))
        {
            text.Append("- Kanal ").Append(channel.Name).Append(Marker(channel.Priority)).Append(": ");
            text.Append(string.IsNullOrWhiteSpace(channel.Perspective) ? "(kein Blickwinkel angegeben)" : OneLine(channel.Perspective));
            var keywords = interests.Where(i => i.ChannelId == channel.Id && i.Selected).ToList();
            if (keywords.Count > 0)
            {
                text.Append(" Stichworte: ").AppendJoin("; ", keywords.Select(Keyword)).Append('.');
            }

            text.Append('\n');
        }

        return text.Length == 0 ? Empty : QuoteBlock.Wrap("profil", text.ToString().TrimEnd('\n'));
    }

    /// <summary>Text des Hörers in einer Zeile.</summary>
    public static string OneLine(string text) => text.ReplaceLineEndings(" ").Trim();

    private static string Marker(ChannelPriority priority) => priority switch
    {
        ChannelPriority.High => " (Schwerpunkt des Hörers)",
        ChannelPriority.Low => " (nur nebenbei)",
        _ => string.Empty,
    };

    private static string Keyword(Interest interest) =>
        string.IsNullOrWhiteSpace(interest.Description) || interest.Predefined
            ? OneLine(interest.Name)
            : $"{OneLine(interest.Name)} ({OneLine(interest.Description)})";
}
