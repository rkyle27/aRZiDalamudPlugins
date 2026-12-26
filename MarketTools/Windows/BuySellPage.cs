using System;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using MarketTools.Logic;

namespace MarketTools.Windows;

/// <summary>(12/26) Buy and sell: what can I buy cheaper on another world and sell at home for a profit?</summary>
public sealed class BuySellPage
{
    private static readonly string[] BuyOnNames = { string.Empty, "Data center", "Whole region" };

    private readonly Plugin plugin;
    private readonly Action<int> openItem;
    private readonly BuySell data;
    private List<BuySellRow> rows = new();
    private int shownVersion = -1;
    private bool rulesChanged;

    public BuySellPage(Plugin plugin, Action<int> openItem)
    {
        this.plugin = plugin;
        this.openItem = openItem;
        this.data = new BuySell(plugin.Loader, plugin.Clock, plugin.GameData.Items.Sellable, plugin.GameData.Items.HqItems);
    }

    public void Draw()
    {
        var c = this.plugin.Configuration;
        this.DrawSettings(c);

        var home = this.plugin.ScopeName(Configuration.MyWorld);
        var scope = this.plugin.ScopeName(c.BuyScope);
        ImGui.SameLine();
        if (ImGui.Button("Refresh##buy") && !this.data.Loading())
            this.data.Load(home, scope);
        this.data.Tick(home, scope);

        if (this.data.Loading())
            ImGui.TextDisabled("loading...");
        else if (this.data.Failed())
            ImGui.TextColored(Ui.Red, "A request failed (see the log below). It is tried again after 1 minute.");
        else
            ImGui.TextDisabled("Market tax is not included. Click an item for its price history.");

        if (this.shownVersion != this.data.Version || this.rulesChanged)
        {
            this.rows = this.data.Rows(RulesOf(c));
            this.shownVersion = this.data.Version;
            this.rulesChanged = false;
        }

        this.DrawTable();
    }

    private static BuySellRules RulesOf(Configuration c) => new()
    {
        MinDifference = c.BuyMinDifference,
        MinPerDay = c.BuyMinPerDay,
        ByProfit = c.BuyByProfit,
        ByPercent = c.BuyByPercent,
        BySpeed = c.BuyBySpeed,
        ByCheapest = c.BuyByCheapest,
    };

    private void DrawSettings(Configuration c)
    {
        var changed = false;
        var scope = c.BuyScope;
        if (Ui.Combo("Buy on", ref scope, BuyOnNames, 1))
        {
            c.BuyScope = scope;
            changed = true;
        }

        var difference = c.BuyMinDifference;
        ImGui.SetNextItemWidth(150f * ImGuiHelpers.GlobalScale);
        if (ImGui.InputInt("Min. price difference (gil)", ref difference, 100, 1000))
        {
            c.BuyMinDifference = Math.Max(0, difference);
            changed = true;
        }

        ImGui.SameLine();
        var perDay = c.BuyMinPerDay;
        ImGui.SetNextItemWidth(110f * ImGuiHelpers.GlobalScale);
        if (ImGui.InputInt("Min. sales per day", ref perDay, 1))
        {
            c.BuyMinPerDay = Math.Max(0, perDay);
            changed = true;
        }

        ImGui.TextUnformatted("Rank by:");
        ImGui.SameLine();
        var profit = c.BuyByProfit;
        if (ImGui.Checkbox("Deal profit", ref profit))
        {
            c.BuyByProfit = profit;
            changed = true;
        }

        ImGui.SameLine();
        var percent = c.BuyByPercent;
        if (ImGui.Checkbox("Percent cheaper", ref percent))
        {
            c.BuyByPercent = percent;
            changed = true;
        }

        ImGui.SameLine();
        var speed = c.BuyBySpeed;
        if (ImGui.Checkbox("Sells fastest", ref speed))
        {
            c.BuyBySpeed = speed;
            changed = true;
        }

        ImGui.SameLine();
        var cheapest = c.BuyByCheapest;
        if (ImGui.Checkbox("Cheapest to buy", ref cheapest))
        {
            c.BuyByCheapest = cheapest;
            changed = true;
        }

        if (changed)
        {
            this.rulesChanged = true;
            c.Save();
        }
    }

    private void DrawTable()
    {
        if (!Ui.BeginTable("##mt-buy", 8))
            return;
        Ui.Headers(("Item", 3.5f), ("Q", 0.5f), ("Buy on", 1.4f), ("Buy price", 1.3f),
                   ("Home price", 1.3f), ("Profit", 1.3f), ("% cheaper", 1f), ("Sales/day", 1f));
        var clicked = 0;
        for (var i = 0; i < this.rows.Count; i++)
        {
            var row = this.rows[i];
            ImGui.TableNextRow();
            if (Ui.ItemCell(this.plugin.GameData.NameOf(row.ItemId), i))
                clicked = row.ItemId;
            Ui.Cell(Ui.Quality(row.Hq));
            Ui.Cell(row.BuyWorld);
            Ui.Cell(Formulas.Gil(row.BuyPrice));
            Ui.Cell(Formulas.Gil(row.HomePrice));
            Ui.Cell(Formulas.Gil(row.Profit));
            Ui.Cell(Formulas.Gil(row.PercentCheaper) + "%");
            Ui.Cell(Formulas.PerDay(row.PerDay));
        }

        ImGui.EndTable();
        if (clicked != 0)
            this.openItem(clicked);
    }
}
