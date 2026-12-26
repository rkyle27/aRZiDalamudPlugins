using System;
using System.Collections.Generic;

namespace MarketTools.Logic;

/// <summary>(12/26) The numbers of the Market alert page.</summary>
public sealed class AlertRules
{
    public int EverySeconds = 60;
    public int Discount = 80;
    public long MinMedian = 10000;
    public int MinSales = 5;
    public double MinPerDay = 1;
    public int CooldownMinutes = 60;
}

/// <summary>(12/26) A listing far below its usual price.</summary>
public sealed class Deal
{
    public long UnixMs;
    public int ItemId;
    public bool Hq;
    public long Price;
    public int Percent;         // below the median
    public double Median;
    public string World = string.Empty;
    public string DataCenter = string.Empty;
}

/// <summary>(12/26) One item and quality that is looked at in a check.</summary>
public sealed class AlertCase
{
    public int ItemId;
    public bool Hq;
    public bool Retried;                                    // its request failed at the last check: this is the second try
    public List<Listing> Listings = new List<Listing>();    // what the listings request brought
    public Listing? Best;                                   // cheapest new listing
    public double Median;
    public bool OthersKnown;                                // check 2 already passed with 3 other listings
}

/// <summary>(12/26) What is remembered of one data center's last "most recently updated" list.</summary>
public sealed class AlertMemory
{
    public Dictionary<int, long> Times = new Dictionary<int, long>();
    public long Newest;
    public List<AlertCase> Again = new List<AlertCase>();   // failed at the last check
}

/// <summary>(12/26) The listing IDs an item had when it was last checked.</summary>
public sealed class SeenListings
{
    public HashSet<string> Ids = new HashSet<string>();
    public long AtMs;
}

/// <summary>
/// (12/26) Market alert. One check does every ticked data center, one after another: what changed, its 10 cheapest listings
/// (NQ and HQ asked separately), past sales of what is left, and a second look when fewer than 3 other listings are known.
/// </summary>
public sealed class MarketAlert
{
    public const int ListingsPerRequest = 50;
    public const int SalesPerRequest = 25;
    public const int OtherListings = 3;
    public const long KeepSalesMs = 900000;         // 15 minutes
    public const long MaxCheckMs = 900000;          // 15 minutes
    public const long ForgetSeenMs = 21600000;      // 6 hours
    public const long MedianDaysSeconds = 604800;   // 7 days

    public AlertRules Rules = new AlertRules();
    public int LastChecked;         // items of the last finished check
    public int LastFailed;          // failed requests of the last finished check
    public long LastCheckUnixMs;    // 0 = no finished check yet

    private readonly RequestQueue queue;
    private readonly Clock clock;
    private readonly ItemList items;
    private readonly Action<Deal> onDeal;
    private readonly Action<string> log;

    private readonly Dictionary<string, AlertMemory> memory = new Dictionary<string, AlertMemory>();
    private readonly Dictionary<string, SeenListings> seen = new Dictionary<string, SeenListings>();
    private readonly Dictionary<string, long> cooldowns = new Dictionary<string, long>();
    private readonly AnswerCache sales = new AnswerCache(int.MaxValue);

    private bool on;
    private bool checking;
    private long startedAt;
    private long nextAt;
    private int run;                // a new number for every check: answers of an older one are thrown away
    private int checkedItems;
    private int failedRequests;
    private List<string> centers = new List<string>();
    private string center = string.Empty;
    private List<List<AlertCase>> listingParts = new List<List<AlertCase>>();
    private List<AlertCase> needSales = new List<AlertCase>();
    private List<List<int>> salesParts = new List<List<int>>();
    private List<AlertCase> needSecondLook = new List<AlertCase>();
    private List<AlertCase> again = new List<AlertCase>();

    public MarketAlert(RequestQueue queue, Clock clock, ItemList items, Action<Deal> onDeal, Action<string> log)
    {
        this.queue = queue;
        this.clock = clock;
        this.items = items;
        this.onDeal = onDeal;
        this.log = log;
    }

