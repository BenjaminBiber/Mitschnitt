using Mitschnitt.Core.Bridge;
using Mitschnitt.Core.Storage.Repositories;

namespace Mitschnitt.Core.Sources;

/// <summary>
/// Vergleichsschlüssel für Dubletten: Typ und der von <see cref="SourceValidator.NormalizeValue"/> bereinigte Wert ohne
/// Groß-/Kleinschreibung. So gelten „r/LocalLLaMA“ und „localllama“ als dieselbe Quelle.
/// </summary>
public static class SourceKey
{
    /// <summary>Schlüssel zu Typ und Wert; ein ungültiger Wert wird nur getrimmt.</summary>
    public static (SourceType Type, string Value) Of(SourceType type, string? value)
    {
        string text;
        try
        {
            text = SourceValidator.NormalizeValue(type, value);
        }
        catch (BridgeException)
        {
            text = (value ?? "").Trim();
        }

        return (type, text.ToLowerInvariant());
    }

    /// <summary>Schlüssel einer gespeicherten Quelle.</summary>
    public static (SourceType Type, string Value) Of(Source source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Of(source.Type, source.Value);
    }
}
