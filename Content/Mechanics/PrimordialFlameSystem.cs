#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Buffs;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Mechanics.CombatDummy;
using helluvia01.Content.NPCs;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public sealed class PrimordialFlamePlayer : ModPlayer
{
    public float DamageMultiplier = 1f;
    public int BonusMaxStacks;
    public float DurationMultiplier = 1f;
    public int BonusDefenseShred;
    public float PrimordialFlameStrength = 1f;

    public override void ResetEffects()
    {
        DamageMultiplier = 1f;
        BonusMaxStacks = 0;
        DurationMultiplier = 1f;
        BonusDefenseShred = 0;
        PrimordialFlameStrength = 1f;
    }

    public override void UpdateDead() => ResetEffects();
}

public static class PrimordialFlameSystem
{
    public const int BaseMaxStacks = int.MaxValue;
    public const float PercentShredPerStackPerStrength = 0.001f;
    public const float MaxPercentShred = 0.85f;

    private static bool TryCalamityDowned(string bossKey)
    {
        try
        {
            if (ModLoader.TryGetMod("CalamityMod", out Mod cal)
                && cal.Call("GetBossDowned", bossKey) is bool downed)
                return downed;
        }
        catch { }
        return false;
    }

    public static float EvaluateWorldProgressionMultiplier()
    {
        if (TryCalamityDowned("supremewitchcalamitas") || TryCalamityDowned("exomechs"))
            return 18.0f;
        if (TryCalamityDowned("yharon"))
            return 12.5f;
        if (TryCalamityDowned("devourerofgods"))
            return 8.8f;
        if (TryCalamityDowned("providence"))
            return 5.8f;
        if (NPC.downedMoonlord)
            return 4.2f;
        if (NPC.downedGolemBoss)
            return 3.0f;
        if (NPC.downedPlantBoss)
            return 2.35f;
        if (NPC.downedMechBoss1 && NPC.downedMechBoss2 && NPC.downedMechBoss3)
            return 1.85f;
        if (NPC.downedMechBossAny)
            return 1.48f;
        if (Main.hardMode)
            return 1.18f;
        return 0.72f;
    }

    public static float EvaluatePercentDrAndDefenseShred(int stacks, float flameStrength = 1f)
    {
        if (stacks <= 0 || flameStrength <= 0f)
            return 0f;
        return Math.Clamp(stacks * PercentShredPerStackPerStrength * flameStrength, 0f, MaxPercentShred);
    }

    public static int EvaluateDefenseShred(int stacks, int bonusShred = 0)
    {
        if (stacks <= 0)
            return 0;
        int stackBonus = Math.Min(28, (int)MathF.Floor(MathF.Sqrt(stacks) * 2.0f));
        return stackBonus + bonusShred;
    }

    public static void ApplyPrimordialFlame(
        NPC target,
        Player owner,
        int stacks = 1,
        int durationTicks = 6 * 60,
        float weaponPotency = 1.0f,
        DamageClass? sourceClass = null)
    {
        if (!target.active || target.friendly || target.dontTakeDamage || target.life <= 0)
            return;

        NPC root = target.realLife >= 0 && target.realLife < Main.maxNPCs && Main.npc[target.realLife].active
            ? Main.npc[target.realLife]
            : target;

        if (!root.TryGetGlobalNPC(out PrimordialFlameGlobalNPC pf))
            return;

        var pp = owner.GetModPlayer<PrimordialFlamePlayer>();
        int finalDur = Math.Max(60, (int)MathF.Round(durationTicks * pp.DurationMultiplier));
        float strength = MathF.Max(0.1f, pp.PrimordialFlameStrength);

        DamageClass cls = sourceClass ?? ModContent.GetInstance<OccultDamageClass>();
        float basePotency = Math.Clamp(weaponPotency, 0.4f, 4.0f);
        float dummySimDmg = (root.type == ModContent.NPCType<HelluviaDummyNPC>() && !HelluviaDummySettings.IsAnyBossAlive())
            ? (HelluviaDummySettings.BonusDamagePercent / 100f)
            : 0f;
        float classMult = Math.Clamp(owner.GetTotalDamage(cls).ApplyTo(100f) / 100f + dummySimDmg, 0.75f, 8.0f);
        float effectivePower = basePotency * classMult * pp.DamageMultiplier;

        int oldStacks = pf.Stacks;
        pf.AddIndependentStacks(
            ownerWhoAmI: owner.whoAmI,
            addStacks: Math.Max(1, stacks),
            durationTicks: finalDur,
            effectivePower: effectivePower,
            flameStrength: strength,
            bonusShred: pp.BonusDefenseShred,
            unscaledPower: basePotency
        );

        root.AddBuff(ModContent.BuffType<PrimordialFlameDebuff>(), Math.Max(2, pf.RemainingTicks));

        if ((oldStacks / 10) < (pf.Stacks / 10) && pf.TryConsumeFlareBurstCooldown())
            TriggerPrimordialFlareBurst(root, owner, pf.Stacks, effectivePower * strength, basePotency, isMajor: pf.Stacks >= 20);
    }

