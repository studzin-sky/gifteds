using Gifteds.Core.Common;

namespace Gifteds.Core.Combat;

public readonly record struct ReactionResult(
    ReactionType Reaction,
    float BonusDamage,
    float StunDuration,
    float SlowFactor,
    float SlowDuration,
    float BlindDuration,
    float ArmorShredFactor,
    float TeamMpRestore,
    float AoeRadius,
    string Label)
{
    public static ReactionResult Empty => new(
        ReactionType.None,
        0f,
        0f,
        0f,
        0f,
        0f,
        0f,
        0f,
        0f,
        string.Empty);

    public bool IsTriggered => Reaction != ReactionType.None;
}

public sealed class ElementalStatus
{
    public ElementType ActiveElement { get; private set; } = ElementType.None;
    public float RemainingSeconds { get; private set; }
    public ReactionType LastReaction { get; private set; } = ReactionType.None;
    public float BlindTimer { get; private set; }
    public float SlowTimer { get; private set; }
    public float SlowFactor { get; private set; }
    public float ArmorShredTimer { get; private set; }
    public float ArmorShredFactor { get; private set; }

    public bool IsBlinded => BlindTimer > 0f;
    public bool IsArmorShredded => ArmorShredTimer > 0f;
    public float SpeedMultiplier => SlowTimer > 0f ? Math.Clamp(1f - SlowFactor, 0.2f, 1f) : 1f;

    public void Update(float dt)
    {
        if (dt <= 0f)
        {
            return;
        }

        if (RemainingSeconds > 0f)
        {
            RemainingSeconds -= dt;
            if (RemainingSeconds <= 0f)
            {
                RemainingSeconds = 0f;
                ActiveElement = ElementType.None;
            }
        }

        if (BlindTimer > 0f)
        {
            BlindTimer = MathF.Max(0f, BlindTimer - dt);
        }

        if (SlowTimer > 0f)
        {
            SlowTimer -= dt;
            if (SlowTimer <= 0f)
            {
                SlowTimer = 0f;
                SlowFactor = 0f;
            }
        }

        if (ArmorShredTimer > 0f)
        {
            ArmorShredTimer -= dt;
            if (ArmorShredTimer <= 0f)
            {
                ArmorShredTimer = 0f;
                ArmorShredFactor = 0f;
            }
        }
    }

    public void ApplySlow(float factor, float duration)
    {
        if (factor <= 0f || duration <= 0f)
        {
            return;
        }

        SlowFactor = MathF.Max(SlowFactor, Math.Clamp(factor, 0f, 0.8f));
        SlowTimer = MathF.Max(SlowTimer, duration);
    }

    public void ApplyBlind(float duration)
    {
        if (duration > 0f)
        {
            BlindTimer = MathF.Max(BlindTimer, duration);
        }
    }

    public void ApplyArmorShred(float factor, float duration)
    {
        if (factor <= 0f || duration <= 0f)
        {
            return;
        }

        ArmorShredFactor = MathF.Max(ArmorShredFactor, Math.Clamp(factor, 0f, 1f));
        ArmorShredTimer = MathF.Max(ArmorShredTimer, duration);
    }

    public void Clear()
    {
        ActiveElement = ElementType.None;
        RemainingSeconds = 0f;
        LastReaction = ReactionType.None;
        BlindTimer = 0f;
        SlowTimer = 0f;
        SlowFactor = 0f;
        ArmorShredTimer = 0f;
        ArmorShredFactor = 0f;
    }

    public ReactionResult ApplyElement(ElementType incoming, float auraDuration = 4.5f)
    {
        if (incoming == ElementType.None)
        {
            return ReactionResult.Empty;
        }

        if (ActiveElement == ElementType.None || ActiveElement == incoming)
        {
            ActiveElement = incoming;
            RemainingSeconds = auraDuration;
            return ReactionResult.Empty;
        }

        ReactionType reaction = ResolveReaction(ActiveElement, incoming);
        if (reaction == ReactionType.None)
        {
            ActiveElement = incoming;
            RemainingSeconds = auraDuration;
            return ReactionResult.Empty;
        }

        ReactionResult result = CreateResult(reaction);

        ActiveElement = ElementType.None;
        RemainingSeconds = 0f;
        LastReaction = reaction;

        if (result.BlindDuration > 0f)
        {
            ApplyBlind(result.BlindDuration);
        }

        if (result.SlowDuration > 0f)
        {
            ApplySlow(result.SlowFactor, result.SlowDuration);
        }

        if (result.ArmorShredFactor > 0f)
        {
            ApplyArmorShred(result.ArmorShredFactor, 4.5f);
        }

        return result;
    }

