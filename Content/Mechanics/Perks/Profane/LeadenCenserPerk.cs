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
    public sealed class LeadenCenserPerk : PerkDefinition
    {
        public const float AttackSpeedMultiplier = 0.78f; // -22% итоговой скорости атаки (мультипликативно)
        public const float DamageMultiplier = 1.34f;      // +34% итогового урона (мультипликативно)
        public const int BonusArmorPen = 12;              // Компенсация против брони боссов Eternity/Infernum

        public override string DisplayName => "Leaden Censer";
        public override PerkRarity Rarity => PerkRarity.Profane;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Multiplies all weapon damage by 1.34x",
            "Grants +12 armor penetration"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Multiplies attack speed by 0.78x (22% slower swings and fire rate)"
        };

        public override string FlavorQuote => "\"Every swing drags the weight of an unburied cathedral.\"";

        public override bool IsUnlocked(Player player) =>
            !player.TryGetModPlayer(out PerkPlayer pp) || pp.GetStacks(nameof(FrenziedChoirPerk)) <= 0;

        public override bool IsCompatibleWith(PerkDefinition other) =>
            other is not FrenziedChoirPerk;

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 48 != 0)
                return;

            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: 0.32f, radius: 0.75f, decay: 0.12f);
        }

        public override void UpdatePassive(Player player, int stacks)
        {
            player.GetArmorPenetration(DamageClass.Generic) += BonusArmorPen * stacks;

            if (!Main.dedServ && player.itemAnimation > 0 && Main.rand.NextBool(4))
            {
                Vector2 pos = player.Center + Main.rand.NextVector2Circular(18f, 24f);
                Dust d = Dust.NewDustPerfect(pos, DustID.Torch, new Vector2(0f, 1.3f), Alpha: 110, Scale: 0.95f);
                d.noGravity = true;
            }
        }

        public override float ModifyUseTimeMultiplier(Player player, Item item, int stacks)
        {
            // Увеличиваем длительность использования обратно пропорционально множителю скорости
            float speedMult = MathF.Pow(AttackSpeedMultiplier, stacks);
            return 1f / Math.Max(0.35f, speedMult);
        }

        public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
        {
            damage *= MathF.Pow(DamageMultiplier, stacks);
        }
    }
}