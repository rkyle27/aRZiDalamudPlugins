using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace DamageStyle;

/// <summary>
/// (12/06, 10:25) owner chose B: "make the plugin use it every load like damageinfo".
/// The positional numbers come from DamageInfo's public Google Sheet (the same link DamageInfo itself uses),
/// downloaded once each time the plugin loads. This is the ONLY network request Damage Style makes: one GET of
/// that sheet, nothing about the player is sent. A copy is saved in the plugin's config folder and used when the
/// download fails; if there is no copy either, the built-in table (<see cref="PositionalTable"/>, level 100 only)
/// is used. Like DamageInfo, the sheet's numbers are used at any level.
/// </summary>
public sealed class PositionalSheet : IDisposable
{
    private const string SheetUrl =
        "https://docs.google.com/spreadsheets/d/1z2skn_jokyj02Qv2GPEs6HSmAZVLiw2LbwQxkXPjiEs/gviz/tq?tqx=out:csv&sheet=main1";

    private readonly string cacheFile;
    private readonly HttpClient client = new();
    private volatile Table current;

    /// <summary>Hit values per action id, and whether the numbers are only for level 100.</summary>
    public sealed record Table(Dictionary<uint, HashSet<byte>> Hits, bool Level100Only, string Source);

    public PositionalSheet()
    {
        this.cacheFile = Path.Combine(Services.PluginInterface.ConfigDirectory.FullName, "positionals.csv");
        this.current = BuiltIn();

        try
        {
            if (File.Exists(this.cacheFile))
            {
                var cached = Parse(File.ReadAllText(this.cacheFile, Encoding.UTF8));
                if (cached.Count > 0)
                    this.current = new Table(cached, false, $"saved copy of DamageInfo's table ({cached.Count} actions)");
            }
        }
        catch (Exception ex)
        {
            Services.Log.Warning(ex, "Damage Style: could not read the saved positional table.");
        }

        _ = Task.Run(this.DownloadAsync);
    }

    public Table Current => this.current;

    public void Dispose() => this.client.Dispose();

    private async Task DownloadAsync()
    {
        try
        {
            var text = await this.client.GetStringAsync(SheetUrl).ConfigureAwait(false);
            var hits = Parse(text);
            if (hits.Count == 0)
            {
                Services.Log.Warning("Damage Style: DamageInfo's positional table downloaded but had no usable rows; keeping " + this.current.Source);
                return;
            }

            this.current = new Table(hits, false, $"DamageInfo's table, downloaded {DateTime.Now:yyyy-MM-dd HH:mm} ({hits.Count} actions)");
            Directory.CreateDirectory(Path.GetDirectoryName(this.cacheFile)!);
            await File.WriteAllTextAsync(this.cacheFile, text, Encoding.UTF8).ConfigureAwait(false);
            Services.Log.Info("Damage Style: positional table loaded: " + this.current.Source);
        }
        catch (Exception ex)
        {
            Services.Log.Warning(ex, "Damage Style: could not download DamageInfo's positional table; using " + this.current.Source);
        }
    }

    private static Table BuiltIn()
    {
        var hits = new Dictionary<uint, HashSet<byte>>();
        foreach (var (id, action) in PositionalTable.Actions)
            hits[id] = new HashSet<byte>(action.HitValues);
        return new Table(hits, true, $"built-in table (patch {PositionalTable.Patch}, level {PositionalTable.Level} only)");
    }

    /// <summary>
    /// Reads the sheet's CSV: "Id","Percent","IsHit","ActionName","ActionPosition","Comment".
    /// Every action listed is a positional action; rows with IsHit TRUE give its hit values.
    /// </summary>
    internal static Dictionary<uint, HashSet<byte>> Parse(string csv)
    {
        var result = new Dictionary<uint, HashSet<byte>>();
        var first = true;
        foreach (var raw in csv.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.Length == 0)
                continue;
            var cells = SplitCsv(line);
            if (first)
            {
                first = false;
                if (cells.Count > 0 && cells[0].Equals("Id", StringComparison.OrdinalIgnoreCase))
                    continue;
            }

            if (cells.Count < 3 || !uint.TryParse(cells[0], out var id) || id == 0)
                continue;
            if (!result.TryGetValue(id, out var set))
            {
                set = new HashSet<byte>();
                result[id] = set;
            }

            if (byte.TryParse(cells[1], out var percent) && cells[2].Equals("TRUE", StringComparison.OrdinalIgnoreCase))
                set.Add(percent);
        }

        return result;
    }

    private static List<string> SplitCsv(string line)
    {
        var cells = new List<string>();
        var sb = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (quoted)
            {
                if (ch == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else if (ch == '"')
                {
                    quoted = false;
                }
                else
                {
                    sb.Append(ch);
                }
            }
            else if (ch == '"')
            {
                quoted = true;
            }
            else if (ch == ',')
            {
                cells.Add(sb.ToString().Trim());
                sb.Clear();
            }
            else
            {
                sb.Append(ch);
            }
        }

        cells.Add(sb.ToString().Trim());
        return cells;
    }
}
