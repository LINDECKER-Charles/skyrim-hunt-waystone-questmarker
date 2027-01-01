using WayStonesQuestMarkers.Stones;
using WayStonesQuestMarkers.Generation;
using WayStonesQuestMarkers.Papyrus;
using WayStonesQuestMarkers.Texts;
using WayStonesQuestMarkers.Verification;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Skyrim;

namespace WayStonesQuestMarkers.Tests.Verification;

/// <summary>The mod passes as built; each alteration of one file is caught by the check meant for it, and by it alone.</summary>
public sealed class ModVerifierTests : IDisposable
{
    private readonly SyntheticInstallation _installation = new();

    public void Dispose() => _installation.Dispose();

    [Fact]
    public void TheModAsBuiltPassesEveryCheck()
    {
        _installation.BuildMod();

        var result = _installation.Verify();

        Assert.Empty(result.Checks.SelectMany(c => c.Problems));
        Assert.Equal(11, result.Checks.Count);
        Assert.Equal(ModLayout.Files, result.Files.Select(f => f.RelativePath));
    }

    [Fact]
    public void ACopyOfTheModIsBuiltByteForByte()
    {
        using var other = new SyntheticInstallation();
        _installation.BuildMod();
        other.BuildMod();

        Assert.Equal(ShippedFile.In(_installation.ModDirectory), ShippedFile.In(other.ModDirectory));
    }

    [Fact]
    public void CatchesAMissingFile()
    {
        _installation.BuildMod();
        File.Delete(Built(ModLayout.MenuTranslation(GameLanguage.All[1])));

        AssertOnlyFailure("Fichiers du mod");
    }

    [Fact]
    public void CatchesAnObjectiveFollowingTheWrongChest()
    {
        _installation.BuildMod(mod => Region(mod).Objectives[0].Targets[0].AliasID = 1);

        AssertOnlyFailure("Quêtes de région");
    }

    [Fact]
    public void CatchesAQuestThatCouldNotBeStartedAgain()
    {
        _installation.BuildMod(mod => Region(mod).Flags = Quest.Flag.RunOnce);

        AssertOnlyFailure("Quêtes de région");
    }

    [Fact]
    public void CatchesAnAliasLockingItsChest()
    {
        _installation.BuildMod(mod => mod.Quests[ModRecords.TrackerQuest].Aliases[1].Flags |= QuestAlias.Flag.QuestObject);

        AssertOnlyFailure("Aucun verrou d'inventaire");
    }

    [Fact]
    public void CatchesARecordThatDoesNotBelongToTheMod()
    {
        _installation.BuildMod(mod => mod.Containers.GetOrAddAsOverride(_installation.Original.Containers[WayStonesMod.Chest]));

        AssertOnlyFailure("En-tête et enregistrements");
    }

    [Fact]
    public void CatchesTheWarningShownAsAPassingNotification()
    {
        _installation.BuildMod(mod => mod.Messages[ModRecords.MissingMessage].Flags = 0);

        AssertOnlyFailure("En-tête et enregistrements");
    }

    [Fact]
    public void CatchesATextTableOfAnotherLanguage()
    {
        _installation.BuildMod();
        File.Copy(Built(ModLayout.StringTable(GameLanguage.All[0], "STRINGS")), Built(ModLayout.StringTable(GameLanguage.All[1], "STRINGS")), overwrite: true);

        AssertOnlyFailure("Textes du journal");
    }

    [Fact]
    public void CatchesAMenuTextMissingFromALanguage()
    {
        _installation.BuildMod();
        var english = _installation.Texts[GameLanguage.English];
        ModLayout.Write(
            _installation.ModDirectory,
            ModLayout.MenuTranslation(GameLanguage.All[0]),
            MenuTranslations.Write(english with { Menu = english.Menu.Skip(1).ToDictionary() }));

        AssertOnlyFailure("Textes du menu");
    }

    [Fact]
    public void CatchesAMenuKeyWithoutTheSlotOfItsText()
    {
        _installation.BuildMod();
        var path = Built(ModLayout.MenuTranslation(GameLanguage.All[0]));
        var encoding = System.Text.Encoding.Unicode;
        File.WriteAllBytes(path, encoding.GetBytes(encoding.GetString(File.ReadAllBytes(path)).Replace("haafingar{}", "haafingar", StringComparison.Ordinal)));

        AssertOnlyFailure("Textes du menu");
    }

