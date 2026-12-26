using System;
using System.Collections.Generic;
using Dalamud.Configuration;

namespace MarketTools;

/// <summary>(12/26) All settings, saved by Dalamud in the plugin config file.</summary>
[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    // Scopes: 0 = my world, 1 = data center, 2 = region
    public const int MyWorld = 0;
    public const int DataCenter = 1;
    public const int Region = 2;

    public int Version { get; set; } = 1;

    /// <summary>The page that was open last (0 = Best sellers ... 7 = Settings).</summary>
    public int OpenPage { get; set; }

    // ---- Best sellers ----
    public int BestScope { get; set; } = MyWorld;
    public bool BestByGil { get; set; }

    // ---- Buy & sell ----
    public int BuyScope { get; set; } = DataCenter;
    public int BuyMinDifference { get; set; } = 1000;
    public int BuyMinPerDay { get; set; } = 1;
    public bool BuyByProfit { get; set; } = true;
    public bool BuyByPercent { get; set; }
    public bool BuyBySpeed { get; set; } = true;
    public bool BuyByCheapest { get; set; }

    // ---- Price history, Best time to sell, Crafting profit ----
    public int DefaultScope { get; set; } = DataCenter;
    public int HistoryScope { get; set; } = DataCenter;
    public int BestTimeScope { get; set; } = DataCenter;
    public int CraftScope { get; set; } = DataCenter;
    public int HistoryRows { get; set; } = 30;
    public bool CraftSellHq { get; set; } = true;

    // ---- Hover popup ----
    public bool HoverEnabled { get; set; } = true;

    /// <summary>0 = above the item description, 1 = top-center.</summary>
    public int HoverPosition { get; set; }
    public int HoverHeight { get; set; }

    /// <summary>0 = the world you are on, 1 = home world, 2 = data center, 3 = region.</summary>
    public int HoverScope { get; set; } = 2;

    // ---- Market alert ----
    public bool AlertEnabled { get; set; }

    /// <summary>The ticked data centers. Null until a box is changed: then it is the home world's data center.</summary>
    public List<string>? AlertDataCenters { get; set; }
    public int AlertEverySeconds { get; set; } = 60;
    public int AlertDiscount { get; set; } = 80;
    public int AlertMinMedian { get; set; } = 10000;
    public int AlertMinSales { get; set; } = 5;
    public int AlertMinPerDay { get; set; } = 1;
    public int AlertCooldownMinutes { get; set; } = 60;
    public bool AlertChat { get; set; } = true;

    /// <summary>0 = none, 1 - 16 = the game's chat sounds.</summary>
    public int AlertSound { get; set; } = 2;
    public bool AlertPopups { get; set; } = true;
    public bool DealsWindowAtStart { get; set; }

    /// <summary>Keeps every number inside its range (also after the file was edited by hand).</summary>
    public void Normalize()
    {
        this.OpenPage = Math.Clamp(this.OpenPage, 0, 7);
        this.BestScope = Math.Clamp(this.BestScope, MyWorld, DataCenter);
        this.BuyScope = Math.Clamp(this.BuyScope, DataCenter, Region);
        this.BuyMinDifference = Math.Max(0, this.BuyMinDifference);
        this.BuyMinPerDay = Math.Max(0, this.BuyMinPerDay);
        this.DefaultScope = Math.Clamp(this.DefaultScope, MyWorld, Region);
        this.HistoryScope = Math.Clamp(this.HistoryScope, MyWorld, Region);
        this.BestTimeScope = Math.Clamp(this.BestTimeScope, MyWorld, Region);
        this.CraftScope = Math.Clamp(this.CraftScope, MyWorld, Region);
        this.HistoryRows = Math.Clamp(this.HistoryRows, 5, 200);
        this.HoverPosition = Math.Clamp(this.HoverPosition, 0, 1);
        this.HoverHeight = Math.Clamp(this.HoverHeight, -300, 300);
        this.HoverScope = Math.Clamp(this.HoverScope, 0, 3);
        this.AlertEverySeconds = Math.Clamp(this.AlertEverySeconds, 30, 600);
        this.AlertDiscount = Math.Clamp(this.AlertDiscount, 50, 95);
        this.AlertMinMedian = Math.Clamp(this.AlertMinMedian, 1000, 1000000);
        this.AlertMinSales = Math.Clamp(this.AlertMinSales, 3, 20);
        this.AlertMinPerDay = Math.Clamp(this.AlertMinPerDay, 0, 20);
        this.AlertCooldownMinutes = Math.Clamp(this.AlertCooldownMinutes, 5, 240);
        this.AlertSound = Math.Clamp(this.AlertSound, 0, 16);
    }

    public void Save()
    {
        this.Normalize();
        Services.PluginInterface.SavePluginConfig(this);
    }
}
