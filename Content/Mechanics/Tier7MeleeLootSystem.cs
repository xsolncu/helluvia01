#nullable enable
using helluvia01.Content.Items.Weapons.Melee;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Регистрация дропа всех оружий Тира 7 (Early Post-Moon Lord: Moon Lord / Ravager / Profaned Guardians / Providence).
/// </summary>
public sealed class Tier7MeleeBossLootNPC : GlobalNPC
{
    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        int pantheon = ModContent.ItemType<SovereignsPantheon>();
        int bloodstoneAnathema = ModContent.ItemType<BloodstoneAnathema>();
        int profanedAegis = ModContent.ItemType<ProfanedSanctumAegis>();
        int elysianSunbreaker = ModContent.ItemType<ElysianSunbreaker>();

        // 1. Sovereign's Pantheon -> Post-Moon Lord
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MoonLordCore, pantheon, chanceDenominator: 3);

        // 2. Bloodstone Anathema -> Post-Ravager (Calamity) + Moon Lord фоллбек
        int ravagerNpc = MeleeCrossMod.CalamityNpc("RavagerBody");
        if (ravagerNpc > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, ravagerNpc, bloodstoneAnathema, chanceDenominator: 2);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MoonLordCore, bloodstoneAnathema, chanceDenominator: 4);

        // 3. Profaned Sanctum Aegis -> Post-Profaned Guardians (Calamity) + Moon Lord фоллбек
        int pgCommander = MeleeCrossMod.CalamityNpc("ProfanedGuardianCommander");
        if (pgCommander > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, pgCommander, profanedAegis, chanceDenominator: 2);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MoonLordCore, profanedAegis, chanceDenominator: 4);

        // 4. Elysian Sunbreaker -> Post-Providence (Calamity) + Moon Lord фоллбек
        int provNpc = MeleeCrossMod.CalamityNpc("Providence");
        if (provNpc > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, provNpc, elysianSunbreaker, chanceDenominator: 2);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MoonLordCore, elysianSunbreaker, chanceDenominator: 5);
    }
}

public sealed class Tier7MeleeBossBagLootItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        int pantheon = ModContent.ItemType<SovereignsPantheon>();
        int bloodstoneAnathema = ModContent.ItemType<BloodstoneAnathema>();
        int profanedAegis = ModContent.ItemType<ProfanedSanctumAegis>();
        int elysianSunbreaker = ModContent.ItemType<ElysianSunbreaker>();

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.MoonLordBossBag, pantheon, chanceDenominator: 3);

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("RavagerBag"), bloodstoneAnathema, chanceDenominator: 2);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.MoonLordBossBag, bloodstoneAnathema, chanceDenominator: 4);

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("ProfanedGuardiansBag"), profanedAegis, chanceDenominator: 2);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.MoonLordBossBag, profanedAegis, chanceDenominator: 4);

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("ProvidenceBag"), elysianSunbreaker, chanceDenominator: 2);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.MoonLordBossBag, elysianSunbreaker, chanceDenominator: 5);
    }
}
