using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Interface.Windowing;

namespace RaidingTools.Windows;

/// <summary>
/// (12/22) owner 1.2.0: "raid tools new page "mudra helper". combinations depends on level. window looks like the party CD but
/// instead show mudra combinations. changes skills icons that change by kassatsu."
/// (12/26) owner 1.3.0: "Change mudra helper and make it interactive. I dont want this static helper." - the static list is gone.
/// Only for my own character, only while I am NIN. From top to bottom: the counter ("the counter keeps the box with "-" on it
/// replaced by number/countdown"), the layout boxes (if wanted), then the Ninjutsu that can be made right now with the mudras
/// still to press (Mudras.cs). "The bottom area is the one expands and shrink not the top."
/// Same look as the Party Cooldowns overlay (its own saved values, one saved position).
/// </summary>
public sealed class MudraWindow : Window
{
    private const uint NinJob = 30;

    // the game's own statuses: their Param holds the pressed mudras (Mudra and Ten Chi Jin), their time is the counter
    private const uint MudraStatus = 496;
    private const uint KassatsuStatus = 497;
    private const uint TenChiJinStatus = 1186;

    private const float SectionGap = 4;   // extra gap between counter, layout and list

    private sealed class Box
    {
        public Vector2 Pos;
        public uint IconId;                  // 0 = the empty box of the crosshotbar
        public string Tip = string.Empty;
        public string Key = string.Empty;    // the keybind text (hotbar)
        public bool Ready;                   // lit up: nothing left to press
    }

    private readonly Plugin plugin;
    private readonly Configuration config;
    private readonly List<Box> boxes = new();
    private Vector2 layoutSize;
    private string counter = "-";
    private long testStart;   // when "Show test" was ticked (0 = off)
    private int pushedVars;
    private int pushedColors;
    private bool resetRequested;
    private bool positioned;

    public MudraWindow(Plugin plugin)
        : base("Mudra Helper overlay###RaidingToolsMudraOverlay")
    {
        this.plugin = plugin;
        this.config = plugin.Configuration;
        this.Position = new Vector2(this.config.MudraPosX, this.config.MudraPosY);
        this.PositionCondition = ImGuiCond.FirstUseEver;

        // same as the Party Cooldowns overlay: its own lock / transparency, no Dalamud window extras
        this.RespectCloseHotkey = false;
        this.DisableWindowSounds = true;
        this.AllowPinning = false;
        this.AllowClickthrough = false;
        this.AllowBackgroundBlur = false;
        this.ShowCloseButton = false;
    }

    /// <summary>"Reset position": moves the Mudra Helper to the top-left (as the Party Cooldowns button).</summary>
    public void ResetPosition()
    {
        this.config.MudraPosX = 50;
        this.config.MudraPosY = 50;
        this.config.Save();
        this.Position = new Vector2(50, 50);
        this.PositionCondition = ImGuiCond.Always;
        this.resetRequested = true;
    }

    public override bool DrawConditions()
    {
        var c = this.config;
        int level;
        MudraState state;
        if (c.MudraPreview)
        {
            level = c.MudraPreviewLevel;   // the test always shows (as the test party)
            if (this.testStart == 0)
                this.testStart = Environment.TickCount64;
            state = Mudras.Test((Environment.TickCount64 - this.testStart) / 1000.0, level);
        }
        else
        {
            this.testStart = 0;
            var inDuty = Services.Condition[ConditionFlag.BoundByDuty]
                         || Services.Condition[ConditionFlag.BoundByDuty56]
                         || Services.Condition[ConditionFlag.BoundByDuty95];
            if (c.MudraOnlyInDuty && !inDuty)
                return false;
            if (c.MudraOnlyInCombat && !Services.Condition[ConditionFlag.InCombat])
                return false;

            var me = Services.ObjectTable.LocalPlayer;
            if (me == null || me.ClassJob.RowId != NinJob)
                return false;   // only while I am NIN
            level = me.Level;

            // (12/26) owner 1.3.0: the game's own time; it is below 0 for a moment when a status is new, so without its sign
            double mudraTime = -1, kassatsuTime = -1, tenChiJinTime = -1;
            int mudraParam = 0, tenChiJinParam = 0;
            foreach (var st in me.StatusList)
            {
                if (st == null)
                    continue;
                if (st.StatusId == MudraStatus)
                {
                    mudraTime = Math.Abs(st.RemainingTime);
                    mudraParam = st.Param;
                }
                else if (st.StatusId == KassatsuStatus)
                {
                    kassatsuTime = Math.Abs(st.RemainingTime);
                }
                else if (st.StatusId == TenChiJinStatus)
                {
                    tenChiJinTime = Math.Abs(st.RemainingTime);
                    tenChiJinParam = st.Param;
                }
            }

            state = Mudras.FromStatuses(mudraTime, mudraParam, kassatsuTime, tenChiJinTime, tenChiJinParam);
        }

        this.BuildLayout(state, level);
        return true;   // the counter (and the layout) stay all the time while NIN
    }

