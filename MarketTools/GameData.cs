using System;
using System.Collections.Generic;
using Dalamud.Game;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;
using MarketTools.Logic;
using Ingredient = MarketTools.Logic.Ingredient;

namespace MarketTools;

/// <summary>(12/26) A world with its data center and region.</summary>
public sealed class WorldInfo
{
    public string Name { get; init; } = string.Empty;
    public string DataCenter { get; init; } = string.Empty;
    public string Region { get; init; } = string.Empty;    // the name in the requests
}

/// <summary>(12/26) What comes from the game itself: market board items (English names), recipes, world names and how many of an item you own.</summary>
public sealed class GameData
{
    /// <summary>Region number and its name in the requests.</summary>
    public static readonly string[] RegionNames = { string.Empty, "Japan", "North-America", "Europe", "Oceania" };

    /// <summary>Counted as "you own": bags, worn gear, armoury chest and crystals. Saddlebag and retainers are not always loaded by the game.</summary>
    private static readonly InventoryType[] OwnBags =
    {
        InventoryType.Inventory1, InventoryType.Inventory2, InventoryType.Inventory3, InventoryType.Inventory4,
        InventoryType.EquippedItems, InventoryType.Crystals,
        InventoryType.ArmoryMainHand, InventoryType.ArmoryOffHand, InventoryType.ArmoryHead, InventoryType.ArmoryBody,
        InventoryType.ArmoryHands, InventoryType.ArmoryLegs, InventoryType.ArmoryFeets, InventoryType.ArmoryEar,
        InventoryType.ArmoryNeck, InventoryType.ArmoryWrist, InventoryType.ArmoryRings, InventoryType.ArmorySoulCrystal,
    };

    private readonly Dictionary<int, List<CraftRecipe>> recipes = new();
    private readonly Dictionary<int, string> ingredientNames = new();
    private readonly Dictionary<uint, WorldInfo> worlds = new();

    public GameData()
    {
        this.LoadItems();
        this.LoadRecipes();
    }

    public ItemList Items { get; } = new();

    /// <summary>Region number, then the names of its data centers.</summary>
    public SortedDictionary<uint, List<string>> DataCenters { get; } = new();

    /// <summary>The recipes that make this item (empty = it cannot be crafted).</summary>
    public List<CraftRecipe> RecipesOf(int itemId) => this.recipes.TryGetValue(itemId, out var list) ? list : new List<CraftRecipe>();

    /// <summary>The world with this number, or null (not logged in, not a public world, or the data centers are not loaded yet).</summary>
    public WorldInfo? WorldOf(uint rowId) => this.worlds.TryGetValue(rowId, out var world) ? world : null;

    /// <summary>Also knows ingredients that cannot be sold on the market board.</summary>
    public string NameOf(int itemId)
    {
        if (this.Items.Find(itemId) == null && this.ingredientNames.TryGetValue(itemId, out var name))
            return name;
        return this.Items.NameOf(itemId);
    }

    /// <summary>How many you own, NQ and HQ apart. Main thread only.</summary>
    public static unsafe (int Nq, int Hq) Owned(int itemId)
    {
        int nq = 0, hq = 0;
        var manager = InventoryManager.Instance();
        if (manager == null)
            return (0, 0);
        foreach (var bag in OwnBags)
        {
            var container = manager->GetInventoryContainer(bag);
            if (container == null || !container->IsLoaded)
                continue;
            for (var i = 0; i < container->Size; i++)
            {
                var slot = container->GetInventorySlot(i);
                if (slot == null || slot->ItemId != (uint)itemId)
                    continue;
                if ((slot->Flags & InventoryItem.ItemFlags.HighQuality) != 0)
                    hq += slot->Quantity;
                else
                    nq += slot->Quantity;
            }
        }

        return (nq, hq);
    }

    /// <summary>The game puts invisible hyphens (where a long name may be cut) in some names; the search must not trip over them.</summary>
    private static string Clean(string name) => name.Replace("\u00AD", string.Empty);

    private void LoadItems()
    {
        foreach (var row in Services.DataManager.GetExcelSheet<Item>(ClientLanguage.English))
        {
            if (row.ItemSearchCategory.RowId == 0)
                continue;   // cannot be sold on the market board
            var name = Clean(row.Name.ExtractText());
            if (name.Length == 0)
                continue;
            this.Items.Add(new MarketItem
            {
                Id = (int)row.RowId,
                Name = name,
                SearchName = name.ToLowerInvariant(),
                CanBeHq = row.CanBeHq,
                StackSize = (int)row.StackSize,
                NpcPrice = row.PriceLow,
            });
        }
    }

    private void LoadRecipes()
    {
        var items = Services.DataManager.GetExcelSheet<Item>(ClientLanguage.English);
        foreach (var row in Services.DataManager.GetExcelSheet<Recipe>(ClientLanguage.English))
        {
            var result = (int)row.ItemResult.RowId;
            if (this.Items.Find(result) == null)
                continue;
            var recipe = new CraftRecipe
            {
                RecipeId = (int)row.RowId,
                ItemId = result,
                Craft = row.CraftType.ValueNullable?.Name.ExtractText() ?? string.Empty,
                Level = row.RecipeLevelTable.ValueNullable?.ClassJobLevel ?? 0,
                Stars = row.RecipeLevelTable.ValueNullable?.Stars ?? 0,
                Makes = row.AmountResult,
            };
            for (var i = 0; i < row.Ingredient.Count; i++)
            {
                var id = row.Ingredient[i].RowId;
                int amount = row.AmountIngredient[i];
                if (id == 0 || amount <= 0 || !items.TryGetRow(id, out var ingredient))
                    continue;
                recipe.Ingredients.Add(new Ingredient((int)id, amount));
                this.ingredientNames[(int)id] = Clean(ingredient.Name.ExtractText());
            }

            if (recipe.Ingredients.Count == 0)
                continue;
            if (!this.recipes.TryGetValue(result, out var list))
                this.recipes[result] = list = new List<CraftRecipe>();
            list.Add(recipe);
        }
    }

    /// <summary>
    /// (12/26) v1.0.1: puts every world on the data center that Universalis names for it. The world names still come from the game.
    /// </summary>
    public void SetDataCenters(List<DataCenter> list)
    {
        this.worlds.Clear();
        this.DataCenters.Clear();
        var names = Services.DataManager.GetExcelSheet<World>(ClientLanguage.English);
        foreach (var center in list)
        {
            var region = Array.IndexOf(RegionNames, center.Region);
            if (region < 1)
                continue;   // China and Korea have their own game
            foreach (var id in center.Worlds)
            {
                if (!names.TryGetRow((uint)id, out var row))
                    continue;
                var name = Clean(row.Name.ExtractText());
                if (name.Length > 0)
                    this.worlds[(uint)id] = new WorldInfo { Name = name, DataCenter = center.Name, Region = center.Region };
            }

            if (!this.DataCenters.TryGetValue((uint)region, out var centers))
                this.DataCenters[(uint)region] = centers = new List<string>();
            centers.Add(center.Name);
        }
    }
}