    [Fact]
    public void CatchesAMessagePointingToTheOtherOne()
    {
        _installation.BuildMod(mod => TrackerProperties(mod).OfType<ScriptObjectProperty>()
            .Single(p => p.Name == ModScripts.TrackerProperties.MissingMessage).Object.SetTo(ModRecords.WelcomeMessage));

        AssertOnlyFailure("Tableaux du script de suivi");
    }

    [Fact]
    public void CatchesAnUnboundScriptProperty()
    {
        _installation.BuildMod(mod => TrackerProperties(mod).RemoveAll(p => p.Name == ModScripts.TrackerProperties.WelcomeMessage));

        AssertOnlyFailure("Propriétés des scripts");
    }

    [Fact]
    public void CatchesAnAliasReportingAnotherChest()
    {
        _installation.BuildMod(mod =>
            ((ScriptIntProperty)((QuestAdapter)mod.Quests[ModRecords.TrackerQuest].VirtualMachineAdapter!).Aliases[3].Scripts[0].Properties[0]).Data = 0);

        AssertOnlyFailure("Propriétés des scripts");
    }

    [Theory]
    [InlineData(ModScripts.TrackerProperties.Chests)]
    [InlineData(ModScripts.TrackerProperties.Places)]
    [InlineData(ModScripts.TrackerProperties.RegionQuests)]
    public void CatchesAShiftedObjectArray(string property)
    {
        _installation.BuildMod(mod => TrackerProperties(mod).OfType<ScriptObjectListProperty>().Single(p => p.Name == property).Objects.Reverse());

        AssertOnlyFailure("Tableaux du script de suivi");
    }

    [Theory]
    [InlineData(ModScripts.TrackerProperties.ChestIds)]
    [InlineData(ModScripts.TrackerProperties.StoneRegions)]
    [InlineData(ModScripts.TrackerProperties.Objectives)]
    public void CatchesAShiftedNumberArray(string property)
    {
        _installation.BuildMod(mod => TrackerProperties(mod).OfType<ScriptIntListProperty>().Single(p => p.Name == property).Data.Reverse());

        AssertOnlyFailure("Tableaux du script de suivi");
    }

    [Fact]
    public void CatchesASourceOfAnotherVersion()
    {
        _installation.BuildMod();
        File.AppendAllText(Built(ModLayout.ShippedSource(ModScripts.Tracker)), "; edited\r\n");

        AssertOnlyFailure("Scripts");
    }

    /// <summary>What a converted or edited copy of Hunt For The Way Stones looks like.</summary>
    public static TheoryData<string, Action<SkyrimMod>> AlteredOriginals => new()
    {
        { "converted to a light plugin", mod => mod.ModHeader.Flags |= SkyrimModHeader.HeaderFlag.Small },
        { "converted to a master", mod => mod.ModHeader.Flags |= SkyrimModHeader.HeaderFlag.Master },
        { "refilled chests", mod => mod.Containers[WayStonesMod.Chest].Flags |= Container.Flag.Respawns },
        { "chests without a note", mod => mod.Containers[WayStonesMod.Chest].Items!.Clear() },
        { "one chest gone", mod => mod.Worldspaces.First().TopCell!.Temporary.RemoveAt(0) },
        { "one more chest", mod => mod.Worldspaces.First().TopCell!.Temporary.Add(SyntheticInstallation.Placed(new(mod.ModKey, 0x999), WayStonesMod.Chest)) },
    };

    [Theory]
    [MemberData(nameof(AlteredOriginals))]
    public void CatchesAnotherEditionOfWayStonesMod(string difference, Action<SkyrimMod> alter)
    {
        _installation.BuildMod();
        alter(_installation.Original);

        Assert.NotEmpty(difference);
        AssertOnlyFailure($"Correspondance avec {WayStonesMod.PluginFileName}");
    }

    [Fact]
    public void CatchesAPlaceInAnotherHold()
    {
        _installation.BuildMod();
        _installation.HoldOfFirstPlace = "Elsewhere";

        AssertOnlyFailure("Lieux");
    }

    private static Quest Region(SkyrimMod mod) => mod.Quests[ModRecords.RegionQuest(0)];

    private static Noggog.ExtendedList<ScriptProperty> TrackerProperties(SkyrimMod mod) =>
        mod.Quests[ModRecords.TrackerQuest].VirtualMachineAdapter!.Scripts[0].Properties;

    private string Built(string relativePath) => ModLayout.PathIn(_installation.ModDirectory, relativePath);

    private void AssertOnlyFailure(string check) =>
        Assert.Equal([check], _installation.Verify().Checks.Where(c => !c.Passed).Select(c => c.Name));
}
