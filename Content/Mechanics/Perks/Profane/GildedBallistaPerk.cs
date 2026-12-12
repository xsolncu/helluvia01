#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class GildedBallistaPerk : PerkDefinition
    {
        public const float RangedDamageMultiplier = 1.30f; // +30% итогового дальнего урона
        public const float MaxLifeMultiplier = 0.85f;      // -15% итогового макс. здоровья
        public const float MoveSpeedMultiplier = 0.86f;    // -14% скорости передвижения

        public override string DisplayName => "Gilded Ballista";
        public override PerkRarity Rarity => PerkRarity.Profane;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Multiplies ranged damage by 1.30x"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Reduces maximum life by 15% and movement speed by 14%"
        };

        public override string FlavorQuote => "\"Anchor the frame in flesh; let the bolt fly true while the gunner stands rooted.\"";

        public override bool IsUnlocked(Player player) =>
            !player.TryGetModPlayer(out PerkPlayer pp) || !ClassOathHelper.HasAnyClassOath(pp, nameof(GildedBallistaPerk));

        public override bool IsCompatibleWith(PerkDefinition other) =>
            !ClassOathHelper.IsOtherClassOath(this, other);

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 44 != 0)
                return;

            ScreenPostProcessSystem.RequestFocusWarp(player.MountedCenter, strength: 0.28f, powerScale: 0.14f, maxRadius: 0.28f, chroma: 0.20f);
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
        }

        public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
        {
            if (item.DamageType.CountsAsClass(DamageClass.Ranged))
                damage *= MathF.Pow(RangedDamageMultiplier, stacks);
        }
    }
}