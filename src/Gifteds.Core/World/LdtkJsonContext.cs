using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gifteds.Core.World;

[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(LdtkRoot))]
internal partial class LdtkJsonContext : JsonSerializerContext
{
}
