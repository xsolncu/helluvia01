#nullable enable
using System;
using helluvia01.Content.Items.Accessories;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>
/// Переиспользуемая система распределения сундучных аксессуаров helluvia01 при генерации мира
/// (TileID.Containers / TileID.Containers2) с гарантированным минимумом и лимитом на мир.
/// </summary>
public sealed class AccessoryChestLootSystem : ModSystem
{
    private readonly record struct ChestLootRule(
        Func<int> ItemTypeResolver,
        int TileType,
        int ChestStyleFrameX,
        int ChanceDenominator,
        int MinGuaranteed,
        int MaxPerWorld);

    private static readonly ChestLootRule[] Rules =
    {
        // Blightglass Phial -> Подземные золотые сундуки (TileFrameX == 1 * 36)
        new(
            ItemTypeResolver: static () => ModContent.ItemType<BlightglassPhial>(),
            TileType: TileID.Containers,
            ChestStyleFrameX: 1 * 36,
            ChanceDenominator: 6,
            MinGuaranteed: 2,
            MaxPerWorld: 8),

        // Blightglass Phial -> Джунглевые сундуки из плюща / Ivy Chest (TileFrameX == 10 * 36)
        new(
            ItemTypeResolver: static () => ModContent.ItemType<BlightglassPhial>(),
            TileType: TileID.Containers,
            ChestStyleFrameX: 10 * 36,
            ChanceDenominator: 4,
            MinGuaranteed: 1,
            MaxPerWorld: 4)
    };

    public override void PostWorldGen()
    {
        for (int r = 0; r < Rules.Length; r++)
            ApplyChestRule(Rules[r]);
    }

    private static void ApplyChestRule(in ChestLootRule rule)
    {
        int itemType = rule.ItemTypeResolver();
        if (itemType <= 0)
            return;

        int placed = 0;
        for (int c = 0; c < Main.maxChests; c++)
        {
            if (placed >= rule.MaxPerWorld)
                break;

            Chest? chest = Main.chest[c];
            if (chest == null)
                continue;

            Tile tile = Framing.GetTileSafely(chest.x, chest.y);
            if (!tile.HasTile || tile.TileType != rule.TileType || tile.TileFrameX != rule.ChestStyleFrameX)
                continue;

            bool forcePlace = placed < rule.MinGuaranteed;
            if (!forcePlace && !WorldGen.genRand.NextBool(Math.Max(1, rule.ChanceDenominator)))
                continue;

            if (TryInsertIntoChest(chest, itemType))
                placed++;
        }
    }

    private static bool TryInsertIntoChest(Chest chest, int itemType)
    {
        for (int slot = 0; slot < Chest.maxItems; slot++)
        {
            if (chest.item[slot].IsAir)
            {
                chest.item[slot].SetDefaults(itemType);
                return true;
            }
        }

        return false;
    }
}

/// <summary>
/// Параллельный дроп сундучных аксессуаров из соответствующих рыболовных ящиков
/// (чтобы предмет можно было получить и в уже сгенерированном мире).
/// </summary>
public sealed class AccessoryCrateLootGlobalItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        int phialType = ModContent.ItemType<BlightglassPhial>();
        if (phialType <= 0)
            return;

        if (item.type is ItemID.GoldenCrate or ItemID.GoldenCrateHard)
            itemLoot.Add(ItemDropRule.Common(phialType, 6));
        else if (item.type is ItemID.JungleFishingCrate or ItemID.JungleFishingCrateHard)
            itemLoot.Add(ItemDropRule.Common(phialType, 4));
    }
}
