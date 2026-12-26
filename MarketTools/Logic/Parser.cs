using System.Collections.Generic;

namespace MarketTools.Logic;

/// <summary>(12/26) Turns the answers of Universalis into lists. Text that is not JSON throws (= failed request).</summary>
public static class Parser
{
    /// <summary>All data centers with their region and world numbers. One without a name or worlds is left out.</summary>
    public static List<DataCenter> DataCenters(string text)
    {
        var list = new List<DataCenter>();
        foreach (var row in Json.Parse(text).Items())
        {
            var center = new DataCenter();
            center.Name = row.Get("name").Text();
            center.Region = row.Get("region").Text();
            foreach (var world in row.Get("worlds").Items())
                center.Worlds.Add(world.Int());
            if (center.Name.Length > 0 && center.Worlds.Count > 0)
                list.Add(center);
        }

        return list;
    }

    /// <summary>Most recently updated. A data center's list has a row per item AND world: the newest time per item is kept.</summary>
    public static List<RecentItem> Recent(string text)
    {
        var list = new List<RecentItem>();
        var byId = new Dictionary<int, RecentItem>();
        foreach (var row in Json.Parse(text).Get("items").Items())
        {
            int id = row.Get("itemID").Int();
            long time = row.Get("lastUploadTime").Long();
            if (id <= 0)
                continue;
            if (byId.ContainsKey(id))
            {
                var known = byId[id];
                if (time > known.UploadedMs)
                    known.UploadedMs = time;
                continue;
            }

            var item = new RecentItem();
            item.ItemId = id;
            item.UploadedMs = time;
            byId.Add(id, item);
            list.Add(item);
        }

        return list;
    }

    /// <summary>Aggregated data. "part" is "world" or "dc", whichever was asked for.</summary>
    public static List<Aggregate> Aggregated(string text, string part)
    {
        var list = new List<Aggregate>();
        foreach (var row in Json.Parse(text).Get("results").Items())
        {
            int id = row.Get("itemId").Int();
            list.Add(AggregateOf(id, false, row.Get("nq"), part));
            list.Add(AggregateOf(id, true, row.Get("hq"), part));
        }

        return list;
    }

    /// <summary>
    /// Prices of one or several items. Several IDs: { "items": { "5057": {...} } }. One ID: the item itself.
    /// "world" is the world that was asked for (a listing or sale can then have no worldName), or empty for a data center / region.
    /// </summary>
    public static List<ItemPrices> Prices(string text, List<int> asked, string world)
    {
        var list = new List<ItemPrices>();
        var root = Json.Parse(text);
        if (root.Get("items").Exists())
        {
            foreach (var item in root.Get("items").Items())
                list.Add(PricesOf(item, 0, world));
        }
        else if (asked.Count == 1)
        {
            list.Add(PricesOf(root, asked[0], world));
        }

        return list;
    }

    public static List<Sale> History(string text, string world)
    {
        return Sales(Json.Parse(text).Get("entries"), world);
    }

    private static Aggregate AggregateOf(int id, bool hq, Json quality, string part)
    {
        var row = new Aggregate();
        row.ItemId = id;
        row.Hq = hq;
        row.PerDay = quality.Get("dailySaleVelocity").Get(part).Get("quantity").Number();
        row.AveragePrice = quality.Get("averageSalePrice").Get(part).Get("price").Number();
        return row;
    }

    private static ItemPrices PricesOf(Json json, int askedId, string world)
    {
        var prices = new ItemPrices();
        prices.ItemId = json.Get("itemID").Exists() ? json.Get("itemID").Int() : askedId;
        foreach (var row in json.Get("listings").Items())
        {
            var listing = new Listing();
            listing.Id = row.Get("listingID").Text();
            listing.Price = row.Get("pricePerUnit").Long();
            listing.Quantity = row.Get("quantity").Int();
            listing.Hq = row.Get("hq").Bool();
            listing.World = WorldOf(row, world);
            listing.Retainer = row.Get("retainerName").Text();
            listing.Mannequin = row.Get("onMannequin").Bool();
            prices.Listings.Add(listing);
        }

        prices.Sales = Sales(json.Get("recentHistory"), world);
        prices.NqPerDay = json.Get("nqSaleVelocity").Number();
        prices.HqPerDay = json.Get("hqSaleVelocity").Number();
        prices.Average = json.Get("averagePrice").Number();
        prices.AverageNq = json.Get("averagePriceNQ").Number();
        prices.AverageHq = json.Get("averagePriceHQ").Number();
        prices.UploadedMs = json.Get("lastUploadTime").Long();
        return prices;
    }

    private static List<Sale> Sales(Json rows, string world)
    {
        var list = new List<Sale>();
        foreach (var row in rows.Items())
        {
            var sale = new Sale();
            sale.Price = row.Get("pricePerUnit").Long();
            sale.Quantity = row.Get("quantity").Int();
            sale.Hq = row.Get("hq").Bool();
            sale.Time = row.Get("timestamp").Long();
            sale.World = WorldOf(row, world);
            list.Add(sale);
        }

        return list;
    }

    private static string WorldOf(Json row, string askedWorld)
    {
        string name = row.Get("worldName").Text();
        return name.Length > 0 ? name : askedWorld;
    }
}
