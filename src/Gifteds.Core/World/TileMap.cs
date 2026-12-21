using System;
using System.Collections.Generic;
using Gifteds.Core.World.Generation;
using Microsoft.Xna.Framework;

namespace Gifteds.Core.World;

public enum TileKind
{
    Empty = 0,
    Solid = 1,
    OneWayPlatform = 2,
    Hazard = 3
}

public sealed record EntitySpawn(
    string Identifier,
    Vector2 Position,
    int Width,
    int Height,
    Dictionary<string, string> Fields);

/// <summary>
/// Runtime tile grid and entity spawn data for an arena level.
/// </summary>
public sealed class TileMap
{
    private readonly TileKind[] _tiles;

    public string LevelName { get; }
    public int Width { get; }
    public int Height { get; }
    public int TileSize { get; }
    public int WorldWidth => Width * TileSize;
    public int WorldHeight => Height * TileSize;
    public List<EntitySpawn> Spawns { get; }
    public IReadOnlyList<PlacedRoom> Rooms { get; }
    public int Seed { get; }
    public string BiomeId { get; }

    public TileMap(
        string levelName,
        int width,
        int height,
        int tileSize,
        TileKind[]? tiles = null,
        List<EntitySpawn>? spawns = null,
        IReadOnlyList<PlacedRoom>? rooms = null,
        int seed = 0,
        string biomeId = "")
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
        if (tileSize <= 0) throw new ArgumentOutOfRangeException(nameof(tileSize));

