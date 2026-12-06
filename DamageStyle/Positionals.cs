using System;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace DamageStyle;

/// <summary>Did one of my positional actions land from the right side.</summary>
public enum PositionalResult
{
    None,
    Hit,
    Miss,
}

/// <summary>
/// (12/06) positionals. v0.3.0 used a built-in table (A); v0.3.1 uses DamageInfo's downloaded table (owner's choice B).
/// The game tells how much of a hit's potency came from bonuses (combo + positional) in the damage effect's
/// Param2. <see cref="PositionalSheet"/> (DamageInfo's public table, owner's choice B) lists, per action, which
/// Param2 values mean "positional hit"; any other value is a miss. Only my own actions.
/// </summary>
public sealed unsafe class Positionals : IDisposable
{
    private const byte EffectDamage = 3;
    private static readonly long KeepTicks = TimeSpan.FromSeconds(10).Ticks;

    private readonly Configuration config;
    private readonly PositionalSheet sheet;
    private readonly Hook<ActionEffectHandler.Delegates.Receive>? hook;
    private readonly List<(uint ActionId, uint TargetId, int Value, PositionalResult Result, long Ticks)> pending = new();
    private readonly object gate = new();

    private int hits;
    private int tries;
    private DateTime combatStart = DateTime.Now;

    public bool Active => this.hook != null;

    public PositionalSheet Sheet => this.sheet;

    public Positionals(Configuration config)
    {
        this.config = config;
        this.sheet = new PositionalSheet();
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
            Services.Log.Error(ex, "Damage Style: could not hook action effects; positionals are off until fixed.");
        }

        Services.Condition.ConditionChange += this.OnConditionChange;
    }

    public void Dispose()
    {
        Services.Condition.ConditionChange -= this.OnConditionChange;
        this.hook?.Disable();
        this.hook?.Dispose();
        this.sheet.Dispose();
    }

    /// <summary>Takes the result for my damage number (action, target, amount), if there is one.</summary>
    public PositionalResult Take(uint actionId, uint targetId, int value)
    {
        lock (this.gate)
        {
            this.DropOld(DateTime.UtcNow.Ticks);
            for (var i = 0; i < this.pending.Count; i++)
            {
                var p = this.pending[i];
                if (p.Value == value && p.TargetId == targetId && (p.ActionId == actionId || actionId == 0))
                {
                    this.pending.RemoveAt(i);
                    Services.Log.Info($"Damage Style positional: matched fly text {value} on target {targetId} -> {p.Result}");
                    return p.Result;
                }
            }

            if (this.pending.Count > 0)
                Services.Log.Info($"Damage Style positional: NO match for fly text {value} (action {actionId}, target {targetId}); waiting: {this.pending.Count}");
        }

        return PositionalResult.None;
    }

    private bool AnyOn() => this.config.PositionalHitColorEnabled || this.config.PositionalMissColorEnabled
                            || this.config.PositionalHitTextEnabled || this.config.PositionalMissTextEnabled
                            || this.config.PositionalHitSoundEnabled || this.config.PositionalMissSoundEnabled
                            || this.config.PositionalReportEnabled;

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
            var me = Services.ObjectTable.LocalPlayer;
            var table = this.sheet.Current;
            if (me != null && casterEntityId == me.EntityId && header != null && this.AnyOn()
                && (!table.Level100Only || me.Level == PositionalTable.Level)
                && (table.Hits.TryGetValue(header->ActionId, out var hitValues)
                    || table.Hits.TryGetValue(header->SpellId, out hitValues)))
            {
                // Hit if any damage effect on any target carries a "hit" bonus value.
                var result = PositionalResult.Miss;
                var found = false;
                for (var t = 0; t < header->NumTargets; t++)
                {
                    foreach (var e in effects[t].Effects)
                    {
                        if (e.Type != EffectDamage)
                            continue;
                        found = true;
                        if (hitValues.Contains(e.Param2))
                            result = PositionalResult.Hit;
                        Services.Log.Info($"Damage Style positional: action {header->ActionId} (spell {header->SpellId}) level {me.Level} target {(uint)(ulong)targetEntityIds[t]} damage {e.Value + (e.Param3 << 16)} bonus {e.Param2}");
                    }
                }

                if (found)
                {
                    Services.Log.Info($"Damage Style positional: action {header->ActionId} -> {result}");
                    this.Record(header, effects, targetEntityIds, result);
                    this.tries++;
                    if (result == PositionalResult.Hit)
                        this.hits++;
                    this.PlaySound(result);
                }
            }
        }
        catch (Exception ex)
        {
            Services.Log.Error(ex, "Damage Style: positional check error.");
        }

        this.hook!.Original(casterEntityId, casterPtr, targetPos, header, effects, targetEntityIds);
    }

    private void Record(ActionEffectHandler.Header* header, ActionEffectHandler.TargetEffects* effects, GameObjectId* targets, PositionalResult result)
    {
        var now = DateTime.UtcNow.Ticks;
        lock (this.gate)
        {
            this.DropOld(now);
            for (var t = 0; t < header->NumTargets; t++)
            {
                var targetId = (uint)(ulong)targets[t];
                foreach (var e in effects[t].Effects)
                {
                    if (e.Type != EffectDamage)
                        continue;
                    var value = e.Value + (e.Param3 << 16);
                    this.pending.Add((header->ActionId, targetId, value, result, now));
                }
            }
        }
    }

    private void DropOld(long now) => this.pending.RemoveAll(p => now - p.Ticks > KeepTicks);

    private void PlaySound(PositionalResult result)
    {
        var (on, id) = result == PositionalResult.Hit
            ? (this.config.PositionalHitSoundEnabled, this.config.PositionalHitSound)
            : (this.config.PositionalMissSoundEnabled, this.config.PositionalMissSound);
        if (on)
            PlayChatSound(id);
    }

    /// <summary>Plays one of the game's chat sounds (&lt;se.1&gt; to &lt;se.16&gt;).</summary>
    public static void PlayChatSound(int id)
    {
        try
        {
            if (id is >= 1 and <= 16)
                UIGlobals.PlayChatSoundEffect((uint)id);
        }
        catch (Exception ex)
        {
            Services.Log.Warning(ex, "Damage Style: could not play sound.");
        }
    }

    private void OnConditionChange(ConditionFlag flag, bool value)
    {
        if (flag != ConditionFlag.InCombat)
            return;

        if (value)
        {
            this.hits = 0;
            this.tries = 0;
            this.combatStart = DateTime.Now;
            return;
        }

        if (!this.config.PositionalReportEnabled || this.tries == 0)
            return;

        var percent = 100f * this.hits / this.tries;
        ushort color = percent switch
        {
            >= 90f => 504,
            >= 70f => 500,
            _ => 705,
        };
        var time = DateTime.Now - this.combatStart;
        var msg = new SeStringBuilder()
            .AddUiForeground("[Damage Style] ", 506)
            .AddText($"Positionals {this.hits} / {this.tries} (")
            .AddUiForeground($"{percent:F1}%", color)
            .AddText($") in {(int)time.TotalMinutes}:{time.Seconds:D2}")
            .Build();
        Services.Chat.Print(msg);
    }
}
