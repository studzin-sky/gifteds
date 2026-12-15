using Gifteds.Core.Common;
using Microsoft.Xna.Framework;

namespace Gifteds.Core.Physics;

/// <summary>
/// Dynamic AABB physics body for heroes, enemies, and interactive actors.
/// </summary>
public sealed class PhysicsBody
{
    public Vector2 Position { get; set; }
    public Vector2 Velocity { get; set; }
    public Vector2 Size { get; set; } = new(14f, 22f);
    public bool IsGrounded { get; set; }
    public bool IsOnOneWay { get; set; }
    public bool IsTouchingHazard { get; set; }
    public bool FacingRight { get; set; } = true;
    public float IgnoreOneWayTimer { get; set; }
    public float GravityScale { get; set; } = 1.0f;

    public RectF Bounds => new(Position.X, Position.Y, Size.X, Size.Y);

    public PhysicsBody()
    {
    }

    public PhysicsBody(Vector2 position, Vector2 size)
    {
        Position = position;
        Size = size;
    }
}
