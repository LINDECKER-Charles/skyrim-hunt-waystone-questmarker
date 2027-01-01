using WayStonesQuestMarkers.Stones;
using WayStonesQuestMarkers.Papyrus;
using WayStonesQuestMarkers.Texts;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Strings;
using Noggog;

namespace WayStonesQuestMarkers.Generation;

/// <summary>
/// Builds the plugin from the way stone table and the texts: a hidden tracker quest, the quest of the menu, and one
/// journal quest per region. It only adds records: nothing of the game nor of Hunt For The Way Stones is overridden.
/// </summary>
internal sealed class PluginBuilder(StoneTable table, IReadOnlyDictionary<string, ModTexts> texts)
{
    public const ushort StartedStage = 10;
    public const ushort CompletedStage = 100;

    /// <summary>Header version read by every Special Edition runtime.</summary>
    public const float HeaderVersion = 1.70f;

    /// <summary>Start Game Enabled, with the bit the Creation Kit writes along with it.</summary>
    public const Quest.Flag AlwaysOn = (Quest.Flag)0x11;

    /// <summary>Record version of Special Edition and quest version, as the Creation Kit writes them.</summary>
    public const ushort FormVersion = 44;
    public const byte QuestFormVersion = 255;

    private const byte RegionQuestPriority = 50;

    /// <summary>Time the welcome notification stays on screen; 2 on those of the game.</summary>
    private const uint WelcomeSeconds = 6;

    public static readonly IReadOnlyList<ModKey> Masters = [ModKey.FromFileName("Skyrim.esm"), WayStonesMod.PluginKey];

    private readonly IReadOnlyDictionary<FormKey, string> _editorIds = ModRecords.All(table);

    public static string ChestAlias(int slot) => $"Chest{slot}";

    public static string PlaceAlias(int slot) => $"Place{slot}";

    public static uint ChestAliasId(int slot) => (uint)slot - 1;

    /// <summary>The places come after the chests of the region.</summary>
    public static uint PlaceAliasId(int slot, int regionSize) => (uint)(slot - 1 + regionSize);

    /// <summary>Alias of a chest in the tracker quest: 0 is the player.</summary>
    public static uint TrackerAliasId(int stoneIndex) => (uint)stoneIndex + 1;

    public SkyrimMod Build()
    {
        var mod = new SkyrimMod(ModInfo.PluginKey, SkyrimRelease.SkyrimSE, HeaderVersion);
        mod.ModHeader.Flags |= SkyrimModHeader.HeaderFlag.Small | SkyrimModHeader.HeaderFlag.Localized;
        mod.ModHeader.Author = ModInfo.Author;
        mod.ModHeader.Description = $"{ModInfo.VersionStamp} journal quests and markers for the 16 way stones of Hunt For The Way Stones.";
        mod.ModHeader.MasterReferences.SetTo(Masters.Select(m => new MasterReference { Master = m }));

        mod.Quests.Add(TrackerQuest());
        mod.Quests.Add(MenuQuest());
        foreach (var (index, region) in table.Regions.Index())
        {
            mod.Quests.Add(RegionQuest(index, region));
        }

        var welcome = NewMessage(ModRecords.WelcomeMessage, t => t.Welcome);
        welcome.DisplayTime = WelcomeSeconds;
        mod.Messages.Add(welcome);

        // Without a button of its own, the game adds "OK".
        var missing = NewMessage(ModRecords.MissingMessage, t => t.Missing);
        missing.Flags = Message.Flag.MessageBox;
        mod.Messages.Add(missing);

        mod.ModHeader.Stats.NextFormID = _editorIds.Keys.Max(k => k.ID) + 1;
        return mod;
    }

