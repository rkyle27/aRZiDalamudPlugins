using System;
using System.Collections.Generic;

namespace MarketTools.Logic;

/// <summary>(12/26) One row of Buy and sell.</summary>
public sealed class BuySellRow
{
    public int ItemId;
    public bool Hq;
    public string BuyWorld = string.Empty;
    public long BuyPrice;
    public double HomePrice;
    public double Profit;
    public double PercentCheaper;
    public double PerDay;
    public double Score;
}

/// <summary>(12/26) The minimums and "Rank by" boxes of Buy and sell.</summary>
public sealed class BuySellRules
{
    public double MinDifference = 1000;
    public double MinPerDay = 1;
    public bool ByProfit = true;
    public bool ByPercent;
    public bool BySpeed = true;
    public bool ByCheapest;
}

/// <summary>
/// (12/26) Buy and sell: items that are cheaper on another world than what they sell for at home. NQ and HQ listings are asked
/// for separately. When the 10 cheapest listings of an item are all on the home world, that item is asked for once more with
/// all its listings, so a listing on another world is not missed.
/// </summary>
public sealed class BuySell
{
    public const int MaxRows = 50;

    public int Version;     // goes up whenever the rows can be different

    private readonly Loader loader;
    private readonly Clock clock;
    private readonly HashSet<int> sellable;
    private readonly HashSet<int> canBeHq;
    private readonly ReloadTimer timer = new ReloadTimer();
    private readonly Dictionary<string, ItemPrices> buySide = new Dictionary<string, ItemPrices>();
    private readonly Dictionary<string, ItemPrices> sellSide = new Dictionary<string, ItemPrices>();
    private readonly List<int> items = new List<int>();
    private string home = string.Empty;
    private int partsLeft;
    private bool failed;

    public BuySell(Loader loader, Clock clock, HashSet<int> sellable, HashSet<int> canBeHq)
    {
        this.loader = loader;
        this.clock = clock;
        this.sellable = sellable;
        this.canBeHq = canBeHq;
    }

    public bool Loading()
    {
        return this.timer.Loading();
    }

    public bool Failed()
    {
        return this.failed;
    }

    /// <summary>Called while the page is open.</summary>
    public void Tick(string homeWorld, string scope)
    {
        if (this.timer.Due(homeWorld + "/" + scope, this.clock.Ms))
            this.Load(homeWorld, scope);
    }

    /// <summary>Refresh: a new item list. Prices younger than 5 minutes are used again.</summary>
    public void Load(string homeWorld, string scope)
    {
        string key = homeWorld + "/" + scope;
        if (!string.Equals(key, this.timer.Key()))
            this.ClearData();
        this.failed = false;
        this.home = homeWorld;
        int run = this.timer.Start(key);
        this.loader.AskNew("Buy & sell, item list of " + homeWorld, Requests.RecentWorld(homeWorld), text => Parser.Recent(text),
            answer => this.OnList(run, scope, answer));
    }

    /// <summary>The ranked top 50 of what is loaded. Needs no request.</summary>
    public List<BuySellRow> Rows(BuySellRules rules)
    {
        var rows = new List<BuySellRow>();
        foreach (int id in this.items)
        {
            this.AddRow(rows, id, false, rules);
            this.AddRow(rows, id, true, rules);
        }

        return Rank(rows, rules);
    }

