using System.Text.RegularExpressions;
using WayStonesQuestMarkers.Stones;
using WayStonesQuestMarkers.Papyrus;

namespace WayStonesQuestMarkers.Tests.Papyrus;

/// <summary>Readers of the compiled scripts and of their sources, and the normalization of the compiler's output.</summary>
public sealed partial class PapyrusFilesTests
{
    private static readonly PapyrusProperty[] Properties = [new("Stones", "ObjectReference[]"), new("BuiltFor", "String")];

    public static TheoryData<bool> DebugBlock => [true, false];

    [Theory]
    [MemberData(nameof(DebugBlock))]
    public void ReadsTheHeaderTheObjectAndItsAutoProperties(bool debugBlock)
    {
        var header = Compiled(debugBlock);

        var pex = PexFile.Read(Build(header));

        Assert.Equal((ModScripts.Tracker.Name, ModScripts.Tracker.Parent), (pex.Object.Name, pex.Object.Parent));
        Assert.Equal(Properties, pex.Object.AutoProperties);
        Assert.Equal(
            (header.CompilationTime, header.SourceFileName, header.UserName, header.MachineName, header.DebugModificationTime),
            (pex.CompilationTime, pex.SourceFileName, pex.UserName, pex.MachineName, pex.DebugModificationTime));
        Assert.False(pex.IsNormalizedFor(ModScripts.Tracker));
    }

    [Theory]
    [MemberData(nameof(DebugBlock))]
    public void NormalizeBlanksTheBuildMachineAndNothingElse(bool debugBlock)
    {
        var normalized = PexFile.Normalize(Build(Compiled(debugBlock)), ModScripts.Tracker.SourceFileName);

        Assert.Equal(Build(PexHeader.Normalized with { DebugModificationTime = debugBlock ? 0 : null }), normalized);
        Assert.True(PexFile.Read(normalized).IsNormalizedFor(ModScripts.Tracker));
    }

    [Fact]
    public void RejectsAFileWithoutThePexSignature()
    {
        var bytes = Build(PexHeader.Normalized);
        bytes[0] ^= 0xFF;

        Assert.Throws<InvalidDataException>(() => PexFile.Read(bytes));
    }

    [Fact]
    public void RejectsATruncatedFile()
    {
        var bytes = Build(PexHeader.Normalized);

        Assert.Throws<InvalidDataException>(() => PexFile.Read(bytes[..(bytes.Length / 2)]));
    }

    /// <summary>Every array the scripts create has one entry per way stone, per region or per menu page.</summary>
    [Fact]
    public void ScriptArraysFitTheStoneTable()
    {
        var sources = ScriptSources.Of(Workspace.Locate());
        var sizes = new[] { ModScripts.Tracker, ModScripts.Config }
            .SelectMany(script => ArraySize().Matches(File.ReadAllText(sources.PathOf(script))))
            .Select(m => int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture));

        Assert.Equal([2, StoneTable.RegionCount, StoneTable.StoneCount], sizes.Distinct().Order());
    }

    [Fact]
    public void KeysAreReadFromTheCodeOnly()
    {
        const string Text = "Scriptname S extends Quest\n; \"$WQM_Commented\"\nEvent OnInit()\n\tShow(\"$WQM_Kept\", \"other\")\nEndEvent\n";

        Assert.Equal(["$WQM_Kept"], PscFile.Keys(Text, "$WQM_"));
    }

    [Fact]
    public void SkipsCommentsButNotStringLiterals()
    {
        const string Text = """
            Scriptname Sample extends Quest ; line comment
            {Doc comment: Int Property InDocComment Auto}
            ;/ Block comment
            Int Property InBlockComment Auto
            /;
            ; Int Property InLineComment Auto
            String Function Brace()
                Return "{"
            EndFunction
            Int Property Kept Auto
            {Doc comment of Kept}
            Float[] Property Values Auto
            """;

        var source = PscFile.Parse(Text);

        Assert.Equal(("Sample", "Quest"), (source.Name, source.Parent));
        Assert.Equal([new PapyrusProperty("Kept", "Int"), new PapyrusProperty("Values", "Float[]")], source.AutoProperties);
    }

    [Fact]
    public void ReadsHiddenAutoProperties()
    {
        var source = PscFile.Parse("Scriptname Sample extends Quest\nBool Property State Auto Hidden\nInt Property Bound Auto\n");

        Assert.Equal([new PapyrusProperty("State", "Bool", Hidden: true), new PapyrusProperty("Bound", "Int")], source.AutoProperties);
    }

    [Fact]
    public void HiddenFlagRoundTripsThroughTheCompiledFile()
    {
        PapyrusProperty[] properties = [new("State", "Bool", Hidden: true), new("Bound", "Int")];

        var compiled = PexFile.Read(PexBuilder.Build("Sample", "Quest", properties));

        Assert.Equal(properties, compiled.Object.AutoProperties);
        Assert.False(properties[0].Matches(properties[0] with { Hidden = false }));
    }

    [Fact]
    public void ReadsTheLiteralReturnedByAStringFunction()
    {
        const string Text = """
            Scriptname Sample extends Quest
            ; String Function Commented()
            String Function Version()
            	Return "2.3.4" ; trailing comment
            EndFunction
            String Function Computed()
            	Return "a" + "b"
            EndFunction
            """;

        Assert.Equal("2.3.4", PscFile.ReturnedLiteral(Text, "Version"));
        Assert.Null(PscFile.ReturnedLiteral(Text, "Computed"));
        Assert.Null(PscFile.ReturnedLiteral(Text, "Commented"));
    }

    [Fact]
    public void TrackerScriptReturnsTheVersionOfTheMod()
    {
        var sources = ScriptSources.Of(Workspace.Locate());

        Assert.Equal(ModInfo.Version, PscFile.ReturnedLiteral(File.ReadAllText(sources.PathOf(ModScripts.Tracker)), ModScripts.VersionFunction));
    }

    [Fact]
    public void RejectsASourceWithoutScriptname()
    {
        Assert.Throws<InvalidDataException>(() => PscFile.Parse("; Scriptname Commented extends Quest\nInt Property Value Auto\n"));
    }

    private static PexHeader Compiled(bool debugBlock) =>
        PexHeader.Compiled with { DebugModificationTime = debugBlock ? PexHeader.Compiled.DebugModificationTime : null };

    private static byte[] Build(PexHeader header) => PexBuilder.Build(ModScripts.Tracker.Name, ModScripts.Tracker.Parent, Properties, header);

    [GeneratedRegex(@"new \w+\[(\d+)\]")]
    private static partial Regex ArraySize();
}
