using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Configuration;

namespace RaidingTools;

/// <summary>(12/06) A keyboard shortcut: modifier keys + one key (like the ACT version).</summary>
[Serializable]
public sealed class KeyCombo
{
    public ImGuiKey Key { get; set; } = ImGuiKey.None;
    public bool Ctrl { get; set; }
    public bool Alt { get; set; }
    public bool Shift { get; set; }

    public bool IsSet => this.Key != ImGuiKey.None;

    public override string ToString()
    {
        if (!this.IsSet)
            return "(none)";
        var parts = new List<string>();
        if (this.Ctrl)
            parts.Add("Ctrl");
        if (this.Alt)
            parts.Add("Alt");
        if (this.Shift)
            parts.Add("Shift");
        parts.Add(this.Key.ToString());
        return string.Join(" + ", parts);
    }
}

/// <summary>(12/06) One crit / direct hit label: its text and (optionally) its own color.
/// (12/17) owner: moved here from Damage Style (hit labels only).</summary>
[Serializable]
public sealed class HitLabel
{
    public string Text { get; set; } = string.Empty;

    /// <summary>false = the label has the same color as the number.</summary>
    public bool OwnColor { get; set; }

    /// <summary>Row of the game's UIColor sheet used when <see cref="OwnColor"/> is on.</summary>
    public ushort ColorRow { get; set; }

    public HitLabel()
    {
    }

    public HitLabel(string text, ushort colorRow)
    {
        this.Text = text;
        this.ColorRow = colorRow;
    }
}

/// <summary>(12/06) All settings, saved by Dalamud. Same settings as the ACT version's tab.
/// (12/17) owner: Raiding Tools = Party Cooldowns' settings + Damage Style's hit label settings (DamageInfo things removed).</summary>
[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public static readonly string[] DefaultRoleOrder = { "TANK", "HEALER", "MELEE", "RANGED", "CASTER" };

    public static readonly string[] DefaultJobOrder =
    {
        "PLD", "WAR", "DRK", "GNB", "WHM", "SCH", "AST", "SGE", "MNK", "DRG", "NIN", "SAM", "RPR", "VPR", "BRD", "MCH", "DNC", "BLM", "SMN", "RDM", "PCT",
    };

    public int Version { get; set; } = 1;

    // ---- overlay ----
    public bool ShowOverlay { get; set; } = true;
    public bool Locked { get; set; }
    public bool TestParty { get; set; }

    // (12/08) owner (ACT 1.0.1, same in Dalamud): "only show inside duty and another during combat"
    public bool OnlyInDuty { get; set; }
    public bool OnlyInCombat { get; set; }
    public int PosX { get; set; } = 100;
    public int PosY { get; set; } = 100;

    // ---- look (same defaults as the ACT version) ----
    /// <summary>0..100 (0 = see-through, 100 = solid).</summary>
    public int BgOpacity { get; set; } = 45;

    /// <summary>10..100.</summary>
    public int IconOpacity { get; set; } = 100;
    public int IconSize { get; set; } = 36;
    public int Spacing { get; set; } = 3;
    public int RowSpacing { get; set; } = 4;

    // ---- groups (the skill file's categories) ----
    public bool ShowTank { get; set; } = true;
    public bool ShowParty { get; set; } = true;
    public bool ShowHeal { get; set; } = true;
    public bool ShowBuff { get; set; } = true;
    public bool ShowShield { get; set; } = true;
    public bool ShowUtility { get; set; } = true;

    // ---- order ----
    public bool OrderByRole { get; set; }

    /// <summary>(12/06) owner: always put me at the top (works with both orders).</summary>
    public bool MeFirst { get; set; }

    // Filled with the defaults in Normalize() (left empty here so loading a saved list does not add to the defaults).
    public List<string> RoleOrder { get; set; } = new();
    public List<string> JobOrder { get; set; } = new();

    // ---- shortcuts ----
    public KeyCombo ShortcutShow { get; set; } = new();
    public KeyCombo ShortcutLock { get; set; } = new();

    // ---- (12/17) owner: hit labels (from Damage Style, same defaults) ----
    public bool LabelsEnabled { get; set; } = true;
    public HitLabel CritLabel { get; set; } = new("Critical Hit!", 0);
    public HitLabel DirectHitLabel { get; set; } = new("Direct Hit!", 0);
    public HitLabel CritDirectHitLabel { get; set; } = new("CRITICAL DIRECT HIT!!!", 0);

    // (12/11) owner: "bake this, no more options on damage style" - labels are always pushed with spaces at 1.0x (FlyTextStyler.cs).

    /// <summary>Which kinds of numbers get a label.</summary>
    public bool LabelActions { get; set; } = true;
    public bool LabelDotsAndAutos { get; set; } = true;
    public bool LabelHealing { get; set; } = true;
    public bool LabelCraftingGathering { get; set; } = true;

    /// <summary>Whose numbers get a label.</summary>
    public bool LabelOutgoing { get; set; } = true;
    public bool LabelIncoming { get; set; } = true;
    public bool LabelPet { get; set; } = true;

    public bool CategoryOn(string category) => category switch
    {
        "tank" => this.ShowTank,
        "party" => this.ShowParty,
        "heal" => this.ShowHeal,
        "buff" => this.ShowBuff,
        "shield" => this.ShowShield,
        "utility" => this.ShowUtility,
        _ => true,
    };

    public void SetCategory(string category, bool on)
    {
        switch (category)
        {
            case "tank": this.ShowTank = on; break;
            case "party": this.ShowParty = on; break;
            case "heal": this.ShowHeal = on; break;
            case "buff": this.ShowBuff = on; break;
            case "shield": this.ShowShield = on; break;
            case "utility": this.ShowUtility = on; break;
        }
    }

    /// <summary>Same checks as the ACT version's settings loader: values in range, orders hold exactly the known items.</summary>
    public void Normalize()
    {
        this.BgOpacity = Math.Clamp(this.BgOpacity, 0, 100);
        this.IconOpacity = Math.Clamp(this.IconOpacity, 10, 100);
        this.IconSize = Math.Clamp(this.IconSize, 16, 96);
        this.Spacing = Math.Clamp(this.Spacing, 0, 40);
        this.RowSpacing = Math.Clamp(this.RowSpacing, 0, 40);
        this.ShortcutShow ??= new KeyCombo();
        this.ShortcutLock ??= new KeyCombo();
        if (!SameItems(this.RoleOrder, DefaultRoleOrder))
            this.RoleOrder = DefaultRoleOrder.ToList();
        if (!SameItems(this.JobOrder, DefaultJobOrder))
            this.JobOrder = DefaultJobOrder.ToList();
    }

    private static bool SameItems(List<string>? list, string[] known) =>
        list != null && list.Count == known.Length && list.Distinct().Count() == known.Length && list.All(known.Contains);

    public void Save() => Services.PluginInterface.SavePluginConfig(this);
}
