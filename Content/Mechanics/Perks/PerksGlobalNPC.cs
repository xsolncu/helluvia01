#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks;

public sealed class CovenantGlobalNPC : GlobalNPC
{
    public override bool InstancePerEntity => true;

    private float _regenAccumulator;
    private int _sanctuaryShieldHp;
    private int _sanctuaryShieldCooldown;

    public int SanctuaryShieldHp => _sanctuaryShieldHp;

    private static bool IsBossEntity(NPC npc)
    {
        if (IsDirectBoss(npc))
            return true;

        // Учитываем сегменты многосоставных боссов-червей (Destroyer, DoG и т.д.)
        if (npc.realLife >= 0 && npc.realLife < Main.maxNPCs)
        {
            NPC head = Main.npc[npc.realLife];
            if (head.active && IsDirectBoss(head))
                return true;
        }

        return false;
    }

    private static bool IsDirectBoss(NPC npc) =>
        npc.boss || (npc.type >= 0 && npc.type < NPCID.Sets.ShouldBeCountedAsBoss.Length && NPCID.Sets.ShouldBeCountedAsBoss[npc.type]);

    public override void ResetEffects(NPC npc)
    {
        if (_sanctuaryShieldCooldown > 0)
            _sanctuaryShieldCooldown--;
    }

    public override void AI(NPC npc)
    {
        bool inSanctuary = IsAnySanctuaryContaining(npc.Center);
        bool inInkPool = CovenantVisualSystem.IsInsideInkPool(npc.Center);

        if (!inSanctuary && !inInkPool)
            return;

        bool isBoss = IsBossEntity(npc);

        // 1. Регенерация ХП внутри круга затмения и/или чернильной зоны
        if (npc.life < npc.lifeMax)
        {
            float ratePerSec = 0f;

            if (inSanctuary)
            {
                ratePerSec += isBoss
                    ? EclipseMartyrPerk.BossRegenPercentPerSec
                    : EclipseMartyrPerk.NonBossRegenPercentPerSec;
            }

            // В чернильной луже 3% HP/сек получают все враги, КРОМЕ боссов
            if (inInkPool && !isBoss)
            {
                ratePerSec += InkBleedCovenantPerk.NonBossRegenPercentPerSec;
            }

            if (ratePerSec > 0f)
            {
                _regenAccumulator += (npc.lifeMax * ratePerSec) / 60f;
                if (_regenAccumulator >= 1f)
                {
                    int heal = (int)_regenAccumulator;
                    _regenAccumulator -= heal;
                    npc.life = Math.Min(npc.lifeMax, npc.life + heal);
                }
            }
        }

        // 2. Щит 25% от макс. ХП для всех врагов, кроме боссов (КД 12 сек)
        if (inSanctuary && !isBoss && _sanctuaryShieldHp <= 0 && _sanctuaryShieldCooldown <= 0)
        {
            _sanctuaryShieldHp = Math.Max(1, (int)(npc.lifeMax * EclipseMartyrPerk.SanctuaryShieldRatio));
            _sanctuaryShieldCooldown = EclipseMartyrPerk.SanctuaryShieldCooldownTicks;

            if (!Main.dedServ)
            {
                CombatText.NewText(npc.Hitbox, new Color(235, 75, 95), $"Shield +{_sanctuaryShieldHp}", dramatic: false);
                ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, npc.Center, 6, 2.5f, 6f);
            }
        }
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (_sanctuaryShieldHp <= 0)
            return;

