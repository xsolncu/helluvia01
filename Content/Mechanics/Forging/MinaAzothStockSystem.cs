#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using helluvia01.Content.Items.Currency;
using helluvia01.Content.NPCs.Town;

namespace helluvia01.Content.Mechanics.Forging;

/// <summary>
/// Управляет лимитированным стоком сфер ковки в магазине городского NPC Мины (MinaTheWitch):
/// - Azoth Orb: в Хардмоде каждые 2 часа реального геймплея пополняется до 5 шт по 100 Platinum;
/// - Alkahest Orb: в Хардмоде каждые 2 часа реального геймплея пополняется до 1 шт за 500 Platinum;
/// - Таймеры тикают строго по PostUpdateWorld (не ускоряются кроватью/часами и сохраняются в мире между перезаходами);
/// - При покупке последнего экземпляра товар мгновенно убирается с полки до следующего завоза.
/// </summary>
public sealed class MinaAzothStockSystem : ModSystem
{
    public const int RestockIntervalTicks = 2 * 60 * 60 * 60; // 2 часа реального геймплея (432 000 тиков при 60 TPS)

    public const int MaxStock = 5;
    public static int MinaBuyPriceCopper => Item.buyPrice(platinum: 100);

    public const int AlkahestMaxStock = 1;
    public static int MinaAlkahestBuyPriceCopper => Item.buyPrice(platinum: 500);

    public static int CurrentStock { get; private set; }
    public static int TicksUntilRestock { get; private set; } = RestockIntervalTicks;
    private static bool _hardmodeSeeded;

    public static int AlkahestCurrentStock { get; private set; }
    public static int AlkahestTicksUntilRestock { get; private set; } = RestockIntervalTicks;
    private static bool _alkahestSeeded;

    public static readonly Condition HasStockInHardmode = new(
        Language.GetOrRegister("Mods.helluvia01.Conditions.MinaAzothStock", () => "In Hardmode while Mina has Azoth Orbs in stock"),
        () => Main.hardMode && CurrentStock > 0);

    public static readonly Condition HasAlkahestStockInHardmode = new(
        Language.GetOrRegister("Mods.helluvia01.Conditions.MinaAlkahestStock", () => "In Hardmode while Mina has an Alkahest Orb in stock"),
        () => Main.hardMode && AlkahestCurrentStock > 0);

    public override void ClearWorld()
    {
        CurrentStock = 0;
        TicksUntilRestock = RestockIntervalTicks;
        _hardmodeSeeded = false;

        AlkahestCurrentStock = 0;
        AlkahestTicksUntilRestock = RestockIntervalTicks;
        _alkahestSeeded = false;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        tag["MinaAzothStockV1"] = CurrentStock;
        tag["MinaAzothTimerV1"] = TicksUntilRestock;
        tag["MinaAzothSeededV1"] = _hardmodeSeeded;

        tag["MinaAlkahestStockV1"] = AlkahestCurrentStock;
        tag["MinaAlkahestTimerV1"] = AlkahestTicksUntilRestock;
        tag["MinaAlkahestSeededV1"] = _alkahestSeeded;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        _hardmodeSeeded = tag.TryGet("MinaAzothSeededV1", out bool seeded) && seeded;
        CurrentStock = tag.TryGet("MinaAzothStockV1", out int stock)
            ? Math.Clamp(stock, 0, MaxStock)
            : 0;
        TicksUntilRestock = tag.TryGet("MinaAzothTimerV1", out int timer)
            ? Math.Clamp(timer, 1, RestockIntervalTicks)
            : RestockIntervalTicks;

        _alkahestSeeded = tag.TryGet("MinaAlkahestSeededV1", out bool alkSeeded) && alkSeeded;
        AlkahestCurrentStock = tag.TryGet("MinaAlkahestStockV1", out int alkStock)
            ? Math.Clamp(alkStock, 0, AlkahestMaxStock)
            : 0;
        AlkahestTicksUntilRestock = tag.TryGet("MinaAlkahestTimerV1", out int alkTimer)
            ? Math.Clamp(alkTimer, 1, RestockIntervalTicks)
            : RestockIntervalTicks;
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(_hardmodeSeeded);
        writer.Write((byte)Math.Clamp(CurrentStock, 0, MaxStock));
        writer.Write(TicksUntilRestock);

        writer.Write(_alkahestSeeded);
        writer.Write((byte)Math.Clamp(AlkahestCurrentStock, 0, AlkahestMaxStock));
        writer.Write(AlkahestTicksUntilRestock);
    }

