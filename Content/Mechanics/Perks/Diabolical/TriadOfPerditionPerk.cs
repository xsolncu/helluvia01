#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using static helluvia01.Content.Particles.EffectDrawing;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class TriadOfPerditionPerk : PerkDefinition
    {
       // =====================================================================
        // НАСТРОЙКИ БАЛАНСА И ВИЗУАЛЬНЫХ СЛОЁВ
        // =====================================================================

        // Сбалансированная зарядка: нормализация под реальный DPS + бонус только за по-настоящему тяжёлый разовый удар
        public const int MinChargeDamagePerRing = 1400;
        public const float BaseSecondsToChargeRing = 4.2f;       // ~4.2 сек на кольцо по базовому DPS (~12.5 сек на 3/3)
        public const float HeavyHitThresholdMultiplier = 1.65f;  // Порог, выше которого удар считается тяжёлым (отсекает пули и криты пулемётов)
        public const float SingleHitBurstExponent = 0.72f;
        public const float SingleHitBurstScale = 0.42f;
        public const float MaxSingleHitBurstBonus = 2.00f;       // До +200% (итого до ×3.0 на сверхмощных одиночных ударах)
        public const float OverchargeCarryRatio = 0.85f;
        public const int ChargeHitInternalCooldownTicks = 5;
        public const float DecayDelaySeconds = 6.5f;
        public const float DecayRatePerSecond = 0.08f;

        // Цена активации каждого кольца (9% текущего HP при заполнении круга)
        public const float BloodCostOnRingActivationRatio = 0.09f;

        // Кулдауны (в тиках, 60 тиков = 1 сек) и штраф уязвимости на КД
        public const int CooldownAfterHitOnTwoRingsTicks = 6 * 60;      // 6 сек при сбитии на зарядке 3-го круга
        public const int CooldownAfterDetonationOrGuardTicks = 12 * 60; // 12 сек после детонации или обычного поглощения
        public const int CooldownAfterLethalSaveTicks = 28 * 60;        // 28 сек после спасения от летального удара
        public const float CooldownVulnerabilityMultiplier = 1.20f;     // +20% получаемого урона во время КД

        // Ультимативная детонация по хоткею (по умолчанию V)
        public const float DetonationDamageMultiplier = 7.5f;
        public const float ThirdRingUltimateMultiplier = 1.85f;
        public const float ArmorPenetrationFraction = 0.65f;
        public const float KnockbackForce = 16f;
        public const int MaxFullDamageSegmentHits = 4;                  // Защита от ваншота червей (DoG / Storm Weaver)
        public const float ExtraSegmentFalloffMultiplier = 0.25f;

        // Защитная реакция при полных 3/3 кольцах (Martyr's Ward)
        public const bool EnableFullChargeMartyrWard = true;
        public const float MartyrWardDamageReduction = 0.75f;
        public const int MartyrWardIFrames = 75;
        public const int LethalSaveIFrames = 110;

        // Длительность кинематографичной детонации сверхновой (в тиках)
        public const int SupernovaTotalTicks = 64;
        public const float DetonateShakeStrength = 19f;
        public const int DetonateShakeFrames = 36;

        // Крупные, плотные кольца, ощутимо перекрывающие обзор при зарядке (210px -> 360px -> 540px)
        // Единая чёрно-бордовая палитра концентрических колец (210px -> 360px -> 540px)
        public static readonly OccultRingTier[] Tiers =
        {
            new(
                RadiusPx: 210f,
                DepthParallax: 0.24f,
                RotationSpeed: 0.44f,
                PerimeterGlyphCount: 8,
                GlyphScale: 0.78f,
                RadialRaysDiameter: 250f,
                RadialRaysIntensity: 0.48f,
                IncludePentagram: false,
                MinAlpha: 0.26f,
                MaxAlpha: 0.92f,
                DarkColor: new Color(8, 0, 2),
                PrimaryColor: new Color(155, 12, 34),
                CoreColor: new Color(235, 75, 98)
            ),
            new(
                RadiusPx: 360f,
                DepthParallax: 0.12f,
                RotationSpeed: -0.30f,
                PerimeterGlyphCount: 10,
                GlyphScale: 0.90f,
                RadialRaysDiameter: 340f,
                RadialRaysIntensity: 0.34f,
                IncludePentagram: false,
                MinAlpha: 0.28f,
                MaxAlpha: 0.95f,
                DarkColor: new Color(10, 0, 3),
                PrimaryColor: new Color(185, 16, 42),
                CoreColor: new Color(245, 95, 118)
            ),
            new(
                RadiusPx: 540f,
                DepthParallax: 0.03f,
                RotationSpeed: 0.20f,
                PerimeterGlyphCount: 14,
                GlyphScale: 1.04f,
                RadialRaysDiameter: 460f,
                RadialRaysIntensity: 0.44f,
                IncludePentagram: true,
                MinAlpha: 0.32f,
                MaxAlpha: 0.98f,
                DarkColor: new Color(12, 0, 4),
                PrimaryColor: new Color(215, 20, 48),
                CoreColor: new Color(255, 125, 145)
            )
        };

        // =====================================================================

        public override string DisplayName => "Triad of Perdition";
        public override PerkRarity Rarity => PerkRarity.Diabolical;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Dealing damage slowly charges up to 3 massive occult rings; pressing [Detonate Occult Rings] (V) unleashes a devastating blast",
            "Reaching 3/3 rings empowers detonation into a colossal ultimate supernova (+85% damage, 65% armor pierce, guaranteed crit)",
            "At 3/3 full rings, taking heavy damage consumes the triad to absorb 75% damage and grant brief invulnerability (or prevent a lethal blow)"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Activating each ring sacrifices 9% of current life, and expanding rings heavily obscure vision around you",
            "Taking any damage resets all ring progress to 0 (if interrupted while charging the 3rd ring, triggers a 6s cooldown)",
            "While the triad is on cooldown (6s / 12s / 28s after lethal save), you take 20% increased damage"
        };

        public override string FlavorQuote => "\"Three choirs of ash—none forgive a single misstep.\"";

        public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
        {
            if (stacks <= 0 || !player.TryGetModPlayer(out TriadOfPerditionPlayer tp))
                return ScreenDistortionProfile.None;

            float totalFill = tp.TotalFillRatio;
            if (totalFill <= 0.02f)
                return ScreenDistortionProfile.None;

            return new ScreenDistortionProfile(
                Desaturate: 0.22f * totalFill,
                FocusWarp: 0.16f * totalFill,
                BlindspotIntensity: 0.42f * totalFill,
                EdgeDepth: 0.52f * totalFill
            );
        }

        public override void PreviewVisual(Player player, int nextRank)
        {
            TriadOfPerditionPerkVisualSystem.TriggerPreviewVisual(player);
        }

        public override void OnHitEnemy(Player player, NPC target, in NPC.HitInfo hit, int damageDone, int stacks)
        {
            if (damageDone <= 0 || target.CountsAsACritter || target.immortal)
                return;

            if (player.TryGetModPlayer(out TriadOfPerditionPlayer tp))
                tp.RegisterDamageDealt(damageDone, stacks);
        }

        public override void OnHurt(Player player, Player.HurtInfo info, int stacks)
        {
            if (player.TryGetModPlayer(out TriadOfPerditionPlayer tp))
                tp.HandlePlayerHurt(info);
        }
    }
}