    private static void TriggerPrimordialFlareBurst(NPC target, Player owner, int stacks, float power, float unscaledPotency, bool isMajor)
    {
        float prog = EvaluateWorldProgressionMultiplier();
        int burstDmg = Math.Max(12, (int)MathF.Round((isMajor ? 185f : 110f) * prog * power));
        double unscaledBurst = Math.Max(12.0, (isMajor ? 185.0 : 110.0) * prog * unscaledPotency);

        if (owner.whoAmI == Main.myPlayer && owner.active)
        {
            float rSq = (isMajor ? 210f : 150f) * (isMajor ? 210f : 150f);
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0)
                    continue;
                if (!n.CanBeChasedBy() && n.type != NPCID.TargetDummy)
                    continue;

                Vector2 closest = Vector2.Clamp(target.Center, n.Hitbox.TopLeft(), n.Hitbox.BottomRight());
                if (Vector2.DistanceSquared(target.Center, closest) > rSq)
                    continue;

                int dir = n.Center.X >= target.Center.X ? 1 : -1;
                using (CombatTelemetryBus.PushScope(CombatTelemetryBus.MakePrimordialFlameKey(isBurst: true), unscaledBurst, isMajor))
                {
                    owner.ApplyDamageToNPC(n, burstDmg, 2.5f, dir, crit: isMajor, ModContent.GetInstance<OccultDamageClass>());
                }
            }
        }

        if (!Main.dedServ)
        {
            float burstPitch = isMajor ? -0.25f : 0.05f;
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = burstPitch, Volume = 0.78f }, target.Center);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, isMajor ? 22 : 14, 10f, 36f, new Color(255, 118, 24), new Color(255, 240, 192), 0.89f, 8, 17, isMajor ? 1.38f : 1.12f);
            ParticleSystem.SpawnBurst(EffectDrawing.PrimordialAshFlameParticle, target.Center, isMajor ? 18 : 12, 4f, 14f, 0.80f, 1.55f);
            ParticleSystem.SpawnBurst(EffectDrawing.PrimordialEmberSparkParticle, target.Center, isMajor ? 14 : 9, 4.5f, 16f, 0.70f, 1.40f);
        }
    }
}

public sealed class PrimordialFlameGlobalNPC : GlobalNPC
{
    private struct StackInstance
    {
        public int RemainingTicks;
        public float Power;
        public float UnscaledPower;
        public float Strength;
        public int OwnerWhoAmI;
        public int BonusShred;
    }

    private static readonly Color FlameBurgundy = new(198, 24, 36);
    private static readonly Color FlameOrange = new(255, 134, 28);
    private static readonly Color FlameCore = new(255, 242, 198);

    public override bool InstancePerEntity => true;

    private readonly List<StackInstance> _instances = new();
    private int _dotTickCounter;
    private int _flareBurstCdTicks;

    public int Stacks => _instances.Count;
    public int RemainingTicks { get; private set; }
    public int OwnerWhoAmI { get; private set; } = -1;
    public float EffectivePower { get; private set; } = 1f;
    public int BonusDefenseShred { get; private set; }
    public float TotalPercentShred { get; private set; }

    public bool TryConsumeFlareBurstCooldown()
    {
        if (_flareBurstCdTicks > 0)
            return false;
        _flareBurstCdTicks = 90;
        return true;
    }