    public override void NetReceive(BinaryReader reader)
    {
        _hardmodeSeeded = reader.ReadBoolean();
        CurrentStock = Math.Clamp((int)reader.ReadByte(), 0, MaxStock);
        TicksUntilRestock = Math.Clamp(reader.ReadInt32(), 1, RestockIntervalTicks);

        _alkahestSeeded = reader.ReadBoolean();
        AlkahestCurrentStock = Math.Clamp((int)reader.ReadByte(), 0, AlkahestMaxStock);
        AlkahestTicksUntilRestock = Math.Clamp(reader.ReadInt32(), 1, RestockIntervalTicks);
    }

    public override void PostUpdateWorld()
    {
        if (!Main.hardMode)
            return;

        bool dirty = false;

        // 1. Azoth Orb (5 шт / 100 Platinum / 2ч)
        if (!_hardmodeSeeded)
        {
            _hardmodeSeeded = true;
            CurrentStock = MaxStock;
            TicksUntilRestock = RestockIntervalTicks;
            dirty = true;
        }
        else
        {
            if (TicksUntilRestock > 0)
                TicksUntilRestock--;

            if (TicksUntilRestock <= 0)
            {
                TicksUntilRestock = RestockIntervalTicks;
                bool gainedStock = CurrentStock < MaxStock;
                CurrentStock = MaxStock;
                dirty = true;

                if (gainedStock && NPC.AnyNPCs(ModContent.NPCType<MinaTheWitch>()))
                    BroadcastRestock("[Mina]: Five fresh Azoth Orbs just materialized on my shelves (100 Platinum each).", new Color(118, 232, 255));
            }
        }

        // 2. Alkahest Orb (1 шт / 500 Platinum / 2ч)
        if (!_alkahestSeeded)
        {
            _alkahestSeeded = true;
            AlkahestCurrentStock = AlkahestMaxStock;
            AlkahestTicksUntilRestock = RestockIntervalTicks;
            dirty = true;
        }
        else
        {
            if (AlkahestTicksUntilRestock > 0)
                AlkahestTicksUntilRestock--;

            if (AlkahestTicksUntilRestock <= 0)
            {
                AlkahestTicksUntilRestock = RestockIntervalTicks;
                bool gainedAlkahest = AlkahestCurrentStock < AlkahestMaxStock;
                AlkahestCurrentStock = AlkahestMaxStock;
                dirty = true;

                if (gainedAlkahest && NPC.AnyNPCs(ModContent.NPCType<MinaTheWitch>()))
                    BroadcastRestock("[Mina]: An Alkahest Orb just condensed on my shelf (500 Platinum).", new Color(96, 245, 174));
            }
        }

        if (dirty && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    private static void BroadcastRestock(string msg, Color col)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            Main.NewText(msg, col);
        else if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(msg), col);
    }

    public static void ConsumeOneFromStock(Item[]? shopInventory)
    {
        if (CurrentStock > 0)
            CurrentStock--;

        if (CurrentStock <= 0 && shopInventory != null)
            ClearItemTypeFromShop(shopInventory, ModContent.ItemType<AzothOrb>());
    }

    public static void ConsumeOneAlkahestFromStock(Item[]? shopInventory)
    {
        if (AlkahestCurrentStock > 0)
            AlkahestCurrentStock--;

        if (AlkahestCurrentStock <= 0 && shopInventory != null)
            ClearItemTypeFromShop(shopInventory, ModContent.ItemType<AlkahestOrb>());
    }

    private static void ClearItemTypeFromShop(Item[] shopInventory, int itemType)
    {
        for (int i = 0; i < shopInventory.Length; i++)
        {
            if (shopInventory[i] != null && !shopInventory[i].IsAir && shopInventory[i].type == itemType)
                shopInventory[i].TurnToAir();
        }
    }

    public static string FormatTimeUntilRestock() => FormatTicksAsClock(TicksUntilRestock);

    public static string FormatTimeUntilAlkahestRestock() => FormatTicksAsClock(AlkahestTicksUntilRestock);

    private static string FormatTicksAsClock(int ticks)
    {
        int totalSeconds = Math.Max(0, (ticks + 59) / 60);
        int hours = totalSeconds / 3600;
        int minutes = (totalSeconds % 3600) / 60;
        int seconds = totalSeconds % 60;
        return $"{hours:00}:{minutes:00}:{seconds:00}";
    }
}

/// <summary>
/// Контролирует лимит покупки Azoth Orb и Alkahest Orb у Мины (включая защиту при зажатом ПКМ на стопку).
/// </summary>
public sealed class MinaAzothShopPlayer : ModPlayer
{
    public override bool CanBuyItem(NPC vendor, Item[] shopInventory, Item item)
    {
        if (vendor.type == ModContent.NPCType<MinaTheWitch>())
        {
            if (item.type == ModContent.ItemType<AzothOrb>())
                return Main.hardMode && MinaAzothStockSystem.CurrentStock > 0;

            if (item.type == ModContent.ItemType<AlkahestOrb>())
                return Main.hardMode && MinaAzothStockSystem.AlkahestCurrentStock > 0;
        }

        return base.CanBuyItem(vendor, shopInventory, item);
    }

