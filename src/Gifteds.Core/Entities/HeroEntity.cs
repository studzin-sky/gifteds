using Gifteds.Core.Combat;
using Gifteds.Core.Common;
using Gifteds.Core.Input;
using Gifteds.Core.Physics;
using Gifteds.Core.World;
using Microsoft.Xna.Framework;

namespace Gifteds.Core.Entities;

public enum HeroActionState
{
    Idle,
    Run,
    Jump,
    Fall,
    Dash,
    Attack,
    Special1,
    Special2,
    Ultimate,
    Downed
}

public sealed class HeroEntity
{
    public const float CoyoteDuration = 0.10f;
    public const float JumpBufferDuration = 0.12f;
    public const float EmpChargeDuration = 1.50f;
    public const float AssistCooldownDuration = 6.0f;
    public const float DrainRange = 175f;

    private float _coyoteTimer;
    private float _jumpBufferTimer;
    private float _primaryCooldown;
    private float _dashCooldown;
    private float _special1Cooldown;
    private float _special2Cooldown;
    private float _mpRegenDelay;
    private float _thermalDecayDelay;
    private bool _prevDownHeld;

    public float ThermalPressure { get; private set; }
    public bool IsOverheated => HeroId == HeroId.Magma && ThermalPressure >= 80f;
    public float DamageMultiplier => HeroId == HeroId.Magma ? 1f + (ThermalPressure / 100f) * 0.40f : 1f;
    public float MoveSpeedMultiplier => HeroId == HeroId.Magma ? 1f + (ThermalPressure / 100f) * 0.20f : 1f;

    public void AddThermalPressure(float amount)
    {
        if (HeroId != HeroId.Magma || amount <= 0f)
            return;
        ThermalPressure = Math.Clamp(ThermalPressure + amount, 0f, 100f);
        _thermalDecayDelay = 2.5f;
    }

    public HeroEntity(int playerIndex, HeroId heroId, Vector2 spawnPosition)
    {
        PlayerIndex = playerIndex;
        HeroId = heroId;
        (Codename, Element, MaxHp, MaxMp) = heroId switch
        {
            HeroId.Kael => ("Kael", ElementType.Water, 120f, 100f),
            HeroId.Volt => ("Volt", ElementType.Electricity, 110f, 120f),
            HeroId.Magma => ("Magma", ElementType.Fire, 105f, 100f),
            HeroId.Fia => ("Fia", ElementType.Fire, 100f, 100f),
            HeroId.Erda => ("Erda", ElementType.Earth, 150f, 90f),
            HeroId.Vind => ("Vind", ElementType.Air, 130f, 100f),
            _ => ("Kael", ElementType.Water, 120f, 100f)
        };

        Hp = MaxHp;
        Mp = MaxMp;
        UltimateCharge = 35f;

        Body = new PhysicsBody
        {
            Position = spawnPosition,
            Size = new Vector2(14f, 26f),
            FacingRight = true,
            GravityScale = 1f
        };

        LeftAssistHero = heroId == HeroId.Kael ? HeroId.Magma : HeroId.Kael;
        RightAssistHero = heroId == HeroId.Volt ? HeroId.Erda : HeroId.Volt;
    }

    public int PlayerIndex { get; }
    public HeroId HeroId { get; }
    public string Codename { get; }
    public ElementType Element { get; }
    public PhysicsBody Body { get; }

    public float Hp { get; private set; }
    public float MaxHp { get; }
    public float Mp { get; private set; }
    public float MaxMp { get; }
    public float UltimateCharge { get; private set; }

    public bool IsDowned { get; private set; }
    public float ReviveProgress { get; private set; }
    public float OutOfBoundsTimer { get; private set; }
    public float InvulnerableTimer { get; private set; }

    public CapacitorMod ActiveMod { get; set; } = CapacitorMod.None;

    public HeroId LeftAssistHero { get; set; }
    public HeroId RightAssistHero { get; set; }
    public float LeftAssistCooldown { get; private set; }
    public float RightAssistCooldown { get; private set; }

    public HeroActionState ActionState { get; private set; } = HeroActionState.Idle;
    public float DashTimer { get; private set; }
    public float WhirlpoolTimer { get; private set; }
    public float AttackAnimTimer { get; private set; }

    public bool IsDraining { get; private set; }
    public Vector2? DrainTargetPoint { get; set; }
    public bool IsChargingEmp { get; private set; }
    public float EmpChargeTimer { get; private set; }
    public float EmpChargeProgress => IsChargingEmp ? Math.Clamp(1f - (EmpChargeTimer / EmpChargeDuration), 0f, 1f) : 0f;
    public int EmpTargetsDrained { get; set; }
    public float EmpBorrowedMpBonus { get; set; }

