using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;

namespace RaidingTools;

/// <summary>(12/06) One line of RaidingTools_Skills.txt (same as the ACT version).</summary>
public sealed class Skill
{
    public string Job = string.Empty;        // PLD ... or TANK / HEALER / MELEE / RANGED / CASTER
    public string Category = string.Empty;   // tank party heal buff shield utility
    public string Name = string.Empty;
    public List<uint> Ids = new();
    public int Level;
    public double Recast;
    public List<int[]> ChargeSteps = new();      // {level, charges}
    public List<double[]> RecastSteps = new();   // {level, seconds}
    public string Replaces = string.Empty;
    public string Group = string.Empty;          // name of the first skill in a "replaces" chain
    public int Order;

    public int ChargesAt(int level)
    {
        var c = 1;
        foreach (var s in this.ChargeSteps)
        {
            if (level >= s[0])
                c = s[1];
        }

        return c;
    }

    public double RecastAt(int level)
    {
        var r = this.Recast;
        foreach (var s in this.RecastSteps)
        {
            if (level >= s[0])
                r = s[1];
        }

        return r;
    }
}

/// <summary>
/// (12/06) The skill list file. The default list is inside the dll (owner's choice) and is copied to the plugin
/// config folder the first time; the copy there is the one that is read and edited. Saving it reloads it.
/// Same parser rules as the ACT version (# lines, | columns, extras).
/// </summary>
public sealed class SkillList
{
    // (12/17) owner: Raiding Tools names for the skill list and its version marker (same mechanism as Party Cooldowns)
    public const string FileName = "RaidingTools_Skills.txt";
    public static readonly string[] Categories = { "tank", "party", "heal", "buff", "shield", "utility" };

    private const string ResourceName = "RaidingTools.RaidingTools_Skills.txt";
    private const string VersionFileName = "RaidingTools_Skills.version";

    private DateTime stamp = DateTime.MinValue;
    private DateTime lastCheck = DateTime.MinValue;

    public SkillList()
    {
        var folder = Services.PluginInterface.ConfigDirectory.FullName;
        this.FilePath = Path.Combine(folder, FileName);
        try
        {
            Directory.CreateDirectory(folder);

            // (12/06) owner: "Make it so when i update it on dalamud plugin updater it updates itself, always"
            // -> the first load of every new plugin version replaces the copy in the config folder with the
            //    built-in list (edits made to the copy last until the next plugin update).
            var version = typeof(SkillList).Assembly.GetName().Version?.ToString() ?? "?";
            var marker = Path.Combine(folder, VersionFileName);
            var copiedFor = File.Exists(marker) ? File.ReadAllText(marker).Trim() : string.Empty;
            if (!File.Exists(this.FilePath) || copiedFor != version)
            {
                this.CopyDefault();
                File.WriteAllText(marker, version);
                Services.Log.Info($"Party Cooldowns: skill list updated to the one built into v{version}.");
            }
        }
        catch (Exception ex)
        {
            Services.Log.Error(ex, "Party Cooldowns: could not copy the default skill list.");
        }

        this.Load();
    }

    public string FilePath { get; }

    /// <summary>The skills in file order. Replaced as a whole on reload (never changed in place).</summary>
    public List<Skill> Skills { get; private set; } = new();

    public string Message { get; private set; } = string.Empty;

    /// <summary>Called every frame; checks the file once a second, like the ACT version.</summary>
    public void CheckForChanges()
    {
        var now = DateTime.UtcNow;
        if ((now - this.lastCheck).TotalSeconds < 1)
            return;
        this.lastCheck = now;
        try
        {
            if (File.Exists(this.FilePath) && File.GetLastWriteTimeUtc(this.FilePath) != this.stamp)
                this.Load();
        }
        catch (Exception ex)
        {
            this.Message = "could not read the file: " + ex.Message;
        }
    }

