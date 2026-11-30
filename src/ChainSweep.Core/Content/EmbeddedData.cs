using System.IO;

namespace ChainSweep.Core.Content;

/// <summary>Reads the data/*.json files embedded into the Core assembly.</summary>
internal static class EmbeddedData
{
    /// <summary>Every embedded data file (CoreInfo.BuildId hashes them).</summary>
    public static readonly string[] Names =
    {
        Tuning.EmbeddedName, ContentDb.EmbeddedItemsName, ContentDb.EmbeddedConsumablesName, ContentDb.EmbeddedBossesName,
        ContentDb.EmbeddedEventsName, ContentDb.EmbeddedKitsName, ContentDb.EmbeddedStakesName,
    };

    public static string ReadText(string logicalName)
    {
        using Stream? s = typeof(EmbeddedData).Assembly.GetManifestResourceStream(logicalName);
        if (s is null) throw new FileNotFoundException("Embedded data not found: " + logicalName);
        using var reader = new StreamReader(s);
        return reader.ReadToEnd();
    }
}
