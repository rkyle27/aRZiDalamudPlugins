using System;
using System.Collections.Generic;
using System.Globalization;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using MarketTools.Logic;

namespace MarketTools.Windows;

/// <summary>(12/26) Market alert: tell me when something is listed far below its usual price.</summary>
public sealed class AlertPage
{
    private const int LastAlerts = 5;

    private static readonly string[] SoundNames = MakeSoundNames();

    private readonly Plugin plugin;

    public AlertPage(Plugin plugin) => this.plugin = plugin;

    public void Draw()
    {
        var c = this.plugin.Configuration;
        var changed = false;
        var enabled = c.AlertEnabled;
        if (ImGui.Checkbox("Watch for market deals", ref enabled))
        {
            c.AlertEnabled = enabled;
            changed = true;
        }

        this.DrawStatus(c);
        ImGui.Separator();
        changed |= this.DrawDataCenters(c);
        ImGui.Separator();
        changed |= DrawRules(c);
        ImGui.Separator();
        changed |= this.DrawTelling(c);
        if (changed)
            c.Save();
        this.DrawLastAlerts();
    }

    private static string[] MakeSoundNames()
    {
        var names = new string[17];
        names[0] = "None";
        for (var i = 1; i < names.Length; i++)
            names[i] = i.ToString(CultureInfo.InvariantCulture);
        return names;
    }

    private static bool DrawRules(Configuration c)
    {
        var changed = false;
        var every = c.AlertEverySeconds;
        if (Ui.Slider("Check every (seconds)", ref every, 30, 600))
        {
            c.AlertEverySeconds = every;
            changed = true;
        }

        var discount = c.AlertDiscount;
        if (Ui.Slider("Discount (% below the usual price)", ref discount, 50, 95))
        {
            c.AlertDiscount = discount;
            changed = true;
        }

        var median = c.AlertMinMedian;
        if (Ui.Slider("Min median (gil, ignores cheap items)", ref median, 1000, 1000000))
        {
            c.AlertMinMedian = median;
            changed = true;
        }

        var sales = c.AlertMinSales;
        if (Ui.Slider("Min sales (needed to know the usual price)", ref sales, 3, 20))
        {
            c.AlertMinSales = sales;
            changed = true;
        }

        var perDay = c.AlertMinPerDay;
        if (Ui.Slider("Min sales per day", ref perDay, 0, 20))
        {
            c.AlertMinPerDay = perDay;
            changed = true;
        }

        var cooldown = c.AlertCooldownMinutes;
        if (Ui.Slider("Cooldown (minutes, same item, world and quality)", ref cooldown, 5, 240))
        {
            c.AlertCooldownMinutes = cooldown;
            changed = true;
        }

        return changed;
    }

    private void DrawStatus(Configuration c)
    {
        var alert = this.plugin.Alert;
        if (!c.AlertEnabled)
            ImGui.TextDisabled("Off");
        else if (this.plugin.Home == null)
            ImGui.TextDisabled(this.plugin.Centers.Known()
                ? "Home world unknown. The checks start when you are logged in."
                : "The checks start when the list of data centers is loaded.");
        else if (this.plugin.AlertCenters().Count == 0)
            ImGui.TextDisabled("No data center is ticked.");
        else if (alert.Checking())
            ImGui.TextDisabled("Checking now...");
        else
            ImGui.TextDisabled("Waiting for the next check. The first check only remembers what is there.");

        if (alert.LastCheckUnixMs > 0)
        {
            var time = DateTimeOffset.FromUnixTimeMilliseconds(alert.LastCheckUnixMs).ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            ImGui.TextUnformatted($"Last check: {time}  -  {alert.LastChecked} items checked  -  {alert.LastFailed} requests failed");
        }
    }

    private bool DrawDataCenters(Configuration c)
    {
        var changed = false;
        ImGui.TextUnformatted("Data centers");
        var ticked = this.plugin.AlertCenters();
        foreach (var (region, centers) in this.plugin.GameData.DataCenters)
        {
            ImGui.TextDisabled(GameData.RegionNames[region]);
            foreach (var center in centers)
            {
                ImGui.SameLine();
                var on = ticked.Contains(center);
                if (!ImGui.Checkbox(center + "##dc", ref on))
                    continue;
                ticked = new List<string>(ticked);
                if (on)
                    ticked.Add(center);
                else
                    ticked.Remove(center);
                c.AlertDataCenters = ticked;
                changed = true;
            }
        }

        return changed;
    }

    private bool DrawTelling(Configuration c)
    {
        var changed = false;
        var chat = c.AlertChat;
        if (ImGui.Checkbox("Chat alert (only you can see it)", ref chat))
        {
            c.AlertChat = chat;
            changed = true;
        }

        ImGui.SameLine();
        var sound = c.AlertSound;
        if (Ui.Combo("Sound (played with the chat alert)", ref sound, SoundNames, 0, 80f))
        {
            c.AlertSound = sound;
            changed = true;
        }

        var popups = c.AlertPopups;
        if (ImGui.Checkbox("Deal popups", ref popups))
        {
            c.AlertPopups = popups;
            changed = true;
        }

        var window = this.plugin.DealsWindow;
        if (ImGui.Button(window.IsOpen ? "Close Market Deals" : "Open Market Deals"))
            window.IsOpen = !window.IsOpen;
        ImGui.SameLine();
        var atStart = c.DealsWindowAtStart;
        if (ImGui.Checkbox("Open it at every start", ref atStart))
        {
            c.DealsWindowAtStart = atStart;
            changed = true;
        }

        return changed;
    }

    private void DrawLastAlerts()
    {
        var deals = this.plugin.Deals.Listed;
        if (deals.Count == 0)
            return;
        ImGui.Separator();
        ImGui.TextUnformatted("Last alerts");
        for (var i = deals.Count - 1; i >= 0 && i >= deals.Count - LastAlerts; i--)
        {
            var time = DateTimeOffset.FromUnixTimeMilliseconds(deals[i].UnixMs).ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
            var name = this.plugin.GameData.NameOf(deals[i].ItemId);
            CopyIcon.Draw("alert" + i, name);
            ImGui.TextUnformatted(time + "  " + Deals.LineOf(deals[i], name));
        }
    }
}
