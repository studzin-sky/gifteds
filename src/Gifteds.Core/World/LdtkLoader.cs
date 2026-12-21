using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Gifteds.Core.World.Generation;
using Microsoft.Xna.Framework;

namespace Gifteds.Core.World;

/// <summary>
/// NativeAOT-safe LDtk 1.5+ JSON map loader powered by System.Text.Json Source Generators.
/// Supports both single-level maps and multi-level procedural biome room pools.
/// </summary>
public static class LdtkLoader
{
    public static TileMap LoadFromFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return TileMap.CreateFallbackArena();
        }

        string json = File.ReadAllText(path);
        return LoadFromJson(json);
    }

    public static TileMap LoadFromJson(string json)
    {
        LdtkRoot root = DeserializeRoot(json);
        LdtkLevel level = root.Levels[0];
        var (width, height, tileSize, tiles, spawns) = ParseLevelGeometry(level);
        string levelName = string.IsNullOrWhiteSpace(level.Identifier) ? "UnnamedLevel" : level.Identifier;
        return new TileMap(levelName, width, height, tileSize, tiles, spawns);
    }

    public static IReadOnlyList<RoomTemplate> LoadRoomPoolFromFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            throw new FileNotFoundException($"LDtk room pool file not found: '{path}'.", path);
        }

        string json = File.ReadAllText(path);
        return LoadRoomPoolFromJson(json);
    }

    public static IReadOnlyList<RoomTemplate> LoadRoomPoolFromJson(string json)
    {
        LdtkRoot root = DeserializeRoot(json);
        var templates = new List<RoomTemplate>(root.Levels.Count);

        foreach (LdtkLevel level in root.Levels)
        {
            templates.Add(ParseRoomTemplate(level));
        }

        return templates;
    }

    private static LdtkRoot DeserializeRoot(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new ArgumentException("LDtk JSON content cannot be empty.", nameof(json));
        }

        LdtkRoot? root = JsonSerializer.Deserialize(json, LdtkJsonContext.Default.LdtkRoot);
        if (root is null || root.Levels.Count == 0)
        {
            throw new InvalidDataException("LDtk JSON does not contain any levels.");
        }

        return root;
    }

    private static (int Width, int Height, int TileSize, TileKind[] Tiles, List<EntitySpawn> Spawns) ParseLevelGeometry(LdtkLevel level)
    {
        List<LdtkLayerInstance> layers = level.LayerInstances ?? [];

        LdtkLayerInstance? collisionLayer = null;
        foreach (LdtkLayerInstance layer in layers)
        {
            if (string.Equals(layer.Identifier, "Collision", StringComparison.OrdinalIgnoreCase) &&
                layer.IntGridCsv is not null)
            {
                collisionLayer = layer;
                break;
            }
        }

        if (collisionLayer is null)
        {
            foreach (LdtkLayerInstance layer in layers)
            {
                if (string.Equals(layer.Type, "IntGrid", StringComparison.OrdinalIgnoreCase) &&
                    layer.IntGridCsv is not null)
                {
                    collisionLayer = layer;
                    break;
                }
            }
        }

        int tileSize = collisionLayer is { GridSize: > 0 } ? collisionLayer.GridSize : 16;
        int width = collisionLayer is { GridWidth: > 0 } ? collisionLayer.GridWidth : Math.Max(1, level.PxWid / tileSize);
        int height = collisionLayer is { GridHeight: > 0 } ? collisionLayer.GridHeight : Math.Max(1, level.PxHei / tileSize);

        var tiles = new TileKind[width * height];
        if (collisionLayer?.IntGridCsv is { } csv)
        {
            int count = Math.Min(csv.Count, tiles.Length);
            for (int i = 0; i < count; i++)
            {
                tiles[i] = csv[i] switch
                {
                    1 => TileKind.Solid,
                    2 => TileKind.OneWayPlatform,
                    3 => TileKind.Hazard,
                    _ => TileKind.Empty
                };
            }
        }

        var spawns = new List<EntitySpawn>();
        foreach (LdtkLayerInstance layer in layers)
        {
            if (layer.EntityInstances is null)
            {
                continue;
            }

            foreach (LdtkEntityInstance entity in layer.EntityInstances)
            {
                float x = entity.Px is { Count: >= 1 } ? entity.Px[0] : 0f;
                float y = entity.Px is { Count: >= 2 } ? entity.Px[1] : 0f;

                var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (entity.FieldInstances is not null)
                {
                    foreach (LdtkFieldInstance field in entity.FieldInstances)
                    {
                        fields[field.Identifier] = ExtractFieldValue(field.Value);
                    }
                }

                spawns.Add(new EntitySpawn(
                    entity.Identifier,
                    new Vector2(x, y),
                    entity.Width,
                    entity.Height,
                    fields));
            }
        }

        return (width, height, tileSize, tiles, spawns);
    }

    private static RoomTemplate ParseRoomTemplate(LdtkLevel level)
    {
        var (width, height, tileSize, tiles, rawSpawns) = ParseLevelGeometry(level);
        string id = string.IsNullOrWhiteSpace(level.Identifier) ? "UnnamedRoom" : level.Identifier;

        // Parse level custom fields
        RoomType roomType = InferRoomTypeFromId(id);
        float weight = 1.0f;
        bool allowFlipX = true;
        int minDepth = 0;
        int maxDepth = 99;
        var tags = new List<string>();

        if (level.FieldInstances is not null)
        {
            foreach (LdtkFieldInstance field in level.FieldInstances)
            {
                if (string.Equals(field.Identifier, "RoomType", StringComparison.OrdinalIgnoreCase))
                {
                    string raw = ExtractFieldValue(field.Value);
                    if (TryParseRoomType(raw, out RoomType parsed))
                    {
                        roomType = parsed;
                    }
                }
                else if (string.Equals(field.Identifier, "Weight", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryExtractFloat(field.Value, out float parsedWeight) && parsedWeight > 0f)
                    {
                        weight = parsedWeight;
                    }
                }
                else if (string.Equals(field.Identifier, "AllowFlipX", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryExtractBool(field.Value, out bool parsedFlip))
                    {
                        allowFlipX = parsedFlip;
                    }
                }
                else if (string.Equals(field.Identifier, "MinDepth", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryExtractInt(field.Value, out int parsedMin))
                    {
                        minDepth = Math.Max(0, parsedMin);
                    }
                }
                else if (string.Equals(field.Identifier, "MaxDepth", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryExtractInt(field.Value, out int parsedMax))
                    {
                        maxDepth = parsedMax;
                    }
                }
                else if (string.Equals(field.Identifier, "Tags", StringComparison.OrdinalIgnoreCase))
                {
                    ExtractTags(field.Value, tags);
                }
            }
        }

        // Separate Door entities into DoorSockets; keep gameplay entities as Spawns
        var doors = new List<DoorSocket>();
        var gameplaySpawns = new List<EntitySpawn>(rawSpawns.Count);
        int levelPxWid = width * tileSize;
        int levelPxHei = height * tileSize;

        foreach (EntitySpawn spawn in rawSpawns)
        {
            if (string.Equals(spawn.Identifier, "Door", StringComparison.OrdinalIgnoreCase))
            {
                DoorDirection dir = DoorDirection.None;
                if (spawn.Fields.TryGetValue("Side", out string? sideRaw))
                {
                    DoorDirectionExtensions.TryParseSide(sideRaw, out dir);
                }

                if (dir == DoorDirection.None)
                {
                    dir = DetectDoorDirectionFromPosition(spawn, levelPxWid, levelPxHei, tileSize);
                }

                if (dir != DoorDirection.None)
                {
                    int wTiles = Math.Max(1, spawn.Width > 0 ? (int)MathF.Round((float)spawn.Width / tileSize) : 1);
                    int hTiles = Math.Max(1, spawn.Height > 0 ? (int)MathF.Round((float)spawn.Height / tileSize) : 1);
                    int tileX = Math.Clamp((int)MathF.Round(spawn.Position.X / tileSize), 0, Math.Max(0, width - wTiles));
                    int tileY = Math.Clamp((int)MathF.Round(spawn.Position.Y / tileSize), 0, Math.Max(0, height - hTiles));
                    doors.Add(new DoorSocket(dir, tileX, tileY, wTiles, hTiles));
                }
            }
            else
            {
                gameplaySpawns.Add(spawn);
            }
        }

        return new RoomTemplate(
            id,
            roomType,
            width,
            height,
            tileSize,
            tiles,
            doors,
            gameplaySpawns,
            weight,
            allowFlipX,
            minDepth,
            maxDepth,
            tags);
    }

    private static DoorDirection DetectDoorDirectionFromPosition(EntitySpawn door, int levelPxWid, int levelPxHei, int tileSize)
    {
        float leftDist = door.Position.X;
        float rightDist = levelPxWid - (door.Position.X + Math.Max(tileSize, door.Width));
        float topDist = door.Position.Y;
        float bottomDist = levelPxHei - (door.Position.Y + Math.Max(tileSize, door.Height));

        float minDist = MathF.Min(MathF.Min(leftDist, rightDist), MathF.Min(topDist, bottomDist));
        if (minDist == leftDist) return DoorDirection.Left;
        if (minDist == rightDist) return DoorDirection.Right;
        if (minDist == topDist) return DoorDirection.Top;
        return DoorDirection.Bottom;
    }

    private static RoomType InferRoomTypeFromId(string id)
    {
        if (id.StartsWith("Start", StringComparison.OrdinalIgnoreCase)) return RoomType.Start;
        if (id.StartsWith("Boss", StringComparison.OrdinalIgnoreCase)) return RoomType.Boss;
        if (id.StartsWith("Treasure", StringComparison.OrdinalIgnoreCase)) return RoomType.Treasure;
        if (id.StartsWith("Shrine", StringComparison.OrdinalIgnoreCase)) return RoomType.Shrine;
        if (id.StartsWith("Vertical", StringComparison.OrdinalIgnoreCase)) return RoomType.Vertical;
        if (id.StartsWith("Corridor", StringComparison.OrdinalIgnoreCase)) return RoomType.Corridor;
        if (id.StartsWith("Exit", StringComparison.OrdinalIgnoreCase)) return RoomType.Exit;
        return RoomType.Combat;
    }

    private static bool TryParseRoomType(string value, out RoomType type)
    {
        type = RoomType.Combat;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        switch (value.Trim().ToLowerInvariant())
        {
            case "start": type = RoomType.Start; return true;
            case "combat": type = RoomType.Combat; return true;
            case "corridor": type = RoomType.Corridor; return true;
            case "vertical": type = RoomType.Vertical; return true;
            case "treasure": type = RoomType.Treasure; return true;
            case "shrine": type = RoomType.Shrine; return true;
            case "boss": type = RoomType.Boss; return true;
            case "exit": type = RoomType.Exit; return true;
            default: return false;
        }
    }

    private static bool TryExtractFloat(JsonElement element, out float value)
    {
        if (element.ValueKind == JsonValueKind.Number && element.TryGetSingle(out value))
        {
            return true;
        }

        if (element.ValueKind == JsonValueKind.String &&
            float.TryParse(element.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        value = 0f;
        return false;
    }

    private static bool TryExtractInt(JsonElement element, out int value)
    {
        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value))
        {
            return true;
        }

        if (element.ValueKind == JsonValueKind.String &&
            int.TryParse(element.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        value = 0;
        return false;
    }

    private static bool TryExtractBool(JsonElement element, out bool value)
    {
        if (element.ValueKind == JsonValueKind.True)
        {
            value = true;
            return true;
        }

        if (element.ValueKind == JsonValueKind.False)
        {
            value = false;
            return true;
        }

        if (element.ValueKind == JsonValueKind.String &&
            bool.TryParse(element.GetString(), out value))
        {
            return true;
        }

        value = false;
        return false;
    }

    private static void ExtractTags(JsonElement element, List<string> target)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                string tag = ExtractFieldValue(item).Trim();
                if (!string.IsNullOrEmpty(tag))
                {
                    target.Add(tag);
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.String)
        {
            string? raw = element.GetString();
            if (!string.IsNullOrWhiteSpace(raw))
            {
                foreach (string part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    target.Add(part);
                }
            }
        }
    }

    private static string ExtractFieldValue(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString() ?? string.Empty,
            JsonValueKind.Number => element.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            JsonValueKind.Null or JsonValueKind.Undefined => string.Empty,
            _ => element.GetRawText()
        };
    }
}
