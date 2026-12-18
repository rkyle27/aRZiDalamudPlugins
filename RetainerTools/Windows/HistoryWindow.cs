using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace RetainerTools.Windows;

/// <summary>
/// (12/19) owner: "a window will show next to Markets Window (hugging it on right side)" with the saved sale history.
/// Shown only while the game's Markets window (addon "RetainerSellList") is open and visible and the page's Enable is on.
/// Arrows go through this character's retainers that have saved data; the default page is the retainer being used.
/// </summary>
public sealed class HistoryWindow : Window
{
    public const string MarketsAddon = "RetainerSellList";

    private const float BaseWidth = 520f;   // own choice: width of the window (scaled with Dalamud's UI scale)

    private readonly Plugin plugin;
    private ulong shownRetainerId;
    private bool resetPage = true;
    private Vector2 marketsPos;
    private Vector2 marketsSize;

    public HistoryWindow(Plugin plugin)
        : base("Retainer History###RetainerToolsHistory",
               ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
               ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing |
               ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoDocking)
    {
        this.plugin = plugin;
        this.ShowCloseButton = false;       // (12/19) not closable by the user while shown
        this.RespectCloseHotkey = false;
        this.AllowPinning = false;
        this.AllowClickthrough = false;
        this.DisableWindowSounds = true;
        this.PositionCondition = ImGuiCond.Always;
        this.SizeCondition = ImGuiCond.Always;
    }

    /// <summary>Called every frame by the plugin: opens / closes the window with the Markets window and follows it.</summary>
    public void Follow()
    {
        var addon = Services.GameGui.GetAddonByName(MarketsAddon);
        var show = this.plugin.Configuration.HistoryEnabled && !addon.IsNull && addon.IsVisible;
        if (!show)
        {
            if (this.IsOpen)
                this.IsOpen = false;
            this.resetPage = true;   // next time it appears: the retainer being used
            return;
        }

        this.marketsPos = new Vector2(addon.X, addon.Y);
        this.marketsSize = new Vector2(addon.ScaledWidth, addon.ScaledHeight);
        var c = this.plugin.Configuration;
        var widthPx = BaseWidth * ImGuiHelpers.GlobalScale;
        var rightSpot = ImGuiHelpers.MainViewport.Pos + new Vector2(this.marketsPos.X + this.marketsSize.X, this.marketsPos.Y);
        switch (c.HistoryPlacement)
        {
            case 1:
                // (12/19) owner: hugging the Markets window's LEFT side: X = addon X - this window's width, same Y.
                this.Flags |= ImGuiWindowFlags.NoMove;
                this.PositionCondition = ImGuiCond.Always;
                this.Position = ImGuiHelpers.MainViewport.Pos + new Vector2(this.marketsPos.X - widthPx, this.marketsPos.Y);
                break;
            case 2:
                // (12/19) owner: "where it sits and remember a position ... open on that position every time".
                // Movable; placed at the saved spot each time it appears (the first time: where the right side spot is).
                this.Flags &= ~ImGuiWindowFlags.NoMove;
                this.PositionCondition = ImGuiCond.Appearing;
                this.Position = c.HistoryPosSet ? new Vector2(c.HistoryPosX, c.HistoryPosY) : rightSpot;
                break;
            default:
                // (12/19) owner: hugging the Markets window's right side: X = addon X + its width (scaled), same Y.
                this.Flags |= ImGuiWindowFlags.NoMove;
                this.PositionCondition = ImGuiCond.Always;
                this.Position = rightSpot;
                break;
        }

        // Own choice: the same height as the Markets window, a fixed width.
        // Dalamud's Window multiplies Size by the UI scale itself, so the pixel height is divided by it here.
        this.Size = new Vector2(BaseWidth, Math.Max(this.marketsSize.Y, 200f) / ImGuiHelpers.GlobalScale);
        this.IsOpen = true;
    }