    public bool Checking()
    {
        return this.checking;
    }

    /// <summary>Forgets the kept past sales ("Clear cached answers").</summary>
    public void ClearSales()
    {
        this.sales.Clear();
    }

    /// <summary>Called every frame. "wantOn" is the main switch (and being logged in).</summary>
    public void Tick(bool wantOn, List<string> dataCenters)
    {
        if (!wantOn)
        {
            if (this.on)
                this.SwitchOff();
            return;
        }

        if (!this.on)
        {
            this.on = true;
            this.nextAt = this.clock.Ms;
        }

        if (this.checking && this.clock.Ms - this.startedAt >= MaxCheckMs)
        {
            this.log.Invoke("Market alert: the check did not finish in 15 minutes and was dropped");
            this.checking = false;
            this.nextAt = this.clock.Ms;
        }

        if (this.clock.Ms < this.nextAt)
            return;
        this.nextAt = this.clock.Ms + (this.Rules.EverySeconds * 1000L);
        if (this.checking)
        {
            this.log.Invoke("Market alert: the last check is still running, this one is skipped");
            return;
        }

        if (dataCenters.Count > 0)
            this.StartCheck(dataCenters);
    }

    // ---- the rules of a deal ----

    /// <summary>The cheapest listing that is new, not on a mannequin and not on cooldown (null = none).</summary>
    public Listing? BestNew(List<Listing> listings, int itemId, bool hq, HashSet<string>? known)
    {
        foreach (var listing in Formulas.ListingsOf(listings, hq))
        {
            if (listing.Mannequin)
                continue;
            if (known != null && known.Contains(SeenKey(listing)))
                continue;
            if (this.OnCooldown(itemId, listing.World, hq))
                continue;
            return listing;
        }

        return null;
    }

    /// <summary>At most 3, cheapest first: same quality, a different listing, a different retainer, no mannequin.</summary>
    public static List<Listing> Others(List<Listing> listings, Listing best)
    {
        var others = new List<Listing>();
        foreach (var listing in Formulas.ListingsOf(listings, best.Hq))
        {
            if (listing.Mannequin || string.Equals(SeenKey(listing), SeenKey(best)))
                continue;
            if (string.Equals(listing.Retainer, best.Retainer) && string.Equals(listing.World, best.World))
                continue;
            others.Add(listing);
            if (others.Count == OtherListings)
                break;
        }

        return others;
    }

    /// <summary>True when the price is at least "discount" percent below the usual price.</summary>
    public static bool IsBelow(long price, double usual, int discount)
    {
        return price * 100.0 <= usual * (100 - discount);
    }

    /// <summary>Check 2 with the listings that are known. No other listing = passed (check 1 alone decides).</summary>
    public static bool BelowOthers(Listing best, List<Listing> others, int discount)
    {
        if (others.Count == 0)
            return true;
        double sum = 0;
        foreach (var listing in others)
            sum += listing.Price;
        return IsBelow(best.Price, sum / others.Count, discount);
    }

    /// <summary>The median of the sales of one quality in the last 7 days, or of all of them when those are too few (0 = unknown).</summary>
    public static double UsualPrice(List<Sale> sales, bool hq, int minSales, long nowSeconds)
    {
        var week = new List<long>();
        var all = new List<long>();
        foreach (var sale in sales)
        {
            if (sale.Hq != hq)
                continue;
            all.Add(sale.Price);
            if (nowSeconds - sale.Time <= MedianDaysSeconds)
                week.Add(sale.Price);
        }

        if (week.Count >= minSales)
            return Formulas.Median(week);
        return all.Count >= minSales ? Formulas.Median(all) : 0;
    }

    // ---- one check ----

    private void SwitchOff()
    {
        this.on = false;
        this.checking = false;
        this.run++;
        this.memory.Clear();
    }

    private void StartCheck(List<string> dataCenters)
    {
        this.run++;
        this.checking = true;
        this.startedAt = this.clock.Ms;
        this.checkedItems = 0;
        this.failedRequests = 0;
        this.centers = new List<string>(dataCenters);
        this.Forget(dataCenters);
        this.NextCenter(this.run);
    }

