using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Microsoft.Xna.Framework;

namespace Gifteds.Core.World.Generation;

[JsonConverter(typeof(JsonStringEnumConverter<RoomType>))]
public enum RoomType
{
    Start,
    Combat,
    Corridor,
    Vertical,
    Treasure,
    Shrine,
    Boss,
    Exit
}

[Flags]
public enum DoorDirection
{
    None = 0,
    Left = 1 << 0,
    Right = 1 << 1,
    Top = 1 << 2,
    Bottom = 1 << 3
}

public static class DoorDirectionExtensions
{
    public static readonly DoorDirection[] Cardinals =
    [
        DoorDirection.Left,
        DoorDirection.Right,
        DoorDirection.Top,
        DoorDirection.Bottom
    ];

    public static DoorDirection Opposite(this DoorDirection direction) => direction switch
    {
        DoorDirection.Left => DoorDirection.Right,
        DoorDirection.Right => DoorDirection.Left,
        DoorDirection.Top => DoorDirection.Bottom,
        DoorDirection.Bottom => DoorDirection.Top,
        _ => DoorDirection.None
    };

    public static DoorDirection FlipHorizontal(this DoorDirection mask)
    {
        DoorDirection result = DoorDirection.None;
        if (mask.HasFlag(DoorDirection.Left)) result |= DoorDirection.Right;
        if (mask.HasFlag(DoorDirection.Right)) result |= DoorDirection.Left;
        if (mask.HasFlag(DoorDirection.Top)) result |= DoorDirection.Top;
        if (mask.HasFlag(DoorDirection.Bottom)) result |= DoorDirection.Bottom;
        return result;
    }

    public static (int Dx, int Dy) ToGridOffset(this DoorDirection direction) => direction switch
    {
        DoorDirection.Left => (-1, 0),
        DoorDirection.Right => (1, 0),
        DoorDirection.Top => (0, -1),
        DoorDirection.Bottom => (0, 1),
        _ => (0, 0)
    };

    public static bool TryParseSide(string? value, out DoorDirection direction)
    {
        direction = DoorDirection.None;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        switch (value.Trim().ToLowerInvariant())
        {
            case "left":
            case "west":
                direction = DoorDirection.Left;
                return true;
            case "right":
            case "east":
                direction = DoorDirection.Right;
                return true;
            case "top":
            case "up":
            case "north":
                direction = DoorDirection.Top;
                return true;
            case "bottom":
            case "down":
            case "south":
                direction = DoorDirection.Bottom;
                return true;
            default:
                return false;
        }
    }
}

public readonly record struct GridCoord(int X, int Y)
{
    public GridCoord Offset(DoorDirection direction)
    {
        var (dx, dy) = direction.ToGridOffset();
        return new GridCoord(X + dx, Y + dy);
    }
}

public sealed record DoorSocket(
    DoorDirection Direction,
    int TileX,
    int TileY,
    int WidthTiles,
    int HeightTiles);

/// <summary>
/// A reusable modular room template loaded from an LDtk multi-level project.
/// Supports lossless horizontal mirroring (tiles, doorways, and entity spawns).
/// </summary>
public sealed class RoomTemplate
{
    private readonly TileKind[] _tiles;

    public string Id { get; }
    public RoomType Type { get; }
    public int Width { get; }
    public int Height { get; }
    public int TileSize { get; }
    public DoorDirection DoorMask { get; }
    public IReadOnlyList<DoorSocket> Doors { get; }
    public IReadOnlyList<EntitySpawn> Spawns { get; }
    public float Weight { get; }
    public bool AllowFlipX { get; }
    public int MinDepth { get; }
    public int MaxDepth { get; }
    public IReadOnlyList<string> Tags { get; }
    public bool IsFlippedX { get; }

    public RoomTemplate(
        string id,
        RoomType type,
        int width,
        int height,
        int tileSize,
        TileKind[] tiles,
        IReadOnlyList<DoorSocket> doors,
        IReadOnlyList<EntitySpawn> spawns,
        float weight = 1.0f,
        bool allowFlipX = true,
        int minDepth = 0,
        int maxDepth = 99,
        IReadOnlyList<string>? tags = null,
        bool isFlippedX = false)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
        if (tileSize <= 0) throw new ArgumentOutOfRangeException(nameof(tileSize));
        if (tiles.Length != width * height)
        {
            throw new ArgumentException($"Expected {width * height} tiles, got {tiles.Length}.", nameof(tiles));
        }

        Id = string.IsNullOrWhiteSpace(id) ? "UnnamedRoom" : id;
        Type = type;
        Width = width;
        Height = height;
        TileSize = tileSize;
        _tiles = tiles;
        Doors = doors ?? [];
        Spawns = spawns ?? [];
        Weight = weight > 0f ? weight : 1.0f;
        AllowFlipX = allowFlipX;
        MinDepth = Math.Max(0, minDepth);
        MaxDepth = maxDepth;
        Tags = tags ?? [];
        IsFlippedX = isFlippedX;

