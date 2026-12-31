#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.Utilities;

namespace helluvia01.Content.Mechanics.Forging;

/// <summary>Результат успешного запечатывания модификатора (имя, цвет и HEX для VFX/CombatText).</summary>
public readonly record struct FractureResult(
    string ModLabel,
    Color AccentColor,
    string HexColor);

/// <summary>Результат успешной перековки модификаторов (заголовок, акцентный цвет, флаг джекпота и интенсивность VFX).</summary>
public readonly record struct RerollResult(
    string Headline,
    Color AccentColor,
    bool IsJackpot,
    int TierIntensity = 1);

/// <summary>Описание одного слота модификатора для выборочной перековки (Alkahest Orb и будущие целевые сферы).</summary>
public readonly record struct SelectiveSlotInfo(
    int SlotIndex,
    string Label,
    string Detail,
    Color AccentColor,
    string HexColor,
    bool IsLocked,
    string? LockReason = null);

/// <summary>
/// Переиспользуемый контракт для любых PoE-подобных предметов мода, поддерживающих запечатывание модификатора (SEALED).
/// Любой новый предмет просто реализует этот интерфейс — сама сфера ShattersealOrb подхватывает его автоматически.
/// </summary>
public interface IFracturableItem
{
    bool IsFractured { get; }
    bool CanBeFractured(out string failReason);
    bool TryApplyFracture(Player player, UnifiedRandom rand, out FractureResult result);
    bool TryClearFracture(Player player, out string clearedLabel);
}

/// <summary>
/// Переиспользуемый контракт для любых предметов мода с полной перековкой модификаторов через AzothOrb.
/// </summary>
public interface IRerollableItem
{
    bool CanBeRerolled(out string failReason);
    bool TryApplyReroll(Player player, UnifiedRandom rand, out RerollResult result);
    string? GetRerollActionDescription();
}

/// <summary>
/// Переиспользуемый контракт для любых предметов мода с выборочной перековкой ОДНОГО выбранного модификатора (AlkahestOrb).
/// </summary>
public interface ISelectiveRerollableItem
{
    string SelectiveHeaderTitle { get; }
    bool CanOpenSelectiveReroll(out string failReason);
    void FillSelectiveSlots(List<SelectiveSlotInfo> destination);
    string? GetSelectiveFooterSummary();
    bool TryRerollSingleSlot(int slotIndex, Player player, UnifiedRandom rand, out RerollResult result, out string? failReason);
}

/// <summary>
/// Общий контракт для любых крафт-сфер в духе PoE (Shatterseal, Azoth, Alkahest и будущие сферы),
/// применяемых через "взять сферу на курсор -> ПКМ по целевому предмету в инвентаре".
/// </summary>
public interface ICraftingCurrencyOrb
{
    bool TryUseOnTargetItem(Player player, Item orbItem, Item targetItem, out bool consumeOrb);
    string? GetHoverHintForTarget(Item targetItem);
}

/// <summary>
/// Расширение для интерактивных сфер, открывающих компактный UI-выбор слота (например, AlkahestOrb).
/// </summary>
public interface IInteractiveCurrencyOrb : ICraftingCurrencyOrb
{
    bool TryOpenOnSlot(Player player, Item orbItem, Item[] inv, int context, int slot);
}

/// <summary>
/// Вспомогательные методы подсчёта, списания и сетевой синхронизации крафт-сфер.
/// </summary>
public static class CurrencyOrbHelpers
{
    public static int CountAvailableOrbs(Player player, int orbItemType)
    {
        if (orbItemType <= 0)
            return 0;

        int total = 0;
        if (!Main.mouseItem.IsAir && Main.mouseItem.type == orbItemType)
            total += Main.mouseItem.stack;

        for (int i = 0; i < 58 && i < player.inventory.Length; i++)
        {
            Item it = player.inventory[i];
            if (!it.IsAir && it.type == orbItemType)
                total += it.stack;
        }

        return total;
    }

    public static bool TryConsumeOneOrb(Player player, int orbItemType)
    {
        if (orbItemType <= 0)
            return false;

        if (!Main.mouseItem.IsAir && Main.mouseItem.type == orbItemType && Main.mouseItem.stack > 0)
        {
            Main.mouseItem.stack--;
            if (Main.mouseItem.stack <= 0)
                Main.mouseItem.TurnToAir();
            return true;
        }

        for (int i = 0; i < 58 && i < player.inventory.Length; i++)
        {
            Item it = player.inventory[i];
            if (!it.IsAir && it.type == orbItemType && it.stack > 0)
            {
                it.stack--;
                if (it.stack <= 0)
                    it.TurnToAir();
                return true;
            }
        }

        return false;
    }

