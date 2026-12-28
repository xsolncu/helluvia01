#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Buffs;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Per-player модификаторы TOXYN (для аксессуаров, сетов и перков мода).
/// </summary>
public sealed class ToxynPlayer : ModPlayer
{
    public float DamageMultiplier = 1f;
    public int BonusMaxStacks;
    public float DurationMultiplier = 1f;
    public int BonusDefenseShred;
    public float BonusCritChance;
    public bool CanCrit;
    public bool HasToxyn;

    public override void ResetEffects()
    {
        DamageMultiplier = 1f;
        BonusMaxStacks = 0;
        DurationMultiplier = 1f;
        BonusDefenseShred = 0;
        BonusCritChance = 0f;
        CanCrit = false;
        HasToxyn = false;
    }

    public override void UpdateDead() => ResetEffects();
}

/// <summary>
/// Единая система сквозного био-токсичного дебаффа TOXYN (v2 Rework):
/// - Бесконечные стаки (нет жёсткого потолка!);
/// - КАЖДЫЙ стак живёт свой собственный индивидуальный таймер и НЕ продлевает предыдущие стаки;
/// - Автоскейлинг по всем стадиям мира (Vanilla + Calamity/Infernum Endgame) и срез защиты цели!
/// </summary>
public static class ToxynSystem
{
    public const int BaseMaxStacks = int.MaxValue;

    private static bool TryCalamityDowned(string bossKey)
    {
        try
        {
            if (ModLoader.TryGetMod("CalamityMod", out Mod cal)
                && cal.Call("GetBossDowned", bossKey) is bool downed)
                return downed;
        }
        catch
        {
            // Игнорируем, если версия Calamity не поддерживает данный строковый ключ
        }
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

    public static int EvaluateDefenseShred(int stacks, int bonusShred = 0)
    {
        if (stacks <= 0)
            return 0;

        float prog = EvaluateWorldProgressionMultiplier();
        int baseShred = prog switch
        {
            >= 8.0f => 18,
            >= 4.0f => 14,
            >= 2.0f => 10,
            >= 1.1f => 7,
            _ => 4
        };
        // Плавное логарифмически-ограниченное пробитие брони на больших бесконечных стаках
        int stackBonus = Math.Min(28, (int)MathF.Floor(MathF.Sqrt(stacks) * 2.2f));
        return baseShred + stackBonus + bonusShred;
    }

    public static void ApplyToxyn(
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

        if (!root.TryGetGlobalNPC(out ToxynGlobalNPC tox))
            return;

        var tp = owner.GetModPlayer<ToxynPlayer>();
        int finalDur = Math.Max(60, (int)MathF.Round(durationTicks * tp.DurationMultiplier));

        DamageClass cls = sourceClass ?? DamageClass.Melee;
        float classMult = Math.Clamp(owner.GetTotalDamage(cls).ApplyTo(100f) / 100f, 0.75f, 8.0f);
        float effectivePower = Math.Clamp(weaponPotency, 0.4f, 4.0f) * classMult * tp.DamageMultiplier;

        // Добавляем новые индивидуальные стаки, НЕ трогая и НЕ продлевая таймеры старых стаков!
        tox.AddIndependentStacks(
            ownerWhoAmI: owner.whoAmI,
            addStacks: Math.Max(1, stacks),
            durationTicks: finalDur,
            effectivePower: effectivePower,
            bonusShred: tp.BonusDefenseShred
        );

        // Обновляем длительность визуального баффа ровно по самому длинному из активных индивидуальных стаков
        root.AddBuff(ModContent.BuffType<ToxynDebuff>(), Math.Max(2, tox.RemainingTicks));
    }
}

public sealed class ToxynGlobalNPC : GlobalNPC
{
    private struct StackInstance
    {
        public int RemainingTicks;
        public float Power;
        public int OwnerWhoAmI;
        public int BonusShred;
    }

    private static readonly Color AcidDark = new(14, 24, 8);
    private static readonly Color AcidLime = new(148, 248, 42);
    private static readonly Color VenomBright = new(235, 255, 194);

    public override bool InstancePerEntity => true;

    private readonly List<StackInstance> _instances = new();
    private int _dotTickCounter;

    public int Stacks => _instances.Count;
    public bool HasToxyn
    {
        get => _instances.Count > 0;
        set { }
    }
    public int RemainingTicks { get; private set; }
    public int OwnerWhoAmI { get; private set; } = -1;
    public int BonusDefenseShred { get; private set; }

    public int ConsumeAllStacks()
    {
        int count = _instances.Count;
        _instances.Clear();
        RemainingTicks = 0;
        BonusDefenseShred = 0;
        return count;
    }

    /// <summary>
    /// Добавляет указанное число независимых стаков TOXYN (бесконечное накопление, без продления старых стаков).
    /// </summary>
    public void AddIndependentStacks(int ownerWhoAmI, int addStacks, int durationTicks, float effectivePower, int bonusShred)
    {
        OwnerWhoAmI = ownerWhoAmI;
        int dur = Math.Max(1, durationTicks);
        for (int i = 0; i < addStacks; i++)
        {
            _instances.Add(new StackInstance
            {
                RemainingTicks = dur,
                Power = effectivePower,
                OwnerWhoAmI = ownerWhoAmI,
                BonusShred = bonusShred
            });
        }

        if (dur > RemainingTicks)
            RemainingTicks = dur;
        if (bonusShred > BonusDefenseShred)
            BonusDefenseShred = bonusShred;
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (_instances.Count <= 0)
            return;

        int shred = ToxynSystem.EvaluateDefenseShred(_instances.Count, BonusDefenseShred);
        modifiers.Defense.Flat -= shred;
    }

