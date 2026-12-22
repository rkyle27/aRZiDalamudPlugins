using System;
using System.Collections.Generic;
using Dalamud.Game.DutyState;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace RaidingTools;

/// <summary>(12/06) Cooldown state of one member's skill group: when each used charge comes back.</summary>
public sealed class CdState
{
    public List<DateTime> Pending = new();
    public DateTime LastUse = DateTime.MinValue;
}

/// <summary>
/// (12/06) Skill use detection and cooldown state (same rules as the ACT version).
/// The game's action results (ActionEffectHandler.Receive, the same hook Damage Style uses) tell which party
/// member used which action. Recast and charges by level, "replaces": using either skill starts the cooldown.
/// Everything starts fresh on a zone change and on a wipe / duty restart.
/// </summary>
public sealed unsafe class Cooldowns : IDisposable
{
    private const byte ActionTypeAction = 1;   // FFXIVClientStructs ActionType.Action

    private readonly Plugin plugin;
    private readonly Hook<ActionEffectHandler.Delegates.Receive>? hook;
    private readonly object gate = new();
    private readonly Dictionary<string, CdState> cds = new();      // entityId + "|" + group
    private readonly Dictionary<uint, uint> lastSequence = new();  // entityId -> last action's GlobalSequence

    public Cooldowns(Plugin plugin)
    {
        this.plugin = plugin;
        try
        {
            if (ActionEffectHandler.MemberFunctionPointers.Receive == null)
                throw new InvalidOperationException("action effect function not found (game patch?)");
            this.hook = Services.Hooks.HookFromAddress<ActionEffectHandler.Delegates.Receive>(
                (nint)ActionEffectHandler.MemberFunctionPointers.Receive, this.Detour);
            this.hook.Enable();
        }
        catch (Exception ex)
        {
            this.hook = null;
            Services.Log.Error(ex, "Party Cooldowns: could not hook action results; skill use is not seen until fixed.");
        }

        Services.ClientState.TerritoryChanged += this.OnTerritoryChanged;
        Services.DutyState.DutyWiped += this.OnDutyReset;
        Services.DutyState.DutyRecommenced += this.OnDutyReset;
    }

    public bool Active => this.hook != null;

    public void Dispose()
    {
        Services.ClientState.TerritoryChanged -= this.OnTerritoryChanged;
        Services.DutyState.DutyWiped -= this.OnDutyReset;
        Services.DutyState.DutyRecommenced -= this.OnDutyReset;
        this.hook?.Disable();
        this.hook?.Dispose();
    }

    public void Reset()
    {
        lock (this.gate)
        {
            this.cds.Clear();
            this.lastSequence.Clear();
        }

        this.plugin.Swaps.Reset();   // (12/17) owner: icon swaps start fresh with the cooldowns
        this.plugin.AstDraw.Reset();   // (12/22) owner 1.2.0: AST Draw cards start fresh too
    }

    private void OnTerritoryChanged(uint territory) => this.Reset();

    private void OnDutyReset(IDutyStateEventArgs args) => this.Reset();

    private void Detour(
        uint casterEntityId,
        Character* casterPtr,
        System.Numerics.Vector3* targetPos,
        ActionEffectHandler.Header* header,
        ActionEffectHandler.TargetEffects* effects,
        GameObjectId* targetEntityIds)
    {
        try
        {
            if (header != null && header->ActionType == ActionTypeAction)
                this.OnAbility(casterEntityId, header->ActionId, header->SpellId, header->GlobalSequence);
        }
        catch (Exception ex)
        {
            Services.Log.Error(ex, "Party Cooldowns: skill use check error.");
        }

        this.hook!.Original(casterEntityId, casterPtr, targetPos, header, effects, targetEntityIds);
    }

