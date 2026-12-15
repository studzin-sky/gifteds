using Gifteds.Core.Combat;
using Gifteds.Core.Common;
using Gifteds.Core.Input;
using Gifteds.Core.Physics;
using Gifteds.Core.World;
using Microsoft.Xna.Framework;

namespace Gifteds.Core.Entities;

public sealed class GameSession
{
    private readonly List<Vector2> _playerSpawns = new();
    private float _drainElementTickTimer;

    private readonly HeroId _primaryHero;

    public GameSession(TileMap map, int initialPlayerCount = 2, bool isPractice = false, HeroId primaryHero = HeroId.Kael)
    {
        Map = map;
        IsPractice = isPractice;
        _primaryHero = primaryHero;
        LoadSpawnsFromMap(initialPlayerCount);
        SetMimorMessage(
            isPractice
                ? primaryHero == HeroId.Magma
                    ? "M.I.M.I.R.: Lucia, twoja temperatura psuje kalibracje czujnikow. Testuj ogien z dala od rur."
                    : $"M.I.M.I.R.: Svalbard Practice Range. Test movement and abilities, {primaryHero.ToString().ToUpperInvariant()}."
                : "M.I.M.I.R.: Port Valparaiso. Vektor kontroluje omniki wiazkami. Odetnij je.",
            6.0f);
    }

    public TileMap Map { get; }
    public bool IsPractice { get; }
    public List<HeroEntity> Heroes { get; } = new();
    public List<OmnikEntity> Omniks { get; } = new();
    public PuppeteerBoss? Boss { get; private set; }
    public List<GeneratorNode> Generators { get; } = new();
    public List<Projectile> Projectiles { get; } = new();
    public List<HazardZone> Hazards { get; } = new();
    public List<AssistGhost> AssistGhosts { get; } = new();
    public List<VfxEvent> PendingVfx { get; } = new();

    public float HitStopTimer { get; private set; }
    public float PendingCameraShake { get; private set; }
    public string MimorRadioMessage { get; private set; } = string.Empty;
    public float MimorRadioTimer { get; private set; }
    public bool IsVictory { get; private set; }
    public bool IsDefeat { get; private set; }
    public float ElapsedSeconds { get; private set; }

    public float ConsumeCameraShake()
    {
        float shake = PendingCameraShake;
        PendingCameraShake = 0f;
        return shake;
    }

    public void ClearPendingVfx() => PendingVfx.Clear();

    public void SetMimorMessage(string message, float duration = 4.5f)
    {
        MimorRadioMessage = message;
        MimorRadioTimer = duration;
    }

    private void LoadSpawnsFromMap(int initialPlayerCount)
    {
        foreach (EntitySpawn spawn in Map.Spawns)
        {
            switch (spawn.Identifier)
            {
                case "PlayerSpawn":
                    _playerSpawns.Add(spawn.Position);
                    break;
                case "BossSpawn":
                    Boss = new PuppeteerBoss(spawn.Position);
                    break;
                case "OmnikSpawn":
                    OmnikKind kind = OmnikKind.Strider;
                    if ((spawn.Fields.TryGetValue("Kind", out string? rawKind) ||
                         spawn.Fields.TryGetValue("kind", out rawKind)) &&
                        Enum.TryParse<OmnikKind>(rawKind, ignoreCase: true, out OmnikKind parsedKind))
                    {
                        kind = parsedKind;
                    }
                    Omniks.Add(new OmnikEntity(kind, spawn.Position));
                    break;
                case "GeneratorNode":
                    Generators.Add(new GeneratorNode(spawn.Position));
                    break;
            }
        }

        if (_playerSpawns.Count == 0)
        {
            _playerSpawns.Add(new Vector2(64f, Map.WorldHeight - 64f));
            _playerSpawns.Add(new Vector2(96f, Map.WorldHeight - 64f));
        }

        int count = Math.Clamp(initialPlayerCount, 1, 4);
        for (int i = 0; i < count; i++)
        {
            SpawnHero(i);
        }

        Boss?.AttachOmniks(Omniks);
    }

    private void SpawnHero(int playerIndex)
    {
        HeroId heroId = playerIndex switch
        {
            0 => _primaryHero,
            1 => _primaryHero == HeroId.Volt ? HeroId.Kael : HeroId.Volt,
            2 => _primaryHero == HeroId.Magma ? HeroId.Kael : HeroId.Magma,
            _ => HeroId.Erda
        };

        Vector2 pos = _playerSpawns[Math.Min(playerIndex, _playerSpawns.Count - 1)];
        Heroes.Add(new HeroEntity(playerIndex, heroId, pos));
    }

    public void Update(IInputProvider input, float dt)
    {
        if (dt <= 0f)
        {
            return;
        }

        if (HitStopTimer > 0f)
        {
            HitStopTimer = MathF.Max(0f, HitStopTimer - dt);
            return;
        }

        ElapsedSeconds += dt;
        if (MimorRadioTimer > 0f)
        {
            MimorRadioTimer = MathF.Max(0f, MimorRadioTimer - dt);
        }

        int targetPlayers = Math.Clamp(input.ActivePlayerCount, 1, 4);
        while (Heroes.Count < targetPlayers)
        {
            SpawnHero(Heroes.Count);
        }

        _drainElementTickTimer += dt;
        bool applyDrainElementTick = _drainElementTickTimer >= 0.35f;
        if (applyDrainElementTick)
        {
            _drainElementTickTimer = 0f;
        }

        for (int i = 0; i < Heroes.Count; i++)
        {
            HeroEntity hero = Heroes[i];
            PlayerInputState state = input.GetState(hero.PlayerIndex);
            hero.UpdateTimers(dt);
            hero.StepMovement(state, Map, dt);

            if (!hero.IsDowned)
            {
                HandleHeroActions(hero, state, dt, applyDrainElementTick);
            }
        }

        UpdateCoopReviveAndTeleport(dt);
        UpdateGenerators(dt);
        UpdateHazards(dt);
        UpdateProjectiles(dt);
        UpdateAssistGhosts(dt);
        UpdateOmniks(dt);
        UpdateBoss(dt);
        EvaluateOutcome();
    }

