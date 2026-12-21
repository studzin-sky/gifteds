using System;
using System.Collections.Generic;
using Gifteds.Core.Common;
using Microsoft.Xna.Framework;

namespace Gifteds.Core.Camera;

/// <summary>
/// Smooth 1–4 player co-op camera with dynamic zoom, world-bounds clamping, and screen shake.
/// </summary>
public sealed class CoopCamera
{
    public const float BaseZoom = 2.0f;
    public const float MinZoom = 1.5f;
    public const float MaxZoom = 2.3f;

    private const float FollowSpeed = 8.0f;
    private const float ZoomSpeed = 4.5f;
    private const float MaxShake = 12.0f;
    private const float ShakeDecay = 28.0f;
    private const float HorizontalPadding = 140f;
    private const float VerticalPadding = 90f;

    private Vector2 _shakeOffset;

    public Vector2 Position { get; private set; } = new(
        GameConstants.VirtualWidth * 0.5f / BaseZoom,
        GameConstants.VirtualHeight * 0.5f / BaseZoom);
    public float Zoom { get; private set; } = BaseZoom;
    public float ShakeIntensity { get; private set; }

    public void SnapTo(
        Vector2 target,
        int worldWidth,
        int worldHeight,
        int virtualWidth = GameConstants.VirtualWidth,
        int virtualHeight = GameConstants.VirtualHeight)
    {
        Zoom = Math.Clamp(Zoom, MinZoom, MaxZoom);
        Position = ClampToWorld(target, Zoom, worldWidth, worldHeight, virtualWidth, virtualHeight);
    }

    public void AddShake(float amount)
    {
        if (amount <= 0f)
        {
            return;
        }

        ShakeIntensity = MathF.Min(MaxShake, ShakeIntensity + amount);
    }

    public void Update(
        IReadOnlyList<Vector2> playerPositions,
        int worldWidth,
        int worldHeight,
        float dt,
        int virtualWidth = GameConstants.VirtualWidth,
        int virtualHeight = GameConstants.VirtualHeight)
    {
        if (dt <= 0f)
        {
            return;
        }

        Vector2 targetPos = Position;
        float targetZoom = BaseZoom;

        if (playerPositions.Count > 0)
        {
            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float minY = float.MaxValue;
            float maxY = float.MinValue;
            Vector2 sum = Vector2.Zero;

            for (int i = 0; i < playerPositions.Count; i++)
            {
                Vector2 p = playerPositions[i];
                sum += p;
                if (p.X < minX) minX = p.X;
                if (p.X > maxX) maxX = p.X;
                if (p.Y < minY) minY = p.Y;
                if (p.Y > maxY) maxY = p.Y;
            }

            targetPos = sum / playerPositions.Count;

            if (playerPositions.Count > 1)
            {
                float spanX = MathF.Max(1f, (maxX - minX) + HorizontalPadding);
                float spanY = MathF.Max(1f, (maxY - minY) + VerticalPadding);
                float fitZoom = MathF.Min(virtualWidth / spanX, virtualHeight / spanY);
                targetZoom = Math.Clamp(fitZoom, MinZoom, MaxZoom);
            }
        }

        float posT = 1f - MathF.Exp(-FollowSpeed * dt);
        float zoomT = 1f - MathF.Exp(-ZoomSpeed * dt);

        Zoom = Math.Clamp(MathHelper.Lerp(Zoom, targetZoom, zoomT), MinZoom, MaxZoom);
        Vector2 lerped = Vector2.Lerp(Position, targetPos, posT);
        Position = ClampToWorld(lerped, Zoom, worldWidth, worldHeight, virtualWidth, virtualHeight);

        if (ShakeIntensity > 0.01f)
        {
            float angle = Random.Shared.NextSingle() * MathF.Tau;
            float mag = ShakeIntensity;
            _shakeOffset = new Vector2(MathF.Cos(angle) * mag, MathF.Sin(angle) * mag);
            ShakeIntensity = MathF.Max(0f, ShakeIntensity - ShakeDecay * dt);
        }
        else
        {
            ShakeIntensity = 0f;
            _shakeOffset = Vector2.Zero;
        }
    }

    public Matrix GetViewMatrix(
        int virtualWidth = GameConstants.VirtualWidth,
        int virtualHeight = GameConstants.VirtualHeight)
    {
        float tx = MathF.Round((-Position.X + _shakeOffset.X) * Zoom + virtualWidth * 0.5f);
        float ty = MathF.Round((-Position.Y + _shakeOffset.Y) * Zoom + virtualHeight * 0.5f);
        return Matrix.CreateScale(Zoom, Zoom, 1f)
             * Matrix.CreateTranslation(tx, ty, 0f);
    }

    public RectF GetVisibleBounds(
        int virtualWidth = GameConstants.VirtualWidth,
        int virtualHeight = GameConstants.VirtualHeight)
    {
        float halfW = (virtualWidth * 0.5f) / Zoom;
        float halfH = (virtualHeight * 0.5f) / Zoom;
        return new RectF(Position.X - halfW, Position.Y - halfH, halfW * 2f, halfH * 2f);
    }

    private static Vector2 ClampToWorld(
        Vector2 pos,
        float zoom,
        int worldWidth,
        int worldHeight,
        int virtualWidth,
        int virtualHeight)
    {
        float halfW = (virtualWidth * 0.5f) / zoom;
        float halfH = (virtualHeight * 0.5f) / zoom;

        float x = worldWidth <= halfW * 2f
            ? worldWidth * 0.5f
            : Math.Clamp(pos.X, halfW, worldWidth - halfW);

        float y = worldHeight <= halfH * 2f
            ? worldHeight * 0.5f
            : Math.Clamp(pos.Y, halfH, worldHeight - halfH);

        return new Vector2(x, y);
    }
}
