using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using FFXIVClientStructs.FFXIV.Client.Enums;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace RaidingTools.Windows;

/// <summary>(12/06) What the overlay draws for one icon (same as the ACT version's DrawIcon).</summary>
public sealed class DrawIcon
{
    public Vector2 Pos;           // top-left, relative to the content start
    public float Size;
    public uint IconId;           // game icon id (0 = none: a box with letters)
    public string Label = string.Empty;
    public string Tip = string.Empty;
    public bool IsJob;
    public double Remaining;      // seconds until the next charge
    public double Fraction;       // 0..1 of the recast still to go (only when no charge is left)
    public int Available;
    public int MaxCharges;
}

/// <summary>
/// (12/06) The overlay: one row per party member, the job icon then that member's cooldown icons.
/// Ready = normal icon; used = grey + clockwise dark sweep + seconds; charges in the corner; hover = tooltip.
/// Locked = can't be moved (hover still works). Unlocked = a border, and "drag me" when there is no party.
/// </summary>
public sealed class OverlayWindow : Window
{
    private const uint Black = 0xE6000000;   // ImGui colors are 0xAABBGGRR

    private readonly Plugin plugin;
    private readonly Configuration config;
    private List<DrawIcon> icons = new();
    private Vector2 layoutSize;
    private int pushedVars;
    private int pushedColors;
    private bool resetRequested;
    private int slotInUse;        // (12/22) owner: level slot whose position is used (0 = not applied yet)
    private bool slotSwitched;    // (12/22) owner: this frame moved the overlay to a slot's position (not a drag)

    public OverlayWindow(Plugin plugin)
        : base("Party Cooldowns overlay###PartyCooldownsOverlay")
    {
        this.plugin = plugin;
        this.config = plugin.Configuration;
        // (12/22) owner: position per level slot; the first frame moves it to the slot of my level (PreDraw)
        var start = this.config.PositionFor(100);
        this.Position = new Vector2(start.X, start.Y);
        this.PositionCondition = ImGuiCond.FirstUseEver;

        // The overlay's own lock / transparency are the settings; Dalamud's window extras are not used on it.
        this.RespectCloseHotkey = false;
        this.DisableWindowSounds = true;
        this.AllowPinning = false;
        this.AllowClickthrough = false;
        this.AllowBackgroundBlur = false;
        this.ShowCloseButton = false;
    }

    /// <summary>(12/22) owner: the level slot in use (50 ... 110), shown as "(in use)" in the settings.</summary>
    public int SlotInUse => this.slotInUse != 0 ? this.slotInUse : this.CurrentSlot();

    /// <summary>(12/22) owner: the slot for my own (synced) level rounded up to the next 10 ("80 so all 71-80 will use 80
    /// position and so on"); the preview uses its picked level. Not logged in = the last slot (100 before any).</summary>
    public int CurrentSlot()
    {
        if (this.config.TestParty)
            return Configuration.SlotFor(this.config.PreviewLevel);
        var me = Services.ObjectTable.LocalPlayer;
        if (me != null && me.Level > 0)
            return Configuration.SlotFor(me.Level);
        return this.slotInUse != 0 ? this.slotInUse : 100;
    }

    /// <summary>(12/22) owner: move the overlay to the slot's saved position again (after its X / Y was edited).</summary>
    public void MoveToSlot() => this.slotInUse = 0;

    /// <summary>"Reset overlay position": moves the overlay to the top-left (as the ACT button did).
    /// (12/22) owner: resets only the level slot in use.</summary>
    public void ResetPosition()
    {
        var p = this.config.PositionFor(this.SlotInUse);
        p.X = 50;
        p.Y = 50;
        this.config.Save();
        this.Position = new Vector2(50, 50);
        this.PositionCondition = ImGuiCond.Always;
        this.resetRequested = true;
    }