    private void BuildLayout(MudraState state, int level)
    {
        var c = this.config;
        float s = c.MudraIconSize;
        float step = s + c.MudraSpacing;
        float nameGap = (c.MudraSpacing * 2) + 2;   // the same gap as after the job icon in Party Cooldowns
        this.boxes.Clear();

        // always as wide as the longest line (a Ninjutsu and 3 mudras), so the counter and the layout never move
        float width = s + nameGap + (3 * step);
        this.counter = state.Phase == MudraPhase.None ? "-" : ((int)Math.Ceiling(state.Remaining)).ToString();
        float y = s;   // the counter box

        if (c.MudraShowLayout)
        {
            y += c.MudraRowSpacing + SectionGap;
            float left = (width - s - (2 * step)) / 2;
            if (c.MudraCrosshotbar)
            {
                for (var i = 0; i < c.MudraCrossBoxes.Count; i++)
                    this.AddLayoutBox(new Vector2(left, y) + (CrossPlace(i) * step), c.MudraCrossBoxes[i], string.Empty);
                y += s + (2 * step);
            }
            else
            {
                for (var i = 0; i < c.MudraHotbarBoxes.Count; i++)
                    this.AddLayoutBox(new Vector2(left + (i * step), y), c.MudraHotbarBoxes[i], c.MudraHotbarKeys[i]);
                y += s;
            }
        }

        // the list: everything below here grows and shrinks
        var first = true;
        foreach (var row in Mudras.Available(state, level))
        {
            y += c.MudraRowSpacing + (first ? SectionGap : 0);
            first = false;
            var names = new List<string>();
            foreach (var mu in row.Still)
                names.Add(this.plugin.Icons.ActionName(Mudras.ActionOf(mu)));
            this.boxes.Add(new Box
            {
                Pos = new Vector2(0, y),
                IconId = this.plugin.Icons.ActionIcon(row.Id),
                Tip = this.plugin.Icons.ActionName(row.Id) + "\n" + (row.Still.Length == 0 ? "Ready" : string.Join(" > ", names)),
                Ready = row.Still.Length == 0,
            });
            for (var i = 0; i < row.Still.Length; i++)
            {
                this.boxes.Add(new Box
                {
                    Pos = new Vector2(s + nameGap + (i * step), y),
                    IconId = this.plugin.Icons.ActionIcon(Mudras.ActionOf(row.Still[i])),
                    Tip = names[i],
                });
            }

            y += s;
        }

        this.layoutSize = new Vector2(width, y);
    }

    private void AddLayoutBox(Vector2 pos, int mudra, string key)
    {
        var id = Mudras.ActionOf(mudra);
        this.boxes.Add(new Box
        {
            Pos = pos,
            IconId = id == 0 ? 0 : this.plugin.Icons.ActionIcon(id),
            Tip = id == 0 ? string.Empty : this.plugin.Icons.ActionName(id) + (key.Length == 0 ? string.Empty : "\n" + key),
            Key = key,
        });
    }

    /// <summary>(12/26) owner 1.3.0: "4 boxes on shape of +": the place of box 0 = left, 1 = top, 2 = right, 3 = bottom, in box steps.</summary>
    public static Vector2 CrossPlace(int box) => box switch
    {
        0 => new Vector2(0, 1),
        1 => new Vector2(1, 0),
        2 => new Vector2(2, 1),
        _ => new Vector2(1, 2),
    };

