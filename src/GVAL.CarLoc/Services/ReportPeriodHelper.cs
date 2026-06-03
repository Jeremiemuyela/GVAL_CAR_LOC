namespace GVAL.CarLoc.Services;

/// <summary>Bornes de période calendaire locale converties pour requêtes UTC (IssuedAt, OpenedAt).</summary>
public static class ReportPeriodHelper
{
    public static (DateTime StartUtc, DateTime EndUtc) ToUtcRange(DateTime localStartInclusive, DateTime localEndExclusive)
    {
        var start = DateTime.SpecifyKind(localStartInclusive.Date, DateTimeKind.Local);
        var end = DateTime.SpecifyKind(localEndExclusive.Date, DateTimeKind.Local);
        if (end <= start)
            end = start.AddDays(1);
        return (start.ToUniversalTime(), end.ToUniversalTime());
    }

    public static (DateTime LocalStart, DateTime LocalEnd) LocalDayRange(DateTime localDate) =>
        (localDate.Date, localDate.Date.AddDays(1));

    public static (DateTime LocalStart, DateTime LocalEnd) LocalMonthRange(int year, int month)
    {
        var start = new DateTime(year, month, 1);
        return (start, start.AddMonths(1));
    }

    public static bool IsLocalDateInRange(DateTime stored, DateTime localStartInclusive, DateTime localEndExclusive)
    {
        var local = stored.Kind == DateTimeKind.Utc
            ? stored.ToLocalTime()
            : DateTime.SpecifyKind(stored, DateTimeKind.Local);
        return local.Date >= localStartInclusive.Date && local.Date < localEndExclusive.Date;
    }

    public enum DashboardPeriodKind
    {
        MonthToDate,
        YearToDate,
        Last30Days,
        All
    }

    public static (DateTime LocalStart, DateTime LocalEnd) DashboardPeriodRange(DashboardPeriodKind kind, DateTime nowLocal)
    {
        var today = nowLocal.Date;
        return kind switch
        {
            DashboardPeriodKind.MonthToDate => (new DateTime(today.Year, today.Month, 1), today.AddDays(1)),
            DashboardPeriodKind.YearToDate => (new DateTime(today.Year, 1, 1), today.AddDays(1)),
            DashboardPeriodKind.Last30Days => (today.AddDays(-29), today.AddDays(1)),
            DashboardPeriodKind.All => (DateTime.MinValue.Date, today.AddDays(1)),
            _ => LocalDayRange(today)
        };
    }
}
