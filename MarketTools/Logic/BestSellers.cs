using System;
using System.Collections.Generic;

namespace MarketTools.Logic;

/// <summary>(12/26) One row of Best sellers.</summary>
public sealed class BestSellerRow
{
    public int ItemId;
    public bool Hq;
    public double PerDay;
    public double AveragePrice;
    public double GilPerDay;
}

/// <summary>(12/26) Best sellers: the 200 most recently updated items of the scope, ranked by sales or by gil per day.</summary>
public sealed class BestSellers
{
    public const int MaxRows = 50;

    public int Version;     // goes up whenever the rows can be different

    private readonly Loader loader;
    private readonly Clock clock;
    private readonly HashSet<int> sellable;
    private readonly ReloadTimer timer = new ReloadTimer();
    private readonly List<Aggregate> data = new List<Aggregate>();
    private int partsLeft;
    private bool failed;

    public BestSellers(Loader loader, Clock clock, HashSet<int> sellable)
    {
        this.loader = loader;
        this.clock = clock;
        this.sellable = sellable;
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
    public void Tick(string scope, bool dataCenter)
    {
        if (this.timer.Due(scope, this.clock.Ms))
            this.Load(scope, dataCenter);
    }

    /// <summary>Refresh: a new item list. Prices younger than 5 minutes are used again.</summary>
    public void Load(string scope, bool dataCenter)
    {
        if (!string.Equals(scope, this.timer.Key()))
            this.data.Clear();
        this.Version++;
        this.failed = false;
        int run = this.timer.Start(scope);
        string url = dataCenter ? Requests.RecentDataCenter(scope) : Requests.RecentWorld(scope);
        this.loader.AskNew("Best sellers, item list of " + scope, url, text => Parser.Recent(text),
            answer => this.OnList(run, scope, dataCenter, answer));
    }

    /// <summary>The top 50, from high to low.</summary>
    public List<BestSellerRow> Rows(bool byGil)
    {
        return Rank(this.data, byGil);
    }

    public static List<BestSellerRow> Rank(List<Aggregate> data, bool byGil)
    {
        var rows = new List<BestSellerRow>();
        foreach (var item in data)
        {
            if (item.PerDay <= 0 || item.AveragePrice <= 0)
                continue;
            var row = new BestSellerRow();
            row.ItemId = item.ItemId;
            row.Hq = item.Hq;
            row.PerDay = item.PerDay;
            row.AveragePrice = item.AveragePrice;
            row.GilPerDay = item.PerDay * item.AveragePrice;
            rows.Add(row);
        }

        rows.Sort((a, b) => Compare(a, b, byGil));
        return rows.Count > MaxRows ? rows.GetRange(0, MaxRows) : rows;
    }

    private static int Compare(BestSellerRow a, BestSellerRow b, bool byGil)
    {
        double left = byGil ? a.GilPerDay : a.PerDay;
        double right = byGil ? b.GilPerDay : b.PerDay;
        if (left != right)
            return left > right ? -1 : 1;
        if (a.ItemId != b.ItemId)
            return a.ItemId < b.ItemId ? -1 : 1;
        if (a.Hq == b.Hq)
            return 0;
        return a.Hq ? 1 : -1;
    }

    private void OnList(int run, string scope, bool dataCenter, object? answer)
    {
        if (!this.timer.IsCurrent(run))
            return;
        if (answer == null)
        {
            this.failed = true;
            this.timer.Finish(true, this.clock.Ms);
            return;
        }

        var ids = new List<int>();
        foreach (var item in (List<RecentItem>)answer)
        {
            if (this.sellable.Contains(item.ItemId))
                ids.Add(item.ItemId);
        }

        this.data.Clear();
        this.Version++;
        var parts = Requests.Split(ids, Requests.MaxIds);
        this.partsLeft = parts.Count;
        if (parts.Count == 0)
        {
            this.timer.Finish(false, this.clock.Ms);
            return;
        }

        string part = dataCenter ? "dc" : "world";
        foreach (var p in parts)
        {
            this.loader.Ask("Best sellers, sales of " + p.Count + " items on " + scope, Requests.Aggregated(scope, p), Loader.KeepPricesMs,
                text => Parser.Aggregated(text, part), result => this.OnPart(run, result));
        }
    }

    private void OnPart(int run, object? answer)
    {
        if (!this.timer.IsCurrent(run))
            return;
        if (answer == null)
            this.failed = true;
        else
            this.data.AddRange((List<Aggregate>)answer);
        this.Version++;
        this.partsLeft--;
        if (this.partsLeft == 0)
            this.timer.Finish(this.failed, this.clock.Ms);
    }
}