    public bool IsDashActive => DashTimer > 0f;
    public bool IsFading => HeroId == HeroId.Volt && DashTimer > 0f;
    public bool IsWhirlpoolActive => WhirlpoolTimer > 0f;
    public bool IsInvulnerable => InvulnerableTimer > 0f || IsDashActive || IsFading;

    public Vector2 Position => Body.Position;
    public Vector2 Center => Body.Bounds.Center;
    public bool FacingRight => Body.FacingRight;

    public void UpdateTimers(float dt)
    {
        if (InvulnerableTimer > 0f) InvulnerableTimer = MathF.Max(0f, InvulnerableTimer - dt);
        if (_primaryCooldown > 0f) _primaryCooldown = MathF.Max(0f, _primaryCooldown - dt);
        if (_dashCooldown > 0f) _dashCooldown = MathF.Max(0f, _dashCooldown - dt);
        if (_special1Cooldown > 0f) _special1Cooldown = MathF.Max(0f, _special1Cooldown - dt);
        if (_special2Cooldown > 0f) _special2Cooldown = MathF.Max(0f, _special2Cooldown - dt);
        if (LeftAssistCooldown > 0f) LeftAssistCooldown = MathF.Max(0f, LeftAssistCooldown - dt);
        if (RightAssistCooldown > 0f) RightAssistCooldown = MathF.Max(0f, RightAssistCooldown - dt);
        if (WhirlpoolTimer > 0f) WhirlpoolTimer = MathF.Max(0f, WhirlpoolTimer - dt);
        if (AttackAnimTimer > 0f) AttackAnimTimer = MathF.Max(0f, AttackAnimTimer - dt);
        if (_mpRegenDelay > 0f) _mpRegenDelay = MathF.Max(0f, _mpRegenDelay - dt);

        if (!IsDowned && _mpRegenDelay <= 0f && !IsDraining)
        {
            RestoreMp(4.5f * dt);
        }

        if (HeroId == HeroId.Magma && ThermalPressure > 0f)
        {
            if (_thermalDecayDelay > 0f)
            {
                _thermalDecayDelay = MathF.Max(0f, _thermalDecayDelay - dt);
            }
            else
            {
                ThermalPressure = MathF.Max(0f, ThermalPressure - 16f * dt);
            }
        }
    }

    public void StepMovement(PlayerInputState input, TileMap map, float dt)
    {
        if (IsDowned)
        {
            Body.Velocity = new Vector2(Body.Velocity.X * 0.8f, Body.Velocity.Y);
            PhysicsSolver.Step(Body, map, dt);
            ActionState = HeroActionState.Downed;
            IsDraining = false;
            DrainTargetPoint = null;
            return;
        }

        if (Body.IsGrounded)
        {
            _coyoteTimer = CoyoteDuration;
        }
        else
        {
            _coyoteTimer = MathF.Max(0f, _coyoteTimer - dt);
        }

        if (input.JumpPressed)
        {
            _jumpBufferTimer = JumpBufferDuration;
        }
        else
        {
            _jumpBufferTimer = MathF.Max(0f, _jumpBufferTimer - dt);
        }

        bool downHeld = input.MoveY > 0.5f;
        bool downJustPressed = downHeld && !_prevDownHeld;
        _prevDownHeld = downHeld;

        // Drop / dive down through one-way platforms on Down press or Down + Jump
        if (Body.IsOnOneWay && (downJustPressed || (downHeld && input.JumpPressed)))
        {
            Body.IgnoreOneWayTimer = 0.28f;
            Body.IsGrounded = false;
            Body.IsOnOneWay = false;
            Body.Position = new Vector2(Body.Position.X, Body.Position.Y + 2f);
            Body.Velocity = new Vector2(Body.Velocity.X, MathF.Max(Body.Velocity.Y, input.JumpPressed ? 140f : 95f));
            _coyoteTimer = 0f;
            _jumpBufferTimer = 0f;
        }
        else if (!Body.IsGrounded && downHeld && Body.Velocity.Y > 0f)
        {
            // Holding Down while falling lets the hero dive cleanly past stacked one-way platforms
            Body.IgnoreOneWayTimer = MathF.Max(Body.IgnoreOneWayTimer, 0.10f);
        }

        if (DashTimer > 0f)
        {
            DashTimer = MathF.Max(0f, DashTimer - dt);
            Body.GravityScale = 0f;
        }
        else
        {
            Body.GravityScale = IsChargingEmp ? 0.35f : 1f;
            float moveSpeed = (HeroId switch
            {
                HeroId.Magma => 164f,
                HeroId.Volt => 148f,
                _ => 155f
            }) * MoveSpeedMultiplier;
            if (IsDraining || IsChargingEmp)
            {
                moveSpeed *= 0.65f;
            }

            float targetVx = Math.Clamp(input.MoveX, -1f, 1f) * moveSpeed;
            float accel = Body.IsGrounded ? 18f : 11f;
            Body.Velocity = new Vector2(
                MathHelper.Lerp(Body.Velocity.X, targetVx, Math.Clamp(accel * dt, 0f, 1f)),
                Body.Velocity.Y);

            if (MathF.Abs(input.MoveX) > 0.12f)
            {
                Body.FacingRight = input.MoveX > 0f;
            }
        }

        if (_jumpBufferTimer > 0f && _coyoteTimer > 0f && !IsChargingEmp)
        {
            Body.Velocity = new Vector2(Body.Velocity.X, -315f);
            Body.IsGrounded = false;
            _coyoteTimer = 0f;
            _jumpBufferTimer = 0f;
        }

        // Variable jump height
        if (!input.JumpHeld && Body.Velocity.Y < -95f && DashTimer <= 0f)
        {
            Body.Velocity = new Vector2(Body.Velocity.X, Body.Velocity.Y * 0.58f);
        }

        PhysicsSolver.Step(Body, map, dt);

        if (DashTimer > 0f)
        {
            ActionState = HeroActionState.Dash;
        }
        else if (IsChargingEmp)
        {
            ActionState = HeroActionState.Ultimate;
        }
        else if (AttackAnimTimer > 0f)
        {
            ActionState = HeroActionState.Attack;
        }
        else if (!Body.IsGrounded)
        {
            ActionState = Body.Velocity.Y < 0f ? HeroActionState.Jump : HeroActionState.Fall;
        }
        else if (MathF.Abs(Body.Velocity.X) > 12f)
        {
            ActionState = HeroActionState.Run;
        }
        else
        {
            ActionState = HeroActionState.Idle;
        }
    }

