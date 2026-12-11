#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class XaephsMirrorPerk : PerkDefinition
    {
        public static readonly DiabolicalMirrorProfile Profile = new(
            FriendlyReflectionDamageMult: 1.00f,   // Полный урон у зеркального фантома
            FriendlyVelocityMult: 1.15f,           // +15% к скорости, чтобы клон не вязнул при довороте
            FriendlyHomingStrength: 0.065f,        // Плавный доворот без потери скорости
            BossAndAffixBonusDamageMult: 0.40f,    // +40% урона по боссам и элитным врагам
            MirrorHostileProjectiles: true,
            HostileMirrorChance: 0.65f,            // Зеркалится только 35% вражеских снарядов (а не 100%)
            HostileMirrorDamageMult: 0.65f,        // 65% урона у зеркальных вражеских атак
            WarpStrengthPerHit: 0.35f              // Умеренный варп без полной слепоты
        );

        public override string DisplayName => "Xaeph's Mirror";
        public override PerkRarity Rarity => PerkRarity.Diabolical;
        public override string FlavorQuote => "\"Strike once, and the abyss strikes back twice—from both sides of the glass.\"";

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Every projectile and blade slash spawns a Phantom Reflection mirrored across your cursor axis (90% damage) that curves toward nearby foes",
            "Phantom Reflections deal +35% bonus damage to bosses and elite enemies"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Symmetrical Calamity: Every hostile projectile is also mirrored across your position, doubling bullet-hell pressure from opposite angles",
            "Phantom hits fracture your vision with stacking spatial warps and chromatic distortion"
        };

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI)
                return;

            float t = Main.GameUpdateCount * 0.07f;
            Vector2 mirrorOffset = t.ToRotationVector2() * 140f;

            ScreenPostProcessSystem.RequestFocusWarp(
                worldCenter: player.MountedCenter + mirrorOffset,
                strength: 0.75f,
                powerScale: 0.30f,
                maxRadius: 0.28f,
                rise: 0.50f,
                fall: 0.14f
            );

            ScreenPostProcessSystem.RequestFocusWarp(
                worldCenter: player.MountedCenter - mirrorOffset,
                strength: 0.75f,
                powerScale: 0.30f,
                maxRadius: 0.28f,
                rise: 0.50f,
                fall: 0.14f
            );
        }

        public override void UpdatePassive(Player player, int stacks)
        {
            if (stacks <= 0)
                return;

            player.GetModPlayer<PerkPlayer>().ActiveMirrorProfile = Profile;
        }
    }
}