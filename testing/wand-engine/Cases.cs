using System;
using System.Linq;
using helluvia01.Content.Mechanics.TinkerWands.Engine;
using helluvia01.Content.Mechanics.TinkerWands.Data;
using static helluvia01.Content.Mechanics.TinkerWands.Data.SpellId;

class Cases
{
    static readonly WandStats Stats = new("Checks", false, 1, 10, 10, 10000, 0, 128, 0);
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static CastResult Cast(WandCastEngine wand)
    {
        Check(wand.TryCast(out var result), "cast unexpectedly blocked");
        return result;
    }
    static void TauSnapshot()
    {
        var cast = Cast(new(Stats, new[]{Tau, SparkBoltTrigger, SparkBolt}));
        Check(cast.Shots.Select(s => s.SpellId).SequenceEqual(new[]{SparkBoltTrigger, SparkBolt}), "Tau changed its second copy after a trigger consumed the deck");
    }
    static void ModifierMappings()
    {
        var flags = new (SpellId Card, Func<CompiledShot, bool> Active)[] {
            (PingPongPath, s => s.IsPingPong), (SpiralArc, s => s.IsSpiralArc), (PhasingArc, s => s.IsPhasing),
            (Boomerang, s => s.IsBoomerang), (ChaosLarpa, s => s.HasChaosLarpa), (ExplosiveShot, s => s.IsExplosive),
            (Bloodlust, s => s.FriendlyFire), (MatterEater, s => s.IsMatterEater), (CriticalPlus, s => s.CritChanceBonus == 45)
        };
        foreach (var flag in flags)
        {
            var shot = Cast(new(Stats, new[]{flag.Card, SparkBolt})).Shots.Single();
            Check(flag.Active(shot) && flags.Count(f => f.Active(shot)) == 1, $"wrong compiled flags for {flag.Card}");
        }
    }
    static void AlwaysCastMana()
    {
        var wand = new WandCastEngine(Stats with { AlwaysCast = AddMana }, new[]{SparkBolt});
        wand.TryConsumeMana(Stats.ManaMax);
        Check(Cast(wand).Shots.Count == 1 && wand.CurrentMana == 25, "always-cast Add Mana must fund the same cast");
    }
    static void DividedModifiers()
    {
        var fast = Cast(new(Stats, new[]{DivideBy10, DivideBy10, SpeedUp, SpeedUp, SparkBolt})).Shots.Single();
        Check(float.IsFinite(fast.Speed) && fast.Speed > 18 && fast.Speed <= 96, "folded speed exceeds projectile limit");
        var recharge = Cast(new(Stats with { BaseCastDelayTicks = 100, BaseRechargeTicks = 200 }, new[]{DivideBy4, ReduceRechargeTime, SparkBolt}));
        Check(recharge.AppliedCooldownTicks == 120, "divided recharge modifiers must apply their timing deltas");
        var delay = Cast(new(Stats with { BaseCastDelayTicks = 100 }, new[]{DivideBy4, ReduceRechargeTime, SparkBolt}));
        Check(delay.AppliedCooldownTicks == 73, "folded cast delay not applied");
        var heavy = Cast(new(Stats, new[]{DivideBy10, DivideBy10, HeavyShot, DamagePlus, SparkBolt})).Shots.Single();
        Check(heavy.Damage > 65 && heavy.Damage < 310000 && heavy.SpreadDegrees <= 180 && heavy.Speed >= 1, "folded shot stats out of bounds");
    }
    static void BurstBudget()
    {
        // Each triplicate carrier independently fires its payload. A template count is not a spawn count.
        var cards = new[]{AddTrigger, TriplicateBolt}.Concat(Enumerable.Repeat(QuadrupleSpell, 4)).Concat(Enumerable.Repeat(TriplicateBolt, 24));
        var cast = Cast(new(Stats, cards));
        static int Count(CompiledShot shot) => shot.BurstCount * (1 + shot.TriggerPayload.Sum(Count));
        int spawned = cast.Shots.Sum(Count);
        Check(cast.PlannedSpawnCount == spawned, "reported spawn count disagrees with the expanded tree");
        Check(spawned == 48, $"expected full 48-spawn budget, got {spawned}");
    }
    static void DividedShotIsolation()
    {
        var cast = Cast(new(Stats with { SpellsPerCast = 3 }, new[]{SparkBolt, DivideBy4, SparkBolt, SparkBolt}));
        var damage = SpellRegistry.Get(SparkBolt).BaseDamage;
        Check(cast.Shots.Count == 6 && cast.Shots[0].Damage == damage && cast.Shots[^1].Damage == damage, "Divide modified an unrelated projectile");
        Check(cast.Shots.Skip(1).Take(4).All(s => s.Damage < damage), "physical copies lost their scaling");
    }
    static void ResourcePreservingReconfigure()
    {
        var wand = new WandCastEngine(Stats, new[]{SparkBolt});
        var cast = Cast(wand);
        wand.TickUpdate();
        float mana = wand.CurrentMana;
        wand.ReconfigurePreservingResources(Stats, new[]{TriplicateBolt});
        Check(wand.CooldownTicks == cast.AppliedCooldownTicks - 1 && wand.LastAppliedCooldownTicks == cast.AppliedCooldownTicks && wand.CurrentMana == mana, "reconfiguration reset resources or cooldown denominator");
        wand.ReconfigurePreservingResources(Stats with { ManaMax = 100 }, wand.Slots);
        Check(wand.CurrentMana == 100 && wand.Slots.Single() == TriplicateBolt, "mana cap or aliased slots lost");
        while (wand.CooldownTicks > 0) wand.TickUpdate();
        Check(Cast(wand).Shots.Single().SpellId == TriplicateBolt, "reconfiguration did not replace deck");
    }
    static void PreviewDoesNotAdvanceShuffle()
    {
        var stats = Stats with { Shuffle = true, SpellsPerCast = 2 };
        var cards = new[]{SparkBolt, BouncingBurst, HeavyShot, TriplicateBolt, SmallTeleportBolt, LuminousDrill, DoubleSpell};
        var wand = new WandCastEngine(stats, cards, shuffleSeed: 42);
        var control = new WandCastEngine(stats, cards, shuffleSeed: 42);
        static string Snapshot(CastResult cast) => System.Text.Json.JsonSerializer.Serialize(cast);
        for (int i = 0; i < 32; i++)
        {
            var before = (wand.CurrentMana, wand.CooldownTicks, wand.LastAppliedCooldownTicks);
            var preview = Snapshot(wand.PreviewCast());
            Check(preview == Snapshot(wand.PreviewCast()) && before == (wand.CurrentMana, wand.CooldownTicks, wand.LastAppliedCooldownTicks), "preview changed resources or RNG");
            while (wand.CooldownTicks > 0) { wand.TickUpdate(true); control.TickUpdate(true); }
            var actual = Snapshot(Cast(wand));
            Check(preview == actual && Snapshot(Cast(control)) == actual, "preview diverged from untouched deck");
        }
    }
    static void DividedShotCopySpread()
    {
        var cast = Cast(new(Stats with { SpellsPerCast = 2 }, new[]{DivideBy4, CircleOfVigour, CircleOfVigour}));
        Check(cast.Shots.Take(4).All(s => s.SpreadDegrees >= 5.5f) && cast.Shots[^1].SpreadDegrees == 0f, "divide copy fan leaked to ordinary shot");
    }
    static void FoldedLimits()
    {
        var field = Cast(new(Stats, new[]{DivideBy10, DivideBy10, DamageField, SparkBolt})).Shots.Single();
        Check(field.DamageFieldStacks == 8, "folded field count exceeds projectile wire limit");
        var longCast = Cast(new(Stats with { BaseCastDelayTicks = int.MaxValue }, new[]{DivideBy10, DivideBy10, HeavyShot, SparkBolt}));
        Check(longCast.AppliedCooldownTicks == 3600, "cast timing wrapped or escaped the one-minute limit");
    }
    static void CheckIndividualProjectiles()
    {
        int checkedSpells = 0;
        foreach (var spell in SpellRegistry.AllDefinitions.Where(spell => spell.Category == SpellCategory.Projectile))
        {
            var payable = new WandCastEngine(Stats, new[] { spell.Id });
            payable.RestoreResources(Math.Max(0, spell.ManaCost), 0, 0);
            var result = Cast(payable);
            var shot = result.Shots.Single();
            Check(shot.SpellId == spell.Id && shot.BurstCount == spell.BurstCount &&
                shot.LifetimeTicks == Math.Max(1, spell.BaseLifetimeTicks) && shot.Damage == spell.BaseDamage &&
                payable.CurrentMana == Math.Max(0, -spell.ManaCost), $"{spell.Id}: standalone cast differs from registry");
            if (spell.ManaCost > 0)
            {
                var poor = new WandCastEngine(Stats, new[] { spell.Id });
                poor.RestoreResources(spell.ManaCost - .25f, 0, 0);
                var rejected = Cast(poor);
                Check(rejected.Shots.Count == 0 && poor.CurrentMana == spell.ManaCost - .25f,
                    $"{spell.Id}: below exact mana gate, cast emitted or charged mana");
            }
            checkedSpells++;
        }
        Console.WriteLine($"PASS individual projectile spell cast and mana boundaries: {checkedSpells}");
    }

    static void Main(string[] args)
    {
        if (args is ["--projectile-cards"])
        {
            CheckIndividualProjectiles();
            return;
        }
        TauSnapshot();
        ModifierMappings();
        AlwaysCastMana();
        DividedModifiers();
        BurstBudget();
        DividedShotIsolation();
        ResourcePreservingReconfigure();
        PreviewDoesNotAdvanceShuffle();
        DividedShotCopySpread();
        FoldedLimits();
        Console.WriteLine("All engine regressions passed.");
    }
}
