#nullable enable
using helluvia01.Content.Items.Currency;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Forging;

/// <summary>
/// Глобальный ультра-редкий дроп Alkahest Orb в Хардмоде:
/// - 1 / 5,000 (0.02%) с любых обычных враждебных врагов (без статуй, криттеров и врагов с value <= 0);
/// - 1 / 100 (1.0%) с Хардмод-боссов (Classic) и из Хардмод-мешков боссов (Expert/Master).
/// </summary>
public sealed class AlkahestLootGlobalNPC : GlobalNPC
{
    public const int NormalEnemyDropDenominator = 5000;
    public const int BossDropDenominator = 100;

    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        int orbType = ModContent.ItemType<AlkahestOrb>();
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

public sealed class AlkahestLootGlobalItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        int orbType = ModContent.ItemType<AlkahestOrb>();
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
                AlkahestLootGlobalNPC.BossDropDenominator));
        }
    }
}
