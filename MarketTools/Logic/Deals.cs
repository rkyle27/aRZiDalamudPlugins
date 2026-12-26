using System;
using System.Collections.Generic;

namespace MarketTools.Logic;

/// <summary>(12/26) One deal popup on the screen.</summary>
public sealed class DealPopup
{
    public int Number;          // makes its window name different from the others
    public Deal Deal;
    public long ShownAt;

    public DealPopup(int number, Deal deal, long shownAt)
    {
        this.Number = number;
        this.Deal = deal;
        this.ShownAt = shownAt;
    }
}

/// <summary>(12/26) What happens with a deal: the message lines, the popups and the list of the last 30.</summary>
public sealed class Deals
{
    public const int MaxListed = 30;
    public const long LinePauseMs = 1500;
    public const long PopupMs = 20000;
    public const long FadeMs = 2000;
    public const int PopupsPerRow = 5;

    public List<Deal> Listed = new List<Deal>();            // oldest first
    public List<DealPopup> Popups = new List<DealPopup>();

    private readonly List<string> lines = new List<string>();
    private long nextLineAt;
    private int lastNumber;

    public void Add(Deal deal, string itemName, bool chat, bool popup, long nowMs)
    {
        this.Listed.Add(deal);
        if (this.Listed.Count > MaxListed)
            this.Listed.RemoveAt(0);
        if (chat)
            this.lines.Add(LineOf(deal, itemName));
        if (popup)
        {
            this.lastNumber++;
            this.Popups.Add(new DealPopup(this.lastNumber, deal, nowMs));
        }
    }

    /// <summary>The next message line, at most one every 1.5 seconds (null = nothing to print now).</summary>
    public string? NextLine(long nowMs)
    {
        if (this.lines.Count == 0 || nowMs < this.nextLineAt)
            return null;
        string line = this.lines[0];
        this.lines.RemoveAt(0);
        this.nextLineAt = nowMs + LinePauseMs;
        return line;
    }

    /// <summary>Takes away the popups that have faded out.</summary>
    public void DropOldPopups(long nowMs)
    {
        for (int i = this.Popups.Count - 1; i >= 0; i--)
        {
            if (nowMs - this.Popups[i].ShownAt >= PopupMs + FadeMs)
                this.Popups.RemoveAt(i);
        }
    }

    public static int SecondsLeft(DealPopup popup, long nowMs)
    {
        long left = PopupMs - (nowMs - popup.ShownAt);
        return left > 0 ? (int)((left + 999) / 1000) : 0;
    }

    /// <summary>1 while it is shown, going down to 0 in the 2 seconds after that.</summary>
    public static double Alpha(DealPopup popup, long nowMs)
    {
        long over = nowMs - popup.ShownAt - PopupMs;
        if (over <= 0)
            return 1;
        return Math.Max(0, 1 - ((double)over / FadeMs));
    }

    public static string LineOf(Deal deal, string itemName)
    {
        return "Market deal: " + itemName + (deal.Hq ? " HQ " : " NQ ") + Formulas.Gil(deal.Price) + " gil on [" + deal.DataCenter + "] "
            + deal.World + " (-" + deal.Percent + "% vs median " + Formulas.Gil(deal.Median) + ")";
    }
}
