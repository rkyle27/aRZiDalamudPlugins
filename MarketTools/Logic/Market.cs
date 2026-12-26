using System.Collections.Generic;

namespace MarketTools.Logic;

/// <summary>(12/26) One thing for sale now.</summary>
public sealed class Listing
{
    public string Id = string.Empty;
    public long Price;              // price per unit
    public int Quantity;
    public bool Hq;
    public string World = string.Empty;
    public string Retainer = string.Empty;
    public bool Mannequin;
}

/// <summary>(12/26) One thing that was sold.</summary>
public sealed class Sale
{
    public long Price;              // price per unit
    public int Quantity;
    public bool Hq;
    public long Time;               // Unix time in SECONDS
    public string World = string.Empty;
}

/// <summary>(12/26) The answer of a price request for one item.</summary>
public sealed class ItemPrices
{
    public int ItemId;
    public List<Listing> Listings = new List<Listing>();
    public List<Sale> Sales = new List<Sale>();
    public double NqPerDay;
    public double HqPerDay;
    public double Average;          // 0 = Universalis has none (same for the next two)
    public double AverageNq;
    public double AverageHq;
    public long UploadedMs;         // Unix time in MILLISECONDS

    public double PerDay(bool hq)
    {
        return hq ? this.HqPerDay : this.NqPerDay;
    }
}

/// <summary>(12/26) One row of "most recently updated".</summary>
public sealed class RecentItem
{
    public int ItemId;
    public long UploadedMs;         // Unix time in MILLISECONDS
}

/// <summary>(12/26) The aggregated data of one item and quality (0 = missing).</summary>
public sealed class Aggregate
{
    public int ItemId;
    public bool Hq;
    public double PerDay;
    public double AveragePrice;
}

/// <summary>(12/26) The time now: Ms only counts up (for waiting), UnixMs is the date (for sale times).</summary>
public sealed class Clock
{
    public long Ms;
    public long UnixMs;
}
