using System;
using System.Collections.Generic;
using System.Globalization;

namespace RetainerTools;

/// <summary>(12/19) One market board listing, reduced to what the undercut choice needs.</summary>
public readonly record struct Listing(ulong RetainerId, bool IsHq, uint PricePerUnit);

/// <summary>
/// (12/19) The pure undercut logic (no game access, so it can be checked by hand / in a test).
/// owner: works like Penny Pincher, but: only retainer market boards, never undercut own retainers,
/// always compare HQ with HQ, no Shift toggle, no modulo, no multiple, no minimum price.
/// </summary>
public static class Undercut
{
    /// <summary>The HQ glyph the game puts in front of HQ item names.</summary>
    public const char HqGlyph = '\uE03C';

    /// <summary>
    /// Returns the price of the listing to undercut, or null when none is left.
    /// Listings come sorted by price (cheapest first), so the first one that is left is used.
    /// </summary>
    /// <param name="listings">The current listings, in the order the game sent them.</param>
    /// <param name="ownRetainers">Ids of this character's retainers (their listings are skipped).</param>
    /// <param name="hqOnly">true = the item being listed is HQ (and can be HQ): only HQ listings count.</param>
    public static uint? ChooseListingPrice(IReadOnlyList<Listing> listings, ISet<ulong> ownRetainers, bool hqOnly)
    {
        foreach (var l in listings)
        {
            if (ownRetainers.Contains(l.RetainerId))
                continue;   // (12/19) owner: never undercut own retainers
            if (hqOnly && !l.IsHq)
                continue;   // (12/19) owner: always check for quality difference (HQ item -> HQ listings only; NQ item -> any)
            return l.PricePerUnit;
        }

        return null;
    }

    /// <summary>The amount to subtract: the fixed amount, or a new random whole number from min to max (both included).</summary>
    public static int PickAmount(bool random, int fixedAmount, int min, int max, Random rng)
    {
        if (!random)
            return Math.Max(1, fixedAmount);

        min = Math.Max(1, min);
        max = Math.Max(min, max);
        if (max == int.MaxValue)
            return rng.Next(min, max);   // max + 1 would overflow
        return rng.Next(min, max + 1);   // (12/19) owner: "a random 1-5 can be deducted" (upper bound of Next is exclusive)
    }

    /// <summary>Listing price minus the amount, never below 1 gil. (12/19) owner-approved: below 1 -> 1.</summary>
    public static long Apply(uint listingPrice, int amount) => Math.Max(1L, (long)listingPrice - amount);

    /// <summary>"2,999 gil" (thousands separators, the same on every PC language).</summary>
    public static string FormatGil(long price) => price.ToString("N0", CultureInfo.InvariantCulture) + " gil";

    /// <summary>
    /// (12/19) owner: "Print /echo [ItemName] : [Undercut Price]" -> e.g. "Silencing Potion : 2,999 gil",
    /// with the HQ glyph in front for HQ items.
    /// </summary>
    public static string FormatEcho(string itemName, bool hq, long price) =>
        (hq ? HqGlyph.ToString() : string.Empty) + itemName + " : " + FormatGil(price);
}
