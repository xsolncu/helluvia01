#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Terraria;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class SchismOfTheJudasTwinPerk : PerkDefinition
    {
        // =====================================================================
        // 1. ПОЗИЦИОНИРОВАНИЕ ЗА СПИНОЙ И ВЕРТИКАЛЬНЫЙ МАНЁВР (СТИЛЬ THE TWINS)
        // =====================================================================
        /// <summary>Дистанция удержания духа за спиной персонажа (в пикселях).</summary>
        public const float BehindBackOffsetPx = 86f;
        /// <summary>Базовая высота парения над плечом персонажа (отрицательное = выше).</summary>
        public const float BaseHoverOffsetYPx = -34f;
        /// <summary>Максимальное смещение вверх/вниз в бою для создания угла обстрела.</summary>
        public const float CombatVerticalShiftPx = 74f;
        /// <summary>Плавность инерции духа при разворотах и вертикальных перестроениях (0.05..0.35).</summary>
        public const float TwinFollowSmoothing = 0.14f;
        /// <summary>Радиус поиска босса/врага для вертикального перестроения.</summary>
        public const float CombatSenseRadiusPx = 1400f;

        // =====================================================================
        // 2. БОЕВЫЕ ДАРЫ ДВОЙНИКА (BOONS)
        // =====================================================================
        /// <summary>Множитель урона снарядов, выпускаемых двойником (0.75 = 75% урона).</summary>
        public const float TwinMirrorDamageRatio = 0.75f;
        /// <summary>Множитель урона при наложении двойника прямо на врага (ближний контакт).</summary>
        public const float TwinMeleeEchoDamageRatio = 0.70f;

        // =====================================================================
        // 3. ХИТБОКС ДВОЙНИКА, ПЕРЕДАЧА УРОНА И УКРЫТИЕ В ТЕНЯХ (TOLLS)
        // =====================================================================
        /// <summary>Доля урона, передаваемая игроку при попадании вражеского снаряда по двойнику (0.65 = 65%).</summary>
        public const float TwinDamageTransferRatio = 0.90f;
        /// <summary>Полуширина хитбокса двойника (px) для проверки попаданий снарядов.</summary>
        public const float TwinHitboxHalfWidthPx = 15f;
        /// <summary>Полувысота хитбокса двойника (px).</summary>
        public const float TwinHitboxHalfHeightPx = 13f;
        /// <summary>Кадры неуязвимости двойника после пропущенного удара (в тиках).</summary>
        public const int TwinHitCooldownTicks = 48;
        public const int VeilCooldownTicks = 95;
        public const int MaxVeilDurationTicks = 190; // 4 секунды

        /// <summary>Скорость перехода двойника в тень и обратно при зажатии/отпускании хоткея (за тик).</summary>
        public const float VeilTransitionSpeed = 0.16f;
        /// <summary>Порог растворения (0..1), выше которого двойник неуязвим и не атакует.</summary>
        public const float VeilIntangibleThreshold = 0.45f;

        /// <summary>Визуальный масштаб двойника (1.25 = на 25% крупнее и заметнее в бою).</summary>
        public const float TwinVisualScale = 0.58f;
        // =====================================================================

        public override string DisplayName => "Schism of the Judas Twin";
        public override PerkRarity Rarity => PerkRarity.Diabolical;
        public override string? IconTexture => "helluvia01/Content/Assets/PerkEffects/JudasShadowTwin";

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Manifests an orbiting shadow twin around you that mirrors your attacks toward the cursor for 75% damage",
            "Hold the Veil Judas Twin hotkey to dissolve your twin into the shadows, avoiding incoming fire at the cost of its attacks"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Your twin shares your vulnerability: enemy projectiles sweeping through its orbit transfer 65% damage directly to you",
            "Requires constant spatial awareness of both your body and your orbiting shadow"
        };

        public override string FlavorQuote => "\"Two halves of a single heresy—when the shadow bleeds, the flesh screams.\"";

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 44 != 0)
                return;

            ScreenPostProcessSystem.RequestFocusWarp(
                player.MountedCenter,
                strength: 0.45f,
                powerScale: 0.15f,
                maxRadius: 0.30f,
                chroma: 0.38f
            );
        }
    }
}