using WayStonesQuestMarkers.Papyrus;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace WayStonesQuestMarkers.Generation;

/// <summary>Scripts attached to a quest and to its aliases, laid out as the Creation Kit writes them.</summary>
internal static class ScriptBindings
{
    private const short Version = 5;
    private const ushort ObjectFormat = 2;
    private const byte ExtraBindDataVersion = 2;
    private const short NoAlias = -1;

    public static QuestAdapter Adapter(FormKey quest, ScriptEntry script, IEnumerable<(uint AliasId, ScriptEntry Script)> aliasScripts)
    {
        var adapter = new QuestAdapter
        {
            Version = Version,
            ObjectFormat = ObjectFormat,
            ExtraBindDataVersion = ExtraBindDataVersion,
            FileName = string.Empty,
        };
        adapter.Scripts.Add(script);
        foreach (var (aliasId, aliasScript) in aliasScripts)
        {
            var alias = new QuestFragmentAlias
            {
                Property = new ScriptObjectProperty { Object = Link(quest), Alias = checked((short)aliasId) },
                Version = Version,
                ObjectFormat = ObjectFormat,
            };
            alias.Scripts.Add(aliasScript);
            adapter.Aliases.Add(alias);
        }

        return adapter;
    }

    public static ScriptEntry Script(ShippedScript script, params ScriptProperty[] properties) => Script(script.Name, properties);

    public static ScriptEntry Script(string name, params ScriptProperty[] properties)
    {
        var entry = new ScriptEntry { Name = name, Flags = ScriptEntry.Flag.Local };
        entry.Properties.AddRange(properties);
        return entry;
    }

    public static ScriptProperty Object(string name, FormKey value) =>
        new ScriptObjectProperty { Name = name, Flags = ScriptProperty.Flag.Edited, Object = Link(value), Alias = NoAlias };

    public static ScriptProperty Objects(string name, IEnumerable<FormKey> values)
    {
        var property = new ScriptObjectListProperty { Name = name, Flags = ScriptProperty.Flag.Edited };
        property.Objects.AddRange(values.Select(v => new ScriptObjectProperty { Object = Link(v), Alias = NoAlias }));
        return property;
    }

    public static ScriptProperty Int(string name, int value) =>
        new ScriptIntProperty { Name = name, Flags = ScriptProperty.Flag.Edited, Data = value };

    public static ScriptProperty Ints(string name, IEnumerable<int> values)
    {
        var property = new ScriptIntListProperty { Name = name, Flags = ScriptProperty.Flag.Edited };
        property.Data.AddRange(values);
        return property;
    }

    private static FormLink<ISkyrimMajorRecordGetter> Link(FormKey key) => new(key);
}