    /// <summary>Opens the skill list in Notepad (as the ACT version did).</summary>
    public void OpenInEditor()
    {
        try
        {
            Process.Start("notepad.exe", "\"" + this.FilePath + "\"");
        }
        catch (Exception ex)
        {
            Services.Log.Warning(ex, "Party Cooldowns: could not open the skill list.");
        }
    }

    private void CopyDefault()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName);
        if (stream == null)
            throw new InvalidOperationException("default skill list missing from the plugin");
        using var file = File.Create(this.FilePath);
        stream.CopyTo(file);
    }

    private void Load()
    {
        var list = new List<Skill>();
        var problems = new List<string>();
        try
        {
            if (!File.Exists(this.FilePath))
            {
                this.Skills = list;
                this.Message = "file not found";
                return;
            }

            this.stamp = File.GetLastWriteTimeUtc(this.FilePath);
            var lines = File.ReadAllLines(this.FilePath);
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith('#'))
                    continue;
                var f = line.Split('|');
                if (f.Length < 6)
                {
                    problems.Add("line " + (i + 1));
                    continue;
                }

                var s = new Skill
                {
                    Job = f[0].Trim().ToUpperInvariant(),
                    Category = f[1].Trim().ToLowerInvariant(),
                    Name = f[2].Trim(),
                };
                var ok = s.Name.Length > 0;
                foreach (var idText in f[3].Split(','))
                {
                    var t = idText.Trim();
                    if (t.Length == 0)
                        continue;
                    if (uint.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
                        s.Ids.Add(id);
                    else
                        ok = false;
                }

                if (!int.TryParse(f[4].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out s.Level))
                    ok = false;
                if (!double.TryParse(f[5].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out s.Recast) || s.Recast <= 0)
                    ok = false;
                if (f.Length > 6 && ok)
                    ok = ParseExtras(s, f[6].Trim());
                if (Array.IndexOf(Categories, s.Category) < 0)
                    ok = false;
                if (!ok)
                {
                    problems.Add("line " + (i + 1));
                    continue;
                }

                s.Order = list.Count;
                list.Add(s);
            }

            // groups: a skill that "replaces" another shares its cooldown group
            foreach (var s in list)
                s.Group = s.Name;
            for (var pass = 0; pass < 5; pass++)
            {
                foreach (var s in list)
                {
                    if (s.Replaces.Length == 0)
                        continue;
                    foreach (var o in list)
                    {
                        if (o != s && o.Name.Equals(s.Replaces, StringComparison.OrdinalIgnoreCase) && o.Job == s.Job)
                            s.Group = o.Group;
                    }
                }
            }

            this.Skills = list;
            this.Message = list.Count + " skills loaded " + DateTime.Now.ToString("HH:mm:ss") +
                           (problems.Count > 0 ? ", could not read: " + string.Join(", ", problems) : string.Empty);
        }
        catch (Exception ex)
        {
            this.Message = "could not read the file: " + ex.Message;
        }
    }

    private static bool ParseExtras(Skill s, string text)
    {
        var w = text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        var k = 0;
        while (k < w.Length)
        {
            var o = w[k].ToLowerInvariant();
            if (o is "charges" or "recast")
            {
                k++;
                while (k < w.Length && w[k].IndexOf('@') > 0)
                {
                    var p = w[k].Split('@');
                    if (!double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var val) ||
                        !int.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var lvl))
                        return false;
                    if (o == "charges")
                        s.ChargeSteps.Add(new[] { lvl, (int)val });
                    else
                        s.RecastSteps.Add(new double[] { lvl, val });
                    k++;
                }

                continue;
            }

            if (o == "replaces")
            {
                k++;
                var nm = new List<string>();
                while (k < w.Length && w[k].ToLowerInvariant() != "charges" && w[k].ToLowerInvariant() != "recast")
                {
                    nm.Add(w[k]);
                    k++;
                }

                s.Replaces = string.Join(" ", nm);
                continue;
            }

            return false;
        }

        s.ChargeSteps.Sort((a, b) => a[0].CompareTo(b[0]));
        s.RecastSteps.Sort((a, b) => a[0].CompareTo(b[0]));
        return true;
    }
}
