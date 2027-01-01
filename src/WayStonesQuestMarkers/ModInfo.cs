using Mutagen.Bethesda.Plugins;

namespace WayStonesQuestMarkers;

/// <summary>Identity of the mod, shared by the plugin, the scripts check, the archive and the MO2 folder.</summary>
internal static class ModInfo
{
    public const string Name = "Way Stones Quest Markers";
    public const string Version = "0.1.0";
    public const string FilePrefix = "WayStonesQuestMarkers";
    public const string PluginFileName = FilePrefix + ".esp";
    public const string Author = "HexAnti";
    public const string Repository = "https://github.com/LINDECKER-Charles/skyrim-hunt-waystone-questmarker";

    /// <summary>Hunt For The Way Stones by mrstiffy, Nexus 18447: required master, never edited.</summary>
    public const string WayStonesModUrl = "https://www.nexusmods.com/skyrimspecialedition/mods/18447";

    /// <summary>Start of the plugin description: ties a built plugin to the version it was built for.</summary>
    public const string VersionStamp = Name + " " + Version + ":";

    public static readonly ModKey PluginKey = ModKey.FromFileName(PluginFileName);
}
