using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.ClientState.Objects.Types;
using FFXIVClientStructs.FFXIV.Component.GUI;
using LuminaAction = Lumina.Excel.Sheets.Action;

namespace DamageStyle;

/// <summary>
/// (12/06) Colors the target and focus target cast bars by the damage type of the action being cast
/// (DamageInfo-style feature, written new for this plugin). Turned off by default.
/// </summary>
public sealed unsafe class CastBars : IDisposable
{
    private const string TargetInfo = "_TargetInfo";
    private const string TargetInfoCastBar = "_TargetInfoCastBar";
    private const string FocusTargetInfo = "_FocusTargetInfo";

    // Image node ids of the cast gauge and its background in each addon.
    private static readonly Dictionary<string, (uint Gauge, uint Bg)> Nodes = new()
    {
        [TargetInfo] = (13, 15),
        [TargetInfoCastBar] = (5, 7),
        [FocusTargetInfo] = (6, 8),
    };

    private readonly Configuration config;
    private readonly Dictionary<uint, DamageKind> actionKinds = new();

    public CastBars(Configuration config)
    {
        this.config = config;

        // The game's Action sheet says the attack type of every action.
        foreach (var row in Services.DataManager.GetExcelSheet<LuminaAction>())
        {
            var kind = row.AttackType.RowId switch
            {
                1 or 2 or 3 or 4 => DamageKind.Physical, // slashing, piercing, blunt, shot
                5 => DamageKind.Magic,
                0 => DamageKind.None,
                _ => DamageKind.Darkness,
            };
            if (kind != DamageKind.None)
                this.actionKinds[row.RowId] = kind;
        }

        Services.AddonLifecycle.RegisterListener(AddonEvent.PreRequestedUpdate, new[] { TargetInfo, TargetInfoCastBar }, this.OnTargetInfo);
        Services.AddonLifecycle.RegisterListener(AddonEvent.PreRequestedUpdate, FocusTargetInfo, this.OnFocusTargetInfo);
    }

    public void Dispose()
    {
        Services.AddonLifecycle.UnregisterListener(this.OnTargetInfo, this.OnFocusTargetInfo);
        this.ResetAll();
    }

    /// <summary>Puts all three cast bars back to the game's own colors.</summary>
    public void ResetAll()
    {
        foreach (var name in Nodes.Keys)
            Paint(name, Vector4.One, Vector4.One);
    }

    private void OnTargetInfo(AddonEvent type, AddonArgs args)
    {
        if (!this.config.TargetCastBarColorEnabled)
            return;
        this.Color(args.AddonName, Services.TargetManager.Target);
    }

    private void OnFocusTargetInfo(AddonEvent type, AddonArgs args)
    {
        if (!this.config.FocusCastBarColorEnabled)
            return;
        this.Color(FocusTargetInfo, Services.TargetManager.FocusTarget);
    }

    private void Color(string addonName, IGameObject? target)
    {
        try
        {
            if (target is not IBattleChara chara)
                return;

            if (!this.actionKinds.TryGetValue(chara.CastActionId, out var kind))
            {
                Paint(addonName, Vector4.One, Vector4.One);
                return;
            }

            var (gauge, bg) = kind switch
            {
                DamageKind.Physical => (this.config.PhysicalCastColor, this.config.PhysicalCastBgColor),
                DamageKind.Magic => (this.config.MagicCastColor, this.config.MagicCastBgColor),
                _ => (this.config.DarknessCastColor, this.config.DarknessCastBgColor),
            };
            Paint(addonName, gauge, bg);
        }
        catch (Exception ex)
        {
            Services.Log.Error(ex, "Damage Style: cast bar error.");
        }
    }

    private static void Paint(string addonName, Vector4 gaugeColor, Vector4 bgColor)
    {
        if (!Nodes.TryGetValue(addonName, out var ids))
            return;

        var addon = (AtkUnitBase*)Services.GameGui.GetAddonByName(addonName).Address;
        if (addon == null)
            return;

        SetColor(addon->GetImageNodeById(ids.Gauge), gaugeColor);
        SetColor(addon->GetImageNodeById(ids.Bg), bgColor);
    }

    private static void SetColor(AtkImageNode* node, Vector4 c)
    {
        if (node == null)
            return;
        node->AtkResNode.Color.R = (byte)(Math.Clamp(c.X, 0f, 1f) * 255);
        node->AtkResNode.Color.G = (byte)(Math.Clamp(c.Y, 0f, 1f) * 255);
        node->AtkResNode.Color.B = (byte)(Math.Clamp(c.Z, 0f, 1f) * 255);
        node->AtkResNode.Color.A = (byte)(Math.Clamp(c.W, 0f, 1f) * 255);
    }
}
