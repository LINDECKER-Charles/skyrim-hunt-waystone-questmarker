using Mutagen.Bethesda.Plugins;

namespace WayStonesQuestMarkers.Stones;

/// <summary>One row of <c>data/waystones.csv</c>.</summary>
/// <param name="Region">Key of the region and of its quest, as in the text files.</param>
/// <param name="Slot">Position in the region, from 1.</param>
/// <param name="Stone">Placed reference of the way stone itself.</param>
/// <param name="Chest">Placed reference of its chest: what the player opens, and what the marker points to.</param>
/// <param name="Hold">English name of the hold <paramref name="Place"/> belongs to, to check the row.</param>
/// <param name="Place">Nearest location the game names.</param>
/// <param name="PlaceName">English name of the location, to check the row; the game shows its own.</param>
internal sealed record StoneEntry(string Region, int Slot, FormKey Stone, FormKey Chest, string Hold, FormKey Place, string PlaceName)
{
    /// <summary>Journal index of the objective.</summary>
    public ushort Objective => (ushort)(Slot * 10);

    public override string ToString() => $"{Region} {Slot}, {PlaceName} ({Chest})";
}
