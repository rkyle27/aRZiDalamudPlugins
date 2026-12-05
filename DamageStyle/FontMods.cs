using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Dalamud.Plugin.Ipc;
using FFXIVClientStructs.FFXIV.Client.System.Framework;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace DamageStyle;

/// <summary>One option group of a Penumbra mod (e.g. "Font" with "Classic RPG", "Planet Opti", ...).</summary>
public sealed class FontGroup
{
    public string Name { get; init; } = string.Empty;
    public bool Multi { get; init; }
    public List<FontOption> Options { get; } = new();
    public List<string> Defaults { get; } = new();
}

/// <summary>One option of a group: game path -> file in the mod folder (or game path for swaps).</summary>
public sealed class FontOption
{
    public string Name { get; init; } = string.Empty;
    public Dictionary<string, string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> Swaps { get; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// (12/06) Damage fonts (owner: "combination of damageinfo and damage fonts").
/// The owner imports a Penumbra font mod (.pmp, e.g. NatNat's "Damage Fonts") once; the plugin unpacks it into its own
/// config folder, lists its options, and applies the chosen one as a Penumbra temporary mod through Penumbra's IPC
/// (no Penumbra package needed). Then it asks the game to reload its fonts, like Penumbra's "Reload Fonts" button.
/// The font files are never put in this repository: they stay in the owner's own copy of the mod.
/// </summary>
public sealed unsafe class FontMods : IDisposable
{
    private const string Tag = "DamageStyle Fonts";
    private const int Priority = 99;

    // Penumbra's game function index for "reload fonts" on AtkModule (same one Penumbra's own button uses).
    private const int ReloadFontsVFunc = 43;

    private readonly Configuration config;
    private readonly ICallGateSubscriber<string, Dictionary<string, string>, string, int, int> addTempMod;
    private readonly ICallGateSubscriber<string, int, int> removeTempMod;
    private readonly ICallGateSubscriber<object> penumbraInitialized;
    private readonly ICallGateSubscriber<object> penumbraDisposed;

    public string ModName { get; private set; } = string.Empty;
    public List<FontGroup> Groups { get; } = new();
    public string Status { get; private set; } = string.Empty;
    public bool Applied { get; private set; }

    public FontMods(Configuration config)
    {
        this.config = config;
        var pi = Services.PluginInterface;
        this.addTempMod = pi.GetIpcSubscriber<string, Dictionary<string, string>, string, int, int>("Penumbra.AddTemporaryModAll.V5");
        this.removeTempMod = pi.GetIpcSubscriber<string, int, int>("Penumbra.RemoveTemporaryModAll.V5");
        this.penumbraInitialized = pi.GetIpcSubscriber<object>("Penumbra.Initialized");
        this.penumbraDisposed = pi.GetIpcSubscriber<object>("Penumbra.Disposed");
        this.penumbraInitialized.Subscribe(this.OnPenumbraReady);
        this.penumbraDisposed.Subscribe(this.OnPenumbraGone);

        this.LoadImported();
        if (this.config.FontsEnabled)
            this.Apply();
    }

    public void Dispose()
    {
        this.penumbraInitialized.Unsubscribe(this.OnPenumbraReady);
        this.penumbraDisposed.Unsubscribe(this.OnPenumbraGone);
        // Unloading the plugin puts the game's normal fonts back.
        if (this.Applied)
            this.Remove();
    }

    private string ModsRoot => Path.Combine(Services.PluginInterface.GetPluginConfigDirectory(), "fontmods");

    private void OnPenumbraReady()
    {
        // Penumbra forgets temporary mods when it restarts, so put ours back.
        if (this.config.FontsEnabled)
            this.Apply();
    }

    private void OnPenumbraGone()
    {
        this.Applied = false;
        this.Status = "Penumbra was unloaded.";
    }

    // ---------------- import ----------------

    /// <summary>Unpacks a .pmp file into the plugin's own folder (replacing the previous import).</summary>
    public void Import(string pmpPath)
    {
        try
        {
            if (!File.Exists(pmpPath))
            {
                this.Status = "File not found.";
                return;
            }

            var wasApplied = this.Applied;
            if (wasApplied)
                this.Remove();

            var root = Path.GetFullPath(this.ModsRoot);
            var target = Path.Combine(root, "current");
            if (Directory.Exists(target))
                Directory.Delete(target, true);
            Directory.CreateDirectory(target);

            // Safe unpack: every file must stay inside the target folder.
            using (var zip = ZipFile.OpenRead(pmpPath))
            {
                foreach (var entry in zip.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name))
                        continue;
                    var dest = Path.GetFullPath(Path.Combine(target, entry.FullName.Replace('\\', '/')));
                    if (!dest.StartsWith(target + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    entry.ExtractToFile(dest, true);
                }
            }

            this.config.FontModFolder = target;
            this.config.FontSelections.Clear();
            this.LoadImported();

            // Start with the mod's own default choices.
            foreach (var g in this.Groups)
                this.config.FontSelections[g.Name] = new List<string>(g.Defaults);
            this.config.Save();

            this.Status = this.Groups.Count == 0 && this.Defaults().Files.Count == 0 && this.Defaults().Swaps.Count == 0
                ? "Imported, but this mod has no files Penumbra could use."
                : $"Imported \"{this.ModName}\".";

            if (this.config.FontsEnabled || wasApplied)
                this.Apply();
        }
        catch (Exception ex)
        {
            Services.Log.Error(ex, "Damage Style: font mod import failed.");
            this.Status = "Import failed: " + ex.Message;
        }
    }

    private FontOption defaultOption = new();

    private FontOption Defaults() => this.defaultOption;

    private void LoadImported()
    {
        this.Groups.Clear();
        this.ModName = string.Empty;
        this.defaultOption = new FontOption();

        var folder = this.config.FontModFolder;
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
            return;

        try
        {
            var meta = Path.Combine(folder, "meta.json");
            if (File.Exists(meta))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(meta));
                if (doc.RootElement.TryGetProperty("Name", out var n) && n.ValueKind == JsonValueKind.String)
                    this.ModName = n.GetString() ?? string.Empty;
            }

            var def = Path.Combine(folder, "default_mod.json");
            if (File.Exists(def))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(def));
                this.defaultOption = ReadOption(doc.RootElement, "Default");
            }

