using Gifteds.Core.Combat;
using Gifteds.Core.Common;
using Gifteds.Core.Entities;
using Gifteds.Core.Input;
using Gifteds.Core.World;
using Microsoft.Xna.Framework;
using Xunit;

namespace Gifteds.Tests;

public sealed class CombatAndBossTests
{
    private sealed class ScriptedInputProvider : IInputProvider
    {
        private readonly Dictionary<int, PlayerInputState> _states = new();

        public int ActivePlayerCount { get; set; } = 2;

        public void SetState(int playerIndex, PlayerInputState state) => _states[playerIndex] = state;

        public PlayerInputState GetState(int playerIndex) =>
            _states.TryGetValue(playerIndex, out PlayerInputState state) ? state : PlayerInputState.Empty;

        public void Update() { }
    }

    [Theory]
    [InlineData(ElementType.Water, ElementType.Fire, ReactionType.DenseSteam)]
    [InlineData(ElementType.Earth, ElementType.Air, ReactionType.Sandstorm)]
    [InlineData(ElementType.Fire, ElementType.Air, ReactionType.FireSquall)]
    [InlineData(ElementType.Water, ElementType.Earth, ReactionType.Mud)]
    [InlineData(ElementType.Electricity, ElementType.Water, ReactionType.Electrolysis)]
    [InlineData(ElementType.Electricity, ElementType.Fire, ReactionType.ThermalOverload)]
    [InlineData(ElementType.Electricity, ElementType.Air, ReactionType.FaradayCage)]
    public void ElementalStatus_ResolvesAllSevenGddReactions(
        ElementType first,
        ElementType second,
        ReactionType expected)
    {
        var status = new ElementalStatus();

        ReactionResult firstResult = status.ApplyElement(first);
        Assert.False(firstResult.IsTriggered);
        Assert.Equal(first, status.ActiveElement);

        ReactionResult secondResult = status.ApplyElement(second);
        Assert.True(secondResult.IsTriggered);
        Assert.Equal(expected, secondResult.Reaction);
        Assert.Equal(ElementType.None, status.ActiveElement);
    }

    [Fact]
    public void ElementalStatus_ElectrolysisDenseSteamThermalOverload_HaveExpectedEffects()
    {
        var steamStatus = new ElementalStatus();
        steamStatus.ApplyElement(ElementType.Water);
        ReactionResult steam = steamStatus.ApplyElement(ElementType.Fire);
        Assert.Equal(ReactionType.DenseSteam, steam.Reaction);
        Assert.True(steam.BlindDuration > 0f);
        Assert.True(steamStatus.IsBlinded);

        var electrolysisStatus = new ElementalStatus();
        electrolysisStatus.ApplyElement(ElementType.Electricity);
        ReactionResult electrolysis = electrolysisStatus.ApplyElement(ElementType.Water);
        Assert.Equal(ReactionType.Electrolysis, electrolysis.Reaction);
        Assert.True(electrolysis.AoeRadius >= 90f);
        Assert.True(electrolysis.StunDuration >= 1.5f);

        var thermalStatus = new ElementalStatus();
        thermalStatus.ApplyElement(ElementType.Electricity);
        ReactionResult thermal = thermalStatus.ApplyElement(ElementType.Fire);
        Assert.Equal(ReactionType.ThermalOverload, thermal.Reaction);
        Assert.Equal(1.0f, thermal.ArmorShredFactor);
        Assert.True(thermalStatus.IsArmorShredded);
    }

    [Fact]
    public void KaelHydroSlash_CutsPuppeteerTether_AndTriggersAutopilotPhase()
    {
        TileMap map = TileMap.CreateFallbackArena();
        var session = new GameSession(map, initialPlayerCount: 2);

        PuppeteerBoss? boss = session.Boss;
        Assert.NotNull(boss);
        Assert.NotEmpty(boss.Tethers);
        Assert.Equal(OmnikMode.Connected, boss.Phase);

        // Position Kael in front of the first tether midpoint and fire Hydro-Cięcie
        HeroEntity kael = session.Heroes[0];
        Assert.Equal(HeroId.Kael, kael.HeroId);

        Tether firstTether = boss.Tethers[0];
        Vector2 midpoint = firstTether.GetMidpoint(boss.Center);
        kael.TeleportTo(midpoint + new Vector2(-28f, -12f));
        kael.Body.FacingRight = true;

        var input = new ScriptedInputProvider { ActivePlayerCount = 2 };
        input.SetState(0, PlayerInputState.Empty with { PrimaryAttackPressed = true });
        session.Update(input, GameConstants.FixedDeltaTime);

        // Clear pressed input and step simulation so projectile crosses tether midpoint
        input.SetState(0, PlayerInputState.Empty);
        for (int i = 0; i < 20; i++)
        {
            session.Update(input, GameConstants.FixedDeltaTime);
        }

        Assert.False(firstTether.IsActive);
        Assert.Equal(OmnikMode.Autopilot, firstTether.Target.Mode);

        // Severing all remaining tethers switches Vektor to Phase 2 Autopilot
        boss.SeverAllTethers();
        Assert.Equal(OmnikMode.Autopilot, boss.Phase);
        Assert.True(boss.IsExposed);
        Assert.True(boss.AutopilotTimer > 0f);
    }