    public override void PostBuyItem(NPC vendor, Item[] shopInventory, Item item)
    {
        if (vendor.type == ModContent.NPCType<MinaTheWitch>())
        {
            if (item.type == ModContent.ItemType<AzothOrb>())
                MinaAzothStockSystem.ConsumeOneFromStock(shopInventory);
            else if (item.type == ModContent.ItemType<AlkahestOrb>())
                MinaAzothStockSystem.ConsumeOneAlkahestFromStock(shopInventory);
        }
    }
}

/// <summary>
/// Показывает оставшийся сток Мины и таймер до следующего завоза прямо в тултипе товара в магазине.
/// </summary>
public sealed class MinaAzothShopTooltipGlobalItem : GlobalItem
{
    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (Main.dedServ || !item.isAShopItem)
            return;

        if (item.type == ModContent.ItemType<AzothOrb>())
        {
            string stockLine =
                $"[c/66E8FF:Mina's Stock:] [c/FFE082:{MinaAzothStockSystem.CurrentStock} / {MinaAzothStockSystem.MaxStock}] remaining · Restocks in [c/FFE082:{MinaAzothStockSystem.FormatTimeUntilRestock()}]";

            tooltips.Add(new TooltipLine(Mod, "MinaAzothStockLine", stockLine)
            {
                OverrideColor = new Color(188, 232, 255)
            });
        }
        else if (item.type == ModContent.ItemType<AlkahestOrb>())
        {
            string stockLine =
                $"[c/56F29A:Mina's Stock:] [c/FFE082:{MinaAzothStockSystem.AlkahestCurrentStock} / {MinaAzothStockSystem.AlkahestMaxStock}] remaining · Restocks in [c/FFE082:{MinaAzothStockSystem.FormatTimeUntilAlkahestRestock()}]";

            tooltips.Add(new TooltipLine(Mod, "MinaAlkahestStockLine", stockLine)
            {
                OverrideColor = new Color(184, 248, 214)
            });
        }
    }
}

/// <summary>
/// Подключает продажу Azoth Orb (5 шт / 100 Platinum) и Alkahest Orb (1 шт / 500 Platinum) к городскому NPC Мине
/// через GlobalNPC, не изменяя исходник MinaTheWitch.cs.
/// </summary>
public sealed class MinaAzothShopGlobalNPC : GlobalNPC
{
    public override void ModifyShop(NPCShop shop)
    {
        if (shop.NpcType != ModContent.NPCType<MinaTheWitch>())
            return;

        shop.Add(
            new Item(ModContent.ItemType<AzothOrb>())
            {
                shopCustomPrice = MinaAzothStockSystem.MinaBuyPriceCopper
            },
            MinaAzothStockSystem.HasStockInHardmode);

        shop.Add(
            new Item(ModContent.ItemType<AlkahestOrb>())
            {
                shopCustomPrice = MinaAzothStockSystem.MinaAlkahestBuyPriceCopper
            },
            MinaAzothStockSystem.HasAlkahestStockInHardmode);
    }

    public override void GetChat(NPC npc, ref string chat)
    {
        if (npc.type != ModContent.NPCType<MinaTheWitch>() || !Main.hardMode)
            return;

        if (MinaAzothStockSystem.CurrentStock > 0)
        {
            chat += $"\n[c/66E8FF:Azoth Orbs:] {MinaAzothStockSystem.CurrentStock}/{MinaAzothStockSystem.MaxStock} (100 Platinum · restocks in {MinaAzothStockSystem.FormatTimeUntilRestock()}).";
        }
        else
        {
            chat += $"\n[c/B8A8CC:Azoth Orbs sold out.] Next {MinaAzothStockSystem.MaxStock} arrive in [c/FFE082:{MinaAzothStockSystem.FormatTimeUntilRestock()}].";
        }

        if (MinaAzothStockSystem.AlkahestCurrentStock > 0)
        {
            chat += $"\n[c/56F29A:Alkahest Orb:] {MinaAzothStockSystem.AlkahestCurrentStock}/{MinaAzothStockSystem.AlkahestMaxStock} (500 Platinum · restocks in {MinaAzothStockSystem.FormatTimeUntilAlkahestRestock()}).";
        }
        else
        {
            chat += $"\n[c/B8A8CC:Alkahest Orb sold out.] Next 1 arrives in [c/FFE082:{MinaAzothStockSystem.FormatTimeUntilAlkahestRestock()}].";
        }
    }
}
