using System;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace ChainSweep.Core.Meta;

/// <summary>
/// Profile ⇄ JSON text, the same layering as the run save's SaveCodec: every file carries <c>profileVersion</c>, older
/// versions are upgraded step by step by <see cref="Migrations"/>, newer or broken ones are refused
/// (<see cref="FormatException"/>). Core does no file IO.
/// </summary>
public static class ProfileCodec
{
    /// <summary>Bump when the profile shape changes, and add the upgrade step to <see cref="Migrations"/>.</summary>
    public const int CurrentVersion = 1;

    /// <summary>Migrations[i] upgrades a profile of version i + 1 to i + 2. None yet (v1 is the first, M7).</summary>
    internal static readonly Func<JsonObject, JsonObject>[] Migrations = Array.Empty<Func<JsonObject, JsonObject>>();

    public static string ToJson(Profile profile)
    {
        if (profile is null) throw new ArgumentNullException(nameof(profile));
        profile.ProfileVersion = CurrentVersion;
        return JsonSerializer.Serialize(profile, ProfileJsonContext.Default.Profile);
    }

    /// <exception cref="FormatException">Not a profile, a broken one, or one from a newer build.</exception>
    public static Profile FromJson(string json) => FromJson(json, Migrations, CurrentVersion);

    internal static Profile FromJson(string json, Func<JsonObject, JsonObject>[] migrations, int currentVersion)
    {
        JsonObject root;
        try
        {
            root = JsonNode.Parse(json) as JsonObject ?? throw new FormatException("Profile is not a JSON object.");
        }
        catch (JsonException e)
        {
            throw new FormatException("Invalid profile: " + e.Message, e);
        }
        if (root["profileVersion"] is not JsonValue v || !v.TryGetValue(out int version) || version < 1)
            throw new FormatException("Invalid profile: missing profileVersion.");
        if (version > currentVersion)
            throw new FormatException("Profile version " + version + " is newer than this build (" + currentVersion + ").");
        for (; version < currentVersion; version++)
        {
            root = migrations[version - 1](root);
            root["profileVersion"] = version + 1;
        }
        Profile? p;
        try
        {
            p = root.Deserialize(ProfileJsonContext.Default.Profile);
        }
        catch (JsonException e)
        {
            throw new FormatException("Invalid profile: " + e.Message, e);
        }
        if (p is null) throw new FormatException("Invalid profile: empty document.");
        p.Normalize();
        return p;
    }
}

/// <summary>Source-generated JSON metadata for the profile (no reflection: safe for trimmed exports).</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(Profile))]
internal sealed partial class ProfileJsonContext : JsonSerializerContext
{
}