    public int ConsumeAllStacks()
    {
        int count = _instances.Count;
        _instances.Clear();
        RemainingTicks = 0;
        BonusDefenseShred = 0;
        TotalPercentShred = 0f;
        EffectivePower = 1f;
        return count;
    }

    public void AddIndependentStacks(int ownerWhoAmI, int addStacks, int durationTicks, float effectivePower, float flameStrength, int bonusShred, float unscaledPower = -1f)
    {
        OwnerWhoAmI = ownerWhoAmI;
        int dur = Math.Max(1, durationTicks);
        float str = MathF.Max(0.1f, flameStrength);
        float rawPower = unscaledPower > 0f ? unscaledPower : effectivePower;

        for (int i = 0; i < addStacks; i++)
        {
            _instances.Add(new StackInstance
            {
                RemainingTicks = dur,
                Power = effectivePower,
                UnscaledPower = rawPower,
                Strength = str,
                OwnerWhoAmI = ownerWhoAmI,
                BonusShred = bonusShred
            });
        }

        if (dur > RemainingTicks)
            RemainingTicks = dur;
        if (bonusShred > BonusDefenseShred)
            BonusDefenseShred = bonusShred;

        RecalculateAggregateStats();
    }

    private void RecalculateAggregateStats()
    {
        int n = _instances.Count;
        if (n <= 0)
        {
            TotalPercentShred = 0f;
            EffectivePower = 1f;
            return;
        }

        float sumPower = 0f;
        float sumStrength = 0f;
        for (int i = 0; i < n; i++)
        {
            sumPower += _instances[i].Power;
            sumStrength += _instances[i].Strength;
        }
        EffectivePower = sumPower / n;
        TotalPercentShred = Math.Clamp(sumStrength * PrimordialFlameSystem.PercentShredPerStackPerStrength, 0f, PrimordialFlameSystem.MaxPercentShred);
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (_instances.Count <= 0 || TotalPercentShred <= 0f)
            return;

        modifiers.Defense *= MathF.Max(0.15f, 1f - TotalPercentShred);
        if (BonusDefenseShred > 0)
            modifiers.Defense.Flat -= BonusDefenseShred;

        modifiers.FinalDamage *= (1f + TotalPercentShred);
    }

