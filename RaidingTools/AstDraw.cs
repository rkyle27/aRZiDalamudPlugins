using System;
using System.Collections.Generic;

namespace RaidingTools;

/// <summary>
/// (12/22) owner 1.2.0: "partycooldowns is ast on party add umbral or astral draw and what they currently have, no cooldowns on
/// cards but gray out the used cards. on "show these" checkboxes as "AST Draw"." / "1A" (other ASTs' cards worked out from
/// their Draw).
/// For every AST in the party: after their Astral Draw (37017) or Umbral Draw (37018), that draw's cards are their hand:
///   Astral: the Balance, the Arrow, the Spire (+ Lord of Crowns from lv70)
///   Umbral: the Spear, the Bole, the Ewer (+ Lady of Crowns from lv70)
/// A card is played (grey) when its id is used, or Play I / II / III / Minor Arcana (slot 1 / 2 / 3 / crown) is used.
/// A new Draw replaces the hand. Nothing is known for an AST until their first Draw is seen. The player's own AST uses the
/// same action results (no job gauge). Cleared with the cooldowns on a zone change, wipe or duty restart.
/// (12/22) owner 1.2.2: "ast only cards and no astral/unbral draw icon?" + "A": a Draw icon first, showing the NEXT Draw like the
/// game's button (after Astral Draw: Umbral Draw), grey with the 55 s sweep (the two Draws share one recast).
/// </summary>
public sealed class AstDraw
{
    public const uint AstralDrawId = 37017;
    public const uint UmbralDrawId = 37018;
    public const int DrawLevel = 30;
    public const int CrownLevel = 70;
    public const double DrawRecast = 55;   // (12/22) owner 1.2.2: Astral Draw / Umbral Draw shared recast

    // slot 0..2 = Play I / II / III, slot 3 = Minor Arcana (crown card)
    private static readonly uint[] AstralCards = { 37023, 37024, 37025, 7444 };   // the Balance, the Arrow, the Spire, Lord of Crowns
    private static readonly uint[] UmbralCards = { 37026, 37027, 37028, 7445 };   // the Spear, the Bole, the Ewer, Lady of Crowns
    private static readonly uint[] PlayIds = { 37019, 37020, 37021, 37022 };      // Play I, Play II, Play III, Minor Arcana

    private sealed class Hand
    {
        public bool Umbral;
        public bool[] Played = new bool[4];
        public DateTime DrawnAt;   // (12/22) owner 1.2.2: when the Draw was used (for the Draw icon's cooldown)
    }

    private readonly Plugin plugin;
    private readonly object gate = new();
    private readonly Dictionary<uint, Hand> hands = new();          // member entityId -> hand
    private readonly Dictionary<uint, uint> lastSequence = new();   // caster entityId -> last counted GlobalSequence

    public AstDraw(Plugin plugin)
    {
        this.plugin = plugin;
    }

    /// <summary>The card id in a slot of an Astral (false) or Umbral (true) hand.</summary>
    public static uint CardId(bool umbral, int slot) => umbral ? UmbralCards[slot] : AstralCards[slot];

    public void Reset()
    {
        lock (this.gate)
        {
            this.hands.Clear();
            this.lastSequence.Clear();
        }
    }

    /// <summary>Called for every action result (from Cooldowns' hook).</summary>
    public void OnAbility(uint casterId, uint actionId, uint spellId, uint sequence)
    {
        var id = Kind(actionId) != 0 ? actionId : (spellId != 0 && Kind(spellId) != 0 ? spellId : 0);
        if (id == 0)
            return;

        var m = this.plugin.Party.Find(casterId);
        if (m == null || Jobs.AbbrOf(m.Job) != "AST")
            return;

        lock (this.gate)
        {
            // the same action reported again (same server sequence number): count it once (as Cooldowns.cs does)
            if (sequence != 0)
            {
                if (this.lastSequence.TryGetValue(casterId, out var last) && last == sequence)
                    return;
                this.lastSequence[casterId] = sequence;
            }

            if (id == AstralDrawId || id == UmbralDrawId)
            {
                this.hands[m.EntityId] = new Hand { Umbral = id == UmbralDrawId, DrawnAt = DateTime.UtcNow };   // (12/22) owner 1.2.2: + DrawnAt   // a new Draw replaces the hand
                return;
            }

            if (!this.hands.TryGetValue(m.EntityId, out var hand))
                return;   // no Draw seen yet

            var slot = Array.IndexOf(PlayIds, id);
            if (slot < 0)
                slot = Array.IndexOf(AstralCards, id);
            if (slot < 0)
                slot = Array.IndexOf(UmbralCards, id);
            if (slot >= 0)
                hand.Played[slot] = true;
        }
    }

    /// <summary>This member's hand: false = no Draw seen yet.</summary>
    public bool TryGetHand(uint entityId, out bool umbral, out bool[] played)
    {
        lock (this.gate)
        {
            if (this.hands.TryGetValue(entityId, out var hand))
            {
                umbral = hand.Umbral;
                played = (bool[])hand.Played.Clone();
                return true;
            }
        }

        umbral = false;
        played = new bool[4];
        return false;
    }

    /// <summary>(12/22) owner 1.2.2: the last Draw seen for this member and when (false = none seen yet).</summary>
    public bool TryGetDraw(uint entityId, out bool umbral, out DateTime drawnAt)
    {
        lock (this.gate)
        {
            if (this.hands.TryGetValue(entityId, out var hand))
            {
                umbral = hand.Umbral;
                drawnAt = hand.DrawnAt;
                return true;
            }
        }

        umbral = false;
        drawnAt = DateTime.MinValue;
        return false;
    }

    // 1 = a Draw, 2 = a play (card or Play button), 0 = neither
    private static int Kind(uint id)
    {
        if (id == AstralDrawId || id == UmbralDrawId)
            return 1;
        if (Array.IndexOf(PlayIds, id) >= 0 || Array.IndexOf(AstralCards, id) >= 0 || Array.IndexOf(UmbralCards, id) >= 0)
            return 2;
        return 0;
    }
}
