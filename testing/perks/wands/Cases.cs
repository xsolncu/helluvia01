using System;
using System.IO;
using System.Linq;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Mechanics.Perks.WandSynergy;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Mechanics.TinkerWands.Items;
using helluvia01.Content.Mechanics.TinkerWands.Projectiles;
using helluvia01.Content.Mechanics.TinkerWands.UI;
using Terraria;

static class Cases
{
    static WandCastEngine Engine(params SpellId[] deck) => Engine(false, deck);
    static WandCastEngine Engine(bool shuffle, params SpellId[] deck) => new(new WandStats("Test", shuffle, 1, 20, 36, 1000, 0, 16, 12), deck, 18);

    static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception(label);
        Console.WriteLine($"PASS {label}");
    }

    static void Main(string[] args)
    {
        if (args is ["--stress"])
        {
            StressChecks.Run();
            return;
        }
        var values = new WandPactStats { Enabled = WandPactMark.Primer, PrimerDiscount = .2f, PrimerDelay = 3f };
        var engine = Engine(SpellId.SpeedUp, SpellId.DamagePlus, SpellId.SparkBolt, SpellId.SparkBolt);
        var baseline = Engine(SpellId.SpeedUp, SpellId.DamagePlus, SpellId.SparkBolt, SpellId.SparkBolt);
        baseline.TryCast(out var plain);
        engine.TryCast(out var pact, values);
        Check(Math.Abs(engine.CurrentMana - baseline.CurrentMana - .2f * SpellRegistry.Get(SpellId.SpeedUp).ManaCost) < .001f,
            "only the first paid root modifier is discounted");
        Check(pact.AppliedCooldownTicks == plain.AppliedCooldownTicks + 3, "primer toll extends the cast once");
        Check(pact.PlannedSpawnCount == plain.PlannedSpawnCount, "primer does not add a spell");

        var reloadDeck = new[] { SpellId.DoubleSpell, SpellId.SparkBolt, SpellId.TriplicateBolt };
        var reload = Engine(reloadDeck).PreviewCast();
        var terminalStats = new WandPactStats { Enabled = WandPactMark.Terminal, TerminalDamage = .14f, TerminalDelay = 4f };
        var terminal = Engine(reloadDeck).PreviewCast(terminalStats);
        Check(terminal.Reloaded && terminal.Shots[0].Damage == reload.Shots[0].Damage && terminal.Shots[1].Damage > reload.Shots[1].Damage,
            "terminal proof empowers only the last ordered lane");
        Check(terminal.AppliedCooldownTicks == reload.AppliedCooldownTicks + 4, "terminal toll is paid only on the reloading cast");
        Check(Engine(SpellId.SparkBolt).PreviewCast(terminalStats).Shots[0].Damage == 65,
            "terminal proof does not reward a one-card loop");

        var shuffleStats = new WandPactStats { Enabled = WandPactMark.Shuffle, ShuffleRecharge = .18f, ShuffleDelay = 3f };
        var shuffled = Engine(true, SpellId.SparkBolt, SpellId.SparkBolt);
        Check(shuffled.PreviewCast(shuffleStats).AppliedCooldownTicks == shuffled.PreviewCast().AppliedCooldownTicks,
            "shuffled reliquary does not reward the first non-reload");
        Advance(shuffled);
        Check(shuffled.PreviewCast(shuffleStats).AppliedCooldownTicks == 33, "shuffled reload saves six recharge ticks and pays three cycle ticks");
        Check(Engine(reloadDeck).PreviewCast(shuffleStats).AppliedCooldownTicks == reload.AppliedCooldownTicks,
            "ordered deck cannot claim shuffled reliquary");

        var choir = new WandPactStats { Enabled = WandPactMark.Chorus, ChorusSpread = .30f, ChorusSpeed = .12f };
        var chorused = Engine(reloadDeck).PreviewCast(choir);
        Check(chorused.Shots.Zip(reload.Shots).All(s => s.First.SpreadDegrees < s.Second.SpreadDegrees && s.First.Speed < s.Second.Speed),
            "distinct mobile lanes narrow with a speed toll");
        var repeated = Engine(SpellId.DoubleSpell, SpellId.SparkBolt, SpellId.SparkBolt).PreviewCast(choir);
        Check(repeated.Shots.All(s => s.PactMarks == WandPactMark.None), "multicast copies of the same spell are not a chorus");

        var fuseDeck = new[] { SpellId.SparkBoltTrigger, SpellId.SparkBoltTrigger, SpellId.SparkBolt };
        var fused = Engine(fuseDeck).PreviewCast(new() { Enabled = WandPactMark.Fuse, FuseDamage = .18f, FuseCarrier = .12f });
        var carrier = fused.Shots.Single();
        var child = carrier.TriggerPayload.Single();
        Check(carrier.Damage == 48 && child.Damage == 57 && child.TriggerPayload.Single().Damage == 76,
            "each trigger edge buffs its child once and charges its carrier once");
        Check(fused.PlannedSpawnCount == 3, "fuse does not duplicate the payload");

        var cinders = new WandPactStats { Enabled = WandPactMark.Cinder, CinderHaste = 4f, CinderLifetime = .18f };
        var cinderDeck = new[] { SpellId.SpeedUp, SpellId.DamagePlus, SpellId.SparkBolt, SpellId.SparkBolt };
        var inked = Engine(cinderDeck).PreviewCast(cinders);
        var uninked = Engine(cinderDeck).PreviewCast();
        Check(inked.AppliedCooldownTicks == uninked.AppliedCooldownTicks - 4 && inked.Shots[0].LifetimeTicks < uninked.Shots[0].LifetimeTicks,
            "two different paid modifiers trade bolt lifetime for speed on a non-reload");
        Check(Engine(SpellId.SpeedUp, SpellId.SpeedUp, SpellId.SparkBolt, SpellId.SparkBolt).PreviewCast(cinders).Shots[0].LifetimeTicks == 48,
            "repeating a paid modifier is not a chain");

        var wrapped = Engine(SpellId.SparkBolt, SpellId.DoubleSpell, SpellId.TriplicateBolt);
        Advance(wrapped);
        var withoutWrap = wrapped.PreviewCast();
        var palimpsest = wrapped.PreviewCast(new() { Enabled = WandPactMark.Wrap, WrapDamage = .24f, WrapDelay = 8f });
        Check(palimpsest.Wrapped && palimpsest.Shots[0].Damage == withoutWrap.Shots[0].Damage && palimpsest.Shots[1].Damage > withoutWrap.Shots[1].Damage,
            "palimpsest empowers the first lane only after a genuine wrap");
        Check(palimpsest.AppliedCooldownTicks == withoutWrap.AppliedCooldownTicks + 8, "palimpsest taxes the wrapped reload once");

        CheckWire(carrier);
        CheckPreview(cinderDeck, cinders);
        CheckBoundPacts();
    }

    static void CheckBoundPacts()
    {
        var player = new Player();
        var pacts = new WandPactDefinition[] { new PrimerTithePerk(), new TerminalProofPerk(), new ReliquaryOfLotsPerk(),
            new ChoirOfSplitLightPerk(), new LiveFuseLitanyPerk(), new CinderHourglassPerk(), new LastPalimpsestPerk() };
        foreach (var pact in pacts) PerkRegistry.Registered.Add(pact.Name, pact);
        Check(pacts.All(pact => !pact.IsUnlocked(player)), "wand pacts require a wand in inventory");
        player.inventory[0] = new Item(2, new NoitaWandBase());
        Check(pacts.Count(pact => pact.IsUnlocked(player)) == 1, "only the primer unlocks before boss progression");
        NPC.downedBoss1 = true;
        Check(pacts.Count(pact => pact.IsUnlocked(player)) == 2, "first boss unlocks Terminal Proof");
        Terraria.Main.hardMode = NPC.downedMechBossAny = NPC.downedPlantBoss = NPC.downedMoonlord = true;
        Check(pacts.All(pact => pact.IsUnlocked(player)), "all progression thresholds eventually unlock");
        Check(WandPacts.Resolve(player) == default, "unbound pacts grant neither boon nor toll");
        foreach (var pact in pacts) player.Perks.Stacks.Add(pact.Name, 1);
        var normal = WandPacts.Resolve(player);
        Check(normal.Enabled == WandPactMark.All, "owned defined pacts supply all seven profiles");
        player.armor[3] = new Item(1);
        player.Seal.RequestToggleSeal(nameof(PrimerTithePerk));
        var profane = WandPacts.Resolve(player);
        Check(profane == (normal with { PrimerDelay = 0f }), "Profane seal removes the whole toll but preserves every benefit");
        player.Seal.RequestToggleSeal(nameof(LiveFuseLitanyPerk));
        var cataclysmic = WandPacts.Resolve(player);
        Check(cataclysmic == (normal with { FuseCarrier = normal.FuseCarrier * .4f }), "Cataclysmic seal reduces only its toll by 60%");
        player.Seal.RequestToggleSeal(nameof(LastPalimpsestPerk));
        var diabolical = WandPacts.Resolve(player);
        Check(diabolical == (normal with { WrapDelay = normal.WrapDelay * .6f }), "Diabolical seal reduces only its toll by 40%");
        player.armor[3] = new Item();
        Check(WandPacts.Resolve(player) == normal, "unequipping restores the pact tolls on the next cast");

        using var provider = PerkStatPipeline.Register("WandTests/Amplify", nameof(CinderHourglassPerk), "BoltLifetimeLoss", (_, toll) => toll * 4f);
        float amplified = WandPacts.Resolve(player).CinderLifetime;
        player.armor[3] = new Item(1);
        player.Seal.RequestToggleSeal(nameof(CinderHourglassPerk));
        Check(Math.Abs(WandPacts.Resolve(player).CinderLifetime - amplified * .4f) < .0001f,
            "seal keeps the same percentage reduction with a bounded stat-provider toll");
    }

    static void CheckWire(CompiledShot shot)
    {
        int remaining = WandShotWire.Nodes;
        var snapshot = WandShotWire.Snapshot(shot, d => d * 2, ref remaining);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        remaining = WandShotWire.Nodes;
        WandShotWire.Write(writer, snapshot, ref remaining);
        stream.Position = 0;
        using var reader = new BinaryReader(stream);
        remaining = WandShotWire.Nodes;
        var received = WandShotWire.Read(reader, ref remaining);
        Check(stream.Length == 81 && stream.Position == stream.Length, "three-node pact payload fits the original wire size");
        EqualShots(snapshot, received);
        Check(received.Damage == 96 && received.TriggerPayload[0].TriggerPayload[0].Damage == 152,
            "wire reconstructs the source damage snapshot through nested payloads");
    }

    static void EqualShots(CompiledShot expected, CompiledShot actual)
    {
        Check((expected with { TriggerPayload = actual.TriggerPayload }) == actual,
            $"wire restores {actual.SpellId} gameplay fields and pact marks");
        Check(expected.TriggerPayload.Count == actual.TriggerPayload.Count, "wire preserves payload topology");
        foreach (var (left, right) in expected.TriggerPayload.Zip(actual.TriggerPayload)) EqualShots(left, right);
    }

    static void CheckPreview(SpellId[] deck, WandPactStats stats)
    {
        var engine = Engine(deck);
        var preview = new WandPreviewPlayback();
        preview.Update(engine, null, 0);
        preview.Update(engine, null, 0f, stats);
        Check(preview.Timeline.Cues.Single().Pacts == WandPactMark.Cinder, "animated preview carries a pact cue from the actual cast result");
        Check(engine.CurrentMana == engine.Stats.ManaMax && engine.CooldownTicks == 0, "preview does not spend resources or start a cooldown");
        engine.TryCast(out var actual, stats);
        Check(preview.Snapshot.AppliedCooldownTicks == actual.AppliedCooldownTicks, "preview refreshes on a pact change and matches the cast cycle");
        EqualShots(preview.Snapshot.Shots[0], actual.Shots[0]);
    }

    static void Advance(WandCastEngine engine)
    {
        engine.TryCast(out _);
        while (engine.CooldownTicks > 0) engine.TickUpdate();
    }

}