    private void HandleHeroActions(HeroEntity hero, PlayerInputState state, float dt, bool applyDrainElementTick)
    {
        if (hero.HeroId == HeroId.Volt && hero.IsChargingEmp)
        {
            UpdateVoltEmpCharge(hero, dt);
            return;
        }

        if (state.DashPressed && hero.TryStartDash(state))
        {
            if (hero.HeroId == HeroId.Volt)
            {
                PendingVfx.Add(new VfxEvent(VfxKind.FadeSpark, hero.Center, hero.Center, new Color(110, 225, 255), 18f));
            }
            else if (hero.HeroId == HeroId.Magma)
            {
                hero.AddThermalPressure(18f);
                // Zaplon / Zryw Zaru: leaves a 2-second burning trail behind Magma
                Hazards.Add(new HazardZone
                {
                    Element = ElementType.Fire,
                    Bounds = new RectF(hero.Position.X - 10f, hero.Position.Y + hero.Body.Size.Y - 8f, 34f, 8f),
                    DamagePerSecond = 14f,
                    RemainingSeconds = 2.0f,
                    IsPlayerOwned = true
                });
                PendingVfx.Add(new VfxEvent(VfxKind.ReactionBurst, hero.Center, hero.Center, new Color(255, 118, 42), 20f));
            }
            else
            {
                PendingVfx.Add(new VfxEvent(VfxKind.WaterWave, hero.Center, hero.Center, new Color(70, 210, 255), 16f));
            }
        }

        if (hero.HeroId == HeroId.Kael)
        {
            HandleKaelCombat(hero, state);
        }
        else if (hero.HeroId == HeroId.Volt)
        {
            HandleVoltCombat(hero, state, dt, applyDrainElementTick);
        }
        else if (hero.HeroId == HeroId.Magma)
        {
            HandleMagmaCombat(hero, state);
        }
        else
        {
            if (state.PrimaryAttackPressed && hero.TryPrimaryAttack())
            {
                SpawnBasicProjectile(hero, hero.Element, 260f, 18f, cutsTethers: false);
            }
        }

        if (state.AssistLeftPressed && hero.TryTriggerAssist(isLeft: true, out HeroId leftAssist))
        {
            TriggerAssist(hero, leftAssist);
        }

        if (state.AssistRightPressed && hero.TryTriggerAssist(isLeft: false, out HeroId rightAssist))
        {
            TriggerAssist(hero, rightAssist);
        }
    }

    private void HandleMagmaCombat(HeroEntity hero, PlayerInputState state)
    {
        float dir = hero.FacingRight ? 1f : -1f;

        // 1. Ognista Iskra (fast molten fireball; leaves scorching ash when Overheated)
        if (state.PrimaryAttackPressed && hero.TryPrimaryAttack())
        {
            hero.AddThermalPressure(14f);
            float dmg = 22f * hero.DamageMultiplier;
            Projectiles.Add(new Projectile
            {
                IsPlayerOwned = true,
                Element = ElementType.Fire,
                Mod = hero.ActiveMod.Kind,
                Position = hero.Center + new Vector2(dir * 12f, -2f),
                Velocity = new Vector2(dir * 310f, 0f),
                Radius = 7f,
                Damage = dmg,
                Lifetime = 1.25f,
                Piercing = false,
                CutsTethers = false
            });

            if (hero.IsOverheated)
            {
                Hazards.Add(new HazardZone
                {
                    Element = ElementType.Fire,
                    Bounds = new RectF(hero.Position.X + dir * 18f, hero.Position.Y + hero.Body.Size.Y - 8f, 28f, 8f),
                    DamagePerSecond = 15f,
                    RemainingSeconds = 1.8f,
                    IsPlayerOwned = true
                });
            }

            PendingVfx.Add(new VfxEvent(
                VfxKind.HitSpark,
                hero.Center + new Vector2(dir * 14f, 0f),
                hero.Center + new Vector2(dir * 28f, 0f),
                new Color(255, 112, 36),
                hero.IsOverheated ? 16f : 12f));
        }

        // 2. Wybuch Magmy (ground slam eruption + anti-air launcher + burning zone)
        if (state.Special1Pressed && hero.TrySpecial1(20f))
        {
            hero.AddThermalPressure(22f);
            float mult = hero.DamageMultiplier;
            Vector2 slamPos = hero.Center + new Vector2(dir * 28f, 2f);
            PendingVfx.Add(new VfxEvent(VfxKind.ReactionBurst, slamPos, slamPos, new Color(255, 96, 32), 44f, "MAGMA!"));
            PendingCameraShake = MathF.Max(PendingCameraShake, 5f);

            Hazards.Add(new HazardZone
            {
                Element = ElementType.Fire,
                Bounds = new RectF(slamPos.X - 24f, hero.Position.Y + hero.Body.Size.Y - 8f, 48f, 8f),
                DamagePerSecond = 16f * mult,
                RemainingSeconds = 2.5f,
                IsPlayerOwned = true
            });

            foreach (OmnikEntity omnik in Omniks)
            {
                if (!omnik.IsAlive || Vector2.Distance(omnik.Center, slamPos) > 48f)
                    continue;

                omnik.Body.Velocity = new Vector2(dir * 90f, -240f);
                ApplyElementalHitToOmnik(omnik, 32f * mult, ElementType.Fire, hero);
            }

            if (Boss is { IsAlive: true } boss && Vector2.Distance(boss.Center, slamPos) <= 52f)
            {
                ApplyElementalHitToBoss(boss, 30f * mult, ElementType.Fire, hero);
            }
        }

        // 3. Plonaca Tarcza / Aura Zaru (destroys projectiles + close fire ring)
        if (state.Special2Pressed && hero.TrySpecial2(22f))
        {
            hero.AddThermalPressure(18f);
            float mult = hero.DamageMultiplier;
            PendingVfx.Add(new VfxEvent(VfxKind.WaterRing, hero.Center, hero.Center, new Color(255, 132, 42), 38f));

            foreach (Projectile proj in Projectiles)
            {
                if (!proj.IsPlayerOwned && proj.IsAlive && Vector2.Distance(proj.Position, hero.Center) <= 40f)
                {
                    proj.Lifetime = 0f;
                    PendingVfx.Add(new VfxEvent(VfxKind.HitSpark, proj.Position, proj.Position, Color.Orange, 10f));
                }
            }

            foreach (OmnikEntity omnik in Omniks)
            {
                if (omnik.IsAlive && Vector2.Distance(omnik.Center, hero.Center) <= 42f)
                {
                    float pushDir = omnik.Center.X >= hero.Center.X ? 1f : -1f;
                    omnik.Body.Velocity = new Vector2(pushDir * 150f, -95f);
                    ApplyElementalHitToOmnik(omnik, 18f * mult, ElementType.Fire, hero);
                }
            }
        }

        // 4. Ultimate — Inferno (3 erupting magma geysers across the arena)
        if (state.UltimatePressed && hero.TryStartUltimate())
        {
            hero.AddThermalPressure(100f);
            float mult = hero.DamageMultiplier;
            PendingCameraShake = MathF.Max(PendingCameraShake, 10f);
            for (int k = 1; k <= 3; k++)
            {
                Vector2 geyserPos = hero.Center + new Vector2(dir * (k * 48f), 0f);
                PendingVfx.Add(new VfxEvent(VfxKind.ReactionBurst, geyserPos, geyserPos, new Color(255, 84, 24), 56f, k == 2 ? "INFERNO!" : null));
                Hazards.Add(new HazardZone
                {
                    Element = ElementType.Fire,
                    Bounds = new RectF(geyserPos.X - 20f, hero.Position.Y + hero.Body.Size.Y - 8f, 40f, 8f),
                    DamagePerSecond = 20f * mult,
                    RemainingSeconds = 3.5f,
                    IsPlayerOwned = true
                });
            }

            foreach (OmnikEntity omnik in Omniks)
            {
                if (omnik.IsAlive && Vector2.Distance(omnik.Center, hero.Center) <= 185f)
                {
                    omnik.Body.Velocity = new Vector2(dir * 110f, -230f);
                    ApplyElementalHitToOmnik(omnik, 52f * mult, ElementType.Fire, hero);
                }
            }

            if (Boss is { IsAlive: true } boss && Vector2.Distance(boss.Center, hero.Center) <= 195f)
            {
                ApplyElementalHitToBoss(boss, 48f * mult, ElementType.Fire, hero);
            }
        }
    }