    public override void Draw()
    {
        this.RememberPosition();

        var active = SaleHistory.ActiveRetainer();
        var pages = this.plugin.SaleHistory.Pages(active.Id);

        if (this.resetPage)
        {
            // (12/19) owner: default page = the retainer it is trying to make listings for.
            this.shownRetainerId = active.Id;
            this.resetPage = false;
        }

        var index = pages.FindIndex(p => p.RetainerId == this.shownRetainerId);
        if (index < 0 && pages.Count > 0)
        {
            index = 0;
            this.shownRetainerId = pages[0].RetainerId;
        }

        // ---- top row: < name > ----
        var frame = ImGui.GetFrameHeight();
        var right = ImGui.GetWindowContentRegionMax().X;
        if (ImGui.ArrowButton("##rt-prev", ImGuiDir.Left) && pages.Count > 0)
        {
            index = (index - 1 + pages.Count) % pages.Count;
            this.shownRetainerId = pages[index].RetainerId;
        }

        var name = index >= 0 ? pages[index].RetainerName : string.Empty;
        var nameWidth = ImGui.CalcTextSize(name).X;
        ImGui.SameLine();
        ImGui.SetCursorPosX(Math.Max(ImGui.GetCursorPosX(), (right - nameWidth) / 2f));
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(name);
        ImGui.SameLine();
        ImGui.SetCursorPosX(right - frame);
        if (ImGui.ArrowButton("##rt-next", ImGuiDir.Right) && pages.Count > 0)
        {
            index = (index + 1) % pages.Count;
            this.shownRetainerId = pages[index].RetainerId;
        }

        ImGui.Separator();

        var sales = index >= 0 ? pages[index].Sales : null;
        if (sales == null || sales.Rows.Count == 0)
        {
            this.DrawNoData(name);
            return;
        }

        // ---- table ----
        var footer = ImGui.GetTextLineHeightWithSpacing() + ImGui.GetStyle().ItemSpacing.Y;
        var tableHeight = Math.Max(ImGui.GetContentRegionAvail().Y - footer, frame * 2);
        const ImGuiTableFlags flags = ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollY |
                                      ImGuiTableFlags.SizingStretchProp;
        if (ImGui.BeginTable("##rt-sales", 4, flags, new Vector2(0, tableHeight)))
        {
            ImGui.TableSetupColumn("Item", ImGuiTableColumnFlags.WidthStretch, 3f);
            ImGui.TableSetupColumn("Price", ImGuiTableColumnFlags.WidthStretch, 1.4f);
            ImGui.TableSetupColumn("Buyer", ImGuiTableColumnFlags.WidthStretch, 2f);
            ImGui.TableSetupColumn("Date/Time", ImGuiTableColumnFlags.WidthStretch, 1.6f);
            ImGui.TableHeadersRow();
            foreach (var row in sales.Rows)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(row.Item);
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(row.Price > 0 ? Undercut.FormatGil(row.Price) : "-");
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(row.Buyer);
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(row.Date);
            }

            ImGui.EndTable();
        }

        // ---- (12/19) owner: timestamp in the lower right corner ----
        var stamp = "Data from: " + FormatStamp(sales.GrabbedAt);
        var stampWidth = ImGui.CalcTextSize(stamp).X;
        ImGui.SetCursorPosX(Math.Max(ImGui.GetCursorPosX(), right - stampWidth));
        ImGui.TextUnformatted(stamp);
    }

    /// <summary>
    /// (12/19) owner: placement 2 remembers where the window sits. Saved when it differs from the saved spot and the
    /// mouse button is up (so a drag is saved once, when it ends).
    /// </summary>
    private void RememberPosition()
    {
        var c = this.plugin.Configuration;
        if (c.HistoryPlacement != 2 || ImGui.IsMouseDown(ImGuiMouseButton.Left))
            return;
        var pos = ImGui.GetWindowPos();
        if (c.HistoryPosSet && Math.Abs(pos.X - c.HistoryPosX) < 0.5f && Math.Abs(pos.Y - c.HistoryPosY) < 0.5f)
            return;
        c.HistoryPosX = pos.X;
        c.HistoryPosY = pos.Y;
        c.HistoryPosSet = true;
        c.Save();
    }

    /// <summary>Like the game's sale history dates: "12/19 1:38 a.m.".</summary>
    public static string FormatStamp(DateTime t) =>
        t.ToString("M/d h:mm", CultureInfo.InvariantCulture) + (t.Hour < 12 ? " a.m." : " p.m.");

    private void DrawNoData(string retainerName)
    {
        var avail = ImGui.GetContentRegionAvail();
        var right = ImGui.GetWindowContentRegionMax().X;
        var lines = new List<string>
        {
            "No Data",
            $"Open \"View sale history.\" on {(retainerName.Length > 0 ? retainerName : "this retainer")} to see its sales here.",
        };

        var lineHeight = ImGui.GetTextLineHeightWithSpacing();
        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + Math.Max(0f, (avail.Y - lineHeight * lines.Count) / 2f));
        foreach (var line in lines)
        {
            var w = ImGui.CalcTextSize(line).X;
            if (w < right)
            {
                ImGui.SetCursorPosX((right - w) / 2f);
                ImGui.TextUnformatted(line);
            }
            else
            {
                ImGui.TextWrapped(line);
            }
        }
    }
}
