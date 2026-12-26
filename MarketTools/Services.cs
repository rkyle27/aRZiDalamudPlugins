using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace MarketTools;

/// <summary>
/// (12/26) The Dalamud services this plugin uses.
/// </summary>
internal sealed class Services
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;       // every frame: queue, hovered item, alert
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;           // Market alert: message line
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;   // items, recipes, world names
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;           // Hover popup: hovered item, item description
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;   // home world and current world
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    internal static void Initialize(IDalamudPluginInterface pi) => pi.Create<Services>();
}
