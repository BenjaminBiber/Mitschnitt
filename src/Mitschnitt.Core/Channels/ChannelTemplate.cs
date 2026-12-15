namespace Mitschnitt.Core.Channels;

/// <summary>Vorlage für einen neuen Kanal.</summary>
/// <param name="Key">Schlüssel aus <c>TopicAreas</c>.</param>
/// <param name="Name">Name.</param>
/// <param name="Description">Ein Satz für die Oberfläche.</param>
/// <param name="Exists">Es gibt schon einen Kanal aus dieser Vorlage.</param>
public sealed record ChannelTemplate(string Key, string Name, string Description, bool Exists);
