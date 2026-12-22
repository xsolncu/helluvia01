using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Mechanics.TinkerWands;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Mechanics.TinkerWands.Items.Wands;
using helluvia01.Content.Mechanics.TinkerWands.Projectiles;
using helluvia01.Content.NPCs.Bosses.MestarienMestari;
using helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;
using helluvia01.Content.Pets.Familiar;
using helluvia01.Content.Particles;
using Game = Terraria.Main;

static class ExtendedChecks
{
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    const string AuditPerk = "AuditTwoRanks";

    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    internal static void Run(string only)
    {
        int failures = 0;
        Action[] tests = [FamiliarSaveAndTransfers, PerkHitsAndLegacySave, PactAndInkPoolPackets, WandReceiveAtomicity,
            TriggerHits, BossDespawnAndInterruptedPhase, BossExtraAI, BossProjectiles, ParticleCpuLoad];
        var selected = tests.Where(test => only == null || test.Method.Name == only).ToArray();
        Check(selected.Length != 0, $"Unknown extended check: {only}");
        foreach (var test in selected)
        {
            try { test(); Console.WriteLine($"PASS {test.Method.Name}"); }
            catch (Exception ex) { failures++; Console.Error.WriteLine($"FAIL {test.Method.Name}: {ex}"); }
        }
        Environment.ExitCode = failures == 0 ? 0 : 1;
    }

    static void FamiliarSaveAndTransfers()
    {
        Game.netMode = NetmodeID.SinglePlayer;
        var old = new TagCompound
        {
            ["search"] = false,
            ["bond"] = 17,
            ["bag"] = new List<TagCompound> { ItemIO.Save(new Item(ItemID.Gel, 8)) }
        };
        var data = new FamiliarPlayer();
        data.Initialize();
        data.LoadData(old);
        Item[] bag = (Item[])typeof(FamiliarPlayer).GetField("Bag", Instance).GetValue(data);
        Check(bag[0].stack == 8 && bag[0].type == ItemID.Gel && bag.Skip(1).All(item => item.IsAir),
            "legacy bag contents or missing-slot defaults changed");
        var inventoryType = typeof(FamiliarPlayer).Assembly.GetType("helluvia01.Content.Pets.Familiar.FamiliarInventory");
        var transfer = inventoryType.GetMethod("Transfer", Static);
        int Move(ref Item source, Item[] target, bool allowEmpty = true)
        {
            object[] args = [source, target, allowEmpty, 0, target.Length, false];
            int moved = (int)transfer.Invoke(null, args);
            source = (Item)args[0];
            return moved;
        }
        var src = new Item(ItemID.Gel, 12);
        bag[0].maxStack = 10;
        Check(Move(ref src, bag, false) == 2 && bag[0].stack == 10 && src.stack == 10,
            "partial stack did not conserve units");
        var original = src;
        Check(Move(ref src, bag) == 10 && src.IsAir && ReferenceEquals(bag[1], original),
            "empty-slot transfer should move the instance");
        var alias = bag[1];
        Check(Move(ref alias, bag) == 0 && ReferenceEquals(alias, bag[1]), "destination alias duplicated an item");
        Game.netMode = NetmodeID.MultiplayerClient;
        var remote = new Item(ItemID.Gel, 1);
        Check(Move(ref remote, bag) == 0 && remote.stack == 1, "client moved a local bag item");
        Game.netMode = NetmodeID.SinglePlayer;

        var state = new TagCompound();
        data.SaveData(state);
        var loaded = new FamiliarPlayer();
        loaded.Initialize();
        loaded.LoadData(state);
        var savedAgain = new TagCompound();
        loaded.SaveData(savedAgain);
        Item[] loadedBag = (Item[])typeof(FamiliarPlayer).GetField("Bag", Instance).GetValue(loaded);
        Check(loadedBag.Sum(item => item.IsAir ? 0 : item.stack) == 20 &&
            !ReferenceEquals(loadedBag[1], bag[1]) && savedAgain.GetInt("bond") == 17 &&
            !savedAgain.GetBool("searchOre") && !savedAgain.GetBool("searchChests") &&
            savedAgain.GetInt("bagBonusTicks") == 0 && savedAgain.GetInt("weaselGiftCooldown") == 0,
            "legacy settings, missing defaults or bag round-trip lost state");
    }

    sealed class HitProbe : PerkDefinition
    {
        public int Updates, Hits;
        public override int MaxStacks => 2;
        public override void UpdatePassive(Player player, int stacks) => Updates += stacks;
        public override void OnHitEnemy(Player player, NPC target, in NPC.HitInfo hit, int damageDone, int stacks) => Hits += stacks;
    }

