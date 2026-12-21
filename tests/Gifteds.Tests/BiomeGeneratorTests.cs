using Gifteds.Core.World;
using Gifteds.Core.World.Generation;
using Microsoft.Xna.Framework;
using Xunit;

namespace Gifteds.Tests;

public sealed class BiomeGeneratorTests
{
    private static string FindContentFile(params string[] relativeSegments)
    {
        string rel = Path.Combine(relativeSegments);
        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, rel),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", rel))
        ];

        foreach (string path in candidates)
        {
            if (File.Exists(path))
            {
                return path;
            }
        }

        throw new FileNotFoundException($"Could not locate content file '{rel}' for test.");
    }

    private static RoomTemplate CreateTestRoom(
        string id,
        RoomType type,
        DoorDirection doors,
        bool allowFlipX = true,
        IReadOnlyList<EntitySpawn>? spawns = null)
    {
        const int w = 20;
        const int h = 12;
        const int ts = 16;

        var tiles = new TileKind[w * h];
        for (int x = 0; x < w; x++)
        {
            tiles[x] = TileKind.Solid;
            tiles[(h - 1) * w + x] = TileKind.Solid;
        }

        for (int y = 0; y < h; y++)
        {
            tiles[y * w] = TileKind.Solid;
            tiles[y * w + (w - 1)] = TileKind.Solid;
        }

        var sockets = new List<DoorSocket>();
        if (doors.HasFlag(DoorDirection.Left))
        {
            sockets.Add(new DoorSocket(DoorDirection.Left, 0, 8, 1, 3));
        }
        if (doors.HasFlag(DoorDirection.Right))
        {
            sockets.Add(new DoorSocket(DoorDirection.Right, w - 1, 8, 1, 3));
        }
        if (doors.HasFlag(DoorDirection.Top))
        {
            sockets.Add(new DoorSocket(DoorDirection.Top, 8, 0, 4, 1));
        }
        if (doors.HasFlag(DoorDirection.Bottom))
        {
            sockets.Add(new DoorSocket(DoorDirection.Bottom, 8, h - 1, 4, 1));
        }

        return new RoomTemplate(
            id,
            type,
            w,
            h,
            ts,
            tiles,
            sockets,
            spawns ?? [],
            weight: 1.0f,
            allowFlipX: allowFlipX);
    }

    private static List<RoomTemplate> CreateMinimalTestPool()
    {
        return
        [
            CreateTestRoom(
                "Start_Test",
                RoomType.Start,
                DoorDirection.Right,
                allowFlipX: false,
                spawns: [new EntitySpawn("PlayerSpawn", new Vector2(48, 144), 16, 24, new Dictionary<string, string> { ["PlayerIndex"] = "0" })]),
            CreateTestRoom(
                "Combat_LR",
                RoomType.Combat,
                DoorDirection.Left | DoorDirection.Right,
                spawns: [new EntitySpawn("OmnikSpawn", new Vector2(160, 144), 16, 24, new Dictionary<string, string> { ["Kind"] = "Strider" })]),
            CreateTestRoom(
                "Combat_All",
                RoomType.Combat,
                DoorDirection.Left | DoorDirection.Right | DoorDirection.Top | DoorDirection.Bottom,
                spawns: [new EntitySpawn("OmnikSpawn", new Vector2(144, 144), 16, 24, new Dictionary<string, string> { ["Kind"] = "Bastion" })]),
            CreateTestRoom(
                "Corridor_LR",
                RoomType.Corridor,
                DoorDirection.Left | DoorDirection.Right),
            CreateTestRoom(
                "Vertical_All",
                RoomType.Vertical,
                DoorDirection.Left | DoorDirection.Right | DoorDirection.Top | DoorDirection.Bottom),
            CreateTestRoom(
                "Treasure_L",
                RoomType.Treasure,
                DoorDirection.Left,
                allowFlipX: true,
                spawns: [new EntitySpawn("LootSpot", new Vector2(160, 144), 16, 16, new Dictionary<string, string>())]),
            CreateTestRoom(
                "Boss_L",
                RoomType.Boss,
                DoorDirection.Left,
                allowFlipX: true,
                spawns: [new EntitySpawn("BossSpawn", new Vector2(208, 128), 24, 32, new Dictionary<string, string> { ["BossId"] = "Vektor" })])
        ];
    }

    [Fact]
    public void Generate_IsDeterministicForSameSeed_AndVariesAcrossDifferentSeeds()
    {
        BiomeRuleset ruleset = BiomeRuleset.CreateValparaisoDefault();
        List<RoomTemplate> pool = CreateMinimalTestPool();
        var generator = new BiomeGenerator();

        GeneratedBiome runA = generator.Generate(ruleset, pool, seed: 424242);
        GeneratedBiome runB = generator.Generate(ruleset, pool, seed: 424242);

        Assert.Equal(runA.Seed, runB.Seed);
        Assert.Equal(runA.Map.Width, runB.Map.Width);
        Assert.Equal(runA.Map.Height, runB.Map.Height);
        Assert.Equal(runA.Rooms.Count, runB.Rooms.Count);
        Assert.Equal(runA.Map.Spawns.Count, runB.Map.Spawns.Count);

        for (int y = 0; y < runA.Map.Height; y++)
        {
            for (int x = 0; x < runA.Map.Width; x++)
            {
                Assert.Equal(runA.Map.GetTile(x, y), runB.Map.GetTile(x, y));
            }
        }

        for (int i = 0; i < runA.Rooms.Count; i++)
        {
            Assert.Equal(runA.Rooms[i], runB.Rooms[i]);
        }

        for (int i = 0; i < runA.Map.Spawns.Count; i++)
        {
            Assert.Equal(runA.Map.Spawns[i].Identifier, runB.Map.Spawns[i].Identifier);
            Assert.Equal(runA.Map.Spawns[i].Position, runB.Map.Spawns[i].Position);
        }

        // Verify different seeds produce varied layouts
        var signatures = new HashSet<string>();
        for (int seed = 100; seed < 110; seed++)
        {
            GeneratedBiome run = generator.Generate(ruleset, pool, seed);
            string sig = string.Join(
                ";",
                run.Rooms.Select(r => $"{r.GridX},{r.GridY}:{r.Type}:{r.TemplateId}:{r.IsFlippedX}"));
            signatures.Add(sig);
        }

        Assert.True(signatures.Count > 1, "Expected different seeds to produce varied biome layouts.");
    }

    [Fact]
    public void Generate_ProducesConnectedGraphFromStartToBossAndAllRooms()
    {
        BiomeRuleset ruleset = BiomeRuleset.CreateValparaisoDefault();
        List<RoomTemplate> pool = CreateMinimalTestPool();
        var generator = new BiomeGenerator();

        GeneratedBiome biome = generator.Generate(ruleset, pool, seed: 1337);

        var byCoord = biome.Rooms.ToDictionary(r => new GridCoord(r.GridX, r.GridY));
        PlacedRoom start = Assert.Single(biome.Rooms, r => r.Type == RoomType.Start);
        PlacedRoom boss = Assert.Single(biome.Rooms, r => r.Type == RoomType.Boss);

        var visited = new HashSet<GridCoord>();
        var queue = new Queue<PlacedRoom>();
        visited.Add(new GridCoord(start.GridX, start.GridY));
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            PlacedRoom current = queue.Dequeue();
            foreach (DoorDirection dir in DoorDirectionExtensions.Cardinals)
            {
                if (!current.ConnectedDoors.HasFlag(dir))
                {
                    continue;
                }

                GridCoord nextCoord = new GridCoord(current.GridX, current.GridY).Offset(dir);
                Assert.True(byCoord.TryGetValue(nextCoord, out PlacedRoom? neighbor));
                Assert.True(neighbor.ConnectedDoors.HasFlag(dir.Opposite()));

                if (visited.Add(nextCoord))
                {
                    queue.Enqueue(neighbor);
                }
            }
        }

        Assert.Contains(new GridCoord(boss.GridX, boss.GridY), visited);
        Assert.Equal(biome.Rooms.Count, visited.Count);
    }

    [Fact]
    public void Generate_SealsUnusedDoorsWithSolid_AndOpensConnectedDoorsToEmpty()
    {
        // Use a template with all 4 doors so some doors are guaranteed to be unused and sealed
        var pool = new List<RoomTemplate>
        {
            CreateTestRoom(
                "Start_All",
                RoomType.Start,
                DoorDirection.Left | DoorDirection.Right | DoorDirection.Top | DoorDirection.Bottom,
                allowFlipX: false,
                spawns: [new EntitySpawn("PlayerSpawn", new Vector2(48, 144), 16, 24, new Dictionary<string, string>())]),
            CreateTestRoom(
                "Combat_All",
                RoomType.Combat,
                DoorDirection.Left | DoorDirection.Right | DoorDirection.Top | DoorDirection.Bottom),
            CreateTestRoom(
                "Boss_All",
                RoomType.Boss,
                DoorDirection.Left | DoorDirection.Right | DoorDirection.Top | DoorDirection.Bottom,
                allowFlipX: false,
                spawns: [new EntitySpawn("BossSpawn", new Vector2(200, 128), 24, 32, new Dictionary<string, string>())])
        };

        var ruleset = new BiomeRuleset
        {
            BiomeId = "door_sealing_test",
            MainPathMinRooms = 3,
            MainPathMaxRooms = 3,
            BranchRules = [],
            LoopChance = 0f,
            VerticalChance = 0f
        };

        var generator = new BiomeGenerator();
        GeneratedBiome biome = generator.Generate(ruleset, pool, seed: 77);
        TileMap map = biome.Map;

        int openDoorChecks = 0;
        int sealedDoorChecks = 0;

        foreach (PlacedRoom room in biome.Rooms)
        {
            CheckDoorEdge(map, room, DoorDirection.Left, 0, 8, 1, 3, ref openDoorChecks, ref sealedDoorChecks);
            CheckDoorEdge(map, room, DoorDirection.Right, room.WidthTiles - 1, 8, 1, 3, ref openDoorChecks, ref sealedDoorChecks);
            CheckDoorEdge(map, room, DoorDirection.Top, 8, 0, 4, 1, ref openDoorChecks, ref sealedDoorChecks);
            CheckDoorEdge(map, room, DoorDirection.Bottom, 8, room.HeightTiles - 1, 4, 1, ref openDoorChecks, ref sealedDoorChecks);
        }

        Assert.True(openDoorChecks > 0, "Expected at least one connected open doorway.");
        Assert.True(sealedDoorChecks > 0, "Expected at least one unused sealed doorway.");
    }

    private static void CheckDoorEdge(
        TileMap map,
        PlacedRoom room,
        DoorDirection dir,
        int localX,
        int localY,
        int width,
        int height,
        ref int openCount,
        ref int sealedCount)
    {
        bool connected = room.ConnectedDoors.HasFlag(dir);
        TileKind expected = connected ? TileKind.Empty : TileKind.Solid;

        for (int dy = 0; dy < height; dy++)
        {
            for (int dx = 0; dx < width; dx++)
            {
                TileKind actual = map.GetTile(room.WorldTileX + localX + dx, room.WorldTileY + localY + dy);
                Assert.Equal(expected, actual);
            }
        }

        if (connected) openCount++;
        else sealedCount++;
    }

    [Fact]
    public void RoomTemplate_FlipHorizontal_MirrorsTilesDoorsAndSpawnsAccurately()
    {
        const int w = 20;
        const int h = 12;
        const int ts = 16;

        var tiles = new TileKind[w * h];
        tiles[5 * w + 3] = TileKind.OneWayPlatform;
        tiles[10 * w + 2] = TileKind.Hazard;

        var doors = new List<DoorSocket>
        {
            new(DoorDirection.Left, 0, 8, 1, 3),
            new(DoorDirection.Top, 6, 0, 4, 1)
        };

        var spawns = new List<EntitySpawn>
        {
            new("PlayerSpawn", new Vector2(32f, 144f), 16, 24, new Dictionary<string, string> { ["PlayerIndex"] = "0" })
        };

        var original = new RoomTemplate("Asym_Room", RoomType.Combat, w, h, ts, tiles, doors, spawns);
        RoomTemplate flipped = original.FlipHorizontal();

        Assert.True(flipped.IsFlippedX);

        // Tiles mirrored horizontally: x -> (w - 1 - x)
        Assert.Equal(TileKind.OneWayPlatform, flipped.GetTile(w - 1 - 3, 5));
        Assert.Equal(TileKind.Empty, flipped.GetTile(3, 5));
        Assert.Equal(TileKind.Hazard, flipped.GetTile(w - 1 - 2, 10));

        // Doors flipped: Left -> Right at x=19, Top stays Top at x = 20 - 6 - 4 = 10
        Assert.Equal(DoorDirection.Right | DoorDirection.Top, flipped.DoorMask);
        DoorSocket rightDoor = Assert.Single(flipped.Doors, d => d.Direction == DoorDirection.Right);
        Assert.Equal(w - 1, rightDoor.TileX);
        Assert.Equal(8, rightDoor.TileY);

        DoorSocket topDoor = Assert.Single(flipped.Doors, d => d.Direction == DoorDirection.Top);
        Assert.Equal(10, topDoor.TileX);
        Assert.Equal(0, topDoor.TileY);

        // Entity spawn X mirrored: worldWidth (320) - 32 - 16 = 272
        EntitySpawn flippedSpawn = Assert.Single(flipped.Spawns);
        Assert.Equal(272f, flippedSpawn.Position.X);
        Assert.Equal(144f, flippedSpawn.Position.Y);

        // Double flip restores original coordinates
        RoomTemplate restored = flipped.FlipHorizontal();
        Assert.False(restored.IsFlippedX);
        Assert.Equal(TileKind.OneWayPlatform, restored.GetTile(3, 5));
        Assert.Equal(32f, restored.Spawns[0].Position.X);
        Assert.Equal(original.DoorMask, restored.DoorMask);
    }

    [Fact]
    public void BiomeRuleset_SourceGeneratedJsonAndCustomIBiomeRule_WorkAsExpected()
    {
        const string json = """
        {
          "biomeId": "svalbard_bunker",
          "displayName": "Svalbard Bunker",
          "ldtkMapPath": "Content/Maps/valparaiso_biome.ldtk",
          "roomWidthTiles": 20,
          "roomHeightTiles": 12,
          "mainPathMinRooms": 4,
          "mainPathMaxRooms": 6,
          "branchRules": [
            {
              "roomType": "Treasure",
              "minCount": 1,
              "maxCount": 1,
              "minDepth": 1,
              "maxDepth": 4,
              "required": true
            }
          ],
          "allowFlipX": true,
          "maxConsecutiveSameType": 2,
          "verticalChance": 0.25,
          "loopChance": 0.15,
          "minEnemiesPerCombatRoom": 1,
          "maxEnemiesPerCombatRoom": 2,
          "difficultyScalePerDepth": 0.2
        }
        """;

        BiomeRuleset parsed = BiomeRuleset.LoadFromJson(json);
        Assert.Equal("svalbard_bunker", parsed.BiomeId);
        Assert.Equal("Svalbard Bunker", parsed.DisplayName);
        Assert.Equal(4, parsed.MainPathMinRooms);
        Assert.Equal(6, parsed.MainPathMaxRooms);
        Assert.Single(parsed.BranchRules);
        Assert.Equal(RoomType.Treasure, parsed.BranchRules[0].RoomType);

        // Round-trip serialization via Source Generator
        string serialized = parsed.ToJson();
        BiomeRuleset reparsed = BiomeRuleset.LoadFromJson(serialized);
        Assert.Equal(parsed.BiomeId, reparsed.BiomeId);
        Assert.Equal(parsed.BranchRules.Count, reparsed.BranchRules.Count);

        // Custom IBiomeRule registration & enforcement
        var pool = CreateMinimalTestPool();
        var generator = new BiomeGenerator();
        var minTotalRoomsRule = new MinTotalRoomsRule(minRooms: 6);
        generator.RegisterRule(minTotalRoomsRule);

        GeneratedBiome generated = generator.Generate(parsed, pool, seed: 2026);
        Assert.True(minTotalRoomsRule.WasEvaluated);
        Assert.True(generated.Rooms.Count >= 6);

        // Impossible custom rule causes generator to reject all candidates
        var impossibleGen = new BiomeGenerator();
        var alwaysReject = new AlwaysRejectRule();
        impossibleGen.RegisterRule(alwaysReject);
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => impossibleGen.Generate(parsed, pool, seed: 2026, maxAttempts: generated.Attempts));
        Assert.True(alwaysReject.WasEvaluated);
        Assert.Contains("AlwaysReject", ex.Message);
    }

    [Fact]
    public void ValparaisoBiome_EndToEndStressTest_20SeedsSucceedWithValidSpawnsAndConnectivity()
    {
        string rulesetPath = FindContentFile("Content", "Biomes", "valparaiso.ruleset.json");
        string ldtkPath = FindContentFile("Content", "Maps", "valparaiso_biome.ldtk");

        BiomeRuleset ruleset = BiomeRuleset.LoadFromFile(rulesetPath);
        IReadOnlyList<RoomTemplate> roomPool = LdtkLoader.LoadRoomPoolFromFile(ldtkPath);

        Assert.True(roomPool.Count >= 8, $"Expected at least 8 modular Valparaiso rooms, got {roomPool.Count}.");

        var generator = new BiomeGenerator();
        for (int i = 0; i < 20; i++)
        {
            int seed = 10_000 + i * 7919;
            GeneratedBiome biome = generator.Generate(ruleset, roomPool, seed);

            Assert.Equal(seed, biome.Seed);
            Assert.Equal(ruleset.BiomeId, biome.BiomeId);
            Assert.Equal(biome.Rooms.Count, biome.Map.Rooms.Count);
            Assert.True(biome.Rooms.Count >= ruleset.MainPathMinRooms);

            // Must have valid PlayerSpawn and BossSpawn inside world bounds
            EntitySpawn playerSpawn = Assert.Single(biome.Map.Spawns, s => s.Identifier == "PlayerSpawn" && (!s.Fields.TryGetValue("PlayerIndex", out string? idx) || idx == "0"));
            Assert.InRange(playerSpawn.Position.X, 0, biome.Map.WorldWidth);
            Assert.InRange(playerSpawn.Position.Y, 0, biome.Map.WorldHeight);

            EntitySpawn bossSpawn = Assert.Single(biome.Map.Spawns, s => s.Identifier == "BossSpawn");
            Assert.InRange(bossSpawn.Position.X, 0, biome.Map.WorldWidth);
            Assert.InRange(bossSpawn.Position.Y, 0, biome.Map.WorldHeight);

            // Verify Start, Boss, and at least one Treasure branch
            Assert.Contains(biome.Rooms, r => r.Type == RoomType.Start);
            Assert.Contains(biome.Rooms, r => r.Type == RoomType.Boss);
            Assert.Contains(biome.Rooms, r => r.Type == RoomType.Treasure);

            // Verify PlayerSpawn is inside the Start room and BossSpawn is inside the Boss room
            PlacedRoom startRoom = biome.Rooms.First(r => r.Type == RoomType.Start);
            PlacedRoom bossRoom = biome.Rooms.First(r => r.Type == RoomType.Boss);
            Assert.True(startRoom.ContainsWorldPoint(playerSpawn.Position, biome.Map.TileSize));
            Assert.True(bossRoom.ContainsWorldPoint(bossSpawn.Position, biome.Map.TileSize));
        }
    }

    private sealed class MinTotalRoomsRule(int minRooms) : IBiomeRule
    {
        public string Name => "MinTotalRooms";
        public bool WasEvaluated { get; private set; }

        public bool Validate(BiomeGraph graph, BiomeRuleset ruleset, out string reason)
        {
            WasEvaluated = true;
            if (graph.Nodes.Count < minRooms)
            {
                reason = $"Expected at least {minRooms} rooms, got {graph.Nodes.Count}.";
                return false;
            }

            reason = string.Empty;
            return true;
        }
    }

    private sealed class AlwaysRejectRule : IBiomeRule
    {
        public string Name => "AlwaysReject";
        public bool WasEvaluated { get; private set; }

        public bool Validate(BiomeGraph graph, BiomeRuleset ruleset, out string reason)
        {
            WasEvaluated = true;
            reason = "Rejected by test rule.";
            return false;
        }
    }
}
