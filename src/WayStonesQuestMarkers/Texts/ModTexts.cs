using System.Text.Json;
using System.Text.Json.Serialization;
using WayStonesQuestMarkers.Stones;

namespace WayStonesQuestMarkers.Texts;

/// <summary>Journal texts of one region quest.</summary>
internal sealed record RegionTexts(string Title, string Started, string Completed);

/// <summary>Every text the mod adds, in one language: <c>data/texts/&lt;language&gt;.json</c>.</summary>
/// <param name="Objective">Objective of every way stone, with the <see cref="PlaceSlot"/>.</param>
/// <param name="Missing">Message naming the number of way stones missing, in the <see cref="CountSlot"/>.</param>
/// <param name="Menu">MCM texts by key, without the <see cref="MenuTranslations.KeyPrefix"/>.</param>
internal sealed record ModTexts(
    string Objective,
    string Welcome,
    string Missing,
    IReadOnlyDictionary<string, RegionTexts> Regions,
    IReadOnlyDictionary<string, string> Menu)
{
    public const string PlaceSlot = "{place}";

    /// <summary>Format the game fills with the number given to the message.</summary>
    public const string CountSlot = "%.0f";

    /// <summary>Slot SkyUI fills with the count of the region.</summary>
    public const string MenuSlot = "{}";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    /// <summary>Key in <see cref="Menu"/> of the name of a region.</summary>
    public static string RegionMenuKey(string region) => $"Region_{region}";

    public string ObjectiveFor(string place) => Objective.Replace(PlaceSlot, place, StringComparison.Ordinal);

    /// <summary>Texts of every file named by <see cref="GameLanguage.All"/>, by file name.</summary>
    public static IReadOnlyDictionary<string, ModTexts> LoadAll(string directory, StoneTable table)
    {
        var all = GameLanguage.All.Select(l => l.TextsName).Distinct().ToDictionary(name => name, name => Load(Path.Combine(directory, name + ".json")));
        var problems = all.SelectMany(t => t.Value.Problems(table, all[GameLanguage.English]).Select(p => $"{t.Key} : {p}")).ToList();
        return problems.Count == 0 ? all : throw ModException.WithDetails("Textes invalides :", problems);
    }

    public IEnumerable<string> Problems(StoneTable table, ModTexts reference)
    {
        var slots = table.Regions.Select(r => (Text: Menu.GetValueOrDefault(RegionMenuKey(r), string.Empty), Slot: MenuSlot))
            .Append((Text: Objective, Slot: PlaceSlot))
            .Append((Text: Missing, Slot: CountSlot));
        foreach (var (text, slot) in slots.Where(s => s.Text.Split(s.Slot).Length != 2))
        {
            yield return $"« {text} » : {slot} attendu une fois";
        }

        foreach (var problem in Differences("région", table.Regions, Regions.Keys).Concat(Differences("texte de menu", reference.Menu.Keys, Menu.Keys)))
        {
            yield return problem;
        }

        // A tab or a line break would end the entry in the menu file; '<' opens a text tag in the journal.
        var texts = Menu.Values.Concat([Objective, Welcome, Missing]).Concat(Regions.Values.SelectMany(t => new[] { t.Title, t.Started, t.Completed }));
        foreach (var text in texts.Where(t => string.IsNullOrWhiteSpace(t) || t.AsSpan().IndexOfAny("\t\r\n<>") >= 0))
        {
            yield return $"texte vide ou avec un caractère réservé : « {text} »";
        }
    }

    private static IEnumerable<string> Differences(string what, IEnumerable<string> expected, IEnumerable<string> actual) =>
        expected.Except(actual).Select(key => $"{what} {key} absent").Concat(actual.Except(expected).Select(key => $"{what} {key} inconnu"));

    private static ModTexts Load(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<ModTexts>(File.ReadAllText(path), Json) ?? throw new ModException($"{path} vide.");
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            throw new ModException($"{path} illisible : {ex.Message}", ex);
        }
    }
}