    static void PerkHitsAndLegacySave()
    {
        var probe = new HitProbe();
        typeof(PerkDefinition).GetProperty("Name", Instance).SetValue(probe, AuditPerk);
        typeof(PerkRegistry).GetMethod("Register", Static).Invoke(null, [probe]);
        var perks = new PerkPlayer();
        AttachEntity(typeof(ModPlayer), perks, new Player());
        var old = new TagCompound
        {
            ["PerkNames"] = new List<string> { AuditPerk, "UnpairedOldEntry" },
            ["PerkStacks"] = new List<int> { 2 }
        };
        perks.LoadData(old);
        var projectile = new Projectile();
        var target = new NPC();
        const int ticks = 12000;
        for (int tick = 0; tick < ticks; tick++)
        {
            perks.ResetEffects();
            if (tick % 4 == 0) perks.OnHitNPCWithProj(projectile, target, default, 25);
        }
        Check(probe.Updates == ticks * 2 && probe.Hits == ticks / 4 * 2, "perk hooks skipped or duplicated calls");
        var saved = new TagCompound();
        perks.SaveData(saved);
        Check(saved.GetList<string>("PerkNames").SequenceEqual(new[] { AuditPerk }) &&
            saved.GetList<int>("PerkStacks").SequenceEqual(new[] { 2 }), "legacy paired tags changed");
        perks.LoadData(new TagCompound());
        perks.ResetEffects();
        perks.OnHitNPCWithProj(projectile, target, default, 25);
        Check(probe.Updates == ticks * 2 && probe.Hits == ticks / 4 * 2, "cleared perks still execute");
        Console.WriteLine($"  {ticks} ResetEffects calls, {ticks / 4} projectile hit callbacks");
    }

