namespace Gifteds.Core.Input;

/// <summary>
/// Immutable per-frame input snapshot for a single player (P1–P4).
/// Coordinate convention: MoveX (-1 left, +1 right), MoveY (-1 up, +1 down).
/// </summary>
public readonly record struct PlayerInputState(
    float MoveX,
    float MoveY,
    bool JumpPressed,
    bool JumpHeld,
    bool PrimaryAttackPressed,
    bool PrimaryAttackHeld,
    bool DashPressed,
    bool Special1Pressed,
    bool Special2Pressed,
    bool UltimatePressed,
    bool AssistLeftPressed,
    bool AssistRightPressed,
    bool PausePressed)
{
    public static readonly PlayerInputState Empty = new();
}

/// <summary>
/// Provides normalized 1–4 player input state updated once per tick.
/// </summary>
public interface IInputProvider
{
    PlayerInputState GetState(int playerIndex);
    int ActivePlayerCount { get; }
    void Update();
}
