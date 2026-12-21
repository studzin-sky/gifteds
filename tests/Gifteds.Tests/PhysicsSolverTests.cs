using Gifteds.Core.Common;
using Gifteds.Core.Entities;
using Gifteds.Core.Input;
using Gifteds.Core.Physics;
using Gifteds.Core.World;
using Microsoft.Xna.Framework;
using Xunit;

namespace Gifteds.Tests;

public sealed class PhysicsSolverTests
{
    private static TileMap CreateTestMap()
    {
        var map = new TileMap("PhysicsTest", 20, 12, 16);

        // Floor at y = 10..11
        for (int x = 0; x < map.Width; x++)
        {
            map.SetTile(x, 10, TileKind.Solid);
            map.SetTile(x, 11, TileKind.Solid);
        }

        // Left & right walls
        for (int y = 0; y < map.Height; y++)
        {
            map.SetTile(0, y, TileKind.Solid);
            map.SetTile(19, y, TileKind.Solid);
        }

        // One-way platform at y = 7, x = 5..12
        for (int x = 5; x <= 12; x++)
        {
            map.SetTile(x, 7, TileKind.OneWayPlatform);
        }

        return map;
    }

    [Fact]
    public void Step_GravityAndSolidFloorLanding_GroundsBody()
    {
        TileMap map = CreateTestMap();
        var body = new PhysicsBody(new Vector2(32f, 64f), new Vector2(14f, 22f));

        for (int i = 0; i < 120; i++)
        {
            PhysicsSolver.Step(body, map, 1f / 60f);
        }

        Assert.True(body.IsGrounded);
        Assert.False(body.IsOnOneWay);
        Assert.Equal(10 * 16f - body.Size.Y, body.Position.Y, precision: 2);
        Assert.Equal(0f, body.Velocity.Y, precision: 2);
    }

    [Fact]
    public void Step_WallCollision_StopsHorizontalMovement()
    {
        TileMap map = CreateTestMap();
        var body = new PhysicsBody(new Vector2(32f, 10 * 16f - 22f), new Vector2(14f, 22f))
        {
            Velocity = new Vector2(-300f, 0f)
        };

        for (int i = 0; i < 30; i++)
        {
            PhysicsSolver.Step(body, map, 1f / 60f);
        }

        Assert.True(body.Position.X >= 16f);
        Assert.Equal(0f, body.Velocity.X, precision: 2);
    }

    [Fact]
    public void Step_OneWayPlatform_LandsAndDropsThroughWhenIgnoreTimerActive()
    {
        TileMap map = CreateTestMap();
        // Start just above the one-way platform at y=7*16=112
        var body = new PhysicsBody(new Vector2(120f, 112f - 28f), new Vector2(14f, 22f));

        for (int i = 0; i < 45; i++)
        {
            PhysicsSolver.Step(body, map, 1f / 60f);
        }

        Assert.True(body.IsGrounded);
        Assert.True(body.IsOnOneWay);
        Assert.Equal(112f - 22f, body.Position.Y, precision: 2);

        // Trigger drop-through
        body.IgnoreOneWayTimer = 0.25f;
        body.IsGrounded = false;

        for (int i = 0; i < 45; i++)
        {
            PhysicsSolver.Step(body, map, 1f / 60f);
        }

        // Should have fallen through to the solid floor at y=160
        Assert.True(body.IsGrounded);
        Assert.False(body.IsOnOneWay);
        Assert.Equal(160f - 22f, body.Position.Y, precision: 2);
    }

    [Fact]
    public void Hero_PressingDownOnOneWayPlatform_DropsThroughToFloorBelow()
    {
        TileMap map = CreateTestMap();
        var hero = new HeroEntity(0, HeroId.Kael, new Vector2(120f, 112f - 30f));

        // Land on one-way platform at y=112
        for (int i = 0; i < 45; i++)
        {
            hero.StepMovement(PlayerInputState.Empty, map, 1f / 60f);
        }

        Assert.True(hero.Body.IsGrounded);
        Assert.True(hero.Body.IsOnOneWay);

        // Press Down (S / D-Pad Down) without even pressing Jump
        var pressDown = PlayerInputState.Empty with { MoveY = 1f };
        hero.StepMovement(pressDown, map, 1f / 60f);

        for (int i = 0; i < 45; i++)
        {
            hero.StepMovement(PlayerInputState.Empty, map, 1f / 60f);
        }

        // Should have dropped cleanly to the solid floor at y=160
        Assert.True(hero.Body.IsGrounded);
        Assert.False(hero.Body.IsOnOneWay);
        Assert.Equal(160f - hero.Body.Size.Y, hero.Body.Position.Y, precision: 2);
    }
}
