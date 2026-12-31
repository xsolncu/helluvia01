#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.NPCs;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.Events;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.CombatDummy;

public enum DummyCritForceMode : byte
{
    Normal = 0,
    NeverCrit = 1,
    AlwaysCrit = 2
}

public readonly record struct DummyBossPreset(
    string ShortLabel,
    string FullName,
    int Defense,
    int DamageReductionPercent);

/// <summary>
/// Глобальные настройки манекена Helluvia Dummy:
/// - TARGET: DEF, DR%, 10 пресетов боссов, спавн/удаление манекенов (+1/-1 DUMMY);
/// - SIM: +DMG% (0..90%), +ATK SPD% (0..90%), +PEN (0..200), +CR% (-100..100%), +CD% (-50..300%), NO/ALL CRIT;
/// - ATK: стрельба прожектайлами в игрока с настраиваемым уроном, частотой и скоростью (для тестов парирования/грейза/щитов).
/// </summary>
public static class HelluviaDummySettings
{
    public const int MaxDefense = 300;
    public const int MaxDrPercent = 90;
    public const int MaxBonusDamagePercent = 90;
    public const int MaxBonusAttackSpeedPercent = 90;
    public const int MaxBonusArmorPen = 200;
    public const int MinBonusCritChance = -100;
    public const int MaxBonusCritChance = 100;
    public const int MinBonusCritDamage = -50;
    public const int MaxBonusCritDamage = 300;
    public const int MaxActiveDummies = 5;

    public const int MinAttackDamage = 10;
    public const int MaxAttackDamage = 1500;
    public const int MinAttackIntervalTicks = 15; // 0.25s
    public const int MaxAttackIntervalTicks = 300; // 5.00s
    public const int MinAttackSpeed = 6;
    public const int MaxAttackSpeed = 28;

    public static readonly DummyBossPreset[] Presets =
    {
        new("0",     "Bare Target (0 DEF)",      0,   0),
        new("EoC",   "Eye of Cthulhu",          12,   0),
        new("WoF",   "Wall of Flesh",           15,   0),
        new("Plant", "Plantera",                36,  10),
        new("Golem", "Golem / Cultist",         42,  15),
        new("ML",    "Moon Lord",               70,  20),
        new("Prov",  "Providence",              50,  30),
        new("DoG",   "Devourer of Gods",        90,  35),
        new("Yhar",  "Yharon",                 100,  40),
        new("SCal",  "Supreme Calamitas / Exo",120,  45)
    };

    public static readonly int[] AttackDamagePresets = { 50, 100, 250, 500, 1000 };

    // TARGET
    public static int Defense { get; private set; }
    public static int DamageReductionPercent { get; private set; }
    public static int ActivePresetIndex { get; private set; }

    // SIM
    public static int BonusDamagePercent { get; private set; }
    public static int BonusAttackSpeedPercent { get; private set; }
    public static int BonusArmorPen { get; private set; }
    public static int BonusCritChancePercent { get; private set; }
    public static int BonusCritDamagePercent { get; private set; }
    public static DummyCritForceMode CritForceMode { get; set; } = DummyCritForceMode.Normal;

    // ATK (прожектайлы манекена по игроку)
    public static bool AttackEnabled { get; set; }
    public static int AttackDamage { get; private set; } = 100;
    public static int AttackIntervalTicks { get; private set; } = 90; // 1.50s
    public static int AttackProjectileSpeed { get; private set; } = 14;

    // UX / расчеты
    public static bool StripAttackSpeedInNoMod { get; set; } = true;
    public static bool AutoResetOnWeaponSwap { get; set; }
    public static bool PerTargetDpsMode { get; set; }

    public static float DamageReductionFraction => Math.Clamp(DamageReductionPercent / 100f, 0f, 0.90f);
    public static double EffectiveCritMultiplier => Math.Max(1.05, 2.0 + BonusCritDamagePercent / 100.0);

    /// <summary>Единственный SIM-стат, временно затрагивающий игрока (остальные — включая +DMG% — работают строго по манекену).</summary>
    public static bool HasActivePlayerSimBuffs =>
        BonusAttackSpeedPercent > 0;

    public static bool HasActiveSimModifiers =>
        BonusDamagePercent > 0
        || BonusAttackSpeedPercent > 0
        || BonusArmorPen != 0
        || BonusCritChancePercent != 0
        || BonusCritDamagePercent != 0
        || CritForceMode != DummyCritForceMode.Normal;

    public static string ActivePresetDisplayName =>
        ActivePresetIndex >= 0 && ActivePresetIndex < Presets.Length
            ? Presets[ActivePresetIndex].FullName
            : "Custom";

    public static string ActivePresetShortLabel =>
        ActivePresetIndex >= 0 && ActivePresetIndex < Presets.Length
            ? Presets[ActivePresetIndex].ShortLabel
            : $"{Defense}/{DamageReductionPercent}%";

