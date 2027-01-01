namespace WayStonesQuestMarkers.Papyrus;

/// <summary>A Papyrus script shipped with the mod, compiled from <c>src/Papyrus</c>.</summary>
/// <param name="Parent">Script it extends.</param>
internal sealed record ShippedScript(string Name, string Parent)
{
    public string SourceFileName => Name + ".psc";

    public string CompiledFileName => Name + ".pex";

    public override string ToString() => Name;
}

/// <summary>The scripts of the mod and the names their properties are bound by, shared by the generator and the verifier.</summary>
internal static class ModScripts
{
    /// <summary>State of the collection and of the region quests (tracker quest).</summary>
    public static readonly ShippedScript Tracker = new("WayStonesQM_Tracker", "Quest");

    /// <summary>Reports the opening of one chest (chest aliases of the tracker quest).</summary>
    public static readonly ShippedScript ChestAlias = new("WayStonesQM_ChestAlias", "ReferenceAlias");

    /// <summary>Forwards save loads and the notes taken from the chests (player alias of the tracker quest).</summary>
    public static readonly ShippedScript PlayerAlias = new("WayStonesQM_PlayerAlias", "ReferenceAlias");

    /// <summary>SkyUI configuration menu (menu quest).</summary>
    public static readonly ShippedScript Config = new("WayStonesQM_Config", "SKI_ConfigBase");

    public static readonly IReadOnlyList<ShippedScript> All = [Tracker, ChestAlias, PlayerAlias, Config];

    /// <summary>SkyUI's player alias script: registers the menu again on each save load.</summary>
    public const string SkyUiPlayerLoadGameAlias = "SKI_PlayerLoadGameAlias";

    /// <summary>Function of <see cref="Tracker"/> returning the version as a literal: a save would keep an old property value.</summary>
    public const string VersionFunction = "Version";

    /// <summary>Properties of <see cref="Tracker"/>. <c>Chests</c> to <c>Places</c> are parallel, in the order of the way stone table.</summary>
    public static class TrackerProperties
    {
        public const string RegionQuests = "RegionQuests";
        public const string Chests = "Chests";
        public const string ChestIds = "ChestIds";
        public const string StoneRegions = "StoneRegions";
        public const string Objectives = "Objectives";
        public const string Places = "Places";
        public const string WayStoneNote = "WayStoneNote";
        public const string WelcomeMessage = "WelcomeMessage";
        public const string MissingMessage = "MissingMessage";
    }

    public const string ChestAliasIndex = "Index";

    public const string PlayerAliasNote = "WayStoneNote";

    public const string ConfigTracker = "Tracker";
}
