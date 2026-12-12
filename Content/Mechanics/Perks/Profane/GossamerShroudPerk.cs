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
    public sealed class GossamerShroudPerk : PerkDefinition
    {
        public const float MoveSpeedBonus = 0.26f;      // +26% скорости бега и разгона
        public const float WingTimeMultiplier = 1.20f;  // +20% времени полёта
        public const int BonusImmuneTicks = 16;         // +16 тиков (~0.27 сек) окна неуязвимости после удара
        public const float DefenseMultiplier = 0.75f;   // -25% итоговой защиты
        public const float EndurancePenalty = 0.10f;    // -10% сопротивления урону

        public override string DisplayName => "Gossamer Shroud";
        public override PerkRarity Rarity => PerkRarity.Profane;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Increases movement speed and acceleration by 26%",
            "Increases wing flight time by 20% and grants +16 post-hit invulnerability frames"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Reduces total defense by 25% and damage reduction by 10%"
        };

        public override string FlavorQuote => "\"Those who shed their armor leave nothing behind for the blade to catch.\"";

        public override bool IsUnlocked(Player player) =>
            !player.TryGetModPlayer(out PerkPlayer pp) || pp.GetStacks(nameof(IroncladReliquaryPerk)) <= 0;

        public override bool IsCompatibleWith(PerkDefinition other) =>
            other is not IroncladReliquaryPerk;

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 36 != 0)
                return;

            ScreenPostProcessSystem.RequestFocusWarp(
                player.MountedCenter,
                strength: 0.30f,
                powerScale: 0.14f,
                maxRadius: 0.28f,
                chroma: 0.22f
            );
        }

        public override void UpdatePassive(Player player, int stacks)
        {
            float speedFactor = MathF.Pow(1f + MoveSpeedBonus, stacks);
            player.moveSpeed *= speedFactor;
            player.maxRunSpeed *= speedFactor;
            player.accRunSpeed *= speedFactor;
            player.wingTimeMax = (int)(player.wingTimeMax * MathF.Pow(WingTimeMultiplier, stacks));

            player.statDefense *= MathF.Pow(DefenseMultiplier, stacks);
            player.endurance -= EndurancePenalty * stacks;

            // Лёгкий призрачный след при быстром движении
            if (!Main.dedServ && player.velocity.LengthSquared() > 28f && Main.rand.NextBool(3))
            {
                Dust d = Dust.NewDustPerfect(player.Bottom + new Vector2(0f, -6f), DustID.SilverFlame, -player.velocity * 0.18f, Alpha: 130, Scale: 0.85f);
                d.noGravity = true;
            }
        }

        public override void OnHurt(Player player, Player.HurtInfo info, int stacks)
        {
            // Продлеваем окно неуязвимости, чтобы избежать мгновенного добивания в плотном потоке снарядов
            player.immuneTime += BonusImmuneTicks * stacks;
        }
    }
}