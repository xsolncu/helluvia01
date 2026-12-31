#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Buffs;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.NPCs;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.CombatDummy;

public enum DamageSourceKind : byte
{
    WeaponItem = 0,
    Toxyn = 1,
    PrimordialFlame = 2,
    BrimstoneResonance = 3,
    VanillaDebuff = 4,
    ProjectileFallback = 5,
    SummonItem = 6,
    SummonProjectile = 7
}

public readonly record struct DamageSourceKey(
    DamageSourceKind Kind,
    int AssetId,
    string DisplayName,
    Color AccentColor)
{
    public bool IsDebuff => Kind is DamageSourceKind.Toxyn
        or DamageSourceKind.PrimordialFlame
        or DamageSourceKind.BrimstoneResonance
        or DamageSourceKind.VanillaDebuff;

    public bool IsSummon => Kind is DamageSourceKind.SummonItem
        or DamageSourceKind.SummonProjectile;
}

public sealed class TelemetrySourceMetrics
{
    public DamageSourceKey Key;
    public double TotalDamage;
    public double TotalUnscaledDamage;
    public double TotalCritBonusDamage;
    public long TotalHits;
    public long CritHits;
    public int MaxHit;
    public double PeakDps;

    public double CurrentDps;
    public double NoModDps;
    public double CritBonusDps;
    public double AvgDps;
    public double AvgNoModDps;
    public double AvgCritBonusDps;

    public float CritRatePercent => TotalHits > 0 ? (float)(CritHits * 100.0 / TotalHits) : 0f;
    public float CritShareOfSourcePercent => TotalDamage > 0.001 ? (float)(TotalCritBonusDamage * 100.0 / TotalDamage) : 0f;
    public float ScaleRatio => TotalUnscaledDamage > 0.001 ? (float)(TotalDamage / TotalUnscaledDamage) : 1f;
}

public sealed class DummyDebuffMonitorSnapshot
{
    public int ActiveDummies;
    public int ToxynStacks;
    public int ToxynDefenseShred;
    public int PrimordialStacks;
    public float PrimordialPercentShred;
    public int BrimstoneResonanceStacks;
    public int EffectiveDefense;
    public float EffectiveDrPercent;
    public int ActiveVanillaDebuffs;
}

public enum BenchmarkRecordState : byte
{
    Idle = 0,
    Armed = 1,
    Recording = 2
}

public readonly record struct BenchmarkSourceBreakdown(
    DamageSourceKey Key,
    double AvgDps,
    double NoModDps,
    double SharePercent,
    double CritBonusDps);

public sealed class BenchmarkRecord
{
    public int Id;
    public string Label = string.Empty;
    public DamageSourceKey PrimarySource;
    public float DurationSeconds;
    public int TargetDefense;
    public int TargetDrPercent;
    public string TargetPresetShort = "0";
    public string SimSummary = string.Empty;
    public int DummyCount = 1;
    public bool PerTargetNormalized;
    public double TotalDamage;
    public double AvgDps;
    public double NoModDps;
    public double PeakDps;
    public double CritBonusDps;
    public float CritRatePercent;
    public float CritSharePercent;
    public float DebuffSharePercent;
    public int MaxHit;
    public long TotalHits;
    public BenchmarkSourceBreakdown[] TopSources = Array.Empty<BenchmarkSourceBreakdown>();

    public string FormatClipboardLine()
    {
        string simPart = string.IsNullOrEmpty(SimSummary) ? "" : $" | SIM: {SimSummary}";
        string tgtPart = DummyCount > 1
            ? (PerTargetNormalized ? $" ({DummyCount}x, per-target)" : $" ({DummyCount}x AoE)")
            : "";
        return
            $"[HelluviaDummy] {Label} | {TargetPresetShort} ({TargetDefense} DEF / {TargetDrPercent}% DR){tgtPart}{simPart} | " +
            $"{DurationSeconds:0}s: {Math.Round(AvgDps):N0} DPS | N/M {Math.Round(NoModDps):N0} | Peak {Math.Round(PeakDps):N0} | " +
            $"Crit +{Math.Round(CritBonusDps):N0} ({CritSharePercent:0.0}% dmg, {CritRatePercent:0.0}% CR) | " +
            $"Debuffs {DebuffSharePercent:0.0}% | MaxHit {MaxHit:N0}";
    }
}

/// <summary>
/// Единая шина боевой телеметрии и рекордер бенчмарков для Helluvia Dummy:
/// - Разделяет оружие, саммонов/миньонов, TOXYN, Primordial Flame, Brimstone Resonance и ванильные DoT;
/// - Точно учитывает SIM-модификаторы (+PEN, +CR%, +CD%, NO/ALL CRIT) в CRIT IMPACT и N/M DPS;
/// - Поддерживает AUTO-RST при смене оружия, ALL / 1-TGT делитель для AoE и экспорт REC в буфер обмена.
/// </summary>
public static class CombatTelemetryBus
{
    public const int RollingWindowTicks = 180;
    public const int CombatIdleTimeoutTicks = 240;
    public const int SparklineCount = 60;
    private const int SparklineStepTicks = 15;
    private const int EventRingCapacity = 4096;
    public const int MaxSavedBenchmarks = 12;

    private struct HitEvent
    {
        public ulong Tick;
        public DamageSourceKey Key;
        public double RealDamage;
        public double UnscaledDamage;
        public double CritBonusDamage;
        public bool IsCrit;
    }

    internal struct ScopedOverride
    {
        public bool Active;
        public DamageSourceKey Key;
        public double UnscaledDamage;
        public bool IsCrit;
    }

