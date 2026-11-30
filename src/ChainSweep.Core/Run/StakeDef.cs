namespace ChainSweep.Core.Run;

/// <summary>
/// A difficulty level from data/stakes.json (GAMELOGIC §11.2). <see cref="Level"/> is its index (White 0 … Gold 7);
/// a stake includes the rules of every lower level.
/// </summary>
public sealed class StakeDef
{
    internal StakeDef(string id, string name, string text, int level, RuleModifiers rules)
    {
        Id = id;
        Name = name;
        Text = text;
        Level = level;
        Rules = rules;
    }

    internal static StakeDef White() => new("white", "White", "Base game", 0, RuleModifiers.None);

    public string Id { get; }
    public string Name { get; }
    public string Text { get; }
    public int Level { get; }
    /// <summary>Only this stake's own additions; <see cref="RunRules"/> stacks the lower ones.</summary>
    public RuleModifiers Rules { get; }
}
