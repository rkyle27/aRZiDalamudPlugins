using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Gui.FlyText;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Interface.Windowing;
using Lumina.Excel.Sheets;

namespace DamageStyle.Windows;

/// <summary>(12/06) The settings window (/dmgstyle). Every change is saved right away.</summary>
public sealed class ConfigWindow : Window
{
    private readonly Plugin plugin;
    private readonly Configuration config;
    private List<(ushort Row, Vector4 Color)>? uiColors;

    public ConfigWindow(Plugin plugin)
        : base("Damage Style###DamageStyleSettings")
    {
        this.plugin = plugin;
        this.config = plugin.Configuration;
        this.SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(430, 360),
            MaximumSize = new Vector2(1200, 1400),
        };
        this.Size = new Vector2(520, 560);
        this.SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        if (ImGui.BeginTabBar("##ds-tabs"))
        {
            if (ImGui.BeginTabItem("Hit labels"))
            {
                this.DrawLabels();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Colors"))
            {
                this.DrawColors();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Text"))
            {
                this.DrawText();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Positionals"))
            {
                this.DrawPositionals();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Cast bars"))
            {
                this.DrawCastBars();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }

    }

    // ---------------- Hit labels ----------------

    private void DrawLabels()
    {
        var c = this.config;
        this.Check("Show a label under critical and direct hits", c.LabelsEnabled, v => c.LabelsEnabled = v);
        ImGui.Spacing();

        this.LabelRow("Critical hit", "crit", c.CritLabel);
        this.LabelRow("Direct hit", "dh", c.DirectHitLabel);
        this.LabelRow("Critical direct hit", "critdh", c.CritDirectHitLabel);

        // (12/10) owner: "A& B as options so i can test which ever works" / "A didnt worked so remove that"
        string[] positions = { "Game default", "Push with spaces" };
        var pos = c.LabelPositionMode == LabelPosition.GameDefault ? 0 : 1;
        ImGui.SetNextItemWidth(220);
        if (ImGui.BeginCombo("Label position", positions[pos]))
        {
            for (var i = 0; i < positions.Length; i++)
            {
                if (ImGui.Selectable(positions[i], i == pos))
                {
                    c.LabelPositionMode = i == 0 ? LabelPosition.GameDefault : LabelPosition.PushWithSpaces;
                    this.config.Save();
                }
            }

            ImGui.EndCombo();
        }

        // (12/10) owner: "Go + slider" - how much Push with spaces pushes (2.0 = "Double the spaces it uses")
        if (pos == 1)
        {
            var amount = c.LabelPushAmount;
            ImGui.SetNextItemWidth(220);
            if (ImGui.SliderFloat("Push amount", ref amount, 0.5f, 4f, "%.1fx"))
            {
                c.LabelPushAmount = amount;
                this.config.Save();
            }
        }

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

    // ---------------- Colors ----------------

    private void DrawColors()
    {
        var c = this.config;
        ImGui.TextWrapped("Color damage numbers by damage type.");
        this.Check("Damage I deal", c.OutgoingColorEnabled, v => c.OutgoingColorEnabled = v);
        this.Check("Damage I take", c.IncomingColorEnabled, v => c.IncomingColorEnabled = v);
        this.Check("Damage my pet / summon deals", c.PetColorEnabled, v => c.PetColorEnabled = v);
        ImGui.Spacing();
        this.Color("Physical", c.PhysicalColor, v => c.PhysicalColor = v);
        this.Color("Magic", c.MagicColor, v => c.MagicColor = v);
        this.Color("Darkness", c.DarknessColor, v => c.DarknessColor = v);
        ImGui.Separator();
        this.Check("Hide the damage type icon next to numbers", c.HideDamageTypeIcon, v => c.HideDamageTypeIcon = v);
        this.HookNote();
    }

    // ---------------- Text ----------------

    private void DrawText()
    {
        var c = this.config;
        ImGui.Text("Show who it came from (\"from <name>\") on:");
        this.Check("Damage I take", c.SourceTextIncoming, v => c.SourceTextIncoming = v);
        this.Check("My pet / summon's damage", c.SourceTextPet, v => c.SourceTextPet = v);
        this.Check("Healing I get from others", c.SourceTextHealing, v => c.SourceTextHealing = v);
        ImGui.Separator();
        ImGui.Text("Show the action name on:");
        this.Check("Damage I deal##an", c.ActionNameOutgoing, v => c.ActionNameOutgoing = v);
        this.Check("Damage I take##an", c.ActionNameIncoming, v => c.ActionNameIncoming = v);
        this.Check("My pet / summon's damage##an", c.ActionNamePet, v => c.ActionNamePet = v);
        this.Check("Healing##an", c.ActionNameHealing, v => c.ActionNameHealing = v);
        this.HookNote();
    }

    // ---------------- Positionals ----------------

    private void DrawPositionals()
    {
        var c = this.config;
        ImGui.TextWrapped("Shows whether your positional actions (MNK, DRG, NIN, SAM, RPR, VPR) hit from the right side.");
        ImGui.TextDisabled("Table: " + this.plugin.Positionals.Sheet.Current.Source);
        ImGui.Separator();

        ImGui.Text("Number color:");
        this.Check("On a hit##pc", c.PositionalHitColorEnabled, v => c.PositionalHitColorEnabled = v);
        ImGui.SameLine(220);
        this.Color("##phc", c.PositionalHitColor, v => c.PositionalHitColor = v);
        this.Check("On a miss##pc", c.PositionalMissColorEnabled, v => c.PositionalMissColorEnabled = v);
        ImGui.SameLine(220);
        this.Color("##pmc", c.PositionalMissColor, v => c.PositionalMissColor = v);
        ImGui.Separator();

        ImGui.Text("Text under the number:");
        this.Check("On a hit##pt", c.PositionalHitTextEnabled, v => c.PositionalHitTextEnabled = v);
        this.LabelRow("Hit text", "phit", c.PositionalHitText);
        this.Check("On a miss##pt", c.PositionalMissTextEnabled, v => c.PositionalMissTextEnabled = v);
        this.LabelRow("Miss text", "pmiss", c.PositionalMissText);
        ImGui.Separator();

        ImGui.Text("Sound (the game's chat sounds 1 to 16):");
        this.Check("On a hit##ps", c.PositionalHitSoundEnabled, v => c.PositionalHitSoundEnabled = v);
        ImGui.SameLine(220);
        this.Sound("hit", c.PositionalHitSound, v => c.PositionalHitSound = v);
        this.Check("On a miss##ps", c.PositionalMissSoundEnabled, v => c.PositionalMissSoundEnabled = v);
        ImGui.SameLine(220);
        this.Sound("miss", c.PositionalMissSound, v => c.PositionalMissSound = v);
        ImGui.Separator();

        this.Check("After each fight, show my positional hits in chat", c.PositionalReportEnabled, v => c.PositionalReportEnabled = v);

        if (!this.plugin.Positionals.Active)
        {
            ImGui.Spacing();
            ImGui.TextColored(new Vector4(1f, 0.6f, 0.3f, 1f), "Positional detection is off (the game may have changed).");
        }
        else
        {
            this.HookNote();
        }
    }

    private void Sound(string id, int value, Action<int> set)
    {
        var v = value;
        ImGui.SetNextItemWidth(120);
        if (ImGui.SliderInt($"##snd-{id}", ref v, 1, 16))
        {
            set(v);
            this.config.Save();
        }

        ImGui.SameLine();
        if (ImGui.Button($"Play##play-{id}"))
            Positionals.PlayChatSound(v);
    }

    // ---------------- Cast bars ----------------

    private void DrawCastBars()
    {
        var c = this.config;
        ImGui.TextWrapped("Color the enemy cast bar by the damage type of the action being cast.");
        this.Check("Target cast bar", c.TargetCastBarColorEnabled, v =>
        {
            c.TargetCastBarColorEnabled = v;
            if (!v)
                this.plugin.CastBars.ResetAll();
        });
        this.Check("Focus target cast bar", c.FocusCastBarColorEnabled, v =>
        {
            c.FocusCastBarColorEnabled = v;
            if (!v)
                this.plugin.CastBars.ResetAll();
        });
        ImGui.Spacing();
        ImGui.Text("Bar");
        ImGui.SameLine(220);
        ImGui.Text("Background");
        this.Color("Physical##cb", c.PhysicalCastColor, v => c.PhysicalCastColor = v);
        ImGui.SameLine(220);
        this.Color("##pbg", c.PhysicalCastBgColor, v => c.PhysicalCastBgColor = v);
        this.Color("Magic##cb", c.MagicCastColor, v => c.MagicCastColor = v);
        ImGui.SameLine(220);
        this.Color("##mbg", c.MagicCastBgColor, v => c.MagicCastBgColor = v);
        this.Color("Darkness##cb", c.DarknessCastColor, v => c.DarknessCastColor = v);
        ImGui.SameLine(220);
        this.Color("##dbg", c.DarknessCastBgColor, v => c.DarknessCastBgColor = v);
    }

    // ---------------- helpers ----------------

    private void HookNote()
    {
        if (this.plugin.HitLog.Active)
            return;
        ImGui.Spacing();
        ImGui.TextColored(new Vector4(1f, 0.6f, 0.3f, 1f), "Who-hit-whom detection is off (the game may have changed). Options that need it do nothing.");
    }

    private void Check(string label, bool value, Action<bool> set)
    {
        var v = value;
        if (ImGui.Checkbox(label, ref v))
        {
            set(v);
            this.config.Save();
        }
    }

    private void Color(string label, Vector4 value, Action<Vector4> set)
    {
        var v = value;
        if (ImGui.ColorEdit4(label, ref v, ImGuiColorEditFlags.NoInputs))
        {
            set(v);
            this.config.Save();
        }
    }
}
