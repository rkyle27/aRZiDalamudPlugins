using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Gui.FlyText;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.Windowing;
using Lumina.Excel.Sheets;

namespace DamageStyle.Windows;

/// <summary>(12/06) The settings window (/dmgstyle). Every change is saved right away.</summary>
public sealed class ConfigWindow : Window
{
    private readonly Plugin plugin;
    private readonly Configuration config;
    private readonly FileDialogManager fileDialog = new();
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

            if (ImGui.BeginTabItem("Cast bars"))
            {
                this.DrawCastBars();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Damage font"))
            {
                this.DrawFonts();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }

        this.fileDialog.Draw();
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
        var heal = kind == FlyTextKind.HealingCrit;
        Services.FlyTextGui.AddFlyText(kind, 1, value, 0, new SeString(), new SeString(), heal ? 0xFF00FF00u : 0xFF00008Au, 0, heal ? 0u : 60011u);
    }

    private void LabelRow(string title, string id, HitLabel label)
    {
        ImGui.Text(title);
        ImGui.SetNextItemWidth(220);
        var text = label.Text;
        if (ImGui.InputText($"##text-{id}", ref text, 60))
        {
            label.Text = text;
            this.config.Save();
        }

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

    // ---------------- Damage font ----------------

    private void DrawFonts()
    {
        var c = this.config;
        var fonts = this.plugin.FontMods;

        ImGui.TextWrapped("Change the font of the damage numbers with a Penumbra font mod (for example \"Damage Fonts\" by NatNat on XIV Mod Archive). Needs Penumbra.");
        ImGui.Spacing();

        if (ImGui.Button("Import font mod (.pmp)..."))
        {
            this.fileDialog.OpenFileDialog("Pick a Penumbra mod file", "Penumbra mod{.pmp}", (ok, path) =>
            {
                if (ok && !string.IsNullOrEmpty(path))
                    fonts.Import(path);
            });
        }

        ImGui.SameLine();
        ImGui.TextDisabled(string.IsNullOrEmpty(fonts.ModName) ? "nothing imported" : fonts.ModName);

        if (fonts.Groups.Count > 0 || !string.IsNullOrEmpty(fonts.ModName))
        {
            ImGui.Separator();
            var enabled = c.FontsEnabled;
            if (ImGui.Checkbox("Use the damage font", ref enabled))
            {
                c.FontsEnabled = enabled;
                c.Save();
                if (enabled)
                    fonts.Apply();
                else
                    fonts.Remove();
            }

            foreach (var g in fonts.Groups)
            {
                if (!c.FontSelections.TryGetValue(g.Name, out var chosen))
                {
                    chosen = new List<string>();
                    c.FontSelections[g.Name] = chosen;
                }

                if (!g.Multi)
                {
                    var preview = chosen.FirstOrDefault() ?? "(none)";
                    ImGui.SetNextItemWidth(260);
                    if (ImGui.BeginCombo(g.Name, preview))
                    {
                        foreach (var o in g.Options)
                        {
                            if (ImGui.Selectable(o.Name, chosen.Contains(o.Name)))
                            {
                                chosen.Clear();
                                chosen.Add(o.Name);
                                this.FontChanged();
                            }
                        }

                        ImGui.EndCombo();
                    }
                }
                else
                {
                    ImGui.Text(g.Name);
                    foreach (var o in g.Options)
                    {
                        var on = chosen.Contains(o.Name);
                        if (ImGui.Checkbox($"{o.Name}##{g.Name}", ref on))
                        {
                            if (on)
                                chosen.Add(o.Name);
                            else
                                chosen.Remove(o.Name);
                            this.FontChanged();
                        }
                    }
                }
            }

            if (ImGui.Button("Reload fonts"))
                fonts.ReloadFonts();
        }

        if (!string.IsNullOrEmpty(fonts.Status))
        {
            ImGui.Spacing();
            ImGui.TextDisabled(fonts.Status);
        }
    }

    private void FontChanged()
    {
        this.config.Save();
        if (this.config.FontsEnabled)
            this.plugin.FontMods.Apply();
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
