using System.Collections.Generic;

namespace MarketTools.Logic;

/// <summary>(12/26) Best time to sell: sales and units per weekday and per hour, in local time. It counts sales, not units.</summary>
public sealed class BestTime
{
    public int Total;
    public List<int> WeekdaySales = Zeros(7);   // 0 = Sunday
    public List<int> WeekdayUnits = Zeros(7);
    public List<int> HourSales = Zeros(24);
    public List<int> BlockSales = Zeros(8);     // 00-03, 03-06 ... 21-24
    public int BestWeekday;
    public int BestStart;                       // first hour of the best 3 hours
    public int BestWindowSales;

    /// <summary>"offsets" holds each sale's local time offset in seconds.</summary>
    public static BestTime Of(List<Sale> sales, List<int> offsets)
    {
        var result = new BestTime();
        for (int i = 0; i < sales.Count; i++)
        {
            long local = sales[i].Time + offsets[i];
            int weekday = (int)((local / 86400 + 4) % 7);   // 1970-01-01 was a Thursday
            int hour = (int)(local % 86400 / 3600);
            result.Total++;
            result.WeekdaySales[weekday] = result.WeekdaySales[weekday] + 1;
            result.WeekdayUnits[weekday] = result.WeekdayUnits[weekday] + sales[i].Quantity;
            result.HourSales[hour] = result.HourSales[hour] + 1;
            result.BlockSales[hour / 3] = result.BlockSales[hour / 3] + 1;
        }

        for (int day = 1; day < 7; day++)
        {
            if (result.WeekdaySales[day] > result.WeekdaySales[result.BestWeekday])
                result.BestWeekday = day;
        }

        for (int start = 0; start < 24; start++)
        {
            int count = result.WindowSales(start);
            if (count > result.BestWindowSales)
            {
                result.BestStart = start;
                result.BestWindowSales = count;
            }
        }

        return result;
    }

    /// <summary>Sales in the 3 hours from "start" on. 23 goes on with 0 and 1.</summary>
    public int WindowSales(int start)
    {
        return this.HourSales[start] + this.HourSales[(start + 1) % 24] + this.HourSales[(start + 2) % 24];
    }

    /// <summary>"23-02" for the 3 hours from 23:00 on, "21-24" for the last block of the day.</summary>
    public static string HoursText(int start)
    {
        int end = start + 3;
        if (end > 24)
            end -= 24;
        return TwoDigits(start) + "-" + TwoDigits(end);
    }

    private static string TwoDigits(int hour)
    {
        return (hour < 10 ? "0" : string.Empty) + hour;
    }

    private static List<int> Zeros(int count)
    {
        var list = new List<int>();
        for (int i = 0; i < count; i++)
            list.Add(0);
        return list;
    }
}
