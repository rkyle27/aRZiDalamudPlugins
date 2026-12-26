using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Gui.FlyText;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Interface.Windowing;
using Lumina.Excel.Sheets;

namespace RaidingTools.Windows;

/// <summary>
/// (12/06) The settings window (was /partycd, now /raidingtools). Same settings as the ACT version's tab, minus the icon download buttons
/// (icons come from the game) and minus "Only show while FFXIV is the active window" (drawn inside the game).
/// Every change is saved right away.
/// (12/17) owner: "party cooldown and hit labels on different pages" - one Raiding Tools window (/raidingtools) with two
/// tabs: "Party Cooldowns" (the whole Party Cooldowns window, unchanged) and "Hit Labels" (Damage Style's hit label tab).
/// </summary>
public sealed class ConfigWindow : Window
{
    // (12/22) owner 1.2.0: the 6 old "Show these" box texts removed - the sections' names are SkillList.CategoryNames

    private readonly Plugin plugin;
    private readonly Configuration config;
    private int selectedRole;
    private int selectedJob = -1;
    private int draggedBox = -1;   // (12/26) owner 1.3.0: Mudra Helper layout: the box whose mudra is being dragged, -1 = none
    private int listening;   // 0 = none, 1 = show / hide box, 2 = lock / unlock box
    private List<(ushort Row, Vector4 Color)>? uiColors;   // (12/17) owner: hit labels' color picker

