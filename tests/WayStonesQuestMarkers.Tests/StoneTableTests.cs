using WayStonesQuestMarkers.Stones;

namespace WayStonesQuestMarkers.Tests;

public sealed class StoneTableTests
{
    private const string Sample = "haafingar,2,001883,001884,Haafingar,019156:Skyrim.esm";

    private static readonly string Shipped = File.ReadAllText(Workspace.Locate().StoneTable);

    [Fact]
    public void ShippedTableHoldsSixteenWayStonesInFiveRegions()
    {
        var table = StoneTable.Parse(Shipped);

        Assert.Equal(StoneTable.StoneCount, table.Stones.Count);
        Assert.Equal([3, 4, 3, 2, 4], table.Regions.Select(r => table.Of(r).Count));
        Assert.Equal([10, 20, 30], table.Of("haafingar").Select(s => (int)s.Objective));
        Assert.Equal(4, table.RegionIndexOf(table.Stones[^1]));
    }

    /// <summary>A save stores the progress by rank and FormID: both orders are frozen.</summary>
    [Fact]
    public void OrderIsFrozen()
    {
        var table = StoneTable.Parse(Shipped);

        Assert.Equal(["haafingar", "hjaalmarchPale", "reachWhiterun", "falkreath", "eastmarchRift"], table.Regions);
        Assert.Equal(
            [0xD83, 0x1884, 0xD86, 0xD7F, 0x187C, 0xD7E, 0xD7B, 0x1890, 0x188F, 0xD72, 0xD87, 0xD76, 0xD7A, 0x1882, 0x1893, 0xD77],
            table.Stones.Select(s => (int)s.Chest.ID));
    }

    [Theory]
    [InlineData(Sample, "haafingar,2,001883,000D83,Haafingar,019156:Skyrim.esm", "en double")]
    [InlineData(Sample, "haafingar,2,001883,001884,Haafingar,018A46:Skyrim.esm", "en double")]
    [InlineData(Sample, "haafingar,3,001883,001884,Haafingar,019156:Skyrim.esm", "rangs")]
    [InlineData(Sample, "falkreath,2,001883,001884,Haafingar,019156:Skyrim.esm", "se suivre")]
    [InlineData(Sample, "elsewhere,2,001883,001884,Haafingar,019156:Skyrim.esm", "6 régions")]
    [InlineData(Sample, "haafingar,two,001883,001884,Haafingar,019156:Skyrim.esm", "illisible")]
    [InlineData("region,slot", "slot,region", "en-tête")]
    public void RefusesAnInconsistentTable(string original, string replacement, string reason)
    {
        var table = Shipped.Replace(original, replacement, StringComparison.Ordinal);

        Assert.NotEqual(Shipped, table);
        Assert.Contains(reason, Assert.Throws<ModException>(() => StoneTable.Parse(table)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RefusesAMissingWayStone()
    {
        var table = Shipped[..Shipped.TrimEnd().LastIndexOf('\n')];

        Assert.Contains("15 way stones", Assert.Throws<ModException>(() => StoneTable.Parse(table)).Message, StringComparison.Ordinal);
    }
}
