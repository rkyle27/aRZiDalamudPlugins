using System;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using MarketTools.Logic;

namespace MarketTools.Windows;

/// <summary>(12/26) Crafting profit: do I earn or lose gil if I buy the ingredients and sell the result?</summary>
public sealed class CraftingPage
{
    private readonly Plugin plugin;
    private readonly ItemPicker picker;
    private readonly ItemQuery ingredientQuery;
    private readonly ItemQuery resultQuery;
    private int itemId;
    private int recipeIndex;

    public CraftingPage(Plugin plugin, ItemPicker picker)
    {
        this.plugin = plugin;
        this.picker = picker;
        this.ingredientQuery = new ItemQuery(plugin.Loader);
        this.resultQuery = new ItemQuery(plugin.Loader);
    }

    public void Draw()
    {
        var c = this.plugin.Configuration;
        this.picker.Draw();
        var item = this.picker.Chosen;
        if (item == null)
            return;

        if (item.Id != this.itemId)
        {
            this.itemId = item.Id;
            this.recipeIndex = 0;
        }

        var recipes = this.plugin.GameData.RecipesOf(item.Id);
        if (recipes.Count == 0)
        {
            ImGui.TextUnformatted("This item cannot be crafted.");
            return;
        }

        if (recipes.Count > 1)
        {
            var names = new string[recipes.Count];
            for (var i = 0; i < names.Length; i++)
                names[i] = RecipeText(recipes[i]) + "##recipe" + recipes[i].RecipeId;
            Ui.Combo("Recipe", ref this.recipeIndex, names, 0, 300f);
        }

        var recipe = recipes[this.recipeIndex];
        var scope = c.CraftScope;
        if (Ui.Combo("Ingredient prices from", ref scope, Ui.Scopes))
        {
            c.CraftScope = scope;
            c.Save();
        }

        if (item.CanBeHq)
        {
            ImGui.SameLine();
            var hq = c.CraftSellHq;
            if (ImGui.Checkbox("Sell as HQ", ref hq))
            {
                c.CraftSellHq = hq;
                c.Save();
            }
        }

        ImGui.SameLine();
        if (ImGui.Button("Refresh##craft"))
        {
            this.ingredientQuery.Refresh();
            this.resultQuery.Refresh();
        }

        if (recipes.Count == 1)
            ImGui.TextDisabled(RecipeText(recipe));

        // ---- the two requests: ingredients (chosen scope) and the result (home world) ----
        var from = this.plugin.ScopeName(c.CraftScope);
        var fromWorld = c.CraftScope == Configuration.MyWorld ? from : string.Empty;
        var home = this.plugin.ScopeName(Configuration.MyWorld);
        var ids = CraftResult.IdsToAsk(recipe, this.plugin.GameData.Items.Sellable);
        if (ids.Count > 0)
        {
            this.ingredientQuery.Tick("Crafting profit, ingredients of " + item.Name + " on " + from, Requests.Ingredients(from, ids),
                text => Parser.Prices(text, ids, fromWorld));
        }
        else
        {
            this.ingredientQuery.Clear();
        }

        this.resultQuery.Tick("Crafting profit, " + item.Name + " on " + home, Requests.CraftResult(home, item.Id),
            text => Parser.Prices(text, Requests.One(item.Id), home));

        if (this.ingredientQuery.Loading() || this.resultQuery.Loading())
        {
            ImGui.TextDisabled("loading...");
            return;
        }

        if (this.ingredientQuery.Failed() || this.resultQuery.Failed())
        {
            ImGui.TextColored(Ui.Red, "A request failed (see the log below). Press Refresh to try again.");
            return;
        }

        var prices = this.ingredientQuery.Answer() as List<ItemPrices> ?? new List<ItemPrices>();
        var atHome = this.resultQuery.Answer() is List<ItemPrices> { Count: > 0 } list ? list[0] : null;
        this.DrawResult(recipe, CraftResult.Of(recipe, prices, atHome, item.CanBeHq && c.CraftSellHq), home);
    }

    private static string RecipeText(CraftRecipe recipe) =>
        recipe.Craft + " level " + recipe.Level + (recipe.Stars > 0 ? ", " + recipe.Stars + (recipe.Stars == 1 ? " star" : " stars") : string.Empty) +
        ", makes " + recipe.Makes;

    private void DrawResult(CraftRecipe recipe, CraftResult result, string home)
    {
        if (ImGui.BeginTable("##mt-craft", 5, ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg | ImGuiTableFlags.SizingStretchProp))
        {
            ImGui.TableSetupColumn("Ingredient", ImGuiTableColumnFlags.WidthStretch, 3.5f);
            ImGui.TableSetupColumn("Qty", ImGuiTableColumnFlags.WidthStretch, 0.6f);
            ImGui.TableSetupColumn("Cheapest", ImGuiTableColumnFlags.WidthStretch, 1.5f);
            ImGui.TableSetupColumn("World", ImGuiTableColumnFlags.WidthStretch, 1.4f);
            ImGui.TableSetupColumn("Cost", ImGuiTableColumnFlags.WidthStretch, 1.5f);
            ImGui.TableHeadersRow();
            foreach (var cost in result.Costs)
                this.DrawCost(cost);
            ImGui.EndTable();
        }

        ImGui.TextUnformatted($"Total cost: {Formulas.Gil(result.TotalCost)} gil");
        if (result.AnyMissing)
            ImGui.TextColored(Ui.Red, "The real cost is higher: the ingredients in red have no market price.");
        if (result.SalePrice <= 0)
        {
            ImGui.TextUnformatted("Expected sale price: unknown (no sales and no listings on " + home + ")");
            return;
        }

        ImGui.TextUnformatted($"Expected sale price: {Formulas.Gil(result.SalePrice)} gil each on {home} ({result.SaleFrom}), {Formulas.Gil(result.Revenue)} gil for {recipe.Makes}");
        if (result.Profit >= 0)
            ImGui.TextColored(Ui.Green, $"Profit: {Formulas.Gil(result.Profit)} gil");
        else
            ImGui.TextColored(Ui.Red, $"Loss: {Formulas.Gil(-result.Profit)} gil");
        ImGui.TextDisabled("Market tax is not included. Ingredients are always bought, at the cheapest price for the whole quantity.");
    }

    private void DrawCost(IngredientCost cost)
    {
        var name = this.plugin.GameData.NameOf(cost.ItemId);
        ImGui.TableNextRow();
        ImGui.TableNextColumn();
        CopyIcon.Draw("ingredient" + cost.ItemId, name);
        if (cost.Missing)
            ImGui.TextColored(Ui.Red, name);
        else if (cost.Crystal)
            ImGui.TextDisabled(name);
        else
            ImGui.TextUnformatted(name);
        Ui.Cell(Formulas.Gil(cost.Quantity));
        if (cost.Crystal)
        {
            ImGui.TableNextColumn();
            ImGui.TextDisabled("not counted");
            Ui.Cell(string.Empty);
            Ui.Cell(string.Empty);
            return;
        }

        if (cost.Missing)
        {
            ImGui.TableNextColumn();
            ImGui.TextColored(Ui.Red, "no market price");
            Ui.Cell(string.Empty);
            Ui.Cell(string.Empty);
            return;
        }

        Ui.Cell(Formulas.Gil(cost.Price));
        Ui.Cell(cost.World);
        Ui.Cell(Formulas.Gil(cost.Cost));
    }
}
