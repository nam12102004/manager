using System.Globalization;

namespace DebtManager.Infrastructure.Repositories;

internal static class RepositoryFilterHelper
{
    internal static bool IsAllWarehouse(string? warehouse)
    {
        if (string.IsNullOrWhiteSpace(warehouse)) return true;
        var w = warehouse.Trim();
        return w.Equals("all", StringComparison.OrdinalIgnoreCase) ||
               w.Equals("overview", StringComparison.OrdinalIgnoreCase);
    }

    internal static (DateTime? Start, DateTime? End, bool EndExclusive) ResolveVoucherDateRange(
        string? fromDate,
        string? toDate,
        string? date,
        string? month)
    {
        DateTime? start = null;
        DateTime? end = null;

        if (!string.IsNullOrWhiteSpace(fromDate) && DateTime.TryParse(fromDate.Trim(), out var pFrom))
        {
            start = new DateTime(pFrom.Year, pFrom.Month, pFrom.Day, 0, 0, 0, DateTimeKind.Utc);
        }

        if (!string.IsNullOrWhiteSpace(toDate) && DateTime.TryParse(toDate.Trim(), out var pTo))
        {
            end = new DateTime(pTo.Year, pTo.Month, pTo.Day, 23, 59, 59, 999, DateTimeKind.Utc);
        }

        if (start.HasValue || end.HasValue)
        {
            return (start, end, false);
        }

        var effectiveDate = !string.IsNullOrWhiteSpace(date) ? date : month;
        if (string.IsNullOrWhiteSpace(effectiveDate))
        {
            return (null, null, false);
        }

        var trimmed = effectiveDate.Trim();
        if (DateTime.TryParseExact(trimmed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            start = new DateTime(parsedDate.Year, parsedDate.Month, parsedDate.Day, 0, 0, 0, DateTimeKind.Utc);
            return (start, start.Value.AddDays(1), true);
        }

        if (DateTime.TryParseExact(trimmed, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedMonth))
        {
            start = new DateTime(parsedMonth.Year, parsedMonth.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            return (start, start.Value.AddMonths(1), true);
        }

        return (null, null, false);
    }

    internal static (DateTime? Start, DateTime? EndExclusive) ResolveHistoryDateRange(
        string? fromDate,
        string? toDate,
        string? month)
    {
        DateTime? start = null;
        DateTime? endExclusive = null;

        if (!string.IsNullOrWhiteSpace(fromDate) && DateTime.TryParse(fromDate.Trim(), out var pFrom))
        {
            start = new DateTime(pFrom.Year, pFrom.Month, pFrom.Day, 0, 0, 0, DateTimeKind.Utc);
        }

        if (!string.IsNullOrWhiteSpace(toDate) && DateTime.TryParse(toDate.Trim(), out var pTo))
        {
            endExclusive = new DateTime(pTo.Year, pTo.Month, pTo.Day, 0, 0, 0, DateTimeKind.Utc).AddDays(1);
        }

        if (start.HasValue || endExclusive.HasValue)
        {
            return (start, endExclusive);
        }

        if (string.IsNullOrWhiteSpace(month))
        {
            return (null, null);
        }

        var trimmed = month.Trim();
        if (DateTime.TryParseExact(trimmed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            start = new DateTime(parsedDate.Year, parsedDate.Month, parsedDate.Day, 0, 0, 0, DateTimeKind.Utc);
            return (start, start.Value.AddDays(1));
        }

        if (DateTime.TryParseExact(trimmed, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedMonth))
        {
            start = new DateTime(parsedMonth.Year, parsedMonth.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            return (start, start.Value.AddMonths(1));
        }

        return (null, null);
    }
}