    public override void PostAI(NPC npc)
    {
        if (_flareBurstCdTicks > 0)
            _flareBurstCdTicks--;

        if (_instances.Count <= 0)
        {
            RemainingTicks = 0;
            BonusDefenseShred = 0;
            TotalPercentShred = 0f;
            return;
        }

        int maxRem = 0;
        int maxShred = 0;
        float totalPower = 0f;
        float totalUnscaled = 0f;
        float totalStrength = 0f;

        for (int i = _instances.Count - 1; i >= 0; i--)
        {
            StackInstance entry = _instances[i];
            entry.RemainingTicks--;
            if (entry.RemainingTicks <= 0)
            {
                int last = _instances.Count - 1;
                if (i != last)
                    _instances[i] = _instances[last];
                _instances.RemoveAt(last);
                continue;
            }

            _instances[i] = entry;
            if (entry.RemainingTicks > maxRem) maxRem = entry.RemainingTicks;
            if (entry.BonusShred > maxShred) maxShred = entry.BonusShred;
            totalPower += entry.Power;
            totalUnscaled += entry.UnscaledPower;
            totalStrength += entry.Strength;
        }

        RemainingTicks = maxRem;
        BonusDefenseShred = maxShred;

        int aliveStacks = _instances.Count;
        if (aliveStacks <= 0)
        {
            TotalPercentShred = 0f;
            EffectivePower = 1f;
            int buffIdx = npc.FindBuffIndex(ModContent.BuffType<PrimordialFlameDebuff>());
            if (buffIdx >= 0)
                npc.DelBuff(buffIdx);
            return;
        }

        EffectivePower = totalPower / aliveStacks;
        float avgUnscaled = totalUnscaled / aliveStacks;
        float avgStrength = totalStrength / aliveStacks;
        TotalPercentShred = Math.Clamp(totalStrength * PrimordialFlameSystem.PercentShredPerStackPerStrength, 0f, PrimordialFlameSystem.MaxPercentShred);

        _dotTickCounter++;
        if (_dotTickCounter >= 15)
        {
            _dotTickCounter = 0;
            float prog = PrimordialFlameSystem.EvaluateWorldProgressionMultiplier();
            float stackFactor = MathF.Pow(aliveStacks, 0.90f);
            float dps = (12.0f * stackFactor + 15f) * prog * EffectivePower * avgStrength;
            float unscaledDps = (12.0f * stackFactor + 15f) * prog * avgUnscaled;
            int tickDmg = Math.Max(4, (int)MathF.Round(dps * 0.25f));
            double unscaledTickDmg = Math.Max(1.0, unscaledDps * 0.25);

            if (OwnerWhoAmI >= 0 && OwnerWhoAmI < Main.maxPlayers)
            {
                Player owner = Main.player[OwnerWhoAmI];
                if (owner.active && OwnerWhoAmI == Main.myPlayer)
                {
                    NPC.HitInfo hit = new()
                    {
                        Damage = tickDmg,
                        Knockback = 0f,
                        HitDirection = 0,
                        Crit = false,
                        DamageType = ModContent.GetInstance<OccultDamageClass>()
                    };
                    using (CombatTelemetryBus.PushScope(CombatTelemetryBus.MakePrimordialFlameKey(isBurst: false), unscaledTickDmg, isCrit: false))
                    {
                        npc.StrikeNPC(hit, fromNet: false, noPlayerInteraction: false);
                    }
                    if (Main.netMode != NetmodeID.SinglePlayer)
                        NetMessage.SendStrikeNPC(npc, hit);
                }
            }
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(npc.Center, new Vector3(1.05f, 0.28f, 0.10f) * Math.Clamp(0.45f + aliveStacks * 0.025f, 0.45f, 1.30f));
            int rate = aliveStacks >= 20 ? 3 : 5;
            if (Main.GameUpdateCount % rate == 0)
            {
                Vector2 pos = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.PrimordialAshFlameParticle : EffectDrawing.PrimordialEmberSparkParticle,
                    pos,
                    new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-3.8f, -1.2f)),
                    scaleMult: Main.rand.NextFloat(0.65f, 1.25f),
                    lifetimeOverride: 16
                );
            }
        }
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (_instances.Count > 0)
            drawColor = Color.Lerp(drawColor, new Color(255, 108, 48), Math.Clamp(0.18f + _instances.Count * 0.012f, 0.18f, 0.44f));
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        int s = _instances.Count;
        if (Main.dedServ || s <= 0 || OwnerWhoAmI != Main.myPlayer)
            return;

        string label = TotalPercentShred >= 0.001f
            ? $"PF×{s} (-{TotalPercentShred * 100f:0.0}%)"
            : $"PF×{s}";
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 origin = font.MeasureString(label) * 0.5f;
        Vector2 badgePos = npc.Top - screenPos + new Vector2(0f, -24f);
        float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
        Color textCol = s >= 25 ? Color.Lerp(FlameOrange, FlameCore, pulse) : Color.Lerp(FlameBurgundy, FlameOrange, 0.55f + 0.45f * pulse);
        float scale = s >= 25 ? 0.86f : 0.76f;

        Color outline = new(14, 2, 4, 235);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(-1.5f, 0f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(1.5f, 0f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(0f, -1.5f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(0f, 1.5f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos, textCol, 0f, origin, scale, SpriteEffects.None, 0f);
    }
}

public sealed record ApplyPrimordialFlameOnHitLayer(
    int Stacks = 1,
    int DurationTicks = 6 * 60,
    float Potency = 1.0f,
    int FinisherBonusStacks = 1
) : IMeleeSwingLayer
{
    public void OnHit(in MeleeSwingContext ctx, NPC target, NPC.HitInfo hit, int damageDone)
    {
        int totalStacks = Stacks + (ctx.IsFinisher ? FinisherBonusStacks : 0);
        PrimordialFlameSystem.ApplyPrimordialFlame(
            target,
            ctx.Owner,
            stacks: totalStacks,
            durationTicks: DurationTicks,
            weaponPotency: Potency,
            sourceClass: ctx.Projectile.DamageType
        );
    }
}
