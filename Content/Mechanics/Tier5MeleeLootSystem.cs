#nullable enable
using helluvia01.Content.Items.Weapons.Melee;
using Terraria;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Регистрация дропа оружий Тира 5 (Mid Hardmode: Lich / Calamitas Clone / Mechs / Plantera / Anahita & Leviathan).
/// </summary>
public sealed class Tier5MeleeBossLootNPC : GlobalNPC
{
    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        int phylactery = ModContent.ItemType<PhylacteryGreatscythe>();
        int ashenKatana = ModContent.ItemType<AshenCalamityKatana>();
        int railLance = ModContent.ItemType<OverdriveRailLance>();
        int thornbloom = ModContent.ItemType<ThornbloomKatanas>();
        int abyssalHammer = ModContent.ItemType<AbyssalPressureHammer>();
        int wraithloop = ModContent.ItemType<WraithloopDagger>();

        // 1. Phylactery Greatscythe -> Lich (Thorium) + Skeletron Prime фоллбек
        int lichNpc = MeleeCrossMod.ThoriumNpc("Lich", "LichHeadless");
        if (lichNpc > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, lichNpc, phylactery, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.SkeletronPrime, phylactery, chanceDenominator: 4);

        // 2. Ashen Calamity Katana -> Calamitas Clone (Calamity) + Twins фоллбек
        int calClone = MeleeCrossMod.CalamityNpc("CalamitasClone");
        if (calClone > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, calClone, ashenKatana, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.Retinazer, ashenKatana, chanceDenominator: 4);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.Spazmatism, ashenKatana, chanceDenominator: 4);

        // 3. Overdrive Rail-Lance -> Destroyer (+ Prime фоллбек)
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.TheDestroyer, railLance, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.SkeletronPrime, railLance, chanceDenominator: 5);

        // 4. Thornbloom Katanas -> Plantera (+ Jungle Hardmode rare drop)
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.Plantera, thornbloom, chanceDenominator: 3);
        if (npc.type is NPCID.AngryTrapper or NPCID.MossHornet)
            npcLoot.Add(ItemDropRule.Common(thornbloom, 45));

        // 5. Abyssal Pressure Hammer -> Anahita / Leviathan (Calamity) + Duke Fishron / Plantera фоллбек
        int leviathan = MeleeCrossMod.CalamityNpc("Leviathan", "Anahita");
        if (leviathan > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, leviathan, abyssalHammer, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.DukeFishron, abyssalHammer, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.Plantera, abyssalHammer, chanceDenominator: 5);

        // 6. Wraithloop Dagger -> Post-Mechs (Twins / Skeletron Prime)
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.Retinazer, wraithloop, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.Spazmatism, wraithloop, chanceDenominator: 3);
        MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.SkeletronPrime, wraithloop, chanceDenominator: 4);
    }
}

public sealed class Tier5MeleeBossBagLootItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        int phylactery = ModContent.ItemType<PhylacteryGreatscythe>();
        int ashenKatana = ModContent.ItemType<AshenCalamityKatana>();
        int railLance = ModContent.ItemType<OverdriveRailLance>();
        int thornbloom = ModContent.ItemType<ThornbloomKatanas>();
        int abyssalHammer = ModContent.ItemType<AbyssalPressureHammer>();
        int wraithloop = ModContent.ItemType<WraithloopDagger>();

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.ThoriumItem("LichTreasureBag", "LichBag"), phylactery, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.SkeletronPrimeBossBag, phylactery, chanceDenominator: 4);

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("CalamitasCloneBag"), ashenKatana, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.TwinsBossBag, ashenKatana, chanceDenominator: 4);

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.DestroyerBossBag, railLance, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.PlanteraBossBag, thornbloom, chanceDenominator: 3);

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, MeleeCrossMod.CalamityItem("LeviathanBag"), abyssalHammer, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.FishronBossBag, abyssalHammer, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.PlanteraBossBag, abyssalHammer, chanceDenominator: 5);

        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.TwinsBossBag, wraithloop, chanceDenominator: 3);
        MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.SkeletronPrimeBossBag, wraithloop, chanceDenominator: 4);
    }
}
