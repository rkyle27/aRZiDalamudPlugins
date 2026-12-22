using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using RaidingTools.Windows;

namespace RaidingTools;

/// <summary>
/// (12/06) owner: Dalamud port of the ACT plugin "Party Cooldowns": same features, inside the game.
/// Icons come from the game's own files and the party from the game, so there is no network code at all.
/// The skill list is RaidingTools_Skills.txt built into the dll (same format as the ACT version).
/// (12/22 12:30) owner 1.1.1: no longer copied to the config folder or editable by the user.
/// (12/17) owner: "i want both party cooldowns and damage style (hit labels only, damage info things removed) in one
/// plugins, remove both and a new plugin using party cooldown icon, name "Raiding Tools" party cooldown and hit labels
/// on different pages." -> one settings window with two pages, opened with /raidingtools. No network requests at all.
/// </summary>
public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/raidingtools";   // (12/17) owner: one plugin, one command

    private readonly WindowSystem windowSystem = new("RaidingTools");
    private readonly ConfigWindow configWindow;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        Services.Initialize(pluginInterface);

        // (12/17) owner (2A): first load = copy the settings of the old Party Cooldowns and Damage Style plugins.
        var loaded = Services.PluginInterface.GetPluginConfig() as Configuration;
        var firstLoad = loaded == null;
        if (loaded == null)
        {
            loaded = new Configuration();
            SettingsImport.Run(loaded);
        }

        this.Configuration = loaded;
        this.Configuration.Normalize();
        if (firstLoad)
            this.Configuration.Save();

        this.Skills = new SkillList();
        this.Party = new Party();
        this.Icons = new Icons();
        this.TestParty = new TestParty(this.Configuration);   // (12/22) owner: preview reads its level / jobs from the settings
        this.Swaps = new Swaps(this);   // (12/17) owner: icon swaps
        this.AstDraw = new AstDraw(this);   // (12/22) owner 1.2.0: AST Draw cards (before Cooldowns: its hook calls it)
        this.Cooldowns = new Cooldowns(this);

        // (12/17) owner: hit labels (from Damage Style)
        this.HitLog = new HitLog();
        this.Styler = new FlyTextStyler(this.Configuration, this.HitLog);

        this.Ready = new ReadyCheck(this);   // (12/22) owner: "Ready" page

        this.Overlay = new OverlayWindow(this);
        this.Mudra = new MudraWindow(this);   // (12/22) owner 1.2.0: "Mudra Helper"
        this.JobSkills = new JobSkillsWindow(this);   // (12/22) owner 1.2.0: "Skills per job" window
        this.configWindow = new ConfigWindow(this);
        this.windowSystem.AddWindow(this.Overlay);
        this.windowSystem.AddWindow(this.configWindow);
        this.windowSystem.AddWindow(this.Mudra);   // (12/22) owner 1.2.0
        this.windowSystem.AddWindow(this.JobSkills);   // (12/22) owner 1.2.0

        Services.CommandManager.AddHandler(CommandName, new CommandInfo(this.OnCommand)
        {
            HelpMessage = "Open the Raiding Tools settings.",
        });

        Services.Framework.Update += this.OnFrameworkUpdate;
        Services.PluginInterface.UiBuilder.Draw += this.OnDraw;
        Services.PluginInterface.UiBuilder.OpenConfigUi += this.OpenConfigUi;
        Services.PluginInterface.UiBuilder.OpenMainUi += this.OpenConfigUi;
    }

    public Configuration Configuration { get; }

    public SkillList Skills { get; }

    public Party Party { get; }

    public Icons Icons { get; }

    public TestParty TestParty { get; }

    public Cooldowns Cooldowns { get; }

    public Swaps Swaps { get; }

    public AstDraw AstDraw { get; }   // (12/22) owner 1.2.0

    public MudraWindow Mudra { get; }   // (12/22) owner 1.2.0: "Mudra Helper"

    public JobSkillsWindow JobSkills { get; }   // (12/22) owner 1.2.0: "Skills per job" window

    public HitLog HitLog { get; }

    public FlyTextStyler Styler { get; }

    public OverlayWindow Overlay { get; }

    public ReadyCheck Ready { get; }   // (12/22) owner: "Ready" page

    public void Dispose()
    {
        Services.Framework.Update -= this.OnFrameworkUpdate;
        Services.PluginInterface.UiBuilder.Draw -= this.OnDraw;
        Services.PluginInterface.UiBuilder.OpenConfigUi -= this.OpenConfigUi;
        Services.PluginInterface.UiBuilder.OpenMainUi -= this.OpenConfigUi;
        Services.CommandManager.RemoveHandler(CommandName);
        this.windowSystem.RemoveAllWindows();

        this.Cooldowns.Dispose();
        this.Icons.Dispose();
        this.Styler.Dispose();
        this.HitLog.Dispose();
        this.Ready.Dispose();   // (12/22) owner: "Ready" page
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        this.Party.Refresh();
        this.Ready.Update();   // (12/22) owner: "Ready" page checks (framework thread)
    }

    private void OnDraw()
    {
        var c = this.Configuration;
        if (!this.configWindow.Listening)
        {
            if (Shortcuts.Pressed(c.ShortcutShow))
            {
                c.ShowOverlay = !c.ShowOverlay;
                c.Save();
            }

            if (Shortcuts.Pressed(c.ShortcutLock))
            {
                c.Locked = !c.Locked;
                c.Save();
            }
        }

        this.Overlay.IsOpen = c.ShowOverlay;
        this.Mudra.IsOpen = c.MudraShowOverlay;   // (12/22) owner 1.2.0: Mudra Helper's own "Show overlay"
        this.windowSystem.Draw();
    }

    private void OnCommand(string command, string args) => this.OpenConfigUi();

    private void OpenConfigUi() => this.configWindow.IsOpen = true;
}
