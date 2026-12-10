using System;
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

/// <summary>
/// (12/10) owner: "A& B as options so i can test which ever works" - where the crit / direct hit label line sits.
/// (12/10) owner: "A didnt worked so remove that" - A removed in v0.3.4. Push with spaces is now 1, so a saved A (1)
/// becomes Push with spaces; any other saved value that is not Game default is treated as Push with spaces too.
/// </summary>
public enum LabelPosition
{
    /// <summary>The game's own place (as before v0.3.3).</summary>
    GameDefault = 0,

    /// <summary>Spaces are put in front of the label line when it is made (FlyTextStyler.cs).</summary>
    PushWithSpaces = 1,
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

    /// <summary>(12/10) owner: label line lined up with the end of the number; default Push with spaces (v0.3.4).</summary>
    public LabelPosition LabelPositionMode { get; set; } = LabelPosition.PushWithSpaces;

    /// <summary>(12/10) owner: "Go + slider" - how much Push with spaces pushes; 2.0 = "Double the spaces it uses".</summary>
    public float LabelPushAmount { get; set; } = 2f;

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

    // ---- Positionals (owner chose A, 12/06): all off by default ----
    public bool PositionalHitColorEnabled { get; set; }
    public bool PositionalMissColorEnabled { get; set; }
    public Vector4 PositionalHitColor { get; set; } = new(0.2f, 1f, 0.2f, 1f);
    public Vector4 PositionalMissColor { get; set; } = new(0.6f, 0.6f, 0.6f, 1f);
    public bool PositionalHitTextEnabled { get; set; }
    public bool PositionalMissTextEnabled { get; set; }
    public HitLabel PositionalHitText { get; set; } = new("Positional!", 0);
    public HitLabel PositionalMissText { get; set; } = new("Missed positional", 0);
    public bool PositionalHitSoundEnabled { get; set; }
    public bool PositionalMissSoundEnabled { get; set; }
    public int PositionalHitSound { get; set; } = 1;
    public int PositionalMissSound { get; set; } = 7;
    public bool PositionalReportEnabled { get; set; }

    public void Save() => Services.PluginInterface.SavePluginConfig(this);
}