    public static bool IsAnyBossAlive()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.life <= 0)
                continue;
            if (n.boss || (n.type >= 0 && n.type < NPCID.Sets.ShouldBeCountedAsBoss.Length && NPCID.Sets.ShouldBeCountedAsBoss[n.type]))
                return true;
        }
        return false;
    }

    public static bool IsWaveEventActive() =>
        Main.invasionType > 0 || Main.pumpkinMoon || Main.snowMoon || DD2Event.Ongoing;

    public static void ResetAttackSpeedSim() => BonusAttackSpeedPercent = 0;

    public static void LoadSavedTargetAndAttack(int def, int dr, int presetIdx, int atkDmg, int atkInt, int atkSpd)
    {
        Defense = Math.Clamp(def, 0, MaxDefense);
        DamageReductionPercent = Math.Clamp(dr, 0, MaxDrPercent);
        ActivePresetIndex = presetIdx >= -1 && presetIdx < Presets.Length ? presetIdx : -1;
        if (atkDmg >= MinAttackDamage)
            AttackDamage = Math.Clamp(atkDmg, MinAttackDamage, MaxAttackDamage);
        if (atkInt >= MinAttackIntervalTicks)
            AttackIntervalTicks = Math.Clamp(atkInt, MinAttackIntervalTicks, MaxAttackIntervalTicks);
        if (atkSpd >= MinAttackSpeed)
            AttackProjectileSpeed = Math.Clamp(atkSpd, MinAttackSpeed, MaxAttackSpeed);
        RefreshPresetMatch();
        SyncActiveDummies();
    }

    public static void ApplyPreset(int index)
    {
        if (index < 0 || index >= Presets.Length)
            return;

        DummyBossPreset preset = Presets[index];
        Defense = Math.Clamp(preset.Defense, 0, MaxDefense);
        DamageReductionPercent = Math.Clamp(preset.DamageReductionPercent, 0, MaxDrPercent);
        ActivePresetIndex = index;
        SyncActiveDummies();
    }

    public static void AdjustDefense(int delta)
    {
        Defense = Math.Clamp(Defense + delta, 0, MaxDefense);
        RefreshPresetMatch();
        SyncActiveDummies();
    }

    public static void AdjustDrPercent(int delta)
    {
        DamageReductionPercent = Math.Clamp(DamageReductionPercent + delta, 0, MaxDrPercent);
        RefreshPresetMatch();
        SyncActiveDummies();
    }

    public static void AdjustBonusDamagePercent(int delta) =>
        BonusDamagePercent = Math.Clamp(BonusDamagePercent + delta, 0, MaxBonusDamagePercent);

    public static void AdjustBonusAttackSpeedPercent(int delta) =>
        BonusAttackSpeedPercent = Math.Clamp(BonusAttackSpeedPercent + delta, 0, MaxBonusAttackSpeedPercent);

    public static void AdjustBonusArmorPen(int delta) =>
        BonusArmorPen = Math.Clamp(BonusArmorPen + delta, 0, MaxBonusArmorPen);

    public static void AdjustBonusCritChance(int delta)
    {
        BonusCritChancePercent = Math.Clamp(BonusCritChancePercent + delta, MinBonusCritChance, MaxBonusCritChance);
        if (BonusCritChancePercent != 0 && CritForceMode != DummyCritForceMode.Normal)
            CritForceMode = DummyCritForceMode.Normal;
    }

    public static void AdjustBonusCritDamage(int delta) =>
        BonusCritDamagePercent = Math.Clamp(BonusCritDamagePercent + delta, MinBonusCritDamage, MaxBonusCritDamage);

    public static void ToggleCritForceMode(DummyCritForceMode targetMode)
    {
        CritForceMode = CritForceMode == targetMode ? DummyCritForceMode.Normal : targetMode;
    }

    public static void ResetSimModifiers()
    {
        BonusDamagePercent = 0;
        BonusAttackSpeedPercent = 0;
        BonusArmorPen = 0;
        BonusCritChancePercent = 0;
        BonusCritDamagePercent = 0;
        CritForceMode = DummyCritForceMode.Normal;
    }

    public static void SetAttackDamage(int value) =>
        AttackDamage = Math.Clamp(value, MinAttackDamage, MaxAttackDamage);

    public static void AdjustAttackDamage(int delta) =>
        AttackDamage = Math.Clamp(AttackDamage + delta, MinAttackDamage, MaxAttackDamage);

    public static void AdjustAttackIntervalTicks(int delta) =>
        AttackIntervalTicks = Math.Clamp(AttackIntervalTicks + delta, MinAttackIntervalTicks, MaxAttackIntervalTicks);

    public static void AdjustAttackProjectileSpeed(int delta) =>
        AttackProjectileSpeed = Math.Clamp(AttackProjectileSpeed + delta, MinAttackSpeed, MaxAttackSpeed);

    public static string FormatSimSummaryShort()
    {
        if (!HasActiveSimModifiers)
            return string.Empty;

        var parts = new List<string>(6);
        if (BonusDamagePercent > 0)
            parts.Add($"+{BonusDamagePercent}% DMG");
        if (BonusAttackSpeedPercent > 0)
            parts.Add($"+{BonusAttackSpeedPercent}% SPD");
        if (BonusArmorPen > 0)
            parts.Add($"+{BonusArmorPen} PEN");
        if (CritForceMode == DummyCritForceMode.NeverCrit)
            parts.Add("NO CRIT");
        else if (CritForceMode == DummyCritForceMode.AlwaysCrit)
            parts.Add("100% CRIT");
        else if (BonusCritChancePercent != 0)
            parts.Add($"{BonusCritChancePercent:+0;-0}% CR");
        if (BonusCritDamagePercent != 0)
            parts.Add($"{BonusCritDamagePercent:+0;-0}% CD");
        return string.Join(" · ", parts);
    }

    private static void RefreshPresetMatch()
    {
        ActivePresetIndex = -1;
        for (int i = 0; i < Presets.Length; i++)
        {
            if (Presets[i].Defense == Defense && Presets[i].DamageReductionPercent == DamageReductionPercent)
            {
                ActivePresetIndex = i;
                return;
            }
        }
    }

    public static bool SpawnExtraDummyInRow(Player player)
    {
        if (player == null || !player.active || player.whoAmI != Main.myPlayer)
            return false;

        if (IsAnyBossAlive())
        {
            if (!Main.dedServ)
                CombatText.NewText(player.Hitbox, new Color(255, 92, 112), "Unavailable during boss fight", dramatic: false);
            return false;
        }

        int dummyType = ModContent.NPCType<HelluviaDummyNPC>();
        if (dummyType <= 0)
            return false;

        int activeCount = 0;
        NPC? rightmost = null;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.type != dummyType)
                continue;
            activeCount++;
            if (rightmost == null || n.Center.X > rightmost.Center.X)
                rightmost = n;
        }

        if (activeCount >= MaxActiveDummies)
            return false;

        Vector2 desired = rightmost != null
            ? new Vector2(rightmost.Center.X + 76f, rightmost.Center.Y)
            : new Vector2(player.Center.X + player.direction * 110f, player.Center.Y);

        Vector2 safeCenter = FindSafeDummySpot(desired, player.Center, 40, 58);
        int idx = NPC.NewNPC(
            player.GetSource_Misc("HelluviaDummyUiSpawn"),
            (int)safeCenter.X,
            (int)(safeCenter.Y + 29f),
            dummyType);

        if (idx >= 0 && idx < Main.maxNPCs)
        {
            NPC spawned = Main.npc[idx];
            spawned.defDefense = Defense;
            spawned.defense = Defense;
            spawned.netUpdate = true;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact with { Pitch = -0.22f, Volume = 0.65f }, spawned.Center);
                EffectDrawing.SpawnAccessoryProcBurst(
                    spawned.Center,
                    EffectDrawing.AccessoryPalette.HelluviaCrimson,
                    totalNeedles: 12,
                    minSpeed: 6f,
                    maxSpeed: 20f,
                    lengthScale: 0.90f);
            }
            return true;
        }

        return false;
    }

    public static bool RemoveLastDummy()
    {
        int dummyType = ModContent.NPCType<HelluviaDummyNPC>();
        if (dummyType <= 0)
            return false;

        NPC? target = null;
        for (int i = Main.maxNPCs - 1; i >= 0; i--)
        {
            NPC n = Main.npc[i];
            if (n.active && n.type == dummyType)
            {
                target = n;
                break;
            }
        }

        if (target?.ModNPC is HelluviaDummyNPC hd)
        {
            hd.DespawnWithVfx();
            return true;
        }
        return false;
    }

    private static Vector2 FindSafeDummySpot(Vector2 desired, Vector2 fallback, int w, int h)
    {
        float minX = 48f;
        float maxX = Main.maxTilesX * 16f - 48f;
        float minY = 48f;
        float maxY = Main.maxTilesY * 16f - 48f;
        Vector2 clamped = new(Math.Clamp(desired.X, minX, maxX), Math.Clamp(desired.Y, minY, maxY));

        if (!Collision.SolidCollision(clamped - new Vector2(w * 0.5f, h * 0.5f), w, h))
            return clamped;

        Vector2 leftTry = new(Math.Clamp(desired.X - 152f, minX, maxX), clamped.Y);
        if (!Collision.SolidCollision(leftTry - new Vector2(w * 0.5f, h * 0.5f), w, h))
            return leftTry;

        for (float r = 16f; r <= 176f; r += 16f)
        {
            for (int k = 0; k < 12; k++)
            {
                float ang = (k / 12f) * MathHelper.TwoPi - MathHelper.PiOver2;
                Vector2 cand = new(
                    Math.Clamp(clamped.X + MathF.Cos(ang) * r, minX, maxX),
                    Math.Clamp(clamped.Y + MathF.Sin(ang) * r, minY, maxY));
                if (!Collision.SolidCollision(cand - new Vector2(w * 0.5f, h * 0.5f), w, h))
                    return cand;
            }
        }

        return fallback;
    }

    public static void SyncActiveDummies()
    {
        int dummyType = ModContent.NPCType<HelluviaDummyNPC>();
        if (dummyType <= 0)
            return;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n.active && n.type == dummyType)
            {
                n.defDefense = Defense;
                n.defense = Defense;
            }
        }
    }
}
