using System;
using System.Collections.Generic;

namespace MarketTools.Logic;

/// <summary>(12/26) Every request to Universalis. All are GET, and the answers are JSON.</summary>
public static class Requests
{
    public const string Site = "https://universalis.app";
    public const int TimeoutMs = 10000;
    public const int AlertTimeoutMs = 30000;
    public const int MaxIds = 100;
    public const int BuyListings = 10;

    public static string DataCenters()
    {
        return Site + "/api/v2/data-centers";
    }

    public static string RecentWorld(string world)
    {
        return Site + "/api/v2/extra/stats/most-recently-updated?world=" + Uri.EscapeDataString(world) + "&entries=200";
    }

    public static string RecentDataCenter(string dataCenter)
    {
        return Site + "/api/v2/extra/stats/most-recently-updated?dcName=" + Uri.EscapeDataString(dataCenter) + "&entries=200";
    }

    public static string Aggregated(string scope, List<int> ids)
    {
        return Site + "/api/v2/aggregated/" + Uri.EscapeDataString(scope) + "/" + Ids(ids);
    }

    public static string BuySide(string scope, List<int> ids, bool hq)
    {
        return Prices(scope, ids) + "?listings=" + BuyListings + "&entries=0&hq=" + YesNo(hq);
    }

    /// <summary>All listings: only for items whose 10 cheapest listings are all on the home world.</summary>
    public static string BuySideAll(string scope, List<int> ids, bool hq)
    {
        return Prices(scope, ids) + "?entries=0&hq=" + YesNo(hq);
    }

    public static string SellSide(string home, List<int> ids, bool hq)
    {
        return Prices(home, ids) + "?listings=3&entries=20&hq=" + YesNo(hq);
    }

    public static string PriceHistory(string scope, int id)
    {
        return Site + "/api/v2/history/" + Uri.EscapeDataString(scope) + "/" + id + "?entriesToReturn=200&entriesWithin=1209600";
    }

    public static string BestTime(string scope, int id)
    {
        return Site + "/api/v2/history/" + Uri.EscapeDataString(scope) + "/" + id + "?entriesToReturn=500&entriesWithin=1209600";
    }

    public static string Ingredients(string scope, List<int> ids)
    {
        return Prices(scope, ids) + "?listings=5&entries=0";
    }

    public static string CraftResult(string home, int id)
    {
        return Prices(home, One(id)) + "?listings=5&entries=20";
    }

    public static string Popup(string scope, int id)
    {
        return Prices(scope, One(id)) + "?listings=20&entries=20";
    }

    public static string AlertListings(string dataCenter, List<int> ids, bool hq)
    {
        return Prices(dataCenter, ids) + "?listings=10&entries=0&hq=" + YesNo(hq);
    }

    public static string AlertSales(string dataCenter, List<int> ids)
    {
        return Prices(dataCenter, ids) + "?listings=0&entries=80";
    }

    public static string AlertSecondLook(string dataCenter, int id, bool hq)
    {
        return Prices(dataCenter, One(id)) + "?listings=30&entries=0&hq=" + YesNo(hq);
    }

    /// <summary>Cuts a list into parts of at most "size" IDs, each sorted (the same items make the same request).</summary>
    public static List<List<int>> Split(List<int> ids, int size)
    {
        var parts = new List<List<int>>();
        var part = new List<int>();
        foreach (int id in ids)
        {
            part.Add(id);
            if (part.Count == size)
            {
                parts.Add(part);
                part = new List<int>();
            }
        }

        if (part.Count > 0)
            parts.Add(part);
        foreach (var p in parts)
            p.Sort();
        return parts;
    }

    public static List<int> One(int id)
    {
        var list = new List<int>();
        list.Add(id);
        return list;
    }

    private static string Prices(string scope, List<int> ids)
    {
        return Site + "/api/v2/" + Uri.EscapeDataString(scope) + "/" + Ids(ids);
    }

    private static string Ids(List<int> ids)
    {
        return string.Join(",", ids);
    }

    private static string YesNo(bool value)
    {
        return value ? "true" : "false";
    }
}
