using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Xna.Framework;

namespace Gifteds.Core.World;

/// <summary>
/// NativeAOT-safe LDtk 1.5+ JSON map loader powered by System.Text.Json Source Generators.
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
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new ArgumentException("LDtk JSON content cannot be empty.", nameof(json));
        }

        LdtkRoot? root = JsonSerializer.Deserialize(json, LdtkJsonContext.Default.LdtkRoot);
        if (root is null || root.Levels.Count == 0)
        {
            throw new InvalidDataException("LDtk JSON does not contain any levels.");
        }

        LdtkLevel level = root.Levels[0];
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

        string levelName = string.IsNullOrWhiteSpace(level.Identifier) ? "UnnamedLevel" : level.Identifier;
        return new TileMap(levelName, width, height, tileSize, tiles, spawns);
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
