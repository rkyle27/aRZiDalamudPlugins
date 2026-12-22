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
/// Only for my own character, only while I am NIN. One row per Ninjutsu learned at my (synced) level: the Ninjutsu's icon,
/// then its mudras in order. While Kassatsu is on me (lv76+): Katon shows Goka Mekkyaku and Hyoton shows Hyosho Ranryu.
/// Ten Chi Jin is not included. Same look as the Party Cooldowns overlay (its own saved values, one saved position).
/// </summary>
public sealed class MudraWindow : Window
{
    private const uint NinJob = 30;
    private const uint KassatsuStatus = 497;
    private const int KassatsuIconLevel = 76;   // trait Enhanced Kassatsu: Goka Mekkyaku / Hyosho Ranryu
    private const uint Ten = 2259;
    private const uint Chi = 2261;
    private const uint Jin = 2263;

    private sealed class Row
    {
        public uint Id;            // the Ninjutsu
        public int Level;          // level it is learned
        public uint[] Mudras = Array.Empty<uint>();
        public uint KassatsuId;    // shown instead while Kassatsu is on (0 = none)
    }

    // owner's plan: one combination per Ninjutsu
    private static readonly Row[] Rows =
    {
        new() { Id = 2265, Level = 30, Mudras = new[] { Ten } },                                 // Fuma Shuriken = Ten
        new() { Id = 2266, Level = 35, Mudras = new[] { Chi, Ten }, KassatsuId = 16491 },        // Katon = Chi > Ten (Goka Mekkyaku)
        new() { Id = 2267, Level = 35, Mudras = new[] { Ten, Chi } },                            // Raiton = Ten > Chi
        new() { Id = 2268, Level = 45, Mudras = new[] { Ten, Jin }, KassatsuId = 16492 },        // Hyoton = Ten > Jin (Hyosho Ranryu)
        new() { Id = 2269, Level = 45, Mudras = new[] { Jin, Chi, Ten } },                       // Huton = Jin > Chi > Ten
        new() { Id = 2270, Level = 45, Mudras = new[] { Ten, Jin, Chi } },                       // Doton = Ten > Jin > Chi
        new() { Id = 2271, Level = 45, Mudras = new[] { Ten, Chi, Jin } },                       // Suiton = Ten > Chi > Jin
    };

    private readonly Plugin plugin;
    private readonly Configuration config;
    private readonly List<(Vector2 Pos, uint IconId, string Tip)> icons = new();
    private Vector2 layoutSize;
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
        var kassatsu = false;
        if (c.MudraPreview)
        {
            level = c.MudraPreviewLevel;   // the preview always shows (as the test party)
        }
        else
        {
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
            foreach (var st in me.StatusList)
            {
                if (st != null && st.StatusId == KassatsuStatus)
                {
                    kassatsu = true;
                    break;
                }
            }
        }

        this.BuildLayout(level, kassatsu);
        return this.icons.Count > 0;
    }

    private void BuildLayout(int level, bool kassatsu)
    {
        var c = this.config;
        float s = c.MudraIconSize;
        float maxW = 0, y = 0;
        this.icons.Clear();
        foreach (var r in Rows)
        {
            if (level < r.Level)
                continue;   // not learned at this level
            float x = 0;
            var id = kassatsu && r.KassatsuId != 0 && level >= KassatsuIconLevel ? r.KassatsuId : r.Id;
            var names = new List<string>();
            foreach (var mu in r.Mudras)
                names.Add(this.plugin.Icons.ActionName(mu));
            var combo = string.Join(" > ", names);
            this.icons.Add((new Vector2(x, y), this.plugin.Icons.ActionIcon(id), this.plugin.Icons.ActionName(id) + "\n" + combo));
            x += s + (c.MudraSpacing * 2) + 2;   // the same gap as after the job icon in Party Cooldowns
            foreach (var mu in r.Mudras)
            {
                this.icons.Add((new Vector2(x, y), this.plugin.Icons.ActionIcon(mu), this.plugin.Icons.ActionName(mu)));
                x += s + c.MudraSpacing;
            }

            maxW = Math.Max(maxW, x - c.MudraSpacing);
            y += s + c.MudraRowSpacing;
        }

        this.layoutSize = this.icons.Count == 0 ? Vector2.Zero : new Vector2(Math.Max(maxW, s), y - c.MudraRowSpacing);
    }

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
        var tint = ImGui.ColorConvertFloat4ToU32(new Vector4(1f, 1f, 1f, alpha));
        foreach (var d in this.icons)
        {
            var min = origin + d.Pos;
            var max = min + new Vector2(s, s);
            var tex = Icons.Normal(d.IconId);
            if (tex != null)
                dl.AddImage(tex.Handle, min, max, Vector2.Zero, Vector2.One, tint);
            else
                dl.AddRectFilled(min, max, ImGui.ColorConvertFloat4ToU32(new Vector4(70 / 255f, 110 / 255f, 70 / 255f, alpha)));
        }

        if (ImGui.IsWindowHovered())
        {
            foreach (var d in this.icons)
            {
                var min = origin + d.Pos;
                if (ImGui.IsMouseHoveringRect(min, min + new Vector2(s, s)))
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
}
