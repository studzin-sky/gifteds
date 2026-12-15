using Gifteds.Core.Combat;
using Gifteds.Core.Common;
using Gifteds.Core.Physics;
using Microsoft.Xna.Framework;

namespace Gifteds.Core.Entities;

public enum OmnikKind
{
    Strider,
    Bastion,
    Viper
}

public enum OmnikMode
{
    Connected,
    Autopilot
}

public sealed class OmnikEntity
{
    public OmnikEntity(OmnikKind kind, Vector2 spawnPosition)
    {
        Kind = kind;
        (MaxHp, MaxShieldHp, Body) = kind switch
        {
            OmnikKind.Strider => (75f, 0f, new PhysicsBody { Position = spawnPosition, Size = new Vector2(14f, 22f), GravityScale = 1f }),
            OmnikKind.Bastion => (145f, 65f, new PhysicsBody { Position = spawnPosition, Size = new Vector2(22f, 28f), GravityScale = 1f }),
            OmnikKind.Viper => (60f, 0f, new PhysicsBody { Position = spawnPosition, Size = new Vector2(16f, 16f), GravityScale = 0f }),
            _ => (75f, 0f, new PhysicsBody { Position = spawnPosition, Size = new Vector2(14f, 22f), GravityScale = 1f })
        };

        Hp = MaxHp;
        ShieldHp = MaxShieldHp;
    }

    public OmnikKind Kind { get; }
    public OmnikMode Mode { get; set; } = OmnikMode.Connected;
    public PhysicsBody Body { get; }
    public ElementalStatus Status { get; } = new();

    public float Hp { get; private set; }
    public float MaxHp { get; }
    public float ShieldHp { get; private set; }
    public float MaxShieldHp { get; }
    public float StunTimer { get; private set; }
    public float AttackCooldown { get; set; }
    public float DashAttackTimer { get; set; }

    public bool IsAlive => Hp > 0f;
    public bool IsStunned => StunTimer > 0f;
    public bool IsShielded => ShieldHp > 0f && !Status.IsArmorShredded;
    public Vector2 Position => Body.Position;
    public Vector2 Center => Body.Bounds.Center;
    public bool FacingRight => Body.FacingRight;

    public void UpdateTimers(float dt)
    {
        Status.Update(dt);
        if (StunTimer > 0f) StunTimer = MathF.Max(0f, StunTimer - dt);
        if (AttackCooldown > 0f) AttackCooldown = MathF.Max(0f, AttackCooldown - dt);
        if (DashAttackTimer > 0f) DashAttackTimer = MathF.Max(0f, DashAttackTimer - dt);
    }

    public void Stun(float duration)
    {
        if (duration > 0f)
        {
            StunTimer = MathF.Max(StunTimer, duration);
        }
    }

    public void ShredShield(float factor)
    {
        if (ShieldHp <= 0f || factor <= 0f)
        {
            return;
        }

        ShieldHp = MathF.Max(0f, ShieldHp - MaxShieldHp * Math.Clamp(factor, 0f, 1f));
    }

    public float ApplyDamage(float amount, bool ignoreShield = false)
    {
        if (!IsAlive || amount <= 0f)
        {
            return 0f;
        }

        float remaining = amount;
        if (!ignoreShield && IsShielded)
        {
            float absorbed = MathF.Min(ShieldHp, remaining * 0.85f);
            ShieldHp -= absorbed;
            remaining -= absorbed * 0.7f;
        }

        float dealt = MathF.Min(Hp, remaining);
        Hp -= dealt;
        return dealt;
    }
}

public sealed class Tether
{
    public Tether(OmnikEntity target)
    {
        Target = target;
    }

    public OmnikEntity Target { get; }
    public bool IsActive { get; private set; } = true;
    public float ReconnectTimer { get; private set; }

    public Vector2 GetMidpoint(Vector2 bossCenter) => (bossCenter + Target.Center) * 0.5f;

    public void Sever(float duration = 5.0f)
    {
        IsActive = false;
        ReconnectTimer = MathF.Max(ReconnectTimer, duration);
        Target.Mode = OmnikMode.Autopilot;
    }

