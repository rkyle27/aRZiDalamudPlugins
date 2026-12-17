using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Dalamud.Bindings.ImGui;

namespace RaidingTools;

/// <summary>
/// (12/17) owner (answer 2A): on its first load (no Raiding Tools settings yet), Raiding Tools copies the owner's
/// current settings from the two old plugins' config files, which Dalamud keeps in the same pluginConfigs folder:
/// PartyCooldowns.json (all Party Cooldowns settings) and DamageStyle.json (only the hit label settings).
/// A file that is missing or can't be read is skipped (defaults are used) and noted in /xllog.
/// Read with System.Text.Json (part of .NET, no package) by property name, so Dalamud's "$type" entries don't matter.
/// </summary>
internal static class SettingsImport
{
    public static void Run(Configuration c)
    {
        var folder = Services.PluginInterface.ConfigFile.DirectoryName ?? string.Empty;
        Import(Path.Combine(folder, "PartyCooldowns.json"), r => FromPartyCooldowns(c, r));
        Import(Path.Combine(folder, "DamageStyle.json"), r => FromDamageStyle(c, r));
    }

    private static void Import(string path, Action<JsonElement> read)
    {
        try
        {
            if (!File.Exists(path))
            {
                Services.Log.Info($"Raiding Tools: no old settings file {Path.GetFileName(path)}; defaults are used.");
                return;
            }

            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("not a settings object");
            read(doc.RootElement);
            Services.Log.Info($"Raiding Tools: settings copied from {Path.GetFileName(path)}.");
        }
        catch (Exception ex)
        {
            Services.Log.Warning(ex, $"Raiding Tools: could not read the old settings file {Path.GetFileName(path)}; defaults are used.");
        }
    }

    private static void FromPartyCooldowns(Configuration c, JsonElement r)
    {
        Bool(r, "ShowOverlay", v => c.ShowOverlay = v);
        Bool(r, "Locked", v => c.Locked = v);
        Bool(r, "TestParty", v => c.TestParty = v);
        Bool(r, "OnlyInDuty", v => c.OnlyInDuty = v);
        Bool(r, "OnlyInCombat", v => c.OnlyInCombat = v);
        Int(r, "PosX", v => c.PosX = v);
        Int(r, "PosY", v => c.PosY = v);
        Int(r, "BgOpacity", v => c.BgOpacity = v);
        Int(r, "IconOpacity", v => c.IconOpacity = v);
        Int(r, "IconSize", v => c.IconSize = v);
        Int(r, "Spacing", v => c.Spacing = v);
        Int(r, "RowSpacing", v => c.RowSpacing = v);
        Bool(r, "ShowTank", v => c.ShowTank = v);
        Bool(r, "ShowParty", v => c.ShowParty = v);
        Bool(r, "ShowHeal", v => c.ShowHeal = v);
        Bool(r, "ShowBuff", v => c.ShowBuff = v);
        Bool(r, "ShowShield", v => c.ShowShield = v);
        Bool(r, "ShowUtility", v => c.ShowUtility = v);
        Bool(r, "OrderByRole", v => c.OrderByRole = v);
        Bool(r, "MeFirst", v => c.MeFirst = v);
        StringList(r, "RoleOrder", v => c.RoleOrder = v);
        StringList(r, "JobOrder", v => c.JobOrder = v);
        Combo(r, "ShortcutShow", c.ShortcutShow);
        Combo(r, "ShortcutLock", c.ShortcutLock);
    }

    private static void FromDamageStyle(Configuration c, JsonElement r)
    {
        Bool(r, "LabelsEnabled", v => c.LabelsEnabled = v);
        Label(r, "CritLabel", c.CritLabel);
        Label(r, "DirectHitLabel", c.DirectHitLabel);
        Label(r, "CritDirectHitLabel", c.CritDirectHitLabel);
        Bool(r, "LabelActions", v => c.LabelActions = v);
        Bool(r, "LabelDotsAndAutos", v => c.LabelDotsAndAutos = v);
        Bool(r, "LabelHealing", v => c.LabelHealing = v);
        Bool(r, "LabelCraftingGathering", v => c.LabelCraftingGathering = v);
        Bool(r, "LabelOutgoing", v => c.LabelOutgoing = v);
        Bool(r, "LabelIncoming", v => c.LabelIncoming = v);
        Bool(r, "LabelPet", v => c.LabelPet = v);
    }

    // ---------------- readers (a value that is not there or has the wrong type is left at its default) ----------------

    private static void Bool(JsonElement r, string name, Action<bool> set)
    {
        if (r.TryGetProperty(name, out var e) && (e.ValueKind == JsonValueKind.True || e.ValueKind == JsonValueKind.False))
            set(e.GetBoolean());
    }

    private static void Int(JsonElement r, string name, Action<int> set)
    {
        if (r.TryGetProperty(name, out var e) && e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var v))
            set(v);
    }

    private static void StringList(JsonElement r, string name, Action<List<string>> set)
    {
        if (!r.TryGetProperty(name, out var e))
            return;
        if (e.ValueKind == JsonValueKind.Object && e.TryGetProperty("$values", out var values))
            e = values;
        if (e.ValueKind != JsonValueKind.Array)
            return;
        var list = new List<string>();
        foreach (var item in e.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
                list.Add(item.GetString() ?? string.Empty);
        }

        set(list);
    }

    private static void Combo(JsonElement r, string name, KeyCombo combo)
    {
        if (!r.TryGetProperty(name, out var e) || e.ValueKind != JsonValueKind.Object)
            return;
        if (e.TryGetProperty("Key", out var k))
        {
            if (k.ValueKind == JsonValueKind.Number && k.TryGetInt32(out var n))
                combo.Key = (ImGuiKey)n;
            else if (k.ValueKind == JsonValueKind.String && Enum.TryParse<ImGuiKey>(k.GetString(), out var key))
                combo.Key = key;
        }

        Bool(e, "Ctrl", v => combo.Ctrl = v);
        Bool(e, "Alt", v => combo.Alt = v);
        Bool(e, "Shift", v => combo.Shift = v);
    }

    private static void Label(JsonElement r, string name, HitLabel label)
    {
        if (!r.TryGetProperty(name, out var e) || e.ValueKind != JsonValueKind.Object)
            return;
        if (e.TryGetProperty("Text", out var t) && t.ValueKind == JsonValueKind.String)
            label.Text = t.GetString() ?? string.Empty;
        Bool(e, "OwnColor", v => label.OwnColor = v);
        if (e.TryGetProperty("ColorRow", out var row) && row.ValueKind == JsonValueKind.Number && row.TryGetUInt16(out var rv))
            label.ColorRow = rv;
    }
}
