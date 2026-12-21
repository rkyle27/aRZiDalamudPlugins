using System;
using System.Collections.Generic;

namespace RaidingTools;

/// <summary>(12/06) 8 fake members with cooldowns running, only for setting up the look (same as the ACT version).</summary>
public sealed class TestParty
{
    private readonly Configuration config;   // (12/22) owner: preview level and jobs come from the settings
    private List<Member>? members;
    private DateTime start;

    public TestParty(Configuration config) => this.config = config;   // (12/22) owner: preview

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
        // (12/22) owner: "Preview with job selection" - the picked job of each of the 8 slots at the picked level;
        // name = job + slot (e.g. "PLD 1"), only seen in the tooltips.
        var jobs = this.config.PreviewJobs;
        var l = new List<Member>();
        for (var i = 0; i < jobs.Count; i++)
            l.Add(new Member { EntityId = (uint)(i + 1), Name = Jobs.AbbrOf(jobs[i]) + " " + (i + 1), Job = jobs[i], Level = this.config.PreviewLevel, PartySlot = i });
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
