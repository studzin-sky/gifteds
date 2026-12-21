using System.Collections.Generic;

namespace Gifteds.Core.World.Generation;

/// <summary>
/// Extensible validation rule evaluated against a candidate macro biome graph before baking.
/// Register custom rules via <see cref="BiomeGenerator.RegisterRule"/>.
/// </summary>
public interface IBiomeRule
{
    string Name { get; }
    bool Validate(BiomeGraph graph, BiomeRuleset ruleset, out string reason);
}

/// <summary>
/// Verifies that Start, Boss, main path length bounds, and all required BranchRules are satisfied.
/// </summary>
public sealed class RequiredRoomsRule : IBiomeRule
{
    public string Name => "RequiredRooms";

    public bool Validate(BiomeGraph graph, BiomeRuleset ruleset, out string reason)
    {
        if (graph.StartNode is null)
        {
            reason = "Graph is missing a Start room.";
            return false;
        }

        if (graph.BossNode is null)
        {
            reason = "Graph is missing a Boss room.";
            return false;
        }

        if (graph.MainPath.Count < ruleset.MainPathMinRooms || graph.MainPath.Count > ruleset.MainPathMaxRooms)
        {
            reason = $"Main path length {graph.MainPath.Count} is outside [{ruleset.MainPathMinRooms}, {ruleset.MainPathMaxRooms}].";
            return false;
        }

        foreach (BranchRule rule in ruleset.BranchRules)
        {
            int count = 0;
            foreach (BiomeGraphNode node in graph.Nodes.Values)
            {
                if (!node.IsMainPath && node.Type == rule.RoomType)
                {
                    count++;
                }
            }

            if (rule.Required && count < rule.MinCount)
            {
                reason = $"Required branch room {rule.RoomType} count {count} is below minimum {rule.MinCount}.";
                return false;
            }

            if (count > rule.MaxCount)
            {
                reason = $"Branch room {rule.RoomType} count {count} exceeds maximum {rule.MaxCount}.";
                return false;
            }
        }

        reason = string.Empty;
        return true;
    }
}

/// <summary>
/// Verifies full bidirectional doorway symmetry and BFS reachability from Start to Boss and all rooms.
/// </summary>
public sealed class ConnectivityRule : IBiomeRule
{
    public string Name => "Connectivity";

    public bool Validate(BiomeGraph graph, BiomeRuleset ruleset, out string reason)
    {
        if (graph.StartNode is null || graph.BossNode is null)
        {
            reason = "Cannot validate connectivity without Start and Boss nodes.";
            return false;
        }

        // Verify bidirectional symmetry of every doorway
        foreach (BiomeGraphNode node in graph.Nodes.Values)
        {
            foreach (DoorDirection dir in DoorDirectionExtensions.Cardinals)
            {
                if (!node.RequiredDoors.HasFlag(dir))
                {
                    continue;
                }

                GridCoord neighborCoord = node.Coord.Offset(dir);
                if (!graph.TryGetNode(neighborCoord, out BiomeGraphNode neighbor))
                {
                    reason = $"Node at ({node.Coord.X},{node.Coord.Y}) has a {dir} door leading to empty space.";
                    return false;
                }

                if (!neighbor.RequiredDoors.HasFlag(dir.Opposite()))
                {
                    reason = $"Doorway mismatch between ({node.Coord.X},{node.Coord.Y}) and ({neighborCoord.X},{neighborCoord.Y}).";
                    return false;
                }
            }
        }

        // BFS from Start
        var visited = new HashSet<GridCoord>();
        var queue = new Queue<BiomeGraphNode>();
        visited.Add(graph.StartNode.Coord);
        queue.Enqueue(graph.StartNode);

        while (queue.Count > 0)
        {
            BiomeGraphNode current = queue.Dequeue();
            foreach (BiomeGraphNode neighbor in graph.GetConnectedNeighbors(current))
            {
                if (visited.Add(neighbor.Coord))
                {
                    queue.Enqueue(neighbor);
                }
            }
        }

        if (!visited.Contains(graph.BossNode.Coord))
        {
            reason = "Boss room is not reachable from Start.";
            return false;
        }

        if (visited.Count != graph.Nodes.Count)
        {
            reason = $"Graph has unreachable rooms: visited {visited.Count} of {graph.Nodes.Count}.";
            return false;
        }

        reason = string.Empty;
        return true;
    }
}

/// <summary>
/// Prevents repetitive runs of identical interior room types along the main path.
/// </summary>
public sealed class MaxConsecutiveTypeRule : IBiomeRule
{
    public string Name => "MaxConsecutiveType";

    public bool Validate(BiomeGraph graph, BiomeRuleset ruleset, out string reason)
    {
        int limit = ruleset.MaxConsecutiveSameType;
        if (limit <= 0)
        {
            reason = string.Empty;
            return true;
        }

        RoomType? lastType = null;
        int runLength = 0;

        foreach (BiomeGraphNode node in graph.MainPath)
        {
            if (node.Type is RoomType.Start or RoomType.Boss or RoomType.Exit)
            {
                lastType = null;
                runLength = 0;
                continue;
            }

            if (lastType == node.Type)
            {
                runLength++;
                if (runLength > limit)
                {
                    reason = $"Main path has {runLength} consecutive {node.Type} rooms (limit {limit}).";
                    return false;
                }
            }
            else
            {
                lastType = node.Type;
                runLength = 1;
            }
        }

        reason = string.Empty;
        return true;
    }
}

/// <summary>
/// Ensures branch rooms respect the MinDepth / MaxDepth constraints from their BranchRule.
/// </summary>
public sealed class BranchDepthRule : IBiomeRule
{
    public string Name => "BranchDepth";

    public bool Validate(BiomeGraph graph, BiomeRuleset ruleset, out string reason)
    {
        if (graph.StartNode is not null && graph.StartNode.Depth != 0)
        {
            reason = $"Start node must be at depth 0, found {graph.StartNode.Depth}.";
            return false;
        }

        foreach (BiomeGraphNode node in graph.Nodes.Values)
        {
            if (node.IsMainPath)
            {
                continue;
            }

            foreach (BranchRule rule in ruleset.BranchRules)
            {
                if (rule.RoomType != node.Type)
                {
                    continue;
                }

                if (node.Depth < rule.MinDepth || node.Depth > rule.MaxDepth)
                {
                    reason = $"Branch room {node.Type} at depth {node.Depth} is outside [{rule.MinDepth}, {rule.MaxDepth}].";
                    return false;
                }

                break;
            }
        }

        reason = string.Empty;
        return true;
    }
}
