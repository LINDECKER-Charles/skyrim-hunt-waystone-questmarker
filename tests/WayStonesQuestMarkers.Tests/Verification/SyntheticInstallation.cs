using WayStonesQuestMarkers.Stones;
using WayStonesQuestMarkers.Generation;
using WayStonesQuestMarkers.Papyrus;
using WayStonesQuestMarkers.Tests.Papyrus;
using WayStonesQuestMarkers.Texts;
using WayStonesQuestMarkers.Verification;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace WayStonesQuestMarkers.Tests.Verification;

/// <summary>
/// A game folder and a Hunt For The Way Stones reduced to what the build reads, and a mod folder built from them: the tests run
/// without the game. Each mutator alters one input before its file is written.
/// </summary>
internal sealed class SyntheticInstallation : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("wqm-verify-").FullName;
    private readonly Workspace _repository = Workspace.Locate();

    public SyntheticInstallation()
    {
        Table = StoneTable.Load(_repository.StoneTable);
        Texts = ModTexts.LoadAll(_repository.TextsDirectory, Table);
        Original = WayStonesModPlugin();
    }

    public StoneTable Table { get; }

    public IReadOnlyDictionary<string, ModTexts> Texts { get; }

    /// <summary>Hunt For The Way Stones, before it is written.</summary>
    public SkyrimMod Original { get; }

    /// <summary>Hold the game gives to the first place of the table; that of the table by default.</summary>
    public string? HoldOfFirstPlace { get; set; }

    public string ModDirectory => Path.Combine(_root, "mod");

    private string OriginalPath => Path.Combine(_root, "Hunt For The Way Stones", WayStonesMod.PluginFileName);

    private string GameData => Path.Combine(_root, "Data");

    public void Dispose() => Directory.Delete(_root, recursive: true);

    public void BuildMod(Action<SkyrimMod>? mutate = null)
    {
        var mod = new PluginBuilder(Table, Texts).Build();
        mutate?.Invoke(mod);
        StringTables.WritePlugin(mod, ModDirectory, Path.Combine(_root, "strings"));
        ModLayout.AddMenuTranslations(ModDirectory, Texts);

        var sources = ScriptSources.Of(_repository);
        var compiled = Directory.CreateDirectory(Path.Combine(_root, "pex")).FullName;
        foreach (var script in ModScripts.All)
        {
            File.WriteAllBytes(Path.Combine(compiled, script.CompiledFileName), PexBuilder.Build(PscFile.Parse(File.ReadAllText(sources.PathOf(script)))));
        }

        ModLayout.AddScripts(ModDirectory, new CompiledScripts(compiled, string.Empty), sources);
    }

    public VerificationResult Verify()
    {
        Write(Original, OriginalPath);
        foreach (var master in Table.Stones.GroupBy(s => s.Place.ModKey))
        {
            var mod = new SkyrimMod(master.Key, SkyrimRelease.SkyrimSE);
            foreach (var stone in master)
            {
                var hold = new Location(mod.GetNextFormKey(), SkyrimRelease.SkyrimSE) { Name = stone == Table.Stones[0] ? HoldOfFirstPlace ?? stone.Hold : stone.Hold };
                mod.Locations.Add(hold);
                var place = new Location(stone.Place, SkyrimRelease.SkyrimSE) { Name = stone.PlaceName };
                place.ParentLocation.SetTo(hold);
                mod.Locations.Add(place);
            }

            Write(mod, Path.Combine(GameData, master.Key.FileName));
        }

        return new ModVerifier(Table, Texts, ScriptSources.Of(_repository), ModDirectory).Verify([OriginalPath], GameData);
    }

    public static PlacedObject Placed(FormKey key, FormKey item)
    {
        var reference = new PlacedObject(key, SkyrimRelease.SkyrimSE);
        reference.Base.SetTo(item);
        return reference;
    }

    private SkyrimMod WayStonesModPlugin()
    {
        var mod = new SkyrimMod(WayStonesMod.PluginKey, SkyrimRelease.SkyrimSE);
        mod.Statics.Add(new Static(WayStonesMod.WayStone, SkyrimRelease.SkyrimSE));
        mod.Books.Add(new Book(WayStonesMod.Note, SkyrimRelease.SkyrimSE));
        var chest = new Container(WayStonesMod.Chest, SkyrimRelease.SkyrimSE) { Items = [] };
        chest.Items.Add(new ContainerEntry { Item = new ContainerItem { Item = new FormLink<IItemGetter>(WayStonesMod.Note), Count = 1 } });
        mod.Containers.Add(chest);

        var cell = new Cell(new FormKey(mod.ModKey, 0x901), SkyrimRelease.SkyrimSE);
        mod.Worldspaces.Add(new Worldspace(new FormKey(mod.ModKey, 0x902), SkyrimRelease.SkyrimSE) { TopCell = cell });
        foreach (var stone in Table.Stones)
        {
            cell.Temporary.Add(Placed(stone.Chest, WayStonesMod.Chest));
            cell.Temporary.Add(Placed(stone.Stone, WayStonesMod.WayStone));
        }

        return mod;
    }

    private static void Write(SkyrimMod mod, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        mod.WriteToBinary(path, new BinaryWriteParameters
        {
            LowerRangeDisallowedHandler = new NoCheckIfLowerRangeDisallowed(),
            FormIDCompaction = FormIDCompactionOption.NoCheck,
        });
    }
}
