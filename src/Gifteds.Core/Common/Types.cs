using Microsoft.Xna.Framework;

namespace Gifteds.Core.Common;

public enum ElementType
{
    None,
    Water,
    Fire,
    Earth,
    Air,
    Electricity
}

public enum HeroId
{
    Kael,
    Fia,
    Erda,
    Vind,
    Volt,
    Magma
}

public enum ReactionType
{
    None,
    DenseSteam,
    Sandstorm,
    FireSquall,
    Mud,
    Electrolysis,
    ThermalOverload,
    FaradayCage
}

public enum VfxKind
{
    HitSpark,
    WaterSlash,
    WaterWave,
    WaterGeyser,
    WaterRing,
    DrainBeam,
    FadeSpark,
    ElectricArc,
    EmpCharge,
    EmpDetonation,
    ReactionBurst,
    TetherCut,
    DamageNumber,
    DownedPulse
}

public readonly record struct VfxEvent(
    VfxKind Kind,
    Vector2 Position,
    Vector2 Target,
    Color Color,
    float Radius,
    string? Label = null);

public readonly record struct RectF(float X, float Y, float Width, float Height)
{
    public float Left => X;
    public float Right => X + Width;
    public float Top => Y;
    public float Bottom => Y + Height;
    public Vector2 Center => new(X + Width * 0.5f, Y + Height * 0.5f);

    public bool Intersects(RectF other) =>
        Left < other.Right &&
        Right > other.Left &&
        Top < other.Bottom &&
        Bottom > other.Top;

    public RectF Offset(Vector2 delta) =>
        new(X + delta.X, Y + delta.Y, Width, Height);

    public Rectangle ToRectangle() =>
        new((int)MathF.Round(X), (int)MathF.Round(Y), (int)MathF.Round(Width), (int)MathF.Round(Height));
}

public static class GameConstants
{
    public const int VirtualWidth = 480;
    public const int VirtualHeight = 270;
    public const int TileSize = 16;
    public const float FixedDeltaTime = 1f / 60f;
    public const float Gravity = 980f;
    public const float MaxFallSpeed = 420f;
    public const float CoopTeleportDelay = 2.0f;
    public const float ReviveDuration = 2.0f;
}
