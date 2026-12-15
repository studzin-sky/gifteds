using System;
using Gifteds.Core.Common;
using Gifteds.Core.World;
using Microsoft.Xna.Framework;

namespace Gifteds.Core.Physics;

/// <summary>
/// Swept/iterative X-then-Y AABB tilemap collision solver supporting solid blocks,
/// one-way platforms (with drop-through), hazard detection, and map bounds clamping.
/// </summary>
public static class PhysicsSolver
{
    private const float Skin = 0.01f;
    private const float OneWaySnapTolerance = 2.5f;

    public static void Step(PhysicsBody body, TileMap map, float dt)
    {
        if (dt <= 0f)
        {
            return;
        }

        if (body.IgnoreOneWayTimer > 0f)
        {
            body.IgnoreOneWayTimer = MathF.Max(0f, body.IgnoreOneWayTimer - dt);
        }

        float vx = body.Velocity.X;
        float vy = MathF.Min(
            GameConstants.MaxFallSpeed,
            body.Velocity.Y + GameConstants.Gravity * body.GravityScale * dt);

        body.IsGrounded = false;
        body.IsOnOneWay = false;
        body.IsTouchingHazard = false;

        int ts = map.TileSize;
        float w = body.Size.X;
        float h = body.Size.Y;

        // 1. Horizontal pass (Solid tiles only)
        float newX = body.Position.X + vx * dt;
        float curY = body.Position.Y;

        int topTile = FloorToInt((curY + Skin) / ts);
        int bottomTile = FloorToInt((curY + h - Skin) / ts);

        if (vx > 0f)
        {
            int startCol = FloorToInt((body.Position.X + w - Skin) / ts);
            int endCol = FloorToInt((newX + w - Skin) / ts);

            for (int tx = startCol; tx <= endCol; tx++)
            {
                if (HasSolidInColumn(map, tx, topTile, bottomTile))
                {
                    newX = tx * ts - w;
                    vx = 0f;
                    break;
                }
            }
        }
        else if (vx < 0f)
        {
            int startCol = FloorToInt((body.Position.X + Skin) / ts);
            int endCol = FloorToInt((newX + Skin) / ts);

            for (int tx = startCol; tx >= endCol; tx--)
            {
                if (HasSolidInColumn(map, tx, topTile, bottomTile))
                {
                    newX = (tx + 1) * ts;
                    vx = 0f;
                    break;
                }
            }
        }

        // Clamp X to world bounds
        float maxX = MathF.Max(0f, map.WorldWidth - w);
        if (newX < 0f)
        {
            newX = 0f;
            vx = 0f;
        }
        else if (newX > maxX)
        {
            newX = maxX;
            vx = 0f;
        }

        // 2. Vertical pass (Solid + OneWayPlatform)
        float oldBottom = curY + h;
        float newY = curY + vy * dt;

        int leftTile = FloorToInt((newX + Skin) / ts);
        int rightTile = FloorToInt((newX + w - Skin) / ts);

        if (vy >= 0f)
        {
            int startRow = FloorToInt((oldBottom - Skin) / ts);
            int endRow = FloorToInt((newY + h - Skin) / ts);

            for (int ty = startRow; ty <= endRow; ty++)
            {
                if (HasSolidInRow(map, ty, leftTile, rightTile))
                {
                    newY = ty * ts - h;
                    vy = 0f;
                    body.IsGrounded = true;
                    body.IsOnOneWay = false;
                    break;
                }

                if (body.IgnoreOneWayTimer <= 0f &&
                    oldBottom <= ty * ts + OneWaySnapTolerance &&
                    HasOneWayInRow(map, ty, leftTile, rightTile))
                {
                    newY = ty * ts - h;
                    vy = 0f;
                    body.IsGrounded = true;
                    body.IsOnOneWay = true;
                    break;
                }
            }
        }
        else
        {
            int startRow = FloorToInt((curY + Skin) / ts);
            int endRow = FloorToInt((newY + Skin) / ts);

            for (int ty = startRow; ty >= endRow; ty--)
            {
                if (HasSolidInRow(map, ty, leftTile, rightTile))
                {
                    newY = (ty + 1) * ts;
                    vy = 0f;
                    break;
                }
            }
        }

        // Clamp Y to world bounds
        float maxY = MathF.Max(0f, map.WorldHeight - h);
        if (newY < 0f)
        {
            newY = 0f;
            vy = 0f;
        }
        else if (newY > maxY)
        {
            newY = maxY;
            vy = 0f;
            body.IsGrounded = true;
        }

        body.Position = new Vector2(newX, newY);
        body.Velocity = new Vector2(vx, vy);

        // 3. Hazard overlap check
        int hzLeft = FloorToInt((newX + Skin) / ts);
        int hzRight = FloorToInt((newX + w - Skin) / ts);
        int hzTop = FloorToInt((newY + Skin) / ts);
        int hzBottom = FloorToInt((newY + h - Skin) / ts);

        for (int ty = hzTop; ty <= hzBottom && !body.IsTouchingHazard; ty++)
        {
            for (int tx = hzLeft; tx <= hzRight; tx++)
            {
                if (map.IsHazard(tx, ty))
                {
                    body.IsTouchingHazard = true;
                    break;
                }
            }
        }
    }

    private static bool HasSolidInColumn(TileMap map, int tx, int topTile, int bottomTile)
    {
        for (int ty = topTile; ty <= bottomTile; ty++)
        {
            if (map.IsSolid(tx, ty))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasSolidInRow(TileMap map, int ty, int leftTile, int rightTile)
    {
        for (int tx = leftTile; tx <= rightTile; tx++)
        {
            if (map.IsSolid(tx, ty))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasOneWayInRow(TileMap map, int ty, int leftTile, int rightTile)
    {
        for (int tx = leftTile; tx <= rightTile; tx++)
        {
            if (map.IsOneWay(tx, ty))
            {
                return true;
            }
        }

        return false;
    }

    private static int FloorToInt(float value) => (int)MathF.Floor(value);
}