    private void HandleKaelCombat(HeroEntity hero, PlayerInputState state)
    {
        if (state.PrimaryAttackPressed && hero.TryPrimaryAttack())
        {
            float dir = hero.FacingRight ? 1f : -1f;
            int bounces = hero.ActiveMod.Kind == CapacitorModKind.HighPressure ? 2 : 0;
            Projectiles.Add(new Projectile
            {
                IsPlayerOwned = true,
                Element = ElementType.Water,
                Mod = hero.ActiveMod.Kind,
                Position = hero.Center + new Vector2(dir * 12f, -2f),
                Velocity = new Vector2(dir * 290f, 0f),
                Radius = 7f,
                Damage = 18f,
                Lifetime = 1.4f,
                Piercing = true,
                CutsTethers = true,
                BouncesRemaining = bounces
            });

            PendingVfx.Add(new VfxEvent(
                VfxKind.WaterSlash,
                hero.Center + new Vector2(dir * 14f, 0f),
                hero.Center + new Vector2(dir * 32f, 0f),
                new Color(65, 220, 255),
                12f));
        }

        if (state.Special1Pressed && hero.TrySpecial1(20f))
        {
            float dir = hero.FacingRight ? 1f : -1f;
            Vector2 geyserPos = hero.Center + new Vector2(dir * 34f, 0f);
            PendingVfx.Add(new VfxEvent(VfxKind.WaterGeyser, geyserPos, geyserPos + new Vector2(0f, -48f), new Color(80, 230, 255), 24f));

            foreach (OmnikEntity omnik in Omniks)
            {
                if (!omnik.IsAlive || Vector2.Distance(omnik.Center, geyserPos) > 36f)
                {
                    continue;
                }

                omnik.Body.Velocity = new Vector2(omnik.Body.Velocity.X, -270f);
                omnik.Body.IsGrounded = false;
                ApplyElementalHitToOmnik(omnik, 24f, ElementType.Water, hero);
            }

            if (Boss is { IsAlive: true } boss && Vector2.Distance(boss.Center, geyserPos) <= 40f)
            {
                ApplyElementalHitToBoss(boss, 24f, ElementType.Water, hero);
            }
        }

        if (state.Special2Pressed && hero.TrySpecial2(24f))
        {
            PendingVfx.Add(new VfxEvent(VfxKind.WaterRing, hero.Center, hero.Center, new Color(90, 235, 255), 42f));

            foreach (OmnikEntity omnik in Omniks)
            {
                if (!omnik.IsAlive || Vector2.Distance(omnik.Center, hero.Center) > 48f)
                {
                    continue;
                }

                float pushDir = omnik.Center.X >= hero.Center.X ? 1f : -1f;
                omnik.Body.Velocity = new Vector2(pushDir * 210f, -90f);
                ApplyElementalHitToOmnik(omnik, 14f, ElementType.Water, hero);
            }
        }

        if (state.UltimatePressed && hero.TryStartUltimate())
        {
            float dir = hero.FacingRight ? 1f : -1f;
            PendingVfx.Add(new VfxEvent(VfxKind.WaterWave, hero.Center, hero.Center + new Vector2(dir * 220f, 0f), new Color(40, 200, 255), 64f, "PRZYPŁYW!"));
            PendingCameraShake = MathF.Max(PendingCameraShake, 5.5f);
            HitStopTimer = MathF.Max(HitStopTimer, 0.06f);

            foreach (OmnikEntity omnik in Omniks)
            {
                if (!omnik.IsAlive)
                {
                    continue;
                }

                omnik.Stun(1.8f);
                omnik.Body.Velocity = new Vector2(dir * 180f, -120f);
                ApplyElementalHitToOmnik(omnik, 42f, ElementType.Water, hero);
            }

            if (Boss is { IsAlive: true } boss)
            {
                int cut = boss.SeverAllTethers();
                if (cut > 0)
                {
                    OnTethersSevered(boss.Center);
                }

                boss.Stun(1.5f);
                ApplyElementalHitToBoss(boss, 46f, ElementType.Water, hero);
            }
        }
    }

    private void HandleVoltCombat(HeroEntity hero, PlayerInputState state, float dt, bool applyElementTick)
    {
        bool wantsDrain = state.PrimaryAttackHeld || state.PrimaryAttackPressed;
        if (wantsDrain)
        {
            ExecuteVoltDrain(hero, dt, applyElementTick);
        }
        else
        {
            hero.SetDraining(false);
        }

        if ((state.Special1Pressed || state.Special2Pressed) && hero.TrySpecial1(18f))
        {
            float radius = 72f;
            PendingVfx.Add(new VfxEvent(VfxKind.ElectricArc, hero.Center, hero.Center, new Color(255, 220, 75), radius));

            foreach (OmnikEntity omnik in Omniks)
            {
                if (!omnik.IsAlive || Vector2.Distance(omnik.Center, hero.Center) > radius)
                {
                    continue;
                }

                float pushDir = omnik.Center.X >= hero.Center.X ? 1f : -1f;
                omnik.Body.Velocity = new Vector2(pushDir * 195f, -75f);
                ApplyElementalHitToOmnik(omnik, 24f, ElementType.Electricity, hero);
            }

            if (Boss is { IsAlive: true } boss)
            {
                int severed = 0;
                foreach (Tether tether in boss.Tethers)
                {
                    if (!tether.IsActive)
                    {
                        continue;
                    }

                    Vector2 midpoint = tether.GetMidpoint(boss.Center);
                    if (Vector2.Distance(midpoint, hero.Center) <= radius ||
                        Vector2.Distance(tether.Target.Center, hero.Center) <= radius ||
                        Vector2.Distance(boss.Center, hero.Center) <= radius)
                    {
                        if (boss.SeverTether(tether))
                        {
                            severed++;
                            PendingVfx.Add(new VfxEvent(VfxKind.TetherCut, midpoint, midpoint, new Color(255, 90, 75), 18f));
                        }
                    }
                }

                if (severed > 0)
                {
                    OnTethersSevered(boss.Center);
                }

                if (Vector2.Distance(boss.Center, hero.Center) <= radius)
                {
                    ApplyElementalHitToBoss(boss, 24f, ElementType.Electricity, hero);
                    if (boss.AddStagger(16f))
                    {
                        OnBossStaggered(boss);
                    }
                }
            }
        }

        if (state.UltimatePressed && hero.TryStartUltimate())
        {
            hero.SetDraining(false);
            PendingVfx.Add(new VfxEvent(VfxKind.EmpCharge, hero.Center, hero.Center, new Color(255, 230, 90), 90f, "PRZECIĄŻENIE..."));
        }
    }

