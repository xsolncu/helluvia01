#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class BloodiedVanguardPerk : PerkDefinition
    {
        public const float MeleeDamageMultiplier = 1.32f; // +32% итогового урона ближнего боя
        public const float MaxLifeMultiplier = 0.78f;     // -22% итогового макс. здоровья

        public override string DisplayName => "Bloodied Vanguard";
        public override PerkRarity Rarity => PerkRarity.Profane;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Multiplies melee damage by 1.32x"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Reduces maximum life by 22%"
        };

        public override string FlavorQuote => "\"Those who step within arm's reach of the altar forfeit the right to survive a miss.\"";

        public override bool IsUnlocked(Player player) =>
            !player.TryGetModPlayer(out PerkPlayer pp) || !ClassOathHelper.HasAnyClassOath(pp, nameof(BloodiedVanguardPerk));

        public override bool IsCompatibleWith(PerkDefinition other) =>
            !ClassOathHelper.IsOtherClassOath(this, other);

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 44 != 0)
                return;

            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: 0.30f, radius: 0.75f, decay: 0.12f);
        }

        public override void PostUpdateEquips(Player player, int stacks)
        {
            player.statLifeMax2 = Math.Max(40, (int)MathF.Round(player.statLifeMax2 * MathF.Pow(MaxLifeMultiplier, stacks)));
        }

        public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
        {
            if (item.DamageType.CountsAsClass(DamageClass.Melee))
                damage *= MathF.Pow(MeleeDamageMultiplier, stacks);
        }
    }
}