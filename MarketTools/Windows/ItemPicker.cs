using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using MarketTools.Logic;

namespace MarketTools.Windows;

/// <summary>
/// (12/26) The top of Price history, Best time to sell and Crafting profit: a search box with suggestions and the
/// "Recently hovered" row. The three pages work on the same chosen item.
/// </summary>
public sealed class ItemPicker
{
    private readonly ItemList items;
    private string text = string.Empty;
    private List<MarketItem> found = new();

    public ItemPicker(ItemList items) => this.items = items;

    /// <summary>The chosen item, or null.</summary>
    public MarketItem? Chosen { get; private set; }

    public void Choose(int itemId)
    {
        this.Chosen = this.items.Find(itemId);
        this.text = string.Empty;
        this.found = new List<MarketItem>();
    }

    public void Draw()
    {
        ImGui.SetNextItemWidth(300f * ImGuiHelpers.GlobalScale);
        if (ImGui.InputTextWithHint("##mt-search", "Search an item (name or item ID)", ref this.text, 100))
            this.found = this.items.Search(this.text);

        var clicked = 0;
        foreach (var item in this.found)
        {
            if (ImGui.Selectable(item.Name + "##found" + item.Id))
                clicked = item.Id;
        }

        if (this.items.Recent.Count > 0)
        {
            ImGui.TextDisabled("Recently hovered:");
            var right = ImGui.GetWindowPos().X + ImGui.GetWindowContentRegionMax().X;
            foreach (var id in this.items.Recent)
            {
                var name = this.items.NameOf(id);
                var width = ImGui.CalcTextSize(name).X + (ImGui.GetStyle().FramePadding.X * 2);
                ImGui.SameLine();
                if (ImGui.GetCursorScreenPos().X + width > right)
                    ImGui.NewLine();
                if (ImGui.SmallButton(name + "##recent" + id))
                    clicked = id;
            }
        }

        if (clicked != 0)
            this.Choose(clicked);

        ImGui.Separator();
        if (this.Chosen == null)
        {
            ImGui.TextUnformatted("Choose an item.");
            return;
        }

        CopyIcon.Draw("chosen", this.Chosen.Name);
        ImGui.TextColored(Ui.Gold, this.Chosen.Name);
    }
}
