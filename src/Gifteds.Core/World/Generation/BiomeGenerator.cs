using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Xna.Framework;

namespace Gifteds.Core.World.Generation;

/// <summary>
/// Dead Cells–style deterministic, seed-based procedural biome generator with an extensible rule pipeline.
/// 100% NativeAOT-compatible (zero runtime reflection).
/// </summary>
public sealed class BiomeGenerator
{
    public const int DefaultMaxAttempts = 64;

    private readonly List<IBiomeRule> _rules =
    [
        new RequiredRoomsRule(),
        new ConnectivityRule(),
        new MaxConsecutiveTypeRule(),
        new BranchDepthRule()
    ];

    public IReadOnlyList<IBiomeRule> Rules => _rules;

    public void RegisterRule(IBiomeRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        _rules.Add(rule);
    }

    public GeneratedBiome Generate(
        BiomeRuleset ruleset,
        IReadOnlyList<RoomTemplate> roomPool,
        int seed,
        int maxAttempts = DefaultMaxAttempts)
    {
        ArgumentNullException.ThrowIfNull(ruleset);
        ArgumentNullException.ThrowIfNull(roomPool);

        if (roomPool.Count == 0)
        {
            throw new ArgumentException("Room pool cannot be empty.", nameof(roomPool));
        }

        if (maxAttempts <= 0)
        {
            maxAttempts = DefaultMaxAttempts;
        }

        ruleset.Normalize();
        List<RoomTemplate> expandedPool = ExpandPool(roomPool, ruleset.AllowFlipX);
        string lastFailure = "No valid biome graph could be generated.";

        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            var rng = new Random(HashSeed(seed, attempt));

            if (!TryBuildMacroGraph(ruleset, expandedPool, rng, out BiomeGraph graph, out string buildFailure))
            {
                lastFailure = buildFailure;
                continue;
            }

            if (!ValidateRules(graph, ruleset, out string ruleFailure))
            {
                lastFailure = ruleFailure;
                continue;
            }

            if (!TryAssignTemplates(graph, expandedPool, rng, out Dictionary<GridCoord, RoomTemplate> assigned, out string matchFailure))
            {
                lastFailure = matchFailure;
                continue;
            }

            return BakeBiome(ruleset, graph, assigned, seed, attempt, rng);
        }

