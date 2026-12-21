using System;
using System.Collections.Generic;
using System.Text;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Client.System.String;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace RaidingTools;

/// <summary>
/// (12/22) owner: new page "Ready". "Check box for when to check: 1 when ready check, and 1 for when countdown start, 1 when
/// loaded into the instance. What to check. Tank stances, kardia, dance partner, food buff. Send via echo 1 line per character
/// that didnt meet ... A header message above the name list, with &lt;se.#&gt; selected by user."
/// (12/22) owner: "/echo &lt;message&gt;&lt;se.#&gt; can be played" - every line is a real /echo command run through the game's
/// chat box (so the sound plays). Echo lines are only shown on your own screen. Nothing is sent when everyone passes.
/// Only party members the game has loaded (nearby) are checked; a check is skipped below the level it is learned.
/// </summary>
public sealed unsafe class ReadyCheck : IDisposable
{
    // Status ids (the game's Status sheet)
    private const uint IronWill = 79;
    private const uint Defiance = 91;
    private const uint Grit = 743;
    private const uint RoyalGuard = 1833;
    private const uint Kardia = 2604;
    private const uint ClosedPosition = 1823;
    private const uint WellFed = 48;

    // Levels the checks are learned at
    private const int StanceLevel = 10;
    private const int KardiaLevel = 4;
    private const int ClosedPositionLevel = 60;

    private const uint SageJob = 40;
    private const uint DancerJob = 38;
    private const uint InvalidId = 0xE0000000;

    private readonly Plugin plugin;
    private readonly Configuration config;
    private bool lastReadyCheck;
    private bool lastCountdown;
    private bool instancePending;

    public ReadyCheck(Plugin plugin)
    {
        this.plugin = plugin;
        this.config = plugin.Configuration;
        Services.ClientState.TerritoryChanged += this.OnTerritoryChanged;
    }

    public void Dispose()
    {
        Services.ClientState.TerritoryChanged -= this.OnTerritoryChanged;
    }

    private void OnTerritoryChanged(uint territory) => this.instancePending = true;

    /// <summary>Called every frame on the framework thread (after the party is refreshed).</summary>
    public void Update()
    {
        try
        {
            // when a ready check starts: someone's answer is being waited for (none before)
            var readyCheck = ReadyCheckRunning();
            if (readyCheck && !this.lastReadyCheck && this.config.ReadyOnReadyCheck)
                this.Run();
            this.lastReadyCheck = readyCheck;

            // when a countdown starts
            var countdown = CountdownRunning();
            if (countdown && !this.lastCountdown && this.config.ReadyOnCountdown)
                this.Run();
            this.lastCountdown = countdown;

            // when loaded into an instance: after the zone change, once loaded, inside a duty, and every party member
            // who is in this same zone is loaded nearby. Not a duty = nothing to do until the next zone change.
            if (this.instancePending && Services.ObjectTable.LocalPlayer != null &&
                !Services.Condition[ConditionFlag.BetweenAreas] && !Services.Condition[ConditionFlag.BetweenAreas51])
            {
                var inDuty = Services.Condition[ConditionFlag.BoundByDuty]
                             || Services.Condition[ConditionFlag.BoundByDuty56]
                             || Services.Condition[ConditionFlag.BoundByDuty95];
                if (!inDuty)
                {
                    this.instancePending = false;
                }
                else if (PartyLoaded())
                {
                    this.instancePending = false;
                    if (this.config.ReadyOnInstanceLoad)
                        this.Run();
                }
            }
        }
        catch (Exception ex)
        {
            Services.Log.Error(ex, "Ready: check error.");
        }
    }

    private static bool ReadyCheckRunning()
    {
        var agent = AgentReadyCheck.Instance();
        if (agent == null)
            return false;
        foreach (var e in agent->ReadyCheckEntries)
        {
            if (e.Status == ReadyCheckStatus.AwaitingResponse)
                return true;
        }

        return false;
    }

