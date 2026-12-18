using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace RetainerTools;

/// <summary>
/// (12/19) owner: reads the rows of the game's sale history window (addon "RetainerHistory").
///
/// NEEDS IN-GAME CHECK. FFXIVClientStructs has no struct for this window, so its layout is not known here.
/// Everything that depends on the layout is in this one class so it can be fixed after a test.
/// Each read logs (Debug, see /xllog) everything it saw, so the real layout can be read from the log.
///
/// What is ASSUMED (not verified):
///  1. Each sale row appears as a run of values in the window's display order: item name, price, (quantity), buyer, date/time.
///  2. The date/time is a text like "12/19 1:38 a.m." or "2026/12/19 1:38" (digits/digits ... digits:digits).
///     A date text ends a row. This is the only thing used to find where rows end.
///  3. In one row (between the previous date and this date): the price is the first number-like text
///     ("2,833", "2,833 gil"; digits are kept, the rest dropped), the item is the name-like text right before
///     the price (so a window title or column headers before the first row are skipped), and the buyer is the
///     last name-like text after the price (a name-like text = has a letter and is not number-like).
///     Plain number values (Int/UInt) are NOT used for the price, because they could be ids or icons.
///  4. If a row has no number-like text, its price is 0 (the window shows "-"), the item is the first
///     name-like text and the buyer the last one.
///
/// Where the values are read from (in this order, the first that gives rows wins):
///  A. The window's AtkValues (the values passed with Setup / Refresh, or the window's own values).
///  B. The text of every visible text node in the window, grouped by the component (row) it is in,
///     in the window's node list order. Each group is parsed on its own (a row component holds one row);
///     if no group gives a row, all texts are parsed as one run.
/// </summary>
public static class SaleHistoryReader
{
    // The base value types (low 4 bits). Numbers are used instead of names that differ between ClientStructs versions
    // (ConstString was called String8 before).
    private const int TypeMask = 0xF;
    private const AtkValueType ConstStringType = (AtkValueType)0xA;

    private static readonly Regex DateLike = new(@"\d{1,4}/\d{1,2}.*\d{1,2}:\d{2}", RegexOptions.Compiled);

    /// <summary>Reads the rows from the window. Returns an empty list when nothing could be read.</summary>
    public static unsafe List<SaleRow> Read(AddonArgs args, string eventName)
    {
        var addon = (AtkUnitBase*)args.Addon.Address;
        if (addon == null)
            return new List<SaleRow>();

        // ---- A: AtkValues ----
        AtkValue* values;
        int count;
        switch (args)
        {
            case AddonSetupArgs s:
                values = (AtkValue*)s.AtkValues;
                count = (int)s.AtkValueCount;
                break;
            case AddonRefreshArgs r:
                values = (AtkValue*)r.AtkValues;
                count = (int)r.AtkValueCount;
                break;
            default:
                values = addon->AtkValues;
                count = addon->AtkValuesCount;
                break;
        }

        var texts = new List<string>();
        var log = new StringBuilder();
        log.Append($"RetainerHistory {eventName}: {count} AtkValues");
        for (var i = 0; values != null && i < count; i++)
        {
            var v = &values[i];
            var text = ValueText(v);
            log.Append($"\n  [{i}] {v->Type}: {text}");
            if (IsStringType(v->Type))
                texts.Add(text);
        }

        Services.Log.Debug(log.ToString());

        var rows = Parse(texts);
        if (rows.Count > 0)
        {
            LogRows("AtkValues", rows);
            return rows;
        }

        // ---- B: text nodes, grouped per component ----
        var groups = new List<List<string>>();
        var nodeLog = new StringBuilder();
        nodeLog.Append($"RetainerHistory {eventName}: text nodes");
        CollectTexts(&addon->UldManager, groups, null, nodeLog, 0);
        Services.Log.Debug(nodeLog.ToString());

        // One component = one list row, so each group is parsed on its own;
        // if that gives nothing, all texts are parsed as one run.
        // (12/19) owner's in-game test (/xllog): the game keeps each row's texts in REVERSE order -
        // date, buyer, price, item name (then the quantity in a nested component). A group that gives no row
        // as it is is therefore read again reversed (item, price, buyer, date). Title / header groups have no date.
        rows = new List<SaleRow>();
        foreach (var g in groups)
        {
            var groupRows = Parse(g);
            if (groupRows.Count == 0)
            {
                var reversed = new List<string>(g);
                reversed.Reverse();
                groupRows = Parse(reversed);
            }

            rows.AddRange(groupRows);
        }
        if (rows.Count == 0)
        {
            var all = new List<string>();
            foreach (var g in groups)
                all.AddRange(g);
            rows = Parse(all);
        }

        if (rows.Count > 0)
            LogRows("text nodes", rows);
        else
            Services.Log.Debug("RetainerHistory: no sale rows found (layout not as assumed, or the list is not filled yet).");
        return rows;
    }