        DoorDirection mask = DoorDirection.None;
        foreach (DoorSocket door in Doors)
        {
            mask |= door.Direction;
        }
        DoorMask = mask;
    }

    public TileKind GetTile(int tx, int ty)
    {
        if (tx < 0 || tx >= Width || ty < 0 || ty >= Height)
        {
            return TileKind.Empty;
        }

        return _tiles[ty * Width + tx];
    }

    /// <summary>
    /// Returns a horizontally mirrored copy of this room template:
    /// tiles are mirrored left-to-right, Left/Right door sockets swap sides and X coordinates,
    /// and entity spawn X positions are mirrored around the room width.
    /// </summary>
    public RoomTemplate FlipHorizontal()
    {
        var flippedTiles = new TileKind[Width * Height];
        for (int y = 0; y < Height; y++)
        {
            int rowStart = y * Width;
            for (int x = 0; x < Width; x++)
            {
                flippedTiles[rowStart + (Width - 1 - x)] = _tiles[rowStart + x];
            }
        }

        var flippedDoors = new List<DoorSocket>(Doors.Count);
        foreach (DoorSocket door in Doors)
        {
            int flippedTileX = Math.Clamp(Width - door.TileX - door.WidthTiles, 0, Width - 1);
            flippedDoors.Add(new DoorSocket(
                door.Direction.FlipHorizontal(),
                flippedTileX,
                door.TileY,
                door.WidthTiles,
                door.HeightTiles));
        }

        int worldWidth = Width * TileSize;
        var flippedSpawns = new List<EntitySpawn>(Spawns.Count);
        foreach (EntitySpawn spawn in Spawns)
        {
            float flippedX = worldWidth - spawn.Position.X - spawn.Width;
            var clonedFields = new Dictionary<string, string>(spawn.Fields, StringComparer.OrdinalIgnoreCase);
            flippedSpawns.Add(new EntitySpawn(
                spawn.Identifier,
                new Vector2(flippedX, spawn.Position.Y),
                spawn.Width,
                spawn.Height,
                clonedFields));
        }

        return new RoomTemplate(
            Id,
            Type,
            Width,
            Height,
            TileSize,
            flippedTiles,
            flippedDoors,
            flippedSpawns,
            Weight,
            AllowFlipX,
            MinDepth,
            MaxDepth,
            Tags,
            isFlippedX: !IsFlippedX);
    }
}

public sealed record PlacedRoom(
    int GridX,
    int GridY,
    int WorldTileX,
    int WorldTileY,
    int WidthTiles,
    int HeightTiles,
    RoomType Type,
    string TemplateId,
    int Depth,
    bool IsMainPath,
    bool IsFlippedX,
    DoorDirection ConnectedDoors)
{
    public Rectangle GetWorldBounds(int tileSize) => new(
        WorldTileX * tileSize,
        WorldTileY * tileSize,
        WidthTiles * tileSize,
        HeightTiles * tileSize);

    public bool ContainsWorldPoint(Vector2 position, int tileSize)
    {
        int x0 = WorldTileX * tileSize;
        int y0 = WorldTileY * tileSize;
        int x1 = x0 + WidthTiles * tileSize;
        int y1 = y0 + HeightTiles * tileSize;
        return position.X >= x0 && position.X < x1 && position.Y >= y0 && position.Y < y1;
    }
}

public sealed class BiomeGraphNode
{
    public GridCoord Coord { get; }
    public RoomType Type { get; set; }
    public int Depth { get; set; }
    public bool IsMainPath { get; set; }
    public int MainPathIndex { get; set; } = -1;
    public DoorDirection RequiredDoors { get; set; } = DoorDirection.None;

    public BiomeGraphNode(GridCoord coord, RoomType type, int depth, bool isMainPath, int mainPathIndex = -1)
    {
        Coord = coord;
        Type = type;
        Depth = depth;
        IsMainPath = isMainPath;
        MainPathIndex = mainPathIndex;
    }
}

public sealed class BiomeGraph
{
    private readonly Dictionary<GridCoord, BiomeGraphNode> _nodes = [];
    private readonly List<BiomeGraphNode> _mainPath = [];

    public IReadOnlyDictionary<GridCoord, BiomeGraphNode> Nodes => _nodes;
    public IReadOnlyList<BiomeGraphNode> MainPath => _mainPath;
    public BiomeGraphNode? StartNode { get; private set; }
    public BiomeGraphNode? BossNode { get; private set; }

    public BiomeGraphNode AddNode(GridCoord coord, RoomType type, int depth, bool isMainPath)
    {
        int mainIndex = isMainPath ? _mainPath.Count : -1;
        var node = new BiomeGraphNode(coord, type, depth, isMainPath, mainIndex);
        _nodes[coord] = node;

        if (isMainPath)
        {
            _mainPath.Add(node);
        }

        if (type == RoomType.Start)
        {
            StartNode = node;
        }
        else if (type == RoomType.Boss)
        {
            BossNode = node;
        }

        return node;
    }

    public bool Contains(GridCoord coord) => _nodes.ContainsKey(coord);

    public bool TryGetNode(GridCoord coord, out BiomeGraphNode node) => _nodes.TryGetValue(coord, out node!);

    public bool Connect(GridCoord from, DoorDirection direction)
    {
        GridCoord to = from.Offset(direction);
        if (!_nodes.TryGetValue(from, out BiomeGraphNode? a) ||
            !_nodes.TryGetValue(to, out BiomeGraphNode? b))
        {
            return false;
        }

        a.RequiredDoors |= direction;
        b.RequiredDoors |= direction.Opposite();
        return true;
    }

    public IEnumerable<BiomeGraphNode> GetConnectedNeighbors(BiomeGraphNode node)
    {
        foreach (DoorDirection dir in DoorDirectionExtensions.Cardinals)
        {
            if (node.RequiredDoors.HasFlag(dir) &&
                _nodes.TryGetValue(node.Coord.Offset(dir), out BiomeGraphNode? neighbor))
            {
                yield return neighbor;
            }
        }
    }
}

public sealed record GeneratedBiome(
    TileMap Map,
    IReadOnlyList<PlacedRoom> Rooms,
    BiomeGraph Graph,
    int Seed,
    string BiomeId,
    int Attempts);