    private void ExecuteVoltDrain(HeroEntity hero, float dt, bool applyElementTick)
    {
        float modMult = hero.ActiveMod.Kind == CapacitorModKind.OverclockedDrain ? 1.4f : 1.0f;

        OmnikEntity? nearestOmnik = null;
        float nearestDist = HeroEntity.DrainRange;

        foreach (OmnikEntity omnik in Omniks)
        {
            if (!omnik.IsAlive) continue;
            float d = Vector2.Distance(hero.Center, omnik.Center);
            if (d < nearestDist)
            {
                nearestDist = d;
                nearestOmnik = omnik;
            }
        }

        GeneratorNode? nearestGen = null;
        float genDist = HeroEntity.DrainRange;
        foreach (GeneratorNode gen in Generators)
        {
            if (!gen.HasEnergy) continue;
            float d = Vector2.Distance(hero.Center, gen.Center);
            if (d < genDist)
            {
                genDist = d;
                nearestGen = gen;
            }
        }

        bool bossInRange = Boss is { IsAlive: true } b && Vector2.Distance(hero.Center, b.Center) <= HeroEntity.DrainRange;
        float bossDist = Boss is { IsAlive: true } b2 ? Vector2.Distance(hero.Center, b2.Center) : float.MaxValue;

        if (bossInRange && Boss is not null && bossDist <= nearestDist && bossDist <= genDist)
        {
            hero.SetDraining(true, Boss.Center);
            Boss.Status.ApplySlow(0.15f, 0.25f);
            float dmg = 28f * modMult * dt;
            if (applyElementTick)
            {
                ApplyElementalHitToBoss(Boss, dmg, ElementType.Electricity, hero);
            }
            else
            {
                Boss.ApplyDamage(dmg);
            }

            hero.Heal(9f * modMult * dt);
            hero.RestoreMp(16f * modMult * dt);
            hero.AddUltimateCharge(12f * modMult * dt);

            // Boss counts as 3.5x targets for Stagger buildup
            if (Boss.AddStagger(38f * modMult * dt))
            {
                OnBossStaggered(Boss);
            }

            PendingVfx.Add(new VfxEvent(VfxKind.DrainBeam, hero.Center, Boss.Center, new Color(255, 225, 80), 4f));
            return;
        }

        if (nearestOmnik is not null && nearestDist <= genDist)
        {
            hero.SetDraining(true, nearestOmnik.Center);
            nearestOmnik.Status.ApplySlow(0.40f, 0.25f);
            float dmg = 26f * modMult * dt;
            if (applyElementTick)
            {
                ApplyElementalHitToOmnik(nearestOmnik, dmg, ElementType.Electricity, hero);
            }
            else
            {
                nearestOmnik.ApplyDamage(dmg);
            }

            hero.Heal(8f * modMult * dt);
            hero.RestoreMp(14f * modMult * dt);
            hero.AddUltimateCharge(10f * modMult * dt);
            PendingVfx.Add(new VfxEvent(VfxKind.DrainBeam, hero.Center, nearestOmnik.Center, new Color(255, 225, 80), 3.5f));

            if (hero.ActiveMod.Kind == CapacitorModKind.ChainArc)
            {
                foreach (OmnikEntity extra in Omniks)
                {
                    if (extra != nearestOmnik && extra.IsAlive && Vector2.Distance(nearestOmnik.Center, extra.Center) <= 85f)
                    {
                        extra.ApplyDamage(dmg * 0.5f);
                        extra.Status.ApplySlow(0.30f, 0.25f);
                        PendingVfx.Add(new VfxEvent(VfxKind.DrainBeam, nearestOmnik.Center, extra.Center, new Color(255, 235, 130), 2f));
                        break;
                    }
                }
            }

            return;
        }

        if (nearestGen is not null)
        {
            float drained = nearestGen.Drain(28f * modMult * dt);
            if (drained > 0f)
            {
                hero.SetDraining(true, nearestGen.Center);
                hero.RestoreMp(drained * 0.9f);
                hero.AddUltimateCharge(drained * 0.55f);
                PendingVfx.Add(new VfxEvent(VfxKind.DrainBeam, hero.Center, nearestGen.Center, new Color(120, 245, 255), 3.5f));
                return;
            }
        }

        hero.SetDraining(false);
    }

    private void UpdateVoltEmpCharge(HeroEntity volt, float dt)
    {
        int targets = 0;
        foreach (OmnikEntity omnik in Omniks)
        {
            if (!omnik.IsAlive || Vector2.Distance(volt.Center, omnik.Center) > 220f) continue;
            targets++;
            omnik.Status.ApplySlow(0.55f, 0.25f);
            omnik.ApplyDamage(8f * dt);
            PendingVfx.Add(new VfxEvent(VfxKind.DrainBeam, omnik.Center, volt.Center, new Color(255, 220, 75), 2.5f));
        }

        if (Boss is { IsAlive: true } boss && Vector2.Distance(volt.Center, boss.Center) <= 240f)
        {
            targets += 3;
            boss.Status.ApplySlow(0.15f, 0.25f);
            PendingVfx.Add(new VfxEvent(VfxKind.DrainBeam, boss.Center, volt.Center, new Color(255, 220, 75), 3.5f));
        }

        foreach (GeneratorNode gen in Generators)
        {
            if (!gen.HasEnergy || Vector2.Distance(volt.Center, gen.Center) > 220f) continue;
            if (gen.Drain(20f * dt) > 0f)
            {
                targets++;
                PendingVfx.Add(new VfxEvent(VfxKind.DrainBeam, gen.Center, volt.Center, new Color(110, 240, 255), 2.5f));
            }
        }

        volt.EmpTargetsDrained = Math.Max(volt.EmpTargetsDrained, targets);

        // Co-op MP borrow (15% from nearby allies without hurting them)
        if (volt.EmpBorrowedMpBonus <= 0f)
        {
            float borrowed = 0f;
            foreach (HeroEntity ally in Heroes)
            {
                if (ally == volt || ally.IsDowned || Vector2.Distance(volt.Center, ally.Center) > 150f)
                {
                    continue;
                }

                borrowed += ally.BorrowMpFraction(0.15f);
            }

            volt.EmpBorrowedMpBonus = borrowed;
        }

        if (volt.TickEmpCharge(dt))
        {
            DetonateVoltEmp(volt);
        }
    }

