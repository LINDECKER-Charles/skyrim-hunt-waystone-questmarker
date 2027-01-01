using System.Text.Json;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace GameAssets;

/// <summary>
/// Way stones and chests placed by "HuntForTheWayStones.esp" in Tamriel, with their placement, and the models of both.
/// Writes waystones.json.
/// </summary>
internal static class WayStones
{
    private static readonly ModKey Plugin = ModKey.FromNameAndExtension("HuntForTheWayStones.esp");
    private static readonly FormKey Stone = new(Plugin, 0xD6F);
    private static readonly FormKey Chest = new(Plugin, 0xD73);
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static int Export(string wayStones, string output)
    {
        using var mod = SkyrimMod.CreateFromBinaryOverlay(new ModPath(Plugin, Path.Combine(wayStones, Plugin.FileName)), SkyrimRelease.SkyrimSE);
        var references = mod.EnumerateMajorRecords<IPlacedObjectGetter>().Where(r => r.Placement is not null).OrderBy(r => r.FormKey.ID).ToList();
        var json = new
        {
            stoneModel = ModelPath(mod.Statics.First(s => s.FormKey == Stone).Model),
            chestModel = ModelPath(mod.Containers.First(c => c.FormKey == Chest).Model),
            stones = PlacedFrom(references, Stone),
            chests = PlacedFrom(references, Chest),
        };
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "waystones.json"), JsonSerializer.Serialize(json, Indented) + "\n");
        Console.WriteLine($"{Plugin}: {json.stones.Count} way stones, {json.chests.Count} chests -> {output}");
        return 0;
    }

    private static string ModelPath(IModelGetter? model) =>
        "meshes/" + (model ?? throw new InvalidOperationException("no model")).File.GivenPath.Replace('\\', '/').ToLowerInvariant();

    private static List<Placed> PlacedFrom(IEnumerable<IPlacedObjectGetter> references, FormKey item) =>
        [.. references.Where(r => r.Base.FormKey == item).Select(r =>
        {
            var (at, turn) = (r.Placement!.Position, r.Placement.Rotation);
            return new Placed(r.FormKey.ID.ToString("X6", null), at.X, at.Y, at.Z, turn.X, turn.Y, turn.Z, r.Scale ?? 1);
        })];

    /// <summary>Position in game units, rotation in radians.</summary>
    private sealed record Placed(string Ref, float X, float Y, float Z, float TurnX, float TurnY, float TurnZ, float Scale);
}