    static BinaryReader Reader(Action<BinaryWriter> write)
    {
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true)) write(writer);
        stream.Position = 0;
        return new BinaryReader(stream);
    }

    static void PactAndInkPoolPackets()
    {
        var packets = typeof(PactSealPlayer).Assembly.GetType("helluvia01.Content.Mechanics.Perks.PactSealPackets");
        var probe = new HitProbe();
        typeof(PerkDefinition).GetProperty("Name", Instance).SetValue(probe, AuditPerk);
        typeof(PerkRegistry).GetMethod("Register", Static).Invoke(null, [probe]);
        using var stacks = Reader(writer =>
        {
            writer.Write((byte)3);
            writer.Write(AuditPerk); writer.Write(99);
            writer.Write(AuditPerk); writer.Write(1);
            writer.Write("RemovedPerk"); writer.Write(1);
        });
        var decoded = (Dictionary<string, int>)packets.GetMethod("ReadStacks", Static).Invoke(null, [stacks]);
        Check(decoded.Count == 1 && decoded[AuditPerk] == 2 && stacks.BaseStream.Position == stacks.BaseStream.Length,
            "pact packet rank cap, duplicates, unknown IDs or alignment changed");
        var dispatch = packets.GetMethod("Receive", Static);
        var ink = new InkPoolState();
        ink.ClearWorld();
        Game.netMode = NetmodeID.MultiplayerClient;
        using var valid = Reader(writer =>
        {
            writer.Write((byte)5); writer.Write(true); writer.Write((byte)1);
            writer.Write(12f); writer.Write(36f); writer.Write(120f); writer.Write((ushort)240);
        });
        dispatch.Invoke(null, [valid, 0]);
        byte[] Capture()
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            ink.NetSend(writer);
            return stream.ToArray();
        }
        byte[] before = Capture();
        Check(before.Length == 16 && before[0] == 1 && before[1] == 1, "active ink state not serialized");
        using var incomplete = Reader(writer => { writer.Write((byte)5); writer.Write(true); writer.Write((byte)1); });
        dispatch.Invoke(null, [incomplete, 0]);
        Check(Capture().SequenceEqual(before), "partial ink payload altered world state");
        using var inactive = Reader(writer => { writer.Write((byte)5); writer.Write(false); });
        dispatch.Invoke(null, [inactive, 0]);
        Check(Capture().SequenceEqual(new byte[] { 0 }), "empty ink state did not clear active pool");
        using var restore = new BinaryReader(new MemoryStream(before));
        ink.NetReceive(restore);
        Check(Capture().SequenceEqual(before), "world ink sync changed state bytes");
        ink.ClearWorld();
        Check(Capture().SequenceEqual(new byte[] { 0 }), "world clear did not remove ink");
        Game.netMode = NetmodeID.SinglePlayer;
    }

    static void WandReceiveAtomicity()
    {
        var wand = HookChecks.Attach(new CrackedMinesWand(), ItemID.WandofSparking);
        wand.EnsureInitialized();
        bool original = wand.ShuffleOverride;
        using var rejected = Reader(writer =>
        {
            writer.Write(0f); writer.Write(0); writer.Write(0);
            writer.Write(!original); writer.Write(0);
        });
        bool rejectedSlotCount = false;
        try { wand.NetReceive(rejected); }
        catch (InvalidDataException) { rejectedSlotCount = true; }
        Check(rejectedSlotCount, "wand accepted slot count from a different chassis");
        Check(wand.ShuffleOverride == original, "rejected frame modified the wand's shuffle setting");
    }

    static T Spawn<T>(int slot) where T : ModProjectile, new()
    {
        var mod = new T();
        var projectile = new Projectile { active = true };
        AttachEntity(typeof(ModProjectile), mod, projectile);
        mod.SetDefaults();
        projectile.ai[0] = slot;
        return mod;
    }

    static void AttachEntity<T>(Type type, object mod, T entity)
    {
        for (; type != null; type = type.BaseType)
            foreach (var field in type.GetFields(Instance | BindingFlags.DeclaredOnly))
                if (field.FieldType == typeof(T)) field.SetValue(mod, entity);
    }

    sealed class HitCarrier : BasicNoitaProjectile
    {
        public int Emissions;
        protected override void EmitPayload(Vector2 origin, Vector2 direction) => Emissions++;
    }

    static void TriggerHits()
    {
        Game.myPlayer = 0;
        Game.netMode = NetmodeID.SinglePlayer;
        var content = typeof(ModContent).Assembly.GetType("Terraria.ModLoader.ContentInstance");
        content.GetMethod("Register", Static).Invoke(null, [new WandDamage()]);
        var ordinary = Spawn<HitCarrier>(0);
        var piercing = Spawn<HitCarrier>(0);
        ordinary.Projectile.owner = piercing.Projectile.owner = Game.myPlayer;
        var shot = new CompiledShot
        {
            SpellId = SpellId.SparkBoltTrigger, LifetimeTicks = 30,
            TriggerPayload = new() { new() { SpellId = SpellId.SparkBolt, LifetimeTicks = 10 } }
        };
        ordinary.Initialize(shot);
        piercing.Initialize(shot with { IsPiercing = true });
        var npc = new NPC();
        for (int i = 0; i < 8192; i++)
        {
            ordinary.OnHitNPC(npc, default, 25);
            piercing.OnHitNPC(npc, default, 25);
        }
        Check(ordinary.Emissions == 1 && piercing.Emissions == 1,
            $"expected one payload per same-tick hit burst, got ordinary={ordinary.Emissions}, piercing={piercing.Emissions}");
        ordinary.OnTileCollide(Vector2.UnitX);
        ordinary.OnKill(0);
        Check(ordinary.Emissions == 1, "ordinary trigger fired again on collision or death");
        piercing.OnKill(0);
        Console.WriteLine($"  16384 hit callbacks; ordinary={ordinary.Emissions}, piercing including death={piercing.Emissions}");
    }

    static void BossDespawnAndInterruptedPhase()
    {
        for (int i = 0; i < Game.player.Length; i++)
            Game.player[i] = new Player { whoAmI = i, dead = true, active = i == 0 };

        const int minaSlot = 21, mestariSlot = 22;
        var mina = new MinaTheWitchBoss();
        var mestari = new MestarienMestari();
        foreach (var (boss, slot) in new (ModNPC, int)[] { (mina, minaSlot), (mestari, mestariSlot) })
        {
            var entity = new NPC { whoAmI = slot, target = 0, active = true, timeLeft = 600 };
            AttachEntity(typeof(ModNPC), boss, entity);
            typeof(NPC).GetProperty("ModNPC", Instance).SetValue(entity, boss);
            boss.GetType().GetField("_initialized", Instance).SetValue(boss, true);
            Game.npc[slot] = entity;
            boss.AI();
            Check(entity.timeLeft <= 20 && entity.velocity.Y < 0,
                $"{boss.GetType().Name} did not start despawn when all players were dead");
        }

        var interrupted = Spawn<SaltDeathiumLabyrinthProjectile>(mestariSlot);
        interrupted.AI();
        Check(!interrupted.Projectile.active, "labyrinth survived after its owner left the Salt phase");
    }

    static void BossExtraAI()
    {
        static byte[] Serialize(ModNPC boss)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            boss.SendExtraAI(writer);
            return stream.ToArray();
        }

        foreach (var (source, peer) in new (ModNPC, ModNPC)[]
            {
                (new MinaTheWitchBoss(), new MinaTheWitchBoss()), (new MestarienMestari(), new MestarienMestari())
            })
        {
            var type = source.GetType();
            var phase = type.GetField("_state", Instance);
            string phaseName = source is MinaTheWitchBoss ? "Phase2Transition_MeditationHell" : "DeathSupernova";
            phase.SetValue(source, Enum.Parse(phase.FieldType, phaseName));
            type.GetField("_stateTimer", Instance).SetValue(source, 117);
            type.GetField("_attackCycleIndex", Instance).SetValue(source, 3);
            type.GetField("_desperateTriggered", Instance).SetValue(source, true);
            var orbs = type.GetField("_orbProfile", Instance);
            orbs.SetValue(source, orbs.FieldType.GetMethod("FromOrbCount", Static).Invoke(null, [12]));
            byte[] previous = Serialize(source);
            using var state = new BinaryReader(new MemoryStream(previous));
            peer.ReceiveExtraAI(state);
            Check(state.BaseStream.Position == previous.Length && Serialize(peer).SequenceEqual(previous),
                $"{type.Name} round-trip lost a phase, orb profile or attack state");
            Console.WriteLine($"  {type.Name} extra AI: {previous.Length} bytes");
        }
    }

    static void ParticleCpuLoad()
    {
        var particles = new ParticleSystem();
        var old = Game.dedServ;
        Game.dedServ = false;
        var style = new ParticleSystemStyle { Drag = 1f };
        void SpawnParticle() => ParticleSystem.Spawn(style, Vector2.Zero, Vector2.UnitX,
            lifetimeOverride: int.MaxValue, initialRotation: 0f);
        void Measure(string name, Action operation)
        {
            const int iterations = 20000;
            for (int i = 0; i < 2048; i++) operation();
            long start = Stopwatch.GetTimestamp();
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++) operation();
            bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
            Console.WriteLine(FormattableString.Invariant(
                $"LOAD {name} iterations={iterations} elapsed_ms={Stopwatch.GetElapsedTime(start).TotalMilliseconds:F2} bytes={bytes}"));
        }
        try
        {
            particles.ClearWorld();
            Measure("particle_update_empty", particles.PostUpdateDusts);
            for (int i = 0; i < 1400; i++) SpawnParticle();
            Measure("particle_update_full", particles.PostUpdateDusts);
            Measure("particle_spawn_full", SpawnParticle);
        }
        finally
        {
            particles.ClearWorld();
            Game.dedServ = old;
        }
    }

    static void BossProjectiles()
    {
        const int slot = 20;
        Game.npc[slot] = new NPC { active = false };
        var missingRing = Spawn<MinaHazardRingProjectile>(slot);
        var missingBeam = Spawn<MinaMeditationBeamProjectile>(slot);
        var missingWard = Spawn<MinaAmuletWardOrbProjectile>(slot);
        var missingLabyrinth = Spawn<SaltDeathiumLabyrinthProjectile>(slot);
        foreach (var projectile in new ModProjectile[] { missingRing, missingBeam, missingWard, missingLabyrinth })
        {
            projectile.AI();
            Check(!projectile.Projectile.active, $"{projectile.GetType().Name} survived an empty owner slot");
        }

        Game.npc[slot] = new NPC { active = true, type = NPCID.BlueSlime, Center = new Vector2(300f, 600f) };
        var ward = Spawn<MinaAmuletWardOrbProjectile>(slot);
        var labyrinth = Spawn<SaltDeathiumLabyrinthProjectile>(slot);
        var ring = Spawn<MinaHazardRingProjectile>(slot);
        var beam = Spawn<MinaMeditationBeamProjectile>(slot);
        var saw = Spawn<MinaOmegaSawProjectile>(slot);
        foreach (var projectile in new ModProjectile[] { ward, labyrinth, ring, beam, saw }) projectile.AI();
        Check(!ward.Projectile.active && !labyrinth.Projectile.active, "typed owner validation failed");
        Console.WriteLine($"  foreign slot reuse: ring={ring.Projectile.active}, beam={beam.Projectile.active}, saw={saw.Projectile.active}");
        Check(!ring.Projectile.active && !beam.Projectile.active,
            "Mina hazards follow a foreign NPC occupying the defeated boss slot");
    }
}
