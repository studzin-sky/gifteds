using System;
using System.Collections.Generic;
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

    public TileMap(string levelName, int width, int height, int tileSize, TileKind[]? tiles = null, List<EntitySpawn>? spawns = null)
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
}
