using System.Text;

namespace WayStonesQuestMarkers.Texts;

/// <summary>
/// Files SkyUI reads to translate the <c>$</c> texts of a menu: UTF-16 LE with a byte order mark, one
/// <c>key TAB text</c> per line, named after the plugin and the game language.
/// </summary>
internal static class MenuTranslations
{
    public const string KeyPrefix = "$WQM_";

    /// <summary>Where SkyUI puts the text the script gives between braces.</summary>
    public const string Slot = "{}";

    private static readonly UnicodeEncoding Encoding = new(bigEndian: false, byteOrderMark: true, throwOnInvalidBytes: true);

    /// <summary>
    /// Key as SkyUI looks it up: it empties the braces of <c>$KEY{value}</c> and searches for <c>$KEY{}</c>, so a text
    /// with a slot needs the slot in its key too.
    /// </summary>
    public static string KeyOf(string entry, string text) =>
        KeyPrefix + entry + (text.Contains(Slot, StringComparison.Ordinal) ? Slot : string.Empty);

    public static byte[] Write(ModTexts texts)
    {
        var lines = texts.Menu.Select(entry => $"{KeyOf(entry.Key, entry.Value)}\t{entry.Value}\r\n");
        return [.. Encoding.GetPreamble(), .. Encoding.GetBytes(string.Concat(lines))];
    }

    public static IReadOnlyDictionary<string, string> Read(byte[] content)
    {
        var mark = Encoding.GetPreamble();
        if (!content.AsSpan().StartsWith(mark))
        {
            throw new ModException("Traduction de menu sans marque d'ordre UTF-16 LE : SkyUI ne la lirait pas.");
        }

        return Encoding.GetString(content, mark.Length, content.Length - mark.Length)
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\t'))
            .ToDictionary(parts => parts[0], parts => parts[1]);
    }
}
