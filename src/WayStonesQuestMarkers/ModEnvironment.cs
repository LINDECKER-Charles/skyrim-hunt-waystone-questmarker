using WayStonesQuestMarkers.Stones;
using WayStonesQuestMarkers.Game;
using WayStonesQuestMarkers.Mo2;

namespace WayStonesQuestMarkers;

/// <summary>What the build reads on this machine: the game, and every <c>HuntForTheWayStones.esp</c> MO2 provides.</summary>
/// <param name="WayStonesMod">The original and its translations: all must match the way stone table.</param>
internal sealed record ModEnvironment(Mo2Instance Mo2, GameInstallation Game, IReadOnlyList<string> WayStonesMod)
{
    /// <param name="mo2Ini">ModOrganizer.ini to use; by default, the global instance that holds Hunt For The Way Stones.</param>
    /// <param name="wayStonesMod">Plugin to use instead of those of MO2.</param>
    public static ModEnvironment Resolve(string? mo2Ini, string? wayStonesMod)
    {
        var inis = mo2Ini is not null
            ? [mo2Ini]
            : Mo2Instance.FindGlobalInstanceInis(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
        foreach (var instance in inis.Select(Mo2Instance.Load))
        {
            var plugins = wayStonesMod is not null ? [Path.GetFullPath(wayStonesMod)] : ProvidersIn(instance.ModsDirectory);
            if (plugins.Count > 0)
            {
                return new ModEnvironment(instance, GameInstallation.Load(instance.GamePath), plugins);
            }
        }

        throw new ModException($"{Stones.WayStonesMod.PluginFileName} introuvable dans les instances MO2 : installer Hunt For The Way Stones, ou passer --mo2-ini ou --way-stones.");
    }

    private static List<string> ProvidersIn(string modsDirectory) =>
        Directory.Exists(modsDirectory)
            ? [.. Directory.EnumerateDirectories(modsDirectory)
                .Select(mod => Path.Combine(mod, Stones.WayStonesMod.PluginFileName))
                .Where(File.Exists)
                .Order(StringComparer.OrdinalIgnoreCase)]
            : [];
}
