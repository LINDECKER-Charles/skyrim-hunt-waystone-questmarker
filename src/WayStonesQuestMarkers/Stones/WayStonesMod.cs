using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace WayStonesQuestMarkers.Stones;

/// <summary>
/// What this mod relies on in <c>HuntForTheWayStones.esp</c>, by mrstiffy, checked against the installed plugin. A
/// translation keeps the same FormIDs and passes; a copy that moved them, or turned the plugin into a master, is refused.
/// </summary>
internal static class WayStonesMod
{
    public const string PluginFileName = "HuntForTheWayStones.esp";

    public static readonly ModKey PluginKey = ModKey.FromFileName(PluginFileName);

    /// <summary>Way stone standing next to each chest.</summary>
    public static readonly FormKey WayStone = new(PluginKey, 0xD6F);

    public static readonly FormKey Chest = new(PluginKey, 0xD73);

    /// <summary>Note held once by every chest: a chest without it was emptied.</summary>
    public static readonly FormKey Note = new(PluginKey, 0xD74);

    public static void Check(ISkyrimModGetter plugin, StoneTable table)
    {
        var problems = Problems(plugin, table).ToList();
        if (problems.Count > 0)
        {
            throw ModException.WithDetails($"{PluginFileName} ne correspond pas à la table des way stones :", problems);
        }
    }

    public static IEnumerable<string> Problems(ISkyrimModGetter plugin, StoneTable table)
    {
        // The engine keeps every reference of a plain .esp in memory. In a master it only keeps those flagged persistent,
        // which the chests are not. A light plugin had to renumber them: some FormIDs are above 0xFFF.
        const SkyrimModHeader.HeaderFlag Masters = SkyrimModHeader.HeaderFlag.Master | SkyrimModHeader.HeaderFlag.Small;
        if ((plugin.ModHeader.Flags & Masters) != 0)
        {
            yield return $"plugin converti en {plugin.ModHeader.Flags & Masters}";
        }

        var chest = plugin.Containers.FirstOrDefault(c => c.FormKey == Chest);
        if (chest?.Items?.Where(i => i.Item.Item.FormKey == Note).Sum(i => i.Item.Count) != 1)
        {
            yield return "le coffre ne contient pas une note";
        }

        if (chest?.Flags.HasFlag(Container.Flag.Respawns) == true)
        {
            yield return "le coffre se remplit de nouveau";
        }

        var placed = plugin.EnumerateMajorRecords<IPlacedObjectGetter>().ToDictionary(r => r.FormKey, r => r.Base.FormKey);
        foreach (var stone in table.Stones)
        {
            if (placed.GetValueOrDefault(stone.Chest) != Chest)
            {
                yield return $"{stone} : coffre absent";
            }

            if (placed.GetValueOrDefault(stone.Stone) != WayStone)
            {
                yield return $"{stone} : pierre {stone.Stone} absente";
            }
        }

        foreach (var unknown in placed.Where(p => p.Value == Chest).Select(p => p.Key).Except(table.Stones.Select(s => s.Chest)))
        {
            yield return $"coffre {unknown} absent de la table";
        }
    }
}