    private void Forget(List<string> dataCenters)
    {
        foreach (var name in new List<string>(this.memory.Keys))
        {
            if (!dataCenters.Contains(name))
                this.memory.Remove(name);
        }

        foreach (var key in new List<string>(this.seen.Keys))
        {
            if (this.clock.Ms - this.seen[key].AtMs >= ForgetSeenMs)
                this.seen.Remove(key);
        }

        foreach (var key in new List<string>(this.cooldowns.Keys))
        {
            if (!this.IsCooling(key))
                this.cooldowns.Remove(key);
        }

        this.sales.DropOlder(KeepSalesMs, this.clock.Ms);
    }

    private void NextCenter(int started)
    {
        if (this.centers.Count == 0)
        {
            this.checking = false;
            this.LastChecked = this.checkedItems;
            this.LastFailed = this.failedRequests;
            this.LastCheckUnixMs = this.clock.UnixMs;
            return;
        }

        this.center = this.centers[0];
        this.centers.RemoveAt(0);
        string name = this.center;
        this.queue.Ask("Market alert, item list of " + name, Requests.RecentDataCenter(name), Requests.AlertTimeoutMs,
            text => Parser.Recent(text), answer => this.OnRecent(started, answer));
    }

    /// <summary>Step 1: what changed?</summary>
    private void OnRecent(int started, object? answer)
    {
        if (started != this.run || !this.checking)
            return;
        if (answer == null)
        {
            this.failedRequests++;
            this.NextCenter(started);
            return;
        }

        var recent = (List<RecentItem>)answer;
        bool first = !this.memory.ContainsKey(this.center);
        var last = first ? new AlertMemory() : this.memory[this.center];
        var now = new AlertMemory();
        var nq = new List<AlertCase>();
        var hq = new List<AlertCase>();
        foreach (var item in last.Again)
        {
            if (item.Hq)
                hq.Add(item);
            else
                nq.Add(item);
        }

        foreach (var item in recent)
        {
            now.Times.Add(item.ItemId, item.UploadedMs);
            now.Newest = Math.Max(now.Newest, item.UploadedMs);
            if (first || this.items.Find(item.ItemId) == null)
                continue;
            long before = last.Times.ContainsKey(item.ItemId) ? last.Times[item.ItemId] : last.Newest;
            if (item.UploadedMs <= before)
                continue;
            this.checkedItems++;
            AddCase(nq, item.ItemId, false);
            if (this.items.HqItems.Contains(item.ItemId))
                AddCase(hq, item.ItemId, true);
        }

        this.memory.Remove(this.center);
        this.memory.Add(this.center, now);
        this.again = now.Again;
        this.listingParts = new List<List<AlertCase>>();
        SplitCases(this.listingParts, nq);
        SplitCases(this.listingParts, hq);
        this.needSales = new List<AlertCase>();
        this.needSecondLook = new List<AlertCase>();
        this.NextListings(started);
    }

    private static void AddCase(List<AlertCase> cases, int itemId, bool hq)
    {
        foreach (var known in cases)
        {
            if (known.ItemId == itemId)
            {
                known.Retried = false;   // failed at the last check, and changed again since then
                return;
            }
        }

        var item = new AlertCase();
        item.ItemId = itemId;
        item.Hq = hq;
        cases.Add(item);
    }

    private static void SplitCases(List<List<AlertCase>> parts, List<AlertCase> cases)
    {
        for (int i = 0; i < cases.Count; i += ListingsPerRequest)
            parts.Add(cases.GetRange(i, Math.Min(ListingsPerRequest, cases.Count - i)));
    }

