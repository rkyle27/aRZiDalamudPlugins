using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using MarketTools.Logic;

namespace MarketTools.Windows;

/// <summary>(12/26) Best time to sell: on which weekday and at which hours does this item sell most?</summary>
public sealed class BestTimePage
{
    private readonly Plugin plugin;
    private readonly ItemPicker picker;
    private readonly ItemQuery query;
    private object? shownAnswer;
    private BestTime result = new();

    public BestTimePage(Plugin plugin, ItemPicker picker)
    {
        this.plugin = plugin;
        this.picker = picker;
        this.query = new ItemQuery(plugin.Loader);
    }

    public void Draw()
    {
        var c = this.plugin.Configuration;
        this.picker.Draw();
        var scope = c.BestTimeScope;
        if (Ui.Combo("Scope##time", ref scope, Ui.Scopes))
        {
            c.BestTimeScope = scope;
            c.Save();
        }

        ImGui.SameLine();
        if (ImGui.Button("Refresh##time"))
            this.query.Refresh();

        var item = this.picker.Chosen;
        if (item == null)
        {
            this.query.Clear();
            return;
        }

        var name = this.plugin.ScopeName(c.BestTimeScope);
        this.query.Tick("Best time to sell, " + item.Name + " on " + name, Requests.BestTime(name, item.Id), text => Parser.History(text, string.Empty));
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
            this.result = BestTime.Of(answer, Ui.LocalOffsets(answer));
        }

        var r = this.result;
        ImGui.TextUnformatted($"{r.Total} sales in the last 14 days on {name} (500 at most), in your computer's local time");
        if (r.Total == 0)
            return;
        ImGui.TextColored(Ui.Green, $"Best weekday: {(DayOfWeek)r.BestWeekday} ({r.WeekdaySales[r.BestWeekday]} sales)");
        ImGui.TextColored(Ui.Green, $"Best 3 hours: {BestTime.HoursText(r.BestStart)} ({r.BestWindowSales} sales)");
        ImGui.Spacing();
        DrawWeekdays(r);
        ImGui.Spacing();
        DrawBlocks(r);
    }

    private static void DrawWeekdays(BestTime r)
    {
        if (!ImGui.BeginTable("##mt-weekdays", 4, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
            return;
        ImGui.TableSetupColumn("Weekday", ImGuiTableColumnFlags.WidthStretch, 1.2f);
        ImGui.TableSetupColumn("Sales", ImGuiTableColumnFlags.WidthStretch, 0.7f);
        ImGui.TableSetupColumn("Units", ImGuiTableColumnFlags.WidthStretch, 0.7f);
        ImGui.TableSetupColumn("##bar", ImGuiTableColumnFlags.WidthStretch, 4f);
        ImGui.TableHeadersRow();
        for (var day = 0; day < 7; day++)
        {
            ImGui.TableNextRow();
            Ui.Cell(((DayOfWeek)day).ToString());
            Ui.Cell(Formulas.Gil(r.WeekdaySales[day]));
            Ui.Cell(Formulas.Gil(r.WeekdayUnits[day]));
            Bar(r.WeekdaySales[day], r.WeekdaySales[r.BestWeekday]);
        }

        ImGui.EndTable();
    }

    private static void DrawBlocks(BestTime r)
    {
        if (!ImGui.BeginTable("##mt-blocks", 3, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
            return;
        ImGui.TableSetupColumn("Hours", ImGuiTableColumnFlags.WidthStretch, 1.2f);
        ImGui.TableSetupColumn("Sales", ImGuiTableColumnFlags.WidthStretch, 0.7f);
        ImGui.TableSetupColumn("##bar", ImGuiTableColumnFlags.WidthStretch, 4.7f);
        ImGui.TableHeadersRow();
        var most = 0;
        foreach (var count in r.BlockSales)
            most = Math.Max(most, count);
        for (var block = 0; block < r.BlockSales.Count; block++)
        {
            ImGui.TableNextRow();
            Ui.Cell(BestTime.HoursText(block * 3));
            Ui.Cell(Formulas.Gil(r.BlockSales[block]));
            Bar(r.BlockSales[block], most);
        }

        ImGui.EndTable();
    }

    private static void Bar(int value, int most)
    {
        ImGui.TableNextColumn();
        ImGui.ProgressBar(most > 0 ? value / (float)most : 0f, new Vector2(-1f, ImGui.GetTextLineHeight()), " ");
    }
}