    private void DetonateVoltEmp(HeroEntity volt)
    {
        float radius = 110f + 22f * volt.EmpTargetsDrained + volt.EmpBorrowedMpBonus * 1.4f;
        float damage = 48f + 12f * volt.EmpTargetsDrained + volt.EmpBorrowedMpBonus * 0.8f;

        PendingVfx.Add(new VfxEvent(VfxKind.EmpDetonation, volt.Center, volt.Center, new Color(255, 235, 95), radius, "EMP!"));
        PendingCameraShake = MathF.Max(PendingCameraShake, 7.0f);
        HitStopTimer = MathF.Max(HitStopTimer, 0.08f);

        foreach (OmnikEntity omnik in Omniks)
        {
            if (!omnik.IsAlive || Vector2.Distance(volt.Center, omnik.Center) > radius) continue;
            omnik.Stun(2.0f);
            ApplyElementalHitToOmnik(omnik, damage, ElementType.Electricity, volt);
        }

        if (Boss is { IsAlive: true } boss && Vector2.Distance(volt.Center, boss.Center) <= radius + 24f)
        {
            int cut = boss.SeverAllTethers();
            if (cut > 0)
            {
                OnTethersSevered(boss.Center);
            }

            if (boss.AddStagger(55f))
            {
                OnBossStaggered(boss);
            }

            ApplyElementalHitToBoss(boss, damage, ElementType.Electricity, volt);
        }

        volt.RestoreMp(35f);
    }

    private void TriggerAssist(HeroEntity summoner, HeroId assistHero)
    {
        float dir = summoner.FacingRight ? 1f : -1f;
        Vector2 spawnPos = summoner.Center + new Vector2(dir * 18f, 0f);
        AssistGhosts.Add(new AssistGhost
        {
            HeroId = assistHero,
            Position = spawnPos,
            FacingRight = summoner.FacingRight,
            RemainingSeconds = 0.65f,
            MoveName = assistHero.ToString()
        });

        switch (assistHero)
        {
            case HeroId.Kael:
                Projectiles.Add(new Projectile
                {
                    IsPlayerOwned = true,
                    Element = ElementType.Water,
                    Position = spawnPos,
                    Velocity = new Vector2(dir * 310f, 0f),
                    Radius = 8f,
                    Damage = 20f,
                    Lifetime = 1.5f,
                    Piercing = true,
                    CutsTethers = true
                });
                PendingVfx.Add(new VfxEvent(VfxKind.WaterSlash, spawnPos, spawnPos + new Vector2(dir * 36f, 0f), Color.Cyan, 14f));
                break;

            case HeroId.Fia:
            case HeroId.Magma:
                Vector2 slamPos = summoner.Center + new Vector2(dir * 36f, 0f);
                PendingVfx.Add(new VfxEvent(VfxKind.ReactionBurst, slamPos, slamPos, Color.OrangeRed, 52f, "MAGMA!"));
                foreach (OmnikEntity omnik in Omniks)
                {
                    if (omnik.IsAlive && Vector2.Distance(omnik.Center, slamPos) <= 58f)
                    {
                        omnik.Body.Velocity = new Vector2(omnik.Body.Velocity.X, -210f);
                        ApplyElementalHitToOmnik(omnik, 32f, ElementType.Fire, summoner);
                    }
                }

                if (Boss is { IsAlive: true } boss && Vector2.Distance(boss.Center, slamPos) <= 62f)
                {
                    ApplyElementalHitToBoss(boss, 32f, ElementType.Fire, summoner);
                }
                break;

            case HeroId.Erda:
                Vector2 wallPos = summoner.Position + new Vector2(dir * 26f, -14f);
                Hazards.Add(new HazardZone
                {
                    Element = ElementType.Earth,
                    Bounds = new RectF(wallPos.X, wallPos.Y, 16f, 40f),
                    RemainingSeconds = 3.0f,
                    DamagePerSecond = 8f,
                    IsPlayerOwned = true,
                    BlocksProjectiles = true
                });
                PendingVfx.Add(new VfxEvent(VfxKind.HitSpark, wallPos, wallPos, new Color(165, 195, 95), 20f));
                break;

            case HeroId.Vind:
                summoner.Body.Velocity = new Vector2(summoner.Body.Velocity.X, -280f);
                PendingVfx.Add(new VfxEvent(VfxKind.WaterRing, summoner.Center, summoner.Center, Color.White, 54f));
                foreach (OmnikEntity omnik in Omniks)
                {
                    if (omnik.IsAlive && Vector2.Distance(omnik.Center, summoner.Center) <= 64f)
                    {
                        float push = omnik.Center.X >= summoner.Center.X ? 1f : -1f;
                        omnik.Body.Velocity = new Vector2(push * 240f, -140f);
                        ApplyElementalHitToOmnik(omnik, 18f, ElementType.Air, summoner);
                    }
                }
                break;

            case HeroId.Volt:
                PendingVfx.Add(new VfxEvent(VfxKind.ElectricArc, summoner.Center, summoner.Center, Color.Yellow, 66f));
                summoner.RestoreMp(18f);
                foreach (OmnikEntity omnik in Omniks)
                {
                    if (omnik.IsAlive && Vector2.Distance(omnik.Center, summoner.Center) <= 68f)
                    {
                        omnik.Status.ApplySlow(0.40f, 2.0f);
                        ApplyElementalHitToOmnik(omnik, 18f, ElementType.Electricity, summoner);
                    }
                }

                if (Boss is { IsAlive: true } vBoss)
                {
                    int cut = vBoss.SeverAllTethers();
                    if (cut > 0) OnTethersSevered(vBoss.Center);
                }
                break;
        }
    }

    private void SpawnBasicProjectile(HeroEntity hero, ElementType element, float speed, float damage, bool cutsTethers)
    {
        float dir = hero.FacingRight ? 1f : -1f;
        Projectiles.Add(new Projectile
        {
            IsPlayerOwned = true,
            Element = element,
            Position = hero.Center + new Vector2(dir * 12f, -2f),
            Velocity = new Vector2(dir * speed, 0f),
            Radius = 6f,
            Damage = damage,
            Lifetime = 1.2f,
            CutsTethers = cutsTethers
        });
    }

    private void UpdateCoopReviveAndTeleport(float dt)
    {
        List<HeroEntity> living = Heroes.Where(h => !h.IsDowned).ToList();
        if (living.Count == 0)
        {
            return;
        }

        foreach (HeroEntity hero in Heroes)
        {
            if (hero.IsDowned)
            {
                bool allyNear = living.Any(a => Vector2.Distance(a.Center, hero.Center) <= 34f);
                if (allyNear)
                {
                    if (hero.AdvanceRevive(dt))
                    {
                        SetMimorMessage($"M.I.M.I.R.: {hero.Codename} wraca do walki. Postaraj sie nie pasc ponownie.", 3.5f);
                    }
                }
                else
                {
                    hero.ResetReviveProgress();
                }

                continue;
            }

            if (living.Count > 1)
            {
                float nearestLiving = living
                    .Where(a => a != hero)
                    .Min(a => Vector2.Distance(a.Center, hero.Center));

                if (nearestLiving > 440f)
                {
                    if (hero.AdvanceOutOfBoundsTimer(dt))
                    {
                        HeroEntity anchor = living.First(a => a != hero);
                        hero.TeleportTo(anchor.Position);
                        PendingVfx.Add(new VfxEvent(VfxKind.FadeSpark, hero.Center, hero.Center, Color.Cyan, 20f));
                    }
                }
                else
                {
                    hero.ResetOutOfBoundsTimer();
                }
            }
        }
    }

