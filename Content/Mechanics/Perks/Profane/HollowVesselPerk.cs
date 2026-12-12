#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    internal static class ClassOathHelper
    {
        private static readonly string[] OathNames =
        {
            nameof(SeveredConduitPerk),
            nameof(BloodiedVanguardPerk),
            nameof(GildedBallistaPerk),
            nameof(HollowVesselPerk),
            nameof(ApostateVirtuosoPerk)
        };

        public static bool HasAnyClassOath(PerkPlayer pp, string exceptName)
        {
            for (int i = 0; i < OathNames.Length; i++)
            {
                if (OathNames[i] != exceptName && pp.GetStacks(OathNames[i]) > 0)
                    return true;
            }
            return false;
        }

        public static bool IsOtherClassOath(PerkDefinition self, PerkDefinition other) =>
            other != self && (other is SeveredConduitPerk
                or BloodiedVanguardPerk
                or GildedBallistaPerk
                or HollowVesselPerk
                or ApostateVirtuosoPerk);
    }

    public sealed class HollowVesselPerk : PerkDefinition
    {
        public const float SummonDamageMultiplier = 1.34f; // +34% итогового урона призыва
        public const float MaxLifeMultiplier = 0.84f;      // -16% итогового макс. здоровья
        public const float MaxManaMultiplier = 0.65f;      // -35% итоговой макс. маны
        public const float MoveSpeedMultiplier = 0.88f;    // -12% скорости передвижения

        public override string DisplayName => "Hollow Vessel";
        public override PerkRarity Rarity => PerkRarity.Profane;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Multiplies summon damage by 1.34x"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Reduces maximum life by 16%, maximum mana by 35%, and movement speed by 12%"
        };

        public override string FlavorQuote => "\"Empty the body of blood, breath, and haste, so hungrier tenants may dwell inside.\"";

        public override bool IsUnlocked(Player player) =>
            !player.TryGetModPlayer(out PerkPlayer pp) || !ClassOathHelper.HasAnyClassOath(pp, nameof(HollowVesselPerk));

        public override bool IsCompatibleWith(PerkDefinition other) =>
            !ClassOathHelper.IsOtherClassOath(this, other);

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 44 != 0)
                return;

            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: 0.28f, radius: 0.72f, decay: 0.12f);
        }

        public override void UpdatePassive(Player player, int stacks)
        {
            float speedFactor = MathF.Pow(MoveSpeedMultiplier, stacks);
            player.moveSpeed *= speedFactor;
            player.maxRunSpeed *= speedFactor;
            player.accRunSpeed *= speedFactor;
        }

        public override void PostUpdateEquips(Player player, int stacks)
        {
            player.statLifeMax2 = Math.Max(40, (int)MathF.Round(player.statLifeMax2 * MathF.Pow(MaxLifeMultiplier, stacks)));
            player.statManaMax2 = Math.Max(20, (int)MathF.Round(player.statManaMax2 * MathF.Pow(MaxManaMultiplier, stacks)));
        }

        public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
        {
            if (item.DamageType.CountsAsClass(DamageClass.Summon))
                damage *= MathF.Pow(SummonDamageMultiplier, stacks);
        }
    }
}