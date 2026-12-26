using System.Collections.Generic;

namespace MarketTools.Logic;

/// <summary>(12/26) The average sale price of one day.</summary>
public sealed class DayPrice
{
    public int Day;             // days since 1970-01-01, local time
    public double Average;
    public int Sales;
}

/// <summary>(12/26) Price history: the days of the chart and the order of the sales list. NQ and HQ are mixed in the average.</summary>
public static class PriceHistory
{
    /// <summary>One point per day that has a sale, oldest first. "offsets" holds each sale's local time offset in seconds.</summary>
    public static List<DayPrice> Days(List<Sale> sales, List<int> offsets)
    {
        var byDay = new Dictionary<int, List<Sale>>();
        var order = new List<int>();
        for (int i = 0; i < sales.Count; i++)
        {
            int day = DayOf(sales[i].Time + offsets[i]);
            if (!byDay.ContainsKey(day))
            {
                byDay.Add(day, new List<Sale>());
                order.Add(day);
            }

            byDay[day].Add(sales[i]);
        }

        order.Sort();
        var days = new List<DayPrice>();
        foreach (int day in order)
        {
            var point = new DayPrice();
            point.Day = day;
            point.Average = Formulas.AverageSalePrice(byDay[day]);
            point.Sales = byDay[day].Count;
            days.Add(point);
        }

        return days;
    }

    public static List<Sale> NewestFirst(List<Sale> sales)
    {
        var list = new List<Sale>(sales);
        list.Sort((a, b) => Compare(a, b));
        return list;
    }

    public static int DayOf(long localSeconds)
    {
        return (int)(localSeconds / 86400);
    }

    private static int Compare(Sale a, Sale b)
    {
        if (a.Time != b.Time)
            return a.Time > b.Time ? -1 : 1;
        if (a.Price != b.Price)
            return a.Price < b.Price ? -1 : 1;
        if (a.Quantity != b.Quantity)
            return a.Quantity > b.Quantity ? -1 : 1;
        return string.CompareOrdinal(a.World, b.World);
    }
}
