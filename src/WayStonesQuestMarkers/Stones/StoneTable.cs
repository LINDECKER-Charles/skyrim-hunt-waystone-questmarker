using System.Globalization;
using Mutagen.Bethesda.Plugins;

namespace WayStonesQuestMarkers.Stones;

/// <summary>
/// The 16 way stones grouped by region, in the order of every array of the tracker script. That order is part of the
/// save format: it must not change between releases.
/// </summary>
internal sealed class StoneTable
{
    public const int RegionCount = 5;
    public const int StoneCount = 16;

    private static readonly string[] Header = ["region", "slot", "stone_ref", "chest_ref", "hold", "place", "place_name"];

    private StoneTable(IReadOnlyList<StoneEntry> stones)
    {
        Stones = stones;
        Regions = [.. stones.Select(s => s.Region).Distinct()];
    }

    public IReadOnlyList<StoneEntry> Stones { get; }

    /// <summary>Region keys, in quest order.</summary>
    public IReadOnlyList<string> Regions { get; }

    public IReadOnlyList<StoneEntry> Of(string region) => [.. Stones.Where(s => s.Region == region)];

    /// <summary>Index in <see cref="Regions"/> of the region of <paramref name="stone"/>.</summary>
    public int RegionIndexOf(StoneEntry stone) => Regions.Index().First(r => r.Item == stone.Region).Index;

    public static StoneTable Load(string path) => Parse(File.ReadAllText(path));

    public static StoneTable Parse(string csv)
    {
        var rows = Csv.Parse(csv);
        if (rows.Count == 0 || !rows[0].SequenceEqual(Header))
        {
            throw new ModException($"Table des way stones : en-tête attendu {string.Join(",", Header)}.");
        }

        var stones = rows.Skip(1).Select((row, i) => ParseRow(row, i + 2)).ToList();
        var problems = Problems(stones).ToList();
        return problems.Count == 0 ? new StoneTable(stones) : throw ModException.WithDetails("Table des way stones invalide :", problems);
    }

    private static StoneEntry ParseRow(IReadOnlyList<string> row, int line)
    {
        if (row.Count != Header.Length
            || !int.TryParse(row[1], NumberStyles.None, CultureInfo.InvariantCulture, out var slot)
            || !uint.TryParse(row[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var stone)
            || !uint.TryParse(row[3], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var chest)
            || !FormKey.TryFactory(row[5], out var place))
        {
            throw new ModException($"Table des way stones, ligne {line} illisible : {string.Join(",", row)}");
        }

        return new StoneEntry(row[0], slot, new FormKey(WayStonesMod.PluginKey, stone), new FormKey(WayStonesMod.PluginKey, chest), row[4], place, row[6]);
    }

    private static IEnumerable<string> Problems(List<StoneEntry> stones)
    {
        if (stones.Count != StoneCount)
        {
            yield return $"{stones.Count} way stones au lieu de {StoneCount}";
        }

        var regions = stones.GroupBy(s => s.Region).ToList();
        if (regions.Count != RegionCount)
        {
            yield return $"{regions.Count} régions au lieu de {RegionCount}";
        }

        if (!regions.SelectMany(r => r).SequenceEqual(stones))
        {
            yield return "les way stones d'une région doivent se suivre";
        }

        foreach (var region in regions.Where(r => !r.Select(s => s.Slot).SequenceEqual(Enumerable.Range(1, r.Count()))))
        {
            yield return $"{region.Key} : rangs {string.Join(", ", region.Select(s => s.Slot))}";
        }

        foreach (var duplicate in stones.SelectMany(s => new[] { s.Stone, s.Chest, s.Place }).GroupBy(k => k).Where(g => g.Count() > 1))
        {
            yield return $"référence {duplicate.Key} en double";
        }
    }
}
