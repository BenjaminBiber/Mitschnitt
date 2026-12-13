using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Liest Spalten einer Ergebniszeile nach Namen.</summary>
public static class RowReader
{
    /// <summary>Text, nicht null.</summary>
    public static string Text(this SqliteDataReader reader, string column) => reader.GetString(reader.GetOrdinal(column));

    /// <summary>Text oder null.</summary>
    public static string? TextOrNull(this SqliteDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }

    /// <summary>Ganzzahl, nicht null.</summary>
    public static long Long(this SqliteDataReader reader, string column) => reader.GetInt64(reader.GetOrdinal(column));

    /// <summary>Ganzzahl oder null.</summary>
    public static long? LongOrNull(this SqliteDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal);
    }

    /// <summary>Ganzzahl als <see cref="int"/>, nicht null.</summary>
    public static int Int(this SqliteDataReader reader, string column) => reader.GetInt32(reader.GetOrdinal(column));

    /// <summary>Ganzzahl als <see cref="int"/> oder null.</summary>
    public static int? IntOrNull(this SqliteDataReader reader, string column) => (int?)reader.LongOrNull(column);

    /// <summary>Kommazahl, nicht null.</summary>
    public static double Double(this SqliteDataReader reader, string column) => reader.GetDouble(reader.GetOrdinal(column));

    /// <summary>Kommazahl oder null.</summary>
    public static double? DoubleOrNull(this SqliteDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetDouble(ordinal);
    }

    /// <summary>Wahrheitswert aus 0/1.</summary>
    public static bool Bool(this SqliteDataReader reader, string column) => reader.Long(column) != 0;

    /// <summary>Zeitstempel, nicht null.</summary>
    public static DateTimeOffset Time(this SqliteDataReader reader, string column) => DbValue.ToTime(reader.Text(column));

    /// <summary>Zeitstempel oder null.</summary>
    public static DateTimeOffset? TimeOrNull(this SqliteDataReader reader, string column) =>
        reader.TextOrNull(column) is { } text ? DbValue.ToTime(text) : null;

    /// <summary>Enum-Wert, nicht null.</summary>
    public static TEnum Enum<TEnum>(this SqliteDataReader reader, string column) where TEnum : struct, System.Enum =>
        DbValue.ToEnum<TEnum>(reader.Text(column));

    /// <summary>Enum-Wert oder null.</summary>
    public static TEnum? EnumOrNull<TEnum>(this SqliteDataReader reader, string column) where TEnum : struct, System.Enum =>
        reader.TextOrNull(column) is { } text ? DbValue.ToEnum<TEnum>(text) : null;
}
