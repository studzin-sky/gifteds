using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace Gifteds.Core.Input;

/// <summary>
/// MonoGame implementation of <see cref="IInputProvider"/> supporting up to 4 gamepads
/// plus keyboard fallback for P1 (WASD/Space/J/K/L/U/I/Q/E/Esc) and P2 (Arrows/RShift/Numpad1..6 or O/P).
/// Press F2 to toggle the 2nd local keyboard player for easy 2-player co-op testing.
/// </summary>
public sealed class MonoGameInputProvider : IInputProvider
{
    private const float StickDeadzone = 0.22f;
    private const float TriggerThreshold = 0.50f;
    private const int MaxPlayers = 4;

    private readonly GamePadState[] _prevPads = new GamePadState[MaxPlayers];
    private readonly GamePadState[] _currPads = new GamePadState[MaxPlayers];
    private readonly PlayerInputState[] _states = new PlayerInputState[MaxPlayers];

    private KeyboardState _prevKeys;
    private KeyboardState _currKeys;
    private bool _keyboardP2Enabled;

    public int ActivePlayerCount { get; private set; } = 1;

    /// <summary>
    /// Whether the 2nd local keyboard player (P2) is currently toggled on via F2.
    /// </summary>
    public bool IsKeyboardP2Enabled => _keyboardP2Enabled;

    public MonoGameInputProvider(bool enableKeyboardP2ByDefault = false)
    {
        _keyboardP2Enabled = enableKeyboardP2ByDefault;
    }

    public PlayerInputState GetState(int playerIndex)
    {
        if ((uint)playerIndex >= MaxPlayers)
        {
            return PlayerInputState.Empty;
        }

        return _states[playerIndex];
    }

    public void Update()
    {
        _prevKeys = _currKeys;
        _currKeys = Keyboard.GetState();

        if (_currKeys.IsKeyDown(Keys.F2) && !_prevKeys.IsKeyDown(Keys.F2))
        {
            _keyboardP2Enabled = !_keyboardP2Enabled;
        }

        int connectedPadCount = 0;
        for (int i = 0; i < MaxPlayers; i++)
        {
            _prevPads[i] = _currPads[i];
            _currPads[i] = GamePad.GetState((PlayerIndex)i);
            if (_currPads[i].IsConnected)
            {
                connectedPadCount = i + 1;
            }
        }

        int active = Math.Max(1, connectedPadCount);
        if (_keyboardP2Enabled && active < 2)
        {
            active = 2;
        }

        ActivePlayerCount = active;

        for (int i = 0; i < MaxPlayers; i++)
        {
            _states[i] = BuildPlayerState(i);
        }
    }

    private PlayerInputState BuildPlayerState(int index)
    {
        GamePadState currPad = _currPads[index];
        GamePadState prevPad = _prevPads[index];

        float moveX = 0f;
        float moveY = 0f;

        bool jumpPressed = false;
        bool jumpHeld = false;
        bool primaryPressed = false;
        bool primaryHeld = false;
        bool dashPressed = false;
        bool special1Pressed = false;
        bool special2Pressed = false;
        bool ultimatePressed = false;
        bool assistLeftPressed = false;
        bool assistRightPressed = false;
        bool pausePressed = false;

        if (currPad.IsConnected)
        {
            Vector2 stick = currPad.ThumbSticks.Left;
            if (MathF.Abs(stick.X) >= StickDeadzone)
            {
                moveX = Math.Clamp(stick.X, -1f, 1f);
            }

            // MonoGame ThumbSticks.Left.Y is +up/-down; normalize to screen-space (+down/-up).
            if (MathF.Abs(stick.Y) >= StickDeadzone)
            {
                moveY = Math.Clamp(-stick.Y, -1f, 1f);
            }

            if (currPad.DPad.Left == ButtonState.Pressed) moveX = -1f;
            else if (currPad.DPad.Right == ButtonState.Pressed) moveX = 1f;

            if (currPad.DPad.Up == ButtonState.Pressed) moveY = -1f;
            else if (currPad.DPad.Down == ButtonState.Pressed) moveY = 1f;

            jumpHeld = currPad.IsButtonDown(Buttons.A);
            jumpPressed = jumpHeld && !prevPad.IsButtonDown(Buttons.A);

            primaryHeld = currPad.IsButtonDown(Buttons.X);
            primaryPressed = primaryHeld && !prevPad.IsButtonDown(Buttons.X);

            dashPressed = IsPadButtonPressed(currPad, prevPad, Buttons.B);
            special1Pressed = IsPadButtonPressed(currPad, prevPad, Buttons.Y);

            bool rtDown = currPad.Triggers.Right >= TriggerThreshold;
            bool rtPrev = prevPad.Triggers.Right >= TriggerThreshold;
            bool ltDown = currPad.Triggers.Left >= TriggerThreshold;
            bool ltPrev = prevPad.Triggers.Left >= TriggerThreshold;

            bool ltRtDown = ltDown && rtDown;
            bool ltRtPrev = ltPrev && rtPrev;

            // Only fire Special2 on RT if LT isn't simultaneously held for Ultimate.
            special2Pressed = rtDown && !rtPrev && !ltDown;
            ultimatePressed = (ltRtDown && !ltRtPrev) || IsPadButtonPressed(currPad, prevPad, Buttons.RightStick);

            assistLeftPressed = IsPadButtonPressed(currPad, prevPad, Buttons.LeftShoulder);
            assistRightPressed = IsPadButtonPressed(currPad, prevPad, Buttons.RightShoulder);
            pausePressed = IsPadButtonPressed(currPad, prevPad, Buttons.Start);
        }

        if (index == 0)
        {
            ApplyP1Keyboard(
                ref moveX, ref moveY,
                ref jumpPressed, ref jumpHeld,
                ref primaryPressed, ref primaryHeld,
                ref dashPressed, ref special1Pressed, ref special2Pressed,
                ref ultimatePressed, ref assistLeftPressed, ref assistRightPressed,
                ref pausePressed);
        }
        else if (index == 1 && _keyboardP2Enabled)
        {
            ApplyP2Keyboard(
                ref moveX, ref moveY,
                ref jumpPressed, ref jumpHeld,
                ref primaryPressed, ref primaryHeld,
                ref dashPressed, ref special1Pressed, ref special2Pressed,
                ref ultimatePressed, ref assistLeftPressed, ref assistRightPressed,
                ref pausePressed);
        }

        return new PlayerInputState(
            Math.Clamp(moveX, -1f, 1f),
            Math.Clamp(moveY, -1f, 1f),
            jumpPressed,
            jumpHeld,
            primaryPressed,
            primaryHeld,
            dashPressed,
            special1Pressed,
            special2Pressed,
            ultimatePressed,
            assistLeftPressed,
            assistRightPressed,
            pausePressed);
    }

