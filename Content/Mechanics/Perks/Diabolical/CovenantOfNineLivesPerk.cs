#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Microsoft.Xna.Framework;
using Terraria;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class CovenantOfNineLivesPerk : PerkDefinition
    {
        // =====================================================================
        // НАСТРОЙКИ БАЛАНСА И ТАЙМИНГОВ
        // =====================================================================

        public const int MaxLives = 9;
        public const int HurtIFrames = 32;                      // Минимальные i-frames (~0.36 сек), чтобы 1 лазер не снёс все 9 жизней разом
        public const float ProjectileClearRadiusOnHit = 55f;   // Стирает плотный рой снарядов в упор при потере жизни

        // Восстановление жизней
        public const int OutOfCombatRegenTicks = 9 * 60;        // 9 сек вне боя (и без активного босса) -> +1 жизнь
        public const int MaxBossStarsPerFight = 3;              // Максимум 3 скрытые звезды за один боссфайт
        public const int BossStarRespawnDelayTicks = 12 * 60;    // Задержка перед появлением следующей звезды после потери жизни
        public const float BossStarMinOffscreenPx = 200f;       // Дистанция за краем экрана: от +200px
        public const float BossStarMaxOffscreenPx = 500f;       // до +500px
        public const float BossStarPickupRadiusPx = 46f;
        public const float BossStarRevealRadiusPx = 240f;       // На какой дистанции звезда начинает проявляться визуально
        public const float BossStarSonarRadiusPx = 980f;        // Радиус слышимости нарастающего пульса звезды

        // Последний выдох (на 1-й жизни)
        public const int LastStandDurationTicks = 9 * 60;       // 9 секунд полных пиковых баффов при входе в 1-ю жизнь

        // Таблица статов по количеству оставшихся жизней (индекс = lives: 1..9)
        // 9..6 — сильные баффы; 5 — перелом в лёгкий дебафф; 4..1 — нарастающий штраф (кроме 9 сек Последнего выдоха)
        public static readonly float[] DamageBonusByLives =
        {
            0f,
            -0.34f, // 1 жизнь (после окончания 9 сек Последнего выдоха)
            -0.26f, // 2 жизни
            -0.18f, // 3 жизни
            -0.10f, // 4 жизни
            -0.04f, // 5 жизни (переломный порог — уже небольшой дебафф)
            +0.08f, // 6 жизней
            +0.16f, // 7 жизней
            +0.24f, // 8 жизней
            +0.32f  // 9 жизней (пик)
        };

        public static readonly float[] CritBonusByLives =
        {
            0f,
            -24f,   // 1 жизнь (после Последнего выдоха)
            -18f,   // 2 жизни
            -12f,   // 3 жизни
            -6f,    // 4 жизни
            -3f,    // 5 жизней
            +6f,    // 6 жизней
            +12f,   // 7 жизней
            +18f,   // 8 жизней
            +24f    // 9 жизней
        };

        public static readonly float[] SpeedBonusByLives =
        {
            0f,
            -0.18f, // 1 жизнь (после Последнего выдоха)
            -0.14f, // 2 жизни
            -0.10f, // 3 жизни
            -0.06f, // 4 жизни
            -0.03f, // 5 жизней
            +0.05f, // 6 жизней
            +0.10f, // 7 жизней
            +0.15f, // 8 жизней
            +0.20f  // 9 жизней
        };
        public readonly record struct NineLivesVisualTier(
            float FogDensity,
            float FogClearRadius,
            float GlowDarksIntensity,
            float EdgeRaysIntensity,
            float ReverseFisheye,
            float MotionBlur,
            PeriodicGlitchProfile Glitch
        );

        // Настройка визуал-платы и периодических глитчей по количеству оставшихся жизней (индекс = lives: 1..9)
        public static readonly NineLivesVisualTier[] VisualTiersByLives =
        {
            default,
            // 1 жизнь: полный чёрный туман (разгоняется стуками сердца), PixelSort каждые 2.0с на 20 тиков, ЧБ + Shake каждые 2-5с
            new(
                FogDensity: 1.96f,
                FogClearRadius: 0.09f,
                GlowDarksIntensity: 0.88f,
                EdgeRaysIntensity: 0.62f,
                ReverseFisheye: -0.44f,
                MotionBlur: 1.65f,
                Glitch: new PeriodicGlitchProfile(
                    PixelSortIntervalTicks: 50,
                    PixelSortDurationTicks: 30,
                    PixelSortPeakIntensity: 1.00f,
                    PixelSortPeakStreak: 0.36f,
                    BwJoltMinTicks: 120,
                    BwJoltMaxTicks: 400,
                    BwIntensity: 1.00f,
                    BwContrast: 5.2f,
                    BwFlashBoost: 0.45f,
                    CameraShakeStrength: 16.5f
                )
            ),
            // 2 жизни: почти полная слепота, PixelSort каждые 2.4с на 18 тиков, ЧБ + Shake каждые 2.5-5.2с
            new(
                FogDensity: 0.89f,
                FogClearRadius: 0.21f,
                GlowDarksIntensity: 0.68f,
                EdgeRaysIntensity: 0.52f,
                ReverseFisheye: -0.37f,
                MotionBlur: 1.40f,
                Glitch: new PeriodicGlitchProfile(
                    PixelSortIntervalTicks: 80,
                    PixelSortDurationTicks: 18,
                    PixelSortPeakIntensity: 0.84f,
                    PixelSortPeakStreak: 0.30f,
                    BwJoltMinTicks: 150,
                    BwJoltMaxTicks: 312,
                    BwIntensity: 0.85f,
                    BwContrast: 4.5f,
                    BwFlashBoost: 0.18f,
                    CameraShakeStrength: 10.5f
                )
            ),
            // 3 жизни: очень тяжело, PixelSort каждые 3.0с на 16 тиков, ЧБ + Shake каждые 3.2-6.0с
            new(
                FogDensity: 0.82f,
                FogClearRadius: 0.31f,
                GlowDarksIntensity: 0.56f,
                EdgeRaysIntensity: 0.42f,
                ReverseFisheye: -0.30f,
                MotionBlur: 1.15f,
                Glitch: new PeriodicGlitchProfile(
                    PixelSortIntervalTicks: 110,
                    PixelSortDurationTicks: 21,
                    PixelSortPeakIntensity: 0.76f,
                    PixelSortPeakStreak: 0.24f,
                    BwJoltMinTicks: 192,
                    BwJoltMaxTicks: 360,
                    BwIntensity: 0.68f,
                    BwContrast: 3.8f,
                    BwFlashBoost: 0.12f,
                    CameraShakeStrength: 8.0f
                )
            ),
            // 4 жизни: заметное давление, редкие срывы раз в 4с
            new(
                FogDensity: 0.70f,
                FogClearRadius: 0.40f,
                GlowDarksIntensity: 0.42f,
                EdgeRaysIntensity: 0.30f,
                ReverseFisheye: -0.22f,
                MotionBlur: 0.85f,
                Glitch: new PeriodicGlitchProfile(
                    PixelSortIntervalTicks: 240,
                    PixelSortDurationTicks: 14,
                    PixelSortPeakIntensity: 0.46f,
                    PixelSortPeakStreak: 0.18f,
                    BwJoltMinTicks: 260,
                    BwJoltMaxTicks: 440,
                    BwIntensity: 0.48f,
                    BwContrast: 3.0f,
                    BwFlashBoost: 0.06f,
                    CameraShakeStrength: 5.5f
                )
            ),
            // 5 жизней: переломный порог — появляются первые лёгкие сбои
            new(
                FogDensity: 0.56f,
                FogClearRadius: 0.50f,
                GlowDarksIntensity: 0.28f,
                EdgeRaysIntensity: 0.20f,
                ReverseFisheye: -0.15f,
                MotionBlur: 0.55f,
                Glitch: new PeriodicGlitchProfile(
                    PixelSortIntervalTicks: 320,
                    PixelSortDurationTicks: 11,
                    PixelSortPeakIntensity: 0.30f,
                    PixelSortPeakStreak: 0.12f,
                    BwJoltMinTicks: 360,
                    BwJoltMaxTicks: 540,
                    BwIntensity: 0.32f,
                    BwContrast: 2.4f,
                    BwFlashBoost: 0.02f,
                    CameraShakeStrength: 3.5f
                )
            ),
            // 6..9 жизней: чистый обзор без глитчей
            new(0.40f, 0.64f, 0.18f, 0.12f, -0.09f, 0.30f, PeriodicGlitchProfile.None),
            new(0.24f, 0.72f, 0.10f, 0.06f, -0.04f, 0.15f, PeriodicGlitchProfile.None),
            new(0.00f, 0.80f, 0.00f, 0.00f,  0.00f, 0.00f, PeriodicGlitchProfile.None),
            new(0.00f, 0.80f, 0.00f, 0.00f,  0.00f, 0.00f, PeriodicGlitchProfile.None)
        };

        // =====================================================================

        public override string DisplayName => "Covenant of Nine Lives";
        public override PerkRarity Rarity => PerkRarity.Diabolical;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Grants 9 fragile star-lives; at full strength you gain +32% damage, +24% crit chance, and +20% speed",
            "Restores 1 broken star ray every 9s out of combat (when no boss is active), or by locating up to 3 hidden astral stars off-screen during boss fights",
            "Last Breath: Entering your final life restores peak stat buffs for 9 seconds"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Maximum life is locked to 1 HP and invulnerability frames are reduced to a minimum; any hit shatters 1 star ray",
            "Each lost life degrades your stats (turning into penalties at 5 lives and below) and progressively blinds your screen",
            "At 1–3 lives, severe tunnel vision and stat decay make survival nearly impossible (visual toll remains active during Last Breath)"
        };

        public override string FlavorQuote => "\"Nine points of stolen starlight—each betrayal leaves you blind in the dark.\"";

        public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
        {
            if (stacks <= 0 || !player.TryGetModPlayer(out CovenantOfNineLivesPlayer cp))
                return ScreenDistortionProfile.None;

            int lost = Math.Clamp(MaxLives - cp.Lives, 0, MaxLives - 1);
            if (lost <= 0)
                return ScreenDistortionProfile.None;

            float t = lost / (float)(MaxLives - 1);
            float curve = MathF.Pow(t, 1.55f);

            return new ScreenDistortionProfile(
                Desaturate: MathHelper.Lerp(0.03f, 0.65f, curve)
            );
        }

        public override void PreviewVisual(Player player, int nextRank)
        {
            CovenantOfNineLivesVisualSystem.TriggerPreviewVisual(player);
        }

        public override void OnHitEnemy(Player player, NPC target, in NPC.HitInfo hit, int damageDone, int stacks)
        {
            if (damageDone <= 0 || target.CountsAsACritter || target.immortal)
                return;

            if (player.TryGetModPlayer(out CovenantOfNineLivesPlayer cp))
                cp.NotifyCombatActivity();
        }
    }
}