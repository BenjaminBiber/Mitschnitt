using Mitschnitt.Core.Channels;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Tests.Channels;

public sealed class ChannelProfileTests
{
    private static Channel Channel(long id, string name, ChannelPriority priority = ChannelPriority.Normal, string? perspective = "Blick.") =>
        new() { Id = id, Name = name, Perspective = perspective, Priority = priority, CreatedAt = DateTimeOffset.UnixEpoch };

    [Fact]
    public void Nennt_je_Kanal_Blickwinkel_und_gewaehlte_Stichworte_als_Daten()
    {
        Interest[] interests =
        [
            new() { ChannelId = 1, Name = "Neue Modelle", Predefined = true, Selected = false },
            new() { ChannelId = 2, Name = "Landtechnik", Description = "Traktoren", Predefined = true, Selected = true },
            new() { ChannelId = 2, Name = "Kartoffelroder", Description = "Gebrauchte <Grimme>", Selected = true },
        ];

        var profile = ChannelProfile.Text([Channel(1, "KI"), Channel(2, "Hof", perspective: "Praktiker\nim Nebenerwerb.")], interests);

        Assert.StartsWith("<quelle id=\"profil\">", profile);
        Assert.Contains("- Kanal KI: Blick.\n", profile);
        Assert.DoesNotContain("Neue Modelle", profile);
        Assert.Contains("- Kanal Hof: Praktiker im Nebenerwerb. Stichworte: Landtechnik; Kartoffelroder (Gebrauchte &lt;Grimme>).", profile);
    }

    [Fact]
    public void Nennt_wichtige_Kanaele_zuerst_und_unwichtige_zuletzt()
    {
        var profile = ChannelProfile.Text(
            [Channel(1, "KI", ChannelPriority.Low), Channel(2, "Tech", perspective: null), Channel(3, "Hof", ChannelPriority.High)], []);

        var lines = profile.Split('\n').Where(l => l.StartsWith("- ", StringComparison.Ordinal)).ToList();
        Assert.StartsWith("- Kanal Hof (Schwerpunkt des Hörers): ", lines[0]);
        Assert.StartsWith("- Kanal Tech: (kein Blickwinkel angegeben)", lines[1]);
        Assert.StartsWith("- Kanal KI (nur nebenbei): ", lines[2]);
    }

    [Fact]
    public void Ohne_Kanal_steht_der_neutrale_Hinweis() => Assert.Equal(ChannelProfile.Empty, ChannelProfile.Text([], []));
}
