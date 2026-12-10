using System;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Dalamud.Game;
using Dalamud.Game.Gui.FlyText;
using Dalamud.Game.Text.SeStringHandling;
using Dalamud.Game.Text.SeStringHandling.Payloads;

namespace DamageStyle;

/// <summary>Physical / magic / darkness, as the game marks it with the damage type icon.</summary>
public enum DamageKind
{
    None,
    Physical,
    Magic,
    Darkness,
}

/// <summary>
/// (12/06) Changes every fly text as the game creates it:
/// crit / direct hit labels (owner's new feature), damage type colors, source text, action names and the
/// damage type icon (DamageInfo-style features, written new for this plugin).
/// </summary>
public sealed class FlyTextStyler : IDisposable
{
    // The game's damage type icons on damage numbers.
    private const uint IconPhysical = 60011;
    private const uint IconMagic = 60012;
    private const uint IconDarkness = 60013;

    private readonly Configuration config;
    private readonly HitLog hitLog;
    private readonly Positionals positionals;

    public FlyTextStyler(Configuration config, HitLog hitLog, Positionals positionals)
    {
        this.config = config;
        this.hitLog = hitLog;
        this.positionals = positionals;
        Services.FlyTextGui.FlyTextCreated += this.OnFlyTextCreated;
    }

    public void Dispose()
    {
        Services.FlyTextGui.FlyTextCreated -= this.OnFlyTextCreated;
    }

    /// <summary>Which label a fly text kind gets: 0 none, 1 crit, 2 direct hit, 3 crit + direct hit.</summary>
    public static int HitLevel(FlyTextKind kind) => kind switch
    {
        FlyTextKind.AutoAttackOrDotCrit or FlyTextKind.DamageCrit or FlyTextKind.HealingCrit
            or FlyTextKind.CraftingQualityCrit or FlyTextKind.CollectabilityCrit or FlyTextKind.CriticalHit4 => 1,
        FlyTextKind.AutoAttackOrDotDh or FlyTextKind.DamageDh or FlyTextKind.CraftingQualityDh => 2,
        FlyTextKind.AutoAttackOrDotCritDh or FlyTextKind.DamageCritDh or FlyTextKind.CraftingQualityCritDh => 3,
        _ => 0,
    };

    private enum Group
    {
        Other,
        Actions,
        DotsAndAutos,
        Healing,
        CraftingGathering,
    }

    private static Group GroupOf(FlyTextKind kind) => kind switch
    {
        FlyTextKind.Damage or FlyTextKind.DamageDh or FlyTextKind.DamageCrit or FlyTextKind.DamageCritDh
            or FlyTextKind.CriticalHit4 => Group.Actions,
        FlyTextKind.AutoAttackOrDot or FlyTextKind.AutoAttackOrDotDh or FlyTextKind.AutoAttackOrDotCrit
            or FlyTextKind.AutoAttackOrDotCritDh => Group.DotsAndAutos,
        FlyTextKind.Healing or FlyTextKind.HealingCrit => Group.Healing,
        FlyTextKind.CraftingQuality or FlyTextKind.CraftingQualityDh or FlyTextKind.CraftingQualityCrit
            or FlyTextKind.CraftingQualityCritDh or FlyTextKind.Collectability or FlyTextKind.CollectabilityCrit
            => Group.CraftingGathering,
        _ => Group.Other,
    };

    private static DamageKind KindOfIcon(uint icon) => icon switch
    {
        IconPhysical => DamageKind.Physical,
        IconMagic => DamageKind.Magic,
        IconDarkness => DamageKind.Darkness,
        _ => DamageKind.None,
    };