    [Fact]
    public void VoltDrainAndEmpLoop_HealsChargesBuildsBossStaggerAndDetonates()
    {
        TileMap map = TileMap.CreateFallbackArena();
        var session = new GameSession(map, initialPlayerCount: 2);

        HeroEntity kael = session.Heroes[0];
        HeroEntity volt = session.Heroes[1];
        Assert.Equal(HeroId.Volt, volt.HeroId);

        PuppeteerBoss? boss = session.Boss;
        Assert.NotNull(boss);

        // Place Volt within drain range of Vektor and Kael near Volt for co-op MP borrow
        Assert.True(volt.TakeDamage(30f));
        volt.TeleportTo(boss.Position + new Vector2(28f, 0f));
        kael.TeleportTo(volt.Position + new Vector2(20f, 0f));
        volt.ConsumeMp(40f);

        float hpBefore = volt.Hp;
        float mpBefore = volt.Mp;
        float ultBefore = volt.UltimateCharge;

        var input = new ScriptedInputProvider { ActivePlayerCount = 2 };
        input.SetState(1, PlayerInputState.Empty with { PrimaryAttackHeld = true });

        for (int i = 0; i < 30; i++)
        {
            session.Update(input, GameConstants.FixedDeltaTime);
        }

        Assert.True(volt.Hp > hpBefore, "Volt Drain Beam should heal Volt.");
        Assert.True(volt.Mp > mpBefore, "Volt Drain Beam should charge Volt's MP.");
        Assert.True(volt.UltimateCharge > ultBefore, "Volt Drain Beam should build Ultimate charge.");
        Assert.True(boss.Stagger > 0f || boss.IsStunned, "Volt Drain Beam should build Boss Stagger.");

        // Trigger Volt's 2-phase Ultimate EMP
        volt.AddUltimateCharge(100f);
        float kaelMpBefore = kael.Mp;
        input.SetState(1, PlayerInputState.Empty with { UltimatePressed = true });
        session.Update(input, GameConstants.FixedDeltaTime);
        Assert.True(volt.IsChargingEmp);

        // Step past the 1.5s Phase 1 charge
        input.SetState(1, PlayerInputState.Empty);
        for (int i = 0; i < 100; i++)
        {
            session.Update(input, GameConstants.FixedDeltaTime);
        }

        Assert.False(volt.IsChargingEmp);
        Assert.True(kael.Mp < kaelMpBefore, "Volt EMP Phase 1 should borrow 15% MP from nearby co-op ally.");
        Assert.Equal(OmnikMode.Autopilot, boss.Phase);
        Assert.All(boss.Tethers, t => Assert.False(t.IsActive));
    }

    [Fact]
    public void Magma_SpawnsAsFireHero_BuildsThermalPressureAndGlassCannonRisk()
    {
        TileMap map = TileMap.CreatePracticeArena();
        var session = new GameSession(map, initialPlayerCount: 1, isPractice: true, primaryHero: HeroId.Magma);
        var input = new ScriptedInputProvider { ActivePlayerCount = 1 };

        Assert.Single(session.Heroes);
        HeroEntity magma = session.Heroes[0];
        Assert.Equal(HeroId.Magma, magma.HeroId);
        Assert.Equal(ElementType.Fire, magma.Element);

        // Primary Fireball (Ognista Iskra) builds Thermal Pressure
        input.SetState(0, PlayerInputState.Empty with { PrimaryAttackPressed = true });
        session.Update(input, GameConstants.FixedDeltaTime);
        Assert.Contains(session.Projectiles, p => p.IsPlayerOwned && p.Element == ElementType.Fire);
        Assert.True(magma.ThermalPressure > 0f);
        Assert.True(magma.DamageMultiplier > 1f);

        // Burning Dash Trail (Zaplon / Zryw Zaru)
        input.SetState(0, PlayerInputState.Empty with { DashPressed = true, MoveX = 1f });
        session.Update(input, GameConstants.FixedDeltaTime);
        Assert.Contains(session.Hazards, h => h.Element == ElementType.Fire);

        // Step past dash i-frames, then verify Overheated glass-cannon risk (+25% incoming damage)
        input.SetState(0, PlayerInputState.Empty);
        for (int i = 0; i < 20; i++)
        {
            session.Update(input, GameConstants.FixedDeltaTime);
        }

        magma.AddThermalPressure(100f);
        Assert.True(magma.IsOverheated);
        float hpBefore = magma.Hp;
        Assert.True(magma.TakeDamage(20f));
        Assert.Equal(hpBefore - 25f, magma.Hp, precision: 2);
    }
}
