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
    public sealed class IroncladReliquaryPerk : PerkDefinition
    {
        public const float EnduranceBonus = 0.16f;      // +16% сопротивления входящему урону
        public const int FlatDefenseBonus = 18;         // +18 плоской защиты
        public const float MoveSpeedPenalty = 0.22f;    // -22% скорости передвижения
        public const float WingTimeMultiplier = 0.80f;  // -20% длительности полёта крыльев

        public override string DisplayName => "Ironclad Reliquary";
        public override PerkRarity Rarity => PerkRarity.Profane;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Grants +16% damage reduction and +18 defense",
            "Grants immunity to knockback"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Reduces movement speed by 22% and wing flight time by 20%"
        };

        public override string FlavorQuote => "\"The saint's coffin does not yield to the storm; it sinks until stone holds it.\"";

        public override bool IsUnlocked(Player player) =>
            !player.TryGetModPlayer(out PerkPlayer pp) || pp.GetStacks(nameof(GossamerShroudPerk)) <= 0;

        public override bool IsCompatibleWith(PerkDefinition other) =>
            other is not GossamerShroudPerk;

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 48 != 0)
                return;

            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: 0.28f, radius: 0.72f, decay: 0.12f);
        }

        public override void UpdatePassive(Player player, int stacks)
        {
            player.endurance += EnduranceBonus * stacks;
            player.statDefense += FlatDefenseBonus * stacks;
            player.noKnockback = true;

            float speedFactor = MathF.Pow(1f - MoveSpeedPenalty, stacks);
            player.moveSpeed *= speedFactor;
            player.maxRunSpeed *= speedFactor;
            player.accRunSpeed *= speedFactor;
            player.wingTimeMax = (int)(player.wingTimeMax * MathF.Pow(WingTimeMultiplier, stacks));
        }

        public override void OnHurt(Player player, Player.HurtInfo info, int stacks)
        {
            if (Main.dedServ)
                return;

            // Искры отскока при принятии удара на броню
            for (int i = 0; i < 10; i++)
            {
                Vector2 vel = Main.rand.NextVector2Circular(4.2f, 4.2f);
                Dust d = Dust.NewDustPerfect(player.Center, DustID.GoldFlame, vel, Alpha: 90, Scale: 1.05f);
                d.noGravity = true;
            }
        }
    }
}