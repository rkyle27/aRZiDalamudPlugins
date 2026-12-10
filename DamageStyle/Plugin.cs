using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using DamageStyle.Windows;

namespace DamageStyle;

/// <summary>
/// (12/06) owner: "I want another plugin but on another repo, its combination of damageinfo and damage fonts.
/// But i want additional feature that when damage or heal or whatever is critical hit, direct hit or both
/// (critical direct hit) it will say so like on photos."
/// (12/06, 02:50) owner: "remove damage font then. I dont need it. Just damage info with additional texts."
/// (12/06, 09:24) owner chose positionals option A: the table is built in (PositionalTable.cs), nothing is downloaded.
/// (12/06, 10:25) owner switched to B: "just make the plugin use it everyload like damageinfo" -> PositionalSheet.cs.
/// Damage Style changes the game's own fly text; it sends nothing about the player anywhere. Its ONLY network request
/// is downloading DamageInfo's public positional table (PositionalSheet.cs) when it loads.
/// </summary>
public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/dmgstyle";

    public Configuration Configuration { get; }
    public HitLog HitLog { get; }
    public Positionals Positionals { get; }
    public FlyTextStyler Styler { get; }
    public CastBars CastBars { get; }
    public LabelAligner LabelAligner { get; } // (12/10) owner: label position option A

    private readonly WindowSystem windowSystem = new("DamageStyle");
    private readonly ConfigWindow configWindow;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        Services.Initialize(pluginInterface);
        this.Configuration = Services.PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        this.HitLog = new HitLog();
        this.Positionals = new Positionals(this.Configuration);
        this.Styler = new FlyTextStyler(this.Configuration, this.HitLog, this.Positionals);
        this.CastBars = new CastBars(this.Configuration);
        this.LabelAligner = new LabelAligner(this.Configuration); // (12/10) owner: label position option A

        this.configWindow = new ConfigWindow(this);
        this.windowSystem.AddWindow(this.configWindow);

        Services.CommandManager.AddHandler(CommandName, new CommandInfo(this.OnCommand)
        {
            HelpMessage = "Open the Damage Style settings.",
        });

        Services.PluginInterface.UiBuilder.Draw += this.windowSystem.Draw;
        Services.PluginInterface.UiBuilder.OpenConfigUi += this.OpenConfigUi;
        Services.PluginInterface.UiBuilder.OpenMainUi += this.OpenConfigUi;
    }

    public void Dispose()
    {
        Services.PluginInterface.UiBuilder.Draw -= this.windowSystem.Draw;
        Services.PluginInterface.UiBuilder.OpenConfigUi -= this.OpenConfigUi;
        Services.PluginInterface.UiBuilder.OpenMainUi -= this.OpenConfigUi;
        Services.CommandManager.RemoveHandler(CommandName);
        this.windowSystem.RemoveAllWindows();

        this.LabelAligner.Dispose(); // (12/10) owner: label position option A
        this.CastBars.Dispose();
        this.Styler.Dispose();
        this.Positionals.Dispose();
        this.HitLog.Dispose();
    }

    private void OnCommand(string command, string args) => this.OpenConfigUi();

    private void OpenConfigUi() => this.configWindow.IsOpen = true;
}
