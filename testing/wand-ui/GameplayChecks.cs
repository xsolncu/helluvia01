using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Utilities;
using helluvia01.Content.Mechanics.Orbs;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Pets.Familiar;
using helluvia01.Content.Pets.Core;
using helluvia01.Content.Pets.Seal;
using helluvia01.Content.Projectiles;
using helluvia01.Content.Items.Currency;
using helluvia01.Content.Items;
using helluvia01.Content.Mechanics.Tower.Loot;
using Game = Terraria.Main;

static class GameplayChecks
{
    const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
    }

    static void Attach<T>(Type modType, object mod, T entity)
    {
        for (Type type = modType; type != null; type = type.BaseType)
            foreach (var field in type.GetFields(Members | BindingFlags.DeclaredOnly))
                if (field.FieldType == typeof(T)) field.SetValue(mod, entity);
    }

    internal static void Run(string only)
    {
        Game.netMode = NetmodeID.SinglePlayer;
        Game.myPlayer = 0;
        Game.rand = new UnifiedRandom(1);
        int failures = 0;
        Action[] cases = [TradeoffRanks, SavingGraceCooldown, OrbProgressionAndGraze, FamiliarSkinState,
            WeaselRecallGift, SealTrickSelection, WeaponProjectilePhases, WitnessExitReward, DashEquipmentSwap, TowerLootTiers];
        bool found = false;
        foreach (var test in cases)
        {
            if (only != null && test.Method.Name != only) continue;
            found = true;
            try { test(); Console.WriteLine($"PASS {test.Method.Name}"); }
            catch (Exception ex) { failures++; Console.Error.WriteLine($"FAIL {test.Method.Name}: {ex.GetBaseException()}"); }
        }
        Check(found, $"Unknown gameplay check: {only}");
        Environment.ExitCode = failures == 0 ? 0 : 1;
    }

    sealed record Tradeoff(PerkDefinition Perk, float Damage = 0f, float Taken = 0f, float Endurance = 0f,
        float Move = 0f, float Attack = 0f, float Crit = 0f, int Penetration = 0, float Defense = 0f,
        float Life = 0f, float Regen = 0f, float Mana = 0f, float ManaCost = 0f);

    static void TradeoffRanks()
    {
        Tradeoff[] cases =
        [
            new(new ViciousEdgePerk(), Damage: .05f, Taken: .04f),
            new(new IronCallusPerk(), Damage: -.05f, Endurance: .04f),
            new(new FleetPulsePerk(), Damage: -.025f, Endurance: -.02f, Move: .07f),
            new(new FeverishTempoPerk(), Attack: .06f, Life: -.04f),
            new(new SharpenedCrueltyPerk(), Crit: 5f, Defense: -.05f),
            new(new HollowPlatePerk(), Defense: .07f, Move: -.04f),
            new(new SerratedGougePerk(), Penetration: 8, Crit: -4f),
            new(new BloatedVeinPerk(), Life: .06f, Attack: -.04f),
            new(new SeepingMarrowPerk(), Regen: .0035f, Taken: .035f),
            new(new AetherSiphonPerk(), Endurance: -.025f, Mana: .08f, ManaCost: -.07f)
        ];
        var type = DamageClass.Generic;
        var results = new List<string>();
        foreach (var entry in cases)
        {
            foreach (int rank in new[] { 0, 1, entry.Perk.MaxStacks })
            {
                var player = new Player { statLifeMax2 = 400, statManaMax2 = 100, manaCost = 1f, moveSpeed = 1f };
                player.statDefense = new Player.DefenseStat();
                player.statDefense += 100;
                int baseDefense = player.statDefense;
                Check(baseDefense == 100, "fixture did not initialize Terraria defense");
                float attack = player.GetAttackSpeed(type), crit = player.GetCritChance(type), penetration = player.GetArmorPenetration(type);
                var damage = StatModifier.Default;
                var hurt = new Player.HurtModifiers { FinalDamage = StatModifier.Default };
                entry.Perk.UpdatePassive(player, rank);
                entry.Perk.PostUpdateEquips(player, rank);
                entry.Perk.ModifyWeaponDamage(player, new Item(), ref damage, rank);
                entry.Perk.ModifyIncomingDamage(player, ref hurt, rank);
                void Expect(string stat, float actual, float expected)
                {
                    if (Math.Abs(actual - expected) > .001f)
                        results.Add($"{entry.Perk.DisplayName} rank {rank}: {stat} {actual} expected {expected}");
                }
                Expect("weapon damage", damage.ApplyTo(100), 100 * (1 + entry.Damage * rank));
                Expect("incoming damage", hurt.FinalDamage.ApplyTo(100), 100 * (1 + entry.Taken * rank));
                Expect("endurance", player.endurance, entry.Endurance * rank);
                Expect("movement", player.moveSpeed, 1 + entry.Move * rank);
                Expect("attack speed", player.GetAttackSpeed(type), attack + entry.Attack * rank);
                Expect("crit", player.GetCritChance(type), crit + entry.Crit * rank);
                Expect("penetration", player.GetArmorPenetration(type), penetration + entry.Penetration * rank);
                Expect("defense", player.statDefense, MathF.Round(baseDefense * (1 + entry.Defense * rank)));
                Expect("life", player.statLifeMax2, MathF.Round(400 * (1 + entry.Life * rank)));
                Expect("regeneration", player.lifeRegen, MathF.Round(800 * entry.Regen * rank));
                Expect("mana", player.statManaMax2, MathF.Round(100 * (1 + entry.Mana * rank)));
                Expect("mana cost", player.manaCost, 1 + entry.ManaCost * rank);
            }
        }
        Check(results.Count == 0, string.Join(" | ", results));
        Console.WriteLine("  10 named perks, ranks 0/1/max, stat hooks only");
    }

    static void SavingGraceCooldown()
    {
        Game.netMode = NetmodeID.Server;
        Game.myPlayer = Game.maxPlayers;
        var player = new Player { statLifeMax2 = 400, whoAmI = 0 };
        var perks = new PerkPlayer();
        Attach(typeof(ModPlayer), perks, player);
        var grace = new SavingGracePerk();
        bool sound = true, gore = true;
        var reason = PlayerDeathReason.ByOther(0);
        bool LethalHit() => grace.PreKill(player, perks, 500, 1, false, ref sound, ref gore, ref reason, 1);
        Check(!LethalHit() && player.statLife == 1 && perks.LastChanceWheel.IsActive, "lethal hit did not open the skill check");
        perks.LastChanceWheel.GetType().GetMethod("Complete", Members).Invoke(perks.LastChanceWheel, [true]);
        Check(player.statLife == 100 && player.immuneTime == 60, "successful check restored wrong HP or immunity");
        int ticks = perks.LastChanceCooldownTicks;
        for (int i = 0; i < ticks; i++) perks.PostUpdate();
        bool repeat = !LethalHit();
        Console.WriteLine($"  Saving Grace cooldown={ticks} ticks; another lethal hit reopens wheel={repeat}");
        Game.netMode = NetmodeID.SinglePlayer;
        Game.myPlayer = 0;
        Check(ticks == 5 * 60 * 60, $"tooltip states five minutes, actual cooldown is {ticks} ticks");
    }

    static void OrbProgressionAndGraze()
    {
        foreach (int count in new[] { 0, 3, 6, 9, 12, 33 })
        {
            var original = new AxiomOrbPlayer();
            original.SetDebugOrbCount(count);
            var tag = new TagCompound();
            original.SaveData(tag);
            var loaded = new AxiomOrbPlayer();
            loaded.LoadData(tag);
            Check(loaded.OrbCount == count, $"orb count {count} changed after save");
            if (count > 0) Check(!loaded.UnlockOrb(count - 1) && loaded.OrbCount == count, "duplicate orb increased count");
        }
        var orbs = new AxiomOrbPlayer { ArcaneGrazeTimer = 180, ArcaneGrazeBonusDamage = .07f };
        var firedBeforeGraze = new Projectile { damage = 100, friendly = true };
        orbs.OnHitNPCWithProj(firedBeforeGraze, new NPC(), default, 100);
        var current = StatModifier.Default;
        orbs.ModifyWeaponDamage(new Item(), ref current);
        Console.WriteLine($"  hit from pre-existing projectile consumed later Arcane Graze: {Math.Abs(current.ApplyTo(100) - 100) < .001f}");
    }

    static void FamiliarSkinState()
    {
        foreach (var skin in FamiliarSkins.Ordered)
        {
            var tag = new TagCompound
            {
                ["skin"] = skin.Id, ["bond"] = 27, ["manulAccessory"] = 1, ["weaselAccessory"] = 2,
                ["weaselGiftCooldown"] = 60, ["bagBonusTicks"] = 1
            };
            var player = new FamiliarPlayer();
            player.Initialize();
            player.LoadData(tag);
            var result = new TagCompound();
            player.SaveData(result);
            Check(result.GetString("skin") == skin.Id && result.GetInt("bond") == 27 &&
                result.GetInt("manulAccessory") == 1 && result.GetInt("weaselAccessory") == 2 &&
                result.GetInt("weaselGiftCooldown") == 60 && result.GetInt("bagBonusTicks") == 1,
                $"save/load changed per-skin state for {skin.Id}");
        }
        Check(FamiliarSkins.At(-1) == FamiliarSkins.Munchkin && FamiliarSkins.At(255) == FamiliarSkins.Munchkin,
            "unknown skin index did not fall back");
    }

    static void WeaselRecallGift()
    {
        Game.hasFocus = true;
        Game.gameMenu = false;
        Game.spawnTileX = 120;
        Game.spawnTileY = 120;
        Game.playerInventory = true; // Keep the delayed gift pending without issuing a real item.
        Game.mouseItem = new Item();
        var owner = new Player { whoAmI = 0, active = true, chest = -1, SpawnX = 120, SpawnY = 120 };
        var data = new FamiliarPlayer();
        Attach(typeof(ModPlayer), data, owner);
        data.Initialize();
        var pet = new FamiliarPet();
        Attach(typeof(ModProjectile), pet, new Projectile { active = true });
        typeof(FamiliarPet).GetProperty("Skin", Members).SetValue(pet, FamiliarSkins.Weasel);
        var home = typeof(FamiliarPet).GetField("weaselHome", Members).GetValue(pet);
        var tick = home.GetType().GetMethod("Tick", Members);
        owner.Center = new Vector2(6400, 6400);
        for (int i = 0; i < 11160; i++) tick.Invoke(home, [pet, data]);
        owner.Center = new Vector2(120 * 16, 120 * 16);
        Game.rand = new UnifiedRandom(1);
        tick.Invoke(home, [pet, data]);
        int gift = (int)home.GetType().GetField("pending", Members).GetValue(home);
        var tag = new TagCompound();
        data.SaveData(tag);
        Check(gift > 0 && tag.GetInt("weaselGiftCooldown") == 36000, "fixture did not produce the deterministic recall gift");

        var restored = new FamiliarPlayer();
        Attach(typeof(ModPlayer), restored, owner);
        restored.Initialize();
        restored.LoadData(tag);
        var newPet = new FamiliarPet();
        var newHome = typeof(FamiliarPet).GetField("weaselHome", Members).GetValue(newPet);
        int pending = (int)newHome.GetType().GetField("pending", Members).GetValue(newHome);
        var restoredTag = new TagCompound();
        restored.SaveData(restoredTag);
        Console.WriteLine($"  weasel gift type={gift}, pending after rejoin={pending}, cooldown after rejoin={restoredTag.GetInt("weaselGiftCooldown")}");
        Check(pending == gift || restoredTag.GetInt("weaselGiftCooldown") < 36000,
            "save/rejoin lost the pending recall gift but kept the full success cooldown");
    }

    static void WeaponProjectilePhases()
    {
        foreach (bool tile in new[] { false, true })
        {
            var lance = new BlackApertureLance();
            var entity = new Projectile { active = true };
            Attach(typeof(ModProjectile), lance, entity);
            lance.SetDefaults();
            for (var age = 0; age < 6; age++)
            {
                Check(!lance.ShouldUpdatePosition() && lance.CanDamage() == false, "lance hit before launch");
                lance.AI();
            }
            Check(lance.ShouldUpdatePosition() && lance.CanDamage() != false && entity.tileCollide,
                "launch did not enable movement and contact");
            if (tile) lance.OnTileCollide(Vector2.UnitX);
            else lance.OnHitNPC(new NPC(), default, 100);
            Check(!lance.ShouldUpdatePosition() && lance.CanDamage() == false && !entity.tileCollide &&
                entity.ai[1] == 1f && entity.ai[2] == (tile ? 1f : 0f), "lance impact did not end damage");
        }

        var burst = new AbsoluteDeathBurst();
        var shot = new Projectile { active = true, Center = Vector2.Zero };
        Attach(typeof(ModProjectile), burst, shot);
        burst.SetDefaults();
        shot.Center = Vector2.Zero;
        shot.timeLeft = 13;
        var target = new Rectangle(42, -9, 24, 18);
        int hits = 0;
        for (int i = 0; i < 80; i++)
        {
            shot.ai[0] = (float)i / 80 * MathHelper.TwoPi;
            if (burst.Colliding(shot.Hitbox, target) == true) hits++;
        }
        shot.ai[0] = 1.1600821f;
        Console.WriteLine($"  Absolute: {hits}/80 rotations hit the same secondary rectangle, fixture angle hit={burst.Colliding(shot.Hitbox, target)}");
        Check(hits > 0 && hits < 80, "fixture did not distinguish ray corridor and gap");
    }

    static void SealTrickSelection()
    {
        var profile = SealProfile.Instance;
        var choices = new HashSet<Pose>();
        Game.rand = new UnifiedRandom(40);
        for (int i = 0; i < 96; i++) choices.Add(profile.Personality.Choose(default));
        Check(choices.Count == 3 && choices.All(profile.Clips.ContainsKey), "seal chose an undefined trick pose");
    }

    static void WitnessExitReward()
    {
        for (int i = 0; i < Game.projectile.Length; i++)
            Game.projectile[i] ??= new Projectile();
        var type = typeof(WitnessPlayer);
        foreach (bool earned in new[] { false, true })
        {
            var witness = new WitnessPlayer();
            var player = new Player { whoAmI = 1 };
            player.statDefense = new Player.DefenseStat();
            Attach(typeof(ModPlayer), witness, player);
            var toggle = type.GetMethod("RequestToggle", Members);
            toggle.Invoke(witness, null);
            type.GetField("PaintedTicks", Members).SetValue(witness, 120);
            type.GetField("Chambers", Members).SetValue(witness, 1);
            witness.OnHitNPC(new NPC { friendly = true }, default, 9999);
            witness.OnHitNPC(new NPC { friendly = false }, default, earned ? 800 : 799);
            toggle.Invoke(witness, null);
            int shield = (int)type.GetField("ShieldTicks", Members).GetValue(witness);
            int chambers = (int)type.GetField("Chambers", Members).GetValue(witness);
            var hurt = new Player.HurtModifiers { FinalDamage = StatModifier.Default };
            witness.ModifyHurt(ref hurt);
            witness.PostUpdateEquips();
            Check((shield > 0) == earned && chambers == (earned ? 6 : 1) &&
                (hurt.FinalDamage.ApplyTo(100) < 100) == earned && (int)player.statDefense == 0,
                "exit reward should affect reduction and reload without granting rift defense");
            Console.WriteLine($"  Witness earned={earned}, shield={shield}, chambers={chambers}, defense={(int)player.statDefense}");
        }
    }

    static void DashEquipmentSwap()
    {
        var player = new Player { whoAmI = 0 };
        var equipment = new AccessoryPlayer();
        Attach(typeof(ModPlayer), equipment, player);
        typeof(ModPlayer).GetProperty("Index", Members).SetValue(equipment, (ushort)0);
        var registry = typeof(ModContent).Assembly.GetType("Terraria.ModLoader.ContentInstance");
        registry.GetMethod("Register", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .Invoke(null, [equipment]);
        typeof(Player).GetField("modPlayers", Members).SetValue(player, new ModPlayer[] { equipment });
        var vector = new VectorOfPerditionPlayer();
        Attach(typeof(ModPlayer), vector, player);
        var ashen = AshenVectorProfile.Default;
        equipment.Equip(ashen, false);
        typeof(VectorOfPerditionPlayer).GetMethod("StartDash", Members)
            .Invoke(vector, [Vector2.UnitX, ashen.Dash, ashen.Visual]);
        int contactSlot = 0;
        Check(vector.IsDashing && player.velocity.X == ashen.Dash.DashSpeed &&
            vector.CanBeHitByNPC(new NPC(), ref contactSlot), "Ashen dash setup failed");
        equipment.ResetEffects();
        equipment.Equip(VectorOfPerditionProfile.Default, false);
        bool immuneAfterSwap = !vector.CanBeHitByNPC(new NPC(), ref contactSlot);
        equipment.ResetEffects();
        vector.PreUpdateMovement();
        int cooldown = (int)typeof(VectorOfPerditionPlayer).GetField("cooldownTimer", Members).GetValue(vector);
        Console.WriteLine($"  Ashen dash gained Vector contact immunity={immuneAfterSwap}; aborted dash cooldown={cooldown}");
        Check(!vector.IsDashing, "dash did not stop when the accessory was removed");
        Check(!immuneAfterSwap && cooldown > 0, "mid-dash swap changed the contact rules and removal skipped cooldown");
    }

    static void TowerLootTiers()
    {
        const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        var registry = typeof(ModContent).Assembly.GetType("Terraria.ModLoader.ContentInstance");
        var sigil = HookChecks.Attach(new HelluviaSigilItem(), ItemID.CopperCoin);
        registry.GetMethod("Register", Static).Invoke(null, [sigil]);
        TowerLootRegistry.Register(new TowerLootEntry(ItemID.Gel, Weight: 10000, Condition: () => false));
        var tier2Loot = new HashSet<int>();
        for (int seed = 0; seed < 32; seed++)
        {
            foreach (int tier in new[] { 0, 1, 2, 99, 100 })
            {
                var drops = TowerLootRegistry.RollChestLoot(tier, 2f, new UnifiedRandom(seed));
                Check(tier is 0 or 100 ? drops.Count == 0 : drops.Count is 2 or 3, $"invalid reward count for tier {tier}");
                foreach (var (type, quantity) in drops)
                {
                    if (tier == 2) tier2Loot.Add(type);
                    Check(type switch
                    {
                        ItemID.CopperCoin => quantity is >= 4 and <= 10,
                        ItemID.SuperHealingPotion => quantity is >= 6 and <= 12,
                        ItemID.LifeforcePotion or ItemID.WrathPotion => tier >= 2 && quantity is >= 2 and <= 4,
                        _ => false
                    }, $"ineligible item {type} or stack {quantity} at tier {tier}");
                }
            }
        }
        Check(tier2Loot.Count == 4, "fixture never observed all tier two reward kinds");
    }
}
