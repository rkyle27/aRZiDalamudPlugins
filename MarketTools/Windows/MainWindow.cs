using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace MarketTools.Windows;

/// <summary>
/// (12/26) The main window (/markettools): the world line and tab buttons on top, the open page, and the log box at the bottom.
/// The page that was open last is remembered.
/// </summary>
public sealed class MainWindow : Window
{
    private const int HistoryPageNumber = 2;

    private static readonly string[] PageNames =
    {
        "Best sellers", "Buy & sell", "Price history", "Best time to sell", "Crafting profit", "Hover popup", "Market alert", "Settings",
    };

    private readonly Plugin plugin;
    private readonly ItemPicker picker;
    private readonly BestSellersPage bestSellers;
    private readonly BuySellPage buySell;
    private readonly PriceHistoryPage priceHistory;
    private readonly BestTimePage bestTime;
    private readonly CraftingPage crafting;
    private readonly HoverPage hover;
    private readonly AlertPage alert;
    private readonly SettingsPage settings;

    public MainWindow(Plugin plugin)
        : base("Market Tools###MarketToolsMain")
    {
        this.plugin = plugin;
        this.picker = new ItemPicker(plugin.GameData.Items);
        this.bestSellers = new BestSellersPage(plugin, this.OpenPriceHistory);
        this.buySell = new BuySellPage(plugin, this.OpenPriceHistory);
        this.priceHistory = new PriceHistoryPage(plugin, this.picker);
        this.bestTime = new BestTimePage(plugin, this.picker);
        this.crafting = new CraftingPage(plugin, this.picker);
        this.hover = new HoverPage(plugin);
        this.alert = new AlertPage(plugin);
        this.settings = new SettingsPage(plugin);

        this.SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(560, 420),
            MaximumSize = new Vector2(2400, 2000),
        };
        this.Size = new Vector2(860, 640);
        this.SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        this.DrawTopLine();
        this.DrawTabButtons();
        ImGui.Separator();

        var logHeight = (ImGui.GetTextLineHeightWithSpacing() * 4) + (ImGui.GetStyle().WindowPadding.Y * 2);
        var pageHeight = Math.Max(100f, ImGui.GetContentRegionAvail().Y - logHeight - ImGui.GetStyle().ItemSpacing.Y);
        if (ImGui.BeginChild("##mt-page", new Vector2(0, pageHeight)))
            this.DrawPage();
        ImGui.EndChild();
        this.DrawLog(logHeight);
    }

    private void OpenPriceHistory(int itemId)
    {
        this.picker.Choose(itemId);
        this.OpenPage(HistoryPageNumber);
    }

    private void OpenPage(int page)
    {
        this.plugin.Configuration.OpenPage = page;
        this.plugin.Configuration.Save();
    }

    private void DrawTopLine()
    {
        var home = this.plugin.Home;
        if (home == null)
        {
            ImGui.TextUnformatted(this.NoHomeText());
        }
        else
        {
            ImGui.TextUnformatted($"Home: {home.Name}  -  {home.DataCenter}  -  {home.Region}");
            var current = this.plugin.Current;
            if (current != null && current.Name != home.Name)
            {
                ImGui.SameLine();
                ImGui.TextColored(Ui.Gold, $"   Visiting: {current.Name} ({current.DataCenter})");
            }
        }

        var pending = this.plugin.Queue.Pending();
        if (pending > 0)
        {
            ImGui.SameLine();
            ImGui.TextDisabled($"   loading... ({pending} {(pending == 1 ? "request" : "requests")} waiting)");
        }
    }

    private string NoHomeText()
    {
        if (this.plugin.Centers.Known())
            return "Home world unknown";
        return this.plugin.Centers.Failed()
            ? "The list of data centers could not be loaded (see the log below). It is tried again after 1 minute."
            : "Loading the list of data centers...";
    }

    private void DrawTabButtons()
    {
        var open = this.plugin.Configuration.OpenPage;
        var right = ImGui.GetWindowPos().X + ImGui.GetWindowContentRegionMax().X;
        for (var i = 0; i < PageNames.Length; i++)
        {
            var width = ImGui.CalcTextSize(PageNames[i]).X + (ImGui.GetStyle().FramePadding.X * 2);
            if (i > 0)
            {
                ImGui.SameLine();
                if (ImGui.GetCursorScreenPos().X + width > right)
                    ImGui.NewLine();
            }

            var lit = i == open;
            if (lit)
                ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetColorU32(ImGuiCol.ButtonActive));
            if (ImGui.Button(PageNames[i] + "##page" + i) && !lit)
                this.OpenPage(i);
            if (lit)
                ImGui.PopStyleColor();
        }
    }

    private void DrawPage()
    {
        var page = this.plugin.Configuration.OpenPage;
        if (page <= 4 && this.plugin.Home == null)
        {
            if (this.plugin.Centers.Known())
                ImGui.TextUnformatted("Home world unknown. Log in to a character to load prices.");
            else
                ImGui.TextUnformatted(this.NoHomeText());
            return;
        }

        switch (page)
        {
            case 0:
                this.bestSellers.Draw();
                break;
            case 1:
                this.buySell.Draw();
                break;
            case 2:
                this.priceHistory.Draw();
                break;
            case 3:
                this.bestTime.Draw();
                break;
            case 4:
                this.crafting.Draw();
                break;
            case 5:
                this.hover.Draw();
                break;
            case 6:
                this.alert.Draw();
                break;
            default:
                this.settings.Draw();
                break;
        }
    }

    private void DrawLog(float height)
    {
        if (ImGui.BeginChild("##mt-log", new Vector2(0, height), true))
        {
            foreach (var line in this.plugin.LogLines)
                ImGui.TextUnformatted(line);

            // stay at the newest line, unless you scrolled up to read
            if (ImGui.GetScrollY() >= ImGui.GetScrollMaxY() - 1f)
                ImGui.SetScrollHereY(1f);
        }

        ImGui.EndChild();
    }
}
