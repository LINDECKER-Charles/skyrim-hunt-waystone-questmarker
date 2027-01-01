using WayStonesQuestMarkers.Texts;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins.Binary.Parameters;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Strings;
using Mutagen.Bethesda.Strings.DI;

namespace WayStonesQuestMarkers.Generation;

/// <summary>
/// Writes the plugin and its text tables, one set per game language under <c>Strings/</c>. The tables are UTF-8, as
/// those of the game in Special Edition.
/// </summary>
internal static class StringTables
{
    public static readonly IReadOnlyList<string> Extensions = ["STRINGS", "DLSTRINGS", "ILSTRINGS"];

    /// <summary>Languages with their own texts; the others are copies of the English tables.</summary>
    public static readonly IReadOnlyList<(string TextsName, Language Language)> Written =
        [(GameLanguage.English, Language.English), (GameLanguage.French, Language.French)];

    public static void WritePlugin(ISkyrimModGetter mod, string modDirectory, string workDirectory)
    {
        Directories.Recreate(workDirectory);
        Directory.CreateDirectory(modDirectory);
        using (var strings = new StringsWriter(GameRelease.SkyrimSE, mod.ModKey, workDirectory, new Utf8Tables()))
        {
            mod.WriteToBinary(Path.Combine(modDirectory, ModInfo.PluginFileName), new BinaryWriteParameters
            {
                MastersListContent = MastersListContentOption.NoCheck,
                MastersListOrdering = MastersListOrderingOption.NoCheck,
                NextFormID = NextFormIDOption.NoCheck,
                StringsWriter = strings,

                // Texts are numbered in writing order: in parallel, two builds of the same sources would differ.
                Parallel = new ParallelWriteParameters { MaxDegreeOfParallelism = 1 },
            });
        }

        foreach (var language in GameLanguage.All)
        {
            foreach (var extension in Extensions)
            {
                var source = Path.Combine(workDirectory, $"{ModInfo.FilePrefix}_{language.TextsName}.{extension}");
                ModLayout.Write(modDirectory, ModLayout.StringTable(language, extension), File.ReadAllBytes(source));
            }
        }
    }

    /// <summary>The library would write the older code page of some languages.</summary>
    private sealed class Utf8Tables : IMutagenEncodingProvider
    {
        public IMutagenEncoding GetEncoding(GameRelease release, Language language) => MutagenEncoding._utf8;
    }
}