    private void UpdateGenerators(float dt)
    {
        foreach (GeneratorNode gen in Generators)
        {
            gen.Update(dt);
        }
    }

    private void UpdateHazards(float dt)
    {
        for (int i = Hazards.Count - 1; i >= 0; i--)
        {
            HazardZone hz = Hazards[i];
            hz.RemainingSeconds -= dt;
            if (!hz.IsAlive)
            {
                Hazards.RemoveAt(i);
            }
        }
    }

    private void UpdateProjectiles(float dt)
    {
        for (int i = Projectiles.Count - 1; i >= 0; i--)
        {
            Projectile proj = Projectiles[i];
            proj.Lifetime -= dt;
            if (!proj.IsAlive)
            {
                Projectiles.RemoveAt(i);
                continue;
            }

            Vector2 prevPos = proj.Position;
            proj.Position += proj.Velocity * dt;

            // Tile collision
            int tx = (int)MathF.Floor(proj.Position.X / Map.TileSize);
            int ty = (int)MathF.Floor(proj.Position.Y / Map.TileSize);
            if (Map.IsSolid(tx, ty))
            {
                if (proj.BouncesRemaining > 0)
                {
                    proj.BouncesRemaining--;
                    proj.Velocity = new Vector2(-proj.Velocity.X, proj.Velocity.Y);
                    proj.Position = prevPos;
                }
                else
                {
                    PendingVfx.Add(new VfxEvent(VfxKind.HitSpark, proj.Position, proj.Position, Color.LightBlue, 8f));
                    Projectiles.RemoveAt(i);
                    continue;
                }
            }

            // Hazard wall blocking enemy projectiles
            bool blocked = false;
            if (!proj.IsPlayerOwned)
            {
                foreach (HazardZone hz in Hazards)
                {
                    if (hz.BlocksProjectiles && hz.Bounds.Intersects(proj.Bounds))
                    {
                        blocked = true;
                        break;
                    }
                }
            }

            if (blocked)
            {
                PendingVfx.Add(new VfxEvent(VfxKind.HitSpark, proj.Position, proj.Position, Color.SandyBrown, 10f));
                Projectiles.RemoveAt(i);
                continue;
            }

            if (proj.IsPlayerOwned)
            {
                if (proj.CutsTethers && Boss is { IsAlive: true } boss)
                {
                    foreach (Tether tether in boss.Tethers)
                    {
                        if (!tether.IsActive) continue;
                        Vector2 mid = tether.GetMidpoint(boss.Center);
                        if (Vector2.Distance(proj.Position, mid) <= 22f)
                        {
                            if (boss.SeverTether(tether))
                            {
                                PendingVfx.Add(new VfxEvent(VfxKind.TetherCut, mid, mid, Color.OrangeRed, 16f));
                                OnTethersSevered(boss.Center);
                            }
                        }
                    }
                }

                bool consumed = false;
                foreach (OmnikEntity omnik in Omniks)
                {
                    if (!omnik.IsAlive || proj.HitTargets.Contains(omnik)) continue;
                    if (!omnik.Body.Bounds.Intersects(proj.Bounds)) continue;

                    proj.HitTargets.Add(omnik);
                    ApplyProjectileHitToOmnik(proj, omnik);

                    if (!proj.Piercing)
                    {
                        consumed = true;
                        break;
                    }
                }

                if (!consumed && Boss is { IsAlive: true } bossTarget && !proj.HitTargets.Contains(bossTarget))
                {
                    if (bossTarget.Body.Bounds.Intersects(proj.Bounds))
                    {
                        proj.HitTargets.Add(bossTarget);
                        ApplyProjectileHitToBoss(proj, bossTarget);
                        if (!proj.Piercing)
                        {
                            consumed = true;
                        }
                    }
                }

                if (consumed)
                {
                    Projectiles.RemoveAt(i);
                }
            }
            else
            {
                // Enemy projectile vs Heroes (and Kael's Whirlpool deflection)
                bool handled = false;
                foreach (HeroEntity hero in Heroes)
                {
                    if (hero.IsDowned) continue;

                    if (hero.IsWhirlpoolActive && Vector2.Distance(hero.Center, proj.Position) <= 38f)
                    {
                        proj.IsPlayerOwned = true;
                        proj.IsDeflected = true;
                        proj.Element = ElementType.Water;
                        proj.Velocity = -proj.Velocity * 1.35f;
                        proj.Damage *= 1.5f;
                        proj.Lifetime = 1.2f;
                        PendingVfx.Add(new VfxEvent(VfxKind.HitSpark, proj.Position, proj.Position, Color.Cyan, 14f, "ODBICIE!"));
                        handled = true;
                        break;
                    }

                    if (!hero.IsInvulnerable && hero.Body.Bounds.Intersects(proj.Bounds))
                    {
                        if (hero.TakeDamage(proj.Damage))
                        {
                            PendingVfx.Add(new VfxEvent(VfxKind.DamageNumber, hero.Center, hero.Center, Color.Red, 10f, $"-{(int)proj.Damage}"));
                            if (hero.IsDowned)
                            {
                                SetMimorMessage($"M.I.M.I.R.: {hero.Codename} powalony! Podnies go w 2 sekundy.", 4.0f);
                            }
                        }

                        Projectiles.RemoveAt(i);
                        handled = true;
                        break;
                    }
                }

                if (handled)
                {
                    continue;
                }
            }
        }
    }

    private void ApplyProjectileHitToOmnik(Projectile proj, OmnikEntity omnik)
    {
        if (proj.Mod == CapacitorModKind.Cryo)
        {
            omnik.Status.ApplySlow(0.35f, 2.2f);
        }

        ApplyElementalHitToOmnik(omnik, proj.Damage, proj.Element, owner: null);

        if (proj.Mod == CapacitorModKind.Boiling && omnik.IsAlive)
        {
            ApplyElementalHitToOmnik(omnik, 6f, ElementType.Fire, owner: null);
        }
    }

    private void ApplyProjectileHitToBoss(Projectile proj, PuppeteerBoss boss)
    {
        if (proj.Mod == CapacitorModKind.Cryo)
        {
            boss.Status.ApplySlow(0.15f, 1.5f);
        }

        ApplyElementalHitToBoss(boss, proj.Damage, proj.Element, owner: null);

        if (proj.Mod == CapacitorModKind.Boiling && boss.IsAlive)
        {
            ApplyElementalHitToBoss(boss, 6f, ElementType.Fire, owner: null);
        }
    }

