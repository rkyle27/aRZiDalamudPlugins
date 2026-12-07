using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace PartyCooldowns.Windows;

/// <summary>
/// (12/06) The settings window (/partycd). Same settings as the ACT version's tab, minus the icon download buttons
/// (icons come from the game) and minus "Only show while FFXIV is the active window" (drawn inside the game).
/// Every change is saved right away.
/// </summary>
public sealed class ConfigWindow : Window
{
    private static readonly string[] CategoryText =
    {
        "Tank mitigation", "Party mitigation", "Healer cooldowns", "Party buffs", "Personal shields / mits", "Utility (Arm's Length, Surecast, Swiftcast)",
    };

    private readonly Plugin plugin;
    private readonly Configuration config;
    private int selectedRole;
    private int selectedJob = -1;
    private int listening;   // 0 = none, 1 = show / hide box, 2 = lock / unlock box

    public ConfigWindow(Plugin plugin)
        : base("Party Cooldowns###PartyCooldownsSettings")
    {
        this.plugin = plugin;
        this.config = plugin.Configuration;
        this.SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(480, 400),
            MaximumSize = new Vector2(1400, 1600),
        };
        this.Size = new Vector2(620, 720);
        this.SizeCondition = ImGuiCond.FirstUseEver;
    }

    /// <summary>True while a shortcut box waits for keys (the shortcuts themselves are paused then).</summary>
    public bool Listening => this.listening != 0 && this.IsOpen;

    public override void OnClose()
    {
        this.listening = 0;
        this.RespectCloseHotkey = true;
    }

    public override void Draw()
    {
        var c = this.config;
        ImGui.TextWrapped("Party Cooldowns - icons with cooldown sweep for every party member");
        ImGui.TextDisabled("Party members shown: " + this.plugin.Overlay.BuildRowsMembers().Count +
                           (this.plugin.Cooldowns.Active ? string.Empty : "   |   skill use detection is off (the game may have changed)"));
        ImGui.TextDisabled("Skill list: " + this.plugin.Skills.FilePath);
        ImGui.TextDisabled("   (" + this.plugin.Skills.Message + ")");
        ImGui.Separator();

        // ---- overlay ----
        this.Check("Show overlay", c.ShowOverlay, v => c.ShowOverlay = v);
        ImGui.SameLine(160);
        this.Check("Lock overlay (can't be moved; hover still works)", c.Locked, v => c.Locked = v);
        this.Check("Show a test party (to set up the look)", c.TestParty, v =>
        {
            c.TestParty = v;
            if (v)
                this.plugin.TestParty.Make();
        });

        // (12/08) same two boxes as the ACT version 1.0.1
        this.Check("Only show inside duties", c.OnlyInDuty, v => c.OnlyInDuty = v);
        ImGui.SameLine(230);
        this.Check("Only show during combat", c.OnlyInCombat, v => c.OnlyInCombat = v);

        if (ImGui.Button("Reset overlay position"))
            this.plugin.Overlay.ResetPosition();
        ImGui.SameLine();
        if (ImGui.Button("Open skill list"))
            this.plugin.Skills.OpenInEditor();
        ImGui.Separator();

        // ---- look ----
        this.Slider("Background transparency", c.BgOpacity, 0, 100, v => c.BgOpacity = v);
        this.Slider("Icon transparency", c.IconOpacity, 10, 100, v => c.IconOpacity = v);
        ImGui.TextDisabled("(left = see-through, right = solid)");
        this.Number("Icon size", c.IconSize, 16, 96, v => c.IconSize = v);
        this.Number("Icon spacing", c.Spacing, 0, 40, v => c.Spacing = v);
        this.Number("Row spacing", c.RowSpacing, 0, 40, v => c.RowSpacing = v);
        ImGui.Separator();

        // ---- groups ----
        ImGui.Text("Show these:");
        for (var i = 0; i < SkillList.Categories.Length; i++)
        {
            var cat = SkillList.Categories[i];
            if (i % 3 != 0)
                ImGui.SameLine(10 + ((i % 3) * 200));
            this.Check(CategoryText[i] + "##cat" + cat, c.CategoryOn(cat), v => c.SetCategory(cat, v));
        }

        ImGui.Separator();

        // ---- order ----
        ImGui.Text("Order of party members:");
        if (ImGui.RadioButton("Same as the party list", !c.OrderByRole))
        {
            c.OrderByRole = false;
            c.Save();
        }

        ImGui.SameLine();
        if (ImGui.RadioButton("By role, then job (set below)", c.OrderByRole))
        {
            c.OrderByRole = true;
            c.Save();
        }

        this.Check("Always put me at the top", c.MeFirst, v => c.MeFirst = v);
        this.DrawOrderLists();
        ImGui.Separator();

        // ---- shortcuts ----
        ImGui.Text("Keyboard shortcuts (click the box, press the keys; Delete clears):");
        this.ShortcutBox("Show / hide overlay", 1, c.ShortcutShow);
        this.ShortcutBox("Lock / unlock overlay", 2, c.ShortcutLock);
        ImGui.TextDisabled("Shortcuts work while the game window is the active window.");
        ImGui.Separator();

        ImGui.TextWrapped("Hover an icon to see its name and time left. Unlocked: drag the overlay with the left mouse button.");
    }

    // ------------------------------------------------------------------
    //  Role order / job order inside the selected role (Up / Down), as the ACT version
    // ------------------------------------------------------------------
    private void DrawOrderLists()
    {
        var c = this.config;
        var listSize = new Vector2(120, 110);
        this.selectedRole = Math.Clamp(this.selectedRole, 0, c.RoleOrder.Count - 1);

        ImGui.BeginGroup();
        ImGui.Text("Role order:");
        if (ImGui.BeginListBox("##roles", listSize))
        {
            for (var i = 0; i < c.RoleOrder.Count; i++)
            {
                if (ImGui.Selectable(c.RoleOrder[i] + "##role" + i, i == this.selectedRole))
                {
                    this.selectedRole = i;
                    this.selectedJob = -1;
                }
            }

            ImGui.EndListBox();
        }

        ImGui.EndGroup();
        ImGui.SameLine();
        ImGui.BeginGroup();
        ImGui.Dummy(new Vector2(1, ImGui.GetTextLineHeightWithSpacing()));
        if (ImGui.Button("Up##role", new Vector2(60, 0)))
            this.MoveRole(-1);
        if (ImGui.Button("Down##role", new Vector2(60, 0)))
            this.MoveRole(1);
        ImGui.EndGroup();

        ImGui.SameLine(0, 30);

        var role = c.RoleOrder[this.selectedRole];
        var jobs = new List<string>();
        foreach (var j in c.JobOrder)
        {
            if (Jobs.RoleOfAbbr(j) == role)
                jobs.Add(j);
        }

        ImGui.BeginGroup();
        ImGui.Text("Job order inside the selected role:");
        if (ImGui.BeginListBox("##jobs", listSize))
        {
            for (var i = 0; i < jobs.Count; i++)
            {
                if (ImGui.Selectable(jobs[i] + "##job" + i, i == this.selectedJob))
                    this.selectedJob = i;
            }

            ImGui.EndListBox();
        }

        ImGui.EndGroup();
        ImGui.SameLine();
        ImGui.BeginGroup();
        ImGui.Dummy(new Vector2(1, ImGui.GetTextLineHeightWithSpacing()));
        if (ImGui.Button("Up##job", new Vector2(60, 0)))
            this.MoveJob(jobs, -1);
        if (ImGui.Button("Down##job", new Vector2(60, 0)))
            this.MoveJob(jobs, 1);
        ImGui.EndGroup();
    }

    private void MoveRole(int dir)
    {
        var c = this.config;
        int i = this.selectedRole, j = i + dir;
        if (i < 0 || j < 0 || j >= c.RoleOrder.Count)
            return;
        (c.RoleOrder[i], c.RoleOrder[j]) = (c.RoleOrder[j], c.RoleOrder[i]);
        this.selectedRole = j;
        this.selectedJob = -1;
        c.Save();
    }

    private void MoveJob(List<string> jobs, int dir)
    {
        var c = this.config;
        if (this.selectedJob < 0 || this.selectedJob >= jobs.Count)
            return;
        var job = jobs[this.selectedJob];
        var pos = this.selectedJob + dir;
        if (pos < 0 || pos >= jobs.Count)
            return;
        var other = jobs[pos];
        int a = c.JobOrder.IndexOf(job), b = c.JobOrder.IndexOf(other);
        if (a < 0 || b < 0)
            return;
        c.JobOrder[a] = other;
        c.JobOrder[b] = job;
        this.selectedJob = pos;
        c.Save();
    }

    // ------------------------------------------------------------------
    //  Shortcut boxes: click, then press the keys (Delete / Backspace / Escape clears), like the ACT version
    // ------------------------------------------------------------------
    private void ShortcutBox(string label, int id, KeyCombo combo)
    {
        ImGui.Text(label + ":");
        ImGui.SameLine(180);
        var waiting = this.listening == id;
        var text = waiting ? "(press the keys...)" : combo.ToString();
        if (ImGui.Button(text + "##hk" + id, new Vector2(200, 0)))
        {
            this.listening = waiting ? 0 : id;
            this.RespectCloseHotkey = this.listening == 0;   // Escape clears the box instead of closing the window
        }

        if (!waiting)
            return;

        var key = Shortcuts.PressedKey();
        if (key == ImGuiKey.None)
            return;

        if (key is ImGuiKey.Delete or ImGuiKey.Backspace or ImGuiKey.Escape)
        {
            combo.Key = ImGuiKey.None;
            combo.Ctrl = combo.Alt = combo.Shift = false;
        }
        else
        {
            var io = ImGui.GetIO();
            combo.Key = key;
            combo.Ctrl = io.KeyCtrl;
            combo.Alt = io.KeyAlt;
            combo.Shift = io.KeyShift;
        }

        this.listening = 0;
        this.RespectCloseHotkey = true;
        this.config.Save();
    }

    // ------------------------------------------------------------------
    //  helpers
    // ------------------------------------------------------------------
    private void Check(string label, bool value, Action<bool> set)
    {
        var v = value;
        if (ImGui.Checkbox(label, ref v))
        {
            set(v);
            this.config.Save();
        }
    }

    private void Slider(string label, int value, int min, int max, Action<int> set)
    {
        var v = value;
        ImGui.SetNextItemWidth(220);
        if (ImGui.SliderInt(label, ref v, min, max))
        {
            set(Math.Clamp(v, min, max));
            this.config.Save();
        }
    }

    private void Number(string label, int value, int min, int max, Action<int> set)
    {
        var v = value;
        ImGui.SetNextItemWidth(120);
        if (ImGui.InputInt(label, ref v, 1, 5))
        {
            set(Math.Clamp(v, min, max));
            this.config.Save();
        }
    }
}
