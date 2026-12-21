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

/// <summary>(12/22) owner: Party Cooldowns "Setting section for window location per levels" (50, 60, 70, 80, 90, 100, 110) - one saved overlay
/// position per level slot.</summary>
[Serializable]
public sealed class LevelPos
{
    public int Level { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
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

    // (12/22) owner: window position per level 50, 60, 70, 80, 90, 100, 110 ("80 so all 71-80 will use 80 position and so on").
    // PosX / PosY above are only the start value of all 7 slots on the first load of 1.1.0 (see Normalize).
    public static readonly int[] PositionLevels = { 50, 60, 70, 80, 90, 100, 110 };
    public List<LevelPos> LevelPositions { get; set; } = new();

    // (12/22) owner: "Preview with job selection to be able to check different jobs" - the test party's level and 8 jobs.
    public static readonly uint[] DefaultPreviewJobs = { 19, 32, 24, 40, 20, 39, 23, 27 };
    public int PreviewLevel { get; set; } = 100;
    public List<uint> PreviewJobs { get; set; } = new();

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

    // ---- (12/22) owner: "Ready" page ----
    // When to check
    public bool ReadyOnReadyCheck { get; set; } = true;
    public bool ReadyOnCountdown { get; set; } = true;
    public bool ReadyOnInstanceLoad { get; set; } = true;

    // What to check
    public bool ReadyTankStance { get; set; } = true;
    public bool ReadyKardia { get; set; } = true;
    public bool ReadyDancePartner { get; set; } = true;
    public bool ReadyFood { get; set; } = true;

    /// <summary>Header line above the name list, and its sound: 0 = none, 1..16 = &lt;se.1&gt;..&lt;se.16&gt;.</summary>
    public string ReadyHeader { get; set; } = "Not ready:";
    public int ReadySound { get; set; }

    /// <summary>(12/22) owner: level slot used for a level: 50 and below = 50, 51-60 = 60, ..., 71-80 = 80, ..., 101-110 = 110.</summary>
    public static int SlotFor(int level)
    {
        if (level <= 50)
            return 50;
        return Math.Min(110, ((level + 9) / 10) * 10);
    }

    /// <summary>(12/22) owner: the saved position of a level slot.</summary>
    public LevelPos PositionFor(int slot)
    {
        foreach (var p in this.LevelPositions)
        {
            if (p.Level == slot)
                return p;
        }

        return this.LevelPositions[this.LevelPositions.Count - 1];
    }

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

        // (12/22) owner: the 7 level slots; a missing slot (first load of 1.1.0) starts at the old PosX / PosY.
        this.LevelPositions ??= new List<LevelPos>();
        var slots = new List<LevelPos>();
        foreach (var lv in PositionLevels)
        {
            var have = this.LevelPositions.FirstOrDefault(p => p != null && p.Level == lv);
            slots.Add(have ?? new LevelPos { Level = lv, X = this.PosX, Y = this.PosY });
        }

        this.LevelPositions = slots;

        // (12/22) owner: preview level / jobs (start = level 100 and the test party's jobs)
        if (!PositionLevels.Contains(this.PreviewLevel))
            this.PreviewLevel = 100;
        this.PreviewJobs ??= new List<uint>();
        var jobs = new List<uint>();
        for (var i = 0; i < DefaultPreviewJobs.Length; i++)
        {
            var j = i < this.PreviewJobs.Count ? this.PreviewJobs[i] : 0;
            jobs.Add(DefaultJobOrder.Contains(Jobs.AbbrOf(j)) ? j : DefaultPreviewJobs[i]);
        }

        this.PreviewJobs = jobs;
        this.ReadyHeader ??= string.Empty;
        this.ReadySound = Math.Clamp(this.ReadySound, 0, 16);
    }

    private static bool SameItems(List<string>? list, string[] known) =>
        list != null && list.Count == known.Length && list.Distinct().Count() == known.Length && list.All(known.Contains);

    public void Save() => Services.PluginInterface.SavePluginConfig(this);
}
