using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using RetainerTools.Windows;

namespace RetainerTools;

/// <summary>
/// (12/19) owner: new plugin "Retainer Tools" v1.0.0 with two pages:
/// "Undercut Price" (Penny Pincher-like price copy, with a fixed or random undercut amount and an /echo line) and
/// "Retainer History" (a window next to the Markets window with the sales read from "View sale history.").
/// No network code at all. Settings and saved sales are kept in Dalamud's plugin config file.
/// </summary>
public sealed class Plugin : IDalamudPlugin
{
    private const string CommandName = "/retainertools";

    private readonly WindowSystem windowSystem = new("RetainerTools");
    private readonly ConfigWindow configWindow;
    private readonly HistoryWindow historyWindow;

    public Plugin(IDalamudPluginInterface pluginInterface)
    {
        Services.Initialize(pluginInterface);

        this.Configuration = Services.PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        this.Configuration.Normalize();

        this.Copier = new UndercutCopier(this.Configuration);
        this.SaleHistory = new SaleHistory(this.Configuration);

        this.configWindow = new ConfigWindow(this);
        this.historyWindow = new HistoryWindow(this);
        this.windowSystem.AddWindow(this.configWindow);
        this.windowSystem.AddWindow(this.historyWindow);

        Services.CommandManager.AddHandler(CommandName, new CommandInfo(this.OnCommand)
        {
            HelpMessage = "Opens the Retainer Tools settings",
        });

        Services.PluginInterface.UiBuilder.Draw += this.OnDraw;
        Services.PluginInterface.UiBuilder.OpenConfigUi += this.OpenConfigUi;
        Services.PluginInterface.UiBuilder.OpenMainUi += this.OpenConfigUi;
    }

    public Configuration Configuration { get; }

    public UndercutCopier Copier { get; }

    public SaleHistory SaleHistory { get; }

    public void Dispose()
    {
        Services.PluginInterface.UiBuilder.Draw -= this.OnDraw;
        Services.PluginInterface.UiBuilder.OpenConfigUi -= this.OpenConfigUi;
        Services.PluginInterface.UiBuilder.OpenMainUi -= this.OpenConfigUi;
        Services.CommandManager.RemoveHandler(CommandName);
        this.windowSystem.RemoveAllWindows();

        this.Copier.Dispose();
        this.SaleHistory.Dispose();
    }

    private void OnDraw()
    {
        this.historyWindow.Follow();
        this.windowSystem.Draw();
    }

    private void OnCommand(string command, string args) => this.OpenConfigUi();

    private void OpenConfigUi() => this.configWindow.IsOpen = true;
}