    public bool TryStartDash(PlayerInputState input)
    {
        if (IsDowned || IsChargingEmp || _dashCooldown > 0f)
        {
            return false;
        }

        float mpCost = HeroId == HeroId.Volt ? 8f : 12f;
        if (!ConsumeMp(mpCost))
        {
            return false;
        }

        float dir = MathF.Abs(input.MoveX) > 0.15f ? MathF.Sign(input.MoveX) : (FacingRight ? 1f : -1f);
        Body.FacingRight = dir > 0f;

        if (HeroId == HeroId.Volt)
        {
            DashTimer = 0.20f;
            _dashCooldown = 0.35f;
            InvulnerableTimer = MathF.Max(InvulnerableTimer, 0.24f);
            Body.Velocity = new Vector2(dir * 340f, 0f);
        }
        else
        {
            DashTimer = 0.18f;
            _dashCooldown = 0.70f;
            InvulnerableTimer = MathF.Max(InvulnerableTimer, 0.20f);
            Body.Velocity = new Vector2(dir * 300f, 0f);
        }

        return true;
    }

    public bool TryPrimaryAttack()
    {
        if (IsDowned || IsChargingEmp || _primaryCooldown > 0f)
        {
            return false;
        }

        _primaryCooldown = HeroId switch
        {
            HeroId.Kael => 0.28f,
            HeroId.Magma => 0.24f,
            _ => 0.15f
        };
        AttackAnimTimer = 0.20f;
        return true;
    }

    public void SetDraining(bool active, Vector2? targetPoint = null)
    {
        IsDraining = active;
        DrainTargetPoint = targetPoint;
        if (active)
        {
            AttackAnimTimer = 0.12f;
        }
    }

    public bool TrySpecial1(float mpCost = 18f)
    {
        if (IsDowned || IsChargingEmp || _special1Cooldown > 0f || !ConsumeMp(mpCost))
        {
            return false;
        }

        _special1Cooldown = HeroId == HeroId.Volt ? 1.10f : 1.50f;
        AttackAnimTimer = 0.25f;
        return true;
    }

    public bool TrySpecial2(float mpCost = 22f)
    {
        if (IsDowned || IsChargingEmp || _special2Cooldown > 0f || !ConsumeMp(mpCost))
        {
            return false;
        }

        _special2Cooldown = HeroId == HeroId.Volt ? 1.10f : 2.10f;
        AttackAnimTimer = 0.30f;
        if (HeroId is HeroId.Kael or HeroId.Magma)
        {
            WhirlpoolTimer = 0.55f;
        }

        return true;
    }