    public static ReactionType ResolveReaction(ElementType first, ElementType second)
    {
        if (first == ElementType.None || second == ElementType.None || first == second)
        {
            return ReactionType.None;
        }

        return (first, second) switch
        {
            (ElementType.Water, ElementType.Fire) or (ElementType.Fire, ElementType.Water) => ReactionType.DenseSteam,
            (ElementType.Earth, ElementType.Air) or (ElementType.Air, ElementType.Earth) => ReactionType.Sandstorm,
            (ElementType.Fire, ElementType.Air) or (ElementType.Air, ElementType.Fire) => ReactionType.FireSquall,
            (ElementType.Water, ElementType.Earth) or (ElementType.Earth, ElementType.Water) => ReactionType.Mud,
            (ElementType.Electricity, ElementType.Water) or (ElementType.Water, ElementType.Electricity) => ReactionType.Electrolysis,
            (ElementType.Electricity, ElementType.Fire) or (ElementType.Fire, ElementType.Electricity) => ReactionType.ThermalOverload,
            (ElementType.Electricity, ElementType.Air) or (ElementType.Air, ElementType.Electricity) => ReactionType.FaradayCage,
            _ => ReactionType.None
        };
    }

    public static ReactionResult CreateResult(ReactionType reaction) => reaction switch
    {
        ReactionType.DenseSteam => new ReactionResult(
            ReactionType.DenseSteam,
            BonusDamage: 22f,
            StunDuration: 0f,
            SlowFactor: 0.25f,
            SlowDuration: 2.5f,
            BlindDuration: 3.0f,
            ArmorShredFactor: 0f,
            TeamMpRestore: 0f,
            AoeRadius: 56f,
            Label: "GĘSTA PARA!"),

        ReactionType.Sandstorm => new ReactionResult(
            ReactionType.Sandstorm,
            BonusDamage: 18f,
            StunDuration: 0f,
            SlowFactor: 0.20f,
            SlowDuration: 2.0f,
            BlindDuration: 1.0f,
            ArmorShredFactor: 0.65f,
            TeamMpRestore: 0f,
            AoeRadius: 52f,
            Label: "BURZA PIASKOWA!"),

        ReactionType.FireSquall => new ReactionResult(
            ReactionType.FireSquall,
            BonusDamage: 28f,
            StunDuration: 0f,
            SlowFactor: 0f,
            SlowDuration: 0f,
            BlindDuration: 0f,
            ArmorShredFactor: 0f,
            TeamMpRestore: 0f,
            AoeRadius: 72f,
            Label: "OGNISTY SZKWAŁ!"),

        ReactionType.Mud => new ReactionResult(
            ReactionType.Mud,
            BonusDamage: 12f,
            StunDuration: 0f,
            SlowFactor: 0.65f,
            SlowDuration: 4.0f,
            BlindDuration: 0f,
            ArmorShredFactor: 0f,
            TeamMpRestore: 0f,
            AoeRadius: 44f,
            Label: "BŁOTO!"),

        ReactionType.Electrolysis => new ReactionResult(
            ReactionType.Electrolysis,
            BonusDamage: 32f,
            StunDuration: 2.0f,
            SlowFactor: 0.35f,
            SlowDuration: 2.0f,
            BlindDuration: 0f,
            ArmorShredFactor: 0f,
            TeamMpRestore: 0f,
            AoeRadius: 96f,
            Label: "ELEKTROLIZA!"),

        ReactionType.ThermalOverload => new ReactionResult(
            ReactionType.ThermalOverload,
            BonusDamage: 38f,
            StunDuration: 0.6f,
            SlowFactor: 0f,
            SlowDuration: 0f,
            BlindDuration: 0f,
            ArmorShredFactor: 1.0f,
            TeamMpRestore: 0f,
            AoeRadius: 64f,
            Label: "PRZECIĄŻENIE TERMICZNE!"),

        ReactionType.FaradayCage => new ReactionResult(
            ReactionType.FaradayCage,
            BonusDamage: 20f,
            StunDuration: 1.0f,
            SlowFactor: 0.30f,
            SlowDuration: 2.0f,
            BlindDuration: 0f,
            ArmorShredFactor: 0f,
            TeamMpRestore: 25f,
            AoeRadius: 60f,
            Label: "KLATKA FARADAYA!"),

        _ => ReactionResult.Empty
    };
}
