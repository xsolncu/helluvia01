#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class GolgothasCadencePerk : PerkDefinition
    {
        // === TUNING PARAMETERS ===
        public const float BaseShockwaveRadiusPx = 950f;
        public const float RadiusBonusPerStreakPx = 50f;      // До +400 px на 8 стаках (итого 1350 px)
        public const int MaxCrescendoStreak = 8;
        public const float DamageTakenPerStreak = 0.05f;        // +5% получаемого урона за стак (до +40%)

        public const float DpsCycleSeconds = 0.75f;
        public const float NormalWaveDpsMultiplier = 2.10f;     // Обычное попадание в дугу
        public const float PerfectWaveDpsMultiplier = 2.90f;    // Идеальное попадание в белый центр
        public const float PerfectSlashDamageRatio = 0.85f;     // Урон направленного разреза от идеальной волны

        public const int MissDisarmTicks = 120;                 // 2.0 сек обезоруживания за промах
        public const int HurtInterruptDisarmTicks = 360;        // 6.0 сек обезоруживания за получение урона во время чека
        // =========================

        public override string DisplayName => "Golgotha's Cadence";
        public override PerkRarity Rarity => PerkRarity.Diabolical;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Attacks open an Occult Skill-Check; hitting the arc unleashes a 950 px wave (~210% DPS) with Resonance",
            "Hitting the white Perfect core boosts damage (~290% DPS), resets dash, and fires a piercing cleave",
            "Streaks build Crescendo (up to 8): +50 px wave radius per stack, inward pull, and Resonance detonations"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Cannot attack while a Skill-Check is open; higher attack speed accelerates the needle",
            "Crescendo increases damage taken by +5% per stack (up to +40%) and narrows your vision",
            "Missing disarms for 2s (resets stacks); taking damage during a check disarms for 6s"
        };
        public override string FlavorQuote => "\"A butcher swings blindly. A high priest counts every beat before the throat opens.\"";

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 45 != 0)
                return;

            ScreenPostProcessSystem.RequestWorldSpaceWarp(
                worldCenter: player.MountedCenter,
                strength: 1.15f,
                powerScale: 0.34f,
                maxRadius: 0.55f,
                chroma: 0.45f,
                rise: 0.45f,
                fall: 0.08f
            );
        }

        public static int CalculateWaveDamage(Player player, Item item, bool isPerfect)
        {
            int weaponDamage = Math.Max(1, player.GetWeaponDamage(item));
            int effectiveUseTime = Math.Max(2, CombinedHooks.TotalUseTime(item.useTime, player, item));
            float attacksPerSecond = 60f / effectiveUseTime;

            float mult = isPerfect ? PerfectWaveDpsMultiplier : NormalWaveDpsMultiplier;
            float scaledDamage = weaponDamage * attacksPerSecond * DpsCycleSeconds * mult;
            return Math.Max(weaponDamage, (int)MathF.Round(scaledDamage));
        }
    }
}