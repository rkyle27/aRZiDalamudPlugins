using System;
using System.Collections.Generic;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace PartyCooldowns;

/// <summary>(12/06) One party member as the overlay shows it.</summary>
public sealed class Member
{
    public uint EntityId;
    public string Name = string.Empty;
    public uint Job;
    public int Level;
    public int PartySlot = 99;
}

/// <summary>(12/06) Job abbreviations and roles by ClassJob row id (same table as the ACT version).</summary>
public static class Jobs
{
    public static readonly string?[] Abbr = new string?[43];
    public static readonly string?[] Role = new string?[43];

    static Jobs()
    {
        string[] map =
        {
            "19:PLD:TANK", "21:WAR:TANK", "32:DRK:TANK", "37:GNB:TANK",
            "24:WHM:HEALER", "28:SCH:HEALER", "33:AST:HEALER", "40:SGE:HEALER",
            "20:MNK:MELEE", "22:DRG:MELEE", "30:NIN:MELEE", "34:SAM:MELEE", "39:RPR:MELEE", "41:VPR:MELEE",
            "23:BRD:RANGED", "31:MCH:RANGED", "38:DNC:RANGED",
            "25:BLM:CASTER", "27:SMN:CASTER", "35:RDM:CASTER", "42:PCT:CASTER",
            "1:GLA:TANK", "3:MRD:TANK", "6:CNJ:HEALER", "2:PGL:MELEE", "4:LNC:MELEE", "29:ROG:MELEE",
            "5:ARC:RANGED", "7:THM:CASTER", "26:ACN:CASTER", "36:BLU:CASTER",
        };
        foreach (var m in map)
        {
            var p = m.Split(':');
            var id = int.Parse(p[0]);
            Abbr[id] = p[1];
            Role[id] = p[2];
        }
    }

    public static bool Known(uint job) => job > 0 && job < Abbr.Length && Abbr[job] != null;

    public static string AbbrOf(uint job) => Known(job) ? Abbr[job]! : "?";

    public static string RoleOf(uint job) => Known(job) ? Role[job]! : string.Empty;

    public static string RoleOfAbbr(string abbr)
    {
        for (var i = 0; i < Abbr.Length; i++)
        {
            if (Abbr[i] == abbr)
                return Role[i]!;
        }

        return string.Empty;
    }
}

/// <summary>
/// (12/06) The party from the game: members, jobs and levels from Dalamud's party list (level = the character's
/// current level, which is the synced level in duties), the in-game party list order from AgentHUD.
/// Solo (no party list) = just me. Refreshed every frame on the framework thread.
/// </summary>
public sealed unsafe class Party
{
    private const uint InvalidId = 0xE0000000;

    private readonly object gate = new();
    private List<Member> members = new();

    public uint MyId { get; private set; }

    /// <summary>The current members in party list order (a copy that the caller may keep).</summary>
    public List<Member> Snapshot()
    {
        lock (this.gate)
            return new List<Member>(this.members);
    }

    public Member? Find(uint entityId)
    {
        lock (this.gate)
        {
            foreach (var m in this.members)
            {
                if (m.EntityId == entityId)
                    return m;
            }
        }

        return null;
    }

    public void Refresh()
    {
        var list = new List<Member>();
        var me = Services.ObjectTable.LocalPlayer;
        if (me == null)
        {
            this.Swap(list, 0);
            return;
        }

        // in-game party list display order
        var slots = new Dictionary<uint, int>();
        try
        {
            var hud = AgentHUD.Instance();
            if (hud != null)
            {
                var span = hud->PartyMembers;
                var count = Math.Min((int)hud->PartyMemberCount, span.Length);
                for (var i = 0; i < count; i++)
                {
                    var id = span[i].EntityId;
                    if (id != 0 && id != InvalidId)
                        slots[id] = span[i].Index;
                }
            }
        }
        catch (Exception ex)
        {
            Services.Log.Warning(ex, "Party Cooldowns: could not read the party list order.");
        }

        if (Services.PartyList.Length > 0)
        {
            var n = 0;
            foreach (var pm in Services.PartyList)
            {
                n++;
                if (pm == null || pm.EntityId == 0 || pm.EntityId == InvalidId)
                    continue;
                var m = new Member
                {
                    EntityId = pm.EntityId,
                    Name = pm.Name.TextValue,
                    Job = pm.ClassJob.RowId,
                    Level = pm.Level,
                    PartySlot = slots.TryGetValue(pm.EntityId, out var s) ? s : 10 + n,
                };

                // a character nearby: its own job and level (the level is the synced level in duties)
                if (pm.GameObject is ICharacter c)
                {
                    if (c.Level > 0)
                        m.Level = c.Level;
                    if (Jobs.Known(c.ClassJob.RowId))
                        m.Job = c.ClassJob.RowId;
                }

                if (Jobs.Known(m.Job))
                    list.Add(m);
            }
        }

        if (list.Count == 0 && Jobs.Known(me.ClassJob.RowId))
        {
            list.Add(new Member
            {
                EntityId = me.EntityId,
                Name = me.Name.TextValue,
                Job = me.ClassJob.RowId,
                Level = me.Level,
                PartySlot = 0,
            });
        }

        list.Sort((a, b) => a.PartySlot.CompareTo(b.PartySlot));
        this.Swap(list, me.EntityId);
    }

    private void Swap(List<Member> list, uint myId)
    {
        lock (this.gate)
        {
            this.members = list;
            this.MyId = myId;
        }
    }
}
