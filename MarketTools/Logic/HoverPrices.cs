using System;
using System.Collections.Generic;

namespace MarketTools.Logic;

/// <summary>(12/26) NQ or HQ in the hover popup.</summary>
public sealed class HoverQuality
{
    public int Listed;
    public List<Listing> Cheapest = new List<Listing>();    // 5 at most
    public double AveragePrice;                             // 0 = no sales known
    public double PerDay;
}

/// <summary>(12/26) The prices of the hover popup, kept 5 minutes per item and scope (300 at most).</summary>
public sealed class HoverPrices
{
    public const long KeepMs = 300000;
    public const long AfterFailMs = 30000;
    public const int MaxItems = 300;
    public const int ShownListings = 5;
    public const long RestMs = 300;         // the mouse has to stay this long on an item before its prices are asked for
    public const long RecentMs = 1000;      // ... and this long to get into "Recently hovered"

    private readonly RequestQueue queue;
    private readonly Clock clock;
    private readonly ItemList items;
    private readonly AnswerCache cache = new AnswerCache(MaxItems);
    private readonly Dictionary<string, long> failedAt = new Dictionary<string, long>();
    private readonly HashSet<string> asked = new HashSet<string>();
    private int hoveredId;
    private long hoveredSince;

    public HoverPrices(RequestQueue queue, Clock clock, ItemList items)
    {
        this.queue = queue;
        this.clock = clock;
        this.items = items;
    }

    /// <summary>Called every frame with the item under the mouse (0 = none). "world" is the scope when it is one world, else empty.</summary>
    public void Tick(int itemId, bool popupOn, string scope, string world)
    {
        if (itemId != this.hoveredId)
        {
            this.hoveredId = itemId;
            this.hoveredSince = this.clock.Ms;
        }

        if (this.items.Find(itemId) == null)
            return;   // cannot be sold on the market board: no prices and no request

        long rested = this.clock.Ms - this.hoveredSince;
        if (rested >= RecentMs)
            this.items.AddRecent(itemId);
        if (popupOn && scope.Length > 0 && rested >= RestMs)
            this.AskFor(itemId, scope, world);
    }

    /// <summary>The newest known prices, also when they are old (null = none yet).</summary>
    public ItemPrices? Prices(int itemId, string scope)
    {
        return (ItemPrices?)this.cache.Any(KeyOf(itemId, scope));
    }

    public bool Loading(int itemId, string scope)
    {
        return this.asked.Contains(KeyOf(itemId, scope));
    }

    public bool Failed(int itemId, string scope)
    {
        return this.failedAt.ContainsKey(KeyOf(itemId, scope));
    }

    public void Clear()
    {
        this.cache.Clear();
        this.failedAt.Clear();
    }

    public static HoverQuality QualityOf(ItemPrices prices, bool hq)
    {
        var result = new HoverQuality();
        var listings = Formulas.ListingsOf(prices.Listings, hq);
        result.Listed = listings.Count;
        result.Cheapest = listings.GetRange(0, Math.Min(ShownListings, listings.Count));
        result.AveragePrice = hq ? prices.AverageHq : prices.AverageNq;
        if (result.AveragePrice <= 0)
            result.AveragePrice = Formulas.AverageSalePrice(Formulas.SalesOf(prices.Sales, hq));
        result.PerDay = prices.PerDay(hq);
        return result;
    }

    private void AskFor(int itemId, string scope, string world)
    {
        string key = KeyOf(itemId, scope);
        if (this.asked.Contains(key) || this.cache.Fresh(key, KeepMs, this.clock.Ms) != null)
            return;
        if (this.failedAt.ContainsKey(key) && this.clock.Ms - this.failedAt[key] < AfterFailMs)
            return;
        this.asked.Add(key);
        this.queue.Ask("Hover popup, " + this.items.NameOf(itemId) + " on " + scope, Requests.Popup(scope, itemId), Requests.TimeoutMs,
            text => Parser.Prices(text, Requests.One(itemId), world), answer => this.OnAnswer(key, answer));
    }

    private void OnAnswer(string key, object? answer)
    {
        this.asked.Remove(key);
        this.failedAt.Remove(key);
        if (answer == null)
        {
            this.failedAt.Add(key, this.clock.Ms);
            return;
        }

        var list = (List<ItemPrices>)answer;
        if (list.Count > 0)
            this.cache.Put(key, list[0], this.clock.Ms);
    }

    private static string KeyOf(int itemId, string scope)
    {
        return scope + "/" + itemId;
    }
}
