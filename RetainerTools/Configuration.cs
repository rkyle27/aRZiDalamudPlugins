using System;
using System.Collections.Generic;
using Dalamud.Configuration;

namespace RetainerTools;

/// <summary>(12/19) One row of a retainer's sale history, as read from the game's sale history window.</summary>
[Serializable]
public sealed class SaleRow
{
    /// <summary>Item name as the game shows it (with the HQ glyph for HQ items).</summary>
    public string Item { get; set; } = string.Empty;

    /// <summary>Price in gil (0 = could not be read).</summary>
    public long Price { get; set; }

    public string Buyer { get; set; } = string.Empty;

    /// <summary>Date / time text exactly as the game shows it.</summary>
    public string Date { get; set; } = string.Empty;
}

/// <summary>(12/19) owner: the saved sale history of one retainer (a new grab replaces it).</summary>
[Serializable]
public sealed class RetainerSales
{
    public string RetainerName { get; set; } = string.Empty;

    /// <summary>Local time when the rows were read.</summary>
    public DateTime GrabbedAt { get; set; }

    public List<SaleRow> Rows { get; set; } = new();
}

/// <summary>(12/19) All settings and the saved sale histories, saved by Dalamud in the plugin config file.</summary>
[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    // ---- (12/19) owner: "Undercut Price" page ----
    public bool UndercutEnabled { get; set; } = true;

    /// <summary>"Amount to undercut by" (used while <see cref="UndercutRandom"/> is off).</summary>
    public int UndercutAmount { get; set; } = 1;

    /// <summary>(12/19) owner: "a checkbox to have random input minus minimum and maximum".</summary>
    public bool UndercutRandom { get; set; }

    public int UndercutMin { get; set; } = 1;
    public int UndercutMax { get; set; } = 5;

    /// <summary>(12/19) owner: "Print /echo [ItemName] : [Undercut Price]".</summary>
    public bool UndercutEcho { get; set; } = true;

    // ---- (12/19) owner: "Retainer History" page ----
    public bool HistoryEnabled { get; set; } = true;

    /// <summary>
    /// (12/19) owner: "Add radial for where to put the window, left or right ... another option where it sits and remember a position".
    /// 0 = right of the Markets window (default, hugging it), 1 = left of it (hugging it), 2 = saved position (movable, remembered).
    /// </summary>
    public int HistoryPlacement { get; set; }

    /// <summary>(12/19) owner: the remembered screen position for placement 2 (set the first time the window is shown there).</summary>
    public bool HistoryPosSet { get; set; }
    public float HistoryPosX { get; set; }
    public float HistoryPosY { get; set; }

    /// <summary>
    /// (12/19) owner: kept across restarts. Key 1 = character content id, key 2 = retainer id.
    /// </summary>
    public Dictionary<ulong, Dictionary<ulong, RetainerSales>> Sales { get; set; } = new();

    /// <summary>Keeps the numbers valid (inputs are at least 1, Maximum is never below Minimum).</summary>
    public void Normalize()
    {
        this.UndercutAmount = Math.Max(1, this.UndercutAmount);
        this.UndercutMin = Math.Max(1, this.UndercutMin);
        this.UndercutMax = Math.Max(this.UndercutMin, this.UndercutMax);
        this.Sales ??= new Dictionary<ulong, Dictionary<ulong, RetainerSales>>();
        if (this.HistoryPlacement < 0 || this.HistoryPlacement > 2)
            this.HistoryPlacement = 0;   // (12/19) unknown value -> the default (right)
    }

    public void Save() => Services.PluginInterface.SavePluginConfig(this);
}
