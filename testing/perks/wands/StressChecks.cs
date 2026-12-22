using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Mechanics.Perks.WandSynergy;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Mechanics.TinkerWands.Projectiles;
using Terraria;
using static helluvia01.Content.Mechanics.TinkerWands.Data.SpellId;

static class StressChecks
{
    static readonly WandStats Stats = new("Stress", false, 4, 8, 24, 1000, 0, 128, 0);
    static readonly WandGearStats Gear = new(true, true, true, true, 12);
    static readonly SpellId[] Nested = [SparkBoltTrigger, SparkBoltTrigger, SparkBolt];
    static readonly SpellId[] Mixed = [AddMana, Alpha, Tau, DivideBy4, DivideBy10,
        DoubleSpell, SparkBoltTrigger, AddMana, TriplicateBolt, SparkBoltTrigger, Gamma, BouncingBurst];
    static readonly SpellId[] Branching = [AddTrigger, TriplicateBolt, QuadrupleSpell, QuadrupleSpell,
        QuadrupleSpell, QuadrupleSpell, .. Enumerable.Repeat(TriplicateBolt, 24)];

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static int SpawnCount(CompiledShot shot, int depth = 1)
    {
        Require(depth <= WandShotWire.Depth, "cast tree exceeds wire depth");
        Require(shot.BurstCount > 0 && float.IsFinite(shot.Speed), "invalid compiled shot");
        int children = 0;
        foreach (var child in shot.TriggerPayload) children += SpawnCount(child, depth + 1);
        return shot.BurstCount * (1 + children);
    }

    static bool SameShot(CompiledShot left, CompiledShot right)
    {
        if ((left with { TriggerPayload = right.TriggerPayload }) != right ||
            left.TriggerPayload.Count != right.TriggerPayload.Count) return false;
        for (int i = 0; i < left.TriggerPayload.Count; i++)
            if (!SameShot(left.TriggerPayload[i], right.TriggerPayload[i])) return false;
        return true;
    }

    static void CheckMetaAndBudget()
    {
        var stats = Stats with { SpellsPerCast = 1 };
        var alpha = new WandCastEngine(stats, [SparkBolt, Alpha]);
        Require(alpha.TryCast(out _), "alpha setup cast");
        while (alpha.CooldownTicks > 0) alpha.TickUpdate(true);
        Require(alpha.PreviewCast().Shots.Single().SpellId == SparkBolt, "Alpha must copy the first card");
        Require(new WandCastEngine(stats, [Gamma, SparkBolt]).PreviewCast().Shots.Single().SpellId == SparkBolt,
            "Gamma must copy the last card");
        var loop = new WandCastEngine(stats, [Gamma, Alpha]).PreviewCast();
        Require(loop.PlannedSpawnCount == 0 && loop.AppliedCooldownTicks > 0, "Alpha/Gamma mutual copy must stop");
        var empty = new WandCastEngine(stats, [Tau, Tau, Tau]).PreviewCast();
        Require(empty.PlannedSpawnCount == 0, "Tau must skip self-copies");
        var longTrigger = new WandCastEngine(stats, Enumerable.Repeat(SparkBoltTrigger, 24)).PreviewCast();
        Require(longTrigger.Shots.Count == 1 && longTrigger.Shots.Sum(shot => SpawnCount(shot)) < 24,
            "nested trigger depth must stop before exhausting deck");
    }

    static void CheckCasts()
    {
        SpellId[][] decks = [Mixed, Branching, [Gamma, Alpha], [Tau, SparkBoltTrigger, DivideBy10, SparkBoltTrigger,
            AddMana, DivideBy4, DoubleSpell, TriplicateBolt], Enumerable.Repeat(SparkBoltTrigger, 24).ToArray()];
        int peak = 0;
        for (int seed = 0; seed < 32; seed++)
        {
            foreach (var deck in decks)
            {
                var engine = new WandCastEngine(Stats with { Shuffle = seed % 2 == 0 }, deck, seed + 1);
                for (int iteration = 0; iteration < 64; iteration++)
                {
                    if (iteration % 8 == 0) engine.RestoreResources(iteration % 16 == 0 ? 0f : Stats.ManaMax, 0, 0);
                    float before = engine.CurrentMana;
                    var preview = engine.PreviewCast(default, Gear);
                    Require(engine.CurrentMana == before && engine.CooldownTicks == 0, "preview changed live resources");
                    Require(engine.TryCast(out var cast, default, Gear), "ready cast refused");
                    Require(preview.PlannedSpawnCount == cast.PlannedSpawnCount &&
                        preview.AppliedCooldownTicks == cast.AppliedCooldownTicks &&
                        preview.TerrariaManaCost == cast.TerrariaManaCost &&
                        preview.Shots.Count == cast.Shots.Count && preview.Shots.Zip(cast.Shots).All(pair => SameShot(pair.First, pair.Second)),
                        $"preview diverged at seed {seed}, cast {iteration}");
                    int count = cast.Shots.Sum(shot => SpawnCount(shot));
                    Require(count == cast.PlannedSpawnCount && count <= 48, $"physical spawn budget mismatch: {count}/{cast.PlannedSpawnCount}");
                    Require(engine.CurrentMana >= 0 && engine.CurrentMana <= Stats.ManaMax && engine.CooldownTicks is > 0 and <= 3600,
                        "resource limits violated");
                    peak = Math.Max(peak, count);
                    while (engine.CooldownTicks > 0) engine.TickUpdate(true);
                }
            }
        }
        Console.WriteLine($"PASS 10240 paired previews/casts, 32 seeds, five decks, peak {peak} planned spawns");
    }