    private void OnFlyTextCreated(
        ref FlyTextKind kind,
        ref int val1,
        ref int val2,
        ref SeString text1,
        ref SeString text2,
        ref uint color,
        ref uint icon,
        ref uint damageTypeIcon,
        ref float yOffset,
        ref bool handled)
    {
        try
        {
            var group = GroupOf(kind);
            if (group == Group.Other)
                return;

            // Who dealt it and to whom (if the screen log hook is working).
            var known = this.hitLog.TryTake(kind, val1, out var info);
            var me = Services.ObjectTable.LocalPlayer?.EntityId ?? 0;
            var isHeal = group == Group.Healing;
            var fromMe = known && me != 0 && info.SourceId == me;
            var toMe = known && me != 0 && info.TargetId == me;
            var fromPet = known && !fromMe && IsMyPet(info.SourceId, me);
            var incoming = known && !fromMe && !fromPet && toMe;
            var outgoing = known && fromMe && !toMe;

            // ---- 1. damage type color ----
            var dmgKind = KindOfIcon(damageTypeIcon);
            if (!isHeal && dmgKind != DamageKind.None)
            {
                if ((outgoing && this.config.OutgoingColorEnabled)
                    || (incoming && this.config.IncomingColorEnabled)
                    || (fromPet && this.config.PetColorEnabled))
                {
                    color = ImGui.GetColorU32(this.DamageColor(dmgKind));
                }
            }

            // ---- 1b. positional hit / miss (my own damage only) ----
            var positional = PositionalResult.None;
            if (fromMe && !isHeal && group == Group.Actions)
                positional = this.positionals.Take(info.ActionId, info.TargetId, val1);
            if (positional == PositionalResult.Hit && this.config.PositionalHitColorEnabled)
                color = ImGui.GetColorU32(this.config.PositionalHitColor);
            else if (positional == PositionalResult.Miss && this.config.PositionalMissColorEnabled)
                color = ImGui.GetColorU32(this.config.PositionalMissColor);

            // ---- 2. action name (text1) ----
            if (known)
            {
                var hideName = (isHeal && !this.config.ActionNameHealing)
                               || (!isHeal && outgoing && !this.config.ActionNameOutgoing)
                               || (!isHeal && incoming && !this.config.ActionNameIncoming)
                               || (!isHeal && fromPet && !this.config.ActionNamePet);
                if (hideName)
                    text1 = new SeString();
            }

            // ---- 3. subtitle (text2): crit / direct hit label, then "from <name>", then what the game had ----
            var parts = new List<Payload>();

            if (positional == PositionalResult.Hit && this.config.PositionalHitTextEnabled)
                AddLabel(parts, this.config.PositionalHitText);
            else if (positional == PositionalResult.Miss && this.config.PositionalMissTextEnabled)
                AddLabel(parts, this.config.PositionalMissText);

            var level = HitLevel(kind);
            var labelAdded = false; // (12/10) owner: Push with spaces needs to know a label was added
            if (level > 0 && this.config.LabelsEnabled && this.LabelGroupOn(group) && this.LabelWhoOn(group, known, outgoing, incoming, fromPet, isHeal, fromMe, toMe))
            {
                var label = level switch
                {
                    1 => this.config.CritLabel,
                    2 => this.config.DirectHitLabel,
                    _ => this.config.CritDirectHitLabel,
                };
                if (parts.Count > 0 && !string.IsNullOrEmpty(label.Text))
                    parts.Add(new TextPayload(" "));
                AddLabel(parts, label);
                labelAdded = !string.IsNullOrEmpty(label.Text); // (12/10) owner: Push with spaces
            }

            if (known && info.SourceId != 0)
            {
                var wantSource = (isHeal && this.config.SourceTextHealing && !fromMe)
                                 || (!isHeal && incoming && this.config.SourceTextIncoming)
                                 || (!isHeal && fromPet && this.config.SourceTextPet);
                if (wantSource)
                {
                    var name = Services.ObjectTable.SearchByEntityId(info.SourceId)?.Name;
                    if (name != null && name.Payloads.Count > 0)
                    {
                        if (parts.Count > 0)
                            parts.Add(new TextPayload(" "));
                        AddFrom(parts, name);
                    }
                }
            }

            if (parts.Count > 0)
            {
                if (text2 != null && text2.Payloads.Count > 0)
                {
                    parts.Add(new TextPayload(" "));
                    parts.AddRange(text2.Payloads);
                }

                text2 = new SeString(parts);

                // (12/10) owner: "Push with spaces": spaces in front of the whole label line so its end lands near the end
                // of the number. (12/10) owner: any saved value other than Game default = Push with spaces (A removed).
                if (labelAdded && this.config.LabelPositionMode != LabelPosition.GameDefault)
                {
                    var spaces = PushSpaces(NumberAsShown(val1, level), text2.TextValue, level, this.config.LabelPushAmount);
                    if (spaces > 0)
                    {
                        parts.Insert(0, new TextPayload(new string(' ', spaces)));
                        text2 = new SeString(parts);
                    }
                }
            }

            // ---- 4. damage type icon ----
            if (this.config.HideDamageTypeIcon)
                damageTypeIcon = 0;
        }
        catch (Exception ex)
        {
            Services.Log.Error(ex, "Damage Style: fly text error.");
        }
    }

    // ---- (12/10) owner: label position "Push with spaces" ----
    // Works only from the strings (no game nodes). Width table: ESTIMATED widths in pixels at the game's normal fly
    // text size (100% UI); they are not read from the game, so it can be a few pixels off (owner accepted this).
    // It assumes the number and the label line start at the same left edge and can only push the line to the right.
    //   number line (big number font): digit 18, "!" 8, space / "," / "." 7
    //   (12/10) owner: "Specially on crit and crit direct hi, the numbers are actually shown bigger than normal size"
    //   -> crit and crit + direct hit numbers are counted CritNumberScale (1.5, estimate) times bigger.
    //   label line (small font): space 5; narrow ("!" "." "," "'" ":" ";" "|" "i" "l" "I" "j") 4; digit 9;
    //                            uppercase 11; lowercase 8; full-width (Japanese etc., code point >= U+3000) 16; other 8
    //   (12/10) owner: "Double the spaces it uses" + "Go + slider" -> the space count is multiplied by the
    //   "Push amount" slider (LabelPushAmount, default 2.0 = double).
    //   (12/10) owner: "remove that rule" - the old "label wider than its number gets no spaces" rule is gone; a line
    //   gets 0 only when it is still wider after the bigger crit sizes (spaces can't push a line to the left).
    private const float NumDigit = 18f;
    private const float NumBang = 8f;
    private const float NumOther = 7f;
    private const float CritNumberScale = 1.5f;
    private const float LabelSpace = 5f;
    private const float LabelNarrow = 4f;
    private const float LabelDigit = 9f;
    private const float LabelUpper = 11f;
    private const float LabelLower = 8f;
    private const float LabelWide = 16f;
    private const float LabelOther = 8f;

