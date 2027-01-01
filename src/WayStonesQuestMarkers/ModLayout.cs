using System.Text;
using WayStonesQuestMarkers.Generation;
using WayStonesQuestMarkers.Papyrus;
using WayStonesQuestMarkers.Texts;

namespace WayStonesQuestMarkers;

/// <summary>
/// Files of the mod folder, identical in <c>work/build/</c>, <c>dist/</c>, the MO2 mod folder and the archive: the
/// plugin, its text tables and menu translations, the compiled scripts, their sources and the license the GPL requires
/// next to them. Script sources are shipped with CRLF line endings whatever the checkout.
/// </summary>
internal static class ModLayout
{
    public const string ScriptsDirectory = "Scripts";
    public const string SourcesDirectory = "Source/Scripts";
    public const string LicensePath = SourcesDirectory + "/WayStonesQM_LICENSE.txt";

    /// <summary>Paths relative to the mod folder, <c>/</c>-separated, in archive order.</summary>
    public static IReadOnlyList<string> Files { get; } =
    [
        ModInfo.PluginFileName,
        .. GameLanguage.All.SelectMany(l => StringTables.Extensions.Select(e => StringTable(l, e))),
        .. GameLanguage.All.Select(MenuTranslation),
        .. ModScripts.All.Select(CompiledScript),
        .. ModScripts.All.Select(ShippedSource),
        LicensePath,
    ];

    public static string StringTable(GameLanguage language, string extension) => $"Strings/{ModInfo.FilePrefix}_{language.Name}.{extension}";

    public static string MenuTranslation(GameLanguage language) => $"Interface/translations/{ModInfo.FilePrefix}_{language.Name}.txt";

    public static string CompiledScript(ShippedScript script) => $"{ScriptsDirectory}/{script.CompiledFileName}";

    public static string ShippedSource(ShippedScript script) => $"{SourcesDirectory}/{script.SourceFileName}";

    public static string PathIn(string modDirectory, string relativePath) =>
        Path.Combine(modDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Files of <paramref name="modDirectory"/> as relative <c>/</c>-separated paths, ordinal order.</summary>
    public static IReadOnlyList<string> Enumerate(string modDirectory) =>
        Directory.Exists(modDirectory)
            ? [.. Directory.EnumerateFiles(modDirectory, "*", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(modDirectory, f).Replace(Path.DirectorySeparatorChar, '/'))
                .Order(StringComparer.Ordinal)]
            : [];

    /// <summary>Content of a text file with CRLF line endings, so the shipped bytes do not depend on git's settings.</summary>
    public static byte[] CrlfText(string path) =>
        Encoding.UTF8.GetBytes(File.ReadAllText(path, Encoding.UTF8).ReplaceLineEndings("\r\n"));

    public static void AddMenuTranslations(string modDirectory, IReadOnlyDictionary<string, ModTexts> texts)
    {
        foreach (var language in GameLanguage.All)
        {
            Write(modDirectory, MenuTranslation(language), MenuTranslations.Write(texts[language.TextsName]));
        }
    }

    public static void AddScripts(string modDirectory, CompiledScripts compiled, ScriptSources sources)
    {
        foreach (var script in ModScripts.All)
        {
            Write(modDirectory, CompiledScript(script), File.ReadAllBytes(compiled.PathOf(script)));
            Write(modDirectory, ShippedSource(script), CrlfText(sources.PathOf(script)));
        }

        Write(modDirectory, LicensePath, CrlfText(sources.LicensePath));
    }

    /// <summary>Copies the layout files from a verified staging folder; files of <paramref name="target"/> outside the layout are removed.</summary>
    public static void Publish(string staging, string target)
    {
        foreach (var stale in Enumerate(target).Except(Files, StringComparer.Ordinal))
        {
            File.Delete(PathIn(target, stale));
        }

        foreach (var file in Files)
        {
            Write(target, file, File.ReadAllBytes(PathIn(staging, file)));
        }
    }

    public static void Write(string modDirectory, string relativePath, byte[] content)
    {
        var path = PathIn(modDirectory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }
}
