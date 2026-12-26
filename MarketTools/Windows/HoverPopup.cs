using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using MarketTools.Logic;

namespace MarketTools.Windows;

/// <summary>
/// (12/26) The small window with the prices of the item the mouse is on. It takes no clicks. It stands above the game's item
/// description; when there is no room above, it stands beside it. The other place is the top-center of the screen.
/// </summary>
public sealed class HoverPopup
{
    private const string DescriptionAddon = "ItemDetail";
    private const ImGuiWindowFlags Flags =
        ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoScrollbar |
        ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoSavedSettings |
        ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoInputs;

    private readonly Plugin plugin;
    private Vector2 lastSize = new(260, 200);

    public HoverPopup(Plugin plugin) => this.plugin = plugin;

    public void Draw()
    {
        if (!this.plugin.Configuration.HoverEnabled || this.plugin.HoveredItem == 0)
            return;
        var item = this.plugin.GameData.Items.Find(this.plugin.HoveredItem);
        var scope = this.plugin.HoverScopeName;
        if (item == null || scope.Length == 0)
            return;

        ImGui.SetNextWindowPos(this.Place(), ImGuiCond.Always);
        if (ImGui.Begin("##MarketToolsHover", Flags))
        {
            this.DrawContent(item, scope);
            this.lastSize = ImGui.GetWindowSize();
        }

        ImGui.End();
    }

    private Vector2 Place()
    {
        var c = this.plugin.Configuration;
        var screen = ImGuiHelpers.MainViewport;
        var gap = 4f * ImGuiHelpers.GlobalScale;
        var addon = Services.GameGui.GetAddonByName(DescriptionAddon);
        if (c.HoverPosition == 1 || addon.IsNull || !addon.IsVisible)
            return screen.Pos + new Vector2((screen.Size.X - this.lastSize.X) / 2f, (gap * 2f) + c.HoverHeight);

        var x = (float)addon.X;
        var y = addon.Y - this.lastSize.Y - gap + c.HoverHeight;
        if (addon.Y - this.lastSize.Y - gap < 0)
        {
            // no room above: beside it, on the right when there is room, otherwise on the left
            x = addon.X + addon.ScaledWidth + gap;
            if (x + this.lastSize.X > screen.Size.X)
                x = addon.X - this.lastSize.X - gap;
            y = addon.Y + c.HoverHeight;
        }

        x = Math.Clamp(x, 0f, Math.Max(0f, screen.Size.X - this.lastSize.X));
        y = Math.Clamp(y, 0f, Math.Max(0f, screen.Size.Y - this.lastSize.Y));
        return screen.Pos + new Vector2(x, y);
    }

    private void DrawContent(MarketItem item, string scope)
    {
        ImGui.TextColored(Ui.Gold, item.Name);
        ImGui.TextDisabled("Prices from " + scope);
        var prices = this.plugin.Hover.Prices(item.Id, scope);
        if (prices == null)
        {
            ImGui.TextDisabled(this.plugin.Hover.Failed(item.Id, scope) ? "The prices could not be loaded." : "loading...");
        }
        else
        {
            this.DrawQuality("NQ", HoverPrices.QualityOf(prices, false));
            if (item.CanBeHq)
                this.DrawQuality("HQ", HoverPrices.QualityOf(prices, true));
        }

        ImGui.Separator();
        ImGui.TextUnformatted($"NPC sell price: {Formulas.Gil(item.NpcPrice)} gil");
        if (prices != null)
        {
            var age = prices.UploadedMs > 0 ? Formulas.Age(this.plugin.Clock.UnixMs - prices.UploadedMs) : "unknown";
            ImGui.TextUnformatted("Prices updated: " + age);
        }

        var (nq, hq) = GameData.Owned(item.Id);
        ImGui.TextUnformatted(item.CanBeHq ? $"You own: {nq} NQ, {hq} HQ" : $"You own: {nq}");
    }

    private void DrawQuality(string name, HoverQuality quality)
    {
        ImGui.Separator();
        ImGui.TextUnformatted($"{name}: {quality.Listed} listed");
        foreach (var listing in quality.Cheapest)
        {
            var world = this.plugin.HoverScopeIsWorld ? string.Empty : "  " + listing.World;
            ImGui.TextUnformatted($"   {Formulas.Gil(listing.Price)} x {listing.Quantity}{world}");
        }

        var average = quality.AveragePrice > 0 ? Formulas.Gil(quality.AveragePrice) + " gil" : "-";
        ImGui.TextDisabled($"   average sale {average}, {Formulas.PerDay(quality.PerDay)} sales per day");
    }
}