    static void CheckSustainedPacts()
    {
        var player = new Player();
        var pact = new LiveFuseLitanyPerk();
        PerkRegistry.Registered.Add(pact.Name, pact);
        player.Perks.Stacks.Add(pact.Name, 1);
        player.armor[3] = new Item(1);
        player.Seal.RequestToggleSeal(pact.Name);
        using var provider = PerkStatPipeline.Register("Audit", pact.Name, "CarrierDamageLoss", (_, toll) => toll * 1.5f);
        var stats = Stats with { SpellsPerCast = 1 };
        var engine = new WandCastEngine(stats, Nested);
        var equipped = WandPacts.Resolve(player);
        int updates = 0;
        for (int cast = 0; cast < 1024; cast++)
        {
            bool wearSeal = cast % 2 == 0;
            player.armor[3] = new Item(wearSeal ? 1 : 0);
            if (cast == 512)
            {
                var tag = new Terraria.ModLoader.IO.TagCompound();
                player.armor[3] = new Item(1);
                player.Seal.SaveData(tag);
                var restored = new Player();
                restored.Seal.LoadData(tag);
                restored.Perks.Stacks.Add(pact.Name, 1);
                restored.armor[3] = player.armor[3];
                player = restored;
            }
            var pacts = WandPacts.Resolve(player);
            Require(pacts.FuseDamage == equipped.FuseDamage &&
                Math.Abs(pacts.FuseCarrier * (wearSeal ? 1f : .4f) - equipped.FuseCarrier) < .00001f,
                "repeated gear or save/load altered pact toll or benefit");
            engine.RestoreResources(stats.ManaMax, 0, 0);
            var control = engine.PreviewCast(pacts);
            var gear = Gear with { Mana = cast % 4 < 2 ? 12 : 11 };
            Require(engine.TryCast(out var result, pacts, gear), "equipped cast refused");
            Require(result.PlannedSpawnCount == 3 && result.TerrariaManaCost == (gear.Mana == 12 ? 12 : 0),
                "equipment charged mana more than once or altered projectile count");
            var child = result.Shots.Single().TriggerPayload.Single();
            float scale = 1.25f * (gear.Mana == 12 ? 1.22f : 1f);
            Require(child.Damage == (int)Math.Round(control.Shots[0].TriggerPayload[0].Damage * scale) &&
                child.CritChanceBonus == control.Shots[0].TriggerPayload[0].CritChanceBonus + 15,
                "pact and equipment must apply once to trigger damage and crit");

            int budget = WandShotWire.Nodes;
            var shot = WandShotWire.Snapshot(result.Shots[0], damage => 2 * damage, ref budget);
            using var payload = new MemoryStream();
            using var writer = new BinaryWriter(payload);
            budget = WandShotWire.Nodes;
            WandShotWire.Write(writer, shot, ref budget);
            payload.Position = 0;
            using var reader = new BinaryReader(payload);
            budget = WandShotWire.Nodes;
            var received = WandShotWire.Read(reader, ref budget);
            Require(received.TriggerPayload[0].Damage == child.Damage * 2 &&
                payload.Position == payload.Length && budget == WandShotWire.Nodes - 3,
                "wire changed trigger damage, topology, or byte alignment");
            while (engine.CooldownTicks > 0)
            {
                engine.TickUpdate(true);
                player.Seal.PostUpdate();
                updates++;
            }
        }
        Console.WriteLine($"PASS 1024 equipped casts and payload round-trips, {updates} engine/seal ticks, seal loaded before perk ownership");
    }

    static void Measure(string name, SpellId[] deck)
    {
        const int casts = 20000;
        var engine = new WandCastEngine(Stats, deck);
        for (int i = 0; i < 2048; i++) engine.PreviewCast(default, Gear);
        for (int sample = 1; sample <= 3; sample++)
        {
            int spawns = 0;
            long start = Stopwatch.GetTimestamp();
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < casts; i++)
                spawns += engine.PreviewCast(default, Gear).PlannedSpawnCount;
            bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
            double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Console.WriteLine(FormattableString.Invariant(
                $"LOAD {name} sample={sample} casts={casts} elapsed_ms={elapsed:F2} bytes_per_cast={(double)bytes / casts:F0} spawns={spawns}"));
        }
    }

    internal static void Run()
    {
        CheckMetaAndBudget();
        CheckCasts();
        CheckSustainedPacts();
        Measure("single", [SparkBolt]);
        Measure("mixed", Mixed);
        Measure("branching", Branching);
    }
}
