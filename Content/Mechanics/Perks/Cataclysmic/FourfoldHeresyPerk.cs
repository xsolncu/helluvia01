#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Terraria;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class FourfoldHeresyPerk : PerkDefinition
    {
        // =====================================================================
        // 1. МАТЕМАТИКА СЛИЯНИЯ И ГАРМОНИИ (OCCULT DAMAGE POOLING)
        // =====================================================================
        /// <summary>Доля от суммы бонусов 4 классов, переходящая в OccultDamage (0.55 = штраф для моно-билдов).</summary>
        public const float PoolingConversionRatio = 0.55f;

        /// <summary>Множитель бонуса самого отстающего из 4 классов, добавляемый сверху к OccultDamage.</summary>
        public const float LowestClassHarmonyMultiplier = 1.85f;

        /// <summary>Дополнительный плоский бонус к OccultDamage за каждый класс, у которого есть хотя бы MinActiveClassBonus.</summary>
        public const float ActiveClassFlatBonus = 0.06f;
        /// <summary>Порог бонуса класса (0.15 = +15%), чтобы он считался собранным в гибрид.</summary>
        public const float MinActiveClassThreshold = 0.15f;

        // =====================================================================
        // 2. БОНУСЫ ЗА АКТИВНУЮ РОТАЦИЮ АРХЕТИПОВ В БОЮ
        // =====================================================================
        /// <summary>Длительность окна ротации (в тиках, 300 = 5 сек).</summary>
        public const int RotationWindowTicks = 300;

        /// <summary>Множитель урона при 2 активных типах оружия за последние 5 сек.</summary>
        public const float RotationMult2Classes = 1.08f;
        /// <summary>Множитель урона при 3 активных типах оружия.</summary>
        public const float RotationMult3Classes = 1.18f;
        /// <summary>Множитель урона при использовании всех 4 типов оружия.</summary>
        public const float RotationMult4Classes = 1.32f;

        // =====================================================================
        // 3. ПРОБИВАНИЕ БРОНИ И ОККУЛЬТНАЯ ДЕТОНАЦИЯ
        // =====================================================================
        /// <summary>Базовое плоское пробивание защиты для OccultDamage.</summary>
        public const int BaseOccultArmorPen = 12;
        /// <summary>Доп. пробивание защиты за каждые +10% бонуса в самом отстающем классе.</summary>
        public const float ArmorPenPer10PercentLowestClass = 5.0f;
        /// <summary>Доля оставшейся защиты цели, игнорируемая при расчёте урона (0.30 = 30%).</summary>
        public const float PercentArmorIgnore = 0.30f;

        /// <summary>Сколько меток слияния нужно для взрыва цели.</summary>
        public const int DetonationMarksRequired = 5;
        /// <summary>Сколько меток даёт удар тем же архетипом подряд.</summary>
        public const int MarksSameArchetype = 1;
        /// <summary>Сколько меток даёт удар новым архетипом (поощрение смены оружия).</summary>
        public const int MarksSwitchedArchetype = 2;
        /// <summary>Время жизни меток на враге без обновлений (в тиках).</summary>
        public const int MarkDecayTicks = 240;

        /// <summary>Радиус оккультной детонации (в пикселях).</summary>
        public const float DetonationRadiusPx = 270f;
        /// <summary>Множитель урона детонации от нанесённого удара.</summary>
        public const float DetonationDamageRatio = 1.45f;
        /// <summary>Кулдаун детонации на одной цели (в тиках), чтобы мультихит не спамил взрывами.</summary>
        public const int DetonationCooldownTicks = 28;
        // =====================================================================

        public override string DisplayName => "Fourfold Heresy";
        public override PerkRarity Rarity => PerkRarity.Cataclysmic;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Merges Melee, Ranged, Magic, and Summon bonuses into Occult Damage (55% sum + 185% of your lowest class bonus)",
            "Weaving 2 / 3 / 4 weapon archetypes in combat grants 1.08x / 1.18x / 1.32x final damage",
            "Occult Damage pierces 30% + flat armor and builds Convergence marks that detonate at 5 stacks (270 px for 145% damage)"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Individual class damage bonuses are stripped; single-class builds lose significant damage",
            "Demands balanced hybrid stats and multi-weapon rotation to reach full potency"
        };

        public override string FlavorQuote => "\"Four tongues utter one blasphemy; none may speak alone.\"";

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 44 != 0)
                return;

            ScreenPostProcessSystem.RequestFocusWarp(
                player.MountedCenter,
                strength: 0.55f,
                powerScale: 0.16f,
                maxRadius: 0.36f,
                chroma: 0.35f
            );
        }
    }
}