using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace RaidingTools.Windows;

/// <summary>
/// (12/22) owner 1.2.0: "a button that show new window (will close when raid tools window is closed too) is setting for each
/// job on what skill to show on what "Show these" section the skill will show."
/// Pick a job; for each of that job's built-in skills (its own and its role's): shown or not, and its section.
/// A "replaces" chain (e.g. Sentinel / Guardian) is one row. Only changes from the built-in list are saved.
/// Built-in skills only (no adding skills). Opened from the Party Cooldowns page; closed with the Raiding Tools window.
/// </summary>
public sealed class JobSkillsWindow : Window
{
    private readonly Plugin plugin;
    private readonly Configuration config;
    private string job = "PLD";

    public JobSkillsWindow(Plugin plugin)
        : base("Raiding Tools - Skills per job###RaidingToolsJobSkills")
    {
        this.plugin = plugin;
        this.config = plugin.Configuration;
        this.SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(420, 300),
            MaximumSize = new Vector2(1000, 1600),
        };
        this.Size = new Vector2(520, 600);
        this.SizeCondition = ImGuiCond.FirstUseEver;
    }

    public override void Draw()
    {
        var c = this.config;
        ImGui.Text("Job:");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(100);
        if (ImGui.BeginCombo("##js-job", this.job))
        {
            foreach (var abbr in Configuration.DefaultJobOrder)
            {
                if (ImGui.Selectable(abbr + "##js" + abbr, abbr == this.job))
                    this.job = abbr;
            }

            ImGui.EndCombo();
        }

        ImGui.TextDisabled("Ticked = shown for this job. Section = which \"Show these\" group its icon is in.");
        ImGui.TextDisabled("Changes are saved right away.");
        ImGui.Separator();

        var role = Jobs.RoleOfAbbr(this.job);
        var skills = this.plugin.Skills.Skills;
        var done = new HashSet<string>();
        if (!ImGui.BeginTable("##js-table", 2, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH))
            return;
        ImGui.TableSetupColumn("Skill", ImGuiTableColumnFlags.WidthStretch);
        ImGui.TableSetupColumn("Section", ImGuiTableColumnFlags.WidthFixed, 190);
        foreach (var head in skills)
        {
            if ((head.Job != this.job && head.Job != role) || !done.Add(head.Group))
                continue;

            // the chain's names, e.g. "Sentinel / Guardian" (the first line of a group is its head: Group = its name)
            var names = new List<string>();
            Skill first = head;
            foreach (var s in skills)
            {
                if (s.Group == head.Group && s.Job == head.Job)
                {
                    names.Add(s.Name);
                    if (s.Name == s.Group)
                        first = s;
                }
            }

            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            var show = c.SkillShown(this.job, first);
            var section = c.SectionOf(this.job, first);
            if (ImGui.Checkbox(string.Join(" / ", names) + "##jss" + head.Group, ref show))
            {
                c.SetOverride(this.job, first, show, section);
                c.Save();
            }

            ImGui.TableNextColumn();
            ImGui.SetNextItemWidth(180);
            if (ImGui.BeginCombo("##jsc" + head.Group, SkillList.CategoryName(section)))
            {
                foreach (var cat in SkillList.Categories)
                {
                    if (cat == "astdraw")
                        continue;   // the AST Draw section holds only the AST's cards
                    if (ImGui.Selectable(SkillList.CategoryName(cat) + "##jsc" + head.Group + cat, cat == section))
                    {
                        c.SetOverride(this.job, first, show, cat);
                        c.Save();
                    }
                }

                ImGui.EndCombo();
            }
        }

        ImGui.EndTable();
    }
}
