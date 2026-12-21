using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gifteds.Core.World;

internal sealed class LdtkRoot
{
    [JsonPropertyName("jsonVersion")]
    public string? JsonVersion { get; set; }

    [JsonPropertyName("levels")]
    public List<LdtkLevel> Levels { get; set; } = [];
}

internal sealed class LdtkLevel
{
    [JsonPropertyName("identifier")]
    public string Identifier { get; set; } = string.Empty;

    [JsonPropertyName("pxWid")]
    public int PxWid { get; set; }

    [JsonPropertyName("pxHei")]
    public int PxHei { get; set; }

    [JsonPropertyName("fieldInstances")]
    public List<LdtkFieldInstance>? FieldInstances { get; set; }

    [JsonPropertyName("layerInstances")]
    public List<LdtkLayerInstance>? LayerInstances { get; set; }
}

internal sealed class LdtkLayerInstance
{
    [JsonPropertyName("__identifier")]
    public string Identifier { get; set; } = string.Empty;

    [JsonPropertyName("__type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("__cWid")]
    public int GridWidth { get; set; }

    [JsonPropertyName("__cHei")]
    public int GridHeight { get; set; }

    [JsonPropertyName("__gridSize")]
    public int GridSize { get; set; }

    [JsonPropertyName("intGridCsv")]
    public List<int>? IntGridCsv { get; set; }

    [JsonPropertyName("entityInstances")]
    public List<LdtkEntityInstance>? EntityInstances { get; set; }
}

internal sealed class LdtkEntityInstance
{
    [JsonPropertyName("__identifier")]
    public string Identifier { get; set; } = string.Empty;

    [JsonPropertyName("px")]
    public List<int>? Px { get; set; }

    [JsonPropertyName("width")]
    public int Width { get; set; }

    [JsonPropertyName("height")]
    public int Height { get; set; }

    [JsonPropertyName("fieldInstances")]
    public List<LdtkFieldInstance>? FieldInstances { get; set; }
}

internal sealed class LdtkFieldInstance
{
    [JsonPropertyName("__identifier")]
    public string Identifier { get; set; } = string.Empty;

    [JsonPropertyName("__type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("__value")]
    public JsonElement Value { get; set; }
}
