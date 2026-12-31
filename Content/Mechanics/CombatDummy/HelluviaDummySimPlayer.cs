#nullable enable
using System;
using helluvia01.Content.NPCs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.CombatDummy;

/// <summary>
/// Многоуровневая анти-абуз система Helluvia Dummy:
/// 1. +DMG%, +PEN, +CR%, +CD% вообще НЕ вешаются на игрока — работают строго по HelluviaDummyNPC;
/// 2. +ATK SPD% (0..90%) активен ТОЛЬКО при чистой арене: нет боссов, нет ивентов/нашествий, рядом активный манекен (<=650px)
///    и в радиусе 1200px нет ни одного реального враждебного NPC;
/// 3. Target-Switch Guard: при попытке нанести урон реальному NPC после удара по манекену (или снарядом, выпущенным под SIM)
///    удар полностью обнуляется (0 урона, 0 проков), все манекены мгновенно выключаются (Dormant), а +ATK SPD% сбрасывается.
/// </summary>
public sealed class HelluviaDummySimPlayer : ModPlayer
{
    public const float SimAuraRangePx = 650f;
    public const float HostileSafeRadiusPx = 1200f;
    public const int RecentDummyCombatWindowTicks = 150; // 2.5 сек окно защиты смены цели
    public const int RecentSimTaintTicks = 45;

    public bool SimAttackSpeedActive { get; private set; }
    public bool SimBlockedByBoss { get; private set; }
    public bool SimBlockedByEvent { get; private set; }
    public bool SimBlockedByHostileNearby { get; private set; }
    public bool HasNearbyActiveDummy { get; private set; }

    public int RecentDummyHitTicks { get; private set; }
    public int RecentSimSpeedTicks { get; private set; }
    private int _antiAbuseNoticeCooldown;

    public bool IsSimTainted => SimAttackSpeedActive || RecentSimSpeedTicks > 0;

    public void NotifyHitDummy()
    {
        RecentDummyHitTicks = RecentDummyCombatWindowTicks;
    }

    public override void ResetEffects()
    {
        SimAttackSpeedActive = false;
        SimBlockedByBoss = false;
        SimBlockedByEvent = false;
        SimBlockedByHostileNearby = false;
        HasNearbyActiveDummy = false;
    }

    public override void UpdateDead()
    {
        ResetEffects();
        RecentDummyHitTicks = 0;
        RecentSimSpeedTicks = 0;
    }

    public override void PostUpdateEquips()
    {
        if (RecentDummyHitTicks > 0)
            RecentDummyHitTicks--;
        if (RecentSimSpeedTicks > 0)
            RecentSimSpeedTicks--;
        if (_antiAbuseNoticeCooldown > 0)
            _antiAbuseNoticeCooldown--;

        if (Player.whoAmI != Main.myPlayer || Player.dead)
            return;

        int dummyType = ModContent.NPCType<HelluviaDummyNPC>();
        if (dummyType <= 0)
            return;

        float auraSq = SimAuraRangePx * SimAuraRangePx;
        NPC? nearestAwakeDummy = null;
        float bestDummySq = auraSq;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.type != dummyType)
                continue;
            if (n.ModNPC is HelluviaDummyNPC { IsDormant: true })
                continue;

