using System;
using System.Collections.Generic;
using Dalamud.Game;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Lumina.Data.Files;
using ActionSheet = Lumina.Excel.Sheets.Action;

namespace PartyCooldowns;

/// <summary>
/// (12/06) Icons from the game's own files (no internet): job icons (62100 + ClassJob id) and action icons
/// (the Action sheet's Icon). The grey "used" picture is made once per icon from the game's icon file.
/// Action names (English, for the skill list's name match) come from the Action sheet too.
/// </summary>
public sealed class Icons : IDisposable
{
    public const uint JobIconBase = 62100;

    private readonly object gate = new();
    private readonly Dictionary<uint, uint> actionIcons = new();
    private readonly Dictionary<uint, string> actionNames = new();
    private readonly Dictionary<uint, IDalamudTextureWrap?> greys = new();

    public void Dispose()
    {
        lock (this.gate)
        {
            foreach (var g in this.greys.Values)
                g?.Dispose();
            this.greys.Clear();
        }
    }

    public static uint JobIcon(uint job) => JobIconBase + job;

    /// <summary>The game icon id of an action, 0 if unknown.</summary>
    public uint ActionIcon(uint actionId)
    {
        lock (this.gate)
        {
            if (this.actionIcons.TryGetValue(actionId, out var icon))
                return icon;
            icon = 0;
            try
            {
                var sheet = Services.DataManager.GetExcelSheet<ActionSheet>();
                if (sheet.TryGetRow(actionId, out var row))
                    icon = row.Icon;
            }
            catch (Exception ex)
            {
                Services.Log.Warning(ex, $"Party Cooldowns: no icon for action {actionId}.");
            }

            this.actionIcons[actionId] = icon;
            return icon;
        }
    }

    /// <summary>The English name of an action (the skill list is written in English), empty if unknown.</summary>
    public string ActionName(uint actionId)
    {
        lock (this.gate)
        {
            if (this.actionNames.TryGetValue(actionId, out var name))
                return name;
            name = string.Empty;
            try
            {
                var sheet = Services.DataManager.GetExcelSheet<ActionSheet>(ClientLanguage.English);
                if (sheet.TryGetRow(actionId, out var row))
                    name = row.Name.ExtractText();
            }
            catch (Exception ex)
            {
                Services.Log.Warning(ex, $"Party Cooldowns: no name for action {actionId}.");
            }

            this.actionNames[actionId] = name;
            return name;
        }
    }

    /// <summary>The game's icon picture, or null when it is not loaded (yet).</summary>
    public static IDalamudTextureWrap? Normal(uint iconId)
    {
        if (iconId == 0)
            return null;
        try
        {
            return Services.TextureProvider.GetFromGameIcon(new GameIconLookup(iconId)).GetWrapOrDefault();
        }
        catch
        {
            return null;
        }
    }

    /// <summary>A grey copy of the game's icon (made once), or null if it could not be made.</summary>
    public IDalamudTextureWrap? Grey(uint iconId)
    {
        if (iconId == 0)
            return null;
        lock (this.gate)
        {
            if (this.greys.TryGetValue(iconId, out var made))
                return made;
            IDalamudTextureWrap? wrap = null;
            try
            {
                if (Services.TextureProvider.TryGetIconPath(new GameIconLookup(iconId), out var path))
                {
                    var tex = Services.DataManager.GetFile<TexFile>(path);
                    if (tex != null)
                    {
                        int w = tex.Header.Width, h = tex.Header.Height;
                        var src = tex.ImageData;   // B8G8R8A8
                        if (w > 0 && h > 0 && src.Length >= w * h * 4)
                        {
                            var dst = new byte[w * h * 4];
                            for (var i = 0; i < dst.Length; i += 4)
                            {
                                // same grey as the ACT version: 0.30 R + 0.59 G + 0.11 B
                                var l = (byte)Math.Clamp((0.30 * src[i + 2]) + (0.59 * src[i + 1]) + (0.11 * src[i]), 0, 255);
                                dst[i] = l;
                                dst[i + 1] = l;
                                dst[i + 2] = l;
                                dst[i + 3] = src[i + 3];
                            }

                            wrap = Services.TextureProvider.CreateFromRaw(
                                RawImageSpecification.Bgra32(w, h), dst, $"PartyCooldowns grey {iconId}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Services.Log.Warning(ex, $"Party Cooldowns: could not make the grey icon {iconId}; a darkened icon is used.");
                wrap = null;
            }

            this.greys[iconId] = wrap;
            return wrap;
        }
    }
}
