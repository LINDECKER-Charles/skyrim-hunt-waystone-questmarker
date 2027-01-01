using System.Text;
using WayStonesQuestMarkers.Mo2;
using WayStonesQuestMarkers.Verification;

namespace WayStonesQuestMarkers.Tests;

/// <summary>Text and table formats read by the build: CSV, ini of MO2, text tables of the game.</summary>
public sealed class FileFormatTests
{
    [Fact]
    public void CsvReadsQuotesSeparatorsAndLineBreaks()
    {
        var row = Assert.Single(Csv.Parse("plain,\"a,b\",\"say \"\"hi\"\"\",,\"two\nlines\",  spaced  \r\n"));

        Assert.Equal(["plain", "a,b", "say \"hi\"", string.Empty, "two\nlines", "  spaced  "], row);
    }

    [Fact]
    public void QtIniDecodesMo2Values()
    {
        var ini = QtIni.Parse(
        [
            "[General]",
            @"gamePath=@ByteArray(C:\\Games\\Skyrim Special Edition)",
            "; comment=ignored",
            "[Settings]",
            @"base_directory=""F:\\Modding\\Pack""",
        ]);

        Assert.Equal(@"C:\Games\Skyrim Special Edition", ini.Get("general", "GAMEPATH"));
        Assert.Equal(@"F:\Modding\Pack", ini.Get("Settings", "base_directory"));
        Assert.Null(ini.Get("General", "comment"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TextTableReadsUtf8Texts(bool lengthPrefixed)
    {
        var table = TextTable(Encoding.UTF8.GetBytes("Quêtes\0"), lengthPrefixed);

        Assert.Equal("Quêtes", StringTableFile.Read(table, lengthPrefixed)[7]);
    }

    [Fact]
    public void TextTableRejectsAnOlderCodePage()
    {
        var table = TextTable(Encoding.Latin1.GetBytes("Quêtes\0"), lengthPrefixed: false);

        Assert.Throws<DecoderFallbackException>(() => StringTableFile.Read(table, lengthPrefixed: false));
    }

    private static byte[] TextTable(byte[] text, bool lengthPrefixed)
    {
        byte[] data = lengthPrefixed ? [.. BitConverter.GetBytes(text.Length), .. text] : text;
        return [.. BitConverter.GetBytes(1), .. BitConverter.GetBytes(data.Length), .. BitConverter.GetBytes(7), .. BitConverter.GetBytes(0), .. data];
    }
}
