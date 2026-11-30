using System;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace ChainSweep.Core.Run.Save;

/// <summary>
/// RunSave ⇄ JSON text (ARCHITECTURE §14). Core does no file IO: the host (Godot: user://) stores the text.
/// Every save carries <c>saveVersion</c>; older versions are upgraded step by step by <see cref="Migrations"/>
/// before deserialising, newer ones are refused.
/// </summary>
public static class SaveCodec
{
    /// <summary>Bump when the save shape changes, and add the upgrade step from the previous version to <see cref="Migrations"/>.</summary>
    public const int CurrentVersion = 6;

    /// <summary>
    /// Migrations[i] upgrades a save of version i + 1 to i + 2 (index 0: v1 → v2).
    /// </summary>
    internal static readonly Func<JsonObject, JsonObject>[] Migrations = { V1ToV2, V2ToV3, V3ToV4, V4ToV5, V5ToV6 };

    /// <summary>
    /// v6 (Items+) saves the Survey Map levels (GAMELOGIC §8.7) and the hearts lost this run (Glass Heart). Before v6
    /// no map existed (every number at level 1) and no item read the hearts lost, so 0 is safe. Saves before v6 had
    /// up to 5 item and 2 consumable slots: shorter arrays load into the larger slot rows as empty slots.
    /// </summary>
    private static JsonObject V5ToV6(JsonObject root)
    {
        if (root["mapLevels"] is null)
        {
            var levels = new JsonArray();
            for (int i = 0; i < Scoring.ActionContext.NumberSlots; i++) levels.Add(1);
            root["mapLevels"] = levels;
        }
        root["heartsLost"] ??= 0;
        return root;
    }

    /// <summary>v5 (M8 Endless Field) saves the mode (run or field) and, for a field, its log as a compressed replay.</summary>
    private static JsonObject V4ToV5(JsonObject root)
    {
        root["mode"] ??= nameof(RunMode.Run);
        return root;
    }

    /// <summary>
    /// v4 (M7 kits and stakes) saves the run's kit, stake, Gentle and seeded marks. Every run before M7 was Classic on
    /// White, rolled from a random seed.
    /// </summary>
    private static JsonObject V3ToV4(JsonObject root)
    {
        root["kit"] ??= "classic";
        root["stake"] ??= "white";
        root["gentle"] ??= false;
        root["seeded"] ??= false;
        return root;
    }

    /// <summary>
    /// v3 (M6 hex boards) saves the board's shape and size. Every board before M6 was rect, and size 0 means "from the
    /// ante rules", which is how a v2 board got its size.
    /// </summary>
    private static JsonObject V2ToV3(JsonObject root)
    {
        if (root["board"] is JsonObject board)
        {
            board["shape"] ??= nameof(Grid.GridShape.Rect);
            board["size"] ??= 0;
        }
        return root;
    }

    /// <summary>
    /// v2 (M5 events) adds the ante's boss and the board's start event. v1 builds had no events and could only draw
    /// The Hourglass (event and hex bosses were off), so a v1 run keeps that boss and its board plays Normal.
    /// </summary>
    private static JsonObject V1ToV2(JsonObject root)
    {
        root["boss"] ??= "the_hourglass";
        if (root["board"] is JsonObject board) board["event"] ??= "normal";
        return root;
    }

    public static string ToJson(RunSave save)
    {
        if (save is null) throw new ArgumentNullException(nameof(save));
        return JsonSerializer.Serialize(save, SaveJsonContext.Default.RunSave);
    }

    /// <exception cref="FormatException">Not a save, a broken one, or one from a newer build.</exception>
    public static RunSave FromJson(string json) => FromJson(json, Migrations, CurrentVersion);

    internal static RunSave FromJson(string json, Func<JsonObject, JsonObject>[] migrations, int currentVersion)
    {
        JsonObject root;
        try
        {
            root = JsonNode.Parse(json) as JsonObject ?? throw new FormatException("Save is not a JSON object.");
        }
        catch (JsonException e)
        {
            throw new FormatException("Invalid save: " + e.Message, e);
        }
        if (root["saveVersion"] is not JsonValue v || !v.TryGetValue(out int version) || version < 1)
            throw new FormatException("Invalid save: missing saveVersion.");
        if (version > currentVersion)
            throw new FormatException("Save version " + version + " is newer than this build (" + currentVersion + ").");
        for (; version < currentVersion; version++)
        {
            root = migrations[version - 1](root);
            root["saveVersion"] = version + 1;
        }
        RunSave? save;
        try
        {
            save = root.Deserialize(SaveJsonContext.Default.RunSave);
        }
        catch (JsonException e)
        {
            throw new FormatException("Invalid save: " + e.Message, e);
        }
        if (save is null) throw new FormatException("Invalid save: empty document.");
        if ((save.Shop is null) == (save.Board is null)) throw new FormatException("Invalid save: needs exactly one of shop / board.");
        return save;
    }
}

/// <summary>Source-generated JSON metadata for saves (no reflection: safe for trimmed exports).</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(RunSave))]
internal sealed partial class SaveJsonContext : JsonSerializerContext
{
}
