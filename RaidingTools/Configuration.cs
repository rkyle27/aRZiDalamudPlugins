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

/// <summary>(12/22) owner 1.2.0: "setting for each job on what skill to show on what "Show these" section the skill will show" -
/// one job's change to one built-in skill (a "replaces" chain counts as one skill: <see cref="Skill"/> = the chain's first name).
/// Only differences from the built-in list are saved; null = as the built-in list.</summary>
[Serializable]
public sealed class SkillOverride
{
    public string Job { get; set; } = string.Empty;
    public string Skill { get; set; } = string.Empty;
    public bool? Show { get; set; }
    public string? Section { get; set; }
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
    // (12/22) owner 1.2.0: these 6 are the 1.1.x boxes, kept only so old settings load; Normalize carries them over once
    // into SectionsOff (Version 2). The sections are SectionOrder / SectionsOff below.
    public bool ShowTank { get; set; } = true;
    public bool ShowParty { get; set; } = true;
    public bool ShowHeal { get; set; } = true;
    public bool ShowBuff { get; set; } = true;
    public bool ShowShield { get; set; } = true;
    public bool ShowUtility { get; set; } = true;

    // ---- (12/22) owner 1.2.0: "Show these" sections: order (top = left-most icons) and the unticked ones ----
    public List<string> SectionOrder { get; set; } = new();
    public List<string> SectionsOff { get; set; } = new();

    // (12/22) owner 1.2.0: "Skills per job" window - only the changes from the built-in list
    public List<SkillOverride> SkillOverrides { get; set; } = new();

    // ---- (12/22) owner 1.2.0: "Mudra Helper" page (same look options as Party Cooldowns, its own values) ----
    public bool MudraShowOverlay { get; set; }
    public bool MudraLocked { get; set; }
    public bool MudraPreview { get; set; }
    public int MudraPreviewLevel { get; set; } = 100;
    public bool MudraOnlyInDuty { get; set; }
    public bool MudraOnlyInCombat { get; set; }
    public int MudraPosX { get; set; } = 300;
    public int MudraPosY { get; set; } = 300;
    public int MudraBgOpacity { get; set; } = 45;
    public int MudraIconOpacity { get; set; } = 100;
    public int MudraIconSize { get; set; } = 36;
    public int MudraSpacing { get; set; } = 3;
    public int MudraRowSpacing { get; set; } = 4;

    // (12/26) owner 1.3.0: "An option to show a hud for how user ten chi jin is layout on the hotbar" (MudraPreview above = "Show test")
    public bool MudraShowLayout { get; set; }
    public bool MudraCrosshotbar { get; set; }   // false = Hotbar, true = Crosshotbar

    // Which mudra is in which box: 1 = Ten, 2 = Chi, 3 = Jin, 0 = empty. Hotbar: left to right; crosshotbar: left, top, right,
    // bottom. The keybind text belongs to the box, not to the mudra (like the game's hotbar). Filled in Normalize().
    public List<int> MudraHotbarBoxes { get; set; } = new();
    public List<string> MudraHotbarKeys { get; set; } = new();
    public List<int> MudraCrossBoxes { get; set; } = new();

    /// <summary>(12/22) owner 1.2.0: levels in the Mudra Helper's preview level box (the levels where a new Ninjutsu
    /// comes, then every 10).</summary>
    public static readonly int[] MudraPreviewLevels = { 30, 35, 45, 50, 60, 70, 80, 90, 100 };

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

    // (12/22) owner 1.2.0: a section's box in "Show these" (the sections replace the 6 old boxes)
    public bool CategoryOn(string category) => !this.SectionsOff.Contains(category);

    public void SetCategory(string category, bool on)
    {
        this.SectionsOff.Remove(category);
        if (!on)
            this.SectionsOff.Add(category);
    }

    /// <summary>(12/22) owner 1.2.0: this job's saved change to a skill (group = the chain's first name), or null.</summary>
    public SkillOverride? OverrideFor(string job, string group)
    {
        foreach (var o in this.SkillOverrides)
        {
            if (o.Job == job && o.Skill == group)
                return o;
        }

        return null;
    }

    /// <summary>(12/22) owner 1.2.0: the section a job's skill is shown in (its own choice, else the built-in list's).</summary>
    public string SectionOf(string job, Skill s) => this.OverrideFor(job, s.Group)?.Section ?? s.Category;

