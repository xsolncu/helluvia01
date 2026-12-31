#nullable enable
using helluvia01.Content.Items.Accessories;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Accessories;

/// <summary>
/// Условие глобального сверх-редкого дропа Witchblood: Хардмод после победы над хотя бы одним мех-боссом.
/// </summary>
public sealed class PostFirstMechHardmodeCondition : IItemDropRuleCondition
{
    private readonly bool _showInBestiary;
    private readonly bool _blockStatueSpawns;
    private readonly bool _requireClassicNonExpert;

    public PostFirstMechHardmodeCondition(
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
        if (!Main.hardMode || !NPC.downedMechBossAny)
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

    public string GetConditionDescription() => "In Hardmode after defeating a Mechanical Boss";
}

/// <summary>
/// Сверх-редкий глобальный дроп Witchblood в Хардмоде после 1-го мех-босса:
/// - 1 / 10000 с любых обычных враждебных врагов (без статуй и криттеров);
/// - 1 / 120 с боссов в Classic (и 1 / 120 из Hardmode Boss Bags в Expert/Master).
/// </summary>
public sealed class WitchbloodLootGlobalNPC : GlobalNPC
{
    public const int NormalEnemyDropDenominator = 10000;
    public const int BossDropDenominator = 120;

    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        int beltType = ModContent.ItemType<Witchblood>();
        if (beltType <= 0)
            return;

        if (npc.friendly || npc.townNPC || NPCID.Sets.CountsAsCritter[npc.type])
            return;

        bool isBoss = npc.boss || (npc.type >= 0 && npc.type < NPCID.Sets.ShouldBeCountedAsBoss.Length && NPCID.Sets.ShouldBeCountedAsBoss[npc.type]);
        if (isBoss)
        {
            npcLoot.Add(ItemDropRule.ByCondition(
                new PostFirstMechHardmodeCondition(showInBestiary: false, blockStatueSpawns: true, requireClassicNonExpert: true),
                beltType,
                BossDropDenominator));
        }
        else
        {
            npcLoot.Add(ItemDropRule.ByCondition(
                new PostFirstMechHardmodeCondition(showInBestiary: false, blockStatueSpawns: true, requireClassicNonExpert: false),
                beltType,
                NormalEnemyDropDenominator));
        }
    }
}

public sealed class WitchbloodLootGlobalItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        int beltType = ModContent.ItemType<Witchblood>();
        if (beltType <= 0)
            return;

        if (item.type > 0
            && item.type < ItemID.Sets.BossBag.Length
            && ItemID.Sets.BossBag[item.type]
            && !ItemID.Sets.PreHardmodeLikeBossBag[item.type])
        {
            itemLoot.Add(ItemDropRule.ByCondition(
                new PostFirstMechHardmodeCondition(showInBestiary: true, blockStatueSpawns: false, requireClassicNonExpert: false),
                beltType,
                WitchbloodLootGlobalNPC.BossDropDenominator));
        }
    }
}
