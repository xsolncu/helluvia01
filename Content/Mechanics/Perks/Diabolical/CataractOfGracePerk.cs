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
    public sealed class CataractOfGracePerk : PerkDefinition
    {
        public const float InnerRadiusPx = 380f;          // Полная сила вблизи (~23.7 блока)
        public const float OuterRadiusPx = 560f;          // Мягкий спад до ~35 блоков
        public const float InnerDamageMultiplier = 1.45f; // +45% итогового урона вблизи
        public const float OuterDamageMultiplier = 1.16f; // +16% на средней дистанции
        public const float InnerEnduranceBonus = 0.14f;   // +14% сопротивления урону вблизи
        public const float OuterEnduranceBonus = 0.05f;   // +5% на средней дистанции

        public override string DisplayName => "Cataract of Grace";
        public override PerkRarity Rarity => PerkRarity.Cataclysmic;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "While an enemy is within 380 px, multiplies all damage by 1.45x and grants +14% damage reduction",
            "Between 380 px and 560 px, grants 1.16x damage and +5% damage reduction"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Veils peripheral vision in golden-crimson blindness, severely limiting spatial awareness"
        };

        public override string FlavorQuote => "\"To see the saint clearly, you must first go blind to the rest of the world.\"";

        public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
        {
            if (stacks <= 0)
                return ScreenDistortionProfile.None;

            bool close = player.TryGetModPlayer(out CataractOfGracePlayer cp) && cp.IsInnerRangeActive;
            float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * (close ? 5.2f : 2.4f));

            return new ScreenDistortionProfile(
                Desaturate: close ? 0.28f : 0.16f,
                FocusWarp: close ? (0.24f + 0.06f * pulse) : 0.12f,
                BlindspotIntensity: close ? (0.64f + 0.06f * pulse) : 0.50f,
                EdgeDepth: close ? 0.72f : 0.56f
            );
        }

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 42 != 0)
                return;

            ScreenPostProcessSystem.RequestFocusWarp(
                player.MountedCenter,
                strength: 0.52f,
                powerScale: 0.18f,
                maxRadius: 0.34f,
                chroma: 0.36f
            );
        }

        public override void UpdatePassive(Player player, int stacks)
        {
            if (!player.TryGetModPlayer(out CataractOfGracePlayer cp))
                return;

            if (cp.IsInnerRangeActive)
                player.endurance += InnerEnduranceBonus * stacks;
            else if (cp.IsOuterRangeActive)
                player.endurance += OuterEnduranceBonus * stacks;
        }

        public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
        {
            if (!player.TryGetModPlayer(out CataractOfGracePlayer cp))
                return;

            if (cp.IsInnerRangeActive)
                damage *= MathF.Pow(InnerDamageMultiplier, stacks);
            else if (cp.IsOuterRangeActive)
                damage *= MathF.Pow(OuterDamageMultiplier, stacks);
        }
    }

    public sealed class CataractOfGracePlayer : ModPlayer
    {
        private float _nearestEnemyDistSq = float.MaxValue;

        public bool HasPerk => Player.TryGetModPlayer(out PerkPlayer pp)
            && pp.GetStacks(nameof(CataractOfGracePerk)) > 0;

        public bool IsInnerRangeActive =>
            HasPerk && _nearestEnemyDistSq <= CataractOfGracePerk.InnerRadiusPx * CataractOfGracePerk.InnerRadiusPx;

        public bool IsOuterRangeActive =>
            HasPerk && _nearestEnemyDistSq <= CataractOfGracePerk.OuterRadiusPx * CataractOfGracePerk.OuterRadiusPx;

        public override void PreUpdate()
        {
            _nearestEnemyDistSq = float.MaxValue;
            if (!HasPerk)
                return;

            Vector2 center = Player.Center;
            float maxCheckSq = CataractOfGracePerk.OuterRadiusPx * CataractOfGracePerk.OuterRadiusPx;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.CountsAsACritter || npc.lifeMax <= 5)
                    continue;

                float distSq = Vector2.DistanceSquared(center, npc.Center);
                if (distSq < _nearestEnemyDistSq && distSq <= maxCheckSq)
                    _nearestEnemyDistSq = distSq;
            }
        }

        public override void PostUpdate()
        {
            if (!IsInnerRangeActive || Main.dedServ)
                return;

            // Золотисто-багровая пыль на границе ауры ближнего боя
            if (Main.rand.NextBool(3))
            {
                Vector2 offset = Main.rand.NextVector2CircularEdge(CataractOfGracePerk.InnerRadiusPx * 0.45f, CataractOfGracePerk.InnerRadiusPx * 0.45f);
                Dust d = Dust.NewDustPerfect(Player.Center + offset, DustID.GoldFlame, -offset * 0.015f, Alpha: 120, Scale: 0.9f);
                d.noGravity = true;
            }
        }
    }
}