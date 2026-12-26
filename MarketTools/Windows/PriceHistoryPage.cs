using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using MarketTools.Logic;

namespace MarketTools.Windows;

/// <summary>(12/26) Price history: what did this item sell for in the last 14 days?</summary>
public sealed class PriceHistoryPage
{
    private readonly Plugin plugin;
    private readonly ItemPicker picker;
    private readonly ItemQuery query;
    private object? shownAnswer;
    private List<Sale> sales = new();       // newest first
    private List<DayPrice> days = new();

    public PriceHistoryPage(Plugin plugin, ItemPicker picker)
    {
        this.plugin = plugin;
        this.picker = picker;
        this.query = new ItemQuery(plugin.Loader);
    }

    public void Draw()
    {
        var c = this.plugin.Configuration;
        this.picker.Draw();
        var scope = c.HistoryScope;
        if (Ui.Combo("Scope##history", ref scope, Ui.Scopes))
        {
            c.HistoryScope = scope;
            c.Save();
        }

        ImGui.SameLine();
        if (ImGui.Button("Refresh##history"))
            this.query.Refresh();

        var item = this.picker.Chosen;
        if (item == null)
        {
            this.query.Clear();
            return;
        }

        var name = this.plugin.ScopeName(c.HistoryScope);
        var world = c.HistoryScope == Configuration.MyWorld ? name : string.Empty;
        this.query.Tick("Price history, " + item.Name + " on " + name, Requests.PriceHistory(name, item.Id), text => Parser.History(text, world));
        if (this.query.Loading())
        {
            ImGui.TextDisabled("loading...");
            return;
        }

        if (this.query.Answer() is not List<Sale> answer)
        {
            ImGui.TextColored(Ui.Red, "The request failed (see the log below). Press Refresh to try again.");
            return;
        }

        if (!ReferenceEquals(answer, this.shownAnswer))
        {
            this.shownAnswer = answer;
            this.sales = PriceHistory.NewestFirst(answer);
            this.days = PriceHistory.Days(answer, Ui.LocalOffsets(answer));
        }

        ImGui.TextUnformatted($"{this.sales.Count} sales found in the last 14 days on {name} (200 at most)");
        if (this.sales.Count == 0)
            return;
        this.DrawChart();
        this.DrawTable(c.HistoryRows);
    }

    private static string DayText(int day) => DateTime.UnixEpoch.AddDays(day).ToString("M/d", CultureInfo.InvariantCulture);

    /// <summary>The average sale price of each day. Days without a sale have no point.</summary>
    private void DrawChart()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var lowest = this.days[0];
        var highest = this.days[0];
        foreach (var day in this.days)
        {
            if (day.Average < lowest.Average)
                lowest = day;
            if (day.Average > highest.Average)
                highest = day;
        }

        var origin = ImGui.GetCursorScreenPos();
        var size = new Vector2(ImGui.GetContentRegionAvail().X, 130f * scale);
        var margin = 14f * scale;
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(origin, origin + size, ImGui.GetColorU32(ImGuiCol.FrameBg));

        var firstDay = this.days[0].Day;
        var dayCount = Math.Max(1, this.days[^1].Day - firstDay);
        var priceRange = highest.Average - lowest.Average;
        var color = ImGui.GetColorU32(Ui.Gold);
        var before = Vector2.Zero;
        for (var i = 0; i < this.days.Count; i++)
        {
            var day = this.days[i];
            var x = this.days.Count == 1 ? 0.5f : (day.Day - firstDay) / (float)dayCount;
            var y = priceRange <= 0 ? 0.5f : (float)((day.Average - lowest.Average) / priceRange);
            var point = origin + new Vector2(margin + (x * (size.X - (margin * 2))), size.Y - margin - (y * (size.Y - (margin * 2))));
            if (i > 0)
                draw.AddLine(before, point, color, 2f * scale);
            draw.AddCircleFilled(point, 4f * scale, color);
            var reach = new Vector2(8f * scale, 8f * scale);
            if (ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(point - reach, point + reach))
                ImGui.SetTooltip($"{DayText(day.Day)}: {Formulas.Gil(day.Average)} gil on average ({day.Sales} sales)");
            before = point;
        }

        ImGui.Dummy(size);
        ImGui.TextUnformatted($"Lowest day: {DayText(lowest.Day)}, {Formulas.Gil(lowest.Average)} gil     Highest day: {DayText(highest.Day)}, {Formulas.Gil(highest.Average)} gil");
    }

    private void DrawTable(int maxRows)
    {
        if (!Ui.BeginTable("##mt-history", 6))
            return;
        Ui.Headers(("Date", 1.4f), ("World", 1.5f), ("Q", 0.5f), ("Qty", 0.7f), ("Price each", 1.5f), ("Total", 1.5f));
        for (var i = 0; i < this.sales.Count && i < maxRows; i++)
        {
            var sale = this.sales[i];
            ImGui.TableNextRow();
            Ui.Cell(DateTimeOffset.FromUnixTimeSeconds(sale.Time).ToLocalTime().ToString("M/d HH:mm", CultureInfo.InvariantCulture));
            Ui.Cell(sale.World);
            Ui.Cell(Ui.Quality(sale.Hq));
            Ui.Cell(Formulas.Gil(sale.Quantity));
            Ui.Cell(Formulas.Gil(sale.Price));
            Ui.Cell(Formulas.Gil((double)sale.Price * sale.Quantity));
        }

        ImGui.EndTable();
    }
}
