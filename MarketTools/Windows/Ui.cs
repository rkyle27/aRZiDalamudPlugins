using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using MarketTools.Logic;

namespace MarketTools.Windows;

/// <summary>(12/26) Small drawing helpers that several pages use.</summary>
internal static class Ui
{
    public static readonly Vector4 Green = new(0.45f, 0.9f, 0.45f, 1f);
    public static readonly Vector4 Red = new(1f, 0.45f, 0.4f, 1f);
    public static readonly Vector4 Gold = new(1f, 200 / 255f, 60 / 255f, 1f);
    public static readonly string[] Scopes = { "My world", "Data center", "Region" };

    private const ImGuiTableFlags TableFlags = ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY |
                                               ImGuiTableFlags.SizingStretchProp;

    /// <summary>A table that fills the rest of the page (and is never too low to read).</summary>
    public static bool BeginTable(string id, int columns)
    {
        var height = Math.Max(ImGui.GetContentRegionAvail().Y, 140f * ImGuiHelpers.GlobalScale);
        return ImGui.BeginTable(id, columns, TableFlags, new Vector2(0, height));
    }

    /// <summary>The names of the columns; they stay visible while the rows scroll.</summary>
    public static void Headers(params (string Name, float Width)[] columns)
    {
        foreach (var column in columns)
            ImGui.TableSetupColumn(column.Name, ImGuiTableColumnFlags.WidthStretch, column.Width);
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableHeadersRow();
    }

    /// <summary>A drop-down list. True when another line was chosen.</summary>
    public static bool Combo(string label, ref int value, string[] names, int first = 0, float width = 150f)
    {
        var changed = false;
        ImGui.SetNextItemWidth(width * ImGuiHelpers.GlobalScale);
        if (ImGui.BeginCombo(label, names[value]))
        {
            for (var i = first; i < names.Length; i++)
            {
                if (ImGui.Selectable(names[i], i == value) && i != value)
                {
                    value = i;
                    changed = true;
                }
            }

            ImGui.EndCombo();
        }

        return changed;
    }

    /// <summary>A slider that stays inside its range (also when a number is typed in with Ctrl+click).</summary>
    public static bool Slider(string label, ref int value, int min, int max, float width = 220f)
    {
        ImGui.SetNextItemWidth(width * ImGuiHelpers.GlobalScale);
        if (!ImGui.SliderInt(label, ref value, min, max))
            return false;
        value = Math.Clamp(value, min, max);
        return true;
    }

    /// <summary>One table cell.</summary>
    public static void Cell(string text)
    {
        ImGui.TableNextColumn();
        ImGui.TextUnformatted(text);
    }

    /// <summary>One table cell with the copy icon and an item name that can be clicked.</summary>
    public static bool ItemCell(string name, int row)
    {
        ImGui.TableNextColumn();
        CopyIcon.Draw("row" + row, name);
        return ImGui.Selectable(name + "##row" + row);
    }

    public static string Quality(bool hq) => hq ? "HQ" : "NQ";

    /// <summary>Cuts a text that is too wide and puts "..." behind it.</summary>
    public static string Shorten(string text, float width)
    {
        if (ImGui.CalcTextSize(text).X <= width)
            return text;
        for (var length = text.Length - 1; length > 0; length--)
        {
            var cut = text[..length].TrimEnd() + "...";
            if (ImGui.CalcTextSize(cut).X <= width)
                return cut;
        }

        return "...";
    }

    /// <summary>Each sale's distance from UTC in seconds, for the computer's own time zone.</summary>
    public static List<int> LocalOffsets(List<Sale> sales)
    {
        var offsets = new List<int>(sales.Count);
        foreach (var sale in sales)
            offsets.Add((int)TimeZoneInfo.Local.GetUtcOffset(DateTimeOffset.FromUnixTimeSeconds(sale.Time)).TotalSeconds);
        return offsets;
    }
}
