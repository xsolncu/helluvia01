#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Terraria;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class FalseProphetsGospelPerk : PerkDefinition
    {
        // =====================================================================
        // 1. НАСТРОЙКИ ДУБЛИРОВАНИЯ СНАРЯДОВ БОССА (МИРАЖИ)
        // =====================================================================
        /// <summary>Минимальный интервал выстрелов босса до спавна фантома (каждый N-й снаряд).</summary>
        public const int SpawnEveryNthMin = 2;
        /// <summary>Максимальный интервал выстрелов босса до спавна фантома.</summary>
        public const int SpawnEveryNthMax = 3;

        /// <summary>Минимальный угловой сдвиг дубликата (в градусах).</summary>
        public const float OffsetAngleMinDeg = 5.5f;
        /// <summary>Максимальный угловой сдвиг дубликата (в градусах).</summary>
        public const float OffsetAngleMaxDeg = 12.5f;

        /// <summary>Минимальный поперечный сдвиг позиции спавна (в пикселях).</summary>
        public const float OffsetPerpMinPx = 14f;
        /// <summary>Максимальный поперечный сдвиг позиции спавна (в пикселях).</summary>
        public const float OffsetPerpMaxPx = 30f;

        /// <summary>Множитель скорости дубликата (1.0f = идентично оригиналу).</summary>
        public const float PhantomSpeedMultiplier = 1.0f;

        /// <summary>Минимальная скорость снаряда (px/тик), чтобы не дублировать неподвижные лучи/порталы.</summary>
        public const float MinVelocityToClone = 2.2f;
        /// <summary>Максимальный размер хитбокса (px), чтобы не клонировать полноэкранные лазеры.</summary>
        public const int MaxHitboxSizeToClone = 160;

        // =====================================================================
        // 2. НАСТРОЙКИ ПОГЛОЩЕНИЯ МИРАЖА (РЕГЕН И ЗАЩИТА)
        // =====================================================================
        /// <summary>Сколько формального урона наносит мираж для прока i-frames и пассивок (1 = минимум).</summary>
        public const int PhantomChipDamage = 1;
        /// <summary>Защищать ли игрока от смерти, если при касании миража у него остался 1 HP.</summary>
        public const bool PreventLethalChipDamage = true;

        /// <summary>Максимум стаков защиты от снарядов.</summary>
        public const int MaxWardStacks = 3;
        /// <summary>Снижение входящего урона от следующего снаряда за 1 стак (0.25f = 25%).</summary>
        public const float DamageReductionPerStack = 0.25f;
        /// <summary>Максимальное суммарное снижение урона (0.75f = 75%).</summary>
        public const float MaxTotalDamageReduction = 0.75f;
        /// <summary>Длительность удержания стаков защиты без попаданий (в тиках, 60 = 1 сек).</summary>
        public const int WardDurationTicks = 600;

        /// <summary>Длительность баффа регенерации при касании миража (в тиках).</summary>
        public const int RegenDurationTicks = 300;
        /// <summary>Бонус регенерации здоровья (в единицах lifeRegen Terraria: 2 = +1 HP/сек, 12 = +6 HP/сек).</summary>
        public const int RegenLifeRegenBonus = 12;

        // =====================================================================
        // 3. НАСТРОЙКИ ВЗРЫВА ПРИ ПОПАДАНИИ НАСТОЯЩЕГО СНАРЯДА
        // =====================================================================
        /// <summary>Требовать ли минимум 1 стак защиты для срабатывания взрыва.</summary>
        public const bool RequireWardStackForExplosion = true;
        /// <summary>Сбрасывать ли все стаки после детонации.</summary>
        public const bool ConsumeAllStacksOnExplosion = true;

        /// <summary>Радиус взрыва по всем врагам (в пикселях).</summary>
        public const float ExplosionRadiusPx = 500f;
        /// <summary>Множитель урона снаряда по всем целям в радиусе.</summary>
        public const float AoEDamageMultiplier = 3.0f;
        /// <summary>Умножать ли урон по площади на количество накопленных стаков (true = урон * 3 * стаки).</summary>
        public const bool ScaleAoEDamageByStacks = true;

        /// <summary>Множитель дополнительного прямого урона по самому боссу-владельцу снаряда.</summary>
        public const float BossDirectDamageMultiplier = 9.0f;
        /// <summary>Умножать ли прямой урон по боссу на количество стаков (false = фиксированные x9 сверху).</summary>
        public const bool ScaleBossDamageByStacks = false;
        /// <summary>Радиус поиска босса вокруг игрока, если у снаряда не сохранился индекс владельца.</summary>
        public const float FallbackBossSearchRadiusPx = 2400f;

        // =====================================================================
        // 4. НАСТРОЙКИ ВИЗУАЛА И ШЕЙДЕРОВ
        // =====================================================================
        public const int ExplosionVisualDurationTicks = 34;
        public const float ExplosionFisheyeStrength = 0.85f;
        public const float ExplosionWorldWarpStrength = 0.75f;
        public const float ExplosionFlashAlpha = 0.42f;
        public const int ExplosionImpactFrameTicks = 4;
        // =====================================================================

        public override string DisplayName => "False Prophet's Gospel";
        public override PerkRarity Rarity => PerkRarity.Diabolical;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Bosses fire an identical phantom duplicate every 2–3 projectiles that deals 1 chip damage but triggers invulnerability and on-hit effects",
            "Absorbing a phantom grants life regeneration and +25% projectile damage reduction (up to 3 stacks / 75%)",
            "Taking damage from a real projectile detonates your stacks in a 500 px blast (3x damage per stack to all, plus 9x to the boss)"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Boss bullet patterns become denser with visually indistinguishable phantom projectiles",
            "Taking a real hit consumes all protective stacks and triggers intense spatial distortion"
        };

        public override string FlavorQuote => "\"Receive the false nail willingly, and the true spear shall shatter its master.\"";

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 48 != 0)
                return;

            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: 0.45f, radius: 1.0f, decay: 0.12f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(
                color: new(235, 22, 54),
                peakAlpha: 0.24f,
                fadeInTicks: 2,
                fadeOutTicks: 20,
                worldCenter: player.MountedCenter
            );
        }
    }
}