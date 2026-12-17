using System;
using System.Collections.Generic;
using Dalamud.Game.Gui.FlyText;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;

namespace RaidingTools;

/// <summary>Who dealt a number and to whom (from the game's screen log, just before the fly text is made).</summary>
public readonly record struct HitInfo(FlyTextKind Kind, int Value, uint SourceId, uint TargetId, uint ActionId, long Ticks);

/// <summary>
/// (12/06) Remembers, for every new fly text, who it came from and who it hit.
/// The game's fly text itself does not say this; the screen log call that creates it does.
/// We hook that call (BattleLog.AddToScreenLogWithScreenLogKind, from FFXIVClientStructs) and
/// pair each fly text with the matching entry (same kind and same number).
/// If the hook can't be made (e.g. after a game patch) everything that doesn't need it still works.
/// (12/17) owner: moved from Damage Style; used only by the hit labels' "For numbers from" boxes now.
/// </summary>
public sealed unsafe class HitLog : IDisposable
{
    // Entries that never got a fly text (e.g. fly text turned off in the game's settings) are dropped
    // after this long, so a later number can't be paired with an old entry. (12/06, my choice; 10 s so busy
    // pulls where the game shows fly text late still pair, the same window DamageInfo uses.)
    private static readonly long StaleAfterTicks = TimeSpan.FromSeconds(10).Ticks;

    private readonly Hook<BattleLog.Delegates.AddToScreenLogWithScreenLogKind>? hook;
    private readonly List<HitInfo> pending = new();
    private readonly object gate = new();

    public bool Active => this.hook != null;

    public HitLog()
    {
        try
        {
            if (BattleLog.MemberFunctionPointers.AddToScreenLogWithScreenLogKind == null)
                throw new InvalidOperationException("screen log function not found (game patch?)");
            this.hook = Services.Hooks.HookFromAddress<BattleLog.Delegates.AddToScreenLogWithScreenLogKind>(
                (nint)BattleLog.MemberFunctionPointers.AddToScreenLogWithScreenLogKind, this.Detour);
            this.hook.Enable();
        }
        catch (Exception ex)
        {
            this.hook = null;
            Services.Log.Error(ex, "Raiding Tools: could not hook the screen log; the hit labels' \"For numbers from\" boxes can't tell who hit whom until fixed."); // (12/17) owner: DamageInfo options removed
        }
    }

    private void Detour(
        BattleChara* target,
        BattleChara* source,
        int screenLogKind,
        byte option,
        byte actionKind,
        uint actionId,
        int value1,
        int value2,
        int value3)
    {
        try
        {
            var entry = new HitInfo(
                (FlyTextKind)screenLogKind,
                value1,
                source != null ? source->EntityId : 0,
                target != null ? target->EntityId : 0,
                actionId,
                DateTime.UtcNow.Ticks);

            lock (this.gate)
            {
                this.DropStale(entry.Ticks);
                this.pending.Add(entry);
            }
        }
        catch (Exception ex)
        {
            Services.Log.Error(ex, "Raiding Tools: screen log hook error."); // (12/17) owner: plugin renamed
        }

        this.hook!.Original(target, source, screenLogKind, option, actionKind, actionId, value1, value2, value3);
    }

    /// <summary>Takes the oldest waiting entry with this kind and number, if there is one.</summary>
    public bool TryTake(FlyTextKind kind, int value, out HitInfo info)
    {
        lock (this.gate)
        {
            this.DropStale(DateTime.UtcNow.Ticks);
            for (var i = 0; i < this.pending.Count; i++)
            {
                var e = this.pending[i];
                if (e.Kind == kind && e.Value == value)
                {
                    this.pending.RemoveAt(i);
                    info = e;
                    return true;
                }
            }
        }

        info = default;
        return false;
    }

    private void DropStale(long now)
    {
        this.pending.RemoveAll(e => now - e.Ticks > StaleAfterTicks);
    }

    public void Dispose()
    {
        this.hook?.Disable();
        this.hook?.Dispose();
        lock (this.gate)
            this.pending.Clear();
    }
}
