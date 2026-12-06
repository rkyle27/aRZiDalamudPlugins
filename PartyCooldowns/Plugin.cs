using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using PartyCooldowns.Windows;

namespace PartyCooldowns;

/// <summary>
/// (12/06) owner: Dalamud port of the ACT plugin "Party Cooldowns": same features, inside the game.
/// Icons come from the game's own files and the party from the game, so there is no network code at all.
/// The skill list is PartyCooldowns_Skills.txt in the plugin config folder (same format as the ACT version),
/// editable, and reloads when it is saved. Settings: /partycd.
/// </summary>
public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/partycd";

    private readonly WindowSystem windowSystem = new("PartyCooldowns");
    private readonly ConfigWindow configWindow;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        Services.Initialize(pluginInterface);
        this.Configuration = Services.PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        this.Configuration.Normalize();

        this.Skills = new SkillList();
        this.Party = new Party();
        this.Icons = new Icons();
        this.TestParty = new TestParty();
        this.Cooldowns = new Cooldowns(this);

        this.Overlay = new OverlayWindow(this);
        this.configWindow = new ConfigWindow(this);
        this.windowSystem.AddWindow(this.Overlay);
        this.windowSystem.AddWindow(this.configWindow);

        Services.CommandManager.AddHandler(CommandName, new CommandInfo(this.OnCommand)
        {
            HelpMessage = "Open the Party Cooldowns settings.",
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

    public OverlayWindow Overlay { get; }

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
    }

    private void OnFrameworkUpdate(IFramework framework)
    {
        this.Party.Refresh();
        this.Skills.CheckForChanges();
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
        this.windowSystem.Draw();
    }

    private void OnCommand(string command, string args) => this.OpenConfigUi();

    private void OpenConfigUi() => this.configWindow.IsOpen = true;
}
