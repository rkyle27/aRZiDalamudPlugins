using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using MarketTools.Logic;

namespace MarketTools.Windows;

/// <summary>(12/26) The Market Deals window: the last 30 deals, oldest on top. The list is empty again after a restart.</summary>
public sealed class DealsWindow : Window
{
    private static readonly Vector2 StartPosition = new(60, 220);

    private readonly Plugin plugin;
    private bool resetRequested;
    private int shownDeals;

    public DealsWindow(Plugin plugin)
        : base("Market Deals###MarketToolsDeals")
    {
        this.plugin = plugin;
        this.Position = StartPosition;
        this.PositionCondition = ImGuiCond.FirstUseEver;
        this.Size = new Vector2(620, 260);
        this.SizeCondition = ImGuiCond.FirstUseEver;
        this.SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(420, 140),
            MaximumSize = new Vector2(1600, 1600),
        };
    }

    public override void PreDraw()
    {
        // "Reset position": moves the window for one frame, after that it can be dragged again
        this.PositionCondition = this.resetRequested ? ImGuiCond.Always : ImGuiCond.FirstUseEver;
        this.resetRequested = false;
    }

    public override void Draw()
    {
        if (ImGui.Button("Reset position"))
            this.resetRequested = true;
        ImGui.SameLine();
        if (ImGui.Button("Clear list"))
            this.plugin.Deals.Listed.Clear();
        ImGui.SameLine();
        if (ImGui.Button("Open Market Tools"))
            this.plugin.OpenMainWindow();

        this.DrawTable();
    }

    private void DrawTable()
    {
        var deals = this.plugin.Deals.Listed;
        if (deals.Count == 0)
        {
            this.shownDeals = 0;
            ImGui.TextDisabled("No deals yet.");
            return;
        }

        if (!Ui.BeginTable("##mt-deals", 6))
            return;
        Ui.Headers(("Time", 1f), ("World", 1.8f), ("Item", 3.4f), ("Q", 0.5f), ("Price", 1.3f), ("Median", 1.3f));
        for (var i = 0; i < deals.Count; i++)
        {
            var deal = deals[i];
            var name = this.plugin.GameData.NameOf(deal.ItemId);
            ImGui.TableNextRow();
            Ui.Cell(Formulas.Age(this.plugin.Clock.UnixMs - deal.UnixMs));
            Ui.Cell("[" + deal.DataCenter + "] " + deal.World);
            ImGui.TableNextColumn();
            CopyIcon.Draw("listed" + i, name);
            var cut = Ui.Shorten(name, ImGui.GetContentRegionAvail().X);
            ImGui.TextUnformatted(cut);
            if (cut != name && ImGui.IsItemHovered())
                ImGui.SetTooltip(name);
            Ui.Cell(Ui.Quality(deal.Hq));
            Ui.Cell(Formulas.Gil(deal.Price));
            Ui.Cell(Formulas.Gil(deal.Median));
        }

        // a new deal is at the bottom: scroll to it
        if (deals.Count != this.shownDeals)
            ImGui.SetScrollHereY(1f);
        this.shownDeals = deals.Count;
        ImGui.EndTable();
    }
}