    public override void PostAI(NPC npc)
    {
        int count = _instances.Count;
        if (count <= 0)
        {
            RemainingTicks = 0;
            BonusDefenseShred = 0;
            return;
        }

        // Индивидуально тикаем каждый стак (O(1) swap-remove истёкших, без аллокаций и без продления!)
        int maxRem = 0;
        int maxShred = 0;
        float totalPower = 0f;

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
            if (entry.RemainingTicks > maxRem)
                maxRem = entry.RemainingTicks;
            if (entry.BonusShred > maxShred)
                maxShred = entry.BonusShred;
            totalPower += entry.Power;
        }

        RemainingTicks = maxRem;
        BonusDefenseShred = maxShred;

        int aliveStacks = _instances.Count;
        if (aliveStacks <= 0)
        {
            int buffIdx = npc.FindBuffIndex(ModContent.BuffType<ToxynDebuff>());
            if (buffIdx >= 0)
                npc.DelBuff(buffIdx);
            return;
        }

        // Тик токсичного урона каждые 15 тиков (4 раза в секунду) — суммирует вклад всех живых индивидуальных стаков!
        _dotTickCounter++;
        if (_dotTickCounter >= 15)
        {
            _dotTickCounter = 0;
            float prog = ToxynSystem.EvaluateWorldProgressionMultiplier();
            float avgPower = totalPower / aliveStacks;

            // Линейно-бесконечный рост с мягким сглаживанием, чтобы 10, 30, 60+ стаков ощутимо разгоняли DoT!
            float stackFactor = MathF.Pow(aliveStacks, 0.90f);
            float dps = (11.5f * stackFactor + 14f) * prog * avgPower;
            int tickDmg = Math.Max(3, (int)MathF.Round(dps * 0.25f));

            if (OwnerWhoAmI >= 0 && OwnerWhoAmI < Main.maxPlayers)
            {
                Player owner = Main.player[OwnerWhoAmI];
                if (owner.active && OwnerWhoAmI == Main.myPlayer)
                {
                    var tp = owner.GetModPlayer<ToxynPlayer>();
                    bool isCrit = tp.CanCrit && Main.rand.NextFloat() < (0.12f + tp.BonusCritChance);
                    NPC.HitInfo hit = new()
                    {
                        Damage = tickDmg,
                        Knockback = 0f,
                        HitDirection = 0,
                        Crit = isCrit,
                        DamageType = DamageClass.Melee
                    };
                    npc.StrikeNPC(hit, fromNet: false, noPlayerInteraction: false);
                    if (Main.netMode != NetmodeID.SinglePlayer)
                        NetMessage.SendStrikeNPC(npc, hit);
                }
            }
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(npc.Center, new Vector3(0.45f, 1.05f, 0.22f) * Math.Clamp(0.38f + aliveStacks * 0.025f, 0.38f, 1.25f));
            int rate = aliveStacks >= 20 ? 3 : 6;
            if (Main.GameUpdateCount % rate == 0)
            {
                Vector2 pos = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.SulphurAcidOrbParticle : EffectDrawing.SulphurSawSparkParticle,
                    pos,
                    new Vector2(Main.rand.NextFloat(-1.1f, 1.1f), Main.rand.NextFloat(-3.2f, -0.9f)),
                    scaleMult: Main.rand.NextFloat(0.55f, 1.10f),
                    lifetimeOverride: 15
                );
            }
        }
    }

    public override void DrawEffects(NPC npc, ref Color drawColor)
    {
        if (_instances.Count > 0)
            drawColor = Color.Lerp(drawColor, new Color(156, 255, 86), Math.Clamp(0.16f + _instances.Count * 0.012f, 0.16f, 0.42f));
    }

    public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        int s = _instances.Count;
        if (Main.dedServ || s <= 0 || OwnerWhoAmI != Main.myPlayer)
            return;

        string label = $"TOXYN×{s}";
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 textSize = font.MeasureString(label);
        Vector2 origin = textSize * 0.5f;
        Vector2 badgePos = npc.Top - screenPos + new Vector2(0f, -42f);
        float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 10f);
        Color textCol = s >= 25 ? Color.Lerp(AcidLime, VenomBright, pulse) : AcidLime;
        float scale = s >= 25 ? 0.86f : 0.76f;

        Color outline = new(8, 18, 4, 235);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(-1.5f, 0f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(1.5f, 0f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(0f, -1.5f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos + new Vector2(0f, 1.5f), outline, 0f, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.DrawString(font, label, badgePos, textCol, 0f, origin, scale, SpriteEffects.None, 0f);
    }
}

/// <summary>
/// Переиспользуемый слой IMeleeSwingLayer для наложения TOXYN через MeleeWeaponProfile!
/// </summary>
public sealed record ApplyToxynOnHitLayer(
    int Stacks = 1,
    int DurationTicks = 6 * 60,
    float Potency = 1.0f,
    int FinisherBonusStacks = 1
) : IMeleeSwingLayer
{
    public void OnHit(in MeleeSwingContext ctx, NPC target, NPC.HitInfo hit, int damageDone)
    {
        int totalStacks = Stacks + (ctx.IsFinisher ? FinisherBonusStacks : 0);
        ToxynSystem.ApplyToxyn(
            target,
            ctx.Owner,
            stacks: totalStacks,
            durationTicks: DurationTicks,
            weaponPotency: Potency,
            sourceClass: ctx.Projectile.DamageType
        );
    }
}