    private Quest TrackerQuest()
    {
        var quest = NewQuest(ModRecords.TrackerQuest);
        quest.Flags = AlwaysOn;
        quest.Aliases.Add(Aliases.Player());
        foreach (var (index, stone) in table.Stones.Index())
        {
            quest.Aliases.Add(Aliases.Reference(TrackerAliasId(index), $"Chest{index + 1:00}", Aliases.Lenient, stone.Chest));
        }

        quest.NextAliasID = TrackerAliasId(table.Stones.Count);
        quest.VirtualMachineAdapter = ScriptBindings.Adapter(
            quest.FormKey,
            ScriptBindings.Script(
                ModScripts.Tracker,
                ScriptBindings.Objects(ModScripts.TrackerProperties.RegionQuests, table.Regions.Select((_, i) => ModRecords.RegionQuest(i))),
                ScriptBindings.Objects(ModScripts.TrackerProperties.Chests, table.Stones.Select(s => s.Chest)),
                ScriptBindings.Ints(ModScripts.TrackerProperties.ChestIds, table.Stones.Select(s => (int)s.Chest.ID)),
                ScriptBindings.Ints(ModScripts.TrackerProperties.StoneRegions, table.Stones.Select(table.RegionIndexOf)),
                ScriptBindings.Ints(ModScripts.TrackerProperties.Objectives, table.Stones.Select(s => (int)s.Objective)),
                ScriptBindings.Objects(ModScripts.TrackerProperties.Places, table.Stones.Select(s => s.Place)),
                ScriptBindings.Object(ModScripts.TrackerProperties.WayStoneNote, WayStonesMod.Note),
                ScriptBindings.Object(ModScripts.TrackerProperties.WelcomeMessage, ModRecords.WelcomeMessage),
                ScriptBindings.Object(ModScripts.TrackerProperties.MissingMessage, ModRecords.MissingMessage)),
            [
                (Aliases.PlayerId, ScriptBindings.Script(ModScripts.PlayerAlias, ScriptBindings.Object(ModScripts.PlayerAliasNote, WayStonesMod.Note))),
                .. table.Stones.Select((_, i) => (TrackerAliasId(i), ScriptBindings.Script(ModScripts.ChestAlias, ScriptBindings.Int(ModScripts.ChestAliasIndex, i)))),
            ]);
        return quest;
    }

    private Quest MenuQuest()
    {
        var quest = NewQuest(ModRecords.MenuQuest);
        quest.Flags = AlwaysOn;
        quest.Aliases.Add(Aliases.Player());
        quest.NextAliasID = Aliases.PlayerId + 1;
        quest.VirtualMachineAdapter = ScriptBindings.Adapter(
            quest.FormKey,
            ScriptBindings.Script(ModScripts.Config, ScriptBindings.Object(ModScripts.ConfigTracker, ModRecords.TrackerQuest)),
            [(Aliases.PlayerId, ScriptBindings.Script(ModScripts.SkyUiPlayerLoadGameAlias))]);
        return quest;
    }

    /// <summary>Not Run Once: starting the quest again after it was hidden resets its stages and objectives.</summary>
    private Quest RegionQuest(int index, string region)
    {
        var stones = table.Of(region);
        var quest = NewQuest(ModRecords.RegionQuest(index));
        quest.Name = Translated(t => t.Regions[region].Title);
        quest.Type = Quest.TypeEnum.SideQuest;
        quest.Priority = RegionQuestPriority;
        quest.Stages.Add(Stage(StartedStage, Translated(t => t.Regions[region].Started), flags: null));
        quest.Stages.Add(Stage(CompletedStage, Translated(t => t.Regions[region].Completed), QuestLogEntry.Flag.CompleteQuest));
        foreach (var stone in stones)
        {
            quest.Aliases.Add(Aliases.Reference(ChestAliasId(stone.Slot), ChestAlias(stone.Slot), Aliases.Lenient, stone.Chest));
            var objective = new QuestObjective
            {
                Index = stone.Objective,
                Flags = 0,
                DisplayText = Translated(t => t.ObjectiveFor(Aliases.TextTag(PlaceAlias(stone.Slot)))),
            };
            objective.Targets.Add(new QuestObjectiveTarget { AliasID = (int)ChestAliasId(stone.Slot) });
            quest.Objectives.Add(objective);
        }

        foreach (var stone in stones)
        {
            quest.Aliases.Add(Aliases.Place(PlaceAliasId(stone.Slot, stones.Count), PlaceAlias(stone.Slot), Aliases.NamedInText, stone.Place));
        }

        quest.NextAliasID = PlaceAliasId(stones.Count, stones.Count) + 1;
        return quest;
    }

    private Quest NewQuest(FormKey key) => new(key, SkyrimRelease.SkyrimSE)
    {
        EditorID = _editorIds[key],
        FormVersion = FormVersion,
        QuestFormVersion = QuestFormVersion,
        Type = Quest.TypeEnum.None,
    };

    private Message NewMessage(FormKey key, Func<ModTexts, string> text) => new(key, SkyrimRelease.SkyrimSE)
    {
        EditorID = _editorIds[key],
        FormVersion = FormVersion,
        Description = Translated(text),

        // Unused by the game, always four bytes in its own messages.
        INAM = new byte[4],
    };

    private static QuestStage Stage(ushort index, TranslatedString log, QuestLogEntry.Flag? flags)
    {
        var stage = new QuestStage { Index = index };
        stage.LogEntries.Add(new QuestLogEntry { Flags = flags ?? 0, Entry = log });
        return stage;
    }

    private TranslatedString Translated(Func<ModTexts, string> text) =>
        new(Language.English, StringTables.Written.Select(w => new KeyValuePair<Language, string>(w.Language, text(texts[w.TextsName]))));
}
