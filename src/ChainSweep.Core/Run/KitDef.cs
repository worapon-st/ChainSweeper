namespace ChainSweep.Core.Run;

/// <summary>A starting setup from data/kits.json (GAMELOGIC §12), chosen at run start.</summary>
public sealed class KitDef
{
    internal KitDef(string id, string name, string text, string unlockText, UnlockCondition unlock, RuleModifiers rules)
    {
        Id = id;
        Name = name;
        Text = text;
        UnlockText = unlockText;
        Unlock = unlock;
        Rules = rules;
    }

    /// <summary>The built-in default when no kits.json is loaded (tests and tools that pass their own items).</summary>
    internal static KitDef Classic() => new("classic", "Classic", "The standard game.", "", UnlockCondition.Always, RuleModifiers.None);

    public string Id { get; }
    public string Name { get; }
    public string Text { get; }
    /// <summary>Hint on a locked kit ("Beat The Hive"); empty for kits that are always unlocked.</summary>
    public string UnlockText { get; }
    public UnlockCondition Unlock { get; }
    public RuleModifiers Rules { get; }
}
