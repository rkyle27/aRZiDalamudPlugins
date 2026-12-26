using Dalamud.Bindings.ImGui;

namespace MarketTools.Windows;

/// <summary>(12/26) The settings of the hover popup.</summary>
public sealed class HoverPage
{
    private static readonly string[] PriceNames = { "World you are on", "Home world", "Data center", "Region" };

    private readonly Plugin plugin;

    public HoverPage(Plugin plugin) => this.plugin = plugin;

    public void Draw()
    {
        var c = this.plugin.Configuration;
        var changed = false;
        ImGui.TextWrapped("Point at an item to see what it costs right now: the 5 cheapest NQ and HQ listings, the average sale price and the sales per day.");
        ImGui.Spacing();

        var enabled = c.HoverEnabled;
        if (ImGui.Checkbox("Show the popup", ref enabled))
        {
            c.HoverEnabled = enabled;
            changed = true;
        }

        ImGui.TextUnformatted("Position");
        var position = c.HoverPosition;
        changed |= ImGui.RadioButton("Above the item description", ref position, 0);
        changed |= ImGui.RadioButton("Top-center", ref position, 1);
        c.HoverPosition = position;

        var height = c.HoverHeight;
        if (Ui.Slider("Height adjust (pixels)", ref height, -300, 300))
        {
            c.HoverHeight = height;
            changed = true;
        }

        var scope = c.HoverScope;
        if (Ui.Combo("Prices from", ref scope, PriceNames))
        {
            c.HoverScope = scope;
            changed = true;
        }

        if (changed)
            c.Save();
    }
}