    /// <summary>Step 2: the 10 cheapest listings of the changed items.</summary>
    private void NextListings(int started)
    {
        if (this.listingParts.Count == 0)
        {
            this.StartSales(started);
            return;
        }

        var part = this.listingParts[0];
        this.listingParts.RemoveAt(0);
        bool hq = part[0].Hq;
        var ids = new List<int>();
        foreach (var item in part)
            ids.Add(item.ItemId);
        ids.Sort();
        this.queue.Ask("Market alert, listings of " + ids.Count + (hq ? " HQ items on " : " NQ items on ") + this.center,
            Requests.AlertListings(this.center, ids, hq), Requests.AlertTimeoutMs, text => Parser.Prices(text, ids, string.Empty),
            answer => this.OnListings(started, part, answer));
    }

    private void OnListings(int started, List<AlertCase> part, object? answer)
    {
        if (started != this.run || !this.checking)
            return;
        if (answer == null)
        {
            this.failedRequests++;
            foreach (var item in part)
                this.AskAgain(item);
            this.NextListings(started);
            return;
        }

        foreach (var item in part)
        {
            item.Listings = new List<Listing>();
            foreach (var prices in (List<ItemPrices>)answer)
            {
                if (prices.ItemId == item.ItemId)
                    item.Listings = prices.Listings;
            }

            this.LookAtListings(item);
        }

        this.NextListings(started);
    }

    private void LookAtListings(AlertCase item)
    {
        string key = this.CaseKey(item);
        HashSet<string>? known = this.seen.ContainsKey(key) ? this.seen[key].Ids : null;
        item.Best = this.BestNew(item.Listings, item.ItemId, item.Hq, known);
        if (item.Best == null)
        {
            this.Remember(item);
            return;
        }

        // Fewer than 3 others: check 2 is not known yet, because more listings can raise their average.
        var others = Others(item.Listings, item.Best);
        item.OthersKnown = others.Count == OtherListings;
        if (item.OthersKnown && !BelowOthers(item.Best, others, this.Rules.Discount))
        {
            this.Remember(item);
            return;
        }

        this.needSales.Add(item);
    }

    /// <summary>Step 3: past sales of the items that are left.</summary>
    private void StartSales(int started)
    {
        var ids = new List<int>();
        foreach (var item in this.needSales)
        {
            if (!ids.Contains(item.ItemId) && this.KeptSales(item.ItemId) == null)
                ids.Add(item.ItemId);
        }

        this.salesParts = Requests.Split(ids, SalesPerRequest);
        this.NextSales(started);
    }

    private void NextSales(int started)
    {
        if (this.salesParts.Count == 0)
        {
            foreach (var item in this.needSales)
                this.LookAtSales(item);
            this.NextSecondLook(started);
            return;
        }

        var part = this.salesParts[0];
        this.salesParts.RemoveAt(0);
        this.queue.Ask("Market alert, past sales of " + part.Count + " items on " + this.center, Requests.AlertSales(this.center, part),
            Requests.AlertTimeoutMs, text => Parser.Prices(text, part, string.Empty), answer => this.OnSales(started, part, answer));
    }

    private void OnSales(int started, List<int> part, object? answer)
    {
        if (started != this.run || !this.checking)
            return;
        if (answer == null)
        {
            this.failedRequests++;
        }
        else
        {
            foreach (int id in part)
                this.sales.Put(this.SalesKey(id), new ItemPrices(), this.clock.Ms);   // stays empty when it is not in the answer
            foreach (var prices in (List<ItemPrices>)answer)
                this.sales.Put(this.SalesKey(prices.ItemId), prices, this.clock.Ms);
        }

        this.NextSales(started);
    }

    private void LookAtSales(AlertCase item)
    {
        var past = this.KeptSales(item.ItemId);
        if (past == null)
        {
            this.AskAgain(item);   // its request failed
            return;
        }

        this.Remember(item);
        if (item.Best == null)
            return;
        item.Median = UsualPrice(past.Sales, item.Hq, this.Rules.MinSales, this.clock.UnixMs / 1000);
        if (item.Median <= 0 || item.Median < this.Rules.MinMedian)
            return;
        if (past.PerDay(item.Hq) < this.Rules.MinPerDay)
            return;
        if (!IsBelow(item.Best.Price, item.Median, this.Rules.Discount))
            return;
        if (item.OthersKnown)
            this.Tell(item, item.Best);
        else
            this.needSecondLook.Add(item);
    }

