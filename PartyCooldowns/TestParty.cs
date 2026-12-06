using System;
using System.Collections.Generic;

namespace PartyCooldowns;

/// <summary>(12/06) 8 fake members with cooldowns running, only for setting up the look (same as the ACT version).</summary>
public sealed class TestParty
{
    private List<Member>? members;
    private DateTime start;

    public List<Member> Members
    {
        get
        {
            if (this.members == null)
                this.Make();
            return this.members!;
        }
    }

    public void Make()
    {
        uint[] jobs = { 19, 32, 24, 40, 20, 39, 23, 27 };
        string[] names = { "Tank One", "Tank Two", "Healer One", "Healer Two", "Melee One", "Melee Two", "Ranged One", "Caster One" };
        var l = new List<Member>();
        for (var i = 0; i < jobs.Length; i++)
            l.Add(new Member { EntityId = (uint)(i + 1), Name = names[i], Job = jobs[i], Level = 100, PartySlot = i });
        this.members = l;
        this.start = DateTime.UtcNow;
    }

    /// <summary>Every 3rd skill is cooling down, looping so the sweep can be seen.</summary>
    public void State(Member m, Skill s, double recast, int max, DateTime now, out int used, out double remaining)
    {
        used = 0;
        remaining = 0;
        var h = (m.Name.GetHashCode() ^ s.Name.GetHashCode()) & 0x7fffffff;
        if (h % 3 != 0)
            return;
        var cycle = recast + 8;
        var t = ((now - this.start).TotalSeconds + (h % 97)) % cycle;
        if (t >= recast)
            return;
        used = max > 1 && h % 2 == 0 ? 1 : max;
        remaining = recast - t;
    }
}