    public override bool DrawConditions()
    {
        // (12/08) only inside duties / only during combat (both = only in combat inside a duty); the test party always shows.
        if (this.HiddenByDutyOrCombat())
            return false;

        this.icons = this.BuildLayout(out this.layoutSize);

        // locked and nothing to show: nothing on screen (the ACT overlay was 1 pixel then)
        return this.icons.Count > 0 || !this.config.Locked;
    }

    private bool HiddenByDutyOrCombat()
    {
        var c = this.config;
        if (c.TestParty)
            return false;
        // (12/27) owner 1.3.1: always, no checkbox: only while I am on a battle class, and never in ocean fishing
        var me = Services.ObjectTable.LocalPlayer;
        if (me == null || !Jobs.Known(me.ClassJob.RowId) || InOceanFishing())
            return true;
        var inDuty = Services.Condition[ConditionFlag.BoundByDuty]
                     || Services.Condition[ConditionFlag.BoundByDuty56]
                     || Services.Condition[ConditionFlag.BoundByDuty95];
        if (c.OnlyInDuty && !inDuty)
            return true;
        if (c.OnlyInCombat && !Services.Condition[ConditionFlag.InCombat])
            return true;
        return false;
    }

    /// <summary>(12/27) owner 1.3.1: the game's own mark of the area I am in (ocean fishing counts as a duty too).</summary>
    private static unsafe bool InOceanFishing()
    {
        var main = GameMain.Instance();
        return main != null && main->CurrentTerritoryIntendedUseId == TerritoryIntendedUse.OceanFishing;
    }

