using System;
using System.Collections.Generic;
using System.Globalization;
using Dalamud.Game.Command;
using Dalamud.Game.Text;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using MarketTools.Logic;
using MarketTools.Windows;
using UIGlobals = FFXIVClientStructs.FFXIV.Client.UI.UIGlobals;

namespace MarketTools;

/// <summary>
/// (12/26) New plugin "Market Tools" v1.0.0: market board prices from universalis.app on eight pages (Best sellers, Buy and sell,
/// Price history, Best time to sell, Crafting profit, Hover popup, Market alert, Settings), a price popup for the hovered item,
/// the Market Deals window and a popup per deal. It only reads the game and shows information; nothing is bought or sold.
/// After loading, everything runs on the game's main thread; only UniversalisClient works on another one.
/// </summary>
public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/markettools";
    private const int MaxLogLines = 200;

    private readonly WindowSystem windowSystem = new("MarketTools");
    private readonly MainWindow mainWindow;
    private readonly HoverPopup hoverPopup;
    private readonly DealPopups dealPopups;
    private readonly UniversalisClient client;
    private bool dataCentersSet;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        Services.Initialize(pluginInterface);

        this.Configuration = Services.PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        this.Configuration.Normalize();

        this.GameData = new GameData();
        this.UpdateClock();
        this.client = new UniversalisClient();
        this.Queue = new RequestQueue(this.client, this.AddLog);
        this.Centers = new DataCenterList(this.Queue, this.Clock);
        this.Loader = new Loader(this.Queue, this.Clock);
        this.Hover = new HoverPrices(this.Queue, this.Clock, this.GameData.Items);
        this.Alert = new MarketAlert(this.Queue, this.Clock, this.GameData.Items, this.OnDeal, this.AddLog);

        this.mainWindow = new MainWindow(this);
        this.DealsWindow = new DealsWindow(this) { IsOpen = this.Configuration.DealsWindowAtStart };
        this.hoverPopup = new HoverPopup(this);
        this.dealPopups = new DealPopups(this);
        this.windowSystem.AddWindow(this.mainWindow);
        this.windowSystem.AddWindow(this.DealsWindow);

        Services.CommandManager.AddHandler(CommandName, new CommandInfo(this.OnCommand)
        {
            HelpMessage = "Opens Market Tools",
        });

        Services.Framework.Update += this.OnUpdate;
        Services.PluginInterface.UiBuilder.Draw += this.OnDraw;
        Services.PluginInterface.UiBuilder.OpenConfigUi += this.OpenMainWindow;
        Services.PluginInterface.UiBuilder.OpenMainUi += this.OpenMainWindow;
    }

    public Configuration Configuration { get; }

    public GameData GameData { get; }

    public Clock Clock { get; } = new();

    public RequestQueue Queue { get; }

    public DataCenterList Centers { get; }

    public Loader Loader { get; }

    public HoverPrices Hover { get; }

    public MarketAlert Alert { get; }

    public Deals Deals { get; } = new();

    public DealsWindow DealsWindow { get; }

    /// <summary>The log box: what was loaded and what failed (the last 200 lines).</summary>
    public List<string> LogLines { get; } = new();

    /// <summary>The home world, or null while it is not known (not logged in, or the data centers are not loaded yet).</summary>
    public WorldInfo? Home { get; private set; }

    /// <summary>The world you are on, or null.</summary>
    public WorldInfo? Current { get; private set; }

    /// <summary>The item under the mouse (0 = none).</summary>
    public int HoveredItem { get; private set; }

    /// <summary>The scope of the hover popup ("" = not known yet).</summary>
    public string HoverScopeName => this.Configuration.HoverScope switch
    {
        0 => this.Current?.Name ?? string.Empty,
        1 => this.Home?.Name ?? string.Empty,
        2 => this.Home?.DataCenter ?? string.Empty,
        _ => this.Home?.Region ?? string.Empty,
    };

    public bool HoverScopeIsWorld => this.Configuration.HoverScope <= 1;

    public void Dispose()
    {
        Services.Framework.Update -= this.OnUpdate;
        Services.PluginInterface.UiBuilder.Draw -= this.OnDraw;
        Services.PluginInterface.UiBuilder.OpenConfigUi -= this.OpenMainWindow;
        Services.PluginInterface.UiBuilder.OpenMainUi -= this.OpenMainWindow;
        Services.CommandManager.RemoveHandler(CommandName);
        this.windowSystem.RemoveAllWindows();
        this.client.Dispose();
    }

    public void OpenMainWindow() => this.mainWindow.IsOpen = true;

    /// <summary>The name of a scope number (0 = my world, 1 = data center, 2 = region) for the home world.</summary>
    public string ScopeName(int scope)
    {
        if (this.Home == null)
            return string.Empty;
        return scope == Configuration.MyWorld ? this.Home.Name : scope == Configuration.DataCenter ? this.Home.DataCenter : this.Home.Region;
    }

    /// <summary>The data centers Market alert watches: the ticked ones, or your own until a box is changed.</summary>
    public List<string> AlertCenters()
    {
        if (this.Configuration.AlertDataCenters != null)
            return this.Configuration.AlertDataCenters;
        var own = new List<string>();
        if (this.Home != null)
            own.Add(this.Home.DataCenter);
        return own;
    }

    /// <summary>"Clear cached answers" on the Settings page.</summary>
    public void ClearCachedAnswers()
    {
        this.Loader.Clear();
        this.Hover.Clear();
        this.Alert.ClearSales();
        this.AddLog("Cached answers cleared");
    }

    private void OnUpdate(IFramework framework)
    {
        this.UpdateClock();
        this.UpdateDataCenters();
        this.Home = this.GameData.WorldOf(Services.PlayerState.HomeWorld.RowId);
        this.Current = this.GameData.WorldOf(Services.PlayerState.CurrentWorld.RowId);
        this.Queue.Tick(this.Clock.Ms);

        this.HoveredItem = Formulas.BaseItemId((long)Services.GameGui.HoveredItem);
        var scope = this.HoverScopeName;
        this.Hover.Tick(this.HoveredItem, this.Configuration.HoverEnabled, scope, this.HoverScopeIsWorld ? scope : string.Empty);

        this.UpdateAlert();
    }

    /// <summary>Asks for the data centers when the window is open, or when a logged-in character uses the popup or the alert.</summary>
    private void UpdateDataCenters()
    {
        var c = this.Configuration;
        var loggedIn = Services.PlayerState.HomeWorld.RowId != 0;
        this.Centers.Tick(this.mainWindow.IsOpen || (loggedIn && (c.HoverEnabled || c.AlertEnabled)));
        if (this.Centers.Known() && !this.dataCentersSet)
        {
            this.dataCentersSet = true;
            this.GameData.SetDataCenters(this.Centers.Centers);
        }
    }

    private void UpdateAlert()
    {
        var c = this.Configuration;
        var rules = this.Alert.Rules;
        rules.EverySeconds = c.AlertEverySeconds;
        rules.Discount = c.AlertDiscount;
        rules.MinMedian = c.AlertMinMedian;
        rules.MinSales = c.AlertMinSales;
        rules.MinPerDay = c.AlertMinPerDay;
        rules.CooldownMinutes = c.AlertCooldownMinutes;
        this.Alert.Tick(c.AlertEnabled && this.Home != null, this.AlertCenters());

        this.Deals.DropOldPopups(this.Clock.Ms);
        var line = this.Deals.NextLine(this.Clock.Ms);
        if (line == null)
            return;
        Services.ChatGui.Print(new XivChatEntry { Type = XivChatType.Echo, Message = line });
        if (c.AlertSound > 0)
            UIGlobals.PlayChatSoundEffect((uint)c.AlertSound);
    }

    private void OnDeal(Deal deal)
    {
        var c = this.Configuration;
        this.Deals.Add(deal, this.GameData.NameOf(deal.ItemId), c.AlertChat, c.AlertPopups, this.Clock.Ms);
    }

    private void UpdateClock()
    {
        this.Clock.Ms = Environment.TickCount64;
        this.Clock.UnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    }

    private void AddLog(string line)
    {
        this.LogLines.Add(DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "  " + line);
        if (this.LogLines.Count > MaxLogLines)
            this.LogLines.RemoveAt(0);
    }

    private void OnDraw()
    {
        this.windowSystem.Draw();
        this.hoverPopup.Draw();
        this.dealPopups.Draw();
    }

    private void OnCommand(string command, string args) => this.OpenMainWindow();
}