        throw new InvalidOperationException(
            $"Failed to generate biome '{ruleset.BiomeId}' (seed {seed}) after {maxAttempts} attempts. Last reason: {lastFailure}");
    }

    private static List<RoomTemplate> ExpandPool(IReadOnlyList<RoomTemplate> roomPool, bool rulesetAllowFlipX)
    {
        var expanded = new List<RoomTemplate>(roomPool.Count * 2);
        foreach (RoomTemplate template in roomPool)
        {
            expanded.Add(template);
            if (rulesetAllowFlipX && template.AllowFlipX)
            {
                expanded.Add(template.FlipHorizontal());
            }
        }
        return expanded;
    }

    private static bool TryBuildMacroGraph(
        BiomeRuleset ruleset,
        List<RoomTemplate> expandedPool,
        Random rng,
        out BiomeGraph graph,
        out string failureReason)
    {
        graph = new BiomeGraph();
        failureReason = string.Empty;

        DoorDirection startSupportedDirs = GetSupportedDoorMask(expandedPool, RoomType.Start);
        DoorDirection bossSupportedDirs = GetSupportedDoorMask(expandedPool, RoomType.Boss);
        if (startSupportedDirs == DoorDirection.None)
        {
            failureReason = "Room pool has no Start template with doors.";
            return false;
        }

        if (bossSupportedDirs == DoorDirection.None)
        {
            failureReason = "Room pool has no Boss template with doors.";
            return false;
        }

        bool poolSupportsVertical = HasAnyVerticalConnector(expandedPool);
        int mainLength = rng.Next(ruleset.MainPathMinRooms, ruleset.MainPathMaxRooms + 1);

        GridCoord current = new(0, 0);
        graph.AddNode(current, RoomType.Start, depth: 0, isMainPath: true);

        // 1. Walk main path from Start to Boss
        for (int step = 1; step < mainLength; step++)
        {
            bool isFirstStep = step == 1;
            bool isBossStep = step == mainLength - 1;

            List<DoorDirection> candidates = GetCandidateStepDirections(
                graph,
                current,
                isFirstStep,
                isBossStep,
                startSupportedDirs,
                bossSupportedDirs,
                poolSupportsVertical,
                ruleset.VerticalChance,
                rng);

            if (candidates.Count == 0)
            {
                failureReason = $"Main path dead-ended at step {step}/{mainLength}.";
                return false;
            }

            DoorDirection chosenDir = candidates[0];
            GridCoord next = current.Offset(chosenDir);
            RoomType nextType = isBossStep ? RoomType.Boss : RoomType.Combat;

            graph.AddNode(next, nextType, depth: step, isMainPath: true);
            graph.Connect(current, chosenDir);
            current = next;
        }

        // 2. Assign varied interior main-path room types (Combat / Corridor / Vertical)
        AssignInteriorMainPathTypes(graph, ruleset, expandedPool, rng);

        // 3. Place side branches per BranchRules
        foreach (BranchRule rule in ruleset.BranchRules)
        {
            int minCount = Math.Max(0, rule.MinCount);
            int maxCount = Math.Max(minCount, rule.MaxCount);
            int targetCount = rng.Next(minCount, maxCount + 1);
            int placed = 0;

            var anchors = new List<BiomeGraphNode>(graph.MainPath.Count);
            foreach (BiomeGraphNode node in graph.MainPath)
            {
                if (node.Type is RoomType.Boss or RoomType.Exit)
                {
                    continue;
                }

                int branchDepth = node.Depth + 1;
                if (branchDepth >= rule.MinDepth && branchDepth <= rule.MaxDepth)
                {
                    anchors.Add(node);
                }
            }

            Shuffle(anchors, rng);

            foreach (BiomeGraphNode anchor in anchors)
            {
                if (placed >= targetCount)
                {
                    break;
                }

                var dirs = new List<DoorDirection>(DoorDirectionExtensions.Cardinals);
                Shuffle(dirs, rng);

                foreach (DoorDirection dir in dirs)
                {
                    GridCoord branchCoord = anchor.Coord.Offset(dir);
                    if (graph.Contains(branchCoord))
                    {
                        continue;
                    }

                    int branchDepth = anchor.Depth + 1;
                    DoorDirection branchReq = dir.Opposite();
                    if (!HasMatchingTemplate(expandedPool, rule.RoomType, branchReq, branchDepth))
                    {
                        continue;
                    }

                    DoorDirection updatedAnchorReq = anchor.RequiredDoors | dir;
                    if (!TryEnsureAnchorSupports(anchor, updatedAnchorReq, expandedPool))
                    {
                        continue;
                    }

                    graph.AddNode(branchCoord, rule.RoomType, depth: branchDepth, isMainPath: false);
                    graph.Connect(anchor.Coord, dir);
                    placed++;
                    break;
                }
            }

            if (rule.Required && placed < minCount)
            {
                failureReason = $"Could only place {placed}/{minCount} required {rule.RoomType} branch rooms.";
                return false;
            }
        }

        // 4. Optional loops between adjacent interior rooms
        if (ruleset.LoopChance > 0f)
        {
            foreach (BiomeGraphNode node in graph.MainPath)
            {
                if (node.Type is RoomType.Start or RoomType.Boss or RoomType.Exit)
                {
                    continue;
                }

                foreach (DoorDirection dir in DoorDirectionExtensions.Cardinals)
                {
                    if (node.RequiredDoors.HasFlag(dir))
                    {
                        continue;
                    }

                    GridCoord otherCoord = node.Coord.Offset(dir);
                    if (!graph.TryGetNode(otherCoord, out BiomeGraphNode other))
                    {
                        continue;
                    }

                    if (!other.IsMainPath || other.Type is RoomType.Start or RoomType.Boss or RoomType.Exit)
                    {
                        continue;
                    }

                    if (rng.NextDouble() > ruleset.LoopChance)
                    {
                        continue;
                    }

                    DoorDirection nodeReq = node.RequiredDoors | dir;
                    DoorDirection otherReq = other.RequiredDoors | dir.Opposite();
                    if (HasMatchingTemplate(expandedPool, node.Type, nodeReq, node.Depth) &&
                        HasMatchingTemplate(expandedPool, other.Type, otherReq, other.Depth))
                    {
                        graph.Connect(node.Coord, dir);
                    }
                }
            }
        }

        return true;
    }

    private static List<DoorDirection> GetCandidateStepDirections(
        BiomeGraph graph,
        GridCoord current,
        bool isFirstStep,
        bool isBossStep,
        DoorDirection startSupportedDirs,
        DoorDirection bossSupportedDirs,
        bool poolSupportsVertical,
        float verticalChance,
        Random rng)
    {
        var valid = new List<DoorDirection>(4);
        foreach (DoorDirection dir in DoorDirectionExtensions.Cardinals)
        {
            if (isFirstStep && !startSupportedDirs.HasFlag(dir))
            {
                continue;
            }

            if (isBossStep && !bossSupportedDirs.HasFlag(dir.Opposite()))
            {
                continue;
            }

            if ((dir is DoorDirection.Top or DoorDirection.Bottom) && !poolSupportsVertical)
            {
                continue;
            }

            if (graph.Contains(current.Offset(dir)))
            {
                continue;
            }

            valid.Add(dir);
        }

        if (valid.Count <= 1)
        {
            return valid;
        }

        // Order directions to give Dead Cells–style forward momentum with occasional verticality
        var ordered = new List<DoorDirection>(valid.Count);
        bool wantVertical = !isFirstStep && !isBossStep && poolSupportsVertical && rng.NextDouble() < verticalChance;

        if (wantVertical)
        {
            var verticals = new List<DoorDirection>(2);
            if (valid.Contains(DoorDirection.Top)) verticals.Add(DoorDirection.Top);
            if (valid.Contains(DoorDirection.Bottom)) verticals.Add(DoorDirection.Bottom);
            Shuffle(verticals, rng);
            ordered.AddRange(verticals);
        }

        if (valid.Contains(DoorDirection.Right) && !ordered.Contains(DoorDirection.Right))
        {
            ordered.Add(DoorDirection.Right);
        }

        if (!wantVertical)
        {
            var verticals = new List<DoorDirection>(2);
            if (valid.Contains(DoorDirection.Top)) verticals.Add(DoorDirection.Top);
            if (valid.Contains(DoorDirection.Bottom)) verticals.Add(DoorDirection.Bottom);
            Shuffle(verticals, rng);
            foreach (DoorDirection v in verticals)
            {
                if (!ordered.Contains(v)) ordered.Add(v);
            }
        }

        if (valid.Contains(DoorDirection.Left) && !ordered.Contains(DoorDirection.Left))
        {
            ordered.Add(DoorDirection.Left);
        }

        return ordered;
    }

    private static void AssignInteriorMainPathTypes(
        BiomeGraph graph,
        BiomeRuleset ruleset,
        List<RoomTemplate> expandedPool,
        Random rng)
    {
        RoomType? lastType = null;
        int runLength = 0;
        int limit = ruleset.MaxConsecutiveSameType;

        for (int i = 1; i < graph.MainPath.Count - 1; i++)
        {
            BiomeGraphNode node = graph.MainPath[i];
            bool hasVerticalDoor = node.RequiredDoors.HasFlag(DoorDirection.Top) || node.RequiredDoors.HasFlag(DoorDirection.Bottom);

            var options = new List<RoomType>(3);
            if (hasVerticalDoor && HasMatchingTemplate(expandedPool, RoomType.Vertical, node.RequiredDoors, node.Depth))
            {
                options.Add(RoomType.Vertical);
            }

            if (HasMatchingTemplate(expandedPool, RoomType.Combat, node.RequiredDoors, node.Depth))
            {
                options.Add(RoomType.Combat);
            }

            if (HasMatchingTemplate(expandedPool, RoomType.Corridor, node.RequiredDoors, node.Depth))
            {
                options.Add(RoomType.Corridor);
            }

            if (!hasVerticalDoor &&
                HasMatchingTemplate(expandedPool, RoomType.Vertical, node.RequiredDoors, node.Depth) &&
                !options.Contains(RoomType.Vertical))
            {
                options.Add(RoomType.Vertical);
            }

            if (options.Count == 0)
            {
                continue;
            }

            // Respect MaxConsecutiveSameType when alternatives exist
            List<RoomType> filtered = options;
            if (limit > 0 && lastType.HasValue && runLength >= limit)
            {
                var nonRepeating = options.FindAll(t => t != lastType.Value);
                if (nonRepeating.Count > 0)
                {
                    filtered = nonRepeating;
                }
            }

            RoomType chosen;
            if (hasVerticalDoor && filtered.Contains(RoomType.Vertical) && rng.NextDouble() < 0.65)
            {
                chosen = RoomType.Vertical;
            }
            else if (filtered.Contains(RoomType.Combat) && filtered.Contains(RoomType.Corridor))
            {
                chosen = rng.NextDouble() < 0.65 ? RoomType.Combat : RoomType.Corridor;
            }
            else
            {
                chosen = filtered[rng.Next(filtered.Count)];
            }

            node.Type = chosen;
            if (lastType == chosen)
            {
                runLength++;
            }
            else
            {
                lastType = chosen;
                runLength = 1;
            }
        }
    }

    private static bool TryEnsureAnchorSupports(
        BiomeGraphNode anchor,
        DoorDirection updatedRequiredDoors,
        List<RoomTemplate> expandedPool)
    {
        if (HasMatchingTemplate(expandedPool, anchor.Type, updatedRequiredDoors, anchor.Depth))
        {
            return true;
        }

        // Allow interior Corridor/Combat nodes to adapt to Combat/Vertical connectors if needed for a branch
        if (anchor.IsMainPath && anchor.Type is RoomType.Combat or RoomType.Corridor or RoomType.Vertical)
        {
            RoomType[] fallbacks = [RoomType.Combat, RoomType.Vertical];
            foreach (RoomType fallback in fallbacks)
            {
                if (HasMatchingTemplate(expandedPool, fallback, updatedRequiredDoors, anchor.Depth))
                {
                    anchor.Type = fallback;
                    return true;
                }
            }
        }

        return false;
    }

    private bool ValidateRules(BiomeGraph graph, BiomeRuleset ruleset, out string failureReason)
    {
        foreach (IBiomeRule rule in _rules)
        {
            if (!rule.Validate(graph, ruleset, out string reason))
            {
                failureReason = $"[{rule.Name}] {reason}";
                return false;
            }
        }

        failureReason = string.Empty;
        return true;
    }

    private static bool TryAssignTemplates(
        BiomeGraph graph,
        List<RoomTemplate> expandedPool,
        Random rng,
        out Dictionary<GridCoord, RoomTemplate> assigned,
        out string failureReason)
    {
        assigned = new Dictionary<GridCoord, RoomTemplate>(graph.Nodes.Count);
        failureReason = string.Empty;

        // Deterministic ordering: main path first, then branches sorted by Depth, X, Y
        var orderedNodes = new List<BiomeGraphNode>(graph.Nodes.Count);
        orderedNodes.AddRange(graph.MainPath);

        var branchNodes = new List<BiomeGraphNode>();
        foreach (BiomeGraphNode node in graph.Nodes.Values)
        {
            if (!node.IsMainPath)
            {
                branchNodes.Add(node);
            }
        }
        branchNodes.Sort((a, b) =>
        {
            int cmp = a.Depth.CompareTo(b.Depth);
            if (cmp != 0) return cmp;
            cmp = a.Coord.X.CompareTo(b.Coord.X);
            return cmp != 0 ? cmp : a.Coord.Y.CompareTo(b.Coord.Y);
        });
        orderedNodes.AddRange(branchNodes);

        string? lastTemplateId = null;
        foreach (BiomeGraphNode node in orderedNodes)
        {
            var matches = new List<RoomTemplate>();
            foreach (RoomTemplate candidate in expandedPool)
            {
                if (Matches(candidate, node.Type, node.RequiredDoors, node.Depth))
                {
                    matches.Add(candidate);
                }
            }

            if (matches.Count == 0)
            {
                failureReason = $"No template matched {node.Type} (doors={node.RequiredDoors}, depth={node.Depth}).";
                return false;
            }

            RoomTemplate picked = PickWeighted(matches, lastTemplateId, rng);
            assigned[node.Coord] = picked;
            lastTemplateId = picked.Id;
        }

        return true;
    }

    private static RoomTemplate PickWeighted(List<RoomTemplate> candidates, string? lastTemplateId, Random rng)
    {
        if (candidates.Count == 1)
        {
            return candidates[0];
        }

        double totalWeight = 0;
        var weights = new double[candidates.Count];
        for (int i = 0; i < candidates.Count; i++)
        {
            double w = candidates[i].Weight;
            if (lastTemplateId is not null && string.Equals(candidates[i].Id, lastTemplateId, StringComparison.Ordinal))
            {
                w *= 0.2;
            }
            weights[i] = w;
            totalWeight += w;
        }

        double roll = rng.NextDouble() * totalWeight;
        double acc = 0;
        for (int i = 0; i < candidates.Count; i++)
        {
            acc += weights[i];
            if (roll <= acc)
            {
                return candidates[i];
            }
        }

        return candidates[^1];
    }

    private static GeneratedBiome BakeBiome(
        BiomeRuleset ruleset,
        BiomeGraph graph,
        Dictionary<GridCoord, RoomTemplate> assigned,
        int seed,
        int attempts,
        Random rng)
    {
        int minX = int.MaxValue;
        int maxX = int.MinValue;
        int minY = int.MaxValue;
        int maxY = int.MinValue;

        foreach (GridCoord coord in graph.Nodes.Keys)
        {
            if (coord.X < minX) minX = coord.X;
            if (coord.X > maxX) maxX = coord.X;
            if (coord.Y < minY) minY = coord.Y;
            if (coord.Y > maxY) maxY = coord.Y;
        }

        int gridCols = maxX - minX + 1;
        int gridRows = maxY - minY + 1;
        int roomW = ruleset.RoomWidthTiles;
        int roomH = ruleset.RoomHeightTiles;
        int tileSize = 16;

        foreach (RoomTemplate tpl in assigned.Values)
        {
            tileSize = tpl.TileSize;
            break;
        }

        int mapWidth = gridCols * roomW;
        int mapHeight = gridRows * roomH;

        // Fill unallocated grid cells with Solid so players cannot fall into void outside rooms
        var tiles = new TileKind[mapWidth * mapHeight];
        Array.Fill(tiles, TileKind.Solid);

        var spawns = new List<EntitySpawn>();
        var placedRooms = new List<PlacedRoom>(graph.Nodes.Count);

        // Deterministic room baking order
        var orderedCoords = new List<GridCoord>(graph.Nodes.Keys);
        orderedCoords.Sort((a, b) =>
        {
            int cmp = a.Y.CompareTo(b.Y);
            return cmp != 0 ? cmp : a.X.CompareTo(b.X);
        });

        foreach (GridCoord coord in orderedCoords)
        {
            BiomeGraphNode node = graph.Nodes[coord];
            RoomTemplate template = assigned[coord];

            int gx = coord.X - minX;
            int gy = coord.Y - minY;
            int originTileX = gx * roomW;
            int originTileY = gy * roomH;

            int copyW = Math.Min(roomW, template.Width);
            int copyH = Math.Min(roomH, template.Height);

            for (int ty = 0; ty < copyH; ty++)
            {
                int dstRow = (originTileY + ty) * mapWidth;
                for (int tx = 0; tx < copyW; tx++)
                {
                    tiles[dstRow + originTileX + tx] = template.GetTile(tx, ty);
                }
            }

            // Open connected doorways and seal unused doorways
            foreach (DoorSocket socket in template.Doors)
            {
                bool isConnected = node.RequiredDoors.HasFlag(socket.Direction);
                TileKind doorTile = isConnected ? TileKind.Empty : TileKind.Solid;

                for (int dy = 0; dy < socket.HeightTiles; dy++)
                {
                    int py = originTileY + socket.TileY + dy;
                    if (py < 0 || py >= mapHeight) continue;
                    int dstRow = py * mapWidth;

                    for (int dx = 0; dx < socket.WidthTiles; dx++)
                    {
                        int px = originTileX + socket.TileX + dx;
                        if (px < 0 || px >= mapWidth) continue;
                        tiles[dstRow + px] = doorTile;
                    }
                }
            }

            // Shift entity spawns to world space (with optional enemy count cap per combat room)
            float originPxX = originTileX * tileSize;
            float originPxY = originTileY * tileSize;
            float difficultyScale = 1f + node.Depth * ruleset.DifficultyScalePerDepth;

            var enemySpawns = new List<EntitySpawn>();
            foreach (EntitySpawn spawn in template.Spawns)
            {
                var shiftedFields = new Dictionary<string, string>(spawn.Fields, StringComparer.OrdinalIgnoreCase)
                {
                    ["RoomDepth"] = node.Depth.ToString(CultureInfo.InvariantCulture),
                    ["DifficultyScale"] = difficultyScale.ToString("F2", CultureInfo.InvariantCulture)
                };

                var shifted = new EntitySpawn(
                    spawn.Identifier,
                    new Vector2(originPxX + spawn.Position.X, originPxY + spawn.Position.Y),
                    spawn.Width,
                    spawn.Height,
                    shiftedFields);

                if (string.Equals(spawn.Identifier, "OmnikSpawn", StringComparison.OrdinalIgnoreCase) &&
                    node.Type is RoomType.Combat or RoomType.Corridor or RoomType.Vertical)
                {
                    enemySpawns.Add(shifted);
                }
                else
                {
                    spawns.Add(shifted);
                }
            }

            if (enemySpawns.Count > 0)
            {
                if (enemySpawns.Count > ruleset.MaxEnemiesPerCombatRoom)
                {
                    Shuffle(enemySpawns, rng);
                    int take = Math.Clamp(
                        rng.Next(ruleset.MinEnemiesPerCombatRoom, ruleset.MaxEnemiesPerCombatRoom + 1),
                        0,
                        enemySpawns.Count);
                    for (int i = 0; i < take; i++)
                    {
                        spawns.Add(enemySpawns[i]);
                    }
                }
                else
                {
                    spawns.AddRange(enemySpawns);
                }
            }

            placedRooms.Add(new PlacedRoom(
                gx,
                gy,
                originTileX,
                originTileY,
                copyW,
                copyH,
                node.Type,
                template.Id,
                node.Depth,
                node.IsMainPath,
                template.IsFlippedX,
                node.RequiredDoors));
        }

        string levelName = $"{ruleset.BiomeId}_seed_{seed}";
        var map = new TileMap(
            levelName,
            mapWidth,
            mapHeight,
            tileSize,
            tiles,
            spawns,
            placedRooms,
            seed,
            ruleset.BiomeId);

        return new GeneratedBiome(map, placedRooms, graph, seed, ruleset.BiomeId, attempts);
    }

    private static bool Matches(RoomTemplate candidate, RoomType type, DoorDirection requiredDoors, int depth)
    {
        if (candidate.Type != type)
        {
            return false;
        }

        if ((candidate.DoorMask & requiredDoors) != requiredDoors)
        {
            return false;
        }

        if (depth < candidate.MinDepth)
        {
            return false;
        }

        if (candidate.MaxDepth >= 0 && depth > candidate.MaxDepth)
        {
            return false;
        }

        return true;
    }

    private static bool HasMatchingTemplate(
        List<RoomTemplate> expandedPool,
        RoomType type,
        DoorDirection requiredDoors,
        int depth)
    {
        foreach (RoomTemplate candidate in expandedPool)
        {
            if (Matches(candidate, type, requiredDoors, depth))
            {
                return true;
            }
        }
        return false;
    }

    private static DoorDirection GetSupportedDoorMask(List<RoomTemplate> expandedPool, RoomType type)
    {
        DoorDirection mask = DoorDirection.None;
        foreach (RoomTemplate candidate in expandedPool)
        {
            if (candidate.Type == type)
            {
                mask |= candidate.DoorMask;
            }
        }
        return mask;
    }

    private static bool HasAnyVerticalConnector(List<RoomTemplate> expandedPool)
    {
        bool hasTop = false;
        bool hasBottom = false;
        foreach (RoomTemplate candidate in expandedPool)
        {
            if (candidate.Type is RoomType.Combat or RoomType.Corridor or RoomType.Vertical)
            {
                if (candidate.DoorMask.HasFlag(DoorDirection.Top)) hasTop = true;
                if (candidate.DoorMask.HasFlag(DoorDirection.Bottom)) hasBottom = true;
                if (hasTop && hasBottom) return true;
            }
        }
        return false;
    }

    private static int HashSeed(int seed, int attempt)
    {
        unchecked
        {
            uint h = (uint)seed * 0x9E3779B1u ^ ((uint)attempt * 0x85EBCA77u);
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            h ^= h >> 12;
            return (int)h;
        }
    }

    private static void Shuffle<T>(List<T> list, Random rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
