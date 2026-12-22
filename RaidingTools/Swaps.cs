using System;
using System.Collections.Generic;
using RaidingTools.Windows;

namespace RaidingTools;

/// <summary>
/// (12/17) owner: icon swaps. After a party member uses the base skill, its icon shows another skill for a while; the base
/// skill's recast keeps running in the background (Cooldowns.cs, unchanged) and is shown again when the swap ends.
///  - SCH Summon Seraph -> Consolation for 22 s (Seraph's time). Shows the charges 2 -> 1 -> 0 as Consolation is used
///    (owner 1B: no charge timer); at 0 the icon is grey with "0". Back to Summon Seraph after 22 s whatever the count.
///  - WHM Temperance -> Divine Caress for 30 s or until Divine Caress is used (only from Divine Caress' level, 100).
///  - AST Neutral Sect -> Sun Sign for 30 s or until Sun Sign is used (only from Sun Sign's level, 100).
///  - (12/22) owner 1.2.0: "Whispering Dawn And Fey Illuminasion change icon when SCH Used Summon Seraph" - for Seraph's
///    22 s the Whispering Dawn icon shows Angel's Whisper and Fey Illumination shows Seraphic Illumination. Same button and
///    same recast, so the base skill's cooldown keeps showing on the swapped icon (only icon / name change).
///  - (12/22) owner 1.2.0: "tempera grassa?" - PCT Tempera Coat -> Tempera Grassa for 10 s (Tempera Coat's shield) or until
///    Tempera Grassa is used (only from Tempera Grassa's level, 88).
/// Hard-coded table (my choice, accepted): the skill list file and its parser stay as they were.
/// Not shown on the test party. Cleared with the cooldowns on a zone change, wipe or duty restart.
/// </summary>
public sealed class Swaps
{
    private sealed class Rule
    {
        public string Job = string.Empty;      // job abbreviation of the member who uses the base skill
        public uint BaseId;                    // the base skill (its icon is swapped)
        public string ShowName = string.Empty; // the skill shown instead
        public uint ShowId;                    // its action id (icon)
        public uint[] UseIds = Array.Empty<uint>();   // ids that count as a use of the shown skill
        public uint PetUseId;                  // a use of this id comes from the member's pet (0 = none)
        public double Seconds;                 // how long the swap lasts after the base skill is used
        public int Level;                      // the swap only happens from this (synced) level up
        public int Uses;                       // >0: the shown skill's charges count down and the swap stays to the end;
                                               // 0: the swap ends when the shown skill is used once
        public uint TriggerId;                 // (12/22) owner 1.2.0: 0 = a use of BaseId starts the swap; else a use of this id
        public bool KeepCooldown;              // (12/22) owner 1.2.0: true = only icon / name change, the base cooldown stays shown
    }

    private sealed class Active
    {
        public Rule Rule = null!;
        public DateTime Ends;
        public int Left;
        public DateTime LastCounted = DateTime.MinValue;
        public uint LastCountedId;
    }

    // (12/17) owner 1B / coordinator: one Consolation press can be reported twice: as the SCH's own button (16546) and as
    // the Seraph pet's action (16547). If the OTHER id for the same SCH arrives within this time of a counted use, it is the
    // same press and is not counted again. This is only the de-dup of the two ids, not a limit on anything else.
    private static readonly TimeSpan SamePressWindow = TimeSpan.FromSeconds(1.5);

    private static readonly Rule[] Rules =
    {
        new() { Job = "SCH", BaseId = 16545, ShowName = "Consolation", ShowId = 16546, UseIds = new uint[] { 16546, 16547 }, PetUseId = 16547, Seconds = 22, Level = 80, Uses = 2 },
        new() { Job = "WHM", BaseId = 16536, ShowName = "Divine Caress", ShowId = 37011, UseIds = new uint[] { 37011 }, Seconds = 30, Level = 100 },
        new() { Job = "AST", BaseId = 16559, ShowName = "Sun Sign", ShowId = 37031, UseIds = new uint[] { 37031 }, Seconds = 30, Level = 100 },

        // (12/22) owner 1.2.0: Summon Seraph (16545) -> Whispering Dawn shows Angel's Whisper, Fey Illumination shows Seraphic Illumination
        new() { Job = "SCH", TriggerId = 16545, BaseId = 16537, ShowName = "Angel's Whisper", ShowId = 16550, Seconds = 22, Level = 80, KeepCooldown = true },
        new() { Job = "SCH", TriggerId = 16545, BaseId = 16538, ShowName = "Seraphic Illumination", ShowId = 16551, Seconds = 22, Level = 80, KeepCooldown = true },

        // (12/22) owner 1.2.0: Tempera Coat -> Tempera Grassa
        new() { Job = "PCT", BaseId = 34685, ShowName = "Tempera Grassa", ShowId = 34686, UseIds = new uint[] { 34686 }, Seconds = 10, Level = 88 },
    };

    private readonly Plugin plugin;
    private readonly object gate = new();
    private readonly Dictionary<string, Active> active = new();     // entityId + "|" + base id
    private readonly Dictionary<uint, uint> lastSequence = new();   // caster entityId -> last swap action's GlobalSequence

