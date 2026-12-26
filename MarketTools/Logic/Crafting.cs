using System.Collections.Generic;

namespace MarketTools.Logic;

/// <summary>(12/26) One ingredient of a recipe.</summary>
public sealed class Ingredient
{
    public int ItemId;
    public int Quantity;

    public Ingredient(int itemId, int quantity)
    {
        this.ItemId = itemId;
        this.Quantity = quantity;
    }
}

/// <summary>(12/26) One recipe from the game's data.</summary>
public sealed class CraftRecipe
{
    public int RecipeId;
    public int ItemId;
    public string Craft = string.Empty;
    public int Level;
    public int Stars;
    public int Makes = 1;
    public List<Ingredient> Ingredients = new List<Ingredient>();
}

/// <summary>(12/26) One ingredient with its cost.</summary>
public sealed class IngredientCost
{
    public int ItemId;
    public int Quantity;
    public bool Crystal;        // shards, crystals and clusters are not counted
    public bool Missing;        // not sold on the market, or no listings
    public long Price;
    public string World = string.Empty;
    public double Cost;
}

/// <summary>(12/26) Crafting profit: buy every ingredient at its cheapest price and sell the result at home.</summary>
public sealed class CraftResult
{
    public List<IngredientCost> Costs = new List<IngredientCost>();
    public double TotalCost;
    public bool AnyMissing;     // the real cost is higher
    public double SalePrice;    // 0 = unknown
    public string SaleFrom = string.Empty;
    public double Revenue;
    public double Profit;

    public static bool IsCrystal(int itemId)
    {
        return itemId >= 2 && itemId <= 19;
    }

    /// <summary>The ingredients to ask prices for.</summary>
    public static List<int> IdsToAsk(CraftRecipe recipe, HashSet<int> sellable)
    {
        var ids = new List<int>();
        foreach (var ingredient in recipe.Ingredients)
        {
            if (!IsCrystal(ingredient.ItemId) && sellable.Contains(ingredient.ItemId) && !ids.Contains(ingredient.ItemId))
                ids.Add(ingredient.ItemId);
        }

        ids.Sort();
        return ids;
    }

    public static CraftResult Of(CraftRecipe recipe, List<ItemPrices> ingredientPrices, ItemPrices? atHome, bool sellAsHq)
    {
        var result = new CraftResult();
        foreach (var ingredient in recipe.Ingredients)
        {
            var cost = CostOf(ingredient, ingredientPrices);
            result.Costs.Add(cost);
            result.TotalCost += cost.Cost;
            if (cost.Missing)
                result.AnyMissing = true;
        }

        if (atHome != null)
            result.SetSalePrice(atHome, sellAsHq);
        result.Revenue = result.SalePrice * recipe.Makes;
        result.Profit = result.Revenue - result.TotalCost;
        return result;
    }

    private static IngredientCost CostOf(Ingredient ingredient, List<ItemPrices> prices)
    {
        var cost = new IngredientCost();
        cost.ItemId = ingredient.ItemId;
        cost.Quantity = ingredient.Quantity;
        cost.Crystal = IsCrystal(ingredient.ItemId);
        if (cost.Crystal)
            return cost;

        var cheapest = CheapestOf(ingredient.ItemId, prices);
        if (cheapest == null)
        {
            cost.Missing = true;
            return cost;
        }

        cost.Price = cheapest.Price;
        cost.World = cheapest.World;
        cost.Cost = (double)cheapest.Price * ingredient.Quantity;
        return cost;
    }

    /// <summary>The cheapest listing, NQ or HQ (null = none).</summary>
    private static Listing? CheapestOf(int itemId, List<ItemPrices> prices)
    {
        Listing? cheapest = null;
        foreach (var item in prices)
        {
            if (item.ItemId != itemId)
                continue;
            foreach (var listing in item.Listings)
            {
                if (cheapest == null || Formulas.CompareListings(listing, cheapest) < 0)
                    cheapest = listing;
            }
        }

        return cheapest;
    }

    /// <summary>The first that exists: average of the HQ sales, average of all sales, Universalis' average, cheapest listing.</summary>
    private void SetSalePrice(ItemPrices atHome, bool sellAsHq)
    {
        if (sellAsHq)
        {
            this.SalePrice = Formulas.AverageSalePrice(Formulas.SalesOf(atHome.Sales, true));
            this.SaleFrom = "average of the last HQ sales";
            if (this.SalePrice > 0)
                return;
        }

        this.SalePrice = Formulas.AverageSalePrice(atHome.Sales);
        this.SaleFrom = "average of the last sales";
        if (this.SalePrice > 0)
            return;

        this.SalePrice = atHome.Average;
        this.SaleFrom = "average price from Universalis";
        if (this.SalePrice > 0)
            return;

        var list = new List<ItemPrices>();
        list.Add(atHome);
        var cheapest = CheapestOf(atHome.ItemId, list);
        this.SalePrice = cheapest != null ? cheapest.Price : 0;
        this.SaleFrom = cheapest != null ? "cheapest listing" : string.Empty;
    }
}
