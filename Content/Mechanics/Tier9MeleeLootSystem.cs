#nullable enable
using helluvia01.Content.Items.Weapons.Melee;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Регистрация дропа всех 5 оружий Тира 9 (Late Post-Moon Lord: Yharon / Exo Mechs / Supreme Calamitas).
/// </summary>
public sealed class Tier9MeleeBossLootNPC : GlobalNPC
{
    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        int phoenixLance = ModContent.ItemType<AuricPhoenixLance>();
        int prismChakram = ModContent.ItemType<PrismHaloChakram>();
        int requiemBell = ModContent.ItemType<BrimstoneRequiemBell>();
        int exoGauntlets = ModContent.ItemType<ExoPilebunkerGauntlets>();
        int twinScythes = ModContent.ItemType<CalamityTwinScythes>();

        // 1. Auric Phoenix Lance -> Post-Yharon (Calamity) + Moon Lord фоллбек
        int yharonNpc = MeleeCrossMod.CalamityNpc("Yharon");
        if (yharonNpc > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, yharonNpc, phoenixLance, chanceDenominator: 2);
        else
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MoonLordCore, phoenixLance, chanceDenominator: 5);

        // 2 & 4. Prism-Halo Chakram & Exo-Engineer Gauntlets -> Post-Exo Mechs + Moon Lord фоллбек
        int aresNpc = MeleeCrossMod.CalamityNpc("AresBody");
        int thanNpc = MeleeCrossMod.CalamityNpc("ThanatosHead");
        int artNpc = MeleeCrossMod.CalamityNpc("Artemis");
        int apoNpc = MeleeCrossMod.CalamityNpc("Apollo");
        bool anyExo = aresNpc > 0 || thanNpc > 0 || artNpc > 0 || apoNpc > 0;
        if (anyExo)
        {
            if (aresNpc > 0)
            {
                MeleeCrossMod.TryAddBossLoot(npc, npcLoot, aresNpc, prismChakram, chanceDenominator: 2);
                MeleeCrossMod.TryAddBossLoot(npc, npcLoot, aresNpc, exoGauntlets, chanceDenominator: 2);
            }
            if (thanNpc > 0)
            {
                MeleeCrossMod.TryAddBossLoot(npc, npcLoot, thanNpc, prismChakram, chanceDenominator: 2);
                MeleeCrossMod.TryAddBossLoot(npc, npcLoot, thanNpc, exoGauntlets, chanceDenominator: 2);
            }
            if (artNpc > 0)
            {
                MeleeCrossMod.TryAddBossLoot(npc, npcLoot, artNpc, prismChakram, chanceDenominator: 2);
                MeleeCrossMod.TryAddBossLoot(npc, npcLoot, artNpc, exoGauntlets, chanceDenominator: 2);
            }
            if (apoNpc > 0)
            {
                MeleeCrossMod.TryAddBossLoot(npc, npcLoot, apoNpc, prismChakram, chanceDenominator: 2);
                MeleeCrossMod.TryAddBossLoot(npc, npcLoot, apoNpc, exoGauntlets, chanceDenominator: 2);
            }
        }
        else
        {
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MoonLordCore, prismChakram, chanceDenominator: 5);
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MoonLordCore, exoGauntlets, chanceDenominator: 5);
        }

        // 3 & 5. Bell of the Brimstone Requiem & Calamity Twin Scythes -> Post-Supreme Witch, Calamitas + Moon Lord фоллбек
        int scalNpc = MeleeCrossMod.CalamityNpc("SupremeCalamitas");
        if (scalNpc <= 0)
            scalNpc = MeleeCrossMod.CalamityNpc("CalamitasClone");
        if (scalNpc > 0)
        {
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, scalNpc, requiemBell, chanceDenominator: 2);
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, scalNpc, twinScythes, chanceDenominator: 2);
        }
        else
        {
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MoonLordCore, requiemBell, chanceDenominator: 5);
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MoonLordCore, twinScythes, chanceDenominator: 5);
        }
    }
}

public sealed class Tier9MeleeBossBagLootItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        int phoenixLance = ModContent.ItemType<AuricPhoenixLance>();
        int prismChakram = ModContent.ItemType<PrismHaloChakram>();
        int requiemBell = ModContent.ItemType<BrimstoneRequiemBell>();
        int exoGauntlets = ModContent.ItemType<ExoPilebunkerGauntlets>();
        int twinScythes = ModContent.ItemType<CalamityTwinScythes>();

        int yharonBag = MeleeCrossMod.CalamityItem("YharonBag");
        if (yharonBag > 0)
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, yharonBag, phoenixLance, chanceDenominator: 2);
        else
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.MoonLordBossBag, phoenixLance, chanceDenominator: 5);

        int exoBag = MeleeCrossMod.CalamityItem("DraedonBag");
        if (exoBag > 0)
        {
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, exoBag, prismChakram, chanceDenominator: 2);
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, exoBag, exoGauntlets, chanceDenominator: 2);
        }
        else
        {
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.MoonLordBossBag, prismChakram, chanceDenominator: 5);
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.MoonLordBossBag, exoGauntlets, chanceDenominator: 5);
        }

        int scalBag = MeleeCrossMod.CalamityItem("CalamitasCoffer", "SCalBag");
        if (scalBag > 0)
        {
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, scalBag, requiemBell, chanceDenominator: 2);
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, scalBag, twinScythes, chanceDenominator: 2);
        }
        else
        {
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.MoonLordBossBag, requiemBell, chanceDenominator: 5);
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.MoonLordBossBag, twinScythes, chanceDenominator: 5);
        }
    }
}