            float dSq = Vector2.DistanceSquared(Player.Center, n.Center);
            if (dSq <= bestDummySq)
            {
                bestDummySq = dSq;
                nearestAwakeDummy = n;
            }
        }

        HasNearbyActiveDummy = nearestAwakeDummy != null;

        if (!HelluviaDummySettings.HasActivePlayerSimBuffs)
            return;

        if (HelluviaDummySettings.IsAnyBossAlive())
        {
            SimBlockedByBoss = true;
            return;
        }

        if (HelluviaDummySettings.IsWaveEventActive())
        {
            SimBlockedByEvent = true;
            return;
        }

        if (nearestAwakeDummy == null)
            return;

        if (HasRealHostileWithin(Player.Center, nearestAwakeDummy.Center, HostileSafeRadiusPx, dummyType))
        {
            SimBlockedByHostileNearby = true;
            return;
        }

        // Единственный бафф на игрока — Attack Speed (строго при чистой арене без врагов/ивентов/боссов)
        SimAttackSpeedActive = true;
        RecentSimSpeedTicks = RecentSimTaintTicks;
        Player.GetAttackSpeed(DamageClass.Generic) += HelluviaDummySettings.BonusAttackSpeedPercent / 100f;
    }

    public bool ShouldBlockRealNpcHit(Projectile? projectile)
    {
        if (projectile != null
            && projectile.TryGetGlobalProjectile(out CombatTelemetryGlobalProjectile gp)
            && gp.SpawnedUnderDummySim)
        {
            return true;
        }

        if (IsSimTainted)
            return true;

        // Если игрок бил манекен в последние 2.5 сек — блокируем переходный удар по реальному врагу и выключаем манекен
        if (RecentDummyHitTicks > 0)
            return true;

        return false;
    }

    public void TriggerAntiAbuseShutdown()
    {
        RecentDummyHitTicks = 0;
        RecentSimSpeedTicks = 0;
        SimAttackSpeedActive = false;
        HelluviaDummySettings.ResetAttackSpeedSim();
        HelluviaDummyNPC.SetAllDummiesDormant(true, withFeedback: false);

        if (!Main.dedServ && _antiAbuseNoticeCooldown <= 0)
        {
            _antiAbuseNoticeCooldown = 45;
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.55f, Volume = 0.65f }, Player.Center);
            CombatText.NewText(Player.Hitbox, new Color(255, 112, 128), "Dummy Shut Down (Target Changed)", dramatic: false);
        }
    }

    private static bool HasRealHostileWithin(Vector2 playerCenter, Vector2 dummyCenter, float radiusPx, int dummyType)
    {
        float rSq = radiusPx * radiusPx;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.townNPC || n.dontTakeDamage || n.life <= 0)
                continue;
            if (n.CountsAsACritter || n.type == dummyType || n.type == NPCID.TargetDummy)
                continue;
            if (n.damage <= 0 && !n.boss)
                continue;

            if (Vector2.DistanceSquared(playerCenter, n.Center) <= rSq
                || Vector2.DistanceSquared(dummyCenter, n.Center) <= rSq)
            {
                return true;
            }
        }
        return false;
    }
}

/// <summary>
/// Глобальный перехватчик ударов по РЕАЛЬНЫМ NPC (не HelluviaDummyNPC):
/// - Если удар идёт от снаряда, выпущенного под SIM +ATK SPD%, или сразу после смены цели с манекена ->
///   урон полностью блокируется (0 урона, 0 проков/дебаффов), а манекен мгновенно выключается в Dormant.
/// </summary>
public sealed class HelluviaDummyAntiAbuseGlobalNPC : GlobalNPC
{
    public override bool? CanBeHitByItem(NPC npc, Player player, Item item)
    {
        if (npc.type == ModContent.NPCType<HelluviaDummyNPC>())
            return null;

        if (player != null && player.active && player.TryGetModPlayer(out HelluviaDummySimPlayer sim))
        {
            if (sim.ShouldBlockRealNpcHit(null))
            {
                sim.TriggerAntiAbuseShutdown();
                return false;
            }
        }

        return null;
    }

    public override bool? CanBeHitByProjectile(NPC npc, Projectile projectile)
    {
        if (npc.type == ModContent.NPCType<HelluviaDummyNPC>())
            return null;

        if (projectile == null || !projectile.friendly || projectile.hostile)
            return null;

        bool taintedProj = projectile.TryGetGlobalProjectile(out CombatTelemetryGlobalProjectile gp) && gp.SpawnedUnderDummySim;
        Player? owner = projectile.owner >= 0 && projectile.owner < Main.maxPlayers ? Main.player[projectile.owner] : null;

        if (owner != null && owner.active && owner.TryGetModPlayer(out HelluviaDummySimPlayer sim))
        {
            if (taintedProj || sim.ShouldBlockRealNpcHit(projectile))
            {
                sim.TriggerAntiAbuseShutdown();
                return false;
            }
        }
        else if (taintedProj)
        {
            return false;
        }

        return null;
    }
}
