namespace Mitschnitt.Core.Tests.Sources;

/// <summary>Feste Uhr für Quellentests (UTC als Ortszeit).</summary>
public sealed class SourceTestTime(DateTimeOffset now) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
