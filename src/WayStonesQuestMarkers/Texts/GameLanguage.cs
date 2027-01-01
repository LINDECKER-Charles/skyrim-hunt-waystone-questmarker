namespace WayStonesQuestMarkers.Texts;

/// <summary>Value of <c>sLanguage</c> in Skyrim.ini, which names the text files the game and SkyUI load.</summary>
/// <param name="Name">Upper case, as in the file names.</param>
/// <param name="TextsName">File of <c>data/texts</c> holding the texts shown in that language.</param>
internal sealed record GameLanguage(string Name, string TextsName)
{
    public const string English = "english";
    public const string French = "french";

    /// <summary>
    /// The nine languages of the game, then those fan translations set. A language without its own file would show
    /// "LOOKUP FAILED" in the journal and raw keys in the menu: those not translated yet get the English texts.
    /// </summary>
    public static readonly IReadOnlyList<GameLanguage> All =
    [
        new("ENGLISH", English),
        new("FRENCH", French),
        new("GERMAN", English),
        new("ITALIAN", English),
        new("SPANISH", English),
        new("POLISH", English),
        new("RUSSIAN", English),
        new("JAPANESE", English),
        new("CHINESE", English),
        new("CZECH", English),
        new("PORTUGUESE", English),
        new("TURKISH", English),
    ];
}
