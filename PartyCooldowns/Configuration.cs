using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Dalamud.Configuration;

namespace PartyCooldowns;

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

/// <summary>(12/06) All settings, saved by Dalamud. Same settings as the ACT version's tab.</summary>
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
