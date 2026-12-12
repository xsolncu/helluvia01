#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class ApostateVirtuosoPerk : PerkDefinition
    {
        public const float ModdedClassDamageMultiplier = 1.29f; // +29% итогового урона Rogue / Bard / Healer
        public const float MaxLifeMultiplier = 0.84f;           // -16% итогового макс. здоровья
        public const float DefenseMultiplier = 0.86f;           // -14% итоговой защиты

        private static DamageClass? _rogueClass;
        private static DamageClass? _bardClass;
        private static DamageClass? _healerClass;
        private static DamageClass? _healerToolClass;
        private static bool _resolvedCrossModClasses;

        public override string DisplayName => "Apostate Virtuoso";
        public override PerkRarity Rarity => PerkRarity.Profane;

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Multiplies Rogue, Bard, and Healer damage by 1.29x"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Reduces maximum life by 16% and total defense by 14%"
        };

        public override string FlavorQuote => "\"Neither knight nor priest—only the hymn, the scalpel, and the shadow remain.\"";

        protected override void OnLoad()
        {
            ResolveCrossModDamageClasses();
        }

        public override void Unload()
        {
            _rogueClass = null;
            _bardClass = null;
            _healerClass = null;
            _healerToolClass = null;
            _resolvedCrossModClasses = false;
            base.Unload();
        }

        private static void ResolveCrossModDamageClasses()
        {
            if (_resolvedCrossModClasses)
                return;

            _resolvedCrossModClasses = true;

            if (ModLoader.TryGetMod("CalamityMod", out Mod calamity))
            {
                calamity.TryFind("RogueDamageClass", out _rogueClass);
            }

            if (ModLoader.TryGetMod("ThoriumMod", out Mod thorium))
            {
                thorium.TryFind("BardDamage", out _bardClass);
                thorium.TryFind("HealerDamage", out _healerClass);
                thorium.TryFind("HealerTool", out _healerToolClass);
            }
        }

        public static bool HasSupportedModdedClass()
        {
            ResolveCrossModDamageClasses();
            return _rogueClass != null || _bardClass != null || _healerClass != null || _healerToolClass != null;
        }

        public static bool IsApostateClass(DamageClass? dc)
        {
            if (dc == null)
                return false;

            ResolveCrossModDamageClasses();

            if (_rogueClass != null && dc.CountsAsClass(_rogueClass))
                return true;
            if (_bardClass != null && dc.CountsAsClass(_bardClass))
                return true;
            if (_healerClass != null && dc.CountsAsClass(_healerClass))
                return true;
            if (_healerToolClass != null && dc.CountsAsClass(_healerToolClass))
                return true;

            return false;
        }

        public override bool IsUnlocked(Player player)
        {
            if (!HasSupportedModdedClass())
                return false;

            return !player.TryGetModPlayer(out PerkPlayer pp)
                || !ClassOathHelper.HasAnyClassOath(pp, nameof(ApostateVirtuosoPerk));
        }

        public override bool IsCompatibleWith(PerkDefinition other) =>
            !ClassOathHelper.IsOtherClassOath(this, other);

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 40 != 0)
                return;

            ScreenPostProcessSystem.RequestFocusWarp(
                player.MountedCenter,
                strength: 0.32f,
                powerScale: 0.14f,
                maxRadius: 0.30f,
                chroma: 0.30f
            );
        }

        public override void PostUpdateEquips(Player player, int stacks)
        {
            player.statLifeMax2 = Math.Max(40, (int)MathF.Round(player.statLifeMax2 * MathF.Pow(MaxLifeMultiplier, stacks)));
            player.statDefense *= MathF.Pow(DefenseMultiplier, stacks);
        }

        public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
        {
            if (IsApostateClass(item.DamageType))
                damage *= MathF.Pow(ModdedClassDamageMultiplier, stacks);
        }
    }
}