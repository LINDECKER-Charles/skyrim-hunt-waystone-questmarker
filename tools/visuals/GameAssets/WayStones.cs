using System.Text.Json;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace GameAssets;

/// <summary>
/// Chests placed by "HuntForTheWayStones.esp" in Tamriel, with their position on the world map, and the models of the
/// way stone and of its chest. Writes waystones.json.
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
        var chests = mod.EnumerateMajorRecords<IPlacedObjectGetter>()
            .Where(r => r.Base.FormKey == Chest && r.Placement is not null)
            .OrderBy(r => r.FormKey.ID)
            .Select(r => new Placed(r.FormKey.ID.ToString("X6", null), Math.Round(r.Placement!.Position.X, 1), Math.Round(r.Placement.Position.Y, 1)))
            .ToList();
        var json = new
        {
            stoneModel = ModelPath(mod.Statics.First(s => s.FormKey == Stone).Model),
            chestModel = ModelPath(mod.Containers.First(c => c.FormKey == Chest).Model),
            chests,
        };
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "waystones.json"), JsonSerializer.Serialize(json, Indented) + "\n");
        Console.WriteLine($"{Plugin}: {chests.Count} chests -> {output}");
        return 0;
    }

    private static string ModelPath(IModelGetter? model) =>
        "meshes/" + (model ?? throw new InvalidOperationException("no model")).File.GivenPath.Replace('\\', '/').ToLowerInvariant();

    private sealed record Placed(string Ref, double X, double Y);
}