    private static ScopedOverride _scope;

    public static bool HasActiveScope => _scope.Active;

    public readonly struct ScopeGuard : IDisposable
    {
        private readonly ScopedOverride _prev;
        internal ScopeGuard(ScopedOverride prev) => _prev = prev;
        public void Dispose() => _scope = _prev;
    }

    private static readonly HitEvent[] _ring = new HitEvent[EventRingCapacity];
    private static int _ringHead;
    private static int _ringCount;

    private static readonly Dictionary<DamageSourceKey, TelemetrySourceMetrics> _sources = new();
    private static readonly List<TelemetrySourceMetrics> _sortedBuffer = new(24);
    private static Dictionary<int, int>? _summonProjToItemCache;

    public static readonly float[] SparkTotalDps = new float[SparklineCount];
    public static readonly float[] SparkDebuffDps = new float[SparklineCount];
    public static readonly float[] SparkCritDps = new float[SparklineCount];
    public static int SparkCursor { get; private set; }
    private static int _sparkAccumTicks;

    private static int _lastWeaponItemTypeForAutoReset;

    public static ulong FirstHitTick { get; private set; }
    public static ulong LastHitTick { get; private set; }
    public static bool HasCombatData => FirstHitTick > 0 && TotalHits > 0;
    public static bool IsCombatActive => HasCombatData && (Main.GameUpdateCount - LastHitTick) <= CombatIdleTimeoutTicks;

    public static double ElapsedSeconds
    {
        get
        {
            if (!HasCombatData)
                return 0.0;
            ulong endTick = IsCombatActive ? Main.GameUpdateCount : LastHitTick;
            ulong span = endTick > FirstHitTick ? (endTick - FirstHitTick) : 1UL;
            return Math.Max(0.25, span / 60.0);
        }
    }

    /// <summary>Делитель для режима 1-TGT (Per Target) при нескольких манекенах.</summary>
    public static double DisplayTargetDivisor =>
        HelluviaDummySettings.PerTargetDpsMode ? Math.Max(1, DebuffSnapshot.ActiveDummies) : 1.0;

    public static double TotalCurrentDps { get; private set; }
    public static double TotalNoModDps { get; private set; }
    public static double TotalCritBonusDps { get; private set; }
    public static double TotalDebuffCurrentDps { get; private set; }

    public static double TotalAvgDps { get; private set; }
    public static double TotalAvgNoModDps { get; private set; }
    public static double TotalAvgCritBonusDps { get; private set; }

    public static double TotalDamage { get; private set; }
    public static double TotalUnscaledDamage { get; private set; }
    public static double TotalCritBonusDamage { get; private set; }
    public static double TotalPeakDps { get; private set; }
    public static int TotalMaxHit { get; private set; }
    public static long TotalHits { get; private set; }
    public static long TotalCritHits { get; private set; }

    public static float TotalCritRatePercent => TotalHits > 0 ? (float)(TotalCritHits * 100.0 / TotalHits) : 0f;
    public static float TotalCritSharePercent => TotalDamage > 0.001 ? (float)(TotalCritBonusDamage * 100.0 / TotalDamage) : 0f;
    public static float TotalScaleRatio => TotalUnscaledDamage > 0.001 ? (float)(TotalDamage / TotalUnscaledDamage) : 1f;

    public static readonly DummyDebuffMonitorSnapshot DebuffSnapshot = new();

    // =========================================================================
    // РЕКОРДЕР ЗАМЕРОВ
    // =========================================================================
    private static readonly List<BenchmarkRecord> _savedBenchmarks = new(MaxSavedBenchmarks);
    private static readonly Dictionary<DamageSourceKey, TelemetrySourceMetrics> _recSources = new();
    private static int _nextBenchmarkId = 1;

    public static IReadOnlyList<BenchmarkRecord> SavedBenchmarks => _savedBenchmarks;
    public static int BaselineBenchmarkId { get; set; } = -1;
    public static int RecordDurationSeconds { get; set; } = 10;
    public static BenchmarkRecordState RecordState { get; private set; } = BenchmarkRecordState.Idle;
    private static ulong _recStartTick;
    private static int _recDurationTicks = 600;
    private static double _recTotalDamage;
    private static double _recTotalUnscaled;
    private static double _recTotalCritBonus;
    private static double _recDebuffDamage;
    private static double _recPeakDps;
    private static int _recMaxHit;
    private static long _recHits;
    private static long _recCrits;

    public static float RecordRemainingSeconds
    {
        get
        {
            if (RecordState == BenchmarkRecordState.Armed)
                return RecordDurationSeconds;
            if (RecordState != BenchmarkRecordState.Recording)
                return 0f;
            ulong elapsed = Main.GameUpdateCount >= _recStartTick ? (Main.GameUpdateCount - _recStartTick) : 0UL;
            int rem = Math.Max(0, _recDurationTicks - (int)elapsed);
            return rem / 60f;
        }
    }

    public static float RecordProgress01
    {
        get
        {
            if (RecordState != BenchmarkRecordState.Recording || _recDurationTicks <= 0)
                return 0f;
            ulong elapsed = Main.GameUpdateCount >= _recStartTick ? (Main.GameUpdateCount - _recStartTick) : 0UL;
            return Math.Clamp(elapsed / (float)_recDurationTicks, 0f, 1f);
        }
    }

