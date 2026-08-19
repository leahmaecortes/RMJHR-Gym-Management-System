namespace RMJHR_Gym_Management_System.Services;

public readonly record struct ReportDateRange(DateTime DateFrom, DateTime DateTo)
{
    public DateTime Start => DateFrom.Date;
    public DateTime ExclusiveEnd => DateTo.Date.AddDays(1);
}

public static class ReportDateRangeDefaults
{
    public static ReportDateRange CurrentMonth(DateTime localDate)
    {
        var firstDayOfMonth = new DateTime(localDate.Year, localDate.Month, 1);
        var lastDayOfMonth = firstDayOfMonth.AddMonths(1).AddDays(-1);

        return new ReportDateRange(firstDayOfMonth, lastDayOfMonth);
    }
}
