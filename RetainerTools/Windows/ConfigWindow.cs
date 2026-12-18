using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace RetainerTools.Windows;

/// <summary>
/// (12/19) The settings window (/retainertools) with two pages: "Undercut Price" and "Retainer History".
/// Every change is saved right away (no Save button).
/// </summary>
public sealed class ConfigWindow : Window
{
    private readonly Configuration config;

    public ConfigWindow(Plugin plugin)
        : base("Retainer Tools###RetainerToolsSettings")
    {
        this.config = plugin.Configuration;
        this.SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(420, 260),
            MaximumSize = new Vector2(1200, 1200),
        };
        this.Size = new Vector2(500, 300);
        this.SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        if (ImGui.BeginTabBar("##rt-tabs"))
        {
            if (ImGui.BeginTabItem("Undercut Price"))
            {
                this.DrawUndercut();
                ImGui.EndTabItem();
            }

            if (ImGui.BeginTabItem("Retainer History"))
            {
                this.DrawHistory();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }
    }

    private void DrawUndercut()
    {
        var c = this.config;
        var changed = false;

        var enabled = c.UndercutEnabled;
        if (ImGui.Checkbox("Enable##undercut", ref enabled))
        {
            c.UndercutEnabled = enabled;
            changed = true;
        }

        // (12/19) owner: one "Amount to undercut by" input, or Minimum / Maximum when "Random amount" is ticked.
        if (!c.UndercutRandom)
        {
            var amount = c.UndercutAmount;
            if (ImGui.InputInt("Amount to undercut by", ref amount, 1))
            {
                c.UndercutAmount = Math.Max(1, amount);
                changed = true;
            }
        }

        var random = c.UndercutRandom;
        if (ImGui.Checkbox("Random amount", ref random))
        {
            c.UndercutRandom = random;
            changed = true;
        }

        if (c.UndercutRandom)
        {
            // (12/19) own choice (approved): Maximum is kept >= Minimum (changing one moves the other when needed).
            var min = c.UndercutMin;
            if (ImGui.InputInt("Minimum", ref min, 1))
            {
                c.UndercutMin = Math.Max(1, min);
                if (c.UndercutMax < c.UndercutMin)
                    c.UndercutMax = c.UndercutMin;
                changed = true;
            }

            var max = c.UndercutMax;
            if (ImGui.InputInt("Maximum", ref max, 1))
            {
                c.UndercutMax = Math.Max(1, max);
                if (c.UndercutMin > c.UndercutMax)
                    c.UndercutMin = c.UndercutMax;
                changed = true;
            }
        }

        // (12/19) owner: reworded from Penny Pincher's "Print chat message when prices are copied to clipboard".
        var echo = c.UndercutEcho;
        if (ImGui.Checkbox("Print /echo [ItemName] : [Undercut Price]", ref echo))
        {
            c.UndercutEcho = echo;
            changed = true;
        }

        if (changed)
            c.Save();
    }

    private void DrawHistory()
    {
        var c = this.config;
        var enabled = c.HistoryEnabled;
        if (ImGui.Checkbox("Enable##history", ref enabled))
        {
            c.HistoryEnabled = enabled;
            c.Save();
        }

        ImGui.TextWrapped("Open \"View sale history.\" on a retainer to save its sales. The window shows next to the Markets window.");

        // (12/19) owner: radio buttons for where the window goes: right / left of the Markets window, or a remembered position.
        ImGui.Spacing();
        ImGui.TextUnformatted("Window position");
        var placement = c.HistoryPlacement;
        var placementChanged = false;
        placementChanged |= ImGui.RadioButton("Right of the Markets window", ref placement, 0);
        placementChanged |= ImGui.RadioButton("Left of the Markets window", ref placement, 1);
        placementChanged |= ImGui.RadioButton("Saved position (drag the window; it opens there every time)", ref placement, 2);
        if (placementChanged)
        {
            c.HistoryPlacement = placement;
            c.Save();
        }
    }
}
