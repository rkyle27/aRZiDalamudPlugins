using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace RetainerTools;

/// <summary>
/// (12/19) The Dalamud services this plugin uses.
/// </summary>
internal sealed class Services
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;           // Undercut Price: /echo line
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;   // Undercut Price: item names
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;           // Retainer History: Markets window
    [PluginService] internal static IAddonLifecycle AddonLifecycle { get; private set; } = null!;
    [PluginService] internal static IMarketBoard MarketBoard { get; private set; } = null!;   // Undercut Price: current listings
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;   // Retainer History: character id
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    internal static void Initialize(IDalamudPluginInterface pi) => pi.Create<Services>();
}