        LevelName = levelName;
        Width = width;
        Height = height;
        TileSize = tileSize;
        _tiles = tiles is { Length: > 0 } && tiles.Length == width * height
            ? tiles
            : new TileKind[width * height];
        Spawns = spawns ?? [];
        Rooms = rooms ?? Array.Empty<PlacedRoom>();
        Seed = seed;
        BiomeId = biomeId ?? string.Empty;
    }

    public TileKind GetTile(int tx, int ty)
    {
        if (tx < 0 || tx >= Width || ty < 0 || ty >= Height)
        {
            return TileKind.Empty;
        }

        return _tiles[ty * Width + tx];
    }

    public void SetTile(int tx, int ty, TileKind kind)
    {
        if (tx < 0 || tx >= Width || ty < 0 || ty >= Height)
        {
            return;
        }

        _tiles[ty * Width + tx] = kind;
    }

    public bool IsSolid(int tx, int ty) => GetTile(tx, ty) == TileKind.Solid;

    public bool IsOneWay(int tx, int ty) => GetTile(tx, ty) == TileKind.OneWayPlatform;

    public bool IsHazard(int tx, int ty) => GetTile(tx, ty) == TileKind.Hazard;

    /// <summary>
    /// Creates a built-in 40x20 (640x320 px) Valparaiso Port Arena fallback in case the LDtk file is missing.
    /// </summary>
    public static TileMap CreateFallbackArena()
    {
        const int width = 40;
        const int height = 20;
        const int tileSize = 16;

        var map = new TileMap("Valparaiso_Port_Fallback", width, height, tileSize);

        // Ground floor (rows 18-19) and ceiling (row 0)
        for (int x = 0; x < width; x++)
        {
            map.SetTile(x, 0, TileKind.Solid);
            map.SetTile(x, 18, TileKind.Solid);
            map.SetTile(x, 19, TileKind.Solid);
        }

        // Side walls (columns 0 and 39)
        for (int y = 0; y < height; y++)
        {
            map.SetTile(0, y, TileKind.Solid);
            map.SetTile(width - 1, y, TileKind.Solid);
        }

        // Left & right shipping container ledges (solid)
        for (int x = 2; x <= 6; x++)
        {
            map.SetTile(x, 15, TileKind.Solid);
        }

        for (int x = 33; x <= 37; x++)
        {
            map.SetTile(x, 15, TileKind.Solid);
        }

        // Tiered crane / catwalk one-way platforms
        for (int x = 8; x <= 14; x++) map.SetTile(x, 14, TileKind.OneWayPlatform);
        for (int x = 25; x <= 31; x++) map.SetTile(x, 14, TileKind.OneWayPlatform);
        for (int x = 16; x <= 23; x++) map.SetTile(x, 11, TileKind.OneWayPlatform);
        for (int x = 6; x <= 12; x++) map.SetTile(x, 8, TileKind.OneWayPlatform);
        for (int x = 27; x <= 33; x++) map.SetTile(x, 8, TileKind.OneWayPlatform);

        // Electrical hazard pit grates on floor edges
        map.SetTile(12, 17, TileKind.Hazard);
        map.SetTile(13, 17, TileKind.Hazard);
        map.SetTile(26, 17, TileKind.Hazard);
        map.SetTile(27, 17, TileKind.Hazard);

        // Entity spawns
        map.Spawns.Add(new EntitySpawn("PlayerSpawn", new Vector2(4 * tileSize, 17 * tileSize), 16, 24, new Dictionary<string, string> { ["PlayerIndex"] = "0" }));
        map.Spawns.Add(new EntitySpawn("PlayerSpawn", new Vector2(6 * tileSize, 17 * tileSize), 16, 24, new Dictionary<string, string> { ["PlayerIndex"] = "1" }));
        map.Spawns.Add(new EntitySpawn("BossSpawn", new Vector2(30 * tileSize, 16 * tileSize), 24, 32, new Dictionary<string, string> { ["BossId"] = "Vektor" }));
        map.Spawns.Add(new EntitySpawn("OmnikSpawn", new Vector2(20 * tileSize, 10 * tileSize), 16, 24, new Dictionary<string, string> { ["Kind"] = "Strider" }));
        map.Spawns.Add(new EntitySpawn("OmnikSpawn", new Vector2(28 * tileSize, 17 * tileSize), 20, 28, new Dictionary<string, string> { ["Kind"] = "Bastion" }));
        map.Spawns.Add(new EntitySpawn("GeneratorNode", new Vector2(10 * tileSize, 13 * tileSize), 16, 24, new Dictionary<string, string> { ["Id"] = "GenWest" }));
        map.Spawns.Add(new EntitySpawn("GeneratorNode", new Vector2(29 * tileSize, 13 * tileSize), 16, 24, new Dictionary<string, string> { ["Id"] = "GenEast" }));

        return map;
    }

    /// <summary>
    /// Creates an enemy-free 40x20 (640x320 px) Svalbard Practice Arena with stepped platforms
    /// and catwalks for testing movement, jumping, drop-through, and abilities.
    /// </summary>
    public static TileMap CreatePracticeArena()
    {
        const int width = 40;
        const int height = 20;
        const int tileSize = 16;

        var map = new TileMap("Svalbard_Practice_Range", width, height, tileSize);

        // Ground floor (rows 18-19) and ceiling (row 0)
        for (int x = 0; x < width; x++)
        {
            map.SetTile(x, 0, TileKind.Solid);
            map.SetTile(x, 18, TileKind.Solid);
            map.SetTile(x, 19, TileKind.Solid);
        }

        // Side walls
        for (int y = 0; y < height; y++)
        {
            map.SetTile(0, y, TileKind.Solid);
            map.SetTile(width - 1, y, TileKind.Solid);
        }

        // Solid training blocks for jump / ledge testing
        for (int x = 10; x <= 12; x++)
        {
            map.SetTile(x, 16, TileKind.Solid);
            map.SetTile(x, 17, TileKind.Solid);
        }

        for (int x = 28; x <= 30; x++)
        {
            map.SetTile(x, 15, TileKind.Solid);
            map.SetTile(x, 16, TileKind.Solid);
            map.SetTile(x, 17, TileKind.Solid);
        }

        // Stepped one-way catwalk platforms for jump + drop-through practice
        for (int x = 3; x <= 8; x++) map.SetTile(x, 14, TileKind.OneWayPlatform);
        for (int x = 15; x <= 21; x++) map.SetTile(x, 14, TileKind.OneWayPlatform);
        for (int x = 22; x <= 26; x++) map.SetTile(x, 11, TileKind.OneWayPlatform);
        for (int x = 10; x <= 16; x++) map.SetTile(x, 10, TileKind.OneWayPlatform);
        for (int x = 32; x <= 37; x++) map.SetTile(x, 12, TileKind.OneWayPlatform);
        for (int x = 18; x <= 25; x++) map.SetTile(x, 7, TileKind.OneWayPlatform);

        // Solo Kael spawn on the left side of the training floor
        map.Spawns.Add(new EntitySpawn("PlayerSpawn", new Vector2(4 * tileSize, 16 * tileSize), 16, 24, new Dictionary<string, string> { ["PlayerIndex"] = "0" }));

        return map;
    }
}
