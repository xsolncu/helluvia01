#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class FrenziedChoirPerk : PerkDefinition
    {
        public const float AttackSpeedMultiplier = 1.42f; // +42% итоговой скорости атаки (мультипликативно)
        public const float DamageMultiplier = 0.74f;      // -26% итогового урона (мультипликативно)
        public const int BonusArmorPen = 6;               // Смягчает потерю урона за тик по защите цели

        public override string DisplayName => "Choir of Severed Nerves";
        public override PerkRarity Rarity => PerkRarity.Profane;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Multiplies attack speed by 1.42x",
            "Grants +6 armor penetration"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Multiplies all weapon damage by 0.74x"
        };

        public override string FlavorQuote => "\"Pain is severed at the root; the hand strikes before the mind commands it.\"";

        public override bool IsUnlocked(Player player) =>
            !player.TryGetModPlayer(out PerkPlayer pp) || pp.GetStacks(nameof(LeadenCenserPerk)) <= 0;

        public override bool IsCompatibleWith(PerkDefinition other) =>
            other is not LeadenCenserPerk;

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 36 != 0)
                return;

            ScreenPostProcessSystem.RequestFocusWarp(
                player.MountedCenter,
                strength: 0.35f,
                powerScale: 0.14f,
                maxRadius: 0.28f,
                chroma: 0.25f
            );
        }

        public override void UpdatePassive(Player player, int stacks)
        {
            player.GetArmorPenetration(DamageClass.Generic) += BonusArmorPen * stacks;

            if (!Main.dedServ && player.itemAnimation > 0 && Main.rand.NextBool(3))
            {
                Vector2 pos = player.Center + Main.rand.NextVector2Circular(16f, 20f);
                Dust d = Dust.NewDustPerfect(pos, DustID.CrimsonTorch, -player.velocity * 0.2f, Alpha: 90, Scale: 0.85f);
                d.noGravity = true;
            }
        }

        public override float ModifyUseTimeMultiplier(Player player, Item item, int stacks)
        {
            float speedMult = MathF.Pow(AttackSpeedMultiplier, stacks);
            float rawUseMult = 1f / speedMult;

            // Не даём итоговому useTime упасть ниже 2 тиков, чтобы не ломать звуки и анимации в эндгейме Fargo
            if (item.useTime > 0)
            {
                float minSafeMult = 2f / item.useTime;
                return Math.Max(rawUseMult, Math.Min(1f, minSafeMult));
            }

            return rawUseMult;
        }

        public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
        {
            damage *= MathF.Pow(DamageMultiplier, stacks);
        }
    }
}