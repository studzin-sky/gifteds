using Gifteds.Core.World;
using Xunit;

namespace Gifteds.Tests;

public sealed class LdtkLoaderTests
{
    private static string FindValparaisoMapPath()
    {
        string[] candidates =
        {
            Path.Combine(AppContext.BaseDirectory, "Content", "Maps", "valparaiso_arena.ldtk"),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "Content", "Maps", "valparaiso_arena.ldtk"))
        };

        foreach (string path in candidates)
        {
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new FileNotFoundException("Could not locate Content/Maps/valparaiso_arena.ldtk for test.");
    }

    [Fact]
    public void LoadFromJson_ParsesValparaisoArenaTilesAndSpawns()
    {
        string json = File.ReadAllText(FindValparaisoMapPath());
        TileMap map = LdtkLoader.LoadFromJson(json);

        Assert.Equal("Valparaiso_Port_Arena", map.LevelName);
        Assert.Equal(40, map.Width);
        Assert.Equal(20, map.Height);
        Assert.Equal(16, map.TileSize);
        Assert.Equal(640, map.WorldWidth);
        Assert.Equal(320, map.WorldHeight);

        // Floor and side walls are Solid
        Assert.Equal(TileKind.Solid, map.GetTile(10, 18));
        Assert.Equal(TileKind.Solid, map.GetTile(0, 10));
        Assert.Equal(TileKind.Solid, map.GetTile(39, 10));

        // Verify at least one OneWayPlatform exists in the arena
        bool hasOneWay = false;
        for (int y = 0; y < map.Height && !hasOneWay; y++)
        {
            for (int x = 0; x < map.Width; x++)
            {
                if (map.GetTile(x, y) == TileKind.OneWayPlatform)
                {
                    hasOneWay = true;
                    break;
                }
            }
        }
        Assert.True(hasOneWay, "Expected OneWayPlatform catwalk tiles in Valparaiso arena.");

        // Verify required entity spawns
        Assert.True(map.Spawns.Count(s => s.Identifier == "PlayerSpawn") >= 2);
        Assert.Contains(map.Spawns, s => s.Identifier == "BossSpawn");
        Assert.True(map.Spawns.Count(s => s.Identifier == "OmnikSpawn") >= 2);
        Assert.True(map.Spawns.Count(s => s.Identifier == "GeneratorNode") >= 2);
    }

    [Fact]
    public void CreateFallbackArena_ProvidesPlayableBoundsAndSpawns()
    {
        TileMap fallback = TileMap.CreateFallbackArena();

        Assert.True(fallback.Width > 0);
        Assert.True(fallback.Height > 0);
        Assert.Contains(fallback.Spawns, s => s.Identifier == "PlayerSpawn");
        Assert.Contains(fallback.Spawns, s => s.Identifier == "BossSpawn");
    }
}
