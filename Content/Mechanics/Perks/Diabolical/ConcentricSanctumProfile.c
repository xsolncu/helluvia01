#nullable enable
using Microsoft.Xna.Framework;
using Terraria.Audio;
using Terraria.ID;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed record OccultRingTierProfile(
        float RadiusPx,
        float DepthParallax,        // 0.24f = глубокий слой, 0.02f = почти в плоскости камеры
        float RotationSpeed,
        int PerimeterGlyphCount,
        float GlyphScale,
        float RadialRaysDiameter,
        float RadialRaysIntensity,
        float RadialRayDensity,
        bool IncludePentagram,
        float MinAlpha,
        float MaxAlpha,
        Color DarkColor,
        Color PrimaryColor,
        Color CoreColor
    );

    public sealed record ConcentricSanctumProfile(
        OccultRingTierProfile[] Tiers,

        // Зарядка от нанесённого урона
        int MinChargeDamagePerRing = 450,
        float WeaponDamageChargeFactor = 26f,
        float OverchargeCarryRatio = 0.85f,
        float DecayDelaySeconds = 4.5f,
        float DecayRatePerSecond = 0.14f,

        // Детонация по хоткею
        float MinPartialFirstRingToDetonate = 0.60f,
        int DetonationCooldownTicks = 240,
        float DetonationDamageMultiplier = 6.5f,
        float ThirdRingBonusMultiplier = 1.45f,
        float ArmorPenetrationFraction = 0.50f,
        float KnockbackForce = 14f,
        float BloodCostPerRingRatio = 0.07f,

        // Защитная реакция при полных 3/3 кольцах
        bool EnableFullChargeMartyrWard = true,
        float MartyrWardTriggerHpRatio = 0.25f,
        float MartyrWardDamageReduction = 0.65f,

        // Пост-обработка и вспышки
        float RingCompleteFisheyeStrength = 0.48f,
        float RingCompleteFlashAlpha = 0.22f,
        float DetonateFisheyeStrength = 1.15f,
        float DetonateWarpStrength = 0.85f,
        float DetonateFlashAlpha = 0.46f,
        float DetonateShakeStrength = 11f,
        int DetonateShakeFrames = 24,
        SoundStyle? RingCompleteSound = null,
        SoundStyle? DetonateSound = null
    )
    {
        public static readonly ConcentricSanctumProfile Default = new(
            Tiers: new[]
            {
                // 1-й круг: 500px, глубокий фон (высокий параллакс)
                new OccultRingTierProfile(
                    RadiusPx: 500f,
                    DepthParallax: 0.24f,
                    RotationSpeed: 0.34f,
                    PerimeterGlyphCount: 8,
                    GlyphScale: 0.85f,
                    RadialRaysDiameter: 420f,
                    RadialRaysIntensity: 0.40f,
                    RadialRayDensity: 0.85f,
                    IncludePentagram: false,
                    MinAlpha: 0.14f,
                    MaxAlpha: 0.84f,
                    DarkColor: new Color(16, 2, 6),
                    PrimaryColor: new Color(210, 22, 52),
                    CoreColor: new Color(255, 165, 175)
                ),
                // 2-й круг: 800px, средний слой, обратное вращение
                new OccultRingTierProfile(
                    RadiusPx: 800f,
                    DepthParallax: 0.11f,
                    RotationSpeed: -0.24f,
                    PerimeterGlyphCount: 12,
                    GlyphScale: 1.05f,
                    RadialRaysDiameter: 680f,
                    RadialRaysIntensity: 0.52f,
                    RadialRayDensity: 1.05f,
                    IncludePentagram: false,
                    MinAlpha: 0.16f,
                    MaxAlpha: 0.90f,
                    DarkColor: new Color(22, 3, 8),
                    PrimaryColor: new Color(238, 54, 42),
                    CoreColor: new Color(255, 208, 155)
                ),
                // 3-й круг: 1280px (на весь экран), почти у линзы камеры, с пентаграммой при полной зарядке
                new OccultRingTierProfile(
                    RadiusPx: 1280f,
                    DepthParallax: 0.02f,
                    RotationSpeed: 0.16f,
                    PerimeterGlyphCount: 16,
                    GlyphScale: 1.25f,
                    RadialRaysDiameter: 1060f,
                    RadialRaysIntensity: 0.64f,
                    RadialRayDensity: 1.25f,
                    IncludePentagram: true,
                    MinAlpha: 0.18f,
                    MaxAlpha: 0.95f,
                    DarkColor: new Color(28, 6, 8),
                    PrimaryColor: new Color(255, 128, 38),
                    CoreColor: new Color(255, 245, 205)
                )
            },
            RingCompleteSound: SoundID.Item74 with { Pitch = -0.15f, Volume = 0.72f },
            DetonateSound: SoundID.Item119 with { Pitch = -0.35f, Volume = 1.0f }
        );
    }
}