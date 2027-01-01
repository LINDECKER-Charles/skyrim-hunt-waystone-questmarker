using WayStonesQuestMarkers.Stones;
using WayStonesQuestMarkers.Generation;
using WayStonesQuestMarkers.Papyrus;
using WayStonesQuestMarkers.Texts;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Strings;

namespace WayStonesQuestMarkers.Verification;

/// <summary>
/// Reads a built mod folder back from disk and compares it with its sources: the way stone table, the texts, the scripts and
/// every installed <c>HuntForTheWayStones.esp</c>. It shares the names and FormIDs of the generator, not its code.
/// </summary>
internal sealed class ModVerifier(StoneTable table, IReadOnlyDictionary<string, ModTexts> texts, ScriptSources sources, string modDirectory)
{
    private readonly List<CheckResult> _checks = [];

    /// <param name="wayStonesMod">Installed plugins, original and translations.</param>
    /// <param name="gameDataDirectory">Folder of the game masters.</param>
    public VerificationResult Verify(IReadOnlyList<string> wayStonesMod, string gameDataDirectory)
    {
        var files = ShippedFile.In(modDirectory);
        Check("Fichiers du mod", $"{ModLayout.Files.Count} fichiers", FileProblems(files));
        if (!_checks[0].Passed)
        {
            return new VerificationResult(_checks, files);
        }

        using var plugin = SkyrimMod.CreateFromBinaryOverlay(ModLayout.PathIn(modDirectory, ModInfo.PluginFileName), SkyrimRelease.SkyrimSE);
        var quests = plugin.Quests.ToDictionary(q => q.FormKey);
        Check("En-tête et enregistrements", $"{ModRecords.All(table).Count} enregistrements, tous ajoutés", RecordProblems(plugin));
        Check("Quêtes de région", $"{table.Regions.Count} quêtes, {table.Stones.Count} objectifs et cibles", table.Regions.SelectMany((r, i) => RegionProblems(quests, r, i)));
        Check("Aucun verrou d'inventaire", "aucun alias « objet de quête »", LockProblems(plugin));
        Check("Textes du journal", $"{GameLanguage.All.Count} langues", TextProblems(plugin));
        Check("Textes du menu", $"{GameLanguage.All.Count} langues, clés du script", MenuProblems());
        Check("Scripts", $"{ModScripts.All.Count} scripts, sources et version", ScriptProblems());
        Check("Propriétés des scripts", "toutes liées, types du script compilé", PropertyProblems(quests));
        Check("Tableaux du script de suivi", $"{table.Stones.Count} way stones, dans l'ordre de la table", ArrayProblems(quests));
        foreach (var path in wayStonesMod)
        {
            using var original = SkyrimMod.CreateFromBinaryOverlay(path, SkyrimRelease.SkyrimSE);
            Check(
                $"Correspondance avec {WayStonesMod.PluginFileName}",
                $"« {Path.GetFileName(Path.GetDirectoryName(path))} », SHA-256 `{FileHash.Sha256(path)}`",
                WayStonesMod.Problems(original, table));
        }

        Check("Lieux", "nom et châtellerie dans les fichiers du jeu", PlaceProblems(gameDataDirectory));
        return new VerificationResult(_checks, files);
    }

    private void Check(string name, string scope, IEnumerable<string> problems) => _checks.Add(new CheckResult(name, scope, [.. problems]));

    private static IEnumerable<string> FileProblems(IReadOnlyList<ShippedFile> files)
    {
        var present = files.Select(f => f.RelativePath).ToList();
        return
        [
            .. ModLayout.Files.Except(present, StringComparer.Ordinal).Select(f => $"{f} : manquant"),
            .. present.Except(ModLayout.Files, StringComparer.Ordinal).Select(f => $"{f} : ne fait pas partie du mod"),
            .. files.Where(f => f.Size == 0).Select(f => $"{f.RelativePath} : vide"),
        ];
    }