    /// <summary>One item and quality: the row, or null when it is not worth it.</summary>
    public static BuySellRow? RowOf(int id, bool hq, List<Listing> buyListings, ItemPrices atHome, string homeWorld, BuySellRules rules)
    {
        Listing? buy = null;
        foreach (var listing in Formulas.ListingsOf(buyListings, hq))
        {
            if (!string.Equals(listing.World, homeWorld))
            {
                buy = listing;
                break;
            }
        }

        var sales = Formulas.SalesOf(atHome.Sales, hq);
        if (buy == null || sales.Count == 0)
            return null;

        double sellPrice = Formulas.AverageSalePrice(sales);
        var homeListings = Formulas.ListingsOf(atHome.Listings, hq);
        if (homeListings.Count > 0 && homeListings[0].Price < sellPrice)
            sellPrice = homeListings[0].Price;

        double profit = sellPrice - buy.Price;
        double perDay = atHome.PerDay(hq);
        if (profit <= 0 || profit < rules.MinDifference || perDay < rules.MinPerDay)
            return null;

        var row = new BuySellRow();
        row.ItemId = id;
        row.Hq = hq;
        row.BuyWorld = buy.World;
        row.BuyPrice = buy.Price;
        row.HomePrice = sellPrice;
        row.Profit = profit;
        row.PercentCheaper = profit / sellPrice * 100;
        row.PerDay = perDay;
        return row;
    }

    /// <summary>
    /// Every ticked "Rank by" gives 0 to 1 point compared with all other rows, and the points are added together.
    /// Nothing ticked = Deal profit. With an equal score the higher profit comes first.
    /// </summary>
    public static List<BuySellRow> Rank(List<BuySellRow> rows, BuySellRules rules)
    {
        foreach (var row in rows)
            row.Score = 0;
        bool nothing = !rules.ByProfit && !rules.ByPercent && !rules.BySpeed && !rules.ByCheapest;
        if (rules.ByProfit || nothing)
            AddPoints(rows, row => row.Profit, false);
        if (rules.ByPercent)
            AddPoints(rows, row => row.PercentCheaper, false);
        if (rules.BySpeed)
            AddPoints(rows, row => row.PerDay, false);
        if (rules.ByCheapest)
            AddPoints(rows, row => (double)row.BuyPrice, true);

        rows.Sort((a, b) => Compare(a, b));
        return rows.Count > MaxRows ? rows.GetRange(0, MaxRows) : rows;
    }

    private static void AddPoints(List<BuySellRow> rows, Func<BuySellRow, double> value, bool turnAround)
    {
        if (rows.Count == 0)
            return;
        double lowest = value.Invoke(rows[0]);
        double highest = lowest;
        foreach (var row in rows)
        {
            double v = value.Invoke(row);
            lowest = Math.Min(lowest, v);
            highest = Math.Max(highest, v);
        }

        foreach (var row in rows)
        {
            if (highest <= lowest)
            {
                row.Score += 1;   // all rows have the same value
                continue;
            }

            double points = (value.Invoke(row) - lowest) / (highest - lowest);
            row.Score += turnAround ? 1 - points : points;
        }
    }

    private static int Compare(BuySellRow a, BuySellRow b)
    {
        if (Math.Abs(a.Score - b.Score) > 0.000000001)
            return a.Score > b.Score ? -1 : 1;
        if (a.Profit != b.Profit)
            return a.Profit > b.Profit ? -1 : 1;
        if (a.ItemId != b.ItemId)
            return a.ItemId < b.ItemId ? -1 : 1;
        if (a.Hq == b.Hq)
            return 0;
        return a.Hq ? 1 : -1;
    }

    private void AddRow(List<BuySellRow> rows, int id, bool hq, BuySellRules rules)
    {
        string key = KeyOf(id, hq);
        if (!this.buySide.ContainsKey(key) || !this.sellSide.ContainsKey(key))
            return;
        var row = RowOf(id, hq, this.buySide[key].Listings, this.sellSide[key], this.home, rules);
        if (row != null)
            rows.Add(row);
    }

    private void ClearData()
    {
        this.items.Clear();
        this.buySide.Clear();
        this.sellSide.Clear();
        this.Version++;
    }

