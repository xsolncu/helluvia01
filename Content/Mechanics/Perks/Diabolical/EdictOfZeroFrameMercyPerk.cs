#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class EdictOfZeroFrameMercyPerk : PerkDefinition
    {
        // === TUNING PARAMETERS ===
        public const int MaxMercyStacks = 20;
        public const float AttackSpeedBonusPerStack = 0.05f;     // +5% за стак (до +100% на 20 стаках)
        public const int StackGainCooldownTicks = 12;           // Не чаще 1 стака в 0.2 сек
        public const float ExtraEnemyProjectileSpreadRad = 0.22f;
        public const float ExtraEnemyProjectileScaleMult = 1.15f;
        // =========================

        public override string DisplayName => "Edict of Zero-Frame Mercy";
        public override PerkRarity Rarity => PerkRarity.Diabolical;

        public override int MaxStacks => MaxMercyStacks;
        

        public override IReadOnlyList<string> BoonLines => new[]
        {
            $"Striking enemies grants a Mercy stack every {StackGainCooldownTicks} ticks (up to {MaxMercyStacks} stacks), giving +{(int)(AttackSpeedBonusPerStack * 100f)}% attack speed per stack",
            "Strips invulnerability frames from struck enemies for relentless multi-hit pressure"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Strips your own invulnerability frames: rapid or overlapping hits can strike without grace delay",
            "Hostile projectiles spawn an extra angled round (excludes beams and ultimate phases)",
            "High stacks intensify crimson vignette, warps, and loss of sightlines"
        };

        public override string FlavorQuote => "\"No shield of fleeting grace stands between bone and blade—every breath is unarmored, every strike is a sentence.\"";

        public override void UpdatePassive(Player player, int stacks)
        {
            if (stacks <= 0)
                return;

            if (player.TryGetModPlayer(out EdictOfZeroFrameMercyPlayer mercyPlayer) && mercyPlayer.MercyStacks > 0)
            {
                player.GetAttackSpeed(DamageClass.Generic) += mercyPlayer.MercyStacks * AttackSpeedBonusPerStack;
            }
        }

        public override void PostUpdate(Player player, int stacks)
        {
            if (stacks <= 0)
                return;

            // Снимаем стандартные кадры неуязвимости у игрока, сохраняя стазис скилл-чека
            if (!player.TryGetModPlayer(out PerkPlayer pp) || !pp.LastChanceWheel.IsActive)
            {
                player.immune = false;
                if (player.immuneTime > 0)
                    player.immuneTime = 0;
            }
        }

        public override void OnHitEnemy(Player player, NPC target, in NPC.HitInfo hit, int damageDone, int stacks)
        {
            if (stacks <= 0 || !target.active || target.friendly || target.dontTakeDamage)
                return;

            if (player.whoAmI >= 0 && player.whoAmI < target.immune.Length)
                target.immune[player.whoAmI] = 0;

            if (!player.TryGetModPlayer(out EdictOfZeroFrameMercyPlayer mercyPlayer))
                return;

            mercyPlayer.TryGainStackFromHit(target);
        }

        public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
        {
            if (stacks <= 0 || !player.TryGetModPlayer(out EdictOfZeroFrameMercyPlayer mercyPlayer) || mercyPlayer.MercyStacks <= 0)
                return ScreenDistortionProfile.None;

            float ratio = MathHelper.Clamp(mercyPlayer.MercyStacks / (float)MaxMercyStacks, 0f, 1f);
            return new ScreenDistortionProfile(
                Desaturate: 0.08f + 0.30f * ratio,
                FocusWarp: 0.08f + 0.28f * ratio,
                BlindspotIntensity: 0.12f + 0.42f * ratio
            );
        }

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 40 != 0)
                return;

            ScreenPostProcessSystem.RequestFocusWarp(
                player.MountedCenter,
                strength: 0.55f,
                powerScale: 0.18f,
                maxRadius: 0.36f,
                chroma: 0.45f
            );
        }
    }
}