    private IEnumerable<string> RecordProblems(ISkyrimModGetter plugin)
    {
        const SkyrimModHeader.HeaderFlag Flags = SkyrimModHeader.HeaderFlag.Small | SkyrimModHeader.HeaderFlag.Localized;
        if (plugin.ModHeader.Flags != Flags)
        {
            yield return $"drapeaux {plugin.ModHeader.Flags} au lieu de {Flags}";
        }

        if (!plugin.ModHeader.MasterReferences.Select(m => m.Master).SequenceEqual(PluginBuilder.Masters))
        {
            yield return $"masters {string.Join(", ", plugin.ModHeader.MasterReferences.Select(m => m.Master))}";
        }

        if (plugin.ModHeader.Description?.StartsWith(ModInfo.VersionStamp, StringComparison.Ordinal) != true)
        {
            yield return $"description sans « {ModInfo.VersionStamp} »";
        }

        var expected = ModRecords.All(table);
        var actual = plugin.EnumerateMajorRecords().ToDictionary(r => r.FormKey, r => r.EditorID);
        foreach (var record in expected.Where(e => actual.GetValueOrDefault(e.Key) != e.Value))
        {
            yield return $"{record.Key} {record.Value} : absent ou renommé";
        }

        foreach (var record in actual.Where(a => !expected.ContainsKey(a.Key)))
        {
            yield return $"{record.Key} {record.Value} : enregistrement inattendu";
        }

        if (plugin.Messages.Any(m => m.Flags.HasFlag(Message.Flag.MessageBox) != (m.FormKey == ModRecords.MissingMessage)))
        {
            yield return "seul le message des way stones absentes doit ouvrir une boîte";
        }

        foreach (var key in actual.Keys.Where(k => k.ID is < 0x800 or > 0xFFF))
        {
            yield return $"{key} hors de la plage des plugins légers";
        }
    }

    private IEnumerable<string> RegionProblems(Dictionary<FormKey, IQuestGetter> quests, string region, int index)
    {
        if (!quests.TryGetValue(ModRecords.RegionQuest(index), out var quest))
        {
            yield return $"{region} : quête absente";
            yield break;
        }

        if (quest.Flags != 0 || quest.Type != Quest.TypeEnum.SideQuest)
        {
            yield return $"{region} : drapeaux {quest.Flags}, type {quest.Type}";
        }

        var stages = quest.Stages.Select(s => (s.Index, Completes: s.LogEntries.Any(l => l.Flags == QuestLogEntry.Flag.CompleteQuest))).ToList();
        if (!stages.SequenceEqual([(PluginBuilder.StartedStage, false), (PluginBuilder.CompletedStage, true)]))
        {
            yield return $"{region} : étapes {string.Join(", ", stages)}";
        }

        var aliases = quest.Aliases.ToDictionary(a => a.ID);
        var stones = table.Of(region);
        if (quest.Objectives.Count != stones.Count || aliases.Count != stones.Count * 2 || quest.Aliases.Select(a => a.Name).Distinct().Count() != aliases.Count)
        {
            yield return $"{region} : {quest.Objectives.Count} objectifs et {aliases.Count} alias";
            yield break;
        }

        foreach (var (stone, objective) in stones.Zip(quest.Objectives))
        {
            var target = objective.Targets.Count == 1 ? aliases.GetValueOrDefault((uint)objective.Targets[0].AliasID) : null;
            if (objective.Index != stone.Objective || target?.Type != QuestAlias.TypeEnum.Reference || target.ForcedReference.FormKey != stone.Chest || target.Flags != Aliases.Lenient)
            {
                yield return $"{region} : l'objectif {objective.Index} ne suit pas {stone}";
            }

            var place = aliases.Values.FirstOrDefault(a => a.Name == PluginBuilder.PlaceAlias(stone.Slot));
            if (place?.Type != QuestAlias.TypeEnum.Location || place.SpecificLocation.FormKey != stone.Place || place.Flags != Aliases.NamedInText)
            {
                yield return $"{region} : lieu de {stone} différent de la table";
            }
        }
    }