    public ConfigWindow(Plugin plugin)
        : base("Raiding Tools###RaidingToolsSettings")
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
        this.plugin.JobSkills.IsOpen = false;   // (12/22) owner 1.2.0: "will close when raid tools window is closed too"
    }

    public override void Draw()
    {
        // (12/17) owner: two pages
        if (ImGui.BeginTabBar("##rt-tabs"))
        {
            if (ImGui.BeginTabItem("Party Cooldowns"))
            {
                this.DrawPartyCooldowns();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Hit Labels"))
            {
                this.DrawLabels();
                ImGui.EndTabItem();
            }

            // (12/22) owner: Raiding Tools new page "Ready"
            if (ImGui.BeginTabItem("Ready"))
            {
                this.DrawReady();
                ImGui.EndTabItem();
            }

            // (12/22) owner 1.2.0: Raiding Tools new page "Mudra Helper"
            if (ImGui.BeginTabItem("Mudra Helper"))
            {
                this.DrawMudra();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }
    }

    // ------------------------------------------------------------------
    //  Page 1: Party Cooldowns (the Party Cooldowns settings window, unchanged)
    // ------------------------------------------------------------------
    private void DrawPartyCooldowns()
    {
        var c = this.config;
        ImGui.TextWrapped("Party Cooldowns - icons with cooldown sweep for every party member");
        ImGui.TextDisabled("Party members shown: " + this.plugin.Overlay.BuildRowsMembers().Count +
                           (this.plugin.Cooldowns.Active ? string.Empty : "   |   skill use detection is off (the game may have changed)"));
        // (12/22 12:30) owner 1.1.1: skill list path / "skills loaded" lines removed (the list is built in)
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
        this.DrawPreviewPickers();   // (12/22) owner: "Preview with job selection to be able to check different jobs"

        // (12/08) same two boxes as the ACT version 1.0.1
        this.Check("Only show inside duties", c.OnlyInDuty, v => c.OnlyInDuty = v);
        ImGui.SameLine(230);
        this.Check("Only show during combat", c.OnlyInCombat, v => c.OnlyInCombat = v);

        if (ImGui.Button("Reset overlay position"))
            this.plugin.Overlay.ResetPosition();
        // (12/22 12:30) owner 1.1.1: "Open skill list" button removed ("i dont need skill list editable by user")
        ImGui.Separator();

        this.DrawLevelPositions();   // (12/22) owner: "Setting section for window location per levels"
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
        // (12/22) owner 1.2.0: "Show these" = an ordered list, each row a box + up / down arrows; top = left-most icons
        ImGui.Text("Show these (top = left in each row):");
        for (var i = 0; i < c.SectionOrder.Count; i++)
        {
            var cat = c.SectionOrder[i];
            if (ImGui.ArrowButton("##secup" + cat, ImGuiDir.Up))
                this.MoveSection(i, -1);
            ImGui.SameLine();
            if (ImGui.ArrowButton("##secdn" + cat, ImGuiDir.Down))
                this.MoveSection(i, 1);
            ImGui.SameLine();
            this.Check(SkillList.CategoryName(cat) + "##cat" + cat, c.CategoryOn(cat), v => c.SetCategory(cat, v));
        }

        // (12/22) owner 1.2.0: "a button that show new window ... setting for each job on what skill to show on what section"
        if (ImGui.Button("Skills per job..."))
            this.plugin.JobSkills.IsOpen = true;
        ImGui.SameLine();
        ImGui.TextDisabled("(which skills each job shows, and in which section)");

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
    //  (12/22) owner: preview = the test party with a picked level and a picked job for each of the 8 slots
    // ------------------------------------------------------------------
    private void DrawPreviewPickers()
    {
        var c = this.config;
        ImGui.Text("Preview level:");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(80);
        if (ImGui.BeginCombo("##pv-level", c.PreviewLevel.ToString()))
        {
            foreach (var lv in Configuration.PositionLevels)
            {
                if (ImGui.Selectable(lv + "##pvl" + lv, lv == c.PreviewLevel))
                {
                    c.PreviewLevel = lv;
                    c.Save();
                    this.plugin.TestParty.Make();
                }
            }

            ImGui.EndCombo();
        }

        ImGui.Text("Preview jobs:");
        for (var i = 0; i < c.PreviewJobs.Count; i++)
        {
            if (i % 4 != 0)
                ImGui.SameLine();
            ImGui.SetNextItemWidth(80);
            if (ImGui.BeginCombo("##pv-job" + i, (i + 1) + ": " + Jobs.AbbrOf(c.PreviewJobs[i])))
            {
                foreach (var abbr in Configuration.DefaultJobOrder)
                {
                    var id = (uint)Array.IndexOf(Jobs.Abbr, abbr);
                    if (ImGui.Selectable(abbr + "##pvj" + i + abbr, id == c.PreviewJobs[i]))
                    {
                        c.PreviewJobs[i] = id;
                        c.Save();
                        this.plugin.TestParty.Make();
                    }
                }

                ImGui.EndCombo();
            }
        }
    }

    // ------------------------------------------------------------------
    //  (12/22) owner: window position per level 50 ... 110 (my own synced level rounded up: 71-80 uses 80)
    // ------------------------------------------------------------------
    private void DrawLevelPositions()
    {
        var c = this.config;
        ImGui.Text("Window position per level:");
        ImGui.TextDisabled("(your own level, rounded up: 71-80 uses 80. The preview uses its level. Dragging saves to the one in use.)");
        var inUse = this.plugin.Overlay.SlotInUse;
        foreach (var p in c.LevelPositions)
        {
            ImGui.Text("Level " + p.Level);
            ImGui.SameLine(90);
            var x = p.X;
            ImGui.SetNextItemWidth(120);
            if (ImGui.InputInt("X##lpx" + p.Level, ref x, 1, 5))
            {
                p.X = x;
                c.Save();
                if (p.Level == inUse)
                    this.plugin.Overlay.MoveToSlot();
            }

            ImGui.SameLine();
            var y = p.Y;
            ImGui.SetNextItemWidth(120);
            if (ImGui.InputInt("Y##lpy" + p.Level, ref y, 1, 5))
            {
                p.Y = y;
                c.Save();
                if (p.Level == inUse)
                    this.plugin.Overlay.MoveToSlot();
            }

            if (p.Level == inUse)
            {
                ImGui.SameLine();
                ImGui.TextColored(new Vector4(1f, 200 / 255f, 60 / 255f, 1f), "(in use)");
            }
        }
    }

    // ------------------------------------------------------------------
    //  (12/22) owner: Page 3: Ready
    // ------------------------------------------------------------------
    private void DrawReady()
    {
        var c = this.config;
        ImGui.Text("When to check:");
        this.Check("When a ready check starts", c.ReadyOnReadyCheck, v => c.ReadyOnReadyCheck = v);
        this.Check("When a countdown starts", c.ReadyOnCountdown, v => c.ReadyOnCountdown = v);
        this.Check("When you are loaded into an instance (duty)", c.ReadyOnInstanceLoad, v => c.ReadyOnInstanceLoad = v);
        ImGui.Separator();

        ImGui.Text("What to check:");
        this.Check("Tank stance (Iron Will, Defiance, Grit, Royal Guard)", c.ReadyTankStance, v => c.ReadyTankStance = v);
        this.Check("Kardia (Sage)", c.ReadyKardia, v => c.ReadyKardia = v);
        this.Check("Dance Partner (Dancer: Closed Position)", c.ReadyDancePartner, v => c.ReadyDancePartner = v);
        this.Check("Food (Well Fed)", c.ReadyFood, v => c.ReadyFood = v);
        ImGui.TextDisabled("Only party members loaded nearby are checked. A check is skipped below the level it is learned.");
        ImGui.Separator();

        ImGui.Text("Header message (above the name list):");
        ImGui.SetNextItemWidth(300);
        var text = c.ReadyHeader;

        // 487 = the game's 500-byte chat line - "/echo " (6) - "<se.16>" (7)
        if (ImGui.InputText("##ready-header", ref text, 487))
            c.ReadyHeader = text;
        if (ImGui.IsItemDeactivatedAfterEdit())
            c.Save();

        ImGui.SameLine();
        ImGui.SetNextItemWidth(90);
        if (ImGui.BeginCombo("Sound##ready-se", c.ReadySound == 0 ? "None" : "<se." + c.ReadySound + ">"))
        {
            for (var i = 0; i <= 16; i++)
            {
                if (ImGui.Selectable((i == 0 ? "None" : "<se." + i + ">") + "##se" + i, i == c.ReadySound))
                {
                    c.ReadySound = i;
                    c.Save();
                }
            }

            ImGui.EndCombo();
        }

        ImGui.TextDisabled("Sent as /echo lines (only you see them): the header, then one line per member who is missing something,");
        ImGui.TextDisabled("for example \"Name: no Dance Partner, no food\". Nothing is sent when everyone passes.");
    }

    // ------------------------------------------------------------------
    //  Page 2: Hit Labels (Damage Style's "Hit labels" tab, (12/17) owner: hit labels only)
    // ------------------------------------------------------------------
    private void DrawLabels()
    {
        var c = this.config;
        this.Check("Show a label under critical and direct hits", c.LabelsEnabled, v => c.LabelsEnabled = v);
        ImGui.Spacing();

        this.LabelRow("Critical hit", "crit", c.CritLabel);
        this.LabelRow("Direct hit", "dh", c.DirectHitLabel);
        this.LabelRow("Critical direct hit", "critdh", c.CritDirectHitLabel);

        // (12/11) owner: "bake this, no more options on damage style" - Label position / Push amount removed

        ImGui.Separator();
        ImGui.Text("Show labels on:");
        this.Check("Action damage", c.LabelActions, v => c.LabelActions = v);
        ImGui.SameLine(220);
        this.Check("DoTs and auto-attacks", c.LabelDotsAndAutos, v => c.LabelDotsAndAutos = v);
        this.Check("Healing", c.LabelHealing, v => c.LabelHealing = v);
        ImGui.SameLine(220);
        this.Check("Crafting and gathering", c.LabelCraftingGathering, v => c.LabelCraftingGathering = v);

        ImGui.Text("For numbers from:");
        this.Check("Me", c.LabelOutgoing, v => c.LabelOutgoing = v);
        ImGui.SameLine(220);
        this.Check("Others hitting me", c.LabelIncoming, v => c.LabelIncoming = v);
        this.Check("My pet / summon", c.LabelPet, v => c.LabelPet = v);
        this.HookNote();

        ImGui.Separator();
        ImGui.Text("Preview on your character:");
        if (Services.ObjectTable.LocalPlayer == null)
        {
            ImGui.TextDisabled("(log in to a character to use the preview)");
            return;
        }

        if (ImGui.Button("Critical##pv1"))
            Preview(FlyTextKind.DamageCrit, 3333);
        ImGui.SameLine();
        if (ImGui.Button("Direct hit##pv2"))
            Preview(FlyTextKind.DamageDh, 3333);
        ImGui.SameLine();
        if (ImGui.Button("Critical direct hit##pv3"))
            Preview(FlyTextKind.DamageCritDh, 3333);
        ImGui.SameLine();
        if (ImGui.Button("Critical heal##pv4"))
            Preview(FlyTextKind.HealingCrit, 3333);
    }

    private static void Preview(FlyTextKind kind, uint value)
    {
        if (Services.ObjectTable.LocalPlayer == null)
            return;
        var heal = kind == FlyTextKind.HealingCrit;
        Services.FlyTextGui.AddFlyText(kind, 1, value, 0, new SeString(), new SeString(), heal ? 0xFF00FF00u : 0xFF00008Au, 0, heal ? 0u : 60011u);
    }

    private void LabelRow(string title, string id, HitLabel label)
    {
        ImGui.Text(title);
        ImGui.SetNextItemWidth(220);
        var text = label.Text;
        if (ImGui.InputText($"##text-{id}", ref text, 60))
            label.Text = text;
        if (ImGui.IsItemDeactivatedAfterEdit())
            this.config.Save();

        ImGui.SameLine();
        var own = label.OwnColor;
        if (ImGui.Checkbox($"Own color##own-{id}", ref own))
        {
            label.OwnColor = own;
            this.config.Save();
        }

        if (label.OwnColor)
        {
            ImGui.SameLine();
            var current = this.UiColor(label.ColorRow);
            if (ImGui.ColorButton($"##cur-{id}", current, ImGuiColorEditFlags.NoTooltip, new Vector2(20, 20)))
                ImGui.OpenPopup($"pick-{id}");
            ImGui.SameLine();
            ImGui.TextDisabled(label.ColorRow == 0 ? "(click to pick)" : $"#{label.ColorRow}");

            if (ImGui.BeginPopup($"pick-{id}"))
            {
                ImGui.Text("Pick a color (the game's own text colors):");
                var i = 0;
                foreach (var (row, col) in this.UiColors())
                {
                    if (i++ % 16 != 0)
                        ImGui.SameLine();
                    if (ImGui.ColorButton($"##c{id}{row}", col, ImGuiColorEditFlags.None, new Vector2(18, 18)))
                    {
                        label.ColorRow = row;
                        this.config.Save();
                        ImGui.CloseCurrentPopup();
                    }
                }

                ImGui.EndPopup();
            }
        }
    }

    private List<(ushort Row, Vector4 Color)> UiColors()
    {
        if (this.uiColors != null)
            return this.uiColors;

        var list = new List<(ushort, Vector4)>();
        var seen = new HashSet<uint>();
        foreach (var row in Services.DataManager.GetExcelSheet<UIColor>())
        {
            var rgba = row.Dark;
            if (row.RowId == 0 || row.RowId > ushort.MaxValue || (rgba & 0xFF) == 0 || !seen.Add(rgba))
                continue;
            list.Add(((ushort)row.RowId, ToVector(rgba)));
        }

        this.uiColors = list;
        return list;
    }

    private Vector4 UiColor(ushort row)
    {
        if (row == 0)
            return new Vector4(1, 1, 1, 1);
        var sheet = Services.DataManager.GetExcelSheet<UIColor>();
        return sheet.TryGetRow(row, out var r) ? ToVector(r.Dark) : new Vector4(1, 1, 1, 1);
    }

    private static Vector4 ToVector(uint rgba) => new(
        ((rgba >> 24) & 0xFF) / 255f,
        ((rgba >> 16) & 0xFF) / 255f,
        ((rgba >> 8) & 0xFF) / 255f,
        1f);

    private void HookNote()
    {
        if (this.plugin.HitLog.Active)
            return;
        ImGui.Spacing();
        // (12/17) owner: DamageInfo options removed - only the "For numbers from" boxes need this now
        ImGui.TextColored(new Vector4(1f, 0.6f, 0.3f, 1f), "Who-hit-whom detection is off (the game may have changed). Labels then only show when all three \"For numbers from\" boxes are ticked.");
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

    /// <summary>(12/22) owner 1.2.0: moves a "Show these" section up (-1) or down (+1).</summary>
    private void MoveSection(int i, int dir)
    {
        var c = this.config;
        var j = i + dir;
        if (i < 0 || j < 0 || j >= c.SectionOrder.Count)
            return;
        (c.SectionOrder[i], c.SectionOrder[j]) = (c.SectionOrder[j], c.SectionOrder[i]);
        c.Save();
    }

    // ------------------------------------------------------------------
    //  (12/22) owner 1.2.0: Page 4: Mudra Helper (the same look options as Party Cooldowns, its own saved values)
    // ------------------------------------------------------------------
    private void DrawMudra()
    {
        var c = this.config;
        // (12/26) owner 1.3.0: the helper shows what can be made right now (was a static list)
        ImGui.TextWrapped("Mudra Helper - for your own Ninja: press Ten, Chi or Jin and it shows every Ninjutsu you can still make, " +
                          "with the mudras left to press and the seconds left. It also opens by itself with Kassatsu and Ten Chi Jin.");
        ImGui.Separator();
        this.Check("Show overlay##mudra", c.MudraShowOverlay, v => c.MudraShowOverlay = v);
        ImGui.SameLine(160);
        this.Check("Lock overlay (can't be moved; hover still works)##mudra", c.MudraLocked, v => c.MudraLocked = v);
        this.Check("Show test (on any job, to set up the look)##mudra", c.MudraPreview, v => c.MudraPreview = v);
        ImGui.Text("Test level:");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(80);
        if (ImGui.BeginCombo("##mudra-level", c.MudraPreviewLevel.ToString()))
        {
            foreach (var lv in Configuration.MudraPreviewLevels)
            {
                if (ImGui.Selectable(lv + "##mpl" + lv, lv == c.MudraPreviewLevel))
                {
                    c.MudraPreviewLevel = lv;
                    c.Save();
                }
            }

            ImGui.EndCombo();
        }

        this.Check("Only show inside duties##mudra", c.MudraOnlyInDuty, v => c.MudraOnlyInDuty = v);
        ImGui.SameLine(230);
        this.Check("Only show during combat##mudra", c.MudraOnlyInCombat, v => c.MudraOnlyInCombat = v);
        if (ImGui.Button("Reset overlay position##mudra"))
            this.plugin.Mudra.ResetPosition();
        ImGui.Separator();

        this.DrawMudraLayout();   // (12/26) owner 1.3.0: "how user ten chi jin is layout on the hotbar"
        ImGui.Separator();

        this.Slider("Background transparency##mudra", c.MudraBgOpacity, 0, 100, v => c.MudraBgOpacity = v);
        this.Slider("Icon transparency##mudra", c.MudraIconOpacity, 10, 100, v => c.MudraIconOpacity = v);
        ImGui.TextDisabled("(left = see-through, right = solid)");
        this.Number("Icon size##mudra", c.MudraIconSize, 16, 96, v => c.MudraIconSize = v);
        this.Number("Icon spacing##mudra", c.MudraSpacing, 0, 40, v => c.MudraSpacing = v);
        this.Number("Row spacing##mudra", c.MudraRowSpacing, 0, 40, v => c.MudraRowSpacing = v);
        ImGui.Separator();
        ImGui.TextWrapped("Hover an icon to see its name. Unlocked: drag the overlay with the left mouse button.");
        this.DrawDraggedMudra();   // last, so it is drawn over the page
    }

    // ------------------------------------------------------------------
    //  (12/26) owner 1.3.0: the mudra layout: 3 boxes with keybinds (hotbar) or 4 boxes in a + (crosshotbar), rearranged by dragging
    // ------------------------------------------------------------------
    private void DrawMudraLayout()
    {
        var c = this.config;
        this.Check("Show mudra layout##mudra", c.MudraShowLayout, v => c.MudraShowLayout = v);
        if (ImGui.RadioButton("Hotbar##mudra", !c.MudraCrosshotbar))
        {
            c.MudraCrosshotbar = false;
            c.Save();
        }

        ImGui.SameLine();
        if (ImGui.RadioButton("Crosshotbar##mudra", c.MudraCrosshotbar))
        {
            c.MudraCrosshotbar = true;
            c.Save();
        }

        ImGui.TextDisabled(c.MudraCrosshotbar
            ? "Drag Ten, Chi and Jin to the boxes where you have them."
            : "Drag Ten, Chi and Jin to the boxes where you have them. Type each box's keybind under it.");

        var size = ImGui.GetFrameHeight() * 2.4f;
        var step = size + 6;
        var origin = ImGui.GetCursorScreenPos();
        var list = c.MudraCrosshotbar ? c.MudraCrossBoxes : c.MudraHotbarBoxes;
        var over = -1;   // the box under the mouse
        for (var i = 0; i < list.Count; i++)
        {
            var min = origin + (c.MudraCrosshotbar ? MudraWindow.CrossPlace(i) * step : new Vector2(i * step, 0));
            if (this.MudraBox(i, list[i], min, size))
                over = i;
        }

        if (this.draggedBox >= 0 && !ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            if (over >= 0 && over != this.draggedBox && this.draggedBox < list.Count && ImGui.IsMouseReleased(ImGuiMouseButton.Left))
            {
                (list[this.draggedBox], list[over]) = (list[over], list[this.draggedBox]);
                c.Save();
            }

            this.draggedBox = -1;
        }

        var height = c.MudraCrosshotbar ? (2 * step) + size : size;
        if (!c.MudraCrosshotbar)
        {
            for (var i = 0; i < c.MudraHotbarKeys.Count; i++)
            {
                ImGui.SetCursorScreenPos(origin + new Vector2(i * step, step));
                ImGui.SetNextItemWidth(size);
                var key = c.MudraHotbarKeys[i];
                if (ImGui.InputTextWithHint("##mudra-key" + i, "Num7", ref key, 16))
                    c.MudraHotbarKeys[i] = key;
                if (ImGui.IsItemDeactivatedAfterEdit())
                    c.Save();
            }

            height = step + ImGui.GetFrameHeight();
        }

        ImGui.SetCursorScreenPos(origin);
        ImGui.Dummy(new Vector2((2 * step) + size, height));
    }

    /// <summary>One box; holding the left mouse button on it picks its mudra up. True while the mouse is over it.</summary>
    private bool MudraBox(int i, int mudra, Vector2 min, float size)
    {
        var max = min + new Vector2(size, size);
        ImGui.SetCursorScreenPos(min);
        ImGui.InvisibleButton("##mudra-box" + i, new Vector2(size, size));
        if (ImGui.IsItemActive() && mudra != 0 && this.draggedBox < 0)
            this.draggedBox = i;
        var hovered = ImGui.IsItemHovered();
        var over = ImGui.IsMouseHoveringRect(min, max);

        var dl = ImGui.GetWindowDrawList();
        dl.AddRectFilled(min, max, ImGui.GetColorU32(ImGuiCol.FrameBg), 3f);
        if (mudra != 0 && this.draggedBox != i)
        {
            var id = Mudras.ActionOf(mudra);
            var tex = Icons.Normal(this.plugin.Icons.ActionIcon(id));
            if (tex != null)
                dl.AddImage(tex.Handle, min, max, Vector2.Zero, Vector2.One, 0xFFFFFFFF);
            if (hovered && this.draggedBox < 0)
                ImGui.SetTooltip(this.plugin.Icons.ActionName(id));
        }

        dl.AddRect(min, max, ImGui.GetColorU32(over && this.draggedBox >= 0 ? ImGuiCol.Text : ImGuiCol.Border), 3f, ImDrawFlags.None, 1f);
        return over;
    }

    /// <summary>The picked up mudra at the mouse.</summary>
    private void DrawDraggedMudra()
    {
        var list = this.config.MudraCrosshotbar ? this.config.MudraCrossBoxes : this.config.MudraHotbarBoxes;
        if (this.draggedBox < 0 || this.draggedBox >= list.Count)
            return;
        var tex = Icons.Normal(this.plugin.Icons.ActionIcon(Mudras.ActionOf(list[this.draggedBox])));
        if (tex == null)
            return;
        var half = new Vector2(ImGui.GetFrameHeight() * 1.2f);
        var mouse = ImGui.GetIO().MousePos;
        ImGui.GetWindowDrawList().AddImage(tex.Handle, mouse - half, mouse + half, Vector2.Zero, Vector2.One, 0xFFFFFFFF);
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