    public void Reconnect()
    {
        if (!Target.IsAlive)
        {
            IsActive = false;
            return;
        }

        IsActive = true;
        ReconnectTimer = 0f;
        Target.Mode = OmnikMode.Connected;
    }

    public void Update(float dt)
    {
        if (!Target.IsAlive)
        {
            IsActive = false;
            return;
        }

        if (!IsActive && ReconnectTimer > 0f)
        {
            ReconnectTimer = MathF.Max(0f, ReconnectTimer - dt);
        }
    }
}

public sealed class PuppeteerBoss
{
    public const float DefaultAutopilotDuration = 5.0f;
    public const float EmpRadius = 92f;

    public PuppeteerBoss(Vector2 spawnPosition)
    {
        Body = new PhysicsBody
        {
            Position = spawnPosition,
            Size = new Vector2(20f, 34f),
            FacingRight = false,
            GravityScale = 1f
        };

        Hp = MaxHp;
    }

    public string Name => "Vektor";
    public PhysicsBody Body { get; }
    public ElementalStatus Status { get; } = new();
    public List<Tether> Tethers { get; } = new();

    public float MaxHp => 650f;
    public float Hp { get; private set; }
    public bool IsAlive => Hp > 0f;

    public float MaxStagger => 100f;
    public float Stagger { get; private set; }
    public float StunTimer { get; private set; }

    public OmnikMode Phase { get; private set; } = OmnikMode.Connected;
    public float AutopilotTimer { get; private set; }

    public float EmpCooldown { get; set; } = 2.2f;
    public float EmpWindupTimer { get; set; }
    public bool IsTelegraphingEmp => EmpWindupTimer > 0f;

    public float AttackCooldown { get; set; } = 1.6f;

    public bool IsStunned => StunTimer > 0f;
    public bool IsExposed => Phase == OmnikMode.Autopilot || IsStunned;
    public Vector2 Position => Body.Position;
    public Vector2 Center => Body.Bounds.Center;
    public bool FacingRight => Body.FacingRight;

    public void AttachOmniks(IEnumerable<OmnikEntity> omniks)
    {
        Tethers.Clear();
        foreach (OmnikEntity omnik in omniks)
        {
            Tethers.Add(new Tether(omnik));
        }
    }

    public void UpdateTimers(float dt)
    {
        Status.Update(dt);

        if (StunTimer > 0f)
        {
            StunTimer = MathF.Max(0f, StunTimer - dt);
        }

        if (EmpCooldown > 0f)
        {
            EmpCooldown = MathF.Max(0f, EmpCooldown - dt);
        }

        if (AttackCooldown > 0f)
        {
            AttackCooldown = MathF.Max(0f, AttackCooldown - dt);
        }

        foreach (Tether tether in Tethers)
        {
            tether.Update(dt);
        }

        if (Phase == OmnikMode.Autopilot)
        {
            AutopilotTimer -= dt;
            if (AutopilotTimer <= 0f && !IsStunned)
            {
                ReconnectTethers();
            }
        }
        else if (Tethers.Count > 0 && Tethers.All(t => !t.IsActive && t.Target.IsAlive))
        {
            EnterAutopilot(DefaultAutopilotDuration);
        }
    }

    public bool AddStagger(float amount)
    {
        if (!IsAlive || amount <= 0f || IsStunned)
        {
            return false;
        }

        Stagger += amount;
        if (Stagger >= MaxStagger)
        {
            Stagger = 0f;
            StunTimer = 1.85f;
            SeverAllTethers(DefaultAutopilotDuration);
            return true;
        }

        return false;
    }

    public bool SeverTether(Tether tether, float duration = DefaultAutopilotDuration)
    {
        if (!tether.IsActive)
        {
            return false;
        }

        tether.Sever(duration);

        bool anyAliveActive = Tethers.Any(t => t.Target.IsAlive && t.IsActive);
        if (!anyAliveActive)
        {
            EnterAutopilot(duration);
        }

        return true;
    }