    private static bool CountdownRunning()
    {
        var agent = AgentCountDownSettingDialog.Instance();
        return agent != null && agent->Active;
    }

    private static bool PartyLoaded()
    {
        var here = Services.ClientState.TerritoryType;
        foreach (var pm in Services.PartyList)
        {
            if (pm == null || pm.EntityId == 0 || pm.EntityId == InvalidId)
                continue;
            if (pm.Territory.RowId == here && pm.GameObject == null)
                return false;
        }

        return true;
    }

    /// <summary>Checks the loaded party members and echoes the header + one line per member who failed.</summary>
    public void Run()
    {
        var c = this.config;
        var failed = new List<(string Name, List<string> Fails)>();
        foreach (var m in this.plugin.Party.Snapshot())
        {
            if (Services.ObjectTable.SearchByEntityId(m.EntityId) is not IBattleChara bc)
                continue;   // not loaded (out of range)
            var statuses = new HashSet<uint>();
            foreach (var s in bc.StatusList)
            {
                if (s != null)
                    statuses.Add(s.StatusId);
            }

            var fails = Fails(m.Job, Cooldowns.LevelOf(m), statuses, c);
            if (fails.Count > 0)
                failed.Add((m.Name, fails));
        }

        foreach (var line in BuildLines(c.ReadyHeader, c.ReadySound, failed))
            Send(line);
    }

    // ------------------------------------------------------------------
    //  Pure helpers
    // ------------------------------------------------------------------

    /// <summary>What one member is missing, in this order: tank stance, Kardia, Dance Partner, food.</summary>
    public static List<string> Fails(uint job, int level, ICollection<uint> statuses, Configuration c)
    {
        var fails = new List<string>();
        if (c.ReadyTankStance && Jobs.RoleOf(job) == "TANK" && level >= StanceLevel &&
            !statuses.Contains(IronWill) && !statuses.Contains(Defiance) && !statuses.Contains(Grit) && !statuses.Contains(RoyalGuard))
            fails.Add("no tank stance");
        if (c.ReadyKardia && job == SageJob && level >= KardiaLevel && !statuses.Contains(Kardia))
            fails.Add("no Kardia");
        if (c.ReadyDancePartner && job == DancerJob && level >= ClosedPositionLevel && !statuses.Contains(ClosedPosition))
            fails.Add("no Dance Partner");
        if (c.ReadyFood && !statuses.Contains(WellFed))
            fails.Add("no food");
        return fails;
    }

    /// <summary>The /echo lines: the header (text + &lt;se.#&gt;, only if either is set) then one line per member.
    /// Nothing at all when nobody failed.</summary>
    public static List<string> BuildLines(string header, int sound, IEnumerable<(string Name, List<string> Fails)> failed)
    {
        var lines = new List<string>();
        foreach (var (name, fails) in failed)
            lines.Add(EchoLine(name + ": " + string.Join(", ", fails)));
        if (lines.Count == 0)
            return lines;

        var text = (header ?? string.Empty).Trim();
        if (text.Length > 0 || sound > 0)
            lines.Insert(0, EchoLine(text + (sound > 0 ? "<se." + sound + ">" : string.Empty)));
        return lines;
    }

    /// <summary>One line that always starts with "/echo " (line breaks and other control characters removed),
    /// so nothing but /echo can be run.</summary>
    public static string EchoLine(string text)
    {
        var sb = new StringBuilder("/echo ");
        foreach (var ch in text ?? string.Empty)
        {
            if (ch < ' ' || ch == '\u007F')
                continue;
            sb.Append(ch);
        }

        return sb.ToString();
    }

    /// <summary>Runs the line through the game's own chat box (like typing it), so &lt;se.#&gt; plays.</summary>
    private static void Send(string line)
    {
        var ui = UIModule.Instance();
        if (ui == null)
            return;
        var s = Utf8String.FromString(line);
        try
        {
            ui->ProcessChatBoxEntry(s);
        }
        finally
        {
            s->Dtor(true);
        }
    }
}
