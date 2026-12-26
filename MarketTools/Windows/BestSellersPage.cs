using System;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using MarketTools.Logic;

namespace MarketTools.Windows;

/// <summary>(12/26) Best sellers: what sells most, or earns most gil per day?</summary>
public sealed class BestSellersPage
{
    private static readonly string[] ScopeNames = { "My world", "My data center" };
    private static readonly string[] RankNames = { "Sold per day", "Gil per day" };

    private readonly Plugin plugin;
    private readonly Action<int> openItem;
    private readonly BestSellers data;
    private List<BestSellerRow> rows = new();
    private int shownVersion = -1;
    private bool shownByGil;

    public BestSellersPage(Plugin plugin, Action<int> openItem)
    {
        this.plugin = plugin;
        this.openItem = openItem;
        this.data = new BestSellers(plugin.Loader, plugin.Clock, plugin.GameData.Items.Sellable);
    }

    public void Draw()
    {
        var c = this.plugin.Configuration;
        var scope = c.BestScope;
        if (Ui.Combo("Scope##best", ref scope, ScopeNames))
        {
            c.BestScope = scope;
            c.Save();
        }

        ImGui.SameLine();
        var rank = c.BestByGil ? 1 : 0;
        if (Ui.Combo("Rank by##best", ref rank, RankNames))
        {
            c.BestByGil = rank == 1;
            c.Save();
        }

        var name = this.plugin.ScopeName(c.BestScope);
        var dataCenter = c.BestScope == Configuration.DataCenter;
        ImGui.SameLine();
        if (ImGui.Button("Refresh##best") && !this.data.Loading())
            this.data.Load(name, dataCenter);
        this.data.Tick(name, dataCenter);

        if (this.data.Loading())
            ImGui.TextDisabled("loading...");
        else if (this.data.Failed())
            ImGui.TextColored(Ui.Red, "A request failed (see the log below). It is tried again after 1 minute.");
        else
            ImGui.TextDisabled("Ranks the 200 items that were updated most recently, not every item in the game. Click an item for its price history.");

        if (this.shownVersion != this.data.Version || this.shownByGil != c.BestByGil)
        {
            this.rows = this.data.Rows(c.BestByGil);
            this.shownVersion = this.data.Version;
            this.shownByGil = c.BestByGil;
        }

        if (!Ui.BeginTable("##mt-best", 5))
            return;
        Ui.Headers(("Item", 4f), ("Q", 0.5f), ("Sold/day", 1.2f), ("Avg price", 1.5f), ("Gil/day", 1.8f));
        var clicked = 0;
        for (var i = 0; i < this.rows.Count; i++)
        {
            var row = this.rows[i];
            ImGui.TableNextRow();
            if (Ui.ItemCell(this.plugin.GameData.NameOf(row.ItemId), i))
                clicked = row.ItemId;
            Ui.Cell(Ui.Quality(row.Hq));
            Ui.Cell(Formulas.PerDay(row.PerDay));
            Ui.Cell(Formulas.Gil(row.AveragePrice));
            Ui.Cell(Formulas.Gil(row.GilPerDay));
        }

        ImGui.EndTable();
        if (clicked != 0)
            this.openItem(clicked);
    }
}
