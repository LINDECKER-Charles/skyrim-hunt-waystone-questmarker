using System.IO.Compression;
using System.Text;
using System.Xml.Linq;
using WayStonesQuestMarkers.Packaging;

namespace WayStonesQuestMarkers.Tests.Packaging;

/// <summary>The archive holds exactly the verified files, then an installer with one option that cannot be unticked.</summary>
public sealed class PackagingTests : IDisposable
{
    private static readonly byte[] Banner = [1, 2, 3];

    private readonly string _root = Directory.CreateTempSubdirectory("wqm-package-").FullName;

    public PackagingTests()
    {
        foreach (var file in ModLayout.Files)
        {
            ModLayout.Write(ModDirectory, file, Encoding.UTF8.GetBytes(file));
        }
    }

    private string ModDirectory => Path.Combine(_root, "dist");

    private string Archive => Path.Combine(_root, "release", ReleasePackager.ArchiveFileName);

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void ArchiveHoldsTheLayoutThenTheInstaller()
    {
        ReleasePackager.Write(ModDirectory, ShippedFile.In(ModDirectory), Banner, Archive);

        using var zip = ZipFile.OpenRead(Archive);
        Assert.Equal(
            [.. ModLayout.Files, FomodInstaller.InfoPath, FomodInstaller.ModuleConfigPath, FomodInstaller.BannerPath],
            zip.Entries.Select(e => e.FullName));
    }

    [Fact]
    public void SameFilesGiveTheSameArchive()
    {
        string Write() => ReleasePackager.Write(ModDirectory, ShippedFile.In(ModDirectory), Banner, Archive);

        Assert.Equal(Write(), Write());
    }

    [Fact]
    public void RefusesAFileChangedSinceItsVerification()
    {
        var verified = ShippedFile.In(ModDirectory);
        ModLayout.Write(ModDirectory, ModInfo.PluginFileName, [0]);

        Assert.Throws<ModException>(() => ReleasePackager.Write(ModDirectory, verified, Banner, Archive));
        Assert.False(File.Exists(Archive));
    }

    [Fact]
    public void InstallerInstallsEveryModFileAndAsksNothing()
    {
        var config = FomodInstaller.ModuleConfig(ModLayout.Files).Root!;

        Assert.Equal(
            [("file", ModInfo.PluginFileName), ("folder", "Strings"), ("folder", "Interface"), ("folder", "Scripts"), ("folder", "Source")],
            config.Element("requiredInstallFiles")!.Elements().Select(e => (e.Name.LocalName, e.Attribute("source")!.Value)));
        var option = Assert.Single(config.Descendants("plugin"));
        Assert.Equal("Required", option.Descendants("type").Single().Attribute("name")!.Value);
        Assert.Equal("SelectAll", config.Descendants("group").Single().Attribute("type")!.Value);
        Assert.Contains("mrstiffy", option.Element("description")!.Value, StringComparison.Ordinal);
        Assert.Equal(ModInfo.Version, FomodInstaller.Info().Root!.Element("Version")!.Value);
    }
}
