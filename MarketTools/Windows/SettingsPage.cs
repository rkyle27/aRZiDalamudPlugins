using Dalamud.Bindings.ImGui;

namespace MarketTools.Windows;

/// <summary>(12/26) Settings: the defaults of the other pages.</summary>
public sealed class SettingsPage
{
    private readonly Plugin plugin;

    public SettingsPage(Plugin plugin) => this.plugin = plugin;

    public void Draw()
    {
        var c = this.plugin.Configuration;
        var scope = c.DefaultScope;
        if (Ui.Combo("Default scope for Price history, Best time to sell and Crafting profit", ref scope, Ui.Scopes))
        {
            c.DefaultScope = scope;
            c.HistoryScope = scope;
            c.BestTimeScope = scope;
            c.CraftScope = scope;
            c.Save();
        }

        ImGui.TextDisabled("Changes all three pages at once. Each page can still be changed on its own afterwards.");
        ImGui.Spacing();

        var rows = c.HistoryRows;
        if (Ui.Slider("Sales shown in Price history", ref rows, 5, 200))
        {
            c.HistoryRows = rows;
            c.Save();
        }

        ImGui.Spacing();
        if (ImGui.Button("Clear cached answers"))
            this.plugin.ClearCachedAnswers();
    }
}
