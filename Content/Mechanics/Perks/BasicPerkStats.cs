#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    /// <summary>
    /// Базовый класс для статовых перков поднастройки билда с процентным масштабированием
    /// под прогрессию Calamity / Ragnarok / Fargo's Souls / Thorium.
    /// </summary>
    public abstract class StatTradeoffPerk : PerkDefinition
    {
        public override PerkRarity Rarity => PerkRarity.Profane;
        public override int MaxStacks => 5;

        protected virtual float DamageBonusPerStack => 0f;
        protected virtual float AttackSpeedBonusPerStack => 0f;
        protected virtual float CritChanceBonusPerStack => 0f;
        protected virtual int ArmorPenBonusPerStack => 0;
        protected virtual float MoveSpeedBonusPerStack => 0f;
        protected virtual float DamageReductionPerStack => 0f;
        protected virtual float IncomingDamageTakenPerStack => 0f;
        protected virtual float DefenseMultPerStack => 0f;
        protected virtual float MaxLifeMultPerStack => 0f;
        protected virtual float LifeRegenPercentMaxHpPerStack => 0f;
        protected virtual float MaxManaMultPerStack => 0f;
        protected virtual float ManaCostBonusPerStack => 0f;

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 45 != 0)
                return;

            (Color primary, _, _) = GetRarityColors(Rarity);
            ScreenPostProcessSystem.RequestSoftScreenFlash(
                primary,
                peakAlpha: 0.08f,
                fadeInTicks: 2,
                fadeOutTicks: 12,
                worldCenter: player.MountedCenter
            );
        }

        public override void PostUpdateEquips(Player player, int stacks)
        {
            if (stacks <= 0)
                return;

            if (AttackSpeedBonusPerStack != 0f)
                player.GetAttackSpeed(DamageClass.Generic) += AttackSpeedBonusPerStack * stacks;

            if (CritChanceBonusPerStack != 0f)
                player.GetCritChance(DamageClass.Generic) += CritChanceBonusPerStack * stacks;

            if (ArmorPenBonusPerStack != 0)
                player.GetArmorPenetration(DamageClass.Generic) += ArmorPenBonusPerStack * stacks;

            if (MoveSpeedBonusPerStack != 0f)
                player.moveSpeed += MoveSpeedBonusPerStack * stacks;

            if (DamageReductionPerStack != 0f)
                player.endurance += DamageReductionPerStack * stacks;

            if (DefenseMultPerStack != 0f)
                player.statDefense *= Math.Max(0.1f, 1f + DefenseMultPerStack * stacks);

            if (MaxLifeMultPerStack != 0f)
            {
                float mult = Math.Max(0.2f, 1f + MaxLifeMultPerStack * stacks);
                player.statLifeMax2 = Math.Max(20, (int)MathF.Round(player.statLifeMax2 * mult));
            }

            if (MaxManaMultPerStack != 0f)
            {
                float mult = Math.Max(0.2f, 1f + MaxManaMultPerStack * stacks);
                player.statManaMax2 = Math.Max(0, (int)MathF.Round(player.statManaMax2 * mult));
            }

            if (ManaCostBonusPerStack != 0f)
                player.manaCost = Math.Max(0.1f, player.manaCost + ManaCostBonusPerStack * stacks);
        }

        public override void UpdatePassive(Player player, int stacks)
        {
            if (stacks > 0 && LifeRegenPercentMaxHpPerStack != 0f && player.statLifeMax2 > 0)
            {
                // В Terraria 2 единицы lifeRegen = +1 HP/сек
                float hpPerSec = player.statLifeMax2 * LifeRegenPercentMaxHpPerStack * stacks;
                player.lifeRegen += (int)MathF.Round(hpPerSec * 2f);
            }
        }

        public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
        {
            if (stacks > 0 && DamageBonusPerStack != 0f)
                damage += DamageBonusPerStack * stacks;
        }

        public override void ModifyIncomingDamage(Player player, ref Player.HurtModifiers modifiers, int stacks)
        {
            if (stacks > 0 && IncomingDamageTakenPerStack != 0f)
                modifiers.FinalDamage *= Math.Max(0.1f, 1f + IncomingDamageTakenPerStack * stacks);
        }
    }

    // 1. +5% damage, +4% damage taken
    public sealed class ViciousEdgePerk : StatTradeoffPerk
    {
        public override string DisplayName => "Vicious Edge";
        public override string FlavorQuote => "\"A thinner blade bites deeper—and snaps sooner.\"";
        public override IReadOnlyList<string> BoonLines => new[] { "+5% damage per rank" };
        public override IReadOnlyList<string> TollLines => new[] { "+4% damage taken per rank" };

        protected override float DamageBonusPerStack => 0.05f;
        protected override float IncomingDamageTakenPerStack => 0.04f;
    }

    // 2. +4% damage reduction, -5% damage
    public sealed class IronCallusPerk : StatTradeoffPerk
    {
        public override string DisplayName => "Iron Callus";
        public override string FlavorQuote => "\"Thickened hide dulls both blows and ambition.\"";
        public override IReadOnlyList<string> BoonLines => new[] { "+4% damage reduction per rank" };
        public override IReadOnlyList<string> TollLines => new[] { "-5% damage per rank" };

        protected override float DamageReductionPerStack => 0.04f;
        protected override float DamageBonusPerStack => -0.05f;
    }

    // 3. +7% move speed, -2% damage reduction, -2.5% damage
    public sealed class FleetPulsePerk : StatTradeoffPerk
    {
        public override string DisplayName => "Fleet Pulse";
        public override string FlavorQuote => "\"Drop the heavy plate; outrun the grave.\"";
        public override IReadOnlyList<string> BoonLines => new[] { "+7% movement speed per rank" };
        public override IReadOnlyList<string> TollLines => new[] { "-2% damage reduction and -2.5% damage per rank" };

        protected override float MoveSpeedBonusPerStack => 0.07f;
        protected override float DamageReductionPerStack => -0.02f;
        protected override float DamageBonusPerStack => -0.025f;
    }

    // 4. +6% attack speed, -4% max life
    public sealed class FeverishTempoPerk : StatTradeoffPerk
    {
        public override string DisplayName => "Feverish Tempo";
        public override string FlavorQuote => "\"Faster hands burn the candle from both ends.\"";
        public override IReadOnlyList<string> BoonLines => new[] { "+6% attack speed per rank" };
        public override IReadOnlyList<string> TollLines => new[] { "-4% maximum life per rank" };

        protected override float AttackSpeedBonusPerStack => 0.06f;
        protected override float MaxLifeMultPerStack => -0.04f;
    }

    // 5. +5% critical strike chance, -5% defense
    public sealed class SharpenedCrueltyPerk : StatTradeoffPerk
    {
        public override string DisplayName => "Sharpened Cruelty";
        public override string FlavorQuote => "\"Aim for the seam in the ribs, leave your own unguarded.\"";
        public override IReadOnlyList<string> BoonLines => new[] { "+5% critical strike chance per rank" };
        public override IReadOnlyList<string> TollLines => new[] { "-5% defense per rank" };

        protected override float CritChanceBonusPerStack => 5f;
        protected override float DefenseMultPerStack => -0.05f;
    }

    // 6. +7% defense, -4% movement speed
    public sealed class HollowPlatePerk : StatTradeoffPerk
    {
        public override string DisplayName => "Hollow Plate";
        public override string FlavorQuote => "\"Lead-lined iron anchors the stance and drags the heel.\"";
        public override IReadOnlyList<string> BoonLines => new[] { "+7% defense per rank" };
        public override IReadOnlyList<string> TollLines => new[] { "-4% movement speed per rank" };

        protected override float DefenseMultPerStack => 0.07f;
        protected override float MoveSpeedBonusPerStack => -0.04f;
    }

    // 7. +8 armor penetration, -4% critical strike chance
    public sealed class SerratedGougePerk : StatTradeoffPerk
    {
        public override string DisplayName => "Serrated Gouge";
        public override string FlavorQuote => "\"Brute punctures replace clean, lethal cuts.\"";
        public override IReadOnlyList<string> BoonLines => new[] { "+8 armor penetration per rank" };
        public override IReadOnlyList<string> TollLines => new[] { "-4% critical strike chance per rank" };

        protected override int ArmorPenBonusPerStack => 8;
        protected override float CritChanceBonusPerStack => -4f;
    }

    // 8. +6% max life, -4% attack speed
    public sealed class BloatedVeinPerk : StatTradeoffPerk
    {
        public override string DisplayName => "Bloated Vein";
        public override string FlavorQuote => "\"Heavy blood slows the wrist.\"";
        public override IReadOnlyList<string> BoonLines => new[] { "+6% maximum life per rank" };
        public override IReadOnlyList<string> TollLines => new[] { "-4% attack speed per rank" };

        protected override float MaxLifeMultPerStack => 0.06f;
        protected override float AttackSpeedBonusPerStack => -0.04f;
    }

    // 9. +0.35% max HP/s life regen, +3.5% damage taken
    public sealed class SeepingMarrowPerk : StatTradeoffPerk
    {
        public override string DisplayName => "Seeping Marrow";
        public override string FlavorQuote => "\"Soft bone knits fast and breaks easy.\"";
        public override IReadOnlyList<string> BoonLines => new[] { "+0.35% max life/s regeneration per rank" };
        public override IReadOnlyList<string> TollLines => new[] { "+3.5% damage taken per rank" };

        protected override float LifeRegenPercentMaxHpPerStack => 0.0035f;
        protected override float IncomingDamageTakenPerStack => 0.035f;
    }

    // 10. -7% mana cost & +8% max mana, -2.5% damage reduction
    public sealed class AetherSiphonPerk : StatTradeoffPerk
    {
        public override string DisplayName => "Aether Siphon";
        public override string FlavorQuote => "\"Open veins conduct raw arcana without resistance.\"";
        public override IReadOnlyList<string> BoonLines => new[] { "-7% mana cost and +8% maximum mana per rank" };
        public override IReadOnlyList<string> TollLines => new[] { "-2.5% damage reduction per rank" };

        protected override float ManaCostBonusPerStack => -0.07f;
        protected override float MaxManaMultPerStack => 0.08f;
        protected override float DamageReductionPerStack => -0.025f;
    }
}