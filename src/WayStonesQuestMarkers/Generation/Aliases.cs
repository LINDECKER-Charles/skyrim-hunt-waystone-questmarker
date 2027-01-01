using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;

namespace WayStonesQuestMarkers.Generation;

/// <summary>Quest aliases of the mod. None is a quest object: this mod never locks an item in the inventory.</summary>
internal static class Aliases
{
    public const uint PlayerId = 0;
    public const string PlayerName = "Player";

    /// <summary>
    /// Optional: an alias the engine cannot fill never blocks its quest. AllowDisabled and AllowReserved: the
    /// reference or place stays eligible when disabled, or held by another quest.
    /// </summary>
    public const QuestAlias.Flag Lenient = QuestAlias.Flag.Optional | QuestAlias.Flag.AllowDisabled | QuestAlias.Flag.AllowReserved;

    /// <summary>StoresText: the game keeps the name an objective shows, as its own quests do for the same use.</summary>
    public const QuestAlias.Flag NamedInText = Lenient | QuestAlias.Flag.StoresText;

    private static readonly FormKey PlayerRef = new(ModKey.FromFileName("Skyrim.esm"), 0x14);

    public static QuestAlias Player() => Reference(PlayerId, PlayerName, 0, PlayerRef);

    public static QuestAlias Reference(uint id, string name, QuestAlias.Flag flags, FormKey reference) => new()
    {
        ID = id,
        Type = QuestAlias.TypeEnum.Reference,
        Name = name,
        Flags = flags,
        ForcedReference = new FormLinkNullable<IPlacedGetter>(reference),

        // The Creation Kit always writes this one, null when no voice type is set.
        VoiceTypes = new FormLinkNullable<IAliasVoiceTypeGetter>(FormKey.Null),
    };

    public static QuestAlias Place(uint id, string name, QuestAlias.Flag flags, FormKey location) => new()
    {
        ID = id,
        Type = QuestAlias.TypeEnum.Location,
        Name = name,
        Flags = flags,
        SpecificLocation = new FormLinkNullable<ILocationGetter>(location),
    };

    /// <summary>Tag the journal replaces with the name of an alias of the same quest.</summary>
    public static string TextTag(string aliasName) => $"<Alias={aliasName}>";
}
