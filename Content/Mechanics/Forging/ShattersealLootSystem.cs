#nullable enable
using helluvia01.Content.Items.Currency;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Forging;

/// <summary>
/// Условие выпадения сфер ковки в Хардмоде (любые враждебные враги с наградой / боссы, без статуй и криттеров).
/// </summary>
public sealed class HardmodeFractureDropCondition : IItemDropRuleCondition
{
    private readonly bool _showInBestiary;
    private readonly bool _blockStatueSpawns;
    private readonly bool _requireClassicNonExpert;

    public HardmodeFractureDropCondition(
        bool showInBestiary = true,
        bool blockStatueSpawns = true,
        bool requireClassicNonExpert = false)
    {
        _showInBestiary = showInBestiary;
        _blockStatueSpawns = blockStatueSpawns;
        _requireClassicNonExpert = requireClassicNonExpert;
    }

    public bool CanDrop(DropAttemptInfo info)
    {
        if (!Main.hardMode)
            return false;

        if (_requireClassicNonExpert && Main.expertMode)
            return false;

        if (info.npc != null)
        {
            if (_blockStatueSpawns && info.npc.SpawnedFromStatue)
                return false;
            if (info.npc.friendly || info.npc.townNPC || info.npc.CountsAsACritter)
                return false;
            if (!info.npc.boss && info.npc.value <= 0f)
                return false;
        }

        return true;
    }

    public bool CanShowItemDropInUI() => _showInBestiary;

    public string GetConditionDescription() => "In Hardmode";
}

/// <summary>
/// Глобальный редкий дроп Shatterseal Orb в Хардмоде:
/// - 1 / 357 (0.28%) с любых обычных враждебных врагов;
/// - 1 / 80 (1.25%) с боссов (Classic) и из Хардмод-мешков боссов (Expert/Master).
/// </summary>
public sealed class ShattersealLootGlobalNPC : GlobalNPC
{
    public const int NormalEnemyDropDenominator = 357;
    public const int BossDropDenominator = 80;

    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        int orbType = ModContent.ItemType<ShattersealOrb>();
        if (orbType <= 0)
            return;

        if (npc.friendly || npc.townNPC || NPCID.Sets.CountsAsCritter[npc.type])
            return;

        bool isBoss = npc.boss || (npc.type >= 0 && npc.type < NPCID.Sets.ShouldBeCountedAsBoss.Length && NPCID.Sets.ShouldBeCountedAsBoss[npc.type]);
        if (isBoss)
        {
            npcLoot.Add(ItemDropRule.ByCondition(
                new HardmodeFractureDropCondition(showInBestiary: false, blockStatueSpawns: true, requireClassicNonExpert: true),
                orbType,
                BossDropDenominator));
        }
        else
        {
            npcLoot.Add(ItemDropRule.ByCondition(
                new HardmodeFractureDropCondition(showInBestiary: false, blockStatueSpawns: true, requireClassicNonExpert: false),
                orbType,
                NormalEnemyDropDenominator));
        }
    }
}

public sealed class ShattersealLootGlobalItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        int orbType = ModContent.ItemType<ShattersealOrb>();
        if (orbType <= 0)
            return;

        if (item.type > 0
            && item.type < ItemID.Sets.BossBag.Length
            && ItemID.Sets.BossBag[item.type]
            && !ItemID.Sets.PreHardmodeLikeBossBag[item.type])
        {
            itemLoot.Add(ItemDropRule.ByCondition(
                new HardmodeFractureDropCondition(showInBestiary: true, blockStatueSpawns: false, requireClassicNonExpert: false),
                orbType,
                ShattersealLootGlobalNPC.BossDropDenominator));
        }
    }
}
