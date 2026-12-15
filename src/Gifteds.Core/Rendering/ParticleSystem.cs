using Gifteds.Core.Common;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Gifteds.Core.Rendering;

/// <summary>
/// Procedural 2D particle, lightning/beam, shockwave ring, and floating text VFX system.
/// Consumes <see cref="VfxEvent"/> items emitted by <c>GameSession</c> with zero external textures.
/// </summary>
public sealed class ParticleSystem
{
    private struct Particle
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public Color Color;
        public float Size;
        public float Life;
        public float MaxLife;
        public float Gravity;
    }

    private struct ShockRing
    {
        public Vector2 Center;
        public float StartRadius;
        public float EndRadius;
        public Color Color;
        public float Life;
        public float MaxLife;
        public float Thickness;
    }

    private struct BeamBolt
    {
        public Vector2 Start;
        public Vector2 End;
        public Color Color;
        public float Life;
        public float MaxLife;
        public float Thickness;
        public int Seed;
    }

    private struct FloatingText
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public string Text;
        public Color Color;
        public float Life;
        public float MaxLife;
        public int Scale;
    }

    private readonly List<Particle> _particles = new(256);
    private readonly List<ShockRing> _rings = new(32);
    private readonly List<BeamBolt> _beams = new(32);
    private readonly List<FloatingText> _texts = new(48);
    private readonly Random _rng = new(1337);

    public float PendingScreenShake { get; private set; }

    public float ConsumeScreenShake()
    {
        float shake = PendingScreenShake;
        PendingScreenShake = 0f;
        return shake;
    }

    public void Clear()
    {
        _particles.Clear();
        _rings.Clear();
        _beams.Clear();
        _texts.Clear();
        PendingScreenShake = 0f;
    }

    public void Emit(in VfxEvent evt)
    {
        switch (evt.Kind)
        {
            case VfxKind.HitSpark:
                SpawnBurst(evt.Position, evt.Color, 8, 40f, 110f, 2f, 0.22f, 120f);
                break;

            case VfxKind.WaterSlash:
                _beams.Add(new BeamBolt
                {
                    Start = evt.Position,
                    End = evt.Target == Vector2.Zero ? evt.Position + new Vector2(20f, 0f) : evt.Target,
                    Color = evt.Color == default ? new Color(91, 224, 232) : evt.Color,
                    Life = 0.14f,
                    MaxLife = 0.14f,
                    Thickness = 2f,
                    Seed = _rng.Next()
                });
                SpawnBurst(evt.Position, new Color(160, 245, 255), 10, 30f, 95f, 2f, 0.28f, 160f);
                break;

            case VfxKind.WaterWave:
                _rings.Add(new ShockRing
                {
                    Center = evt.Position,
                    StartRadius = 8f,
                    EndRadius = MathF.Max(36f, evt.Radius),
                    Color = new Color(64, 212, 255),
                    Life = 0.35f,
                    MaxLife = 0.35f,
                    Thickness = 2.5f
                });
                SpawnBurst(evt.Position, new Color(140, 240, 255), 22, 60f, 170f, 3f, 0.45f, 140f);
                PendingScreenShake = MathF.Max(PendingScreenShake, 3.5f);
                break;

            case VfxKind.WaterGeyser:
                for (int i = 0; i < 18; i++)
                {
                    float vx = (float)(_rng.NextDouble() * 44.0 - 22.0);
                    float vy = -(float)(130.0 + _rng.NextDouble() * 110.0);
                    _particles.Add(new Particle
                    {
                        Position = evt.Position + new Vector2((float)(_rng.NextDouble() * 12.0 - 6.0), 0f),
                        Velocity = new Vector2(vx, vy),
                        Color = i % 3 == 0 ? Color.White : new Color(72, 224, 255),
                        Size = i % 2 == 0 ? 3f : 2f,
                        Life = 0.42f,
                        MaxLife = 0.42f,
                        Gravity = 260f
                    });
                }
                PendingScreenShake = MathF.Max(PendingScreenShake, 2.0f);
                break;

            case VfxKind.WaterRing:
                _rings.Add(new ShockRing
                {
                    Center = evt.Position,
                    StartRadius = 6f,
                    EndRadius = MathF.Max(28f, evt.Radius),
                    Color = new Color(90, 230, 255),
                    Life = 0.25f,
                    MaxLife = 0.25f,
                    Thickness = 2f
                });
                SpawnBurst(evt.Position, new Color(190, 250, 255), 10, 45f, 100f, 2f, 0.26f, 80f);
                break;

            case VfxKind.DrainBeam:
                _beams.Add(new BeamBolt
                {
                    Start = evt.Position,
                    End = evt.Target,
                    Color = evt.Color == default ? new Color(255, 209, 102) : evt.Color,
                    Life = 0.12f,
                    MaxLife = 0.12f,
                    Thickness = 1.8f,
                    Seed = _rng.Next()
                });
                // Siphon mote flowing from target back to Volt
                Vector2 dir = evt.Position - evt.Target;
                float dist = dir.Length();
                if (dist > 1f)
                {
                    dir /= dist;
                    _particles.Add(new Particle
                    {
                        Position = evt.Target,
                        Velocity = dir * MathF.Min(240f, dist * 4f),
                        Color = new Color(110, 235, 255),
                        Size = 2f,
                        Life = 0.22f,
                        MaxLife = 0.22f,
                        Gravity = 0f
                    });
                }
                break;

            case VfxKind.FadeSpark:
                SpawnBurst(evt.Position, new Color(255, 200, 75), 9, 20f, 75f, 2f, 0.22f, 0f);
                break;

            case VfxKind.ElectricArc:
                _beams.Add(new BeamBolt
                {
                    Start = evt.Position,
                    End = evt.Target == Vector2.Zero ? evt.Position + new Vector2(24f, 0f) : evt.Target,
                    Color = evt.Color == default ? new Color(110, 230, 255) : evt.Color,
                    Life = 0.16f,
                    MaxLife = 0.16f,
                    Thickness = 2f,
                    Seed = _rng.Next()
                });
                SpawnBurst(evt.Position, new Color(255, 220, 100), 8, 50f, 120f, 2f, 0.22f, 40f);
                break;

            case VfxKind.EmpCharge:
                for (int i = 0; i < 6; i++)
                {
                    float angle = (float)(_rng.NextDouble() * MathF.PI * 2f);
                    float r = MathF.Max(18f, evt.Radius);
                    Vector2 spawnPos = evt.Position + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * r;
                    Vector2 vel = (evt.Position - spawnPos) * 3.5f;
                    _particles.Add(new Particle
                    {
                        Position = spawnPos,
                        Velocity = vel,
                        Color = i % 2 == 0 ? new Color(255, 190, 60) : new Color(100, 225, 255),
                        Size = 2f,
                        Life = 0.25f,
                        MaxLife = 0.25f,
                        Gravity = 0f
                    });
                }
                break;

            case VfxKind.EmpDetonation:
                _rings.Add(new ShockRing
                {
                    Center = evt.Position,
                    StartRadius = 8f,
                    EndRadius = MathF.Max(64f, evt.Radius),
                    Color = new Color(120, 235, 255),
                    Life = 0.38f,
                    MaxLife = 0.38f,
                    Thickness = 3f
                });
                _rings.Add(new ShockRing
                {
                    Center = evt.Position,
                    StartRadius = 4f,
                    EndRadius = MathF.Max(48f, evt.Radius * 0.75f),
                    Color = new Color(255, 210, 80),
                    Life = 0.28f,
                    MaxLife = 0.28f,
                    Thickness = 2f
                });
                SpawnBurst(evt.Position, new Color(160, 245, 255), 28, 70f, 210f, 2.5f, 0.4f, 0f);
                PendingScreenShake = MathF.Max(PendingScreenShake, 5.0f);
                break;

            case VfxKind.ReactionBurst:
                _rings.Add(new ShockRing
                {
                    Center = evt.Position,
                    StartRadius = 6f,
                    EndRadius = MathF.Max(34f, evt.Radius),
                    Color = evt.Color == default ? Color.Gold : evt.Color,
                    Life = 0.32f,
                    MaxLife = 0.32f,
                    Thickness = 2.5f
                });
                SpawnBurst(evt.Position, evt.Color == default ? Color.Gold : evt.Color, 18, 45f, 150f, 2.5f, 0.38f, 60f);
                if (!string.IsNullOrWhiteSpace(evt.Label))
                {
                    _texts.Add(new FloatingText
                    {
                        Position = evt.Position - new Vector2(0f, 14f),
                        Velocity = new Vector2(0f, -26f),
                        Text = evt.Label,
                        Color = evt.Color == default ? Color.Gold : evt.Color,
                        Life = 0.85f,
                        MaxLife = 0.85f,
                        Scale = 1
                    });
                }
                PendingScreenShake = MathF.Max(PendingScreenShake, 3.0f);
                break;

            case VfxKind.TetherCut:
                _beams.Add(new BeamBolt
                {
                    Start = evt.Position,
                    End = evt.Target,
                    Color = new Color(255, 72, 72),
                    Life = 0.24f,
                    MaxLife = 0.24f,
                    Thickness = 2f,
                    Seed = _rng.Next()
                });
                Vector2 mid = (evt.Position + evt.Target) * 0.5f;
                SpawnBurst(mid, new Color(255, 95, 75), 14, 35f, 130f, 2f, 0.35f, 180f);
                PendingScreenShake = MathF.Max(PendingScreenShake, 2.5f);
                break;

            case VfxKind.DamageNumber:
                if (!string.IsNullOrWhiteSpace(evt.Label))
                {
                    _texts.Add(new FloatingText
                    {
                        Position = evt.Position + new Vector2((float)(_rng.NextDouble() * 8.0 - 4.0), -10f),
                        Velocity = new Vector2((float)(_rng.NextDouble() * 14.0 - 7.0), -34f),
                        Text = evt.Label,
                        Color = evt.Color == default ? Color.White : evt.Color,
                        Life = 0.65f,
                        MaxLife = 0.65f,
                        Scale = 1
                    });
                }
                break;

            case VfxKind.DownedPulse:
                _rings.Add(new ShockRing
                {
                    Center = evt.Position,
                    StartRadius = 4f,
                    EndRadius = MathF.Max(22f, evt.Radius),
                    Color = new Color(255, 75, 75),
                    Life = 0.45f,
                    MaxLife = 0.45f,
                    Thickness = 1.5f
                });
                break;
        }
    }

    public void Update(float dt)
    {
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Life -= dt;
            if (p.Life <= 0f)
            {
                _particles.RemoveAt(i);
                continue;
            }
            p.Velocity.Y += p.Gravity * dt;
            p.Position += p.Velocity * dt;
            _particles[i] = p;
        }

        for (int i = _rings.Count - 1; i >= 0; i--)
        {
            var r = _rings[i];
            r.Life -= dt;
            if (r.Life <= 0f)
            {
                _rings.RemoveAt(i);
                continue;
            }
            _rings[i] = r;
        }

        for (int i = _beams.Count - 1; i >= 0; i--)
        {
            var b = _beams[i];
            b.Life -= dt;
            if (b.Life <= 0f)
            {
                _beams.RemoveAt(i);
                continue;
            }
            _beams[i] = b;
        }

        for (int i = _texts.Count - 1; i >= 0; i--)
        {
            var t = _texts[i];
            t.Life -= dt;
            if (t.Life <= 0f)
            {
                _texts.RemoveAt(i);
                continue;
            }
            t.Position += t.Velocity * dt;
            t.Velocity *= 0.94f;
            _texts[i] = t;
        }
    }

    public void DrawWorld(SpriteBatch spriteBatch, Texture2D pixel)
    {
        for (int i = 0; i < _rings.Count; i++)
        {
            var r = _rings[i];
            float progress = 1f - Math.Clamp(r.Life / r.MaxLife, 0f, 1f);
            float radius = MathHelper.Lerp(r.StartRadius, r.EndRadius, progress);
            float alpha = Math.Clamp(r.Life / r.MaxLife, 0f, 1f);
            DrawCircleOutline(spriteBatch, pixel, r.Center, radius, r.Color * alpha, r.Thickness);
        }

        for (int i = 0; i < _beams.Count; i++)
        {
            var b = _beams[i];
            float alpha = Math.Clamp(b.Life / b.MaxLife, 0f, 1f);
            DrawJaggedBeam(spriteBatch, pixel, b.Start, b.End, b.Color * alpha, b.Thickness, b.Seed);
        }

        for (int i = 0; i < _particles.Count; i++)
        {
            var p = _particles[i];
            float alpha = Math.Clamp(p.Life / p.MaxLife, 0f, 1f);
            int sz = Math.Max(1, (int)MathF.Round(p.Size));
            spriteBatch.Draw(
                pixel,
                new Rectangle((int)MathF.Round(p.Position.X - sz * 0.5f), (int)MathF.Round(p.Position.Y - sz * 0.5f), sz, sz),
                p.Color * alpha);
        }

        for (int i = 0; i < _texts.Count; i++)
        {
            var t = _texts[i];
            float alpha = Math.Clamp(t.Life / t.MaxLife * 1.3f, 0f, 1f);
            PixelFont.DrawStringCentered(spriteBatch, pixel, t.Text, t.Position, t.Color * alpha, t.Scale);
        }
    }

    public static void DrawJaggedBeam(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        Vector2 start,
        Vector2 end,
        Color color,
        float thickness,
        int seed)
    {
        Vector2 delta = end - start;
        float length = delta.Length();
        if (length < 1f)
            return;

        int segments = Math.Clamp((int)(length / 10f), 3, 14);
        Vector2 normal = new(-delta.Y / length, delta.X / length);
        Vector2 prev = start;

        for (int s = 1; s <= segments; s++)
        {
            float t = s / (float)segments;
            Vector2 next = Vector2.Lerp(start, end, t);
            if (s < segments)
            {
                int hash = (seed * 73856093) ^ (s * 19349663);
                float jitter = ((hash & 0xFF) / 255f - 0.5f) * 7f;
                next += normal * jitter;
            }
            DrawLine(spriteBatch, pixel, prev, next, color, thickness);
            prev = next;
        }
    }

    public static void DrawLine(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        Vector2 start,
        Vector2 end,
        Color color,
        float thickness = 1f)
    {
        Vector2 edge = end - start;
        float length = edge.Length();
        if (length < 0.5f)
            return;
        float angle = MathF.Atan2(edge.Y, edge.X);
        spriteBatch.Draw(
            pixel,
            start,
            null,
            color,
            angle,
            new Vector2(0f, 0.5f),
            new Vector2(length, thickness),
            SpriteEffects.None,
            0f);
    }

    public static void DrawCircleOutline(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        Vector2 center,
        float radius,
        Color color,
        float thickness = 1f)
    {
        if (radius < 1f)
            return;
        int steps = Math.Clamp((int)(radius * 1.2f), 12, 36);
        Vector2 prev = center + new Vector2(radius, 0f);
        for (int i = 1; i <= steps; i++)
        {
            float angle = i * MathF.Tau / steps;
            Vector2 next = center + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            DrawLine(spriteBatch, pixel, prev, next, color, thickness);
            prev = next;
        }
    }

    private void SpawnBurst(
        Vector2 origin,
        Color color,
        int count,
        float minSpeed,
        float maxSpeed,
        float size,
        float life,
        float gravity)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = (float)(_rng.NextDouble() * MathF.Tau);
            float speed = minSpeed + (float)_rng.NextDouble() * (maxSpeed - minSpeed);
            _particles.Add(new Particle
            {
                Position = origin,
                Velocity = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * speed,
                Color = color,
                Size = size,
                Life = life * (0.75f + (float)_rng.NextDouble() * 0.45f),
                MaxLife = life,
                Gravity = gravity
            });
        }
    }
}
