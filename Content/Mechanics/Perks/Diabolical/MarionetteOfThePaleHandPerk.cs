#nullable enable
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Terraria;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class MarionetteOfThePaleHandPerk : PerkDefinition
    {
        // =====================================================================
        // 1. ФИЗИКА ПРИТЯЖЕНИЯ И ОТМЕНЫ НА ПРОБЕЛ
        // =====================================================================
        /// <summary>Базовая максимальная скорость подтягивания к курсору (px/тик). 16f ≈ 73 mph.</summary>
        public const float PullMaxSpeedPx = 17f;
        /// <summary>Коэффициент тяги к курсору (насколько сильно нить тянет на дистанции).</summary>
        public const float PullResponsiveness = 0.18f;
        /// <summary>Инерция/отзывчивость разгона (0.12 = тяжёлый маятник, 0.25 = лёгкая кукла).</summary>
        public const float PullAccelerationLerp = 0.18f;

        /// <summary>Скорость рывка при отпускании Пробела и обратном присасывании к курсору.</summary>
        public const float ReattachSnapSpeedPx = 28f;
        /// <summary>Сколько тиков после отпускания Пробела действует ускоренный возврат без штрафа за дистанцию.</summary>
        public const int ReattachGraceTicks = 18;

        /// <summary>Множитель расхода времени полёта крыльев при удержании Пробела.</summary>
        public const float WingDrainMultiplier = 1.95f;

        // =====================================================================
        // 2. НАКАЗАНИЕ ЗА РЕЗКОСТЬ И ВДАВЛИВАНИЕ В СТЕНЫ
        // =====================================================================
        /// <summary>Безопасная длина нитей от персонажа до курсора (в пикселях), без урона.</summary>
        public const float SafeStringLengthPx = 250f;
        /// <summary>Критическая длина нитей (px), на которой урон от растяжения достигает максимума.</summary>
        public const float MaxStringLengthPx = 550f;

        /// <summary>Минимальный урон в секунду при начале перетяжки нитей.</summary>
        public const float MinStretchDrainPerSec = 12f;
        /// <summary>Максимальный урон в секунду при предельном рывке мышью.</summary>
        public const float MaxStretchDrainPerSec = 92f;
        /// <summary>Дистанция до курсора за стеной (px), при которой начинается вдавливание в тайлы.</summary>
        public const float WallCrushMinCursorDistPx = 88f;
        /// <summary>Скорость накопления давления при упоре в стену (в единицах/сек; 2.2 = максимум за ~0.45 сек).</summary>
        public const float WallCrushBuildRate = 2.2f;
        /// <summary>Скорость спада давления после выхода от стены.</summary>
        public const float WallCrushDecayRate = 3.5f;
        /// <summary>Максимальный урон в секунду при вдавливании персонажа в стену.</summary>
        public const float MaxWallCrushDrainPerSec = 115f;

        // =====================================================================
        // 3. БОЕВЫЕ ДАРЫ (BOONS)
        // =====================================================================
        /// <summary>Бонус к урону, пока персонаж висит на нитях без критического натяжения.</summary>
        public const float TetheredDamageBonus = 0.28f;
        /// <summary>Бонус к шансу крита на нитях.</summary>
        public const int TetheredCritBonus = 18;
        /// <summary>Базовый урон разрезающей вспышки при обратном притягивании после Пробела.</summary>
        public const int SnapSlashBaseDamage = 85;
        // =====================================================================

        public override string DisplayName => "Marionette of the Pale Hand";
        public override PerkRarity Rarity => PerkRarity.Diabolical;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Binds your body directly to the cursor, allowing instantaneous mouse-guided evasion and +28% damage / +18% crit",
            "Holding Spacebar severs the strings temporarily using wing flight time; releasing snaps you back in a damaging crimson lash"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Jerking the cursor beyond 150 px stretches the strings, rapidly draining life until they tear you apart",
            "Dragging the cursor behind solid tiles crushes your body against the wall, dealing lethal crushing damage"
        };

        public override string FlavorQuote => "\"Dance smoothly, little vessel—a sudden jerk snaps the wire through the bone.\"";

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 44 != 0)
                return;

            ScreenPostProcessSystem.TriggerEdgeDepth(player.MountedCenter, strength: 0.30f, radius: 1.25f, decay: 0.14f);
            ScreenPostProcessSystem.RequestFocusWarp(player.MountedCenter, strength: 0.45f, powerScale: 0.15f, maxRadius: 0.32f, chroma: 0.30f);
        }
    }
}