    private void OnAbility(uint casterId, uint actionId, uint spellId, uint sequence)
    {
        // (12/17) owner: icon swaps (Summon Seraph -> Consolation, Temperance -> Divine Caress, Neutral Sect -> Sun Sign).
        // Checked first: Consolation comes from the Seraph pet (not a party member) and the swapped skills are not in the list.
        this.plugin.Swaps.OnAbility(casterId, actionId, spellId, sequence);
        this.plugin.AstDraw.OnAbility(casterId, actionId, spellId, sequence);   // (12/22) owner 1.2.0: AST Draw cards

        var m = this.plugin.Party.Find(casterId);

        // (12/22) owner 1.2.0: Angel's Whisper (16550) / Seraphic Illumination (16551) come from the Seraph pet: they count
        // for its owner's Whispering Dawn / Fey Illumination (only these two pet actions, so faerie actions start nothing).
        if (m == null && (actionId is 16550 or 16551 || spellId is 16550 or 16551))
        {
            var pet = Services.ObjectTable.SearchByEntityId(casterId);
            if (pet != null && pet.OwnerId != 0)
                m = this.plugin.Party.Find(pet.OwnerId);
        }

        if (m == null || !Jobs.Known(m.Job))
            return;
        var skills = this.plugin.Skills.Skills;
        var s = FindSkill(skills, m, actionId, spellId);
        if (s == null)
            return;

        var key = m.EntityId + "|" + s.Group;   // (12/22) owner 1.2.0: the member (was casterId; the same except for the Seraph pet)
        var now = DateTime.UtcNow;
        lock (this.gate)
        {
            // the same action reported again (same server sequence number): count it once
            if (sequence != 0)
            {
                if (this.lastSequence.TryGetValue(casterId, out var last) && last == sequence)
                    return;
                this.lastSequence[casterId] = sequence;
            }

            var shown = VisibleSkill(skills, m, s.Group) ?? s;
            var lvl = LevelOf(m);
            var max = Math.Max(1, shown.ChargesAt(lvl));
            var recast = shown.RecastAt(lvl);
            if (!this.cds.TryGetValue(key, out var st))
            {
                st = new CdState();
                this.cds[key] = st;
            }

            st.Pending.RemoveAll(d => d <= now);
            if (st.Pending.Count >= max)
                st.Pending.Clear();   // out of step (e.g. reset we did not see): start over
            var start = st.Pending.Count == 0 ? now : st.Pending[^1];
            st.Pending.Add(start.AddSeconds(recast));
            st.LastUse = now;
        }
    }

    /// <summary>How many charges are used and the seconds until the next one comes back.</summary>
    public void GetState(uint entityId, string group, DateTime now, out int used, out double remaining)
    {
        used = 0;
        remaining = 0;
        lock (this.gate)
        {
            if (!this.cds.TryGetValue(entityId + "|" + group, out var st))
                return;
            st.Pending.RemoveAll(dt => dt <= now);
            used = st.Pending.Count;
            if (used > 0)
                remaining = (st.Pending[0] - now).TotalSeconds;
        }
    }

    // ------------------------------------------------------------------
    //  Skill rules (same as the ACT version)
    // ------------------------------------------------------------------
    public static int LevelOf(Member m) => m.Level > 0 ? m.Level : 100;

    public static bool SkillFor(Member m, Skill s)
    {
        if (!Jobs.Known(m.Job))
            return false;
        return s.Job == Jobs.AbbrOf(m.Job) || s.Job == Jobs.RoleOf(m.Job);
    }

    private Skill? FindSkill(List<Skill> skills, Member m, uint actionId, uint spellId)
    {
        foreach (var s in skills)
        {
            if (SkillFor(m, s) && (s.Ids.Contains(actionId) || (spellId != 0 && s.Ids.Contains(spellId))))
                return s;
        }

        // by name (for a line without the right id), like the ACT version
        var name = this.plugin.Icons.ActionName(actionId);
        if (name.Length == 0)
            return null;
        foreach (var s in skills)
        {
            if (SkillFor(m, s) && s.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
                return s;
        }

        return null;
    }

    /// <summary>The skill of a group that is shown at this member's level (highest learned).</summary>
    public static Skill? VisibleSkill(List<Skill> skills, Member m, string group)
    {
        var lvl = LevelOf(m);
        Skill? best = null;
        foreach (var s in skills)
        {
            if (s.Group != group || !SkillFor(m, s) || s.Level > lvl)
                continue;
            if (best == null || s.Level >= best.Level)
                best = s;
        }

        return best;
    }
}
