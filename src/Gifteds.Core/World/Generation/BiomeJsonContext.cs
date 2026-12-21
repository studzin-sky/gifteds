using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gifteds.Core.World.Generation;

[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    WriteIndented = true)]
[JsonSerializable(typeof(BiomeRuleset))]
[JsonSerializable(typeof(BranchRule))]
internal partial class BiomeJsonContext : JsonSerializerContext
{
}