            foreach (var file in Directory.GetFiles(folder, "group_*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                var r = doc.RootElement;
                var type = r.TryGetProperty("Type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : "Single";
                if (type != "Single" && type != "Multi")
                    continue; // other group kinds (e.g. IMC) are not used by font mods

                var group = new FontGroup
                {
                    Name = r.TryGetProperty("Name", out var gn) && gn.ValueKind == JsonValueKind.String ? gn.GetString() ?? "Group" : "Group",
                    Multi = type == "Multi",
                };

                if (r.TryGetProperty("Options", out var opts) && opts.ValueKind == JsonValueKind.Array)
                {
                    foreach (var o in opts.EnumerateArray())
                    {
                        var name = o.TryGetProperty("Name", out var on) && on.ValueKind == JsonValueKind.String ? on.GetString() ?? "Option" : "Option";
                        group.Options.Add(ReadOption(o, name));
                    }
                }

                // Default settings: Single = option index, Multi = bit mask.
                var defVal = r.TryGetProperty("DefaultSettings", out var ds) && ds.ValueKind == JsonValueKind.Number && ds.TryGetInt64(out var dv) ? dv : 0;
                if (group.Multi)
                {
                    for (var i = 0; i < group.Options.Count && i < 63; i++)
                        if ((defVal & (1L << i)) != 0)
                            group.Defaults.Add(group.Options[i].Name);
                }
                else if (group.Options.Count > 0)
                {
                    var idx = (int)Math.Clamp(defVal, 0, group.Options.Count - 1);
                    group.Defaults.Add(group.Options[idx].Name);
                }

                this.Groups.Add(group);
            }
        }
        catch (Exception ex)
        {
            Services.Log.Error(ex, "Damage Style: could not read the imported font mod.");
            this.Status = "Could not read the imported font mod: " + ex.Message;
        }
    }