    private static IEnumerable<string> LockProblems(ISkyrimModGetter plugin) =>
        from quest in plugin.Quests
        from alias in quest.Aliases
        where alias.Flags is { } flags && flags.HasFlag(QuestAlias.Flag.QuestObject)
        select $"{quest.EditorID} : {alias.Name}";

    /// <summary>Looks up every text of the plugin in the tables of every language, with a reader of its own.</summary>
    private List<string> TextProblems(ISkyrimModGetter plugin)
    {
        var problems = new List<string>();
        foreach (var language in GameLanguage.All)
        {
            var expected = texts[language.TextsName];
            var strings = Table(language, "STRINGS");
            var logs = Table(language, "DLSTRINGS");
            void Expect(IReadOnlyDictionary<uint, string> source, ITranslatedStringGetter? text, string value, string what)
            {
                if ((text as TranslatedString)?.StringsKey is not { } key || source.GetValueOrDefault(key) != value)
                {
                    problems.Add($"{language.Name}, {what} : texte absent ou différent");
                }
            }

            foreach (var (index, region) in table.Regions.Index())
            {
                var quest = plugin.Quests[ModRecords.RegionQuest(index)];
                Expect(strings, quest.Name, expected.Regions[region].Title, $"{region}, titre");
                Expect(logs, quest.Stages[0].LogEntries[0].Entry, expected.Regions[region].Started, $"{region}, début");
                Expect(logs, quest.Stages[1].LogEntries[0].Entry, expected.Regions[region].Completed, $"{region}, fin");
                foreach (var (stone, objective) in table.Of(region).Zip(quest.Objectives))
                {
                    Expect(strings, objective.DisplayText, expected.Objective.Replace(ModTexts.PlaceSlot, $"<Alias=Place{stone.Slot}>", StringComparison.Ordinal), $"{stone}");
                }
            }

            Expect(logs, plugin.Messages[ModRecords.WelcomeMessage].Description, expected.Welcome, "message d'accueil");
            Expect(logs, plugin.Messages[ModRecords.MissingMessage].Description, expected.Missing, "message des way stones absentes");
        }

        return problems;
    }

    private IReadOnlyDictionary<uint, string> Table(GameLanguage language, string extension) =>
        StringTableFile.Read(File.ReadAllBytes(ModLayout.PathIn(modDirectory, ModLayout.StringTable(language, extension))), extension != "STRINGS");

    private IEnumerable<string> MenuProblems()
    {
        var used = PscFile.Keys(File.ReadAllText(sources.PathOf(ModScripts.Config)), MenuTranslations.KeyPrefix);
        foreach (var language in GameLanguage.All)
        {
            var shipped = MenuTranslations.Read(File.ReadAllBytes(ModLayout.PathIn(modDirectory, ModLayout.MenuTranslation(language))));

            // The script appends the value between braces itself: its own keys carry no slot.
            var named = shipped.Keys.Select(k => k.Replace(MenuTranslations.Slot, string.Empty, StringComparison.Ordinal)).ToList();
            foreach (var key in used.Except(named))
            {
                yield return $"{language.Name} : {key} sans texte";
            }

            foreach (var key in named.Except(used))
            {
                yield return $"{language.Name} : {key} jamais affiché";
            }

            foreach (var entry in texts[language.TextsName].Menu.Where(e => shipped.GetValueOrDefault(MenuTranslations.KeyOf(e.Key, e.Value)) != e.Value))
            {
                yield return $"{language.Name} : {entry.Key} différent de la source, ou sous une clé que SkyUI ne cherche pas";
            }
        }
    }

