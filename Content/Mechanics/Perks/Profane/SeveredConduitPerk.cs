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
    public sealed class SeveredConduitPerk : PerkDefinition
    {
        public const float MagicDamageMultiplier = 1.28f; // +28% итогового магического урона
        public const float MaxManaMultiplier = 0.62f;     // -38% итоговой макс. маны

        public override string DisplayName => "Severed Conduit";
        public override PerkRarity Rarity => PerkRarity.Profane;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Multiplies magic damage by 1.28x"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Reduces maximum mana by 38%"
        };

        public override string FlavorQuote => "\"Crack the vessel, and the starved current burns twice as bright.\"";

        public override bool IsUnlocked(Player player) =>
            !player.TryGetModPlayer(out PerkPlayer pp) || !ClassOathHelper.HasAnyClassOath(pp, nameof(SeveredConduitPerk));

        public override bool IsCompatibleWith(PerkDefinition other) =>
            !ClassOathHelper.IsOtherClassOath(this, other);

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 40 != 0)
                return;

            ScreenPostProcessSystem.RequestFocusWarp(player.MountedCenter, strength: 0.32f, powerScale: 0.14f, maxRadius: 0.30f, chroma: 0.28f);
        }

        public override void PostUpdateEquips(Player player, int stacks)
        {
            player.statManaMax2 = Math.Max(20, (int)MathF.Round(player.statManaMax2 * MathF.Pow(MaxManaMultiplier, stacks)));
        }

        public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
        {
            if (item.DamageType.CountsAsClass(DamageClass.Magic))
                damage *= MathF.Pow(MagicDamageMultiplier, stacks);
        }
    }
}