    public bool TryStartUltimate()
    {
        if (IsDowned || IsChargingEmp || UltimateCharge < 100f)
        {
            return false;
        }

        UltimateCharge = 0f;
        AttackAnimTimer = 0.45f;

        if (HeroId == HeroId.Volt)
        {
            IsChargingEmp = true;
            EmpChargeTimer = EmpChargeDuration;
            EmpTargetsDrained = 0;
            EmpBorrowedMpBonus = 0f;
        }

        return true;
    }

    public bool TickEmpCharge(float dt)
    {
        if (!IsChargingEmp)
        {
            return false;
        }

        EmpChargeTimer -= dt;
        if (EmpChargeTimer <= 0f)
        {
            EmpChargeTimer = 0f;
            IsChargingEmp = false;
            return true;
        }

        return false;
    }

    public bool TryTriggerAssist(bool isLeft, out HeroId assistHero)
    {
        assistHero = isLeft ? LeftAssistHero : RightAssistHero;
        if (IsDowned)
        {
            return false;
        }

        if (isLeft)
        {
            if (LeftAssistCooldown > 0f) return false;
            LeftAssistCooldown = AssistCooldownDuration;
            return true;
        }

        if (RightAssistCooldown > 0f) return false;
        RightAssistCooldown = AssistCooldownDuration;
        return true;
    }

    public bool TakeDamage(float amount)
    {
        if (IsDowned || IsInvulnerable || amount <= 0f)
        {
            return false;
        }

        float effectiveDamage = IsOverheated ? amount * 1.25f : amount;
        Hp = MathF.Max(0f, Hp - effectiveDamage);
        InvulnerableTimer = 0.55f;
        AddUltimateCharge(effectiveDamage * 0.6f);

        if (Hp <= 0f)
        {
            IsDowned = true;
            IsDraining = false;
            IsChargingEmp = false;
            DrainTargetPoint = null;
            ReviveProgress = 0f;
            ActionState = HeroActionState.Downed;
        }

        return true;
    }

    public void Heal(float amount)
    {
        if (IsDowned || amount <= 0f)
        {
            return;
        }

        Hp = MathF.Min(MaxHp, Hp + amount);
    }

    public void RestoreMp(float amount)
    {
        if (amount <= 0f)
        {
            return;
        }

        Mp = MathF.Min(MaxMp, Mp + amount);
    }

    public bool ConsumeMp(float amount)
    {
        if (amount <= 0f)
        {
            return true;
        }

        if (Mp < amount)
        {
            return false;
        }

        Mp -= amount;
        _mpRegenDelay = 0.65f;
        return true;
    }

    public float BorrowMpFraction(float fraction)
    {
        if (IsDowned || fraction <= 0f)
        {
            return 0f;
        }

        float amount = MathF.Min(Mp, MaxMp * Math.Clamp(fraction, 0f, 0.25f));
        Mp -= amount;
        return amount;
    }

    public void AddUltimateCharge(float amount)
    {
        if (amount <= 0f)
        {
            return;
        }

        UltimateCharge = MathF.Min(100f, UltimateCharge + amount);
    }

    public bool AdvanceRevive(float dt)
    {
        if (!IsDowned)
        {
            return false;
        }

        ReviveProgress += dt;
        if (ReviveProgress >= GameConstants.ReviveDuration)
        {
            Revive(0.50f);
            return true;
        }

        return false;
    }

    public void ResetReviveProgress()
    {
        ReviveProgress = 0f;
    }

    public void Revive(float hpFraction = 0.50f)
    {
        IsDowned = false;
        ReviveProgress = 0f;
        Hp = MathF.Max(1f, MaxHp * Math.Clamp(hpFraction, 0.1f, 1f));
        InvulnerableTimer = 1.25f;
        ActionState = HeroActionState.Idle;
    }

    public void ResetOutOfBoundsTimer() => OutOfBoundsTimer = 0f;

    public bool AdvanceOutOfBoundsTimer(float dt)
    {
        OutOfBoundsTimer += dt;
        if (OutOfBoundsTimer >= GameConstants.CoopTeleportDelay)
        {
            OutOfBoundsTimer = 0f;
            return true;
        }

        return false;
    }

    public void TeleportTo(Vector2 position)
    {
        Body.Position = position;
        Body.Velocity = Vector2.Zero;
        OutOfBoundsTimer = 0f;
        InvulnerableTimer = MathF.Max(InvulnerableTimer, 0.5f);
    }
}