    private IEnumerable<string> ScriptProblems()
    {
        foreach (var script in ModScripts.All)
        {
            var compiled = Pex(script);
            var source = File.ReadAllText(sources.PathOf(script));
            var declared = PscFile.Parse(source);
            if (!compiled.IsNormalizedFor(script))
            {
                yield return $"{script} : trace de la machine de compilation dans le fichier compilé";
            }

            if (compiled.Object.Name != script.Name || compiled.Object.Parent != script.Parent || declared.Parent != script.Parent)
            {
                yield return $"{script} : compilé comme {compiled.Object.Name} extends {compiled.Object.Parent}";
            }

            if (!SameProperties(declared.AutoProperties, compiled.Object.AutoProperties))
            {
                yield return $"{script} : propriétés compilées différentes de la source";
            }

            if (!File.ReadAllBytes(ModLayout.PathIn(modDirectory, ModLayout.ShippedSource(script))).AsSpan().SequenceEqual(ModLayout.CrlfText(sources.PathOf(script))))
            {
                yield return $"{script} : source livrée différente de src/Papyrus";
            }
        }

        var version = PscFile.ReturnedLiteral(File.ReadAllText(sources.PathOf(ModScripts.Tracker)), ModScripts.VersionFunction);
        if (version != ModInfo.Version)
        {
            yield return $"version {version ?? "illisible"} dans {ModScripts.Tracker} au lieu de {ModInfo.Version}";
        }
    }

    private static bool SameProperties(IReadOnlyList<PapyrusProperty> left, IReadOnlyList<PapyrusProperty> right) =>
        left.Count == right.Count && left.All(l => right.Any(l.Matches));

    private IEnumerable<string> PropertyProblems(Dictionary<FormKey, IQuestGetter> quests)
    {
        var tracker = quests[ModRecords.TrackerQuest].VirtualMachineAdapter!;
        var menu = quests[ModRecords.MenuQuest].VirtualMachineAdapter!;
        var aliases = tracker.Aliases.ToDictionary(a => a.Property.Alias, a => a.Scripts.Single());
        IEnumerable<string> problems =
        [
            .. BindingProblems(ModScripts.Tracker, tracker.Scripts),
            .. BindingProblems(ModScripts.Config, menu.Scripts),
            .. BindingProblems(ModScripts.PlayerAlias, [aliases[0]]),
            .. Enumerable.Range(0, table.Stones.Count).SelectMany(i => BindingProblems(ModScripts.ChestAlias, [aliases[(short)(i + 1)]])),
            .. menu.Aliases.Single().Scripts.Single().Name == ModScripts.SkyUiPlayerLoadGameAlias ? Array.Empty<string>() : ["alias du menu sans le script de SkyUI"],
        ];
        foreach (var problem in problems)
        {
            yield return problem;
        }

        for (var i = 0; i < table.Stones.Count; i++)
        {
            if (aliases[(short)(i + 1)].Properties.OfType<IScriptIntPropertyGetter>().Single().Data != i)
            {
                yield return $"alias {i + 1} du suivi : rang différent de {i}";
            }
        }
    }

    private IEnumerable<string> BindingProblems(ShippedScript script, IReadOnlyList<IScriptEntryGetter> attached)
    {
        if (attached.Count != 1 || attached[0].Name != script.Name)
        {
            return [$"{script} non attaché"];
        }

        var bound = attached[0].Properties.ToDictionary(p => p.Name, TypeOf);
        var declared = Pex(script).Object.AutoProperties.Where(p => !p.Hidden).ToDictionary(p => p.Name, p => p.IsArray ? Kind(p.ElementType) + "[]" : Kind(p.Type));
        return
        [
            .. declared.Where(d => bound.GetValueOrDefault(d.Key) != d.Value).Select(d => $"{script}.{d.Key} : {d.Value} attendu, {bound.GetValueOrDefault(d.Key) ?? "non liée"}"),
            .. bound.Keys.Except(declared.Keys).Select(name => $"{script}.{name} inconnue du script"),
        ];
    }

    private static string Kind(string papyrusType) => papyrusType.Equals("Int", StringComparison.OrdinalIgnoreCase) ? "int" : "objet";

    private static string TypeOf(IScriptPropertyGetter property) => property switch
    {
        IScriptObjectPropertyGetter => "objet",
        IScriptObjectListPropertyGetter => "objet[]",
        IScriptIntPropertyGetter => "int",
        IScriptIntListPropertyGetter => "int[]",
        _ => property.GetType().Name,
    };

