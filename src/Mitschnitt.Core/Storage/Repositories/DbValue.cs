using System.Globalization;
using System.Text;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>
/// Umwandlung zwischen C#-Werten und Spaltenwerten: Enums als <c>SCREAMING_SNAKE_CASE</c>-Text,
/// Zeitstempel als UTC-ISO-8601-Text, Wahrheitswerte als 0/1.
/// </summary>
public static class DbValue
{
    private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";

    /// <summary>Spaltentext eines Enum-Werts, z. B. <c>CatchUp</c> → <c>CATCH_UP</c>.</summary>
    public static string FromEnum<TEnum>(TEnum value) where TEnum : struct, Enum => FromEnumName(value.ToString());

    /// <summary>Enum-Wert zu einem Spaltentext.</summary>
    /// <exception cref="FormatException">Der Text passt zu keinem Wert.</exception>
    public static TEnum ToEnum<TEnum>(string text) where TEnum : struct, Enum
    {
        foreach (var value in Enum.GetValues<TEnum>())
        {
            if (FromEnum(value) == text)
            {
                return value;
            }
        }

        throw new FormatException($"Unbekannter Wert '{text}' für {typeof(TEnum).Name}.");
    }

    /// <summary>Zeitstempel als UTC-ISO-8601-Text mit Millisekunden.</summary>
    public static string FromTime(DateTimeOffset value) =>
        value.UtcDateTime.ToString(TimeFormat, CultureInfo.InvariantCulture);

    /// <summary>Liest einen ISO-8601-Zeitstempel als UTC.</summary>
    public static DateTimeOffset ToTime(string text) =>
        DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);

    /// <summary>Wandelt einen Parameterwert in den Wert für SQLite um.</summary>
    public static object ToParameter(object? value) => value switch
    {
        null => DBNull.Value,
        Enum e => FromEnumName(e.ToString()),
        DateTimeOffset t => FromTime(t),
        bool b => b ? 1L : 0L,
        _ => value,
    };

    private static string FromEnumName(string name)
    {
        var builder = new StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]))
            {
                builder.Append('_');
            }

            builder.Append(char.ToUpperInvariant(name[i]));
        }

        return builder.ToString();
    }
}