    private void ApplyElementalHitToOmnik(OmnikEntity omnik, float baseDamage, ElementType element, HeroEntity? owner)
    {
        float dealt = omnik.ApplyDamage(baseDamage);
        owner?.AddUltimateCharge(dealt * 0.45f);

        PendingVfx.Add(new VfxEvent(VfxKind.DamageNumber, omnik.Center + new Vector2(0f, -10f), omnik.Center, Color.White, 8f, $"{(int)MathF.Ceiling(dealt)}"));

        ReactionResult reaction = omnik.Status.ApplyElement(element);
        if (reaction.IsTriggered)
        {
            ResolveReactionOnArena(omnik.Center, reaction);
        }
    }

    private void ApplyElementalHitToBoss(PuppeteerBoss boss, float baseDamage, ElementType element, HeroEntity? owner)
    {
        float dealt = boss.ApplyDamage(baseDamage);
        owner?.AddUltimateCharge(dealt * 0.40f);

        PendingVfx.Add(new VfxEvent(VfxKind.DamageNumber, boss.Center + new Vector2(0f, -14f), boss.Center, Color.Gold, 9f, $"{(int)MathF.Ceiling(dealt)}"));

        ReactionResult reaction = boss.Status.ApplyElement(element);
        if (reaction.IsTriggered)
        {
            ResolveReactionOnArena(boss.Center, reaction);
        }
    }

    private void ResolveReactionOnArena(Vector2 origin, ReactionResult reaction)
    {
        PendingVfx.Add(new VfxEvent(VfxKind.ReactionBurst, origin, origin, Color.Gold, reaction.AoeRadius, reaction.Label));
        PendingCameraShake = MathF.Max(PendingCameraShake, 3.2f);
        HitStopTimer = MathF.Max(HitStopTimer, 0.035f);

        foreach (OmnikEntity omnik in Omniks)
        {
            if (!omnik.IsAlive || Vector2.Distance(origin, omnik.Center) > reaction.AoeRadius)
            {
                continue;
            }

            if (reaction.ArmorShredFactor > 0f)
            {
                omnik.ShredShield(reaction.ArmorShredFactor);
                omnik.Status.ApplyArmorShred(reaction.ArmorShredFactor, 4.5f);
            }

            if (reaction.StunDuration > 0f)
            {
                omnik.Stun(reaction.StunDuration);
            }

            if (reaction.SlowDuration > 0f)
            {
                omnik.Status.ApplySlow(reaction.SlowFactor, reaction.SlowDuration);
            }

            if (reaction.BlindDuration > 0f)
            {
                omnik.Status.ApplyBlind(reaction.BlindDuration);
            }

            omnik.ApplyDamage(reaction.BonusDamage, ignoreShield: reaction.ArmorShredFactor >= 0.9f);
        }

        if (Boss is { IsAlive: true } boss && Vector2.Distance(origin, boss.Center) <= reaction.AoeRadius + 16f)
        {
            if (reaction.StunDuration > 0f)
            {
                boss.Stun(reaction.StunDuration * 0.5f);
            }

            boss.ApplyDamage(reaction.BonusDamage);
        }

        if (reaction.TeamMpRestore > 0f)
        {
            foreach (HeroEntity hero in Heroes)
            {
                if (!hero.IsDowned)
                {
                    hero.RestoreMp(reaction.TeamMpRestore);
                }
            }
        }
    }

    private void UpdateAssistGhosts(float dt)
    {
        for (int i = AssistGhosts.Count - 1; i >= 0; i--)
        {
            AssistGhosts[i].RemainingSeconds -= dt;
            if (!AssistGhosts[i].IsAlive)
            {
                AssistGhosts.RemoveAt(i);
            }
        }
    }

    private void UpdateOmniks(float dt)
    {
        List<HeroEntity> livingHeroes = Heroes.Where(h => !h.IsDowned).ToList();

        foreach (OmnikEntity omnik in Omniks)
        {
            if (!omnik.IsAlive)
            {
                continue;
            }

            omnik.UpdateTimers(dt);
            if (omnik.IsStunned)
            {
                omnik.Body.Velocity = new Vector2(0f, omnik.Body.Velocity.Y);
                PhysicsSolver.Step(omnik.Body, Map, dt);
                continue;
            }

            if (livingHeroes.Count == 0)
            {
                PhysicsSolver.Step(omnik.Body, Map, dt);
                continue;
            }

            HeroEntity target = livingHeroes.OrderBy(h => Vector2.DistanceSquared(h.Center, omnik.Center)).First();
            float speedMult = omnik.Status.SpeedMultiplier;
            bool blindedAutopilot = omnik.Mode == OmnikMode.Autopilot && omnik.Status.IsBlinded;

            if (blindedAutopilot)
            {
                float wanderDir = MathF.Sin(ElapsedSeconds * 3.5f) >= 0f ? 1f : -1f;
                omnik.Body.Velocity = new Vector2(wanderDir * 45f * speedMult, omnik.Body.Velocity.Y);
                PhysicsSolver.Step(omnik.Body, Map, dt);
                continue;
            }

            float dx = target.Center.X - omnik.Center.X;
            float dir = dx >= 0f ? 1f : -1f;
            omnik.Body.FacingRight = dir > 0f;

            switch (omnik.Kind)
            {
                case OmnikKind.Strider:
                {
                    float speed = omnik.Mode == OmnikMode.Autopilot ? 128f : 108f;
                    if (MathF.Abs(dx) > 18f)
                    {
                        omnik.Body.Velocity = new Vector2(dir * speed * speedMult, omnik.Body.Velocity.Y);
                    }
                    else
                    {
                        omnik.Body.Velocity = new Vector2(0f, omnik.Body.Velocity.Y);
                        if (omnik.AttackCooldown <= 0f)
                        {
                            omnik.AttackCooldown = omnik.Mode == OmnikMode.Autopilot ? 0.95f : 1.25f;
                            if (Vector2.Distance(omnik.Center, target.Center) <= 28f && target.TakeDamage(12f))
                            {
                                PendingVfx.Add(new VfxEvent(VfxKind.DamageNumber, target.Center, target.Center, Color.Red, 8f, "-12"));
                            }
                        }
                    }
                    break;
                }

                case OmnikKind.Bastion:
                {
                    Vector2 desiredPoint = target.Center;
                    if (omnik.Mode == OmnikMode.Connected && Boss is { IsAlive: true } boss)
                    {
                        desiredPoint = Vector2.Lerp(boss.Center, target.Center, 0.35f);
                    }

                    float bDx = desiredPoint.X - omnik.Center.X;
                    float bDir = bDx >= 0f ? 1f : -1f;
                    omnik.Body.FacingRight = target.Center.X >= omnik.Center.X;
                    omnik.Body.Velocity = new Vector2(MathF.Abs(bDx) > 16f ? bDir * 58f * speedMult : 0f, omnik.Body.Velocity.Y);

                    if (omnik.AttackCooldown <= 0f && Vector2.Distance(omnik.Center, target.Center) <= 135f)
                    {
                        omnik.AttackCooldown = 2.0f;
                        Vector2 aim = Vector2.Normalize(target.Center - omnik.Center);
                        Projectiles.Add(new Projectile
                        {
                            IsPlayerOwned = false,
                            Element = ElementType.None,
                            Position = omnik.Center,
                            Velocity = aim * 165f,
                            Radius = 5f,
                            Damage = 14f,
                            Lifetime = 1.8f
                        });
                    }
                    break;
                }

                case OmnikKind.Viper:
                {
                    Vector2 hoverTarget = target.Center + new Vector2(-dir * 95f, -48f);
                    Vector2 toHover = hoverTarget - omnik.Center;
                    if (toHover.LengthSquared() > 16f)
                    {
                        toHover.Normalize();
                        omnik.Body.Velocity = toHover * 82f * speedMult;
                    }
                    else
                    {
                        omnik.Body.Velocity = Vector2.Zero;
                    }

                    if (omnik.AttackCooldown <= 0f)
                    {
                        omnik.AttackCooldown = 1.75f;
                        Vector2 aim = Vector2.Normalize(target.Center - omnik.Center);
                        Projectiles.Add(new Projectile
                        {
                            IsPlayerOwned = false,
                            Element = ElementType.None,
                            Position = omnik.Center,
                            Velocity = aim * 195f,
                            Radius = 4f,
                            Damage = 10f,
                            Lifetime = 1.8f
                        });
                    }
                    break;
                }
            }

            PhysicsSolver.Step(omnik.Body, Map, dt);
        }
    }