    private static FontOption ReadOption(JsonElement e, string name)
    {
        var opt = new FontOption { Name = name };
        if (e.TryGetProperty("Files", out var files) && files.ValueKind == JsonValueKind.Object)
            foreach (var p in files.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.String)
                    opt.Files[p.Name] = p.Value.GetString() ?? string.Empty;
        if (e.TryGetProperty("FileSwaps", out var swaps) && swaps.ValueKind == JsonValueKind.Object)
            foreach (var p in swaps.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.String)
                    opt.Swaps[p.Name] = p.Value.GetString() ?? string.Empty;
        return opt;
    }

    // ---------------- apply / remove ----------------

    /// <summary>Builds the game path -> file list for the current choices.</summary>
    private Dictionary<string, string> BuildPaths()
    {
        var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var folder = this.config.FontModFolder;

        void AddOption(FontOption o)
        {
            foreach (var (game, rel) in o.Files)
            {
                var full = Path.GetFullPath(Path.Combine(folder, rel.Replace('\\', Path.DirectorySeparatorChar)));
                if (full.StartsWith(folder, StringComparison.OrdinalIgnoreCase) && File.Exists(full))
                    paths[game] = full;
            }

            foreach (var (from, to) in o.Swaps)
                paths[from] = to;
        }

        AddOption(this.defaultOption);
        foreach (var g in this.Groups)
        {
            if (!this.config.FontSelections.TryGetValue(g.Name, out var chosen))
                continue;
            foreach (var o in g.Options.Where(o => chosen.Contains(o.Name)))
                AddOption(o);
        }

        return paths;
    }

    public void Apply()
    {
        try
        {
            if (string.IsNullOrEmpty(this.config.FontModFolder) || !Directory.Exists(this.config.FontModFolder))
            {
                this.Status = "No font mod imported yet.";
                return;
            }

            var paths = this.BuildPaths();
            if (paths.Count == 0)
            {
                this.Remove();
                this.Status = "The chosen options have no files.";
                return;
            }

            var ec = this.addTempMod.InvokeFunc(Tag, paths, string.Empty, Priority);
            if (ec != 0)
            {
                this.Status = $"Penumbra refused the font files (code {ec}).";
                return;
            }

            this.Applied = true;
            this.ReloadFonts();
            this.Status = "Damage font applied.";
        }
        catch (Exception ex)
        {
            // Mostly: Penumbra is not installed or not loaded yet.
            this.Applied = false;
            this.Status = "Penumbra is not available. Damage fonts need Penumbra.";
            Services.Log.Warning(ex, "Damage Style: could not apply the damage font through Penumbra.");
        }
    }

    public void Remove()
    {
        try
        {
            this.removeTempMod.InvokeFunc(Tag, Priority);
            this.Applied = false;
            this.ReloadFonts();
            this.Status = "Game fonts are back to normal.";
        }
        catch (Exception ex)
        {
            this.Applied = false;
            Services.Log.Warning(ex, "Damage Style: could not remove the damage font from Penumbra.");
        }
    }

    /// <summary>Asks the game to load its font files again (so the new font shows without logging out).</summary>
    public void ReloadFonts()
    {
        Services.Framework.RunOnFrameworkThread(() =>
        {
            try
            {
                var framework = Framework.Instance();
                if (framework == null)
                    return;
                var ui = framework->GetUIModule();
                if (ui == null)
                    return;
                var raptureAtk = ui->GetRaptureAtkModule();
                if (raptureAtk == null)
                    return;
                var atk = &raptureAtk->AtkModule;
                var reload = ((delegate* unmanaged<AtkModule*, bool, bool, void>*)atk->VirtualTable)[ReloadFontsVFunc];
                reload(atk, false, true);
            }
            catch (Exception ex)
            {
                Services.Log.Error(ex, "Damage Style: font reload failed. Use Penumbra > Settings > Advanced > Reload Fonts instead.");
            }
        });
    }
}