    public override void PreDraw()
    {
        if (!this.positioned)
        {
            this.positioned = true;
            this.Position = new Vector2(this.config.MudraPosX, this.config.MudraPosY);
            this.PositionCondition = ImGuiCond.Always;
            this.resetRequested = true;
        }

        var flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse |
                    ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoSavedSettings |
                    ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoDocking;
        if (this.config.MudraLocked)
            flags |= ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoResize;
        this.Flags = flags;

        var bg = this.config.MudraBgOpacity / 100f;
        if (!this.config.MudraLocked)
            bg = Math.Max(bg, 60f / 255f);   // unlocked: always something to grab
        this.BgAlpha = bg;

        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(4, 4));
        ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 6f);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, this.config.MudraLocked ? 0f : 1f);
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
    }

    public override void Draw()
    {
        var origin = ImGui.GetCursorScreenPos();
        ImGui.Dummy(this.layoutSize);
        var dl = ImGui.GetWindowDrawList();
        float s = this.config.MudraIconSize;
        var alpha = this.config.MudraIconOpacity / 100f;
        var tint = Color(1f, 1f, 1f, alpha);

        // the counter: "-" or the seconds left
        var counterSize = new Vector2(this.layoutSize.X, s);
        EmptyBox(dl, origin, origin + counterSize, alpha);
        var fs = s * 0.6f;
        OutlinedText(dl, this.counter, fs, origin + ((counterSize - TextSize(this.counter, fs)) / 2));

        foreach (var d in this.boxes)
        {
            var min = origin + d.Pos;
            var max = min + new Vector2(s, s);
            var tex = Icons.Normal(d.IconId);
            if (tex != null)
                dl.AddImage(tex.Handle, min, max, Vector2.Zero, Vector2.One, tint);
            else
                EmptyBox(dl, min, max, alpha);

            if (d.Ready)
                dl.AddRect(min, max, Color(1f, 220 / 255f, 80 / 255f, 1f), 3f, ImDrawFlags.None, Math.Max(2f, s / 12f));

            if (d.Key.Length > 0)
            {
                // the keybind, small in the top left corner; a long text gets smaller so it stays inside the box
                var ks = s * 0.34f;
                var w = TextSize(d.Key, ks).X;
                if (w > s - 4)
                    ks *= (s - 4) / w;
                OutlinedText(dl, d.Key, ks, min + new Vector2(2, 1));
            }
        }

        if (ImGui.IsWindowHovered())
        {
            foreach (var d in this.boxes)
            {
                var min = origin + d.Pos;
                if (d.Tip.Length > 0 && ImGui.IsMouseHoveringRect(min, min + new Vector2(s, s)))
                {
                    ImGui.SetTooltip(d.Tip);
                    break;
                }
            }
        }

        // remember where it was moved to (as the Party Cooldowns overlay)
        if (!this.config.MudraLocked && !ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            var pos = ImGui.GetWindowPos();
            var x = (int)Math.Round(pos.X);
            var y = (int)Math.Round(pos.Y);
            if (x != this.config.MudraPosX || y != this.config.MudraPosY)
            {
                this.config.MudraPosX = x;
                this.config.MudraPosY = y;
                this.config.Save();
            }
        }
    }

    private static uint Color(float r, float g, float b, float a) => ImGui.ColorConvertFloat4ToU32(new Vector4(r, g, b, a));

    private static void EmptyBox(ImDrawListPtr dl, Vector2 min, Vector2 max, float alpha)
    {
        dl.AddRectFilled(min, max, Color(25 / 255f, 25 / 255f, 32 / 255f, 0.8f * alpha), 3f);
        dl.AddRect(min, max, Color(110 / 255f, 110 / 255f, 125 / 255f, alpha), 3f, ImDrawFlags.None, 1f);
    }

    private static Vector2 TextSize(string text, float fontSize)
    {
        var baseSize = ImGui.GetFontSize();
        var size = ImGui.CalcTextSize(text);
        return baseSize > 0 ? size * (fontSize / baseSize) : size;
    }

    private static void OutlinedText(ImDrawListPtr dl, string text, float fontSize, Vector2 pos)
    {
        var font = ImGui.GetFont();
        var o = Math.Max(1f, fontSize / 12f);
        for (var dx = -1; dx <= 1; dx++)
        {
            for (var dy = -1; dy <= 1; dy++)
            {
                if (dx != 0 || dy != 0)
                    dl.AddText(font, fontSize, pos + new Vector2(dx * o, dy * o), 0xFF000000, text);
            }
        }

        dl.AddText(font, fontSize, pos, 0xFFFFFFFF, text);
    }
}