    private void UpdateBoss(float dt)
    {
        if (Boss is not { IsAlive: true } boss)
        {
            return;
        }

        boss.UpdateTimers(dt);
        if (boss.IsStunned)
        {
            boss.Body.Velocity = new Vector2(0f, boss.Body.Velocity.Y);
            PhysicsSolver.Step(boss.Body, Map, dt);
            return;
        }

        List<HeroEntity> livingHeroes = Heroes.Where(h => !h.IsDowned).ToList();
        if (livingHeroes.Count == 0)
        {
            PhysicsSolver.Step(boss.Body, Map, dt);
            return;
        }

        HeroEntity nearest = livingHeroes.OrderBy(h => Vector2.DistanceSquared(h.Center, boss.Center)).First();
        float dx = nearest.Center.X - boss.Center.X;
        boss.Body.FacingRight = dx >= 0f;

        if (boss.Phase == OmnikMode.Connected)
        {
            // Keep mid-range spacing
            float desiredDist = 110f;
            float dist = MathF.Abs(dx);
            float moveDir = dist < desiredDist - 15f ? -MathF.Sign(dx) : (dist > desiredDist + 30f ? MathF.Sign(dx) : 0f);
            boss.Body.Velocity = new Vector2(moveDir * 68f * boss.Status.SpeedMultiplier, boss.Body.Velocity.Y);

            if (boss.AttackCooldown <= 0f)
            {
                boss.AttackCooldown = 1.7f;
                Vector2 aim = Vector2.Normalize(nearest.Center - boss.Center);
                Projectiles.Add(new Projectile
                {
                    IsPlayerOwned = false,
                    Element = ElementType.Electricity,
                    Position = boss.Center,
                    Velocity = aim * 185f,
                    Radius = 6f,
                    Damage = 15f,
                    Lifetime = 2.0f
                });
            }
        }
        else
        {
            // Phase 2: Exposed Autopilot — defends only with telegraphed EMP pulse
            boss.Body.Velocity = new Vector2(0f, boss.Body.Velocity.Y);

            if (boss.EmpWindupTimer > 0f)
            {
                boss.EmpWindupTimer -= dt;
                if (boss.EmpWindupTimer <= 0f)
                {
                    boss.EmpWindupTimer = 0f;
                    boss.EmpCooldown = 2.4f;
                    PendingVfx.Add(new VfxEvent(VfxKind.EmpDetonation, boss.Center, boss.Center, Color.OrangeRed, PuppeteerBoss.EmpRadius));

                    foreach (HeroEntity hero in livingHeroes)
                    {
                        if (Vector2.Distance(hero.Center, boss.Center) <= PuppeteerBoss.EmpRadius && hero.TakeDamage(18f))
                        {
                            PendingVfx.Add(new VfxEvent(VfxKind.DamageNumber, hero.Center, hero.Center, Color.Red, 10f, "-18"));
                        }
                    }
                }
            }
            else if (boss.EmpCooldown <= 0f)
            {
                boss.EmpWindupTimer = 0.85f;
                PendingVfx.Add(new VfxEvent(VfxKind.EmpCharge, boss.Center, boss.Center, Color.Orange, PuppeteerBoss.EmpRadius, "IMPULS EMP!"));
            }
        }

        PhysicsSolver.Step(boss.Body, Map, dt);
    }

    private void OnTethersSevered(Vector2 bossCenter)
    {
        PendingCameraShake = MathF.Max(PendingCameraShake, 4.0f);
        HitStopTimer = MathF.Max(HitStopTimer, 0.045f);
        SetMimorMessage("M.I.M.I.R.: Wiazki zerwane! Vektor odsloniety na 5 sekund — atakuj teraz!", 4.5f);
        PendingVfx.Add(new VfxEvent(VfxKind.ReactionBurst, bossCenter, bossCenter, Color.OrangeRed, 36f, "AUTOPILOT!"));
    }

    private void OnBossStaggered(PuppeteerBoss boss)
    {
        PendingCameraShake = MathF.Max(PendingCameraShake, 5.5f);
        HitStopTimer = MathF.Max(HitStopTimer, 0.07f);
        SetMimorMessage("M.I.M.I.R.: ZWARCIE! Systemy Vektora ogluszone. Dobra robota, Hanka.", 4.5f);
        PendingVfx.Add(new VfxEvent(VfxKind.EmpDetonation, boss.Center, boss.Center, Color.Yellow, 52f, "ZWARCIE!"));
    }

    private void EvaluateOutcome()
    {
        if (!IsVictory && Boss is { IsAlive: false } && Omniks.All(o => !o.IsAlive))
        {
            IsVictory = true;
            foreach (HeroEntity hero in Heroes)
            {
                if (hero.IsDowned)
                {
                    hero.Revive(0.50f);
                }
            }

            SetMimorMessage("M.I.M.I.R.: Vektor zneutralizowany. Zbierzcie rdzenie przed powrotem na Svalbard.", 8.0f);
        }
        else if (!IsDefeat && Heroes.Count > 0 && Heroes.All(h => h.IsDowned))
        {
            IsDefeat = true;
            SetMimorMessage("M.I.M.I.R.: Cala druzyna padla. Rozgrzewam komore klonujaca. Znowu.", 8.0f);
        }
    }
}