    public static void ArmBenchmarkRecord(int durationSeconds)
    {
        RecordDurationSeconds = Math.Clamp(durationSeconds, 5, 60);
        _recDurationTicks = RecordDurationSeconds * 60;
        ClearActiveRecordingBuffers();
        RecordState = BenchmarkRecordState.Armed;

        HelluviaDummyNPC.ClearAllDebuffsOnAllDummies();
        ResetLiveOnly();
    }

    public static void CancelBenchmarkRecord()
    {
        ClearActiveRecordingBuffers();
        RecordState = BenchmarkRecordState.Idle;
    }

    public static void DeleteBenchmarkRecord(int id)
    {
        for (int i = 0; i < _savedBenchmarks.Count; i++)
        {
            if (_savedBenchmarks[i].Id == id)
            {
                _savedBenchmarks.RemoveAt(i);
                break;
            }
        }
        if (BaselineBenchmarkId == id)
            BaselineBenchmarkId = _savedBenchmarks.Count > 0 ? _savedBenchmarks[0].Id : -1;
    }

    public static void ClearAllSavedBenchmarks()
    {
        _savedBenchmarks.Clear();
        BaselineBenchmarkId = -1;
    }

    private static void ClearActiveRecordingBuffers()
    {
        _recSources.Clear();
        _recStartTick = 0;
        _recTotalDamage = 0;
        _recTotalUnscaled = 0;
        _recTotalCritBonus = 0;
        _recDebuffDamage = 0;
        _recPeakDps = 0;
        _recMaxHit = 0;
        _recHits = 0;
        _recCrits = 0;
    }

    private static void FeedBenchmarkRecorder(ulong now, DamageSourceKey key, double realDamage, double unscaledDamage, double critBonus, bool isCrit)
    {
        if (RecordState == BenchmarkRecordState.Idle)
            return;

        if (RecordState == BenchmarkRecordState.Armed)
        {
            RecordState = BenchmarkRecordState.Recording;
            _recStartTick = now;
        }

        if (RecordState != BenchmarkRecordState.Recording)
            return;

        _recTotalDamage += realDamage;
        _recTotalUnscaled += unscaledDamage;
        _recTotalCritBonus += critBonus;
        if (key.IsDebuff)
            _recDebuffDamage += realDamage;
        _recHits++;
        if (isCrit)
            _recCrits++;
        int dmgInt = (int)Math.Round(realDamage);
        if (dmgInt > _recMaxHit)
            _recMaxHit = dmgInt;

        if (!_recSources.TryGetValue(key, out TelemetrySourceMetrics? rm))
        {
            rm = new TelemetrySourceMetrics { Key = key };
            _recSources[key] = rm;
        }

        rm.TotalDamage += realDamage;
        rm.TotalUnscaledDamage += unscaledDamage;
        rm.TotalCritBonusDamage += critBonus;
        rm.TotalHits++;
        if (isCrit)
            rm.CritHits++;
        if (dmgInt > rm.MaxHit)
            rm.MaxHit = dmgInt;
    }

