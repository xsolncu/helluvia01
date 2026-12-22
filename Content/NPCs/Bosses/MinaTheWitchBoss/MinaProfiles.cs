#nullable enable
using System;
using Microsoft.Xna.Framework;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

/// <summary>
/// Баланс, пороги фаз и тайминги MinaTheWitchBoss.
/// Главная фишка — непредсказуемые цепочки резких рывков, одиночные рывки на КД
/// и внезапный удар с резким телеграфом.
/// </summary>
public sealed record MinaBalanceProfile
{
    public int BaseMaxLife { get; init; } = 280_000;
    public int BaseDefense { get; init; } = 38;
    public int BaseContactDamage { get; init; } = 0;
    public int BasePalmStrikeDamage { get; init; } = 145;
    public int BaseProjectileDamage { get; init; } = 105;

    public int BaseStrikeReactionTicks { get; init; } = 14;
    public float FeintRingMinDistancePx { get; init; } = 420f;
    public float FeintRingMaxDistancePx { get; init; } = 560f;
    public int FeintDashDurationTicks { get; init; } = 11;
    public float StrikeMinSpeed { get; init; } = 30f;
    public float StrikeMaxSpeed { get; init; } = 46f;
    public int StrikeOvershootTicks { get; init; } = 7;

    public int IdleSnapCooldownMinTicks { get; init; } = 42;
    public int IdleSnapCooldownMaxTicks { get; init; } = 68;

    public float WardDamageMultiplier { get; init; } = 0.40f;
    public int BaseWardRebuildTicks { get; init; } = 1080;

    public float Phase2HealthRatio { get; init; } = 0.75f;
    public float Phase3HealthRatio { get; init; } = 0.40f;
    public float Phase25HealthRatio { get; init; } = 0.35f;
    public float DesperateHealthRatio { get; init; } = 0.15f;

    public int IntroDurationTicks { get; init; } = 190;
    public int MeditationHellDurationTicks { get; init; } = 420;
    public int MiniMeditationTicks { get; init; } = 210;
    public int Phase25SchismTicks { get; init; } = 340;
    public int DesperateDurationTicks { get; init; } = 960;
    public int TrueApotheosisTicks { get; init; } = 480;

    public static MinaBalanceProfile Default { get; } = new();
}

public sealed record MinaOrbScaleProfile
{
    public int OrbCount { get; init; }
    public float HealthMultiplier { get; init; }
    public float ProjectileSpeedMultiplier { get; init; }
    public float CooldownMultiplier { get; init; }
    public int AmuletWardCount { get; init; }
    public int SparkFanCount { get; init; }
    public int WardRebuildTicks { get; init; }

    public bool UnlocksAxiomPrismNodes { get; init; }
    public bool UnlocksOmegaSawblades { get; init; }
    public bool UnlocksAxiomSchism { get; init; }
    public bool UnlocksRecursiveSplit { get; init; }
    public bool UnlocksSampoApotheosis { get; init; }

    public int StrikeReactionTicks => OrbCount switch
    {
        <= 2 => 15,
        <= 7 => 14,
        _ => 13
    };

    public float MeditationHazardDensity => MathHelper.Lerp(1.00f, 1.70f, Math.Clamp(OrbCount / 12f, 0f, 1f));

    public static MinaOrbScaleProfile FromOrbCount(int orbCount)
    {
        int orbs = Math.Max(0, orbCount);

        float hpMult = orbs switch
        {
            0 => 1.00f,
            <= 3 => 1.00f + orbs * 0.10f,
            <= 7 => 1.30f + (orbs - 3) * 0.13f,
            <= 10 => 1.82f + (orbs - 7) * 0.14f,
            _ => 2.55f
        };

        float speedMult = orbs switch
        {
            0 => 1.00f,
            <= 3 => 1.05f,
            <= 7 => 1.10f,
            <= 10 => 1.15f,
            _ => 1.20f
        };

        float cdMult = orbs switch
        {
            0 => 1.00f,
            <= 3 => 0.95f,
            <= 7 => 0.88f,
            <= 10 => 0.82f,
            _ => 0.76f
        };

        return new MinaOrbScaleProfile
        {
            OrbCount = orbs,
            HealthMultiplier = hpMult,
            ProjectileSpeedMultiplier = speedMult,
            CooldownMultiplier = cdMult,
            AmuletWardCount = 3,
            SparkFanCount = 6 + Math.Min(orbs, 12) / 2,
            WardRebuildTicks = orbs >= 8 ? 840 : 1080,
            UnlocksAxiomPrismNodes = orbs >= 2,
            UnlocksOmegaSawblades = orbs >= 4,
            UnlocksAxiomSchism = orbs >= 6,
            UnlocksRecursiveSplit = orbs >= 8,
            UnlocksSampoApotheosis = orbs >= 11
        };
    }
}

public readonly record struct MinaFrameAnchors(
    float EyeMidX,
    float EyeMidY,
    float EyeHalfSpreadX,
    float AmuletX,
    float AmuletY
);

public sealed record MinaVisualProfile
{
    public bool UseGrid4x4 { get; init; } = true;
    public int GridColumns { get; init; } = 4;
    public int GridRows { get; init; } = 4;

    public bool AutoFitTargetHeight { get; init; } = true;
    public float TargetWorldHeightPx { get; init; } = 128f;
    public float FixedDrawScale { get; init; } = 1.6f;

    public Vector2 StrikePalmNormalized { get; init; } = new(0.14f, 0.53f);

    public MinaFrameAnchors[] FrameAnchors { get; init; } =
    [
        // Ряд 0: Hover (0..3)
        new(0.445f, 0.385f, 0.044f, 0.460f, 0.615f),
        new(0.475f, 0.390f, 0.044f, 0.470f, 0.620f),
        new(0.475f, 0.390f, 0.044f, 0.470f, 0.620f),
        new(0.475f, 0.390f, 0.044f, 0.470f, 0.620f),

        // Ряд 1: SnapDash (4..7)
        new(0.445f, 0.435f, 0.044f, 0.470f, 0.640f),
        new(0.405f, 0.445f, 0.044f, 0.455f, 0.665f),
        new(0.345f, 0.545f, 0.042f, 0.465f, 0.710f),
        new(0.485f, 0.425f, 0.044f, 0.470f, 0.630f),

        // Ряд 2: PalmStrike (8..11)
        new(0.445f, 0.435f, 0.044f, 0.480f, 0.640f),
        new(0.425f, 0.445f, 0.044f, 0.475f, 0.655f),
        new(0.435f, 0.435f, 0.044f, 0.485f, 0.640f),
        new(0.465f, 0.425f, 0.044f, 0.480f, 0.630f),

        // Ряд 3: Meditation (12..15)
        new(0.465f, 0.445f, 0.044f, 0.470f, 0.690f),
        new(0.465f, 0.445f, 0.044f, 0.480f, 0.675f),
        new(0.465f, 0.445f, 0.044f, 0.480f, 0.680f),
        new(0.465f, 0.445f, 0.044f, 0.480f, 0.680f)
    ];

    public EffectDrawing.MinaBossPalette Palette { get; init; } = EffectDrawing.MinaBossPalette.Default;

    public static MinaVisualProfile Default { get; } = new();
}

public sealed record MinaCovenantState
{
    public bool HasXaephsMirror { get; init; }
    public bool HasLucifashCarnage { get; init; }
    public bool HasHereticOrFourfold { get; init; }
    public bool HasAngelicPerk { get; init; }
    public bool HasGlassCannon { get; init; }
    public string? DetectedNoitaPerk { get; init; }
}