    /// <summary>Turns a run of texts into rows (assumptions 1-4 above).</summary>
    public static List<SaleRow> Parse(IReadOnlyList<string> texts)
    {
        var rows = new List<SaleRow>();
        var start = 0;
        for (var i = 0; i < texts.Count; i++)
        {
            var t = texts[i].Trim();
            if (!DateLike.IsMatch(t))
                continue;

            // Walk the texts of this row (between the previous date and this one).
            string? lastName = null;   // last name-like text seen so far
            string? item = null;
            string? buyer = null;
            string? firstName = null;
            long price = 0;
            var priceFound = false;
            for (var j = start; j < i; j++)
            {
                var s = texts[j].Trim();
                if (s.Length == 0)
                    continue;
                if (TryNumber(s, out var n))
                {
                    if (!priceFound && lastName != null)
                    {
                        item = lastName;   // the item is the name-like text right before the price
                        price = n;
                        priceFound = true;
                    }

                    continue;
                }

                if (!HasLetter(s))
                    continue;
                firstName ??= s;
                lastName = s;
                if (priceFound)
                    buyer = s;   // the buyer is the last name-like text after the price
            }

            if (!priceFound && firstName != null)
            {
                // No price text found: first name-like text = item, last one = buyer.
                item = firstName;
                buyer = lastName != firstName ? lastName : null;
            }

            if (item != null)
                rows.Add(new SaleRow { Item = item, Price = price, Buyer = buyer ?? string.Empty, Date = t });
            start = i + 1;
        }

        return rows;
    }

    /// <summary>"2,833" / "2,833 gil" / "2.833" -> 2833. False for anything with other letters.</summary>
    public static bool TryNumber(string s, out long value)
    {
        value = 0;
        var t = s.Replace("gil", string.Empty, StringComparison.OrdinalIgnoreCase);
        var digits = new StringBuilder();
        foreach (var ch in t)
        {
            if (char.IsAsciiDigit(ch))
                digits.Append(ch);
            else if (ch == ',' || ch == '.' || char.IsWhiteSpace(ch) || IsGlyph(ch))
                continue;
            else
                return false;
        }

        return digits.Length > 0 && digits.Length <= 12 &&
               long.TryParse(digits.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private static bool HasLetter(string s)
    {
        foreach (var ch in s)
        {
            if (char.IsLetter(ch))
                return true;
        }

        return false;
    }

    /// <summary>The game's own icon glyphs (HQ, gil, ...) are in the private use area.</summary>
    private static bool IsGlyph(char ch) => ch >= '\uE000' && ch <= '\uF8FF';

    private static bool IsStringType(AtkValueType type)
    {
        var t = (AtkValueType)((int)type & TypeMask);
        return t == AtkValueType.String || t == ConstStringType || t == AtkValueType.WideString;
    }

    private static unsafe string ValueText(AtkValue* v)
    {
        var t = (AtkValueType)((int)v->Type & TypeMask);
        switch (t)
        {
            case AtkValueType.Bool: return v->Bool.ToString();
            case AtkValueType.Int: return v->Int.ToString(CultureInfo.InvariantCulture);
            case AtkValueType.UInt: return v->UInt.ToString(CultureInfo.InvariantCulture);
            case AtkValueType.Int64: return v->Int64.ToString(CultureInfo.InvariantCulture);
            case AtkValueType.UInt64: return v->UInt64.ToString(CultureInfo.InvariantCulture);
            case AtkValueType.Float: return v->Float.ToString(CultureInfo.InvariantCulture);
            case AtkValueType.String:
            case ConstStringType:
                return v->String.HasValue ? v->String.ExtractText() : string.Empty;
            case AtkValueType.WideString:
                return v->WideString == null ? string.Empty : new string(v->WideString);
            default:
                return string.Empty;
        }
    }

    /// <summary>Visible text nodes, one group per component (a list row is one component).</summary>
    private static unsafe void CollectTexts(AtkUldManager* uld, List<List<string>> groups, List<string>? group, StringBuilder log, int depth)
    {
        if (uld == null || uld->NodeList == null || depth > 8)
            return;

        for (var i = 0; i < uld->NodeListCount; i++)
        {
            var node = uld->NodeList[i];
            if (node == null || !node->IsVisible())
                continue;

            if (node->Type == NodeType.Text)
            {
                var text = ((AtkTextNode*)node)->NodeText.ExtractText();
                log.Append($"\n  {new string(' ', depth * 2)}text: {text}");
                if (group == null)
                {
                    group = new List<string>();
                    groups.Add(group);
                }

                group.Add(text);
            }
            else if ((ushort)node->Type >= 1000)
            {
                var comp = ((AtkComponentNode*)node)->Component;
                if (comp == null)
                    continue;
                log.Append($"\n  {new string(' ', depth * 2)}component (node {node->NodeId})");
                var sub = new List<string>();
                groups.Add(sub);
                CollectTexts(&comp->UldManager, groups, sub, log, depth + 1);
            }
        }
    }

    private static void LogRows(string source, List<SaleRow> rows)
    {
        var sb = new StringBuilder();
        sb.Append($"RetainerHistory: {rows.Count} sale rows read from {source}");
        foreach (var r in rows)
            sb.Append($"\n  {r.Item} | {r.Price} | {r.Buyer} | {r.Date}");
        Services.Log.Debug(sb.ToString());
    }
}
