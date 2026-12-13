using Microsoft.Data.Sqlite;

namespace Mitschnitt.Core.Storage.Repositories;

/// <summary>Zugriff auf <c>usage_ledger</c>.</summary>
public sealed class UsageLedgerRepository(Database database) : RepositoryBase(database)
{
    private const string Columns = "id, service, month, amount, kind, run_id, detail, at";

    /// <summary>Fügt eine Buchung ein und gibt ihre ID zurück.</summary>
    public long Add(UsageEntry entry) => Insert(
        "INSERT INTO usage_ledger (service, month, amount, kind, run_id, detail, at) VALUES ($service, $month, $amount, $kind, $run, $detail, $at) RETURNING id;",
        ("$service", entry.Service), ("$month", entry.Month), ("$amount", entry.Amount), ("$kind", entry.Kind), ("$run", entry.RunId),
        ("$detail", entry.Detail), ("$at", entry.At));

    /// <summary>Buchungen eines Dienstes in einem Monat.</summary>
    public IReadOnlyList<UsageEntry> List(UsageService service, string month) => Query(
        $"SELECT {Columns} FROM usage_ledger WHERE service = $service AND month = $month ORDER BY at, id;",
        Map, ("$service", service), ("$month", month));

    /// <summary>
    /// Monatsverbrauch: Summe der Buchungen <c>BOOKED</c> plus Vormerkungen <c>RESERVED</c> abzüglich freigegebener <c>RELEASED</c>.
    /// </summary>
    public double MonthlyUsage(UsageService service, string month) => Convert.ToDouble(Scalar(
        "SELECT ifnull(sum(CASE kind WHEN 'RELEASED' THEN -amount ELSE amount END), 0.0) FROM usage_ledger WHERE service = $service AND month = $month;",
        ("$service", service), ("$month", month)), System.Globalization.CultureInfo.InvariantCulture);

    private static UsageEntry Map(SqliteDataReader reader) => new()
    {
        Id = reader.Long("id"),
        Service = reader.Enum<UsageService>("service"),
        Month = reader.Text("month"),
        Amount = reader.Double("amount"),
        Kind = reader.Enum<UsageEntryKind>("kind"),
        RunId = reader.LongOrNull("run_id"),
        Detail = reader.TextOrNull("detail"),
        At = reader.Time("at"),
    };
}