    /// <summary>The number as the game shows it: "!" after a critical, "!!" after a critical direct hit.</summary>
    private static string NumberAsShown(int value, int level) => value.ToString() + (level switch
    {
        1 => "!",
        3 => "!!",
        _ => string.Empty,
    });

    private static int PushSpaces(string number, string line, int level, float amount)
    {
        var numberWidth = 0f;
        foreach (var ch in number)
            numberWidth += ch is >= '0' and <= '9' ? NumDigit : ch == '!' ? NumBang : NumOther;
        if (level == 1 || level == 3)
            numberWidth *= CritNumberScale; // (12/10) owner: crit / crit + direct hit numbers are shown bigger

        var lineWidth = 0f;
        foreach (var ch in line)
            lineWidth += LabelCharWidth(ch);

        var spaces = (int)MathF.Round((numberWidth - lineWidth) / LabelSpace * amount); // (12/10) owner: x Push amount
        return spaces > 0 ? spaces : 0;
    }

    private static float LabelCharWidth(char ch)
    {
        if (ch == ' ')
            return LabelSpace;
        if ("!.,':;|iljI".IndexOf(ch) >= 0)
            return LabelNarrow;
        if (ch is >= '0' and <= '9')
            return LabelDigit;
        if (ch >= '\u3000')
            return LabelWide;
        if (char.IsUpper(ch))
            return LabelUpper;
        if (char.IsLower(ch))
            return LabelLower;
        return LabelOther;
    }

    private bool LabelGroupOn(Group group) => group switch
    {
        Group.Actions => this.config.LabelActions,
        Group.DotsAndAutos => this.config.LabelDotsAndAutos,
        Group.Healing => this.config.LabelHealing,
        Group.CraftingGathering => this.config.LabelCraftingGathering,
        _ => false,
    };

    // Crafting / gathering numbers have no "who": always labeled. For other numbers where we can't tell who
    // dealt them (e.g. the hook is off), the label shows only if all three "For numbers from" boxes are ticked,
    // so an unticked box is never ignored. (12/06, review fix)
    private bool LabelWhoOn(Group group, bool known, bool outgoing, bool incoming, bool fromPet, bool isHeal, bool fromMe, bool toMe)
    {
        if (group == Group.CraftingGathering)
            return true;
        if (!known)
            return this.config.LabelOutgoing && this.config.LabelIncoming && this.config.LabelPet;
        if (fromPet)
            return this.config.LabelPet;
        if (isHeal)
            return (fromMe && this.config.LabelOutgoing) || (!fromMe && toMe && this.config.LabelIncoming) || (!fromMe && !toMe);
        if (outgoing)
            return this.config.LabelOutgoing;
        if (incoming)
            return this.config.LabelIncoming;
        return true;
    }

    private static void AddLabel(List<Payload> parts, HitLabel label)
    {
        if (string.IsNullOrEmpty(label.Text))
            return;
        if (label.OwnColor && label.ColorRow != 0)
        {
            parts.Add(new UIForegroundPayload(label.ColorRow));
            parts.Add(new TextPayload(label.Text));
            parts.Add(UIForegroundPayload.UIForegroundOff);
        }
        else
        {
            parts.Add(new TextPayload(label.Text));
        }
    }

    private static void AddFrom(List<Payload> parts, SeString name)
    {
        switch (Services.ClientState.ClientLanguage)
        {
            case ClientLanguage.Japanese:
                parts.AddRange(name.Payloads);
                parts.Add(new TextPayload("から"));
                break;
            case ClientLanguage.German:
                parts.Add(new TextPayload("von "));
                parts.AddRange(name.Payloads);
                break;
            case ClientLanguage.French:
                parts.Add(new TextPayload("de "));
                parts.AddRange(name.Payloads);
                break;
            default:
                parts.Add(new TextPayload("from "));
                parts.AddRange(name.Payloads);
                break;
        }
    }

    private System.Numerics.Vector4 DamageColor(DamageKind kind) => kind switch
    {
        DamageKind.Physical => this.config.PhysicalColor,
        DamageKind.Magic => this.config.MagicColor,
        _ => this.config.DarknessColor,
    };

    private static bool IsMyPet(uint sourceId, uint me)
    {
        if (sourceId == 0 || me == 0)
            return false;
        var obj = Services.ObjectTable.SearchByEntityId(sourceId);
        return obj != null && obj.OwnerId == me;
    }
}