    private PexFile Pex(ShippedScript script) => PexFile.Read(ModLayout.PathIn(modDirectory, ModLayout.CompiledScript(script)));

    /// <summary>The parallel arrays of the tracker script: same way stone at each rank, and in the alias reporting that rank.</summary>
    private IEnumerable<string> ArrayProblems(Dictionary<FormKey, IQuestGetter> quests)
    {
        var tracker = quests[ModRecords.TrackerQuest];
        var script = tracker.VirtualMachineAdapter!.Scripts.Single();
        IEnumerable<FormKey> Objects(string name) => script.Properties.OfType<IScriptObjectListPropertyGetter>().Single(p => p.Name == name).Objects.Select(o => o.Object.FormKey);
        IEnumerable<int> Ints(string name) => script.Properties.OfType<IScriptIntListPropertyGetter>().Single(p => p.Name == name).Data;

        // A property left unbound is the matter of PropertyProblems.
        bool Is(string name, FormKey expected) => script.Properties.OfType<IScriptObjectPropertyGetter>().All(p => p.Name != name || p.Object.FormKey == expected);
        var regions = table.Regions.ToList();
        (string What, bool Same)[] comparisons =
        [
            (ModScripts.TrackerProperties.RegionQuests, Objects(ModScripts.TrackerProperties.RegionQuests).SequenceEqual(regions.Select((_, i) => ModRecords.RegionQuest(i)))),
            (ModScripts.TrackerProperties.Chests, Objects(ModScripts.TrackerProperties.Chests).SequenceEqual(table.Stones.Select(s => s.Chest))),
            (ModScripts.TrackerProperties.ChestIds, Ints(ModScripts.TrackerProperties.ChestIds).SequenceEqual(table.Stones.Select(s => (int)s.Chest.ID))),
            (ModScripts.TrackerProperties.StoneRegions, Ints(ModScripts.TrackerProperties.StoneRegions).SequenceEqual(table.Stones.Select(s => regions.IndexOf(s.Region)))),
            (ModScripts.TrackerProperties.Objectives, Ints(ModScripts.TrackerProperties.Objectives).SequenceEqual(table.Stones.Select(s => s.Slot * 10))),
            (ModScripts.TrackerProperties.Places, Objects(ModScripts.TrackerProperties.Places).SequenceEqual(table.Stones.Select(s => s.Place))),
            (ModScripts.TrackerProperties.WayStoneNote, Is(ModScripts.TrackerProperties.WayStoneNote, WayStonesMod.Note)),
            (ModScripts.TrackerProperties.WelcomeMessage, Is(ModScripts.TrackerProperties.WelcomeMessage, ModRecords.WelcomeMessage)),
            (ModScripts.TrackerProperties.MissingMessage, Is(ModScripts.TrackerProperties.MissingMessage, ModRecords.MissingMessage)),
            ("alias", tracker.Aliases.Skip(1).Select(a => a.ForcedReference.FormKey).SequenceEqual(table.Stones.Select(s => s.Chest))),
        ];
        return comparisons.Where(c => !c.Same).Select(c => $"{c.What} : ordre ou valeurs différents");
    }

    private IEnumerable<string> PlaceProblems(string gameDataDirectory)
    {
        foreach (var master in table.Stones.GroupBy(s => s.Place.ModKey))
        {
            using var mod = SkyrimMod.CreateFromBinaryOverlay(Path.Combine(gameDataDirectory, master.Key.FileName), SkyrimRelease.SkyrimSE);
            var locations = mod.Locations.ToDictionary(l => l.FormKey);
            foreach (var stone in master)
            {
                var place = locations.GetValueOrDefault(stone.Place);
                var hold = place is null ? null : locations.GetValueOrDefault(place.ParentLocation.FormKey);
                if (place?.Name?.String != stone.PlaceName || hold?.Name?.String != stone.Hold)
                {
                    yield return $"{stone} : « {place?.Name?.String ?? "(absent)"} », « {hold?.Name?.String ?? "(absente)"} » dans le jeu, « {stone.Hold} » dans la table";
                }
            }
        }
    }
}