    /// <summary>Step 4: 30 listings of that quality, only when the first 10 held fewer than 3 others.</summary>
    private void NextSecondLook(int started)
    {
        if (this.needSecondLook.Count == 0)
        {
            this.NextCenter(started);
            return;
        }

        var item = this.needSecondLook[0];
        this.needSecondLook.RemoveAt(0);
        var ids = Requests.One(item.ItemId);
        this.queue.Ask("Market alert, second look at " + this.items.NameOf(item.ItemId) + " on " + this.center,
            Requests.AlertSecondLook(this.center, item.ItemId, item.Hq), Requests.AlertTimeoutMs,
            text => Parser.Prices(text, ids, string.Empty), answer => this.OnSecondLook(started, item, answer));
    }

    private void OnSecondLook(int started, AlertCase item, object? answer)
    {
        if (started != this.run || !this.checking)
            return;
        bool passed = true;     // when this request fails, check 1 alone decides
        if (answer == null)
        {
            this.failedRequests++;
        }
        else if (item.Best != null)
        {
            foreach (var prices in (List<ItemPrices>)answer)
                passed = BelowOthers(item.Best, Others(prices.Listings, item.Best), this.Rules.Discount);
        }

        if (passed && item.Best != null)
            this.Tell(item, item.Best);
        this.NextSecondLook(started);
    }

    /// <summary>Step 5: tell about the deal and start its cooldown.</summary>
    private void Tell(AlertCase item, Listing best)
    {
        var deal = new Deal();
        deal.UnixMs = this.clock.UnixMs;
        deal.ItemId = item.ItemId;
        deal.Hq = item.Hq;
        deal.Price = best.Price;
        deal.Percent = (int)Math.Floor((item.Median - best.Price) * 100 / item.Median);
        deal.Median = item.Median;
        deal.World = best.World;
        deal.DataCenter = this.center;
        string key = CooldownKey(item.ItemId, best.World, item.Hq);
        this.cooldowns.Remove(key);
        this.cooldowns.Add(key, this.clock.Ms);
        this.onDeal.Invoke(deal);
    }

    /// <summary>A failed request: its items are asked for once more at the next check, and their new listings still count as new.</summary>
    private void AskAgain(AlertCase item)
    {
        if (item.Retried)
            return;
        var next = new AlertCase();
        next.ItemId = item.ItemId;
        next.Hq = item.Hq;
        next.Retried = true;
        this.again.Add(next);
    }

    private void Remember(AlertCase item)
    {
        var listings = new SeenListings();
        listings.AtMs = this.clock.Ms;
        foreach (var listing in item.Listings)
            listings.Ids.Add(SeenKey(listing));
        string key = this.CaseKey(item);
        this.seen.Remove(key);
        this.seen.Add(key, listings);
    }

    private ItemPrices? KeptSales(int itemId)
    {
        return (ItemPrices?)this.sales.Fresh(this.SalesKey(itemId), KeepSalesMs, this.clock.Ms);
    }

    private bool OnCooldown(int itemId, string world, bool hq)
    {
        return this.IsCooling(CooldownKey(itemId, world, hq));
    }

    private bool IsCooling(string key)
    {
        return this.cooldowns.ContainsKey(key) && this.clock.Ms - this.cooldowns[key] < this.Rules.CooldownMinutes * 60000L;
    }

    private string CaseKey(AlertCase item)
    {
        return this.center + "/" + item.ItemId + (item.Hq ? "H" : "N");
    }

    private string SalesKey(int itemId)
    {
        return this.center + "/" + itemId;
    }

    private static string CooldownKey(int itemId, string world, bool hq)
    {
        return itemId + "/" + world + (hq ? "/H" : "/N");
    }

    /// <summary>A listing ID can be used on two worlds, so the world belongs to it.</summary>
    private static string SeenKey(Listing listing)
    {
        return listing.World + "/" + listing.Id;
    }
}
