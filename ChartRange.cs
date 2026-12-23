using System;

enum ChartRange
{
    Hour,
    FourHours,
    Day,
    Week,
    Month,
    Year
}

readonly struct ChartPlan
{
    public readonly string Title;
    public readonly string Resolution;
    public readonly int Count;
    public readonly TimeSpan? Window;
    public readonly bool LatestTradingDay;

    public ChartPlan(string title, string resolution, int count, TimeSpan? window, bool latestTradingDay)
    {
        Title = title;
        Resolution = resolution;
        Count = count;
        Window = window;
        LatestTradingDay = latestTradingDay;
    }
}

static class ChartRanges
{
    public static readonly ChartRange[] All =
    {
        ChartRange.Hour,
        ChartRange.FourHours,
        ChartRange.Day,
        ChartRange.Week,
        ChartRange.Month,
        ChartRange.Year
    };

    public static ChartPlan Plan(this ChartRange range) => range switch
    {
        ChartRange.Hour => new ChartPlan("1 小时", "1", 120, TimeSpan.FromHours(1), false),
        ChartRange.FourHours => new ChartPlan("4 小时", "1", 300, TimeSpan.FromHours(4), false),
        ChartRange.Day => new ChartPlan("1 日", "5", 300, null, true),
        ChartRange.Week => new ChartPlan("1 周", "30", 400, TimeSpan.FromDays(7), false),
        ChartRange.Month => new ChartPlan("1 月", "120", 400, null, false),
        ChartRange.Year => new ChartPlan("1 年", "1D", 400, TimeSpan.FromDays(366), false),
        _ => throw new ArgumentOutOfRangeException(nameof(range))
    };

    public static int Index(this ChartRange range) => Array.IndexOf(All, range);
}