    public override void PreDraw()
    {
        // (12/22) owner: the slot changed (level, preview level) -> move to that slot's saved position
        var slot = this.CurrentSlot();
        if (slot != this.slotInUse)
        {
            this.slotInUse = slot;
            var p = this.config.PositionFor(slot);
            this.Position = new Vector2(p.X, p.Y);
            this.PositionCondition = ImGuiCond.Always;
            this.resetRequested = true;
            this.slotSwitched = true;
        }

        var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse |
                    ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoSavedSettings |
                    ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoDocking;
        if (this.config.Locked)
            flags |= ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize;
        this.Flags = flags;

        var bg = this.config.BgOpacity / 100f;
        if (!this.config.Locked)
            bg = Math.Max(bg, 60f / 255f);   // unlocked: always something to grab
        this.BgAlpha = bg;

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(4, 4));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 6f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, this.config.Locked ? 0f : 1f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, new Vector2(1, 1));
        this.pushedVars = 4;
        ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(10 / 255f, 10 / 255f, 14 / 255f, 1f));
        ImGui.PushStyleColor(ImGuiCol.Border, new Vector4(1f, 200 / 255f, 60 / 255f, 200 / 255f));
        this.pushedColors = 2;
    }

    public override void PostDraw()
    {
        ImGui.PopStyleColor(this.pushedColors);
        ImGui.PopStyleVar(this.pushedVars);
        this.pushedColors = 0;
        this.pushedVars = 0;
        if (this.resetRequested)
        {
            this.resetRequested = false;
            this.PositionCondition = ImGuiCond.FirstUseEver;
        }

        this.slotSwitched = false;   // (12/22) owner
    }

    public override void Draw()
    {
        var origin = ImGui.GetCursorScreenPos();
        if (this.icons.Count == 0)
        {
            ImGui.Text("Party Cooldowns (drag me)");
        }
        else
        {
            ImGui.Dummy(this.layoutSize);
            var dl = ImGui.GetWindowDrawList();
            foreach (var d in this.icons)
                this.DrawOne(dl, origin, d);

            if (ImGui.IsWindowHovered())
            {
                foreach (var d in this.icons)
                {
                    var min = origin + d.Pos;
                    if (ImGui.IsMouseHoveringRect(min, min + new Vector2(d.Size, d.Size)))
                    {
                        ImGui.SetTooltip(d.Tip);
                        break;
                    }
                }
            }
        }

        // remember where the overlay was moved to
        // (12/22) owner: saved to the level slot in use (not on the frame that moved it to a slot's position)
        if (!this.config.Locked && !ImGui.IsMouseDown(ImGuiMouseButton.Left) && !this.slotSwitched && this.slotInUse != 0)
        {
            var pos = ImGui.GetWindowPos();
            var x = (int)Math.Round(pos.X);
            var y = (int)Math.Round(pos.Y);
            var p = this.config.PositionFor(this.slotInUse);
            if (x != p.X || y != p.Y)
            {
                p.X = x;
                p.Y = y;
                this.config.Save();
            }
        }
    }

    // ------------------------------------------------------------------
    //  Which members, in which order (same as the ACT version)
    // ------------------------------------------------------------------
    public List<Member> BuildRowsMembers()
    {
        var c = this.config;
        var list = c.TestParty ? new List<Member>(this.plugin.TestParty.Members) : this.plugin.Party.Snapshot();
        if (c.OrderByRole)
        {
            list.Sort((a, b) =>
            {
                int ra = c.RoleOrder.IndexOf(Jobs.RoleOf(a.Job)), rb = c.RoleOrder.IndexOf(Jobs.RoleOf(b.Job));
                if (ra != rb)
                    return ra.CompareTo(rb);
                int ja = c.JobOrder.IndexOf(Jobs.AbbrOf(a.Job)), jb = c.JobOrder.IndexOf(Jobs.AbbrOf(b.Job));
                if (ja < 0)
                    ja = 99;
                if (jb < 0)
                    jb = 99;
                if (ja != jb)
                    return ja.CompareTo(jb);
                return a.PartySlot.CompareTo(b.PartySlot);
            });
        }

        var myId = this.plugin.Party.MyId;
        if (c.MeFirst && !c.TestParty && myId != 0)
        {
            var at = list.FindIndex(mm => mm.EntityId == myId);
            if (at > 0)
            {
                var me = list[at];
                list.RemoveAt(at);
                list.Insert(0, me);
            }
        }

        return list;
    }

    private List<DrawIcon> BuildLayout(out Vector2 size)
    {
        var c = this.config;
        var list = new List<DrawIcon>();
        float s = c.IconSize;
        float maxW = 0, y = 0;
        var now = DateTime.UtcNow;
        var skills = this.plugin.Skills.Skills;
        foreach (var m in this.BuildRowsMembers())
        {
            float x = 0;
            var lvl = Cooldowns.LevelOf(m);
            list.Add(new DrawIcon
            {
                Pos = new Vector2(x, y),
                Size = s,
                IsJob = true,
                IconId = Icons.JobIcon(m.Job),
                Label = Jobs.AbbrOf(m.Job),
                Tip = m.Name + "  (" + Jobs.AbbrOf(m.Job) + " lv " + lvl + ")",
            });
            x += s + (c.Spacing * 2) + 2;

            var doneGroups = new HashSet<string>();
            var job = Jobs.AbbrOf(m.Job);   // (12/22) owner 1.2.0: per-job skill choices
            // (12/22) owner 1.2.0: "Show these" order: section by section (top of the list = left), file order inside a section
            foreach (var (section, sk) in Ordered(c, skills))
            {
                if (sk == null)
                {
                    x = this.AddAstCards(list, m, lvl, x, y, s);   // (12/22) owner 1.2.0: the AST Draw section
                    continue;
                }

                if (!Cooldowns.SkillFor(m, sk))
                    continue;
                if (doneGroups.Contains(sk.Group))
                    continue;
                var vis = Cooldowns.VisibleSkill(skills, m, sk.Group);
                if (vis == null)
                    continue;   // not learned at this level
                if (c.SectionOf(job, vis) != section || !c.SkillShown(job, vis))
                    continue;   // (12/22) owner 1.2.0: in another section / unticked for this job (was: its category's box)
                doneGroups.Add(sk.Group);

                var d = new DrawIcon
                {
                    Pos = new Vector2(x, y),
                    Size = s,
                    IconId = vis.IconActionId != 0 ? this.plugin.Icons.ActionIcon(vis.IconActionId) : vis.Ids.Count > 0 ? this.plugin.Icons.ActionIcon(vis.Ids[0]) : 0,   // (12/22) owner 1.2.1: "icon N"
                    Label = vis.Name,
                    MaxCharges = Math.Max(1, vis.ChargesAt(lvl)),
                };
                var recast = vis.RecastAt(lvl);
                int used;
                double remaining;
                if (c.TestParty)
                    this.plugin.TestParty.State(m, vis, recast, d.MaxCharges, now, out used, out remaining);
                else
                    this.plugin.Cooldowns.GetState(m.EntityId, vis.Group, now, out used, out remaining);
                d.Available = Math.Max(0, d.MaxCharges - used);
                d.Remaining = used > 0 ? remaining : 0;
                d.Fraction = (d.Available == 0 && recast > 0) ? Math.Clamp(remaining / recast, 0, 1) : 0;
                var first = m.Name.IndexOf(' ') > 0 ? m.Name[..m.Name.IndexOf(' ')] : m.Name;
                d.Tip = vis.Name + " - " + first + "\n" +
                        (used == 0 ? "Ready" : (d.Available > 0 ? d.Available + " of " + d.MaxCharges + " ready, next in " + Secs(remaining)
                                                                : "Ready in " + Secs(remaining))) +
                        "   (recast " + recast + " s" + (d.MaxCharges > 1 ? ", " + d.MaxCharges + " charges" : string.Empty) + ")";

                // (12/17) owner: icon swaps (Consolation / Divine Caress / Sun Sign) while they can be used; the base
                // skill's recast keeps running and shows again when the swap ends. Not on the test party.
                if (!c.TestParty)
                    this.plugin.Swaps.ApplyTo(d, m, vis, now, first, used == 0 ? "ready" : "ready in " + Secs(remaining));
                list.Add(d);
                x += s + c.Spacing;
            }

            maxW = Math.Max(maxW, x - c.Spacing);
            y += s + c.RowSpacing;
        }

        size = list.Count == 0 ? Vector2.Zero : new Vector2(Math.Max(maxW, s), y - c.RowSpacing);
        return list;
    }

    /// <summary>(12/22) owner 1.2.0: the ticked sections in the saved order, each with its skills in file order;
    /// the AST Draw section is one entry with no skill (its cards are added by <see cref="AddAstCards"/>).</summary>
    private static IEnumerable<(string Section, Skill? Skill)> Ordered(Configuration c, List<Skill> skills)
    {
        foreach (var section in c.SectionOrder)
        {
            if (!c.CategoryOn(section))
                continue;
            if (section == "astdraw")
            {
                yield return (section, null);
                continue;
            }

            foreach (var sk in skills)
                yield return (section, sk);
        }
    }

    /// <summary>(12/22) owner 1.2.0: "AST Draw": an AST's cards from their last Astral / Umbral Draw, no cooldown, a played
    /// card grey. Nothing before their first Draw. The test party shows an Astral Draw with the Arrow played.</summary>
    private float AddAstCards(List<DrawIcon> list, Member m, int lvl, float x, float y, float s)
    {
        var c = this.config;
        if (Jobs.AbbrOf(m.Job) != "AST" || lvl < AstDraw.DrawLevel)
            return x;
        var first = m.Name.IndexOf(' ') > 0 ? m.Name[..m.Name.IndexOf(' ')] : m.Name;

        // (12/22) owner 1.2.2: the Draw icon first - the NEXT Draw like the game's button ("A"), grey with the 55 s sweep.
        // Before any Draw is seen: Astral Draw, ready.
        bool lastUmbral;
        double drawLeft;
        bool drawSeen;
        if (c.TestParty)
        {
            drawSeen = true;
            lastUmbral = false;
            drawLeft = 30;   // test party: Umbral Draw next, 30 s left
        }
        else
        {
            drawSeen = this.plugin.AstDraw.TryGetDraw(m.EntityId, out lastUmbral, out var drawnAt);
            drawLeft = drawSeen ? AstDraw.DrawRecast - (DateTime.UtcNow - drawnAt).TotalSeconds : 0;
        }

        if (drawLeft < 0)
            drawLeft = 0;
        var nextId = drawSeen && !lastUmbral ? AstDraw.UmbralDrawId : AstDraw.AstralDrawId;
        var nextName = this.plugin.Icons.ActionName(nextId);
        list.Add(new DrawIcon
        {
            Pos = new Vector2(x, y),
            Size = s,
            IconId = this.plugin.Icons.ActionIcon(nextId),
            Label = nextName,
            MaxCharges = 1,
            Available = drawLeft > 0 ? 0 : 1,
            Remaining = drawLeft,
            Fraction = drawLeft > 0 ? Math.Clamp(drawLeft / AstDraw.DrawRecast, 0, 1) : 0,
            Tip = nextName + " - " + first + "\n" + (drawLeft > 0 ? "Ready in " + Secs(drawLeft) : "Ready") +
                  "   (recast " + AstDraw.DrawRecast + " s, shared by Astral Draw and Umbral Draw)",
        });
        x += s + c.Spacing;

        bool umbral;
        bool[] played;
        if (c.TestParty)
        {
            umbral = false;
            played = new[] { false, true, false, false };
        }
        else if (!this.plugin.AstDraw.TryGetHand(m.EntityId, out umbral, out played))
        {
            return x;
        }

        var count = lvl >= AstDraw.CrownLevel ? 4 : 3;
        for (var i = 0; i < count; i++)
        {
            var id = AstDraw.CardId(umbral, i);
            var name = this.plugin.Icons.ActionName(id);
            list.Add(new DrawIcon
            {
                Pos = new Vector2(x, y),
                Size = s,
                IconId = this.plugin.Icons.ActionIcon(id),
                Label = name,
                MaxCharges = 1,
                Available = played[i] ? 0 : 1,   // played = grey, no sweep, no seconds
                Tip = name + " - " + first + "\n" + (played[i] ? "Played" : "In hand") +
                      "   (" + (umbral ? "Umbral Draw" : "Astral Draw") + ")",
            });
            x += s + c.Spacing;
        }

        return x;
    }

    private static string Secs(double s)
    {
        var t = (int)Math.Ceiling(s);
        if (t >= 60)
            return (t / 60) + ":" + (t % 60).ToString("00");
        return t + " s";
    }

    // ------------------------------------------------------------------
    //  Drawing one icon
    // ------------------------------------------------------------------
    private void DrawOne(ImDrawListPtr dl, Vector2 origin, DrawIcon d)
    {
        var alpha = this.config.IconOpacity / 100f;
        var cooling = !d.IsJob && d.Available == 0;
        var min = origin + d.Pos;
        var max = min + new Vector2(d.Size, d.Size);

        var normal = Icons.Normal(d.IconId);
        if (normal != null)
        {
            if (cooling)
            {
                var grey = this.plugin.Icons.Grey(d.IconId);
                if (grey != null)
                    dl.AddImage(grey.Handle, min, max, Vector2.Zero, Vector2.One, Color(1f, 1f, 1f, alpha));
                else
                    dl.AddImage(normal.Handle, min, max, Vector2.Zero, Vector2.One, Color(0.5f, 0.5f, 0.5f, alpha));
            }
            else
            {
                dl.AddImage(normal.Handle, min, max, Vector2.Zero, Vector2.One, Color(1f, 1f, 1f, alpha));
            }
        }
        else
        {
            // no picture: a box with the name's letters (as the ACT version)
            var box = d.IsJob ? Color(60 / 255f, 70 / 255f, 110 / 255f, alpha)
                      : cooling ? Color(60 / 255f, 60 / 255f, 60 / 255f, alpha)
                      : Color(70 / 255f, 110 / 255f, 70 / 255f, alpha);
            dl.AddRectFilled(min, max, box);
            var txt = Short(d.Label);
            var fs = Math.Max(6f, d.Size * 0.26f);
            var ts = TextSize(txt, fs);
            dl.AddText(ImGui.GetFont(), fs, min + ((new Vector2(d.Size, d.Size) - ts) / 2), Color(1f, 1f, 1f, alpha), txt);
        }

        if (d.IsJob)
            return;

        // cooldown sweep: the dark part shrinks clockwise from 12 o'clock
        if (cooling && d.Fraction > 0)
        {
            dl.PushClipRect(min, max, true);
            var center = (min + max) / 2;
            var radius = d.Size * 0.75f;
            var a1 = (float)(-Math.PI / 2 + (2 * Math.PI));
            var a0 = (float)(a1 - (2 * Math.PI * d.Fraction));
            var segments = Math.Max(2, (int)(64 * d.Fraction));
            var dark = Color(0, 0, 0, (150 / 255f) * alpha);
            var prev = center + (radius * new Vector2(MathF.Cos(a0), MathF.Sin(a0)));
            for (var i = 1; i <= segments; i++)
            {
                var a = a0 + ((a1 - a0) * i / segments);
                var p = center + (radius * new Vector2(MathF.Cos(a), MathF.Sin(a)));
                dl.AddTriangleFilled(center, prev, p, dark);
                prev = p;
            }

            dl.PopClipRect();
        }

        // seconds left
        if (d.Remaining > 0 && (cooling || d.MaxCharges > 1))
        {
            var secs = ((int)Math.Ceiling(d.Remaining)).ToString();
            var fs = cooling ? d.Size * 0.42f : d.Size * 0.28f;
            var areaMin = min;
            var areaSize = cooling ? new Vector2(d.Size, d.Size) : new Vector2(d.Size, d.Size * 0.5f);
            var ts = TextSize(secs, fs);
            OutlinedText(dl, secs, fs, areaMin + ((areaSize - ts) / 2), 0xFFFFFFFF);
        }

        // charges left (bottom right)
        if (d.MaxCharges > 1)
        {
            var txt = d.Available.ToString();
            var fs = d.Size * 0.30f;
            var ts = TextSize(txt, fs);
            var col = d.Available > 0 ? Color(1f, 230 / 255f, 120 / 255f, 1f) : Color(200 / 255f, 200 / 255f, 200 / 255f, 1f);
            OutlinedText(dl, txt, fs, max - ts - new Vector2(1, 0), col);
        }
    }

    private static uint Color(float r, float g, float b, float a) => ImGui.ColorConvertFloat4ToU32(new Vector4(r, g, b, a));

    private static Vector2 TextSize(string text, float fontSize)
    {
        var baseSize = ImGui.GetFontSize();
        var size = ImGui.CalcTextSize(text);
        return baseSize > 0 ? size * (fontSize / baseSize) : size;
    }

    private static void OutlinedText(ImDrawListPtr dl, string text, float fontSize, Vector2 pos, uint fill)
    {
        if (fontSize < 5)
            fontSize = 5;
        var font = ImGui.GetFont();
        var o = Math.Max(1f, fontSize / 12f);
        for (var dx = -1; dx <= 1; dx++)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                if (dx != 0 || dy != 0)
                    dl.AddText(font, fontSize, pos + new Vector2(dx * o, dy * o), Black, text);
            }
        }

        dl.AddText(font, fontSize, pos, fill, text);
    }

    private static string Short(string name)
    {
        if (string.IsNullOrEmpty(name))
            return "?";
        var w = name.Split(new[] { ' ', '\'' }, StringSplitOptions.RemoveEmptyEntries);
        if (w.Length >= 2)
            return (w[0][..1] + w[1][..1]).ToUpperInvariant();
        return name.Length <= 3 ? name : name[..3];
    }
}