    private static void FinalizeBenchmarkRecord()
    {
        double durSec = Math.Max(1.0, _recDurationTicks / 60.0);
        int dummyCnt = Math.Max(1, DebuffSnapshot.ActiveDummies);
        double targetDiv = HelluviaDummySettings.PerTargetDpsMode ? dummyCnt : 1.0;

        var srcList = new List<TelemetrySourceMetrics>(_recSources.Values);
        srcList.Sort((a, b) => b.TotalDamage.CompareTo(a.TotalDamage));

        DamageSourceKey primary = srcList.Count > 0
            ? srcList[0].Key
            : new DamageSourceKey(DamageSourceKind.ProjectileFallback, 0, "Empty Run", new Color(180, 170, 195));

        int topCount = Math.Min(5, srcList.Count);
        var topArr = new BenchmarkSourceBreakdown[topCount];
        for (int i = 0; i < topCount; i++)
        {
            TelemetrySourceMetrics s = srcList[i];
            double share = _recTotalDamage > 0.001 ? (s.TotalDamage * 100.0 / _recTotalDamage) : 0.0;
            topArr[i] = new BenchmarkSourceBreakdown(
                s.Key,
                (s.TotalDamage / durSec) / targetDiv,
                (s.TotalUnscaledDamage / durSec) / targetDiv,
                share,
                (s.TotalCritBonusDamage / durSec) / targetDiv);
        }

        int id = _nextBenchmarkId++;
        var rec = new BenchmarkRecord
        {
            Id = id,
            Label = $"#{id} {primary.DisplayName}",
            PrimarySource = primary,
            DurationSeconds = (float)durSec,
            TargetDefense = HelluviaDummySettings.Defense,
            TargetDrPercent = HelluviaDummySettings.DamageReductionPercent,
            TargetPresetShort = HelluviaDummySettings.ActivePresetShortLabel,
            SimSummary = HelluviaDummySettings.FormatSimSummaryShort(),
            DummyCount = dummyCnt,
            PerTargetNormalized = HelluviaDummySettings.PerTargetDpsMode,
            TotalDamage = _recTotalDamage / targetDiv,
            AvgDps = (_recTotalDamage / durSec) / targetDiv,
            NoModDps = (_recTotalUnscaled / durSec) / targetDiv,
            PeakDps = Math.Max(_recPeakDps / targetDiv, (_recTotalDamage / durSec) / targetDiv),
            CritBonusDps = (_recTotalCritBonus / durSec) / targetDiv,
            CritRatePercent = _recHits > 0 ? (float)(_recCrits * 100.0 / _recHits) : 0f,
            CritSharePercent = _recTotalDamage > 0.001 ? (float)(_recTotalCritBonus * 100.0 / _recTotalDamage) : 0f,
            DebuffSharePercent = _recTotalDamage > 0.001 ? (float)(_recDebuffDamage * 100.0 / _recTotalDamage) : 0f,
            MaxHit = _recMaxHit,
            TotalHits = _recHits,
            TopSources = topArr
        };

        _savedBenchmarks.Insert(0, rec);
        if (_savedBenchmarks.Count > MaxSavedBenchmarks)
            _savedBenchmarks.RemoveAt(_savedBenchmarks.Count - 1);

        if (BaselineBenchmarkId < 0)
            BaselineBenchmarkId = rec.Id;

        ClearActiveRecordingBuffers();
        RecordState = BenchmarkRecordState.Idle;

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.25f, Volume = 0.72f });
    }

    public static void UnloadCaches()
    {
        _summonProjToItemCache = null;
        ClearAllSavedBenchmarks();
        CancelBenchmarkRecord();
        ResetLiveOnly();
    }

    public static int ResolveSummonItemForProjectile(int projectileType)
    {
        if (projectileType <= 0)
            return 0;

        if (_summonProjToItemCache == null)
        {
            _summonProjToItemCache = new Dictionary<int, int>(128);
            foreach (KeyValuePair<int, Item> kv in ContentSamples.ItemsByType)
            {
                Item it = kv.Value;
                if (it == null || it.IsAir || it.shoot <= 0)
                    continue;

                bool looksSummon = it.DamageType.CountsAsClass(DamageClass.Summon)
                    || it.DamageType == DamageClass.SummonMeleeSpeed;
                if (!looksSummon)
                    continue;

                if (ContentSamples.ProjectilesByType.TryGetValue(it.shoot, out Projectile? p)
                    && p != null
                    && (p.minion || p.sentry || ProjectileID.Sets.MinionTargettingFeature[it.shoot]))
                {
                    if (!_summonProjToItemCache.ContainsKey(it.shoot))
                        _summonProjToItemCache[it.shoot] = it.type;
                }
            }
        }

        return _summonProjToItemCache.TryGetValue(projectileType, out int itemType) ? itemType : 0;
    }

    public static ScopeGuard PushScope(DamageSourceKey key, double unscaledDamage, bool isCrit = false)
    {
        ScopedOverride prev = _scope;
        _scope = new ScopedOverride
        {
            Active = true,
            Key = key,
            UnscaledDamage = Math.Max(0.0, unscaledDamage),
            IsCrit = isCrit
        };
        return new ScopeGuard(prev);
    }

    public static DamageSourceKey MakeToxynKey() => new(
        DamageSourceKind.Toxyn,
        ModContent.BuffType<ToxynDebuff>(),
        "TOXYN",
        new Color(148, 248, 42));

    public static DamageSourceKey MakePrimordialFlameKey(bool isBurst = false) => new(
        DamageSourceKind.PrimordialFlame,
        ModContent.BuffType<PrimordialFlameDebuff>(),
        isBurst ? "Primordial Flare" : "Primordial Flame",
        isBurst ? new Color(255, 186, 62) : new Color(255, 118, 34));

    public static DamageSourceKey MakeBrimstoneResonanceKey() => new(
        DamageSourceKind.BrimstoneResonance,
        BuffID.OnFire3,
        "Brimstone Resonance",
        new Color(245, 52, 68));

    public static DamageSourceKey MakeVanillaDebuffKey(int buffId, string name, Color color) => new(
        DamageSourceKind.VanillaDebuff,
        buffId,
        name,
        color);

    public static DamageSourceKey MakeWeaponKey(int itemType, string fallbackName = "Weapon")
    {
        if (itemType > 0)
        {
            string name = Lang.GetItemNameValue(itemType);
            if (string.IsNullOrWhiteSpace(name))
                name = fallbackName;
            return new DamageSourceKey(DamageSourceKind.WeaponItem, itemType, name, new Color(235, 68, 92));
        }

        return new DamageSourceKey(DamageSourceKind.ProjectileFallback, 0, fallbackName, new Color(188, 168, 214));
    }

    public static DamageSourceKey MakeSummonItemKey(int itemType, string fallbackName = "Summon")
    {
        string name = itemType > 0 ? Lang.GetItemNameValue(itemType) : fallbackName;
        if (string.IsNullOrWhiteSpace(name))
            name = fallbackName;
        return new DamageSourceKey(DamageSourceKind.SummonItem, itemType, name, new Color(96, 206, 255));
    }

    public static DamageSourceKey MakeSummonProjectileKey(int projType, string fallbackName = "Minion")
    {
        string name = projType > 0 ? Lang.GetProjectileName(projType).Value : fallbackName;
        if (string.IsNullOrWhiteSpace(name))
            name = fallbackName;
        return new DamageSourceKey(DamageSourceKind.SummonProjectile, projType, name, new Color(96, 206, 255));
    }

    public static DamageSourceKey MakeProjectileKey(int projType, string fallbackName = "Projectile")
    {
        string name = projType > 0 ? Lang.GetProjectileName(projType).Value : fallbackName;
        if (string.IsNullOrWhiteSpace(name))
            name = fallbackName;
        return new DamageSourceKey(DamageSourceKind.ProjectileFallback, projType, name, new Color(188, 168, 214));
    }

    public static void Reset()
    {
        HelluviaDummyNPC.ClearAllDebuffsOnAllDummies();
        ResetLiveOnly();
    }

    public static void ResetLiveOnly()
    {
        _ringHead = 0;
        _ringCount = 0;
        _sources.Clear();
        _sortedBuffer.Clear();
        Array.Clear(SparkTotalDps, 0, SparkTotalDps.Length);
        Array.Clear(SparkDebuffDps, 0, SparkDebuffDps.Length);
        Array.Clear(SparkCritDps, 0, SparkCritDps.Length);
        SparkCursor = 0;
        _sparkAccumTicks = 0;
        _lastWeaponItemTypeForAutoReset = 0;

        FirstHitTick = 0;
        LastHitTick = 0;
        TotalCurrentDps = 0;
        TotalNoModDps = 0;
        TotalCritBonusDps = 0;
        TotalDebuffCurrentDps = 0;
        TotalAvgDps = 0;
        TotalAvgNoModDps = 0;
        TotalAvgCritBonusDps = 0;
        TotalDamage = 0;
        TotalUnscaledDamage = 0;
        TotalCritBonusDamage = 0;
        TotalPeakDps = 0;
        TotalMaxHit = 0;
        TotalHits = 0;
        TotalCritHits = 0;
    }

    public static void RecordDamage(
        DamageSourceKey key,
        double realDamage,
        double unscaledDamage,
        bool isCrit,
        double? explicitCritBonus = null)
    {
        if (realDamage <= 0.0)
            return;

        ulong now = Main.GameUpdateCount;

        if (RecordState == BenchmarkRecordState.Idle && HasCombatData && (now - LastHitTick) > CombatIdleTimeoutTicks * 2)
            ResetLiveOnly();

        if (FirstHitTick == 0)
            FirstHitTick = now;
        LastHitTick = now;

        double critMult = HelluviaDummySettings.EffectiveCritMultiplier;
        double defaultCritBonus = isCrit ? realDamage * ((critMult - 1.0) / critMult) : 0.0;
        double critBonus = explicitCritBonus ?? defaultCritBonus;
        double cleanUnscaled = Math.Max(0.0, unscaledDamage);

        FeedBenchmarkRecorder(now, key, realDamage, cleanUnscaled, critBonus, isCrit);

        _ring[_ringHead] = new HitEvent
        {
            Tick = now,
            Key = key,
            RealDamage = realDamage,
            UnscaledDamage = cleanUnscaled,
            CritBonusDamage = critBonus,
            IsCrit = isCrit
        };
        _ringHead = (_ringHead + 1) % EventRingCapacity;
        if (_ringCount < EventRingCapacity)
            _ringCount++;

        if (!_sources.TryGetValue(key, out TelemetrySourceMetrics? metrics))
        {
            metrics = new TelemetrySourceMetrics { Key = key };
            _sources[key] = metrics;
        }

        metrics.TotalDamage += realDamage;
        metrics.TotalUnscaledDamage += cleanUnscaled;
        metrics.TotalCritBonusDamage += critBonus;
        metrics.TotalHits++;
        if (isCrit)
            metrics.CritHits++;
        int dmgInt = (int)Math.Round(realDamage);
        if (dmgInt > metrics.MaxHit)
            metrics.MaxHit = dmgInt;

        TotalDamage += realDamage;
        TotalUnscaledDamage += cleanUnscaled;
        TotalCritBonusDamage += critBonus;
        TotalHits++;
        if (isCrit)
            TotalCritHits++;
        if (dmgInt > TotalMaxHit)
            TotalMaxHit = dmgInt;
    }

    internal static void RecordScopedDummyHit(NPC.HitInfo hit, int damageDone)
    {
        if (!_scope.Active || damageDone <= 0)
            return;

        bool crit = hit.Crit || _scope.IsCrit;
        RecordDamage(_scope.Key, damageDone, _scope.UnscaledDamage, crit);
    }

    public static bool IsSummonProjectile(Projectile p) =>
        p.minion
        || p.sentry
        || p.IsMinionOrSentryRelated
        || ProjectileID.Sets.MinionShot[p.type]
        || ProjectileID.Sets.SentryShot[p.type]
        || (p.DamageType != null && p.DamageType.CountsAsClass(DamageClass.Summon) && !p.DamageType.CountsAsClass(DamageClass.SummonMeleeSpeed));

    internal static void RecordDirectDummyHit(
        NPC dummy,
        Player? attacker,
        Item? item,
        Projectile? projectile,
        NPC.HitInfo hit,
        int damageDone)
    {
        if (damageDone <= 0)
            return;

        if (_scope.Active)
        {
            RecordScopedDummyHit(hit, damageDone);
            return;
        }

        DamageSourceKey key;
        float classMult = 1f;
        float speedMult = 1f;
        DamageClass dmgClass = hit.DamageType ?? DamageClass.Generic;
        bool isSummonSource = false;
        int weaponItemType = 0;

        if (item != null && !item.IsAir)
        {
            weaponItemType = item.type;
            key = MakeWeaponKey(item.type, item.Name);
            if (attacker != null && attacker.active)
            {
                classMult = EvaluatePlayerDamageMult(attacker, item.DamageType);
                speedMult = EvaluatePlayerSpeedMult(attacker, item.DamageType);
            }
        }
        else if (projectile != null)
        {
            bool hasGp = projectile.TryGetGlobalProjectile(out CombatTelemetryGlobalProjectile gp);
            isSummonSource = IsSummonProjectile(projectile) || (hasGp && gp.IsSummonOrigin);

            if (hasGp)
            {
                classMult = gp.OwnerClassDamageMult;
                speedMult = gp.OwnerAttackSpeedMult;
            }
            else if (attacker != null && attacker.active)
            {
                classMult = EvaluatePlayerDamageMult(attacker, projectile.DamageType ?? dmgClass);
                speedMult = EvaluatePlayerSpeedMult(attacker, projectile.DamageType ?? dmgClass);
            }

            if (isSummonSource)
            {
                int summonItem = hasGp ? gp.OriginItemType : 0;
                if (summonItem <= 0)
                    summonItem = ResolveSummonItemForProjectile(projectile.type);
                if (summonItem <= 0 && hasGp && gp.OriginProjectileType > 0)
                    summonItem = ResolveSummonItemForProjectile(gp.OriginProjectileType);

                if (summonItem > 0 && ContentSamples.ItemsByType.TryGetValue(summonItem, out Item? sampleIt)
                    && sampleIt != null && !sampleIt.DamageType.CountsAsClass(DamageClass.Summon))
                {
                    summonItem = ResolveSummonItemForProjectile(projectile.type);
                }

                if (summonItem > 0)
                {
                    key = MakeSummonItemKey(summonItem, projectile.Name);
                }
                else
                {
                    int displayProjType = (hasGp && gp.OriginProjectileType > 0) ? gp.OriginProjectileType : projectile.type;
                    key = MakeSummonProjectileKey(displayProjType, projectile.Name);
                }
            }
            else
            {
                int originItem = hasGp ? gp.OriginItemType : 0;
                if (originItem <= 0 && attacker != null && attacker.active && !attacker.HeldItem.IsAir && attacker.HeldItem.damage > 0)
                {
                    DamageClass heldCls = attacker.HeldItem.DamageType;
                    DamageClass projCls = projectile.DamageType ?? DamageClass.Generic;
                    if (projCls == heldCls || projCls.CountsAsClass(heldCls) || heldCls.CountsAsClass(projCls))
                        originItem = attacker.HeldItem.type;
                }

                weaponItemType = originItem;
                key = originItem > 0
                    ? MakeWeaponKey(originItem, projectile.Name)
                    : MakeProjectileKey(projectile.type, projectile.Name);
            }
        }
        else if (attacker != null && attacker.active && !attacker.HeldItem.IsAir && attacker.HeldItem.damage > 0)
        {
            weaponItemType = attacker.HeldItem.type;
            key = MakeWeaponKey(attacker.HeldItem.type, attacker.HeldItem.Name);
            classMult = EvaluatePlayerDamageMult(attacker, dmgClass);
            speedMult = EvaluatePlayerSpeedMult(attacker, dmgClass);
        }
        else
        {
            key = MakeWeaponKey(0, "Unknown Hit");
        }

        // AUTO-RST при смене оружия (только вне активной записи REC)
        if (!isSummonSource && weaponItemType > 0)
        {
            if (HelluviaDummySettings.AutoResetOnWeaponSwap
                && RecordState == BenchmarkRecordState.Idle
                && _lastWeaponItemTypeForAutoReset > 0
                && _lastWeaponItemTypeForAutoReset != weaponItemType)
            {
                Reset();
            }
            _lastWeaponItemTypeForAutoReset = weaponItemType;
        }

        // Точный расчёт N/M DPS и Crit Impact с учётом SIM (+ArmorPen и +CritDamage%)
        double dr = dummy.ModNPC is HelluviaDummyNPC hd ? hd.CurrentEffectiveDrFraction : 0.0;
        double preDrDamage = dr < 0.95 ? (damageDone / Math.Max(0.05, 1.0 - dr)) : damageDone;
        int effDef = dummy.ModNPC is HelluviaDummyNPC hd2 ? hd2.CurrentEffectiveDefense : dummy.defense;
        int effDefAfterSimPen = Math.Max(0, effDef - HelluviaDummySettings.BonusArmorPen);
        double defFactor = Main.masterMode ? 1.0 : (Main.expertMode ? 0.75 : 0.5);
        double preDefDamage = preDrDamage + effDefAfterSimPen * defFactor;

        double accCritBonus = attacker != null && attacker.active
            ? attacker.GetModPlayer<AccessoryCombatModifiersPlayer>().CritDamageBonus
            : 0.0;
        double critMult = Math.Max(1.05, HelluviaDummySettings.EffectiveCritMultiplier + accCritBonus);
        double noCritDamage = hit.Crit ? (preDefDamage / critMult) : preDefDamage;
        double critBonus = hit.Crit ? damageDone * ((critMult - 1.0) / critMult) : 0.0;

        // +DMG% в SIM применяется строго по манекену (не на игроке), поэтому вычитаем его здесь для чистого N/M DPS
        double dummyDmgAdd = (!HelluviaDummySettings.IsAnyBossAlive() && HelluviaDummySettings.BonusDamagePercent > 0)
            ? (HelluviaDummySettings.BonusDamagePercent / 100.0)
            : 0.0;
        double divScale = Math.Max(0.25, classMult + dummyDmgAdd);
        if (HelluviaDummySettings.StripAttackSpeedInNoMod && !isSummonSource)
            divScale *= Math.Max(0.5, speedMult);

        double unscaled = noCritDamage / divScale;
        RecordDamage(key, damageDone, unscaled, hit.Crit, explicitCritBonus: critBonus);
    }

    public static float EvaluatePlayerDamageMult(Player player, DamageClass dmgClass)
    {
        StatModifier mod = player.GetTotalDamage(dmgClass);
        return Math.Clamp(mod.ApplyTo(100f) / 100f, 0.25f, 25f);
    }

    public static float EvaluatePlayerSpeedMult(Player player, DamageClass dmgClass)
    {
        float spd = player.GetTotalAttackSpeed(dmgClass);
        return Math.Clamp(spd, 0.5f, 6.0f);
    }

    public static void TickUpdate()
    {
        ulong now = Main.GameUpdateCount;
        ulong windowStart = now > RollingWindowTicks ? (now - RollingWindowTicks) : 0UL;
        double windowSec = RollingWindowTicks / 60.0;
        double elapsedSec = Math.Max(0.25, ElapsedSeconds);

        foreach (TelemetrySourceMetrics m in _sources.Values)
        {
            m.CurrentDps = 0;
            m.NoModDps = 0;
            m.CritBonusDps = 0;
        }

        double winReal = 0;
        double winNoMod = 0;
        double winCrit = 0;
        double winDebuff = 0;

        int startIdx = (_ringHead - _ringCount + EventRingCapacity) % EventRingCapacity;
        for (int i = 0; i < _ringCount; i++)
        {
            int idx = (startIdx + i) % EventRingCapacity;
            ref readonly HitEvent ev = ref _ring[idx];
            if (ev.Tick < windowStart)
                continue;

            winReal += ev.RealDamage;
            winNoMod += ev.UnscaledDamage;
            winCrit += ev.CritBonusDamage;
            if (ev.Key.IsDebuff)
                winDebuff += ev.RealDamage;

            if (_sources.TryGetValue(ev.Key, out TelemetrySourceMetrics? m))
            {
                m.CurrentDps += ev.RealDamage;
                m.NoModDps += ev.UnscaledDamage;
                m.CritBonusDps += ev.CritBonusDamage;
            }
        }

        double activeSpanSec = HasCombatData ? Math.Clamp((now - FirstHitTick) / 60.0, 0.5, windowSec) : windowSec;
        double divSec = IsCombatActive ? activeSpanSec : windowSec;

        TotalCurrentDps = winReal / divSec;
        TotalNoModDps = winNoMod / divSec;
        TotalCritBonusDps = winCrit / divSec;
        TotalDebuffCurrentDps = winDebuff / divSec;

        if (TotalCurrentDps > TotalPeakDps)
            TotalPeakDps = TotalCurrentDps;

        if (RecordState == BenchmarkRecordState.Recording)
        {
            if (TotalCurrentDps > _recPeakDps)
                _recPeakDps = TotalCurrentDps;

            if (now >= _recStartTick + (ulong)_recDurationTicks)
                FinalizeBenchmarkRecord();
        }

        TotalAvgDps = HasCombatData ? (TotalDamage / elapsedSec) : 0;
        TotalAvgNoModDps = HasCombatData ? (TotalUnscaledDamage / elapsedSec) : 0;
        TotalAvgCritBonusDps = HasCombatData ? (TotalCritBonusDamage / elapsedSec) : 0;

        foreach (TelemetrySourceMetrics m in _sources.Values)
        {
            m.CurrentDps /= divSec;
            m.NoModDps /= divSec;
            m.CritBonusDps /= divSec;
            if (m.CurrentDps > m.PeakDps)
                m.PeakDps = m.CurrentDps;

            m.AvgDps = HasCombatData ? (m.TotalDamage / elapsedSec) : 0;
            m.AvgNoModDps = HasCombatData ? (m.TotalUnscaledDamage / elapsedSec) : 0;
            m.AvgCritBonusDps = HasCombatData ? (m.TotalCritBonusDamage / elapsedSec) : 0;
        }

        _sparkAccumTicks++;
        if (_sparkAccumTicks >= SparklineStepTicks)
        {
            _sparkAccumTicks = 0;
            SparkTotalDps[SparkCursor] = (float)TotalCurrentDps;
            SparkDebuffDps[SparkCursor] = (float)TotalDebuffCurrentDps;
            SparkCritDps[SparkCursor] = (float)TotalCritBonusDps;
            SparkCursor = (SparkCursor + 1) % SparklineCount;
        }

        RefreshDummyDebuffMonitor();
    }

    private static void RefreshDummyDebuffMonitor()
    {
        DebuffSnapshot.ActiveDummies = 0;
        DebuffSnapshot.ToxynStacks = 0;
        DebuffSnapshot.ToxynDefenseShred = 0;
        DebuffSnapshot.PrimordialStacks = 0;
        DebuffSnapshot.PrimordialPercentShred = 0f;
        DebuffSnapshot.BrimstoneResonanceStacks = 0;
        DebuffSnapshot.EffectiveDefense = HelluviaDummySettings.Defense;
        DebuffSnapshot.EffectiveDrPercent = HelluviaDummySettings.DamageReductionPercent;
        DebuffSnapshot.ActiveVanillaDebuffs = 0;

        int dummyType = ModContent.NPCType<HelluviaDummyNPC>();
        if (dummyType <= 0)
            return;

        NPC? primary = null;
        float bestDistSq = float.MaxValue;
        Player lp = Main.LocalPlayer;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.type != dummyType)
                continue;

            DebuffSnapshot.ActiveDummies++;

            if (n.TryGetGlobalNPC(out ToxynGlobalNPC tox))
            {
                DebuffSnapshot.ToxynStacks += tox.Stacks;
                int shred = ToxynSystem.EvaluateDefenseShred(tox.Stacks, tox.BonusDefenseShred);
                if (shred > DebuffSnapshot.ToxynDefenseShred)
                    DebuffSnapshot.ToxynDefenseShred = shred;
            }

            if (n.TryGetGlobalNPC(out PrimordialFlameGlobalNPC pf))
            {
                DebuffSnapshot.PrimordialStacks += pf.Stacks;
                if (pf.TotalPercentShred > DebuffSnapshot.PrimordialPercentShred)
                    DebuffSnapshot.PrimordialPercentShred = pf.TotalPercentShred;
            }

            int brim = BrimstoneResonanceGlobalNPC.GetStacks(n);
            if (brim > DebuffSnapshot.BrimstoneResonanceStacks)
                DebuffSnapshot.BrimstoneResonanceStacks = brim;

            if (lp != null && lp.active)
            {
                float dSq = Vector2.DistanceSquared(lp.Center, n.Center);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    primary = n;
                }
            }
        }

        if (primary != null && primary.ModNPC is HelluviaDummyNPC hd)
        {
            DebuffSnapshot.EffectiveDefense = hd.CurrentEffectiveDefense;
            DebuffSnapshot.EffectiveDrPercent = hd.CurrentEffectiveDrFraction * 100f;

            int vanillaCnt = 0;
            for (int b = 0; b < NPC.maxBuffs; b++)
            {
                int bt = primary.buffType[b];
                if (bt > 0 && primary.buffTime[b] > 0 && Main.debuff[bt])
                    vanillaCnt++;
            }
            DebuffSnapshot.ActiveVanillaDebuffs = vanillaCnt;
        }
    }

    public static IReadOnlyList<TelemetrySourceMetrics> GetSortedSources(Comparison<TelemetrySourceMetrics> comparison)
    {
        _sortedBuffer.Clear();
        foreach (TelemetrySourceMetrics m in _sources.Values)
            _sortedBuffer.Add(m);
        _sortedBuffer.Sort(comparison);
        return _sortedBuffer;
    }
}

