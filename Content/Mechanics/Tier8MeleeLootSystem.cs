#nullable enable
using helluvia01.Content.Items.Weapons.Melee;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Полная регистрация дропа ВСЕХ 5 оружий Тира 8 (Mid Post-Moon Lord — 5/5):
/// Ceaseless Void / Storm Weaver / Devourer of Gods / Polterghast / Signus!
/// </summary>
public sealed class Tier8MeleeBossLootNPC : GlobalNPC
{
    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        int ceaselessMaw = ModContent.ItemType<CeaselessMaw>();
        int astralVoltbreaker = ModContent.ItemType<AstralVoltbreaker>();
        int godsplitter = ModContent.ItemType<AetherialGodsplitter>();
        int poltergeist = ModContent.ItemType<PoltergeistSeverance>();
        int eclipseEnvoy = ModContent.ItemType<EclipseOfTheEnvoy>();

        // 1. Ceaseless Maw -> Post-Ceaseless Void (Calamity) + Moon Lord фоллбек
        int cvNpc = MeleeCrossMod.CalamityNpc("CeaselessVoid");
        if (cvNpc > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, cvNpc, ceaselessMaw, chanceDenominator: 2);
        else
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MoonLordCore, ceaselessMaw, chanceDenominator: 5);

        // 2. Astral Voltbreaker -> Post-Storm Weaver (Calamity) + Moon Lord фоллбек
        int swNpc = MeleeCrossMod.CalamityNpc("StormWeaverHead");
        if (swNpc > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, swNpc, astralVoltbreaker, chanceDenominator: 2);
        else
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MoonLordCore, astralVoltbreaker, chanceDenominator: 5);

        // 3. Aetherial Godsplitter -> Post-Devourer of Gods (Calamity) + Moon Lord фоллбек
        int dogNpc = MeleeCrossMod.CalamityNpc("DevourerofGodsHead");
        if (dogNpc > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, dogNpc, godsplitter, chanceDenominator: 2);
        else
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MoonLordCore, godsplitter, chanceDenominator: 5);

        // 4. Poltergeist Severance -> Post-Polterghast (Calamity) + Moon Lord фоллбек
        int pgNpc = MeleeCrossMod.CalamityNpc("Polterghast");
        if (pgNpc > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, pgNpc, poltergeist, chanceDenominator: 2);
        else
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MoonLordCore, poltergeist, chanceDenominator: 5);

        // 5. Eclipse of the Envoy -> Post-Signus, Envoy of the Devourer (Calamity) + Moon Lord фоллбек
        int sigNpc = MeleeCrossMod.CalamityNpc("Signus");
        if (sigNpc > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, sigNpc, eclipseEnvoy, chanceDenominator: 2);
        else
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MoonLordCore, eclipseEnvoy, chanceDenominator: 5);
    }
}

public sealed class Tier8MeleeBossBagLootItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        int ceaselessMaw = ModContent.ItemType<CeaselessMaw>();
        int astralVoltbreaker = ModContent.ItemType<AstralVoltbreaker>();
        int godsplitter = ModContent.ItemType<AetherialGodsplitter>();
        int poltergeist = ModContent.ItemType<PoltergeistSeverance>();
        int eclipseEnvoy = ModContent.ItemType<EclipseOfTheEnvoy>();

        int cvBag = MeleeCrossMod.CalamityItem("CeaselessVoidBag");
        if (cvBag > 0)
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, cvBag, ceaselessMaw, chanceDenominator: 2);
        else
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.MoonLordBossBag, ceaselessMaw, chanceDenominator: 5);

        int swBag = MeleeCrossMod.CalamityItem("StormWeaverBag");
        if (swBag > 0)
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, swBag, astralVoltbreaker, chanceDenominator: 2);
        else
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.MoonLordBossBag, astralVoltbreaker, chanceDenominator: 5);

        int dogBag = MeleeCrossMod.CalamityItem("DevourerofGodsBag");
        if (dogBag > 0)
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, dogBag, godsplitter, chanceDenominator: 2);
        else
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.MoonLordBossBag, godsplitter, chanceDenominator: 5);

        int pgBag = MeleeCrossMod.CalamityItem("PolterghastBag");
        if (pgBag > 0)
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, pgBag, poltergeist, chanceDenominator: 2);
        else
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.MoonLordBossBag, poltergeist, chanceDenominator: 5);

        int sigBag = MeleeCrossMod.CalamityItem("SignusBag");
        if (sigBag > 0)
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, sigBag, eclipseEnvoy, chanceDenominator: 2);
        else
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.MoonLordBossBag, eclipseEnvoy, chanceDenominator: 5);
    }
}
