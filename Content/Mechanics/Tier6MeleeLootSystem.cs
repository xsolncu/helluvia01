#nullable enable
using helluvia01.Content.Items.Weapons.Melee;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Регистрация дропа всех 5 оружий Тира 6 (Late Hardmode: Golem / Plaguebringer Goliath / Lunatic Cultist).
/// </summary>
public sealed class Tier6MeleeBossLootNPC : GlobalNPC
{
    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        int shadowStep = ModContent.ItemType<ShadowStep>();
        int plaguevector = ModContent.ItemType<PlaguevectorStinger>();
        int tectonicMonolith = ModContent.ItemType<TectonicMonolith>();
        int sanguineMonolith = ModContent.ItemType<SanguineMonolith>();
        int eidolonRiftscythe = ModContent.ItemType<EidolonRiftscythe>();

        // 1. Shadow Step -> Post-Golem (Golem + редкий дроп с Reaper во время Солнечного Затмения)
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.Golem, shadowStep, chanceDenominator: 3);
        if (npc.type == NPCID.Reaper)
            npcLoot.Add(ItemDropRule.Common(shadowStep, 22));

        // 2. Plaguevector Stinger -> Post-Plaguebringer Goliath (Calamity) + Martian Saucer / Golem фоллбек
        int pbgNpc = MeleeCrossMod.CalamityNpc("PlaguebringerGoliath");
        if (pbgNpc > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, pbgNpc, plaguevector, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MartianSaucerCore, plaguevector, chanceDenominator: 4);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.Golem, plaguevector, chanceDenominator: 5);

        // 3. Tectonic Monolith -> Post-Golem (Golem + Lihzahrd rare drop)
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.Golem, tectonicMonolith, chanceDenominator: 3);
        if (npc.type is NPCID.Lihzahrd or NPCID.LihzahrdCrawler or NPCID.FlyingSnake)
            npcLoot.Add(ItemDropRule.Common(tectonicMonolith, 55));

        // 4. Sanguine Monolith -> Post-Golem (Golem + редкий дроп с Mothron / Psycho во время Затмения)
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.Golem, sanguineMonolith, chanceDenominator: 3);
        if (npc.type is NPCID.Mothron or NPCID.Psycho)
            npcLoot.Add(ItemDropRule.Common(sanguineMonolith, 18));

        // 5. Eidolon Riftscythe -> Post-Lunatic Cultist!
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.CultistBoss, eidolonRiftscythe, chanceDenominator: 2);
    }
}

public sealed class Tier6MeleeBossBagLootItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        int shadowStep = ModContent.ItemType<ShadowStep>();
        int plaguevector = ModContent.ItemType<PlaguevectorStinger>();
        int tectonicMonolith = ModContent.ItemType<TectonicMonolith>();
        int sanguineMonolith = ModContent.ItemType<SanguineMonolith>();
        int eidolonRiftscythe = ModContent.ItemType<EidolonRiftscythe>();

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.GolemBossBag, shadowStep, chanceDenominator: 3);

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("PlaguebringerGoliathBag"), plaguevector, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.GolemBossBag, plaguevector, chanceDenominator: 5);

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.GolemBossBag, tectonicMonolith, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.GolemBossBag, sanguineMonolith, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.CultistBossBag, eidolonRiftscythe, chanceDenominator: 2);
    }
}