    public Swaps(Plugin plugin)
    {
        this.plugin = plugin;
    }

    public void Reset()
    {
        lock (this.gate)
        {
            this.active.Clear();
            this.lastSequence.Clear();
        }
    }

    /// <summary>Called for every action result (from Cooldowns' hook), before the skill list is checked.</summary>
    public void OnAbility(uint casterId, uint actionId, uint spellId, uint sequence)
    {
        // (12/22) owner 1.2.0: one use can start several swaps (Summon Seraph: Consolation, Angel's Whisper, Seraphic
        // Illumination), so every rule is checked and the repeat check is done once per action (was: first rule only).
        var sequenceChecked = false;
        foreach (var r in Rules)
        {
            var trigger = r.TriggerId != 0 ? r.TriggerId : r.BaseId;   // (12/22) owner 1.2.0
            var isBase = actionId == trigger || spellId == trigger;
            var isUse = Array.IndexOf(r.UseIds, actionId) >= 0 || (spellId != 0 && Array.IndexOf(r.UseIds, spellId) >= 0);
            if (!isBase && !isUse)
                continue;

            var usedId = Array.IndexOf(r.UseIds, actionId) >= 0 ? actionId : spellId;

            // the member: the caster itself, or for the pet's action the pet's owner (Consolation is cast by Seraph)
            var m = this.plugin.Party.Find(casterId);
            if (m == null && isUse && r.PetUseId != 0 && usedId == r.PetUseId)
            {
                var pet = Services.ObjectTable.SearchByEntityId(casterId);
                if (pet != null && pet.OwnerId != 0)
                    m = this.plugin.Party.Find(pet.OwnerId);
            }

            if (m == null || Jobs.AbbrOf(m.Job) != r.Job)
                continue;

            var key = m.EntityId + "|" + r.BaseId;
            var now = DateTime.UtcNow;
            lock (this.gate)
            {
                // the same action reported again (same server sequence number): count it once (as Cooldowns.cs does)
                // (12/22) owner 1.2.0: checked once per action, not once per rule
                if (sequence != 0 && !sequenceChecked)
                {
                    sequenceChecked = true;
                    if (this.lastSequence.TryGetValue(casterId, out var last) && last == sequence)
                        return;
                    this.lastSequence[casterId] = sequence;
                }

                if (isBase)
                {
                    if (Cooldowns.LevelOf(m) >= r.Level)
                        this.active[key] = new Active { Rule = r, Ends = now.AddSeconds(r.Seconds), Left = r.Uses };
                    continue;   // (12/22) owner 1.2.0: next rule (was return)
                }

                if (!this.active.TryGetValue(key, out var a) || a.Ends <= now)
                    continue;   // (12/22) owner 1.2.0: next rule (was return)

                if (r.Uses == 0)
                {
                    this.active.Remove(key);   // used once: back to the base skill
                    continue;   // (12/22) owner 1.2.0: next rule (was return)
                }

                if (a.LastCountedId != 0 && a.LastCountedId != usedId && now - a.LastCounted < SamePressWindow)
                    continue;   // the other id of the same press ((12/22) owner 1.2.0: next rule, was return)
                if (a.Left > 0)
                    a.Left--;
                a.LastCounted = now;
                a.LastCountedId = usedId;
            }

            continue;   // (12/22) owner 1.2.0: next rule (was return)
        }
    }

    /// <summary>If this member's skill is swapped right now, makes the icon show the swapped skill.</summary>
    public void ApplyTo(DrawIcon d, Member m, Skill vis, DateTime now, string firstName, string baseState)
    {
        Rule? rule = null;
        int left;
        lock (this.gate)
        {
            Active? a = null;
            foreach (var r in Rules)
            {
                if (!vis.Ids.Contains(r.BaseId) || !this.active.TryGetValue(m.EntityId + "|" + r.BaseId, out var found))
                    continue;
                if (found.Ends <= now)
                {
                    this.active.Remove(m.EntityId + "|" + r.BaseId);   // over: back to the base skill
                    continue;
                }

                a = found;
                rule = r;
                break;
            }

            if (a == null || rule == null)
                return;
            left = a.Left;
        }

        d.IconId = this.plugin.Icons.ActionIcon(rule.ShowId);
        d.Label = rule.ShowName;

        // (12/22) owner 1.2.0: Seraph's Angel's Whisper / Seraphic Illumination: same button, so the cooldown shown stays
        if (rule.KeepCooldown)
        {
            d.Tip = rule.ShowName + " - " + firstName + "\n(" + vis.Name + ": " + baseState + ")";
            return;
        }

        d.Remaining = 0;
        d.Fraction = 0;
        if (rule.Uses > 0)
        {
            d.MaxCharges = rule.Uses;
            d.Available = left;   // 0 = grey with "0", no sweep, no seconds (coordinator's answer 2)
        }
        else
        {
            d.MaxCharges = 1;
            d.Available = 1;
        }

        d.Tip = rule.ShowName + " - " + firstName + "\n" +
                (rule.Uses > 0 ? left + " of " + rule.Uses + " charges left" : "Ready") +
                "\n(" + vis.Name + ": " + baseState + ")";
    }
}