public sealed class CombatTelemetryGlobalProjectile : GlobalProjectile
{
    public override bool InstancePerEntity => true;

    public int OriginItemType;
    public int OriginProjectileType;
    public bool IsSummonOrigin;
    public bool SpawnedUnderDummySim;
    public float OwnerClassDamageMult = 1f;
    public float OwnerAttackSpeedMult = 1f;

    public override void OnSpawn(Projectile projectile, IEntitySource source)
    {
        OriginItemType = 0;
        OriginProjectileType = projectile.type;
        IsSummonOrigin = false;
        SpawnedUnderDummySim = false;
        OwnerClassDamageMult = 1f;
        OwnerAttackSpeedMult = 1f;

        if (!projectile.friendly || projectile.hostile)
            return;

        IsSummonOrigin = CombatTelemetryBus.IsSummonProjectile(projectile);

        if (source is IEntitySource_WithStatsFromItem itemSrc && itemSrc.Item is { IsAir: false, damage: > 0 })
        {
            OriginItemType = itemSrc.Item.type;
            if (itemSrc.Item.DamageType.CountsAsClass(DamageClass.Summon)
                && !itemSrc.Item.DamageType.CountsAsClass(DamageClass.SummonMeleeSpeed))
            {
                IsSummonOrigin = true;
            }
        }
        else if (source is EntitySource_Parent parent && parent.Entity is Projectile parentProj)
        {
            if (parentProj.TryGetGlobalProjectile(out CombatTelemetryGlobalProjectile pg))
            {
                OriginItemType = pg.OriginItemType;
                OriginProjectileType = pg.OriginProjectileType > 0 ? pg.OriginProjectileType : parentProj.type;
                IsSummonOrigin |= pg.IsSummonOrigin;
                SpawnedUnderDummySim |= pg.SpawnedUnderDummySim;
            }
        }

        if (IsSummonOrigin && OriginItemType <= 0)
        {
            int mapped = CombatTelemetryBus.ResolveSummonItemForProjectile(projectile.type);
            if (mapped <= 0 && OriginProjectileType > 0)
                mapped = CombatTelemetryBus.ResolveSummonItemForProjectile(OriginProjectileType);
            if (mapped > 0)
                OriginItemType = mapped;
        }

        if (projectile.owner >= 0 && projectile.owner < Main.maxPlayers)
        {
            Player owner = Main.player[projectile.owner];
            if (owner.active)
            {
                if (!IsSummonOrigin && OriginItemType <= 0 && !owner.HeldItem.IsAir && owner.HeldItem.damage > 0)
                {
                    DamageClass heldCls = owner.HeldItem.DamageType;
                    DamageClass projCls = projectile.DamageType ?? DamageClass.Generic;
                    if (projCls == heldCls || projCls.CountsAsClass(heldCls) || heldCls.CountsAsClass(projCls))
                        OriginItemType = owner.HeldItem.type;
                }

                if (owner.TryGetModPlayer(out HelluviaDummySimPlayer simP) && simP.IsSimTainted)
                    SpawnedUnderDummySim = true;

                DamageClass cls = projectile.DamageType ?? DamageClass.Generic;
                OwnerClassDamageMult = CombatTelemetryBus.EvaluatePlayerDamageMult(owner, cls);
                OwnerAttackSpeedMult = CombatTelemetryBus.EvaluatePlayerSpeedMult(owner, cls);
            }
        }
    }
}

public sealed class CombatTelemetrySystem : ModSystem
{
    public override void Unload() => CombatTelemetryBus.UnloadCaches();
    public override void OnWorldUnload() => CombatTelemetryBus.ResetLiveOnly();

    public override void PostUpdateEverything()
    {
        if (Main.dedServ)
            return;

        CombatTelemetryBus.TickUpdate();
    }
}
