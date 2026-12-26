using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace MarketTools.Windows;

/// <summary>
/// (12/26) v1.0.2: the small copy icon next to an item name (two overlapping squares). A click copies the plain English name,
/// and the icon is a check mark for a moment.
/// </summary>
internal static class CopyIcon
{
    private const long CopiedMs = 1200;

    private static string copiedId = string.Empty;
    private static long copiedAt;

    /// <summary>The width of the icon with the gap behind it.</summary>
    public static float Width => ImGui.GetTextLineHeight() + Gap;

    private static float Gap => 5f * ImGuiHelpers.GlobalScale;

    /// <summary>Draws the icon and stays on the same line, so the name comes right behind it. "id" is different for every icon on the screen.</summary>
    public static void Draw(string id, string name)
    {
        var size = ImGui.GetTextLineHeight();
        var origin = ImGui.GetCursorScreenPos();
        if (ImGui.InvisibleButton("##copy" + id, new Vector2(size, size)))
        {
            ImGui.SetClipboardText(name);
            copiedId = id;
            copiedAt = Environment.TickCount64;
        }

        var copied = copiedId == id && Environment.TickCount64 - copiedAt < CopiedMs;
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(copied ? "Copied" : "Copy item name");
        if (copied)
            DrawCheck(origin, size);
        else
            DrawSquares(origin, size, ImGui.GetColorU32(ImGuiCol.Text));
        ImGui.SameLine(0f, Gap);
    }

    /// <summary>The front square is at the upper right; of the back square only the part that is not covered is drawn.</summary>
    private static void DrawSquares(Vector2 origin, float size, uint color)
    {
        var draw = ImGui.GetWindowDrawList();
        var line = Math.Max(1f, size * 0.09f);
        var edge = (line / 2f) + (size * 0.06f);
        var low = edge;
        var high = size - edge;
        var side = (high - low) * 0.68f;
        var round = size * 0.12f;

        var front = origin + new Vector2(high - side, low);
        draw.AddRect(front, front + new Vector2(side, side), color, round, ImDrawFlags.None, line);

        var left = origin.X + low;
        var top = origin.Y + high - side;
        var right = left + side;
        var bottom = origin.Y + high;
        draw.PathLineTo(new Vector2(front.X, top));
        draw.PathArcTo(new Vector2(left + round, top + round), round, MathF.PI * 1.5f, MathF.PI, 6);
        draw.PathArcTo(new Vector2(left + round, bottom - round), round, MathF.PI, MathF.PI * 0.5f, 6);
        draw.PathArcTo(new Vector2(right - round, bottom - round), round, MathF.PI * 0.5f, 0f, 6);
        draw.PathLineTo(new Vector2(right, front.Y + side));
        draw.PathStroke(color, ImDrawFlags.None, line);
    }

    private static void DrawCheck(Vector2 origin, float size)
    {
        var draw = ImGui.GetWindowDrawList();
        var color = ImGui.GetColorU32(Ui.Green);
        var line = Math.Max(1.5f, size * 0.13f);
        draw.PathLineTo(origin + new Vector2(size * 0.16f, size * 0.54f));
        draw.PathLineTo(origin + new Vector2(size * 0.40f, size * 0.78f));
        draw.PathLineTo(origin + new Vector2(size * 0.86f, size * 0.24f));
        draw.PathStroke(color, ImDrawFlags.None, line);
    }
}
