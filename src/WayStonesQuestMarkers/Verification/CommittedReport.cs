using System.Globalization;
using System.Text.RegularExpressions;

namespace WayStonesQuestMarkers.Verification;

/// <summary>
/// The report committed beside <c>dist/</c>: all a machine without the game has to tell that these files are the ones
/// that passed the verification.
/// </summary>
internal static partial class CommittedReport
{
    /// <summary>The files of <paramref name="modDirectory"/>, when they are exactly those the report vouches for.</summary>
    public static IReadOnlyList<ShippedFile> VerifiedFiles(string report, string modDirectory)
    {
        var verified = Result().Match(report);
        if (!verified.Success || verified.Groups["version"].Value != ModInfo.Version || verified.Groups["passed"].Value != verified.Groups["total"].Value)
        {
            throw new ModException($"Rapport de vérification absent, en échec ou d'une autre version que {ModInfo.Version} : relancer build.");
        }

        var expected = FileRow().Matches(report)
            .Select(m => new ShippedFile(m.Groups["path"].Value, long.Parse(m.Groups["size"].Value, CultureInfo.InvariantCulture), m.Groups["sha"].Value))
            .ToList();
        var actual = ShippedFile.In(modDirectory);
        var changed = actual.Except(expected).Concat(expected.Except(actual)).Select(f => f.RelativePath).Distinct(StringComparer.Ordinal).ToList();
        return changed.Count == 0
            ? actual
            : throw ModException.WithDetails("dist/ n'est pas celui que la vérification a validé :", changed);
    }

    [GeneratedRegex(@"\A# [^\r\n]* (?<version>\d+\.\d+\.\d+\S*)\r?\n.*?^\*\*[^\r\n]* (?<passed>\d+)/(?<total>\d+) ", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex Result();

    [GeneratedRegex(@"^\| `(?<path>[^`]+)` \| (?<size>\d+) \| `(?<sha>[0-9A-F]{64})` \|\r?$", RegexOptions.Multiline)]
    private static partial Regex FileRow();
}