        modifiers.ModifyHitInfo += (ref NPC.HitInfo info) =>
        {
            if (_sanctuaryShieldHp <= 0 || info.Damage <= 0)
                return;

            int absorbed = Math.Min(_sanctuaryShieldHp, info.Damage);
            _sanctuaryShieldHp -= absorbed;
            info.Damage = Math.Max(1, info.Damage - absorbed);

            if (!Main.dedServ)
            {
                CombatText.NewText(npc.Hitbox, new Color(255, 145, 160), $"[{absorbed}]");
                if (_sanctuaryShieldHp <= 0)
                    SoundEngine.PlaySound(SoundID.Item27 with { Pitch = 0.1f, Volume = 0.55f }, npc.Center);
            }
        };
    }

    public override void ModifyHitByItem(NPC npc, Player player, Item item, ref NPC.HitModifiers modifiers)
    {
        ApplyEclipseSanctuaryToEnemyHit(npc, player, ref modifiers);
    }

    public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers)
    {
        if (projectile.owner >= 0 && projectile.owner < Main.maxPlayers)
        {
            Player owner = Main.player[projectile.owner];
            if (owner.active)
                ApplyEclipseSanctuaryToEnemyHit(npc, owner, ref modifiers);
        }
    }

    private static void ApplyEclipseSanctuaryToEnemyHit(NPC npc, Player player, ref NPC.HitModifiers modifiers)
    {
        if (!EclipseMartyrPerk.IsInsideSanctuary(player, npc.Center))
            return;

        modifiers.SourceDamage += EclipseMartyrPerk.SanctuaryDamageBonus;
        modifiers.CritDamage += EclipseMartyrPerk.SanctuaryCritDamageBonus;
    }

    public override void ModifyHitPlayer(NPC npc, Player target, ref Player.HurtModifiers modifiers)
    {
        if (EclipseMartyrPerk.IsInsideSanctuary(target, npc.Center))
        {
            modifiers.SourceDamage += EclipseMartyrPerk.SanctuaryEnemyDamageBonus;
            modifiers.ArmorPenetration += EclipseMartyrPerk.SanctuaryEnemyArmorPen;
        }

        if (CovenantVisualSystem.IsInsideInkPool(npc.Center))
        {
            modifiers.SourceDamage += InkBleedCovenantPerk.EnemyDamageBonus;
        }
    }

    public override void OnKill(NPC npc)
    {
        if (Main.dedServ || npc.value <= 0f)
            return;

        Player? owner = FindNearestPlayerWithMidas(npc.Center, out int stacks);
        if (owner == null || stacks <= 0)
            return;

        float hpRatio = TheMidasPact.GetHpRatio(owner);
        float coinMult = TheMidasPact.ComputeCoinDropMultiplier(hpRatio, TheMidasPact.GetRankScale(stacks));

        // Базовые монеты Terraria уже выпадут в ModifyNPCLoot/OnKill; здесь добавляем/корректируем
        // бонусную или штрафную дельту через физический спавн монет с лёгким золотым откликом.
        float deltaFactor = coinMult - 1f;
        if (Math.Abs(deltaFactor) < 0.02f)
            return;

        long baseCopper = (long)Math.Max(0f, npc.value);
        long bonusCopper = (long)(baseCopper * deltaFactor);
        if (bonusCopper > 0L)
        {
            TheMidasPact.SpawnBonusCoinsAt(npc.getRect(), npc.GetSource_Loot(), bonusCopper);
        }
    }

    private static bool IsAnySanctuaryContaining(Vector2 worldPos)
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (p.active && !p.dead && EclipseMartyrPerk.IsInsideSanctuary(p, worldPos))
                return true;
        }
        return false;
    }

    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    {
        // Приоритетная логика The Midas Pact:
        // при HP <= 35% спавн полностью останавливается; при 100% HP разгоняется до 9x.
        if (player.active && !player.dead && player.TryGetModPlayer(out PerkPlayer midasPp))
        {
            int midasStacks = midasPp.GetStacks(nameof(TheMidasPact));
            if (midasStacks > 0)
            {
                float hpRatio = TheMidasPact.GetHpRatio(player);
                float midasMult = TheMidasPact.ComputeEnemySpawnMultiplier(hpRatio, TheMidasPact.GetRankScale(midasStacks));

                if (midasMult <= 0.001f || hpRatio <= TheMidasPact.SpawnStopHpRatio)
                {
                    spawnRate = int.MaxValue;
                    maxSpawns = 0;
                    return;
                }

                spawnRate = Math.Max(1, (int)(spawnRate / midasMult));
                maxSpawns = Math.Min(250, Math.Max(1, (int)(maxSpawns * Math.Min(midasMult, 5.0f))));
                return;
            }
        }

        if (!player.TryGetModPlayer(out PerkPlayer pp) || pp.ActiveDiabolicalProfile is not { } cfg)
            return;

        if (cfg.DisableSpawnBoostDuringBoss && AnyBossAlive())
            return;

        float mult = Math.Max(1f, cfg.SpawnRateMultiplier);
        spawnRate = Math.Max(1, (int)(spawnRate / mult));
        maxSpawns = Math.Min(cfg.MaxSpawnsCap, (int)(maxSpawns * mult));
    }

    private static Player? FindNearestPlayerWithMidas(Vector2 worldPos, out int stacks)
    {
        Player? best = null;
        int bestStacks = 0;
        float bestDistSq = 2400f * 2400f;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player p = Main.player[i];
            if (!p.active || p.dead || !p.TryGetModPlayer(out PerkPlayer pp))
                continue;

            int s = pp.GetStacks(nameof(TheMidasPact));
            if (s <= 0)
                continue;

            float dSq = Vector2.DistanceSquared(p.Center, worldPos);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = p;
                bestStacks = s;
            }
        }

        stacks = bestStacks;
        return best;
    }

    private static bool AnyBossAlive()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            if (Main.npc[i].active && IsBossEntity(Main.npc[i]))
                return true;
        }
        return false;
    }
    public void ShatterSanctuaryShield(NPC npc, float fraction)
    {
        if (_sanctuaryShieldHp <= 0 || fraction <= 0f)
            return;

        int lost = Math.Max(1, (int)MathF.Round(_sanctuaryShieldHp * Math.Clamp(fraction, 0f, 1f)));
        _sanctuaryShieldHp = Math.Max(0, _sanctuaryShieldHp - lost);

        if (!Main.dedServ)
        {
            CombatText.NewText(npc.Hitbox, new Color(255, 195, 110), $"SHATTER -{lost}", dramatic: true);
        }
    }
}