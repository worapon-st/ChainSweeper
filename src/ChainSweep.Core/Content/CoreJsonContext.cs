using System.Text.Json.Serialization;

namespace ChainSweep.Core.Content;

/// <summary>Source-generated JSON metadata: no runtime reflection, safe for trimmed Godot exports.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(Tuning))]
internal sealed partial class CoreJsonContext : JsonSerializerContext
{
}