    private void OnList(int run, string scope, object? answer)
    {
        if (!this.timer.IsCurrent(run))
            return;
        if (answer == null)
        {
            this.failed = true;
            this.timer.Finish(true, this.clock.Ms);
            return;
        }

        this.ClearData();
        var hqItems = new List<int>();
        foreach (var item in (List<RecentItem>)answer)
        {
            if (!this.sellable.Contains(item.ItemId))
                continue;
            this.items.Add(item.ItemId);
            if (this.canBeHq.Contains(item.ItemId))
                hqItems.Add(item.ItemId);
        }

        var nqParts = Requests.Split(this.items, Requests.MaxIds);
        var hqParts = Requests.Split(hqItems, Requests.MaxIds);
        this.partsLeft = (nqParts.Count + hqParts.Count) * 2;
        if (this.partsLeft == 0)
        {
            this.timer.Finish(false, this.clock.Ms);
            return;
        }

        foreach (var part in nqParts)
            this.AskPart(run, scope, part, false);
        foreach (var part in hqParts)
            this.AskPart(run, scope, part, true);
    }

    private void AskPart(int run, string scope, List<int> part, bool hq)
    {
        string homeWorld = this.home;
        string label = part.Count + (hq ? " HQ items on " : " NQ items on ");
        this.loader.Ask("Buy & sell, " + label + scope, Requests.BuySide(scope, part, hq), Loader.KeepPricesMs,
            text => Parser.Prices(text, part, string.Empty), answer => this.OnBuySide(run, scope, hq, answer));
        this.loader.Ask("Buy & sell, " + label + homeWorld, Requests.SellSide(homeWorld, part, hq), Loader.KeepPricesMs,
            text => Parser.Prices(text, part, homeWorld), answer => this.OnSellSide(run, hq, answer));
    }

    private void OnBuySide(int run, string scope, bool hq, object? answer)
    {
        if (!this.timer.IsCurrent(run))
            return;
        if (answer != null)
        {
            var again = new List<int>();
            foreach (var item in (List<ItemPrices>)answer)
            {
                SetPrices(this.buySide, KeyOf(item.ItemId, hq), item);
                if (OnlyHome(item.Listings, this.home))
                    again.Add(item.ItemId);
            }

            foreach (var part in Requests.Split(again, Requests.MaxIds))
            {
                this.partsLeft++;
                this.loader.Ask("Buy & sell, all listings of " + part.Count + " items on " + scope, Requests.BuySideAll(scope, part, hq),
                    Loader.KeepPricesMs, text => Parser.Prices(text, part, string.Empty), result => this.OnBuySideAll(run, hq, result));
            }
        }

        this.PartDone(answer != null);
    }

    private void OnBuySideAll(int run, bool hq, object? answer)
    {
        if (!this.timer.IsCurrent(run))
            return;
        if (answer != null)
        {
            foreach (var item in (List<ItemPrices>)answer)
                SetPrices(this.buySide, KeyOf(item.ItemId, hq), item);
        }

        this.PartDone(answer != null);
    }

    private void OnSellSide(int run, bool hq, object? answer)
    {
        if (!this.timer.IsCurrent(run))
            return;
        if (answer != null)
        {
            foreach (var item in (List<ItemPrices>)answer)
                SetPrices(this.sellSide, KeyOf(item.ItemId, hq), item);
        }

        this.PartDone(answer != null);
    }

    private void PartDone(bool loaded)
    {
        this.Version++;
        if (!loaded)
            this.failed = true;
        this.partsLeft--;
        if (this.partsLeft == 0)
            this.timer.Finish(this.failed, this.clock.Ms);
    }

    /// <summary>True when all 10 listings that were asked for came back and every one is on the home world.</summary>
    public static bool OnlyHome(List<Listing> listings, string homeWorld)
    {
        if (listings.Count < Requests.BuyListings)
            return false;
        foreach (var listing in listings)
        {
            if (!string.Equals(listing.World, homeWorld))
                return false;
        }

        return true;
    }

    private static void SetPrices(Dictionary<string, ItemPrices> side, string key, ItemPrices item)
    {
        side.Remove(key);
        side.Add(key, item);
    }

    private static string KeyOf(int id, bool hq)
    {
        return id + (hq ? "H" : "N");
    }
}
