using System;
using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using MarketTools.Logic;

namespace MarketTools.Windows;

/// <summary>
/// (12/26) A popup per deal: 20 seconds with a countdown, then it fades out in 2 seconds. Up to 5 stand side by side, more go
/// on a new row. They stand in the middle of the screen's width, below the top-center place of the hover popup.
/// </summary>
public sealed class DealPopups
{
    private const float Width = 250f;
    private const float Height = 172f;
    private const float FromTop = 0.28f;    // of the screen height
    private const ImGuiWindowFlags Flags =
        ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoScrollbar |
        ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoSavedSettings |
        ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoDocking | ImGuiWindowFlags.NoNav;

    private readonly Plugin plugin;

    public DealPopups(Plugin plugin) => this.plugin = plugin;

    public void Draw()
    {
        var popups = this.plugin.Deals.Popups;
        if (popups.Count == 0)
            return;
        var scale = ImGuiHelpers.GlobalScale;
        var size = new Vector2(Width, Height) * scale;
        var gap = 8f * scale;
        var screen = ImGuiHelpers.MainViewport;
        DealPopup? closed = null;
        for (var i = 0; i < popups.Count; i++)
        {
            var row = i / Deals.PopupsPerRow;
            var column = i % Deals.PopupsPerRow;
            var inRow = Math.Min(Deals.PopupsPerRow, popups.Count - (row * Deals.PopupsPerRow));
            var rowWidth = (inRow * size.X) + ((inRow - 1) * gap);
            var place = new Vector2(((screen.Size.X - rowWidth) / 2f) + (column * (size.X + gap)), (screen.Size.Y * FromTop) + (row * (size.Y + gap)));
            ImGui.SetNextWindowPos(screen.Pos + place, ImGuiCond.Always);
            ImGui.SetNextWindowSize(size, ImGuiCond.Always);
            ImGui.PushStyleVar(ImGuiStyleVar.Alpha, (float)Deals.Alpha(popups[i], this.plugin.Clock.Ms));
            if (ImGui.Begin("##MarketToolsDeal" + popups[i].Number, Flags) && this.DrawDeal(popups[i]))
                closed = popups[i];
            ImGui.End();
            ImGui.PopStyleVar();
        }

        if (closed != null)
            popups.Remove(closed);
    }

    /// <summary>True when Close was clicked.</summary>
    private bool DrawDeal(DealPopup popup)
    {
        var deal = popup.Deal;
        var width = ImGui.GetContentRegionAvail().X;
        var time = DateTimeOffset.FromUnixTimeMilliseconds(deal.UnixMs).ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
        ImGui.TextDisabled($"Market deal  {time}");
        var name = this.plugin.GameData.NameOf(deal.ItemId);
        CopyIcon.Draw("deal" + popup.Number, name);
        ImGui.TextColored(Ui.Gold, Ui.Shorten(name, width - CopyIcon.Width));
        ImGui.TextUnformatted($"{Ui.Quality(deal.Hq)}   {Formulas.Gil(deal.Price)} gil");
        ImGui.TextColored(Ui.Green, $"{deal.Percent}% below the usual price");
        ImGui.TextUnformatted($"Usual price: {Formulas.Gil(deal.Median)} gil");
        ImGui.TextUnformatted($"[{deal.DataCenter}] {deal.World}");
        var close = ImGui.Button("Close");
        ImGui.SameLine();
        if (ImGui.Button("Open Deals List"))
            this.plugin.DealsWindow.IsOpen = true;
        ImGui.SameLine();
        ImGui.TextDisabled(Deals.SecondsLeft(popup, this.plugin.Clock.Ms) + "s");
        return close;
    }
}