    public static void SyncModifiedSlot(Player player, Item target, int context, int slot)
    {
        target.NetStateChanged();
        if (Main.netMode == NetmodeID.MultiplayerClient
            && context == ItemSlot.Context.ChestItem
            && player.chest >= 0)
        {
            NetMessage.SendData(MessageID.SyncChestItem, -1, -1, null, player.chest, slot);
        }
    }
}

/// <summary>
/// Единый хук Terraria.UI.ItemSlot.RightClick(Item[], int, int) через MonoModHooks:
/// позволяет применять любые ICraftingCurrencyOrb / IInteractiveCurrencyOrb прямо с курсора ПКМ по предметам в инвентаре/сундуках/банках,
/// не мешая ванильному стаканию и защищая магазины/мусорку/слоты экипировки.
/// </summary>
public sealed class CurrencyOrbSlotHookSystem : ModSystem
{
    private delegate void RightClickOriginal(Item[] inv, int context, int slot);
    private delegate void RightClickHook(RightClickOriginal orig, Item[] inv, int context, int slot);

    public override void Load()
    {
        if (Main.dedServ)
            return;

        MethodInfo? method = typeof(ItemSlot).GetMethod(
            "RightClick",
            BindingFlags.Public | BindingFlags.Static,
            null,
            new[] { typeof(Item[]), typeof(int), typeof(int) },
            null);

        if (method == null)
        {
            Mod.Logger.Warn("[CurrencyOrbSlotHookSystem] Could not locate ItemSlot.RightClick(Item[], int, int).");
            return;
        }

        try
        {
            MonoModHooks.Add(method, (RightClickHook)AroundRightClick);
        }
        catch (Exception ex)
        {
            Mod.Logger.Warn("[CurrencyOrbSlotHookSystem] Failed to hook ItemSlot.RightClick: " + ex);
        }
    }

    private static bool IsSafeCurrencyContext(int context) =>
        context is ItemSlot.Context.InventoryItem
            or ItemSlot.Context.BankItem
            or ItemSlot.Context.ChestItem;

    private static void AroundRightClick(RightClickOriginal orig, Item[] inv, int context, int slot)
    {
        if (!Main.dedServ
            && Main.mouseRight
            && Main.mouseRightRelease
            && !Main.mouseItem.IsAir
            && Main.mouseItem.ModItem is ICraftingCurrencyOrb orb
            && IsSafeCurrencyContext(context)
            && inv != null
            && (uint)slot < (uint)inv.Length)
        {
            Item target = inv[slot];
            if (!target.IsAir && target.type != Main.mouseItem.type)
            {
                Player player = Main.LocalPlayer;
                if (player != null && player.active)
                {
                    if (orb is IInteractiveCurrencyOrb interactive)
                    {
                        if (interactive.TryOpenOnSlot(player, Main.mouseItem, inv, context, slot))
                        {
                            Main.mouseRightRelease = false;
                            return;
                        }
                    }

                    bool handled = orb.TryUseOnTargetItem(player, Main.mouseItem, target, out bool consumeOrb);
                    if (handled)
                    {
                        Main.mouseRightRelease = false;
                        if (consumeOrb)
                        {
                            Main.mouseItem.stack--;
                            if (Main.mouseItem.stack <= 0)
                                Main.mouseItem.TurnToAir();

                            CurrencyOrbHelpers.SyncModifiedSlot(player, target, context, slot);
                        }
                        return;
                    }
                }
            }
        }

        orig(inv, context, slot);
    }
}

/// <summary>
/// Показывает живую подсказку в тултипе целевого предмета, пока игрок держит ICraftingCurrencyOrb на курсоре.
/// </summary>
public sealed class CurrencyOrbHoverHintGlobalItem : GlobalItem
{
    public override void ModifyTooltips(Item item, List<TooltipLine> tooltips)
    {
        if (Main.dedServ || Main.mouseItem.IsAir || Main.mouseItem.ModItem is not ICraftingCurrencyOrb orb)
            return;

        if (item.type == Main.mouseItem.type)
            return;

        string? hint = orb.GetHoverHintForTarget(item);
        if (string.IsNullOrEmpty(hint))
            return;

        tooltips.Add(new TooltipLine(Mod, "CurrencyOrbHoverHint", hint)
        {
            OverrideColor = new Color(255, 206, 108)
        });
    }
}
