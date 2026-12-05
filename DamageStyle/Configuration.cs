using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Configuration;

namespace DamageStyle;

/// <summary>(12/06) One crit / direct hit label: its text and (optionally) its own color.</summary>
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

/// <summary>(12/06) All settings, saved by Dalamud.</summary>
[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    // ---- Crit / direct hit labels (owner's new feature, 12/06) ----
    public bool LabelsEnabled { get; set; } = true;
    public HitLabel CritLabel { get; set; } = new("Critical Hit!", 0);
    public HitLabel DirectHitLabel { get; set; } = new("Direct Hit!", 0);
    public HitLabel CritDirectHitLabel { get; set; } = new("CRITICAL DIRECT HIT!!!", 0);

    /// <summary>Which kinds of numbers get a label.</summary>
    public bool LabelActions { get; set; } = true;
    public bool LabelDotsAndAutos { get; set; } = true;
    public bool LabelHealing { get; set; } = true;
    public bool LabelCraftingGathering { get; set; } = true;

    /// <summary>Whose numbers get a label.</summary>
    public bool LabelOutgoing { get; set; } = true;
    public bool LabelIncoming { get; set; } = true;
    public bool LabelPet { get; set; } = true;

    // ---- Damage type colors (DamageInfo-style) ----
    public bool OutgoingColorEnabled { get; set; } = true;
    public bool IncomingColorEnabled { get; set; } = true;
    public bool PetColorEnabled { get; set; } = true;
    public Vector4 PhysicalColor { get; set; } = new(1, 0, 0, 1);
    public Vector4 MagicColor { get; set; } = new(0, 0, 1, 1);
    public Vector4 DarknessColor { get; set; } = new(1, 0, 1, 1);
    public bool HideDamageTypeIcon { get; set; }

    // ---- Source text ("from <name>") and action names (DamageInfo-style) ----
    public bool SourceTextIncoming { get; set; }
    public bool SourceTextPet { get; set; }
    public bool SourceTextHealing { get; set; }
    public bool ActionNameOutgoing { get; set; } = true;
    public bool ActionNameIncoming { get; set; } = true;
    public bool ActionNamePet { get; set; } = true;
    public bool ActionNameHealing { get; set; } = true;

    // ---- Cast bar colors (DamageInfo-style) ----
    public bool TargetCastBarColorEnabled { get; set; }
    public bool FocusCastBarColorEnabled { get; set; }
    public Vector4 PhysicalCastColor { get; set; } = new(1, 0, 0, 1);
    public Vector4 MagicCastColor { get; set; } = new(0, 0, 1, 1);
    public Vector4 DarknessCastColor { get; set; } = new(1, 0, 1, 1);
    public Vector4 PhysicalCastBgColor { get; set; } = new(1, 1, 1, 1);
    public Vector4 MagicCastBgColor { get; set; } = new(1, 1, 1, 1);
    public Vector4 DarknessCastBgColor { get; set; } = new(1, 1, 1, 1);

    // ---- Damage fonts (owner: like the "Damage Fonts" Penumbra mod) ----
    public bool FontsEnabled { get; set; }

    /// <summary>Folder (inside the plugin's config folder) holding the imported font mod.</summary>
    public string FontModFolder { get; set; } = string.Empty;

    /// <summary>Chosen options per option group of the imported font mod: group name -> option names.</summary>
    public Dictionary<string, List<string>> FontSelections { get; set; } = new();

    public void Save() => Services.PluginInterface.SavePluginConfig(this);
}
