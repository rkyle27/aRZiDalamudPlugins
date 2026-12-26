using System;
using System.Collections.Generic;
using System.Globalization;

namespace MarketTools.Logic;

/// <summary>(12/26) The calculations and number texts that several pages use.</summary>
public static class Formulas
{
    /// <summary>Total gil of the sales / total units sold (0 = no sales).</summary>
    public static double AverageSalePrice(List<Sale> sales)
    {
        double gil = 0;
        long units = 0;
        foreach (var sale in sales)
        {
            gil += (double)sale.Price * sale.Quantity;
            units += sale.Quantity;
        }

        return units > 0 ? gil / units : 0;
    }

    public static List<Sale> SalesOf(List<Sale> sales, bool hq)
    {
        var list = new List<Sale>();
        foreach (var sale in sales)
        {
            if (sale.Hq == hq)
                list.Add(sale);
        }

        return list;
    }

    /// <summary>Listings of one quality, cheapest first. Equal prices: the listing with more units first.</summary>
    public static List<Listing> ListingsOf(List<Listing> listings, bool hq)
    {
        var list = new List<Listing>();
        foreach (var listing in listings)
        {
            if (listing.Hq == hq)
                list.Add(listing);
        }

        list.Sort((a, b) => CompareListings(a, b));
        return list;
    }

    public static int CompareListings(Listing a, Listing b)
    {
        if (a.Price != b.Price)
            return a.Price < b.Price ? -1 : 1;
        if (a.Quantity != b.Quantity)
            return a.Quantity > b.Quantity ? -1 : 1;
        return string.CompareOrdinal(a.Id, b.Id);
    }

    /// <summary>The middle price. With an even number of prices: halfway between the two in the middle (0 = no prices).</summary>
    public static double Median(List<long> prices)
    {
        if (prices.Count == 0)
            return 0;
        var sorted = new List<long>(prices);
        sorted.Sort();
        int middle = sorted.Count / 2;
        if (sorted.Count % 2 == 1)
            return sorted[middle];
        return (sorted[middle - 1] + sorted[middle]) / 2.0;
    }

    /// <summary>12345.6 becomes "12,346".</summary>
    public static string Gil(double value)
    {
        long rounded = (long)Math.Floor(value + 0.5);
        return rounded.ToString("N0", CultureInfo.InvariantCulture);
    }

    /// <summary>"3.4", and whole numbers from 100 on.</summary>
    public static string PerDay(double value)
    {
        if (value >= 100)
            return Gil(value);
        return value.ToString("0.0", CultureInfo.InvariantCulture);
    }

    /// <summary>"just now", minutes up to 2 hours, hours up to 2 days, then days.</summary>
    public static string Age(long ageMs)
    {
        long minutes = ageMs / 60000;
        if (minutes < 1)
            return "just now";
        if (minutes < 120)
            return minutes + "m ago";
        if (minutes < 2880)
            return (minutes / 60) + "h ago";
        return (minutes / 1440) + "d ago";
    }

    /// <summary>
    /// The item ID behind the game's hovered item number: HQ is +1,000,000 and collectable is +500,000.
    /// 0 = nothing, or an event item (from 2,000,000 on).
    /// </summary>
    public static int BaseItemId(long hovered)
    {
        if (hovered <= 0 || hovered >= 2000000)
            return 0;
        if (hovered >= 1000000)
            return (int)(hovered - 1000000);
        if (hovered >= 500000)
            return (int)(hovered - 500000);
        return (int)hovered;
    }
}