    /// <summary>(12/22) owner 1.2.0: whether a job's skill is ticked (its own choice, else the built-in list's "off").</summary>
    public bool SkillShown(string job, Skill s) => this.OverrideFor(job, s.Group)?.Show ?? !s.DefaultOff;

    /// <summary>(12/22) owner 1.2.0: saves a job's choice for a skill; a value equal to the built-in list is not kept.</summary>
    public void SetOverride(string job, Skill s, bool show, string section)
    {
        var o = this.OverrideFor(job, s.Group);
        if (o == null)
        {
            o = new SkillOverride { Job = job, Skill = s.Group };
            this.SkillOverrides.Add(o);
        }

        o.Show = show == !s.DefaultOff ? null : show;
        o.Section = section == s.Category ? null : section;
        if (o.Show == null && o.Section == null)
            this.SkillOverrides.Remove(o);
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

        // (12/22) owner 1.2.0: the old 6 boxes carried over once: utility -> Role Actions, party -> Party mitigation,
        // heal -> Healer cooldowns, buff -> Party buffs, tank -> Tank Invulns + Tank Mitigations + Personal mitigation,
        // shield -> Personal mitigation (on if tank or shield was on); AST Draw / DNC Standard Step on.
        this.SectionsOff ??= new List<string>();
        if (this.Version < 2)
        {
            var off = new List<string>();
            if (!this.ShowTank)
            {
                off.Add("invuln");
                off.Add("tankmit");
            }

            if (!this.ShowTank && !this.ShowShield)
                off.Add("personal");
            if (!this.ShowParty)
                off.Add("partymit");
            if (!this.ShowHeal)
                off.Add("healer");
            if (!this.ShowBuff)
                off.Add("buff");
            if (!this.ShowUtility)
                off.Add("role");
            this.SectionsOff = off;
            this.Version = 2;
        }

        if (!SameItems(this.SectionOrder, SkillList.Categories))
            this.SectionOrder = SkillList.Categories.ToList();
        this.SectionsOff = this.SectionsOff.Where(SkillList.Categories.Contains).Distinct().ToList();
        this.SkillOverrides ??= new List<SkillOverride>();
        this.SkillOverrides = this.SkillOverrides.Where(o => o != null && !string.IsNullOrEmpty(o.Job) && !string.IsNullOrEmpty(o.Skill)).ToList();
        foreach (var o in this.SkillOverrides)
        {
            if (o.Section != null && !SkillList.Categories.Contains(o.Section))
                o.Section = null;
        }

        // (12/22) owner 1.2.0: Mudra Helper look (same ranges as Party Cooldowns)
        if (!MudraPreviewLevels.Contains(this.MudraPreviewLevel))
            this.MudraPreviewLevel = 100;
        this.MudraBgOpacity = Math.Clamp(this.MudraBgOpacity, 0, 100);
        this.MudraIconOpacity = Math.Clamp(this.MudraIconOpacity, 10, 100);
        this.MudraIconSize = Math.Clamp(this.MudraIconSize, 16, 96);
        this.MudraSpacing = Math.Clamp(this.MudraSpacing, 0, 40);
        this.MudraRowSpacing = Math.Clamp(this.MudraRowSpacing, 0, 40);

        // (12/26) owner 1.3.0: layout boxes (start: Ten, Chi, Jin; crosshotbar: Ten left, Chi top, Jin right, bottom empty; no keybinds)
        if (!Mudras.ValidBoxes(this.MudraHotbarBoxes, 3))
            this.MudraHotbarBoxes = new List<int> { Mudras.Ten, Mudras.Chi, Mudras.Jin };
        if (!Mudras.ValidBoxes(this.MudraCrossBoxes, 4))
            this.MudraCrossBoxes = new List<int> { Mudras.Ten, Mudras.Chi, Mudras.Jin, 0 };
        this.MudraHotbarKeys ??= new List<string>();
        var keys = new List<string>();
        for (var i = 0; i < 3; i++)
            keys.Add(i < this.MudraHotbarKeys.Count ? this.MudraHotbarKeys[i] ?? string.Empty : string.Empty);
        this.MudraHotbarKeys = keys;
    }

    private static bool SameItems(List<string>? list, string[] known) =>
        list != null && list.Count == known.Length && list.Distinct().Count() == known.Length && list.All(known.Contains);

    public void Save() => Services.PluginInterface.SavePluginConfig(this);
}
