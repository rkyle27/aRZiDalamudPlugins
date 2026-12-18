using System;
using System.Collections.Generic;
using System.Globalization;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.Network.Structures;
using Dalamud.Game.Text;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using Lumina.Excel.Sheets;

namespace RetainerTools;

/// <summary>
/// (12/19) owner: "Undercut Price" - when the current listings are opened while selling with a retainer,
/// the cheapest other listing minus the amount is copied to the clipboard (and optionally /echo'd).
/// Same game hooks as Penny Pincher: RetainerSell (the price window) tells whether the item is HQ,
/// ItemSearchResult (the listings window) starts a request, IMarketBoard.OfferingsReceived brings the listings.
/// </summary>
public sealed class UndercutCopier : IDisposable
{
    private readonly Configuration config;
    private readonly Random rng = new();

    private bool newRequest;
    private int lastRequestId = -1;
    private bool itemHq;

    public UndercutCopier(Configuration config)
    {
        this.config = config;
        Services.MarketBoard.OfferingsReceived += this.OnOfferingsReceived;
        Services.AddonLifecycle.RegisterListener(AddonEvent.PostSetup, "RetainerSell", this.OnRetainerSellSetup);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PostSetup, "ItemSearchResult", this.OnItemSearchResultSetup);
    }

    public void Dispose()
    {
        Services.MarketBoard.OfferingsReceived -= this.OnOfferingsReceived;
        Services.AddonLifecycle.UnregisterListener(AddonEvent.PostSetup, "RetainerSell", this.OnRetainerSellSetup);
        Services.AddonLifecycle.UnregisterListener(AddonEvent.PostSetup, "ItemSearchResult", this.OnItemSearchResultSetup);
    }

    /// <summary>True while a retainer is being used (the game's item order module knows the active retainer).</summary>
    public static unsafe bool RetainerActive()
    {
        var module = ItemOrderModule.Instance();
        return module != null && module->ActiveRetainerId != 0;
    }

    /// <summary>Ids of this character's retainers.</summary>
    public static unsafe HashSet<ulong> OwnRetainerIds()
    {
        var ids = new HashSet<ulong>();
        var rm = RetainerManager.Instance();
        if (rm == null)
            return ids;
        var count = rm->GetRetainerCount();
        for (uint i = 0; i < count; i++)
        {
            var r = rm->GetRetainerBySortedIndex(i);
            if (r != null && r->RetainerId != 0)
                ids.Add(r->RetainerId);
        }

        return ids;
    }

    private unsafe void OnRetainerSellSetup(AddonEvent type, AddonArgs args)
    {
        // The price window's item name has the HQ glyph in front for HQ items.
        var addon = (AddonRetainerSell*)args.Addon.Address;
        if (addon == null || addon->ItemName == null)
        {
            this.itemHq = false;
            return;
        }

        var name = addon->ItemName->NodeText.ExtractText();
        this.itemHq = name.Contains(Undercut.HqGlyph);
    }

    private void OnItemSearchResultSetup(AddonEvent type, AddonArgs args)
    {
        // (12/19) owner: only retainer market boards (not the public market board).
        if (!this.config.UndercutEnabled || !RetainerActive())
        {
            this.newRequest = false;
            return;
        }

        this.newRequest = true;
    }

    private void OnOfferingsReceived(IMarketBoardCurrentOfferings offerings)
    {
        if (!this.newRequest || !this.config.UndercutEnabled || !RetainerActive())
            return;
        if (offerings.ItemListings.Count == 0)
            return;

        var itemId = offerings.ItemListings[0].ItemId;
        var canBeHq = false;
        var itemName = string.Empty;
        if (Services.DataManager.GetExcelSheet<Item>().TryGetRow(itemId, out var row))
        {
            canBeHq = row.CanBeHq;
            itemName = row.Name.ExtractText();
        }

        var hq = this.itemHq && canBeHq;
        var listings = new List<Listing>(offerings.ItemListings.Count);
        foreach (var l in offerings.ItemListings)
            listings.Add(new Listing(l.RetainerId, l.IsHq, l.PricePerUnit));

        var listingPrice = Undercut.ChooseListingPrice(listings, OwnRetainerIds(), hq);
        if (listingPrice == null)
            return;   // no listing left: copy nothing, print nothing

        // Same as Penny Pincher: the same request can come again (after "Please wait and try your search again.").
        if (offerings.RequestId == this.lastRequestId)
            return;
        this.lastRequestId = offerings.RequestId;

        var c = this.config;
        var amount = Undercut.PickAmount(c.UndercutRandom, c.UndercutAmount, c.UndercutMin, c.UndercutMax, this.rng);
        var price = Undercut.Apply(listingPrice.Value, amount);

        ImGui.SetClipboardText(price.ToString(CultureInfo.InvariantCulture));

        if (c.UndercutEcho)
        {
            Services.ChatGui.Print(new XivChatEntry
            {
                Type = XivChatType.Echo,
                Message = Undercut.FormatEcho(itemName, hq, price),
            });
        }

        this.newRequest = false;
    }
}