    public int SeverAllTethers(float duration = DefaultAutopilotDuration)
    {
        int severed = 0;
        foreach (Tether tether in Tethers)
        {
            if (tether.IsActive)
            {
                tether.Sever(duration);
                severed++;
            }
        }

        EnterAutopilot(duration);
        return severed;
    }

    public void EnterAutopilot(float duration = DefaultAutopilotDuration)
    {
        Phase = OmnikMode.Autopilot;
        AutopilotTimer = MathF.Max(AutopilotTimer, duration);
        foreach (Tether tether in Tethers)
        {
            if (tether.Target.IsAlive)
            {
                tether.Target.Mode = OmnikMode.Autopilot;
            }
        }
    }

    public void ReconnectTethers()
    {
        Phase = OmnikMode.Connected;
        AutopilotTimer = 0f;
        foreach (Tether tether in Tethers)
        {
            if (tether.Target.IsAlive)
            {
                tether.Reconnect();
            }
        }
    }

    public void Stun(float duration)
    {
        if (duration > 0f)
        {
            StunTimer = MathF.Max(StunTimer, duration);
        }
    }

    public float ApplyDamage(float amount)
    {
        if (!IsAlive || amount <= 0f)
        {
            return 0f;
        }

        bool hasConnectedShield = Phase == OmnikMode.Connected && Tethers.Any(t => t.IsActive && t.Target.IsAlive);
        float multiplier = hasConnectedShield ? 0.55f : (IsStunned ? 1.25f : 1.0f);
        float dealt = MathF.Min(Hp, amount * multiplier);
        Hp -= dealt;
        return dealt;
    }
}

public sealed class GeneratorNode
{
    public GeneratorNode(Vector2 position)
    {
        Position = position;
    }

    public Vector2 Position { get; }
    public RectF Bounds => new(Position.X - 9f, Position.Y - 26f, 18f, 26f);
    public Vector2 Center => Bounds.Center;
    public float MaxEnergy => 100f;
    public float Energy { get; private set; } = 100f;
    public bool HasEnergy => Energy > 1f;

    public float Drain(float amount)
    {
        if (amount <= 0f || Energy <= 0f)
        {
            return 0f;
        }

        float taken = MathF.Min(Energy, amount);
        Energy -= taken;
        return taken;
    }

    public void Update(float dt)
    {
        if (dt > 0f && Energy < MaxEnergy)
        {
            Energy = MathF.Min(MaxEnergy, Energy + 10f * dt);
        }
    }
}

public sealed class Projectile
{
    public bool IsPlayerOwned { get; set; }
    public bool IsDeflected { get; set; }
    public ElementType Element { get; set; }
    public CapacitorModKind Mod { get; set; }
    public Vector2 Position { get; set; }
    public Vector2 Velocity { get; set; }
    public float Radius { get; set; } = 6f;
    public float Damage { get; set; } = 16f;
    public float Lifetime { get; set; } = 1.6f;
    public bool Piercing { get; set; }
    public bool CutsTethers { get; set; }
    public int BouncesRemaining { get; set; }
    public HashSet<object> HitTargets { get; } = new();

    public bool IsAlive => Lifetime > 0f;
    public RectF Bounds => new(Position.X - Radius, Position.Y - Radius, Radius * 2f, Radius * 2f);
}

public sealed class HazardZone
{
    public ElementType Element { get; set; }
    public RectF Bounds { get; set; }
    public float RemainingSeconds { get; set; }
    public float DamagePerSecond { get; set; }
    public bool IsPlayerOwned { get; set; }
    public bool BlocksProjectiles { get; set; }

    public bool IsAlive => RemainingSeconds > 0f;
}

public sealed class AssistGhost
{
    public HeroId HeroId { get; set; }
    public Vector2 Position { get; set; }
    public bool FacingRight { get; set; }
    public float RemainingSeconds { get; set; }
    public string MoveName { get; set; } = string.Empty;

    public bool IsAlive => RemainingSeconds > 0f;
}
