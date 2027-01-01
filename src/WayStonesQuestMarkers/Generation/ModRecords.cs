using WayStonesQuestMarkers.Stones;
using Mutagen.Bethesda.Plugins;

namespace WayStonesQuestMarkers.Generation;

/// <summary>
/// FormIDs and EditorIDs of every record of the plugin. A save stores script state and quest progress by FormID: none
/// of them may ever change. They stay in the range of light plugins that every game version reads (0x800 to 0xFFF).
/// </summary>
internal static class ModRecords
{
    public static readonly FormKey TrackerQuest = Own(0x800);
    public static readonly FormKey MenuQuest = Own(0x801);
    public static readonly FormKey WelcomeMessage = Own(0x802);
    public static readonly FormKey MissingMessage = Own(0x803);

    private const uint FirstRegionQuest = 0x810;

    public static FormKey RegionQuest(int regionIndex) => Own(FirstRegionQuest + (uint)regionIndex);

    /// <summary>Every record of the plugin with its EditorID.</summary>
    public static IReadOnlyDictionary<FormKey, string> All(StoneTable table)
    {
        var records = new Dictionary<FormKey, string>
        {
            [TrackerQuest] = "WayStonesQM_TrackerQuest",
            [MenuQuest] = "WayStonesQM_MenuQuest",
            [WelcomeMessage] = "WayStonesQM_WelcomeMessage",
            [MissingMessage] = "WayStonesQM_MissingMessage",
        };
        foreach (var (index, region) in table.Regions.Index())
        {
            records.Add(RegionQuest(index), $"WayStonesQM_Quest_{char.ToUpperInvariant(region[0])}{region[1..]}");
        }

        return records;
    }

    private static FormKey Own(uint id) => new(ModInfo.PluginKey, id);
}
