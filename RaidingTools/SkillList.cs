using System;
using System.Collections.Generic;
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

    /// <summary>(12/22) owner 1.2.0: "off" in the extras = not shown by default (new role actions, owner: "default unticked").</summary>
    public bool DefaultOff;

    /// <summary>(12/22) owner 1.2.1: "icon N" in the extras = show this action's icon (the ids only start the cooldown); 0 = first id.</summary>
    public uint IconActionId;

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
/// (12/22 12:30) owner 1.1.1: "i dont need skill list editable by user. remove this button. if it is not needed, just
/// remove the text file" -> the skill list is read only from the list built into the dll (RaidingTools_Skills.txt in the
/// repo, embedded); no copy in the config folder, no Notepad button, no file watching. The old copy and its version
/// marker left in the config folder by 1.0.0 - 1.1.0 are deleted on start (only those two files).
/// Same parser rules as before (# lines, | columns, extras).
/// </summary>
public sealed class SkillList
{
    // (12/17) owner: Raiding Tools names for the skill list and its version marker (same mechanism as Party Cooldowns)
    public const string FileName = "RaidingTools_Skills.txt";
    // (12/22) owner 1.2.0: "Redo what "Show these" has" - the sections, default order left to right. "astdraw" has no lines in
    // the list (its cards are drawn by AstDraw.cs) but is a section like the others.
    public static readonly string[] Categories = { "invuln", "tankmit", "personal", "partymit", "healer", "buff", "role", "astdraw", "dncstep" };

    /// <summary>(12/22) owner 1.2.0: the sections' names in the settings (same order as <see cref="Categories"/>).</summary>
    public static readonly string[] CategoryNames =
    {
        "Tank Invulns", "Tank Mitigations", "Personal mitigation", "Party mitigation", "Healer cooldowns", "Party buffs", "Role Actions",
        "AST Draw", "DNC Standard Step",
    };

    public static string CategoryName(string category)
    {
        var i = Array.IndexOf(Categories, category);
        return i >= 0 ? CategoryNames[i] : category;
    }

    private const string ResourceName = "RaidingTools.RaidingTools_Skills.txt";
    private const string VersionFileName = "RaidingTools_Skills.version";

    public SkillList()
    {
        // (12/22 12:30) owner 1.1.1: remove the old editable copy (and its version marker) from the config folder
        try
        {
            var folder = Services.PluginInterface.ConfigDirectory.FullName;
            foreach (var name in new[] { FileName, VersionFileName })
            {
                var path = Path.Combine(folder, name);
                if (File.Exists(path))
                {
                    File.Delete(path);
                    Services.Log.Info($"Party Cooldowns: removed the old skill list file {name} (the list is built in now).");
                }
            }
        }
        catch (Exception ex)
        {
            Services.Log.Warning(ex, "Party Cooldowns: could not remove the old skill list file.");
        }

        this.Load();
    }

    /// <summary>The skills in file order.</summary>
    public List<Skill> Skills { get; private set; } = new();

    private static string[] ReadBuiltIn()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(ResourceName);
        if (stream == null)
            throw new InvalidOperationException("default skill list missing from the plugin");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace("\r\n", "\n").Split('\n');
    }

    private void Load()
    {
        var list = new List<Skill>();
        var problems = new List<string>();
        try
        {
            var lines = ReadBuiltIn();   // (12/22 12:30) owner 1.1.1: built-in list only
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
            if (problems.Count > 0)
                Services.Log.Warning("Party Cooldowns: built-in skill list, could not read: " + string.Join(", ", problems));
        }
        catch (Exception ex)
        {
            Services.Log.Error(ex, "Party Cooldowns: could not read the built-in skill list.");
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

            // (12/22) owner 1.2.0: "off" = not shown by default
            if (o == "off")
            {
                s.DefaultOff = true;
                k++;
                continue;
            }

            // (12/22) owner 1.2.1: "icon N" = the icon shown (e.g. Tempera Grassa, started by Tempera Coat)
            if (o == "icon")
            {
                if (k + 1 >= w.Length || !uint.TryParse(w[k + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var iconId))
                    return false;
                s.IconActionId = iconId;
                k += 2;
                continue;
            }

            if (o == "replaces")
            {
                k++;
                var nm = new List<string>();
                // (12/22) owner 1.2.0: "off" also ends the name
                while (k < w.Length && w[k].ToLowerInvariant() != "charges" && w[k].ToLowerInvariant() != "recast" && w[k].ToLowerInvariant() != "off" && w[k].ToLowerInvariant() != "icon")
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
