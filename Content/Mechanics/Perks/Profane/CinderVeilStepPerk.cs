#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class CinderVeilStepPerk : PerkDefinition
    {
        // === TUNING PARAMETERS ===
        public const int MaxRankCount = 2;

        public const float DashSpeedBonusRank1 = 0.20f;
        public const float DashSpeedBonusRank2 = 0.30f;
        public const float DashDamageReduction = 0.15f;

        public const float EmpowerDamageRank1 = 0.20f;
        public const float EmpowerDamageRank2 = 0.35f;
        public const int EmpowerDurationTicks = 150; // 2.5s

        public const float DefensePenaltyRank1 = 0.10f;
        public const float DefensePenaltyRank2 = 0.18f;
        public const int AshShroudDurationTicks = 300; // 5.0s
        // =========================

        public override string DisplayName => "Cinder-Veil Step";
        public override PerkRarity Rarity => PerkRarity.Profane;
        public override int MaxStacks => MaxRankCount;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            $"Dashing leaves behind Abyssal Cinders and ignites your strikes for 2.5s (+{(int)(EmpowerDamageRank1 * 100)}% / +{(int)(EmpowerDamageRank2 * 100)}% damage and Brimstone bursts on hit)",
            $"Grants +{(int)(DashSpeedBonusRank1 * 100)}% / +{(int)(DashSpeedBonusRank2 * 100)}% dash velocity and +{(int)(DashDamageReduction * 100)}% damage reduction while dashing"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Dashes and cinder bursts blanket the arena in dense Ink & Ash Smoke Clouds for 5s, obscuring terrain and boss telegraphs",
            $"-{(int)(DefensePenaltyRank1 * 100)}% / -{(int)(DefensePenaltyRank2 * 100)}% defense while shrouded in your own ash"
        };

        public override string FlavorQuote => "\"Hide from the beast in choking soot—just pray you remember where the floor ends.\"";

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 3 != 0)
                return;

            Vector2 offset = Main.rand.NextVector2Circular(44f, 44f);
            Vector2 vel = new Vector2(-offset.Y, offset.X).SafeNormalize(Vector2.UnitX) * 2.4f;

            ParticleSystem.Spawn(
                ParticlePresets.CrimsonStar,
                player.MountedCenter + offset,
                vel,
                scaleMult: nextRank >= 2 ? 1.25f : 0.95f,
                lifetimeOverride: 24
            );

            ParticleSystemStyle previewAsh = ParticlePresets.AbyssAsh with
            {
                MainOpacity = 0.72f,
                CoreOpacity = 0.65f,
                Drag = 0.95f
            };

            ParticleSystem.Spawn(
                previewAsh,
                player.MountedCenter + Main.rand.NextVector2Circular(52f, 52f),
                Main.rand.NextVector2Circular(1.2f, 1.2f),
                scaleMult: nextRank >= 2 ? 2.4f : 1.8f,
                lifetimeOverride: 38
            );
        }

        public override void UpdatePassive(Player player, int stacks)
        {
            if (stacks <= 0)
                return;

            // Разрешаем базовый рывок даже без щита/таби, если у игрока ещё нет своего аксессуара на рывок
            if (player.dashType == 0)
                player.dashType = 1;
        }
    }
}