    private void ApplyP1Keyboard(
        ref float moveX, ref float moveY,
        ref bool jumpPressed, ref bool jumpHeld,
        ref bool primaryPressed, ref bool primaryHeld,
        ref bool dashPressed, ref bool special1Pressed, ref bool special2Pressed,
        ref bool ultimatePressed, ref bool assistLeftPressed, ref bool assistRightPressed,
        ref bool pausePressed)
    {
        if (_currKeys.IsKeyDown(Keys.A)) moveX = -1f;
        else if (_currKeys.IsKeyDown(Keys.D)) moveX = 1f;

        if (_currKeys.IsKeyDown(Keys.W)) moveY = -1f;
        else if (_currKeys.IsKeyDown(Keys.S)) moveY = 1f;

        jumpHeld |= _currKeys.IsKeyDown(Keys.Space);
        jumpPressed |= IsKeyPressed(Keys.Space);

        primaryHeld |= _currKeys.IsKeyDown(Keys.J);
        primaryPressed |= IsKeyPressed(Keys.J);

        dashPressed |= IsKeyPressed(Keys.K);
        special1Pressed |= IsKeyPressed(Keys.L);
        special2Pressed |= IsKeyPressed(Keys.U);
        ultimatePressed |= IsKeyPressed(Keys.I);
        assistLeftPressed |= IsKeyPressed(Keys.Q);
        assistRightPressed |= IsKeyPressed(Keys.E);
        pausePressed |= IsKeyPressed(Keys.Escape);
    }

    private void ApplyP2Keyboard(
        ref float moveX, ref float moveY,
        ref bool jumpPressed, ref bool jumpHeld,
        ref bool primaryPressed, ref bool primaryHeld,
        ref bool dashPressed, ref bool special1Pressed, ref bool special2Pressed,
        ref bool ultimatePressed, ref bool assistLeftPressed, ref bool assistRightPressed,
        ref bool pausePressed)
    {
        if (_currKeys.IsKeyDown(Keys.Left)) moveX = -1f;
        else if (_currKeys.IsKeyDown(Keys.Right)) moveX = 1f;

        if (_currKeys.IsKeyDown(Keys.Up)) moveY = -1f;
        else if (_currKeys.IsKeyDown(Keys.Down)) moveY = 1f;

        jumpHeld |= _currKeys.IsKeyDown(Keys.RightShift);
        jumpPressed |= IsKeyPressed(Keys.RightShift);

        primaryHeld |= _currKeys.IsKeyDown(Keys.NumPad1) || _currKeys.IsKeyDown(Keys.O);
        primaryPressed |= IsKeyPressed(Keys.NumPad1) || IsKeyPressed(Keys.O);

        dashPressed |= IsKeyPressed(Keys.NumPad2) || IsKeyPressed(Keys.P);
        special1Pressed |= IsKeyPressed(Keys.NumPad3) || IsKeyPressed(Keys.RightControl);
        special2Pressed |= IsKeyPressed(Keys.NumPad4) || IsKeyPressed(Keys.OemOpenBrackets);
        ultimatePressed |= IsKeyPressed(Keys.NumPad5) || IsKeyPressed(Keys.OemCloseBrackets);
        assistLeftPressed |= IsKeyPressed(Keys.NumPad6) || IsKeyPressed(Keys.OemComma);
        assistRightPressed |= IsKeyPressed(Keys.NumPad7) || IsKeyPressed(Keys.OemPeriod);
        pausePressed |= IsKeyPressed(Keys.NumPad0) || IsKeyPressed(Keys.Back);
    }

    private bool IsKeyPressed(Keys key) => _currKeys.IsKeyDown(key) && !_prevKeys.IsKeyDown(key);

    private static bool IsPadButtonPressed(GamePadState curr, GamePadState prev, Buttons button) =>
        curr.IsButtonDown(button) && !prev.IsButtonDown(button);
}
