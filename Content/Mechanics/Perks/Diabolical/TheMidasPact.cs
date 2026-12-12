#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class TheMidasPact : PerkDefinition
    {
        public const long AnchorPlatinumCopper = 5_000_000L; // 5 Platinum threshold
        public const long MaxScalePlatinumCopper = 50_000_000L; // 50 Platinum curve cap
        public const float SpawnStopHpRatio = 0.35f; // At or below 35% HP, enemy spawns stop completely
        public const float DeathBurnFraction = 0.40f; // 40% of carried wealth is permanently burned on death

        public override string DisplayName => "The Midas Pact";
        public override PerkRarity Rarity => PerkRarity.Diabolical;
        public override int MaxStacks => 3;

        public override string FlavorQuote =>
            "\"Battles are won by men; wars by gold.\"";

        public override IReadOnlyList<string> BoonLines => new[]
        {
            "Up to +33% damage above 5 Platinum; up to +25% move speed at 0 coins",
            "Up to +500% enemy coin drops as HP falls toward 5%",
            "Losing coins on hit grants up to 20% DR; spawns halt at <= 35% HP"
        };

        public override IReadOnlyList<string> TollLines => new[]
        {
            "Up to 9x enemy spawn rate and 4x enemy damage at 100% HP (tapers by 35% HP)",
            "-30% enemy coin drops at 100% HP; up to -33% damage below 5 Platinum and -15% speed at high wealth",
            "Taking hits drops recoverable coins; death permanently burns 40% of your wealth"
        };


        public override ScreenDistortionProfile GetDistortion(Player player, int stacks)
        {
            if (stacks <= 0)
                return ScreenDistortionProfile.None;

            float hpRatio = GetHpRatio(player);
            float highHpPressure = Math.Clamp((hpRatio - SpawnStopHpRatio) / (1f - SpawnStopHpRatio), 0f, 1f);
            float lowHpDesat = Math.Clamp((0.50f - hpRatio) / 0.45f, 0f, 1f);
            float rankScale = GetRankScale(stacks);

            return new ScreenDistortionProfile(
                Desaturate: MathHelper.Lerp(0.10f, 0.45f, lowHpDesat) * rankScale,
                WorldWarp: MathHelper.Lerp(0.04f, 0.28f, highHpPressure) * rankScale,
                Fisheye: MathHelper.Lerp(0f, -0.24f, highHpPressure) * rankScale,
                BlindspotIntensity: MathHelper.Lerp(0.08f, 0.34f, Math.Max(highHpPressure, lowHpDesat * 0.8f)) * rankScale
            );
        }

        public override void PreviewVisual(Player player, int nextRank)
        {
            if (Main.dedServ || Main.myPlayer != player.whoAmI || Main.GameUpdateCount % 36 != 0)
                return;

            ScreenPostProcessSystem.TriggerFisheye(player.MountedCenter, strength: -0.35f, radius: 0.9f, decay: 0.14f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(
                new Color(238, 18, 64),
                peakAlpha: 0.12f,
                fadeInTicks: 2,
                fadeOutTicks: 14,
                worldCenter: player.MountedCenter
            );
        }

        public override void PostUpdateEquips(Player player, int stacks)
        {
            if (stacks <= 0)
                return;

            long wealth = GetTotalWealthCopper(player);
            float speedMult = ComputeMoveSpeedMultiplier(wealth, stacks);
            player.moveSpeed *= speedMult;
        }

        public override void ModifyWeaponDamage(Player player, Item item, ref StatModifier damage, int stacks)
        {
            if (stacks <= 0)
                return;

            long wealth = GetTotalWealthCopper(player);
            float dmgMult = ComputeWealthDamageMultiplier(wealth, stacks);
            damage *= dmgMult;
        }

        public override void ModifyIncomingDamage(Player player, ref Player.HurtModifiers modifiers, int stacks)
        {
            if (stacks <= 0)
                return;

            float hpRatio = GetHpRatio(player);
            float rankScale = GetRankScale(stacks);

            float enemyDmgMult = ComputeEnemyDamageMultiplier(hpRatio, rankScale);
            modifiers.FinalDamage *= enemyDmgMult;

            long wealthBefore = GetTotalWealthCopper(player);
            if (wealthBefore > 0L)
            {
                float dropRatio = Math.Clamp(0.035f + 0.065f * rankScale, 0.035f, 0.12f);
                long targetDrop = Math.Max(1L, (long)(wealthBefore * dropRatio));
                long droppedCopper = ExtractAndSpawnRecoverableCoins(player, targetDrop);

                if (droppedCopper > 0L)
                {
                    float lostShare = Math.Clamp((float)(droppedCopper / (double)wealthBefore), 0f, 1f);
                    float dr = Math.Clamp((float)(Math.Pow(lostShare / 0.10, 0.72) * 0.20), 0f, 0.20f) * rankScale;
                    modifiers.FinalDamage *= (1f - dr);
                }
            }
        }

        public override void OnHurt(Player player, Player.HurtInfo info, int stacks)
        {
            if (stacks <= 0 || Main.dedServ || Main.myPlayer != player.whoAmI)
                return;

            ScreenPostProcessSystem.TriggerPixelSort(
                player.MountedCenter,
                strength: 0.55f * GetRankScale(stacks),
                angle: Main.rand.NextFloat(-0.4f, 0.4f),
                threshold: 0.05f,
                streakLength: 0.22f,
                decay: 0.22f
            );
        }

        public override bool PreKill(
            Player player,
            PerkPlayer perkPlayer,
            double damage,
            int hitDirection,
            bool pvp,
            ref bool playSound,
            ref bool genGore,
            ref PlayerDeathReason damageSource,
            int stacks)
        {
            if (stacks <= 0)
                return true;

            long currentWealth = GetTotalWealthCopper(player);
            if (currentWealth > 0L)
            {
                long burnAmount = Math.Max(1L, (long)(currentWealth * DeathBurnFraction));
                BurnWealthPermanently(player, burnAmount);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.55f, Volume = 0.95f }, player.Center);
                    CombatText.NewText(
                        player.Hitbox,
                        new Color(238, 18, 64),
                        $"BURNED {FormatCoinsShort(burnAmount)}",
                        dramatic: true
                    );
                }
            }

            return true;
        }

        // =====================================================================
        // МНОЖИТЕЛИ СПАВНА, УРОНА ВРАГОВ, МОНЕТ И СТАТОВ ИГРОКА
        // =====================================================================

        public static float GetRankScale(int stacks)
        {
            int clamped = Math.Clamp(stacks, 1, 3);
            return 0.72f + 0.14f * clamped;
        }

        public static float GetHpRatio(Player player)
        {
            if (player.statLifeMax2 <= 0)
                return 1f;

            return Math.Clamp(player.statLife / (float)player.statLifeMax2, 0f, 1f);
        }

        /// Множитель частоты спавна врагов:
        /// 100% HP -> до 9.0x; при HP <= 35% -> 0.0x (спавн полностью останавливается).
        public static float ComputeEnemySpawnMultiplier(float hpRatio, float rankScale = 1f)
        {
            hpRatio = Math.Clamp(hpRatio, 0f, 1f);
            if (hpRatio <= SpawnStopHpRatio)
                return 0f;

            float t = (hpRatio - SpawnStopHpRatio) / (1f - SpawnStopHpRatio); // 0 при 35% HP -> 1 при 100% HP
            float curved = MathF.Pow(t, 1.20f);
            float maxSpawn = Math.Max(1f, 9.0f * Math.Min(rankScale, 1.15f));
            return maxSpawn * curved;
        }

        /// Множитель урона врагов: до 4x при 100% HP, плавно спадает к 1.0x при 35% HP,
        /// при HP <= 5% опускается до 0.75x.
        public static float ComputeEnemyDamageMultiplier(float hpRatio, float rankScale = 1f)
        {
            hpRatio = Math.Clamp(hpRatio, 0f, 1f);

            if (hpRatio >= SpawnStopHpRatio)
            {
                float t = (hpRatio - SpawnStopHpRatio) / (1f - SpawnStopHpRatio);
                float curved = MathF.Pow(t, 1.30f);
                float maxBonus = (4.0f - 1.0f) * rankScale;
                return 1.0f + maxBonus * curved;
            }
            else if (hpRatio >= 0.05f)
            {
                float t = (hpRatio - 0.05f) / (SpawnStopHpRatio - 0.05f);
                return MathHelper.Lerp(0.75f, 1.0f, t);
            }
            else
            {
                return 0.75f;
            }
        }

        /// Множитель выпадающих с врагов монет:
        /// -30% (0.70x) при 100% HP -> растет по мере падения HP и достигает +500% (6.00x) при HP <= 5%.
        public static float ComputeCoinDropMultiplier(float hpRatio, float rankScale = 1f)
        {
            hpRatio = Math.Clamp(hpRatio, 0f, 1f);

            if (hpRatio <= 0.05f)
                return 1.0f + 5.0f * rankScale;

            float t = (1.0f - hpRatio) / 0.95f;
            float curved = MathF.Pow(t, 1.15f);

            float startMult = 1.0f - 0.30f * rankScale;
            float peakMult = 1.0f + 5.00f * rankScale;
            return MathHelper.Lerp(startMult, peakMult, curved);
        }

        /// Урон игрока от общего капитала (точка перелома = 5 платины):
        /// < 5 платины -> до -33% (0.67x); >= 5 платины -> до +33% (1.33x).
        public static float ComputeWealthDamageMultiplier(long totalCopper, int stacks)
        {
            float rankScale = GetRankScale(stacks);

            if (totalCopper < AnchorPlatinumCopper)
            {
                double ratio = Math.Clamp(totalCopper / (double)AnchorPlatinumCopper, 0.0, 1.0);
                float curved = (float)Math.Pow(ratio, 0.65);
                float maxPenalty = 0.33f * rankScale;
                return 1.0f - maxPenalty * (1f - curved);
            }
            else
            {
                long span = Math.Max(1L, MaxScalePlatinumCopper - AnchorPlatinumCopper);
                double over = Math.Clamp((totalCopper - AnchorPlatinumCopper) / (double)span, 0.0, 1.0);
                float curved = (float)Math.Pow(over, 0.60);
                float maxBonus = 0.33f * rankScale;
                return 1.0f + maxBonus * curved;
            }
        }

        /// Скорость бега от капитала:
        /// 0 меди -> +25% (1.25x); 5 платины -> 1.00x; выше 5 платины -> штраф до -15% (0.85x).
        public static float ComputeMoveSpeedMultiplier(long totalCopper, int stacks)
        {
            float rankScale = GetRankScale(stacks);

            if (totalCopper <= 0L)
                return 1.0f + 0.25f * rankScale;

            if (totalCopper < AnchorPlatinumCopper)
            {
                double ratio = Math.Clamp(totalCopper / (double)AnchorPlatinumCopper, 0.0, 1.0);
                float remainingBoon = 1f - (float)Math.Pow(ratio, 0.65);
                return 1.0f + 0.25f * remainingBoon * rankScale;
            }
            else
            {
                long span = Math.Max(1L, MaxScalePlatinumCopper - AnchorPlatinumCopper);
                double over = Math.Clamp((totalCopper - AnchorPlatinumCopper) / (double)span, 0.0, 1.0);
                float penalty = (float)Math.Pow(over, 0.65) * 0.15f * rankScale;
                return Math.Max(0.75f, 1.0f - penalty);
            }
        }

        // =====================================================================
        // ПОДСЧЁТ И ОПЕРАЦИИ С МОНЕТАМИ (ИНВЕНТАРЬ, МУСОР, КОПИЛКА, СЕЙФ)
        // =====================================================================

        public static long GetTotalWealthCopper(Player player)
        {
            long sum = 0L;
            sum += SumCoinsInArray(player.inventory, 58);
            sum += GetCoinCopperValue(player.trashItem);
            sum += SumCoinsInArray(player.bank.item, player.bank.item.Length);
            sum += SumCoinsInArray(player.bank2.item, player.bank2.item.Length);
            return sum;
        }

        private static long SumCoinsInArray(Item[]? items, int count)
        {
            if (items == null)
                return 0L;

            long total = 0L;
            int limit = Math.Min(items.Length, count);
            for (int i = 0; i < limit; i++)
                total += GetCoinCopperValue(items[i]);

            return total;
        }

        public static long GetCoinCopperValue(Item? item)
        {
            if (item == null || item.IsAir || item.stack <= 0)
                return 0L;

            return item.type switch
            {
                ItemID.CopperCoin => item.stack * 1L,
                ItemID.SilverCoin => item.stack * 100L,
                ItemID.GoldCoin => item.stack * 10_000L,
                ItemID.PlatinumCoin => item.stack * 1_000_000L,
                _ => 0L
            };
        }

        private static long ExtractAndSpawnRecoverableCoins(Player player, long amountToDrop)
        {
            long extracted = RemoveCoinsAcrossStorages(player, amountToDrop);
            if (extracted <= 0L || Main.dedServ)
                return extracted;

            SpawnCoinBurst(player, extracted, noGrabDelayTicks: 16);
            return extracted;
        }

        private static void BurnWealthPermanently(Player player, long amountToBurn)
        {
            RemoveCoinsAcrossStorages(player, amountToBurn);
        }

        private static long RemoveCoinsAcrossStorages(Player player, long targetCopper)
        {
            if (targetCopper <= 0L)
                return 0L;

            long currentTotal = GetTotalWealthCopper(player);
            if (currentTotal <= 0L)
                return 0L;

            long toRemove = Math.Min(targetCopper, currentTotal);
            long remainingAfterRemoval = currentTotal - toRemove;

            ClearCoinsInArray(player.inventory, 58);
            if (!player.trashItem.IsAir && IsCoin(player.trashItem.type))
                player.trashItem.TurnToAir();
            ClearCoinsInArray(player.bank.item, player.bank.item.Length);
            ClearCoinsInArray(player.bank2.item, player.bank2.item.Length);

            GiveCopperCoinsToPlayer(player, remainingAfterRemoval);
            return toRemove;
        }

        private static bool IsCoin(int type) =>
            type is ItemID.CopperCoin or ItemID.SilverCoin or ItemID.GoldCoin or ItemID.PlatinumCoin;

        private static void ClearCoinsInArray(Item[]? items, int count)
        {
            if (items == null)
                return;

            int limit = Math.Min(items.Length, count);
            for (int i = 0; i < limit; i++)
            {
                if (items[i] != null && !items[i].IsAir && IsCoin(items[i].type))
                    items[i].TurnToAir();
            }
        }

        private static void GiveCopperCoinsToPlayer(Player player, long copperAmount)
        {
            if (copperAmount <= 0L)
                return;

            long platinum = copperAmount / 1_000_000L;
            copperAmount %= 1_000_000L;

            long gold = copperAmount / 10_000L;
            copperAmount %= 10_000L;

            long silver = copperAmount / 100L;
            long copper = copperAmount % 100L;

            GiveCoinStacks(player, ItemID.PlatinumCoin, platinum);
            GiveCoinStacks(player, ItemID.GoldCoin, gold);
            GiveCoinStacks(player, ItemID.SilverCoin, silver);
            GiveCoinStacks(player, ItemID.CopperCoin, copper);
        }

        private static void GiveCoinStacks(Player player, int coinType, long count)
        {
            while (count > 0L)
            {
                int stackSize = (int)Math.Min(count, 9999L);
                player.QuickSpawnItem(player.GetSource_Misc("TheMidasPact_Coins"), coinType, stackSize);
                count -= stackSize;
            }
        }

        private static void SpawnCoinBurst(Player player, long copperAmount, int noGrabDelayTicks)
        {
            long platinum = copperAmount / 1_000_000L;
            copperAmount %= 1_000_000L;

            long gold = copperAmount / 10_000L;
            copperAmount %= 10_000L;

            long silver = copperAmount / 100L;
            long copper = copperAmount % 100L;

            SpawnTypedCoinDrops(player, ItemID.PlatinumCoin, platinum, noGrabDelayTicks);
            SpawnTypedCoinDrops(player, ItemID.GoldCoin, gold, noGrabDelayTicks);
            SpawnTypedCoinDrops(player, ItemID.SilverCoin, silver, noGrabDelayTicks);
            SpawnTypedCoinDrops(player, ItemID.CopperCoin, copper, noGrabDelayTicks);
        }

     public static void SpawnBonusCoinsAt(Rectangle area, IEntitySource source, long copperAmount)
        {
            if (copperAmount <= 0L || Main.dedServ)
                return;

            long platinum = copperAmount / 1_000_000L;
            copperAmount %= 1_000_000L;

            long gold = copperAmount / 10_000L;
            copperAmount %= 10_000L;

            long silver = copperAmount / 100L;
            long copper = copperAmount % 100L;

            SpawnCoinsInRect(source, area, ItemID.PlatinumCoin, platinum, 0);
            SpawnCoinsInRect(source, area, ItemID.GoldCoin, gold, 0);
            SpawnCoinsInRect(source, area, ItemID.SilverCoin, silver, 0);
            SpawnCoinsInRect(source, area, ItemID.CopperCoin, copper, 0);
        }

        private static void SpawnCoinsInRect(IEntitySource source, Rectangle area, int coinType, long count, int noGrabDelayTicks)
        {
            while (count > 0L)
            {
                int stack = (int)Math.Min(count, 999L);
                Vector2 spawnPos = new(
                    Main.rand.Next(area.Left, Math.Max(area.Left + 1, area.Right)),
                    Main.rand.Next(area.Top, Math.Max(area.Top + 1, area.Bottom))
                );
                int idx = Item.NewItem(
                    source,
                    spawnPos,
                    coinType,
                    stack,
                    noBroadcast: false,
                    prefixGiven: 0,
                    noGrabDelay: noGrabDelayTicks > 0
                );
                if (idx >= 0 && idx < Main.maxItems)
                {
                    Item item = Main.item[idx];
                    item.velocity = new Vector2(Main.rand.NextFloat(-4.5f, 4.5f), Main.rand.NextFloat(-6.5f, -2.0f));
                    item.noGrabDelay = noGrabDelayTicks;
                }
                count -= stack;
            }
        }

        private static void SpawnTypedCoinDrops(Player player, int coinType, long count, int noGrabDelayTicks)
        {
            SpawnCoinsInRect(player.GetSource_Misc("TheMidasPact_LostCoin"), player.Hitbox, coinType, count, noGrabDelayTicks);
        }

        private static string FormatCoinsShort(long copper)
        {
            if (copper >= 1_000_000L)
                return $"{copper / 1_000_000.0:0.##}P";
            if (copper >= 10_000L)
                return $"{copper / 10_000.0:0.##}G";
            if (copper >= 100L)
                return $"{copper / 100.0:0.##}S";
            return $"{copper}C";
        }
    }
    
}