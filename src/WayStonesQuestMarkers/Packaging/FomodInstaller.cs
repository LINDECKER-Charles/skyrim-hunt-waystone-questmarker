using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace WayStonesQuestMarkers.Packaging;

/// <summary>
/// FOMOD installer of the archive (MO2, Vortex): the banner and one "Thanks" option, ticked and impossible to untick.
/// The files are installed by <c>requiredInstallFiles</c>, exactly as without the installer. Both documents are
/// generated from the layout and the version, so they cannot drift from the archive.
/// </summary>
internal static class FomodInstaller
{
    public const string Directory = "fomod";
    public const string InfoPath = Directory + "/info.xml";
    public const string ModuleConfigPath = Directory + "/ModuleConfig.xml";
    public const string BannerPath = Directory + "/images/banner.png";

    private const string ThanksOption = "Thanks";
    private const string SchemaLocation = "http://qconsulting.ca/fo3/ModConfig5.0.xsd";
    private static readonly XNamespace Xsi = "http://www.w3.org/2001/XMLSchema-instance";

    public const string Thanks =
        $"Thank you for installing {ModInfo.Name} {ModInfo.Version}. "
        + "Hunt For The Way Stones is the work of mrstiffy; this mod only adds journal quests, markers and options for its way stones. "
        + "Open the mod configuration menu (SkyUI) to unlock the quest of any region.";

    /// <summary>Entries added to the archive after the mod files, in archive order.</summary>
    public static IReadOnlyList<(string RelativePath, byte[] Content)> Entries(byte[] banner) =>
    [
        (InfoPath, Serialize(Info())),
        (ModuleConfigPath, Serialize(ModuleConfig(ModLayout.Files))),
        (BannerPath, banner),
    ];

    public static XDocument Info() =>
        new(
            new XElement(
                "fomod",
                new XElement("Name", ModInfo.Name),
                new XElement("Author", ModInfo.Author),
                new XElement("Version", ModInfo.Version),
                new XElement("Description", "Journal quests, map and compass markers for the 16 way stones of Hunt For The Way Stones."),
                new XElement("Groups", new XElement("element", "Quests and Adventures"))));

    /// <param name="installedFiles">Paths of the mod folder, <c>/</c>-separated: a root file or a top-level folder each.</param>
    public static XDocument ModuleConfig(IEnumerable<string> installedFiles) =>
        new(
            new XElement(
                "config",
                new XAttribute(XNamespace.Xmlns + "xsi", Xsi.NamespaceName),
                new XAttribute(Xsi + "noNamespaceSchemaLocation", SchemaLocation),
                new XElement("moduleName", ModInfo.Name),
                new XElement("moduleImage", new XAttribute("path", BannerPath)),
                new XElement("requiredInstallFiles", RequiredInstall(installedFiles)),
                new XElement(
                    "installSteps",
                    new XAttribute("order", "Explicit"),
                    new XElement(
                        "installStep",
                        new XAttribute("name", ThanksOption),
                        new XElement(
                            "optionalFileGroups",
                            new XAttribute("order", "Explicit"),
                            new XElement(
                                "group",
                                new XAttribute("name", ThanksOption),
                                new XAttribute("type", "SelectAll"),
                                new XElement(
                                    "plugins",
                                    new XAttribute("order", "Explicit"),
                                    new XElement(
                                        "plugin",
                                        new XAttribute("name", ThanksOption),
                                        new XElement("description", Thanks),
                                        new XElement("image", new XAttribute("path", BannerPath)),
                                        new XElement("typeDescriptor", new XElement("type", new XAttribute("name", "Required")))))))))));

    /// <summary>One <c>file</c> per root file, one <c>folder</c> per top-level folder, in layout order.</summary>
    private static IEnumerable<XElement> RequiredInstall(IEnumerable<string> installedFiles) =>
        installedFiles
            .Select(path => path.Split('/'))
            .Select(segments => (Name: segments[0], IsFolder: segments.Length > 1))
            .Distinct()
            .Select(item => new XElement(
                item.IsFolder ? "folder" : "file",
                new XAttribute("source", item.Name),
                new XAttribute("destination", item.Name)));

    private static byte[] Serialize(XDocument document)
    {
        var settings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = true,
            IndentChars = "  ",
            NewLineChars = "\r\n",
            NewLineHandling = NewLineHandling.Replace,
        };
        using var buffer = new MemoryStream();
        using (var writer = XmlWriter.Create(buffer, settings))
        {
            document.Save(writer);
        }

        return buffer.ToArray();
    }
}
