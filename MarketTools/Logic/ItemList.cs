using System;
using System.Collections.Generic;

namespace MarketTools.Logic;

/// <summary>(12/26) One item that can be sold on the market board.</summary>
public sealed class MarketItem
{
    public int Id;
    public string Name = string.Empty;
    public string SearchName = string.Empty;    // the name in lower case
    public bool CanBeHq;
    public int StackSize;
    public long NpcPrice;
}

/// <summary>(12/26) All market board items, the item search and the "Recently hovered" row.</summary>
public sealed class ItemList
{
    public const int MaxSuggestions = 8;
    public const int MaxRecent = 15;

    public HashSet<int> Sellable = new HashSet<int>();
    public HashSet<int> HqItems = new HashSet<int>();
    public List<int> Recent = new List<int>();  // newest first

    private readonly Dictionary<int, MarketItem> byId = new Dictionary<int, MarketItem>();
    private readonly List<MarketItem> all = new List<MarketItem>();

    public void Add(MarketItem item)
    {
        this.byId.Add(item.Id, item);
        this.all.Add(item);
        this.Sellable.Add(item.Id);
        if (item.CanBeHq)
            this.HqItems.Add(item.Id);
    }

    public int Size()
    {
        return this.all.Count;
    }

    /// <summary>The item, or null when it cannot be sold on the market board.</summary>
    public MarketItem? Find(int id)
    {
        return this.byId.ContainsKey(id) ? this.byId[id] : null;
    }

    public string NameOf(int id)
    {
        return this.byId.ContainsKey(id) ? this.byId[id].Name : "Item " + id;
    }

    /// <summary>At most 8: the item with that ID, then names that start with the text, then names that contain it.</summary>
    public List<MarketItem> Search(string text)
    {
        var found = new List<MarketItem>();
        string wanted = text.Trim().ToLowerInvariant();
        if (wanted.Length == 0)
            return found;

        foreach (var item in this.all)
        {
            if (string.Equals(wanted, item.Id.ToString()))
                found.Add(item);
        }

        foreach (var item in this.all)
        {
            if (found.Count >= MaxSuggestions)
                return found;
            if (item.SearchName.IndexOf(wanted, StringComparison.Ordinal) == 0 && !found.Contains(item))
                found.Add(item);
        }

        foreach (var item in this.all)
        {
            if (found.Count >= MaxSuggestions)
                return found;
            if (item.SearchName.IndexOf(wanted, StringComparison.Ordinal) > 0 && !found.Contains(item))
                found.Add(item);
        }

        return found;
    }

    /// <summary>An item the mouse was on for 1 second goes to the front of "Recently hovered".</summary>
    public void AddRecent(int id)
    {
        if (!this.byId.ContainsKey(id))
            return;
        int at = this.Recent.IndexOf(id);
        if (at == 0)
            return;
        if (at > 0)
            this.Recent.RemoveAt(at);
        this.Recent.Insert(0, id);
        if (this.Recent.Count > MaxRecent)
            this.Recent.RemoveAt(this.Recent.Count - 1);
    }
}
