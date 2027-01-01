using WayStonesQuestMarkers.Papyrus;
using WayStonesQuestMarkers.Stones;
using WayStonesQuestMarkers.Texts;

namespace WayStonesQuestMarkers.Tests;

public sealed class TextsTests
{
    private static readonly Workspace Repository = Workspace.Locate();
    private static readonly StoneTable Table = StoneTable.Load(Repository.StoneTable);
    private static readonly IReadOnlyDictionary<string, ModTexts> Texts = ModTexts.LoadAll(Repository.TextsDirectory, Table);

    private static ModTexts English => Texts[GameLanguage.English];

    [Fact]
    public void EveryGameLanguageHasTexts()
    {
        string[] ofTheGame = ["ENGLISH", "FRENCH", "GERMAN", "ITALIAN", "SPANISH", "POLISH", "RUSSIAN", "JAPANESE", "CHINESE"];

        Assert.Empty(ofTheGame.Except(GameLanguage.All.Select(l => l.Name)));
        Assert.All(GameLanguage.All, l => Assert.Contains(l.TextsName, Texts.Keys));
    }

    [Fact]
    public void FrenchTextsAreTranslated()
    {
        var french = Texts[GameLanguage.French];

        Assert.All(Table.Regions, region => Assert.NotEqual(English.Regions[region], french.Regions[region]));
        Assert.Equal("Trouver la way stone (aux alentours : A)", french.ObjectiveFor("A"));
    }

    [Fact]
    public void ReportsMissingAndUnknownTexts()
    {
        var region = ModTexts.RegionMenuKey(Table.Regions[0]);
        var broken = English with
        {
            Objective = "Find it",
            Menu = English.Menu.Skip(1).Where(e => e.Key != region).Append(new("Typo", "text")).Append(new(region, "No slot")).ToDictionary(),
            Regions = English.Regions.Skip(1).ToDictionary(),
            Welcome = "two\tcolumns",
        };

        var problems = broken.Problems(Table, English).ToList();

        string[] expected = ["{place} attendu", "{} attendu", "région haafingar absent", "PageRegions absent", "Typo inconnu", "caractère réservé"];
        Assert.Equal(expected.Length, problems.Count);
        Assert.All(expected, e => Assert.Contains(problems, p => p.Contains(e, StringComparison.Ordinal)));
    }

    /// <summary>The menu names the regions by position: its script must list them in the order of the table.</summary>
    [Fact]
    public void MenuListsTheRegionsInTheOrderOfTheTable()
    {
        var lines = File.ReadAllLines(ScriptSources.Of(Repository).PathOf(ModScripts.Config)).Where(l => l.Contains("$WQM_Region_", StringComparison.Ordinal));

        Assert.Equal(
            Table.Regions.Select((r, i) => $"regionTitles[{i}] = \"{MenuTranslations.KeyPrefix}{ModTexts.RegionMenuKey(r)}\""),
            lines.Select(l => l.Trim()));
    }

    [Fact]
    public void MenuFileIsUtf16WithAByteOrderMarkAndRoundTrips()
    {
        var content = MenuTranslations.Write(Texts[GameLanguage.French]);

        Assert.Equal([0xFF, 0xFE], content[..2]);
        Assert.Equal("Régions", MenuTranslations.Read(content)["$WQM_PageRegions"]);
        Assert.Throws<ModException>(() => MenuTranslations.Read(content[2..]));
    }

    /// <summary>SkyUI empties the braces of "$WQM_Region_haafingar{1/3}", then looks up what is left.</summary>
    [Fact]
    public void MenuTextWithASlotHasTheSlotInItsKey()
    {
        var shipped = MenuTranslations.Read(MenuTranslations.Write(English));

        Assert.Equal("Haafingar ({})", shipped["$WQM_Region_haafingar{}"]);
        Assert.DoesNotContain("$WQM_Region_haafingar", shipped.Keys);
    }
}
