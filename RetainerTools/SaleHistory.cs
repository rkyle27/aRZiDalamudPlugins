using System;
using System.Collections.Generic;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace RetainerTools;

/// <summary>(12/19) One page of the Retainer History window: a retainer and its saved sales (null = No Data).</summary>
public readonly record struct HistoryPage(ulong RetainerId, string RetainerName, RetainerSales? Sales);

/// <summary>
/// (12/19) owner: "Retainer History" - saves what the game's sale history window ("View sale history.") shows,
/// per retainer, for the current character. A new read replaces that retainer's rows. Saved in the plugin config.
/// </summary>
public sealed class SaleHistory : IDisposable
{
    private const string HistoryAddon = "RetainerHistory";

    private readonly Configuration config;

    public SaleHistory(Configuration config)
    {
        this.config = config;
        // The rows may come with the window's setup or later (when the game gets the data), so all three are read.
        Services.AddonLifecycle.RegisterListener(AddonEvent.PostSetup, HistoryAddon, this.OnHistoryEvent);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PostRefresh, HistoryAddon, this.OnHistoryEvent);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PostRequestedUpdate, HistoryAddon, this.OnHistoryEvent);
    }

    public void Dispose()
    {
        Services.AddonLifecycle.UnregisterListener(AddonEvent.PostSetup, HistoryAddon, this.OnHistoryEvent);
        Services.AddonLifecycle.UnregisterListener(AddonEvent.PostRefresh, HistoryAddon, this.OnHistoryEvent);
        Services.AddonLifecycle.UnregisterListener(AddonEvent.PostRequestedUpdate, HistoryAddon, this.OnHistoryEvent);
    }

    /// <summary>The retainer being used now (0 = none) and its name.</summary>
    public static unsafe (ulong Id, string Name) ActiveRetainer()
    {
        var rm = RetainerManager.Instance();
        if (rm != null)
        {
            var r = rm->GetActiveRetainer();
            if (r != null && r->RetainerId != 0)
                return (r->RetainerId, r->NameString);
        }

        var module = ItemOrderModule.Instance();
        var id = module != null ? module->ActiveRetainerId : 0;
        return (id, id != 0 ? RetainerName(id) : string.Empty);
    }

    /// <summary>
    /// The pages the arrows go through: this character's retainers that have saved data, in the game's retainer order,
    /// plus the active retainer (always, even without data).
    /// </summary>
    public unsafe List<HistoryPage> Pages(ulong activeId)
    {
        var pages = new List<HistoryPage>();
        var saved = this.ForCharacter(false);
        var rm = RetainerManager.Instance();
        var count = rm != null ? rm->GetRetainerCount() : 0;
        for (uint i = 0; i < count; i++)
        {
            var r = rm->GetRetainerBySortedIndex(i);
            if (r == null || r->RetainerId == 0)
                continue;
            RetainerSales? sales = null;
            var has = saved != null && saved.TryGetValue(r->RetainerId, out sales);
            if (has || r->RetainerId == activeId)
                pages.Add(new HistoryPage(r->RetainerId, r->NameString, sales));
        }

        if (pages.Count == 0 && saved != null)
        {
            // The game's retainer list is not loaded: show what is saved.
            foreach (var (id, sales) in saved)
                pages.Add(new HistoryPage(id, sales.RetainerName, sales));
        }

        if (activeId != 0 && !pages.Exists(p => p.RetainerId == activeId))
        {
            RetainerSales? sales = null;
            saved?.TryGetValue(activeId, out sales);
            pages.Insert(0, new HistoryPage(activeId, RetainerName(activeId), sales));
        }

        return pages;
    }

    private static unsafe string RetainerName(ulong id)
    {
        var rm = RetainerManager.Instance();
        if (rm == null)
            return string.Empty;
        var count = rm->GetRetainerCount();
        for (uint i = 0; i < count; i++)
        {
            var r = rm->GetRetainerBySortedIndex(i);
            if (r != null && r->RetainerId == id)
                return r->NameString;
        }

        return string.Empty;
    }

    /// <summary>This character's saved sales (null when there are none and <paramref name="create"/> is false).</summary>
    private Dictionary<ulong, RetainerSales>? ForCharacter(bool create)
    {
        var cid = Services.PlayerState.ContentId;
        if (cid == 0)
            return null;
        if (this.config.Sales.TryGetValue(cid, out var dict))
            return dict;
        if (!create)
            return null;
        dict = new Dictionary<ulong, RetainerSales>();
        this.config.Sales[cid] = dict;
        return dict;
    }

    private void OnHistoryEvent(AddonEvent type, AddonArgs args)
    {
        if (!this.config.HistoryEnabled)
            return;

        var rows = SaleHistoryReader.Read(args, type.ToString());
        if (rows.Count == 0)
            return;   // nothing read (yet): keep what is saved

        var (id, name) = ActiveRetainer();
        var dict = this.ForCharacter(true);
        if (id == 0 || dict == null)
        {
            Services.Log.Debug("RetainerHistory: rows read, but no active retainer / character - not saved.");
            return;
        }

        // (12/19) owner: a new grab replaces that retainer's rows.
        dict[id] = new RetainerSales
        {
            RetainerName = name,
            GrabbedAt = DateTime.Now,
            Rows = rows,
        };
        this.config.Save();
    }
}
