#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTheWitchBoss
{
    // === АТАКА 1 (30.5 с): Падение в бездну + Z-лазеры (0..15 с) -> 3D-паутина (15..30.5 с) ===
    private const int Phase2FallRampInTicks = 44;
    private const int Phase2LaserStopSpawnTicks = 816;       // 13.6 с
    private const int Phase2ConstellStartTicks = 900;        // 15.0 с — Акт 1 паутины: дыхание витражной розы (треугольники / квадраты)
    private const int Phase2ConstellClockActTick = 1200;     // 20.0 с — Акт 2 паутины: щелчки астрономических часов (гексаграммы / астролябия)
    private const int Phase2ConstellSurgeTick = 1470;        // 24.5 с — Акт 3 паутины: BLACK+RED -> инверсия RED+BLACK (разворот Мины!) -> BLACK+WHITE
    private const int Phase2ConstellInvertTick = 1645;       // 27.4 с — резкая ИНВЕРСИЯ (красное <-> чёрное)!
    private const int Phase2ConstellStopSpawnTicks = 1735;   // 28.9 с
    private const int Phase2ConstellBwExitTick = 1810;       // 30.16 с — выход через BLACK+WHITE
    private const int Phase2ConstellColorRestoreTick = 1826; // 30.43 с — возврат к обычному цветокору
    private const int Phase2FallAttackDurationTicks = 1830;  // 30.5 с

    // === АТАКА 2 (25.25 с): 5с наклон влево -> 5с «стиральная машинка» с переходом в круг -> 7с восходящий белый вихрь (Мина агрессивна) -> 1с пауза -> 6с хаотичный звёздный ливень сверху! ===
    private const int Phase2StarfallFlipTick = 300;          // 5.0 с — вспышка-щелчок -> старт «стиральной машинки»!
    private const int Phase2StarfallTornadoTick = 600;       // 10.0 с — вспышка -> восходящий белый вихрь + гипер-агрессия Мины!
    private const int Phase2StarfallTornadoEndTick = 1020;   // 17.0 с — Мина перестаёт атаковать (1.0 с затишье перед ливнем!)
    private const int Phase2StarfallRainStartTick = 1080;    // 18.0 с — через 1.0 с: хаотичный звёздный ливень сверху!
    private const int Phase2StarfallRainEndTick = 1440;      // 24.0 с — конец спавна ливня (6.0 с интенсивного уклонения!)
    private const int Phase2StarfallTotalTicks = 1515;       // 25.25 с — догорание последних звёзд

    private const int Phase2InitialSpecialDelayTicks = 480;  // 8.0 с — старт 2-й фазы ВСЕГДА с 8с беспрерывной чистой баллистики!
    private const int Phase2BetweenSpecialsTicks = 390;      // 6.5 с агрессивного блинк-боя между атаками

    private const float DepthLaserCenterSpawnZ = 3.80f;
    private const float DepthLaserSideSpawnZ = 2.65f;
    private const float DepthLaserDespawnZ = 0.22f;
    private const float DepthLaserHitHalfWidthPx = 20f;
    private const float DepthLaserActiveZMin = 0.91f;
    private const float DepthLaserActiveZMax = 1.09f;

    private const float ConstellBaseSpawnZ = 3.85f;
    private const float ConstellDespawnZ = 0.20f;
    private const float ConstellActiveZMin = 0.92f;
    private const float ConstellActiveZMax = 1.08f;
    private const float ConstellEdgeHitHalfWidthPx = 14f;
    private const float ConstellStarHitRadiusPx = 18f;

    private const int ShootingStarTrailLen = 12;
    private const float ShootingStarHitRadiusPx = 14.5f;
    private const float ShootingStarActiveZMin = 0.86f;
    private const float ShootingStarActiveZMax = 1.14f;

    private struct AbyssDepthLaser
    {
        public Vector2 TargetWorld;
        public bool IsHorizontal;
        public float DepthZ;
        public float SpawnDepthZ;
        public float SpeedZPerTick;
        public float PlaneFlash;
        public float Seed;
        public byte ColorKind;
        public bool PlaneCuePlayed;
    }

    private struct AbyssConstellStar
    {
        public Vector2 AnchorWorld;
        public Vector2 LocalXY;
        public float DepthZ;
        public float SpawnDepthZ;
        public float SpeedZPerTick;
        public float PlaneFlash;
        public float Seed;
        public byte ColorKind;
        public bool PlaneCuePlayed;
    }

    private struct AbyssConstellEdge
    {
        public short StarA;
        public short StarB;
        public float Seed;
        public byte ColorKind;
        public bool IsLongitudinal;
    }

    private struct MinaWeaveTether
    {
        public short StarIndex;
        public int Age;
        public int MaxAge;
        public byte ColorKind;
        public bool IsFlipBurst;
    }

    private struct AbyssShootingStar
    {
        public Vector2 Position;
        public Vector2 Velocity;
        public float DepthZ;
        public float SpeedZ;
        // Параметры 3D цилиндрической орбиты торнадо (вид ИЗНУТРИ сбоку!):
        public float OrbitRadiusX;
        public float OrbitDepthAmp;
        public float OrbitBaseZ;
        public float OrbitAngle;
        public float OrbitAngularVel;
        public float OrbitYOffset;
        public float OrbitYDrift;
        public float OrbitArcDip;
        public float SizeScale;
        public float Seed;
        public int Age;
        public int MaxAge;
        public byte ColorKind;
        public bool IsTornadoOrbit;
        public bool IsCombatTornadoStar;
        public bool IsDamagingStar;
        public float CurveAngularVel;
        public int TrailCount;
    }

    private const int MaxPhase2DepthLasers = 64;
    private const int MaxPhase2ConstellStars = 360;
    private const int MaxPhase2ConstellEdges = 780;
    private const int MaxPhase2ShootingStars = 164;

    private readonly AbyssDepthLaser[] _p2Lasers = new AbyssDepthLaser[MaxPhase2DepthLasers];
    private int _p2LaserCount;

    private readonly AbyssConstellStar[] _p2ConstellStars = new AbyssConstellStar[MaxPhase2ConstellStars];
    private int _p2ConstellStarCount;

    private readonly AbyssConstellEdge[] _p2ConstellEdges = new AbyssConstellEdge[MaxPhase2ConstellEdges];
    private int _p2ConstellEdgeCount;

    private readonly AbyssShootingStar[] _p2ShootingStars = new AbyssShootingStar[MaxPhase2ShootingStars];
    private readonly Vector3[] _p2ShootingTrails = new Vector3[MaxPhase2ShootingStars * ShootingStarTrailLen];
    private int _p2ShootingStarCount;

    private readonly EffectDrawing.AbyssDepthLaserSnapshot[] _p2LaserSnapBuf = new EffectDrawing.AbyssDepthLaserSnapshot[MaxPhase2DepthLasers];
    private readonly EffectDrawing.AbyssConstellStarSnapshot[] _p2StarSnapBuf = new EffectDrawing.AbyssConstellStarSnapshot[MaxPhase2ConstellStars];
    private readonly EffectDrawing.AbyssConstellEdgeSnapshot[] _p2EdgeSnapBuf = new EffectDrawing.AbyssConstellEdgeSnapshot[MaxPhase2ConstellEdges];
    private readonly EffectDrawing.AbyssShootingStarSnapshot[] _p2ShootingSnapBuf = new EffectDrawing.AbyssShootingStarSnapshot[MaxPhase2ShootingStars];

    private readonly short[] _p2PrevMidRing = new short[7];
    private int _p2PrevMidCount;
    private readonly short[] _p2PrevOuterRing = new short[7];
    private int _p2PrevOuterCount;
    private readonly short[] _p2PrevExtendedRing = new short[7];
    private int _p2PrevExtendedCount;

    private float _p2AbyssFade;
    private float _p2FallOffsetZ;
    private float _p2FallSpeed01;
    private float _p2AbyssZRecoilVel;

    internal void AddAbyssZRecoilImpulse(float impulse)
    {
        _p2AbyssZRecoilVel = Math.Max(_p2AbyssZRecoilVel, impulse);
    }

    // 2D-смещение 8 слоёв фона и 4 слоёв глифов (падают в сторону звёзд и прокручиваются влево в торнадо!)
    private Vector2 _p2BgDriftOffset;
    private Vector2 _p2BgDriftVel;

    // Огромная атмосферная чёрная дыра Гаргантюа в дальнем правом верхнем углу с честным параллаксом!
    private Vector2 _p2BlackHoleAnchorWorld;
    private float _p2BlackHoleScale = 0.78f;
    private float _p2BlackHoleTilt = -0.44f;
    private float _p2BlackHoleCenterBlend;

    private float _p2SpaceRollAngle;
    private float _p2SpaceRollVelocity;
    private float _p2SpaceRollDir = 1f;
    private float _p2ForwardTwistFactor;
    private bool _p2WebSurgeActive;
    private float _p2WebBreathScale = 1.0f;
    private int _p2WebClockFreezeTicks;
    private float _p2WebSnapAngleRemaining;
    private float _p2WebSnapGlint;
    private int _p2NextWebClockSnapTick;

    private const int MaxMinaWeaveTethers = 18;
    private readonly MinaWeaveTether[] _p2WeaveTethers = new MinaWeaveTether[MaxMinaWeaveTethers];
    private int _p2WeaveTetherCount;
    private readonly EffectDrawing.AbyssWeaveTetherSnapshot[] _p2WeaveTetherSnapBuf = new EffectDrawing.AbyssWeaveTetherSnapshot[MaxMinaWeaveTethers];

    private bool _p2FallAttackActive;
    private int _p2FallAttackTimer;
    private int _p2FallCooldownTicks;
    private int _p2OpeningBallisticTicks;
    private float _p2LastRedRainWorldX;
    private int _p2NextLaserVolleyTick;
    private int _p2VolleyCounter;
    private int _p2NextConstellTick;
    private int _p2ConstellCounter;
    private int _p2LastConstellShape = -1;
    private int _p2LocalLaserHitCooldown;
    private int _p2LocalStarGrazeCooldown;

    private bool _p2StarfallAttackActive;
    private int _p2StarfallTimer;
    private int _p2StarfallSnapFreezeTicks;
    private Vector2 _p2TornadoCenter;
    private float _p2TiltAngleCurrent;
    private float _p2ArcBendCurrent;
    private float _p2SwirlAngleCurrent;
    private float _p2TornadoVisual01;
    private int _p2NextSpecialIndex;

    private bool _p2SecondStrikeChainPending;
    private int _p2AggressiveHoverCooldown;

    internal bool IsPhase2AbyssActive =>
        _state == BossPhaseState.Phase2_UnboundArcana || _p2AbyssFade > 0.01f;

    internal bool IsPhase2FallActive =>
        _state == BossPhaseState.Phase2_UnboundArcana && (_p2FallAttackActive || _p2CorridorAttackActive);

    internal bool IsPhase2ConstellationsActive =>
        _state == BossPhaseState.Phase2_UnboundArcana && _p2FallAttackActive && _p2FallAttackTimer >= Phase2ConstellStartTicks;

    internal bool IsPhase2StarfallActive =>
        _state == BossPhaseState.Phase2_UnboundArcana && _p2StarfallAttackActive;

    internal bool IsPhase2BallisticIntroActive =>
        _state == BossPhaseState.Phase2_UnboundArcana && _p2OpeningBallisticTicks > 0 &&
        !_p2FallAttackActive && !_p2CorridorAttackActive && !_p2StarfallAttackActive;

    internal bool IsPhase2StarfallOnlyActive =>
        IsPhase2StarfallActive && _p2StarfallTimer < Phase2StarfallTornadoTick;

    internal bool IsPhase2TornadoOnlyActive =>
        IsPhase2StarfallActive && _p2StarfallTimer >= Phase2StarfallTornadoTick && _p2StarfallTimer < Phase2StarfallTornadoEndTick;

    internal bool IsPhase2StarfallFinaleRainActive =>
        IsPhase2StarfallActive && _p2StarfallTimer >= Phase2StarfallTornadoEndTick;

    // Мина НЕ атакует во время: 3D-паутины (форма звезды), начального звездопада/стиральной машинки (0..10 с),
    // и финального затишья + хаотичного ливня (17..25.25 с)!
    // На восходящем Торнадо (10..17 с) Мина — ГЛАВНАЯ ОПАСНОСТЬ (гипер-агрессия)!
    internal bool IsPhase2ChannelingAttack =>
        IsPhase2ConstellationsActive || IsPhase2StarfallOnlyActive || IsPhase2StarfallFinaleRainActive;

    internal float Phase2AbyssOpacity => _p2AbyssFade;
    internal float Phase2FallOffsetZ => _p2FallOffsetZ;
    internal float Phase2FallSpeed01 => _p2FallSpeed01;
    internal float Phase2SpaceRollAngle => _p2SpaceRollAngle;

    private void ClearPrevWebRings()
    {
        _p2PrevMidCount = 0;
        _p2PrevOuterCount = 0;
        _p2PrevExtendedCount = 0;
        Array.Fill(_p2PrevMidRing, (short)-1);
        Array.Fill(_p2PrevOuterRing, (short)-1);
        Array.Fill(_p2PrevExtendedRing, (short)-1);
    }

    private void ResetPhase2AbyssState(bool enteringPhase2)
    {
        _p2LaserCount = 0;
        _p2ConstellStarCount = 0;
        _p2ConstellEdgeCount = 0;
        _p2ShootingStarCount = 0;
        ClearPrevWebRings();

        _p2FallAttackActive = false;
        _p2FallAttackTimer = 0;
        _p2StarfallAttackActive = false;
        _p2StarfallTimer = 0;
        _p2StarfallSnapFreezeTicks = 0;
        _p2FallCooldownTicks = enteringPhase2 ? Phase2InitialSpecialDelayTicks : 0;
        _p2OpeningBallisticTicks = enteringPhase2 ? Phase2InitialSpecialDelayTicks : 0;
        _p2LastRedRainWorldX = float.NaN;
        _p2NextSpecialIndex = 0;

        _p2NextLaserVolleyTick = 0;
        _p2VolleyCounter = 0;
        _p2NextConstellTick = 0;
        _p2ConstellCounter = 0;
        _p2LastConstellShape = -1;
        _p2SecondStrikeChainPending = false;
        _p2AggressiveHoverCooldown = 14;
        _p2LocalLaserHitCooldown = 0;
        _p2LocalStarGrazeCooldown = 0;
        _p2AbyssZRecoilVel = 0f;
        ResetPhase2DuelChoreography();
        ResetPhase2CorridorState();
        _p2SpaceRollVelocity = 0f;
        _p2ForwardTwistFactor = 0f;
        _p2WebSurgeActive = false;
        _p2WebBreathScale = 1.0f;
        _p2WebClockFreezeTicks = 0;
        _p2WebSnapAngleRemaining = 0f;
        _p2WebSnapGlint = 0f;
        _p2NextWebClockSnapTick = Phase2ConstellClockActTick;
        _p2WeaveTetherCount = 0;

        _p2BgDriftVel = Vector2.Zero;
        _p2TiltAngleCurrent = 0f;
        _p2ArcBendCurrent = 0f;
        _p2SwirlAngleCurrent = 0f;
        _p2TornadoVisual01 = 0f;
        _p2BlackHoleAnchorWorld = Vector2.Zero;
        _p2BlackHoleScale = 0.78f;
        _p2BlackHoleTilt = -0.44f;
        _p2BlackHoleCenterBlend = 0f;

        if (!enteringPhase2)
        {
            _p2FallSpeed01 = 0f;
            _p2SpaceRollAngle = 0f;
            _p2BgDriftOffset = Vector2.Zero;
        }
    }

    private void WritePhase2AbyssSync(BinaryWriter writer)
    {
        writer.Write(_p2FallAttackActive);
        writer.Write(_p2FallAttackTimer);
        writer.Write(_p2StarfallAttackActive);
        writer.Write(_p2StarfallTimer);
        writer.WriteVector2(_p2TornadoCenter);
        writer.Write(_p2NextSpecialIndex);
        writer.Write(_p2FallCooldownTicks);
        writer.Write(_p2VolleyCounter);
        writer.Write(_p2ConstellCounter);
        writer.Write(_p2SecondStrikeChainPending);
        writer.Write(_p2SpaceRollAngle);
        writer.Write(_p2SpaceRollVelocity);
        writer.Write(_p2SpaceRollDir);
        writer.Write(_p2ForwardTwistFactor);
        writer.Write(_p2WebSurgeActive);
        writer.Write(_p2OpeningBallisticTicks);
        writer.Write(_p2BlackHoleScale);
        writer.WriteVector2(_p2BlackHoleAnchorWorld);

        writer.Write((ushort)_p2LaserCount);
        for (int i = 0; i < _p2LaserCount; i++)
        {
            ref readonly AbyssDepthLaser l = ref _p2Lasers[i];
            writer.WriteVector2(l.TargetWorld);
            writer.Write(l.IsHorizontal);
            writer.Write(l.DepthZ);
            writer.Write(l.SpawnDepthZ);
            writer.Write(l.SpeedZPerTick);
            writer.Write(l.Seed);
            writer.Write(l.ColorKind);
        }

        writer.Write((ushort)_p2ConstellStarCount);
        for (int i = 0; i < _p2ConstellStarCount; i++)
        {
            ref readonly AbyssConstellStar s = ref _p2ConstellStars[i];
            writer.WriteVector2(s.AnchorWorld);
            writer.WriteVector2(s.LocalXY);
            writer.Write(s.DepthZ);
            writer.Write(s.SpawnDepthZ);
            writer.Write(s.SpeedZPerTick);
            writer.Write(s.Seed);
            writer.Write(s.ColorKind);
        }

        writer.Write((ushort)_p2ConstellEdgeCount);
        for (int i = 0; i < _p2ConstellEdgeCount; i++)
        {
            ref readonly AbyssConstellEdge e = ref _p2ConstellEdges[i];
            writer.Write(e.StarA);
            writer.Write(e.StarB);
            writer.Write(e.Seed);
            writer.Write(e.ColorKind);
            writer.Write(e.IsLongitudinal);
        }

        WritePhase2DuelSync(writer);
        WritePhase2CorridorSync(writer);
    }

    private void ReadPhase2AbyssSync(BinaryReader reader)
    {
        _p2FallAttackActive = reader.ReadBoolean();
        _p2FallAttackTimer = reader.ReadInt32();
        _p2StarfallAttackActive = reader.ReadBoolean();
        _p2StarfallTimer = reader.ReadInt32();
        _p2TornadoCenter = reader.ReadVector2();
        _p2NextSpecialIndex = reader.ReadInt32();
        _p2FallCooldownTicks = reader.ReadInt32();
        _p2VolleyCounter = reader.ReadInt32();
        _p2ConstellCounter = reader.ReadInt32();
        _p2SecondStrikeChainPending = reader.ReadBoolean();
        _p2SpaceRollAngle = reader.ReadSingle();
        _p2SpaceRollVelocity = reader.ReadSingle();
        _p2SpaceRollDir = reader.ReadSingle();
        _p2ForwardTwistFactor = reader.ReadSingle();
        _p2WebSurgeActive = reader.ReadBoolean();
        _p2OpeningBallisticTicks = reader.ReadInt32();
        _p2BlackHoleScale = reader.ReadSingle();
        _p2BlackHoleAnchorWorld = reader.ReadVector2();

        int lCount = Math.Min(MaxPhase2DepthLasers, (int)reader.ReadUInt16());
        _p2LaserCount = lCount;
        for (int i = 0; i < lCount; i++)
        {
            _p2Lasers[i] = new AbyssDepthLaser
            {
                TargetWorld = reader.ReadVector2(),
                IsHorizontal = reader.ReadBoolean(),
                DepthZ = reader.ReadSingle(),
                SpawnDepthZ = reader.ReadSingle(),
                SpeedZPerTick = reader.ReadSingle(),
                Seed = reader.ReadSingle(),
                ColorKind = reader.ReadByte(),
                PlaneFlash = 0f,
                PlaneCuePlayed = false
            };
        }

        int sCount = Math.Min(MaxPhase2ConstellStars, (int)reader.ReadUInt16());
        _p2ConstellStarCount = sCount;
        for (int i = 0; i < sCount; i++)
        {
            _p2ConstellStars[i] = new AbyssConstellStar
            {
                AnchorWorld = reader.ReadVector2(),
                LocalXY = reader.ReadVector2(),
                DepthZ = reader.ReadSingle(),
                SpawnDepthZ = reader.ReadSingle(),
                SpeedZPerTick = reader.ReadSingle(),
                Seed = reader.ReadSingle(),
                ColorKind = reader.ReadByte(),
                PlaneFlash = 0f,
                PlaneCuePlayed = false
            };
        }

        int eCount = Math.Min(MaxPhase2ConstellEdges, (int)reader.ReadUInt16());
        _p2ConstellEdgeCount = eCount;
        for (int i = 0; i < eCount; i++)
        {
            _p2ConstellEdges[i] = new AbyssConstellEdge
            {
                StarA = reader.ReadInt16(),
                StarB = reader.ReadInt16(),
                Seed = reader.ReadSingle(),
                ColorKind = reader.ReadByte(),
                IsLongitudinal = reader.ReadBoolean()
            };
        }

        ReadPhase2DuelSync(reader);
        ReadPhase2CorridorSync(reader);
    }

    internal void DebugStartPhase2Fall(Player target, bool startAtConstellations = false)
    {
        ResetPhase2AbyssState(enteringPhase2: true);
        _p2AbyssFade = 1f;
        _p2OpeningBallisticTicks = 0;
        BeginPhase2AbyssalFallAttack(target);

        if (startAtConstellations)
        {
            _p2BlackHoleScale = 0.84f;
            EnterPhase2ConstellationsSubphase(target);
        }

        NPC.netUpdate = true;
    }

    internal void DebugStartPhase2Starfall(Player target, bool startAtTornado = false)
    {
        ResetPhase2AbyssState(enteringPhase2: true);
        _p2AbyssFade = 1f;
        _p2OpeningBallisticTicks = 0;
        BeginPhase2StarfallTornadoAttack(target);

        if (startAtTornado)
        {
            _p2StarfallTimer = Phase2StarfallTornadoTick;
            _p2TornadoCenter = target.Center;
            _p2BlackHoleScale = 0.96f;
            _p2TiltAngleCurrent = -0.34f;
            _p2ShootingStarCount = 0;
            NPC.damage = Balance.BaseContactDamage;
            _p2AggressiveHoverCooldown = 14;
            SetAnimState(MinaAnimState.Hover, forceRestart: true);
            TriggerPhase2TornadoTransitionVfx(target);
            SpawnInitialSideViewTornadoWall(_p2TornadoCenter);
        }

        NPC.netUpdate = true;
    }

    internal void DebugStartPhase2StarfallSubstage(Player target, bool startAtWashingMachine, bool startAtFinaleRain)
    {
        ResetPhase2AbyssState(enteringPhase2: true);
        _p2AbyssFade = 1f;
        _p2OpeningBallisticTicks = 0;
        BeginPhase2StarfallTornadoAttack(target);

        if (startAtWashingMachine)
        {
            _p2StarfallTimer = Phase2StarfallFlipTick - 6;
            _p2TiltAngleCurrent = -0.195f;
        }
        else if (startAtFinaleRain)
        {
            _p2StarfallTimer = Phase2StarfallTornadoEndTick;
            _p2TiltAngleCurrent = -0.34f;
            _p2ArcBendCurrent = 0.86f;
            _p2SwirlAngleCurrent = -0.22f;
            _p2TornadoVisual01 = 1f;
            _p2ShootingStarCount = 0;
            CancelActivePhase2DuelMovesForMeditation();
            NPC.damage = 0;
            SetAnimState(MinaAnimState.Meditation, forceRestart: true);
        }

        NPC.netUpdate = true;
    }

    private void EnterPhase2ConstellationsSubphase(Player target)
    {
        CancelActivePhase2DuelMovesForMeditation();
        ResetAttackTransientState();
        _p2SecondStrikeChainPending = false;
        _palmAge = 0;
        NPC.damage = 0;
        SetAnimState(MinaAnimState.Meditation, forceRestart: true);
        SetMinaStarForm(true, NPC.Center);

        _p2FallAttackTimer = Phase2ConstellStartTicks;
        _p2FallSpeed01 = Math.Max(_p2FallSpeed01, 1.05f);
        _p2ForwardTwistFactor = 0f;
        _p2WebSurgeActive = false;
        _p2WebBreathScale = 1.0f;
        _p2WebClockFreezeTicks = 0;
        _p2WebSnapAngleRemaining = 0f;
        _p2WebSnapGlint = 0f;
        _p2NextWebClockSnapTick = Phase2ConstellClockActTick;
        _p2WeaveTetherCount = 0;
        _p2BlackHoleCenterBlend = 0f;
        // Возвращаем Гаргантюа строго в её изначальное положение в правом верхнем углу перед паутиной!
        _p2BlackHoleAnchorWorld = target.Center;
        _p2BgDriftOffset = Vector2.Zero;
        _p2BgDriftVel = Vector2.Zero;
        ClearPrevWebRings();

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            _p2SpaceRollDir = Main.rand.NextBool() ? 1f : -1f;
            SpawnFullScreen3DWebSlice(target, baseZOverride: 3.15f);
            SpawnFullScreen3DWebSlice(target, baseZOverride: 4.18f);
            _p2NextConstellTick = Phase2ConstellStartTicks + 52;
            NPC.netUpdate = true;
        }

        TriggerPhase2ConstellationsEntryVfx(target);
    }

    private void BeginPhase2StarfallTornadoAttack(Player target)
    {
        _p2FallAttackActive = false;
        _p2LaserCount = 0;
        _p2ConstellStarCount = 0;
        _p2ConstellEdgeCount = 0;
        _p2ShootingStarCount = 0;
        ClearPrevWebRings();

        SetMinaStarForm(false, NPC.Center);
        CancelActivePhase2DuelMovesForMeditation();
        ResetAttackTransientState();
        _p2CorridorAttackActive = false;
        _p2CorridorLayerCount = 0;

        _p2StarfallAttackActive = true;
        _p2StarfallTimer = 0;
        _p2StarfallSnapFreezeTicks = 0;
        _p2TornadoCenter = target.Center;
        // На фазе падающих звёзд (0..10 с) Мина НЕ атакует — спокойно парит в медитации!
        _p2AggressiveHoverCooldown = 12;
        NPC.damage = 0;
        SetAnimState(MinaAnimState.Meditation, forceRestart: true);

        // Сразу заполняем все 5 слоёв глубины звёздами справа сверху, чтобы сцена ожила с 1-го кадра!
        for (int k = 0; k < 24; k++)
            SpawnTiltedShootingStar(target, tiltLeft: true, prefillSpread: true);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 0.90f, Pitch = 0.20f }, target.Center);
            SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.85f, Pitch = 0.32f }, target.Center);
            PulseCamera(target.Center, new Vector2(-1f, 0.35f), 14f, 16f, 16);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 212, 132), 0.22f, 2, 16, target.Center);
        }

        NPC.netUpdate = true;
    }

    /// <summary>
    /// Вспышка-щелчок на 5-й секунде: 4 тика короткого зависания, яркий оптический щелчок
    /// и резкий синхронный перелом курса ВСЕХ звёзд направо-вниз!
    /// </summary>
    private void TriggerPhase2StarfallFlipSnap(Player target)
    {
        _p2StarfallSnapFreezeTicks = 4;

        _p2TiltAngleCurrent = 0.22f; // Старт «стиральной машинки» — отсюда экран продолжает безостановочно крутиться!

        for (int i = 0; i < _p2ShootingStarCount; i++)
        {
            ref AbyssShootingStar st = ref _p2ShootingStars[i];
            if (st.IsTornadoOrbit) continue;
            float spd = st.IsDamagingStar
                ? Math.Clamp(st.Velocity.Length(), 14.5f, 19.8f)
                : Math.Max(19f, st.Velocity.Length()) * 1.12f;
            float newAng = 0.62f + Main.rand.NextFloat(-0.10f, 0.10f);
            st.Velocity = newAng.ToRotationVector2() * spd;
            st.CurveAngularVel = 0.0065f;
            st.MaxAge = Math.Max(st.MaxAge, st.Age + 65);
        }

        for (int k = 0; k < 16; k++)
            SpawnTiltedShootingStar(target, tiltLeft: false, prefillSpread: false, washingAngleOffset: 0.22f, curveVel: 0.006f);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Tink with { Volume = 0.95f, Pitch = 0.72f }, target.Center);
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.02f, Pitch = 0.22f }, target.Center);
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.92f, Pitch = 0.42f }, target.Center);
            PulseCamera(target.Center, new Vector2(1f, 0.35f), 18f, 20f, 18);

            // Резкая вспышка-щелчок!
            ScreenPostProcessSystem.RequestSoftScreenFlash(Color.White, 0.46f, 1, 13, target.Center);
            ScreenPostProcessSystem.TriggerDuotoneFlicker(Color.Black, Color.White, durationTicks: 4, pulsePeriod: 4, threshold: 0.16f);
            ScreenPostProcessSystem.TriggerFisheye(target.Center, -0.38f, 1.04f, 0.18f);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 34, 12f, 38f,
                new Color(102, 228, 255), Color.White, lengthScale: 1.35f);
        }
    }

    private void TriggerPhase2TornadoTransitionVfx(Player target)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.12f, Pitch = -0.10f }, target.Center);
        SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.05f, Pitch = 0.22f }, target.Center);
        SoundEngine.PlaySound(SoundID.Item122 with { Volume = 1.0f, Pitch = 0.38f }, target.Center);
        PulseCamera(target.Center, new Vector2(-1f, -0.3f), 20f, 18f, 22);

        ScreenPostProcessSystem.RequestSoftScreenFlash(Color.White, 0.56f, 1, 20, target.Center);
        ScreenPostProcessSystem.TriggerDuotoneFlicker(Color.Black, Color.White, durationTicks: 6, pulsePeriod: 4, threshold: 0.16f);
        ScreenPostProcessSystem.TriggerFisheye(target.Center, -0.52f, 1.06f, 0.14f);
        ScreenPostProcessSystem.TriggerPixelSort(target.Center, 0.95f, MathHelper.Pi, 0.14f, 0.26f, 0.18f);
        EffectDrawing.SpawnParallaxNeedleWave(target.Center, 44, 12f, 46f,
            new Color(255, 204, 108), new Color(112, 232, 255), lengthScale: 1.48f);
    }

    private void TriggerPhase2FinalSixSecondSurge(Player target)
    {
        _p2WebSurgeActive = true;
        _p2SpaceRollDir = -_p2SpaceRollDir;
        // Держим Гаргантюа строго в её изначальном правом верхнем углу (не перекрывает центр паутины!)
        _p2BlackHoleCenterBlend = 0f;
        _p2BlackHoleAnchorWorld = target.Center;
        _p2BgDriftOffset = Vector2.Zero;

        for (int i = 0; i < _p2ConstellStarCount; i++)
            _p2ConstellStars[i].SpeedZPerTick *= 1.30f;

        if (!Main.dedServ)
        {
            ScreenPostProcessSystem.TriggerFisheye(target.Center, -0.48f, 1.04f, 0.14f);
            ScreenPostProcessSystem.TriggerEdgeDepth(target.Center, strength: 2.35f, radius: 0.72f, decay: 0.14f);
            ScreenPostProcessSystem.TriggerPixelSort(target.Center, 1.0f, 0f, 0.12f, 0.28f, 0.18f);

            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.05f, Pitch = -0.15f }, target.Center);
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.96f, Pitch = 0.32f }, target.Center);
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 0.92f, Pitch = 0.18f }, target.Center);
            PulseCamera(target.Center, Vector2.UnitX * _p2SpaceRollDir, 18f, 18f, 20);
        }

        if (Main.netMode != NetmodeID.MultiplayerClient)
            NPC.netUpdate = true;
    }

    private Vector2 GetConstellStarWorldAtZ1(in AbyssConstellStar star)
    {
        float depthTravel = Math.Max(0f, star.SpawnDepthZ - star.DepthZ);
        float forwardScrew = _p2ForwardTwistFactor * depthTravel * _p2SpaceRollDir;
        return star.AnchorWorld + (star.LocalXY * _p2WebBreathScale).RotatedBy(_p2SpaceRollAngle + forwardScrew);
    }

    private void TickPhase2AbyssRuntime(Player target)
    {
        bool inPhase2 = _state == BossPhaseState.Phase2_UnboundArcana;
        if (inPhase2 && _p2BlackHoleAnchorWorld == Vector2.Zero && target.active)
            _p2BlackHoleAnchorWorld = target.Center;
        float targetFade = inPhase2 ? 1f : 0f;
        _p2AbyssFade = MathHelper.Lerp(_p2AbyssFade, targetFade, inPhase2 ? 0.09f : 0.08f);
        if (_p2AbyssFade < 0.004f && !inPhase2)
            _p2AbyssFade = 0f;

        if (_p2LocalLaserHitCooldown > 0)
            _p2LocalLaserHitCooldown--;
        if (_p2LocalStarGrazeCooldown > 0)
            _p2LocalStarGrazeCooldown--;

        float targetFallSpeed = 0f;
        float targetRollVel = 0f;
        float targetForwardTwist = 0f;
        Vector2 targetBgDriftVel = Vector2.Zero;

        float targetBhScale = 0.78f;
        float targetBhTilt = -0.44f;

        float targetTilt = 0f;
        float targetArcBend = 0f;
        float targetSwirl = 0f;
        float targetTornadoVis = 0f;

        if (inPhase2 && _p2FallAttackActive)
        {
            if (_p2FallAttackTimer >= Phase2ConstellStartTicks)
            {
                // Во время 3D-паутины мягко держим якорь Гаргантюа на игроке и сдержанный размер,
                // чтобы она всегда оставалась на своём изначальном месте в правом верхнем углу и не залезала в центр!
                _p2BlackHoleAnchorWorld = Vector2.Lerp(_p2BlackHoleAnchorWorld, target.Center, 0.08f);
                _p2BgDriftOffset = Vector2.Lerp(_p2BgDriftOffset, Vector2.Zero, 0.12f);
                targetBhScale = _p2WebSurgeActive ? 0.86f : 0.90f;
                targetBhTilt = -0.44f + _p2SpaceRollAngle * 0.08f;
            }
            else
            {
                float overallFallP = Math.Clamp(_p2FallAttackTimer / (float)Phase2ConstellStartTicks, 0f, 1f);
                targetBhScale = MathHelper.Lerp(0.78f, 0.94f, overallFallP);
                targetBhTilt = -0.44f + _p2SpaceRollAngle * 0.12f;
            }

            if (_p2FallAttackTimer < Phase2FallRampInTicks)
            {
                float r = _p2FallAttackTimer / (float)Phase2FallRampInTicks;
                targetFallSpeed = MathHelper.SmoothStep(0f, 1.0f, r);
            }
            else if (_p2FallAttackTimer > Phase2ConstellStopSpawnTicks)
            {
                float r = (_p2FallAttackTimer - Phase2ConstellStopSpawnTicks) / (float)Math.Max(1, Phase2FallAttackDurationTicks - Phase2ConstellStopSpawnTicks);
                float endEnv = MathHelper.SmoothStep(1f, 0f, Math.Clamp(r, 0f, 1f));
                targetFallSpeed = 1.44f * endEnv;
                targetRollVel = _p2SpaceRollDir * 0.0060f * endEnv;
                targetForwardTwist = 0.43f * endEnv;
            }
            else if (_p2FallAttackTimer >= Phase2ConstellSurgeTick)
            {
                // АКТ 3 (9.5..15.5 с): Дуотон-кульминация + штопор (без качки tilt/rotZoom — идеально ровное падение!)
                float sProg = (_p2FallAttackTimer - Phase2ConstellSurgeTick) / (float)Math.Max(1, Phase2ConstellStopSpawnTicks - Phase2ConstellSurgeTick);
                targetFallSpeed = MathHelper.Lerp(1.34f, 1.46f, Math.Clamp(sProg, 0f, 1f));
                targetRollVel = _p2SpaceRollDir * MathHelper.Lerp(0.0054f, 0.0062f, Math.Clamp(sProg, 0f, 1f));
                targetForwardTwist = MathHelper.Lerp(0.30f, 0.44f, Math.Clamp(sProg, 0f, 1f));
            }
            else if (_p2FallAttackTimer >= Phase2ConstellClockActTick)
            {
                // АКТ 2 (5.0..9.5 с): Щелчки астрономических часов (медленный дрейф между резкими 38° доворотами!)
                float kProg = (_p2FallAttackTimer - Phase2ConstellClockActTick) / (float)Math.Max(1, Phase2ConstellSurgeTick - Phase2ConstellClockActTick);
                targetFallSpeed = MathHelper.Lerp(1.08f, 1.18f, Math.Clamp(kProg, 0f, 1f));
                targetRollVel = _p2SpaceRollDir * 0.0020f;
                targetForwardTwist = MathHelper.Lerp(0.06f, 0.16f, Math.Clamp(kProg, 0f, 1f));
            }
            else if (_p2FallAttackTimer >= Phase2ConstellStartTicks)
            {
                // АКТ 1 (0..5.0 с): Раскрытие витражной розы — плавное вращение + дыхание радиуса!
                float a1Prog = (_p2FallAttackTimer - Phase2ConstellStartTicks) / (float)Math.Max(1, Phase2ConstellClockActTick - Phase2ConstellStartTicks);
                targetFallSpeed = MathHelper.Lerp(1.02f, 1.10f, Math.Clamp(a1Prog, 0f, 1f));
                targetRollVel = _p2SpaceRollDir * MathHelper.Lerp(0.0040f, 0.0048f, Math.Clamp(a1Prog, 0f, 1f));
                targetForwardTwist = 0f;
            }
            else
            {
                float lProg = (_p2FallAttackTimer - Phase2FallRampInTicks) / (float)Math.Max(1, Phase2ConstellStartTicks - Phase2FallRampInTicks);
                targetFallSpeed = MathHelper.Lerp(0.95f, 1.16f, Math.Clamp(lProg, 0f, 1f));
            }

            // ЦВЕТОВАЯ ДРАМАТУРГИЯ ФИНАЛА 3D-ПАУТИНЫ (1470..1826):
            // 1) Сразу резкий полный КРАСНЫЙ + ЧЁРНЫЙ (1470..1645)
            // 2) Резкая ИНВЕРСИЯ: красное <-> чёрное (1645..1810)
            // 3) В конце паутины: мгновенный ЧЁРНЫЙ + БЕЛЫЙ (1810..1826) -> обычный цветокор!
            if (!Main.dedServ)
            {
                if (_p2FallAttackTimer >= Phase2ConstellSurgeTick && _p2FallAttackTimer < Phase2ConstellInvertTick)
                {
                    ScreenPostProcessSystem.RequestSustainedDuotone(
                        bgColor: Color.Black,
                        fgColor: new Color(244, 16, 46),
                        intensity: 1.0f,
                        shadowFloor: 0.14f,
                        highlightCeil: 0.56f,
                        edgeAccent: 0.44f,
                        snapIn: true
                    );
                }
                else if (_p2FallAttackTimer >= Phase2ConstellInvertTick && _p2FallAttackTimer < Phase2ConstellBwExitTick)
                {
                    ScreenPostProcessSystem.RequestSustainedDuotone(
                        bgColor: new Color(224, 14, 42),
                        fgColor: Color.Black,
                        intensity: 1.0f,
                        shadowFloor: 0.14f,
                        highlightCeil: 0.56f,
                        edgeAccent: 0.44f,
                        snapIn: true
                    );
                }
                else if (_p2FallAttackTimer >= Phase2ConstellBwExitTick && _p2FallAttackTimer < Phase2ConstellColorRestoreTick)
                {
                    ScreenPostProcessSystem.RequestSustainedDuotone(
                        bgColor: Color.Black,
                        fgColor: Color.White,
                        intensity: 1.0f,
                        shadowFloor: 0.16f,
                        highlightCeil: 0.58f,
                        edgeAccent: 0.42f,
                        snapIn: true
                    );
                }
            }
        }
        else if (inPhase2 && _p2CorridorAttackActive)
        {
            // ГИПЕРСКОРОСТНОЕ ПАДЕНИЕ СКВОЗЬ СОТНИ ЛАЗЕРОВ КОРИДОРА!
            float cProg = Math.Clamp(_p2CorridorTimer / (float)Phase2CorridorDurationTicks, 0f, 1f);
            float rampIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(_p2CorridorTimer / 24f, 0f, 1f));
            float rampOut = _p2CorridorTimer > Phase2CorridorStopSpawnTicks
                ? MathHelper.SmoothStep(1f, 0f, Math.Clamp((_p2CorridorTimer - Phase2CorridorStopSpawnTicks) / (float)(Phase2CorridorDurationTicks - Phase2CorridorStopSpawnTicks), 0f, 1f))
                : 1f;
            float env = rampIn * rampOut;
            targetFallSpeed = MathHelper.Lerp(1.36f, 1.50f, cProg) * env;
            targetBhScale = MathHelper.Lerp(1.06f, 0.84f, cProg);
            targetBhTilt = -0.44f + MathF.Sin(_p2CorridorAngle) * 0.14f;
        }
        else if (inPhase2 && _p2StarfallAttackActive)
        {
            if (_p2StarfallTimer < Phase2StarfallFlipTick)
            {
                // 0..5 с: наклон экрана ВЛЕВО + звёзды падают ВЛЕВО-ВНИЗ (красные дамажат, белые на фоне!)
                float r = MathHelper.SmoothStep(0f, 1f, Math.Clamp(_p2StarfallTimer / 26f, 0f, 1f));
                targetTilt = -0.195f * r;
                targetFallSpeed = 0.26f * r;
                targetBgDriftVel = new Vector2(-13.5f, 9.6f) * r;
                targetBhScale = MathHelper.Lerp(0.80f, 0.92f, _p2StarfallTimer / (float)Phase2StarfallFlipTick);
                targetBhTilt = -0.44f - 0.18f * r;
            }
            else if (_p2StarfallTimer < Phase2StarfallTornadoTick)
            {
                // 5..10 с («СТИРАЛЬНАЯ МАШИНКА»): экран НЕ останавливается — плавно и всё быстрее
                // прокручивается на полный оборот (~340°), органично выходя прямо в угол восходящего вихря!
                float p = (_p2StarfallTimer - Phase2StarfallFlipTick) / (float)(Phase2StarfallTornadoTick - Phase2StarfallFlipTick);
                float washSpinVel = MathHelper.Lerp(0.0082f, 0.0325f, MathF.Pow(p, 1.25f));
                _p2TiltAngleCurrent += washSpinVel;
                targetTilt = _p2TiltAngleCurrent;

                targetArcBend = MathHelper.SmoothStep(0f, 0.36f, p);
                targetSwirl = -0.10f * p;
                targetFallSpeed = MathHelper.Lerp(0.30f, 0.20f, p);
                Vector2 driftDir = (0.62f + _p2TiltAngleCurrent).ToRotationVector2();
                targetBgDriftVel = driftDir * MathHelper.Lerp(15.5f, 20.0f, p);
                targetBhScale = MathHelper.Lerp(0.92f, 1.02f, p);
                targetBhTilt = -0.44f + MathF.Sin(_p2TiltAngleCurrent) * 0.26f;
            }
            else if (_p2StarfallTimer < Phase2StarfallTornadoEndTick)
            {
                // 10..17 с (7.0 с): ВОСХОДЯЩИЙ БЕЛЫЙ ВИХРЬ!
                // Экран наклоняется так, чтобы белые звёзды улетали ВВЕРХ с лёгким закрутом; Мина — главная опасность!
                float tProg = (_p2StarfallTimer - Phase2StarfallTornadoTick) / (float)(Phase2StarfallTornadoEndTick - Phase2StarfallTornadoTick);
                float ramp = MathHelper.SmoothStep(0f, 1f, Math.Clamp((_p2StarfallTimer - Phase2StarfallTornadoTick) / 22f, 0f, 1f));

                targetTilt = -0.34f * ramp;
                targetArcBend = 0.86f * ramp;
                targetSwirl = -0.22f * ramp;
                targetFallSpeed = 0.14f * ramp;
                targetBgDriftVel = new Vector2(-12.5f * (1f + 0.16f * tProg), -16.5f * (1f + 0.18f * tProg)) * ramp;
                targetTornadoVis = ramp;
                targetBhScale = MathHelper.Lerp(1.02f, 1.14f, tProg);
                targetBhTilt = -0.34f + 0.07f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.5f);
            }
            else if (_p2StarfallTimer < Phase2StarfallRainStartTick)
            {
                // 17..18 с (1.0 с затишья): Мина перестала атаковать, экран плавно выравнивается!
                float pPause = (_p2StarfallTimer - Phase2StarfallTornadoEndTick) / (float)(Phase2StarfallRainStartTick - Phase2StarfallTornadoEndTick);
                float env = MathHelper.SmoothStep(1f, 0f, Math.Clamp(pPause * 1.15f, 0f, 1f));
                targetTilt = -0.34f * env;
                targetArcBend = 0.86f * env;
                targetSwirl = -0.22f * env;
                targetFallSpeed = 0.06f * env;
                targetBgDriftVel = new Vector2(-10f, -14f) * env;
                targetTornadoVis = env;
                targetBhScale = MathHelper.Lerp(0.92f, 1.14f, env);
                targetBhTilt = -0.44f;
            }
            else
            {
                // 18..25.25 с: ХАОТИЧНЫЙ ЗВЁЗДНЫЙ ЛИВЕНЬ СВЕРХУ (огромная глубина белых + много красных!)
                float rProg = (_p2StarfallTimer - Phase2StarfallRainStartTick) / (float)Math.Max(1, Phase2StarfallTotalTicks - Phase2StarfallRainStartTick);
                float rainEnv = _p2StarfallTimer < Phase2StarfallRainEndTick
                    ? MathHelper.SmoothStep(0f, 1f, Math.Clamp((_p2StarfallTimer - Phase2StarfallRainStartTick) / 18f, 0f, 1f))
                    : MathHelper.SmoothStep(1f, 0f, Math.Clamp((_p2StarfallTimer - Phase2StarfallRainEndTick) / (float)(Phase2StarfallTotalTicks - Phase2StarfallRainEndTick), 0f, 1f));
                targetTilt = 0f;
                targetArcBend = 0f;
                targetSwirl = 0f;
                targetFallSpeed = 0.34f * rainEnv;
                targetBgDriftVel = new Vector2(0f, 18.5f) * rainEnv;
                targetTornadoVis = 0f;
                targetBhScale = MathHelper.Lerp(0.92f, 0.80f, rProg);
                targetBhTilt = -0.44f;
            }
        }
        else if (inPhase2)
        {
            float hpSpent = 1f - Math.Clamp(NPC.life / (float)Math.Max(1, NPC.lifeMax), 0f, 1f);
            targetBhScale = MathHelper.Lerp(0.76f, 0.96f, hpSpent);
            targetBhTilt = -0.44f + 0.04f * MathF.Sin(Main.GlobalTimeWrappedHourly * 0.65f);
        }

        _p2BlackHoleCenterBlend = 0f;
        _p2BlackHoleScale = MathHelper.Lerp(_p2BlackHoleScale, targetBhScale, 0.06f);
        _p2BlackHoleTilt = MathHelper.Lerp(_p2BlackHoleTilt, targetBhTilt, _p2StarfallAttackActive ? 0.14f : 0.05f);

        bool isWashingMachine = inPhase2 && _p2StarfallAttackActive &&
            _p2StarfallTimer >= Phase2StarfallFlipTick && _p2StarfallTimer < Phase2StarfallTornadoTick;
        if (!isWashingMachine)
        {
            float tiltLerp = (_p2StarfallAttackActive && _p2StarfallTimer >= Phase2StarfallFlipTick && _p2StarfallTimer < Phase2StarfallFlipTick + 26)
                ? 0.26f
                : 0.12f;
            _p2TiltAngleCurrent = MathHelper.Lerp(_p2TiltAngleCurrent, targetTilt, tiltLerp);
        }
        _p2ArcBendCurrent = MathHelper.Lerp(_p2ArcBendCurrent, targetArcBend, 0.12f);
        _p2SwirlAngleCurrent = MathHelper.Lerp(_p2SwirlAngleCurrent, targetSwirl, 0.12f);
        _p2TornadoVisual01 = MathHelper.Lerp(_p2TornadoVisual01, targetTornadoVis, 0.12f);

        // Обновляем 2D-скорость и смещение фона (во время 4-тикового щелчка фон тоже на мгновение замирает!)
        if (_p2StarfallSnapFreezeTicks <= 0)
        {
            _p2BgDriftVel = Vector2.Lerp(_p2BgDriftVel, targetBgDriftVel, _p2StarfallAttackActive ? 0.18f : 0.08f);
            _p2BgDriftOffset += _p2BgDriftVel;
        }

        _p2FallSpeed01 = MathHelper.Lerp(_p2FallSpeed01, targetFallSpeed, targetFallSpeed > _p2FallSpeed01 ? 0.14f : 0.06f);
        if (_p2FallSpeed01 < 0.002f && targetFallSpeed <= 0f)
            _p2FallSpeed01 = 0f;

        _p2SpaceRollVelocity = MathHelper.Lerp(_p2SpaceRollVelocity, targetRollVel, _p2WebSurgeActive ? 0.085f : 0.048f);
        if (MathF.Abs(_p2SpaceRollVelocity) < 0.00005f && MathF.Abs(targetRollVel) <= 0.00001f)
            _p2SpaceRollVelocity = 0f;

        _p2ForwardTwistFactor = MathHelper.Lerp(_p2ForwardTwistFactor, targetForwardTwist, targetForwardTwist > _p2ForwardTwistFactor ? 0.10f : 0.06f);
        if (_p2ForwardTwistFactor < 0.002f && targetForwardTwist <= 0f)
            _p2ForwardTwistFactor = 0f;

        if (_p2StarfallAttackActive)
        {
            if (isWashingMachine)
            {
                _p2SpaceRollAngle = MathHelper.WrapAngle(_p2TiltAngleCurrent);
            }
            else
            {
                float bgTargetTilt = _p2StarfallTimer < Phase2StarfallFlipTick
                    ? _p2TiltAngleCurrent * 1.35f
                    : _p2TiltAngleCurrent * 0.85f;
                _p2SpaceRollAngle = MathHelper.Lerp(_p2SpaceRollAngle, bgTargetTilt, 0.16f);
            }
        }
        else
        {
            float snapDelta = 0f;
            if (_p2WebClockFreezeTicks > 0)
            {
                _p2WebClockFreezeTicks--;
            }
            else if (MathF.Abs(_p2WebSnapAngleRemaining) > 0.001f)
            {
                snapDelta = _p2WebSnapAngleRemaining * 0.28f;
                if (MathF.Abs(snapDelta) < 0.004f) snapDelta = _p2WebSnapAngleRemaining;
                _p2WebSnapAngleRemaining -= snapDelta;
            }

            float rollStep = _p2WebClockFreezeTicks > 0 ? 0f : (_p2SpaceRollVelocity + snapDelta);
            _p2SpaceRollAngle = MathHelper.WrapAngle(_p2SpaceRollAngle + rollStep);
        }

        // Дыхание витражной розы строго в Акте 1 (в Акте 2–3 радиус стабильный 1.0 — никаких подёргиваний вперёд-назад!)
        float targetBreath = 1.0f;
        if (IsPhase2ConstellationsActive && _p2FallAttackTimer < Phase2ConstellClockActTick)
        {
            float webAge = _p2FallAttackTimer - Phase2ConstellStartTicks;
            targetBreath = 1.0f + 0.105f * MathF.Sin(webAge * 0.056f);
        }
        _p2WebBreathScale = MathHelper.Lerp(_p2WebBreathScale, targetBreath, 0.10f);
        if (_p2WebSnapGlint > 0f)
            _p2WebSnapGlint = Math.Max(0f, _p2WebSnapGlint - 0.065f);

        float zAdvance;
        if (inPhase2 && _p2CorridorAttackActive)
        {
            // Синхронизируем скорость пролёта 8-слойного пространства ровно со скоростью скоростных белых лазеров!
            float cProg = Math.Clamp(_p2CorridorTimer / (float)Phase2CorridorStopSpawnTicks, 0f, 1f);
            float corrEnv = Math.Clamp(_p2FallSpeed01 / 1.36f, 0f, 1.15f);
            zAdvance = MathHelper.Lerp(CorridorBaseSpeedZ, CorridorBaseSpeedZ * 1.18f, cProg) * corrEnv;
        }
        else
        {
            zAdvance = _p2FallSpeed01 > 0.005f
                ? (0.0315f * _p2FallSpeed01)
                : 0.0012f;
        }
        if (_p2AbyssZRecoilVel > 0.0005f)
        {
            zAdvance -= _p2AbyssZRecoilVel;
            _p2AbyssZRecoilVel *= 0.84f;
        }
        else
        {
            _p2AbyssZRecoilVel = 0f;
        }
        if (_p2AbyssFade > 0.01f)
        {
            _p2FallOffsetZ = (_p2FallOffsetZ + zAdvance) % EffectDrawing.Phase2AbyssZSpan;
            if (_p2FallOffsetZ < 0f) _p2FallOffsetZ += EffectDrawing.Phase2AbyssZSpan;
        }

        // Постобработка наклона экрана, «стиральной машинки» и восходящего вихря (ScreenTiltVortex.fxb)
        float wrappedTiltAbs = MathF.Abs(MathHelper.WrapAngle(_p2TiltAngleCurrent));
        float tiltVortexMag = isWashingMachine
            ? 1.0f
            : Math.Max(wrappedTiltAbs / 0.16f, Math.Max(_p2ArcBendCurrent, MathF.Abs(_p2SwirlAngleCurrent) / 0.25f));
        if (inPhase2 && tiltVortexMag > 0.01f && !Main.dedServ && Main.LocalPlayer is { active: true } lpTv)
        {
            // Точный периодический зум под любой угол 0..360° (на 90°/270° полностью закрывает все 4 угла без растяжек!)
            float absSin = MathF.Abs(MathF.Sin(_p2TiltAngleCurrent));
            float absCos = MathF.Abs(MathF.Cos(_p2TiltAngleCurrent));
            float screenAspect = Math.Clamp(Main.screenWidth / (float)Math.Max(1, Main.screenHeight), 1.0f, 1.92f);
            float rotZoom = Math.Max(1.0f, absCos + absSin * screenAspect);
            float zoomNeeded = rotZoom + _p2ArcBendCurrent * 0.16f;

            ScreenPostProcessSystem.RequestScreenTiltVortex(
                intensity: Math.Clamp(tiltVortexMag * 1.25f, 0f, 1f),
                tiltAngleRad: _p2TiltAngleCurrent,
                arcBend: _p2ArcBendCurrent,
                swirlAngleRad: _p2SwirlAngleCurrent,
                zoom: Math.Clamp(zoomNeeded, 1.04f, 2.16f),
                chroma: 0.16f + 0.34f * _p2TornadoVisual01 + (isWashingMachine ? 0.14f : 0f)
            );

            if (_p2TornadoVisual01 > 0.05f)
                ScreenPostProcessSystem.TriggerEdgeDepth(lpTv.Center, strength: 1.45f * _p2TornadoVisual01, radius: 0.78f, decay: 0.16f);
        }
        else if (inPhase2 && _p2FallSpeed01 > 0.03f && !Main.dedServ && Main.LocalPlayer is { active: true } lp)
        {
            float fallNorm = Math.Clamp(_p2FallSpeed01, 0f, 1.50f);
            float breath = 0.90f + 0.10f * MathF.Sin(Main.GlobalTimeWrappedHourly * (_p2WebSurgeActive ? 11.5f : 8.2f));
            float surgeBoost = _p2WebSurgeActive ? 0.34f : 0f;
            float edgeStrength = (MathHelper.Lerp(0.40f, 1.96f, Math.Min(1f, fallNorm)) + surgeBoost) * breath;
            float edgeRadius = MathHelper.Lerp(1.08f, _p2WebSurgeActive ? 0.70f : 0.75f, Math.Min(1f, fallNorm));
            ScreenPostProcessSystem.TriggerEdgeDepth(lp.Center, strength: edgeStrength, radius: edgeRadius, decay: 0.16f);
            ScreenPostProcessSystem.TriggerFisheye(lp.Center, strength: -(0.28f + 0.09f * surgeBoost) * Math.Min(1.25f, fallNorm), radius: 1.00f, decay: 0.16f);
        }

        // Обновление Z-лазеров
        for (int i = _p2LaserCount - 1; i >= 0; i--)
        {
            ref AbyssDepthLaser laser = ref _p2Lasers[i];
            float prevZ = laser.DepthZ;
            laser.DepthZ -= laser.SpeedZPerTick;

            if (laser.PlaneFlash > 0f)
                laser.PlaneFlash = Math.Max(0f, laser.PlaneFlash - 0.10f);

            if (!laser.PlaneCuePlayed && prevZ > 1.0f && laser.DepthZ <= 1.0f)
            {
                laser.PlaneCuePlayed = true;
                laser.PlaneFlash = 1.0f;
                if (!Main.dedServ)
                    PlayDepthLaserPlaneSliceCue(in laser);
            }

            if (laser.DepthZ >= DepthLaserActiveZMin && laser.DepthZ <= DepthLaserActiveZMax)
            {
                if (!Main.dedServ && Main.LocalPlayer is { active: true, dead: false } localP)
                    CheckLocalPositionalDepthLaserHit(localP, in laser);
            }

            if (laser.DepthZ <= DepthLaserDespawnZ)
            {
                for (int j = i + 1; j < _p2LaserCount; j++)
                    _p2Lasers[j - 1] = _p2Lasers[j];
                _p2LaserCount--;
            }
        }

        TickPhase2Constellations3D();
        TickPhase2ShootingStars(target);
        TickPhase2CorridorLayersRuntime(target);
        TickPhase2DuelRuntime(target);
    }

    // =========================================================================
    // ATTACK 2 ENGINE: 5-LAYER 3D STARFALL + FLASH-SNAP + SIDE-VIEW 3D TORNADO
    // =========================================================================

    private void SpawnTiltedShootingStar(
        Player target,
        bool tiltLeft,
        bool prefillSpread = false,
        float washingAngleOffset = 0f,
        float curveVel = 0f)
    {
        if (_p2ShootingStarCount >= MaxPhase2ShootingStars)
            return;

        // СТРОГОЕ ЦВЕТОВОЕ ПРАВИЛО:
        // - Звёзды на глубине игрока (z = 1.00, дамажат!) — ИСКЛЮЧИТЕЛЬНО КРАСНЫЕ (ColorKind = 5)!
        // - Все фоновые и переднеплановые звёзды (не дамажат!) — ИСКЛЮЧИТЕЛЬНО БЕЛЫЕ (ColorKind = 4)!
        bool isDamaging = Main.rand.NextFloat() < 0.34f;
        float startZ;
        if (isDamaging)
        {
            startZ = 1.00f;
        }
        else
        {
            int parallaxTier = Main.rand.Next(5);
            startZ = parallaxTier switch
            {
                0 => Main.rand.NextFloat(2.90f, 3.85f),
                1 => Main.rand.NextFloat(2.05f, 2.75f),
                2 => Main.rand.NextFloat(1.38f, 1.88f),
                3 => Main.rand.NextFloat(0.68f, 0.80f),
                _ => Main.rand.NextFloat(0.46f, 0.58f)
            };
        }

        float baseAngle = tiltLeft
            ? (MathHelper.Pi - 0.62f)
            : (0.62f + washingAngleOffset);
        float angle = baseAngle + Main.rand.NextFloat(-0.12f, 0.12f);
        Vector2 moveDir = angle.ToRotationVector2();
        Vector2 sidePerp = new(-moveDir.Y, moveDir.X);
        float zSpread = Math.Max(0.85f, startZ);

        Vector2 spawnPos;
        if (prefillSpread)
        {
            spawnPos = target.Center + new Vector2(
                Main.rand.NextFloat(-1100f, 1100f) * zSpread,
                Main.rand.NextFloat(-680f, 520f) * zSpread
            );
        }
        else
        {
            float backDist = Main.rand.NextFloat(780f, 1120f) * zSpread;
            float latOff = Main.rand.NextFloat(-960f, 960f) * zSpread;
            spawnPos = target.Center - moveDir * backDist + sidePerp * latOff;
        }

        float speed = isDamaging
            ? Main.rand.NextFloat(14.5f, 20.5f)
            : Main.rand.NextFloat(19.5f, 27.5f) * MathHelper.Lerp(0.86f, 1.18f, Math.Clamp(startZ / 2.4f, 0f, 1f));
        Vector2 vel = moveDir * speed;

        int idx = _p2ShootingStarCount++;
        _p2ShootingStars[idx] = new AbyssShootingStar
        {
            Position = spawnPos,
            Velocity = vel,
            DepthZ = startZ,
            SpeedZ = 0f,
            SizeScale = isDamaging ? Main.rand.NextFloat(0.96f, 1.24f) : Main.rand.NextFloat(0.76f, 1.42f),
            Seed = Main.rand.NextFloat(100f),
            Age = 0,
            MaxAge = Main.rand.Next(115, 155),
            ColorKind = isDamaging ? (byte)5 : (byte)4,
            IsTornadoOrbit = false,
            IsCombatTornadoStar = false,
            IsDamagingStar = isDamaging,
            CurveAngularVel = curveVel,
            TrailCount = 1
        };
        _p2ShootingTrails[idx * ShootingStarTrailLen] = new Vector3(spawnPos.X, spawnPos.Y, startZ);
    }

    private void SpawnSideViewTornadoStar(Vector2 stormCenter, int tier, bool isDamaging, float? initialAngle = null)
    {
        if (_p2ShootingStarCount >= MaxPhase2ShootingStars)
            return;

        float baseZ, depthAmp, radiusX, angVel, yDrift;
        if (isDamaging)
        {
            baseZ = 1.70f;
            depthAmp = 0.70f; // Front = 1.00 (исключительно КРАСНЫЕ боевые звёзды, разрежённый прессинг!)
            radiusX = Main.rand.NextFloat(1120f, 1340f);
            angVel = Main.rand.NextFloat(0.0088f, 0.0116f);
            yDrift = Main.rand.NextFloat(-2.4f, -1.0f);
        }
        else
        {
            // 4 плотных слоя БЕЛЫХ звёзд, улетающих ВВЕРХ с лёгким спиральным закрутом!
            switch (tier % 4)
            {
                case 0:
                    baseZ = 1.24f;
                    depthAmp = 0.76f;
                    radiusX = Main.rand.NextFloat(920f, 1240f);
                    angVel = Main.rand.NextFloat(0.0145f, 0.0215f);
                    break;
                case 1:
                    baseZ = 1.98f;
                    depthAmp = 0.68f;
                    radiusX = Main.rand.NextFloat(1180f, 1520f);
                    angVel = Main.rand.NextFloat(0.0125f, 0.0185f);
                    break;
                case 2:
                    baseZ = 2.68f;
                    depthAmp = 0.92f;
                    radiusX = Main.rand.NextFloat(1380f, 1780f);
                    angVel = Main.rand.NextFloat(0.0105f, 0.0155f);
                    break;
                default:
                    baseZ = 1.12f;
                    depthAmp = 0.62f;
                    radiusX = Main.rand.NextFloat(860f, 1140f);
                    angVel = Main.rand.NextFloat(0.0165f, 0.0235f);
                    break;
            }
            yDrift = Main.rand.NextFloat(-13.8f, -7.2f);
        }

        float angle = initialAngle ?? Main.rand.NextFloat(MathHelper.TwoPi);
        float yOff = isDamaging ? Main.rand.NextFloat(-420f, 440f) : Main.rand.NextFloat(-740f, 740f);
        float arcDip = isDamaging
            ? (yOff >= 0f ? 1f : -1f) * Main.rand.NextFloat(18f, 34f)
            : Main.rand.NextFloat(-72f, 72f);

        float cosA = MathF.Cos(angle);
        float sinA = MathF.Sin(angle);
        float z = baseZ - depthAmp * sinA;
        float xSkew = isDamaging ? 0f : (yOff * 0.24f);
        Vector2 pos = new(
            stormCenter.X + radiusX * cosA + xSkew,
            stormCenter.Y + yOff + (1f - cosA * cosA) * arcDip
        );
        Vector2 approxVel = new(-radiusX * sinA * angVel + (isDamaging ? 0f : yDrift * 0.24f), yDrift);

        int idx = _p2ShootingStarCount++;
        _p2ShootingStars[idx] = new AbyssShootingStar
        {
            Position = pos,
            Velocity = approxVel,
            DepthZ = z,
            SpeedZ = 0f,
            OrbitRadiusX = radiusX,
            OrbitDepthAmp = depthAmp,
            OrbitBaseZ = baseZ,
            OrbitAngle = angle,
            OrbitAngularVel = angVel,
            OrbitYOffset = yOff,
            OrbitYDrift = yDrift,
            OrbitArcDip = arcDip,
            SizeScale = isDamaging ? Main.rand.NextFloat(1.02f, 1.24f) : Main.rand.NextFloat(0.74f, 1.38f),
            Seed = Main.rand.NextFloat(100f),
            Age = 0,
            MaxAge = Main.rand.Next(410, 480),
            ColorKind = isDamaging ? (byte)5 : (byte)4,
            IsTornadoOrbit = true,
            IsCombatTornadoStar = isDamaging,
            IsDamagingStar = isDamaging,
            CurveAngularVel = 0f,
            TrailCount = 1
        };
        _p2ShootingTrails[idx * ShootingStarTrailLen] = new Vector3(pos.X, pos.Y, z);
    }

    private void SpawnInitialSideViewTornadoWall(Vector2 stormCenter)
    {
        const int whiteCount = 76;
        for (int k = 0; k < whiteCount; k++)
        {
            float spreadAngle = (k / (float)whiteCount) * MathHelper.TwoPi + Main.rand.NextFloat(-0.08f, 0.08f);
            SpawnSideViewTornadoStar(stormCenter, tier: k % 4, isDamaging: false, initialAngle: spreadAngle);
        }

        const int redCount = 6;
        for (int k = 0; k < redCount; k++)
        {
            float spreadAngle = (k / (float)redCount) * MathHelper.TwoPi + Main.rand.NextFloat(-0.15f, 0.15f);
            if (MathF.Sin(spreadAngle) > 0.55f && MathF.Abs(MathF.Cos(spreadAngle)) < 0.55f)
                spreadAngle = MathHelper.WrapAngle(spreadAngle - 1.35f);
            SpawnSideViewTornadoStar(stormCenter, tier: 0, isDamaging: true, initialAngle: spreadAngle);
        }
    }

    private void SpawnChaoticFinaleRainStar(Player target, bool isDamaging)
    {
        if (_p2ShootingStarCount >= MaxPhase2ShootingStars)
            return;

        float startZ;
        if (isDamaging)
        {
            startZ = 1.00f;
        }
        else
        {
            int tier = Main.rand.Next(6);
            startZ = tier switch
            {
                0 => Main.rand.NextFloat(3.45f, 4.30f),
                1 => Main.rand.NextFloat(2.55f, 3.30f),
                2 => Main.rand.NextFloat(1.85f, 2.45f),
                3 => Main.rand.NextFloat(1.30f, 1.75f),
                4 => Main.rand.NextFloat(0.62f, 0.78f),
                _ => Main.rand.NextFloat(0.42f, 0.55f)
            };
        }

        float zSpread = Math.Max(0.88f, startZ);
        float spawnX;
        if (isDamaging)
        {
            bool nearPlayer = Main.rand.NextFloat() < 0.32f;
            spawnX = nearPlayer
                ? target.Center.X + Main.rand.NextFloat(-340f, 340f)
                : target.Center.X + Main.rand.NextFloat(-940f, 940f);

            if (!float.IsNaN(_p2LastRedRainWorldX) && MathF.Abs(spawnX - _p2LastRedRainWorldX) < 96f)
                spawnX += (spawnX >= _p2LastRedRainWorldX ? 1f : -1f) * Main.rand.NextFloat(105f, 165f);
            _p2LastRedRainWorldX = spawnX;
        }
        else
        {
            spawnX = target.Center.X + Main.rand.NextFloat(-1180f, 1180f) * zSpread;
        }

        float spawnY = target.Center.Y - (isDamaging
            ? Main.rand.NextFloat(640f, 880f)
            : Main.rand.NextFloat(620f, 940f) * zSpread);

        float angle = MathHelper.PiOver2 + Main.rand.NextFloat(isDamaging ? -0.23f : -0.28f, isDamaging ? 0.23f : 0.28f);
        float speed = isDamaging
            ? Main.rand.NextFloat(10.8f, 16.8f)
            : Main.rand.NextFloat(14.0f, 30.5f) * MathHelper.Lerp(0.75f, 1.25f, Math.Clamp(startZ / 2.6f, 0f, 1f));

        int idx = _p2ShootingStarCount++;
        _p2ShootingStars[idx] = new AbyssShootingStar
        {
            Position = new Vector2(spawnX, spawnY),
            Velocity = angle.ToRotationVector2() * speed,
            DepthZ = startZ,
            SpeedZ = 0f,
            SizeScale = isDamaging ? Main.rand.NextFloat(0.95f, 1.22f) : Main.rand.NextFloat(0.66f, 1.52f),
            Seed = Main.rand.NextFloat(100f),
            Age = 0,
            MaxAge = Main.rand.Next(125, 165),
            ColorKind = isDamaging ? (byte)5 : (byte)4,
            IsTornadoOrbit = false,
            IsCombatTornadoStar = false,
            IsDamagingStar = isDamaging,
            CurveAngularVel = 0f,
            TrailCount = 1
        };
        _p2ShootingTrails[idx * ShootingStarTrailLen] = new Vector3(spawnX, spawnY, startZ);
    }

    private void RemoveShootingStarAt(int idx)
    {
        int last = _p2ShootingStarCount - 1;
        if (idx != last)
        {
            _p2ShootingStars[idx] = _p2ShootingStars[last];
            Array.Copy(
                _p2ShootingTrails, last * ShootingStarTrailLen,
                _p2ShootingTrails, idx * ShootingStarTrailLen,
                ShootingStarTrailLen
            );
        }
        _p2ShootingStarCount = last;
    }

    private void TickPhase2ShootingStars(Player target)
    {
        if (_p2StarfallSnapFreezeTicks > 0)
        {
            _p2StarfallSnapFreezeTicks--;
            return;
        }

        if (_p2StarfallAttackActive)
        {
            if (_p2StarfallTimer >= Phase2StarfallTornadoTick && _p2StarfallTimer < Phase2StarfallTornadoEndTick)
                _p2TornadoCenter = Vector2.Lerp(_p2TornadoCenter, target.Center, 0.025f);
            else
                _p2TornadoCenter = target.Center;

            // 1. 0..5 с: наклон влево (красные дамажат на z=1.0, белые на фоне!)
            if (_p2StarfallTimer < Phase2StarfallFlipTick - 6)
            {
                if (_p2StarfallTimer % 2 == 0)
                    SpawnTiltedShootingStar(target, tiltLeft: true);
                if (_p2StarfallTimer % 5 == 0)
                    SpawnTiltedShootingStar(target, tiltLeft: true);
            }
            // 2. 5..10 с: «СТИРАЛЬНАЯ МАШИНКА» — звёзды падают и всё сильнее загибаются в круговую траекторию!
            else if (_p2StarfallTimer >= Phase2StarfallFlipTick + 4 && _p2StarfallTimer < Phase2StarfallTornadoTick - 10)
            {
                float washP = (_p2StarfallTimer - Phase2StarfallFlipTick) / (float)(Phase2StarfallTornadoTick - Phase2StarfallFlipTick);
                float curveV = MathHelper.Lerp(0.005f, 0.024f, washP * washP);
                if (_p2StarfallTimer % 2 == 0)
                    SpawnTiltedShootingStar(target, tiltLeft: false, washingAngleOffset: _p2TiltAngleCurrent, curveVel: curveV);
                if (_p2StarfallTimer % 5 == 0)
                    SpawnTiltedShootingStar(target, tiltLeft: false, washingAngleOffset: _p2TiltAngleCurrent, curveVel: curveV);
            }
            // 3. 10..17 с: ВОСХОДЯЩИЙ БЕЛЫЙ ВИХРЬ (много белых звёзд вверх + редкие красные отвлекающие!)
            else if (_p2StarfallTimer >= Phase2StarfallTornadoTick && _p2StarfallTimer < Phase2StarfallTornadoEndTick - 20)
            {
                if (_p2StarfallTimer == Phase2StarfallTornadoTick + 1)
                {
                    SpawnInitialSideViewTornadoWall(_p2TornadoCenter);
                }
                else
                {
                    if (_p2StarfallTimer % 5 == 0 && _p2ShootingStarCount < 112)
                    {
                        float backAngle = -MathHelper.PiOver2 + Main.rand.NextFloat(-0.75f, 0.75f);
                        SpawnSideViewTornadoStar(_p2TornadoCenter, tier: _p2StarfallTimer % 4, isDamaging: false, initialAngle: backAngle);
                    }
                    if (_p2StarfallTimer % 38 == 0)
                    {
                        int redAlive = 0;
                        for (int r = 0; r < _p2ShootingStarCount; r++)
                            if (_p2ShootingStars[r].IsCombatTornadoStar) redAlive++;
                        if (redAlive < 7)
                        {
                            float backAngle = -MathHelper.PiOver2 + Main.rand.NextFloat(-0.45f, 0.45f);
                            SpawnSideViewTornadoStar(_p2TornadoCenter, tier: 0, isDamaging: true, initialAngle: backAngle);
                        }
                    }
                }
            }
            // 4. 18..24 с (через 1 секунду после остановки Мины!): ХАОТИЧНЫЙ ЗВЁЗДНЫЙ ЛИВЕНЬ СВЕРХУ!
            else if (_p2StarfallTimer >= Phase2StarfallRainStartTick && _p2StarfallTimer < Phase2StarfallRainEndTick)
            {
                if (_p2ShootingStarCount < MaxPhase2ShootingStars - 14)
                {
                    SpawnChaoticFinaleRainStar(target, isDamaging: false);
                    if (_p2StarfallTimer % 2 == 0)
                        SpawnChaoticFinaleRainStar(target, isDamaging: false);
                }
                if (_p2StarfallTimer % 3 == 0)
                    SpawnChaoticFinaleRainStar(target, isDamaging: true);
            }
        }

        if (_p2ShootingStarCount == 0)
            return;

        Player? localPlayer = !Main.dedServ && Main.LocalPlayer is { active: true, dead: false } lp ? lp : null;

        for (int i = _p2ShootingStarCount - 1; i >= 0; i--)
        {
            ref AbyssShootingStar st = ref _p2ShootingStars[i];
            st.Age++;

            Vector2 prevPos = st.Position;
            bool wrappedY = false;

            bool flewOffTop = false;
            if (st.IsTornadoOrbit)
            {
                bool tornadoEnding = !_p2StarfallAttackActive || _p2StarfallTimer >= Phase2StarfallTornadoEndTick;
                if (!tornadoEnding)
                {
                    st.OrbitAngle = MathHelper.WrapAngle(st.OrbitAngle + st.OrbitAngularVel);
                    st.OrbitYOffset += st.OrbitYDrift;

                    float wrapLimit = st.IsCombatTornadoStar ? 580f : 780f;
                    if (st.OrbitYOffset < -wrapLimit)
                    {
                        st.OrbitYOffset += wrapLimit * 2f;
                        wrappedY = true;
                    }
                    else if (st.OrbitYOffset > wrapLimit)
                    {
                        st.OrbitYOffset -= wrapLimit * 2f;
                        wrappedY = true;
                    }
                }
                else
                {
                    // Перед финальным ливнем звёзды НЕ исчезают на месте — они ускоряются и улетают ВВЕРХ за край экрана!
                    st.IsDamagingStar = false;
                    st.OrbitAngularVel *= 0.94f;
                    st.OrbitAngle = MathHelper.WrapAngle(st.OrbitAngle + st.OrbitAngularVel);
                    st.OrbitYDrift = Math.Max(-46f, st.OrbitYDrift - 1.45f);
                    st.OrbitYOffset += st.OrbitYDrift;

                    // Не даём звёздам растаять по MaxAge, пока они не вылетят выше верхнего края экрана!
                    if (st.MaxAge - st.Age < 36)
                        st.MaxAge = st.Age + 36;

                    float offTopLimit = -1280f * Math.Max(1.0f, st.DepthZ);
                    if (st.OrbitYOffset < offTopLimit || (_p2StarfallAttackActive && _p2StarfallTimer >= Phase2StarfallRainStartTick + 12))
                        flewOffTop = true;
                }

                float cosA = MathF.Cos(st.OrbitAngle);
                float sinA = MathF.Sin(st.OrbitAngle);
                st.DepthZ = st.OrbitBaseZ - st.OrbitDepthAmp * sinA;
                float xSkew = st.IsCombatTornadoStar ? 0f : (st.OrbitYOffset * 0.24f);
                st.Position = new Vector2(
                    _p2TornadoCenter.X + st.OrbitRadiusX * cosA + xSkew,
                    _p2TornadoCenter.Y + st.OrbitYOffset + (1f - cosA * cosA) * st.OrbitArcDip
                );
                st.Velocity = wrappedY ? new Vector2(0f, st.OrbitYDrift) : (st.Position - prevPos);
            }
            else
            {
                if (MathF.Abs(st.CurveAngularVel) > 0.0001f)
                    st.Velocity = st.Velocity.RotatedBy(st.CurveAngularVel);

                st.Position += st.Velocity;
                st.DepthZ -= st.SpeedZ;

                if (_p2StarfallAttackActive && _p2StarfallTimer >= Phase2StarfallTornadoTick && _p2StarfallTimer < Phase2StarfallRainStartTick)
                    st.Age += 6;
            }

            int baseIdx = i * ShootingStarTrailLen;
            if (wrappedY)
            {
                st.TrailCount = 1;
                _p2ShootingTrails[baseIdx] = new Vector3(st.Position.X, st.Position.Y, st.DepthZ);
            }
            else
            {
                int newTrailCount = Math.Min(ShootingStarTrailLen, st.TrailCount + 1);
                for (int k = newTrailCount - 1; k > 0; k--)
                    _p2ShootingTrails[baseIdx + k] = _p2ShootingTrails[baseIdx + k - 1];
                _p2ShootingTrails[baseIdx] = new Vector3(st.Position.X, st.Position.Y, st.DepthZ);
                st.TrailCount = newTrailCount;
            }

            float alpha = GetShootingStarAlpha(in st);
            if (localPlayer != null && st.IsDamagingStar && alpha > 0.48f && st.Age >= 10 &&
                st.DepthZ >= ShootingStarActiveZMin && st.DepthZ <= ShootingStarActiveZMax)
            {
                CheckLocalDashableShootingStarHit(localPlayer, in st);
            }

            if (flewOffTop || st.Age >= st.MaxAge || st.DepthZ <= 0.24f)
                RemoveShootingStarAt(i);
        }
    }

    private void CheckLocalDashableShootingStarHit(Player player, in AbyssShootingStar st)
    {
        if (player.creativeGodMode)
            return;

        Vector2 closest = new(
            Math.Clamp(st.Position.X, player.Left.X, player.Right.X),
            Math.Clamp(st.Position.Y, player.Top.Y, player.Bottom.Y)
        );
        float hitR = ShootingStarHitRadiusPx * Math.Clamp(st.SizeScale, 0.85f, 1.15f);
        if (Vector2.DistanceSquared(closest, st.Position) > hitR * hitR)
            return;

        bool isDashing = player.GetModPlayer<VectorOfPerditionPlayer>().IsDashing || player.dashDelay < 0;
        if (isDashing)
        {
            if (_p2LocalStarGrazeCooldown <= 0 && !Main.dedServ)
            {
                _p2LocalStarGrazeCooldown = 14;
                SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.34f, Pitch = 0.70f }, player.Center);
                EffectDrawing.SpawnParallaxNeedleWave(player.Center, 8, 5f, 18f,
                    new Color(255, 62, 98), Color.White, drag: 0.87f, minLife: 8, maxLife: 15, lengthScale: 0.80f);
            }
            return;
        }

        if (_p2LocalLaserHitCooldown > 0)
            return;

        _p2LocalLaserHitCooldown = 28;
        int damage = GetScaledProjectileDamage(1.15f);
        int hitDir = player.Center.X >= st.Position.X ? 1 : -1;
        double dealt = player.Hurt(PlayerDeathReason.ByNPC(NPC.whoAmI), damage, hitDir, dodgeable: true);

        if (dealt > 0 && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item12 with { Volume = 0.72f, Pitch = 0.28f }, player.Center);
            EffectDrawing.SpawnParallaxNeedleWave(player.Center, 14, 7f, 24f, new Color(255, 28, 68), Color.White,
                drag: 0.87f, minLife: 9, maxLife: 18, lengthScale: 1.05f);
        }
    }

    private static float GetShootingStarAlpha(in AbyssShootingStar st)
    {
        float fadeIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(st.Age / 14f, 0f, 1f));
        float fadeOut = MathHelper.SmoothStep(0f, 1f, Math.Clamp((st.MaxAge - st.Age) / 22f, 0f, 1f));
        return fadeIn * fadeOut;
    }

    private void TickPhase2Constellations3D()
    {
        if (_p2ConstellStarCount == 0)
        {
            _p2ConstellEdgeCount = 0;
            ClearPrevWebRings();
            return;
        }

        Player? localPlayer = !Main.dedServ && Main.LocalPlayer is { active: true, dead: false } lp ? lp : null;
        int cuesThisTick = 0;

        for (int i = _p2WeaveTetherCount - 1; i >= 0; i--)
        {
            _p2WeaveTethers[i].Age++;
            if (_p2WeaveTethers[i].Age >= _p2WeaveTethers[i].MaxAge ||
                (uint)_p2WeaveTethers[i].StarIndex >= (uint)_p2ConstellStarCount)
            {
                _p2WeaveTethers[i] = _p2WeaveTethers[--_p2WeaveTetherCount];
            }
        }

        bool frozenByClock = _p2WebClockFreezeTicks > 0;
        for (int i = 0; i < _p2ConstellStarCount; i++)
        {
            ref AbyssConstellStar star = ref _p2ConstellStars[i];
            float prevZ = star.DepthZ;
            if (!frozenByClock)
                star.DepthZ -= star.SpeedZPerTick;

            if (star.PlaneFlash > 0f)
                star.PlaneFlash = Math.Max(0f, star.PlaneFlash - 0.10f);

            if (!star.PlaneCuePlayed && prevZ > 1.0f && star.DepthZ <= 1.0f)
            {
                star.PlaneCuePlayed = true;
                star.PlaneFlash = 1.0f;
                if (localPlayer != null && cuesThisTick < 2)
                {
                    Vector2 starWorld = GetConstellStarWorldAtZ1(in star);
                    if (Vector2.DistanceSquared(localPlayer.Center, starWorld) < 960f * 960f)
                    {
                        cuesThisTick++;
                        SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.28f, Pitch = 0.45f }, starWorld);
                        Color spCol = star.ColorKind == 1 ? new Color(68, 224, 255) : new Color(255, 42, 82);
                        EffectDrawing.SpawnParallaxNeedleWave(starWorld, 5, 6f, 19f, spCol, Color.White,
                            drag: 0.88f, minLife: 8, maxLife: 15, lengthScale: 0.90f);
                    }
                }
            }

            if (localPlayer != null && star.DepthZ >= DepthLaserActiveZMin && star.DepthZ <= DepthLaserActiveZMax)
            {
                Vector2 starWorld = GetConstellStarWorldAtZ1(in star);
                Vector2 closest = new(
                    Math.Clamp(starWorld.X, localPlayer.Left.X, localPlayer.Right.X),
                    Math.Clamp(starWorld.Y, localPlayer.Top.Y, localPlayer.Bottom.Y)
                );
                if (Vector2.DistanceSquared(closest, starWorld) <= ConstellStarHitRadiusPx * ConstellStarHitRadiusPx)
                {
                    int hitDir = localPlayer.Center.X >= starWorld.X ? 1 : -1;
                    ApplyPositionalAbyssDamage(localPlayer, hitDir, star.ColorKind);
                }
            }
        }

        for (int i = _p2ConstellEdgeCount - 1; i >= 0; i--)
        {
            ref readonly AbyssConstellEdge edge = ref _p2ConstellEdges[i];
            if ((uint)edge.StarA >= (uint)_p2ConstellStarCount || (uint)edge.StarB >= (uint)_p2ConstellStarCount)
            {
                RemoveConstellEdgeAt(i);
                continue;
            }

            ref readonly AbyssConstellStar sA = ref _p2ConstellStars[edge.StarA];
            ref readonly AbyssConstellStar sB = ref _p2ConstellStars[edge.StarB];

            if (localPlayer != null)
                CheckLocalPositional3DEdgeHit(localPlayer, in sA, in sB, edge.ColorKind);

            if (sA.DepthZ <= ConstellDespawnZ && sB.DepthZ <= ConstellDespawnZ)
                RemoveConstellEdgeAt(i);
        }

        Span<bool> keepStar = stackalloc bool[_p2ConstellStarCount];
        bool anyRemoved = false;
        for (int i = 0; i < _p2ConstellStarCount; i++)
            keepStar[i] = _p2ConstellStars[i].DepthZ > ConstellDespawnZ;

        for (int i = 0; i < _p2ConstellEdgeCount; i++)
        {
            keepStar[_p2ConstellEdges[i].StarA] = true;
            keepStar[_p2ConstellEdges[i].StarB] = true;
        }

        for (int i = 0; i < _p2ConstellStarCount; i++)
        {
            if (!keepStar[i]) { anyRemoved = true; break; }
        }

        if (!anyRemoved)
            return;

        Span<short> remap = stackalloc short[_p2ConstellStarCount];
        int newCount = 0;
        for (int i = 0; i < _p2ConstellStarCount; i++)
        {
            if (keepStar[i])
            {
                remap[i] = (short)newCount;
                if (newCount != i)
                    _p2ConstellStars[newCount] = _p2ConstellStars[i];
                newCount++;
            }
            else
            {
                remap[i] = -1;
            }
        }
        _p2ConstellStarCount = newCount;

        for (int i = _p2ConstellEdgeCount - 1; i >= 0; i--)
        {
            short na = remap[_p2ConstellEdges[i].StarA];
            short nb = remap[_p2ConstellEdges[i].StarB];
            if (na < 0 || nb < 0)
                RemoveConstellEdgeAt(i);
            else
            {
                _p2ConstellEdges[i].StarA = na;
                _p2ConstellEdges[i].StarB = nb;
            }
        }

        for (int i = 0; i < _p2PrevMidCount; i++)
        {
            short oldIdx = _p2PrevMidRing[i];
            _p2PrevMidRing[i] = (oldIdx >= 0 && oldIdx < remap.Length) ? remap[oldIdx] : (short)-1;
        }
        for (int i = 0; i < _p2PrevOuterCount; i++)
        {
            short oldIdx = _p2PrevOuterRing[i];
            _p2PrevOuterRing[i] = (oldIdx >= 0 && oldIdx < remap.Length) ? remap[oldIdx] : (short)-1;
        }
        for (int i = 0; i < _p2PrevExtendedCount; i++)
        {
            short oldIdx = _p2PrevExtendedRing[i];
            _p2PrevExtendedRing[i] = (oldIdx >= 0 && oldIdx < remap.Length) ? remap[oldIdx] : (short)-1;
        }
        for (int i = _p2WeaveTetherCount - 1; i >= 0; i--)
        {
            short oldIdx = _p2WeaveTethers[i].StarIndex;
            short nextIdx = (oldIdx >= 0 && oldIdx < remap.Length) ? remap[oldIdx] : (short)-1;
            if (nextIdx < 0)
                _p2WeaveTethers[i] = _p2WeaveTethers[--_p2WeaveTetherCount];
            else
                _p2WeaveTethers[i].StarIndex = nextIdx;
        }
    }

    private void RemoveConstellEdgeAt(int index)
    {
        for (int j = index + 1; j < _p2ConstellEdgeCount; j++)
            _p2ConstellEdges[j - 1] = _p2ConstellEdges[j];
        _p2ConstellEdgeCount--;
    }

    private void CheckLocalPositional3DEdgeHit(Player player, in AbyssConstellStar sA, in AbyssConstellStar sB, byte colorKind)
    {
        if (_p2LocalLaserHitCooldown > 0 || player.creativeGodMode)
            return;

        float zA = sA.DepthZ;
        float zB = sB.DepthZ;
        float zMin = Math.Min(zA, zB);
        float zMax = Math.Max(zA, zB);

        if (zMax < ConstellActiveZMin || zMin > ConstellActiveZMax)
            return;

        float u0, u1;
        float dz = zB - zA;
        if (MathF.Abs(dz) < 0.002f)
        {
            u0 = 0f;
            u1 = 1f;
        }
        else
        {
            float t1 = (ConstellActiveZMin - zA) / dz;
            float t2 = (ConstellActiveZMax - zA) / dz;
            u0 = Math.Clamp(Math.Min(t1, t2), 0f, 1f);
            u1 = Math.Clamp(Math.Max(t1, t2), 0f, 1f);
        }

        Vector2 wA = GetConstellStarWorldAtZ1(in sA);
        Vector2 wB = GetConstellStarWorldAtZ1(in sB);
        Vector2 p0 = Vector2.Lerp(wA, wB, u0);
        Vector2 p1 = Vector2.Lerp(wA, wB, u1);

        bool hit;
        if (Vector2.DistanceSquared(p0, p1) < 16f)
        {
            Vector2 mid = 0.5f * (p0 + p1);
            Vector2 closest = new(
                Math.Clamp(mid.X, player.Left.X, player.Right.X),
                Math.Clamp(mid.Y, player.Top.Y, player.Bottom.Y)
            );
            hit = Vector2.DistanceSquared(closest, mid) <= ConstellEdgeHitHalfWidthPx * ConstellEdgeHitHalfWidthPx;
        }
        else
        {
            float collisionPoint = 0f;
            hit = Collision.CheckAABBvLineCollision(player.position, player.Size, p0, p1, ConstellEdgeHitHalfWidthPx * 2f, ref collisionPoint);
        }

        if (!hit)
            return;

        Vector2 centerMid = 0.5f * (p0 + p1);
        int hitDir = player.Center.X >= centerMid.X ? 1 : -1;
        ApplyPositionalAbyssDamage(player, hitDir, colorKind);
    }

    private void ApplyPositionalAbyssDamage(Player player, int hitDir, byte colorKind)
    {
        if (_p2LocalLaserHitCooldown > 0 || player.creativeGodMode)
            return;

        _p2LocalLaserHitCooldown = 30;
        int damage = GetScaledProjectileDamage(1.30f);
        PlayerDeathReason reason = PlayerDeathReason.ByNPC(NPC.whoAmI);

        bool prevImmune = player.immune;
        int prevImmuneTime = player.immuneTime;
        double dealt;
        try
        {
            player.immune = false;
            dealt = player.Hurt(reason, damage, hitDir, dodgeable: false);
        }
        finally
        {
            if (prevImmune && !player.dead)
            {
                player.immune = true;
                player.immuneTime = Math.Max(prevImmuneTime, player.immuneTime);
            }
        }

        if (dealt > 0 && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item12 with { Volume = 0.80f, Pitch = 0.18f }, player.Center);
            Color hitCol = colorKind == 2 ? Color.White : (colorKind == 1 ? new Color(74, 224, 255) : new Color(255, 34, 72));
            EffectDrawing.SpawnParallaxNeedleWave(player.Center, 18, 8f, 28f, hitCol, Color.White,
                drag: 0.87f, minLife: 10, maxLife: 20, lengthScale: 1.15f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(hitCol, 0.18f, 1, 10, player.Center);
        }
    }

    private void PlayDepthLaserPlaneSliceCue(in AbyssDepthLaser laser)
    {
        if (Main.LocalPlayer is not { active: true } lp)
            return;

        Vector2 soundPos = laser.IsHorizontal
            ? new Vector2(lp.Center.X, laser.TargetWorld.Y)
            : new Vector2(laser.TargetWorld.X, lp.Center.Y);

        if (Vector2.DistanceSquared(lp.Center, soundPos) < 920f * 920f)
        {
            SoundEngine.PlaySound(SoundID.Item122 with
            {
                Volume = 0.44f,
                Pitch = laser.IsHorizontal ? 0.34f : 0.16f
            }, soundPos);

            Color sparkCol = laser.ColorKind == 1 ? new Color(72, 220, 255) : new Color(255, 32, 72);
            EffectDrawing.SpawnParallaxNeedleWave(
                soundPos, 9, 8f, 26f, sparkCol, Color.White,
                drag: 0.88f, minLife: 9, maxLife: 18, lengthScale: 1.05f,
                coneAngle: laser.IsHorizontal ? 0f : MathHelper.PiOver2, coneSpread: MathHelper.Pi
            );
        }
    }

    private void CheckLocalPositionalDepthLaserHit(Player player, in AbyssDepthLaser laser)
    {
        if (_p2LocalLaserHitCooldown > 0 || player.creativeGodMode)
            return;

        bool overlapping;
        int hitDir;
        if (!laser.IsHorizontal)
        {
            float beamLeft = laser.TargetWorld.X - DepthLaserHitHalfWidthPx;
            float beamRight = laser.TargetWorld.X + DepthLaserHitHalfWidthPx;
            overlapping = player.Right.X >= beamLeft && player.Left.X <= beamRight;
            hitDir = player.Center.X >= laser.TargetWorld.X ? 1 : -1;
        }
        else
        {
            float beamTop = laser.TargetWorld.Y - DepthLaserHitHalfWidthPx;
            float beamBottom = laser.TargetWorld.Y + DepthLaserHitHalfWidthPx;
            overlapping = player.Bottom.Y >= beamTop && player.Top.Y <= beamBottom;
            hitDir = player.direction;
        }

        if (!overlapping)
            return;

        ApplyPositionalAbyssDamage(player, hitDir, laser.ColorKind);
    }

    private void AddDepthLaser(Vector2 targetWorld, bool isHorizontal, float spawnDepthZ, float speedZPerTick, byte colorKind)
    {
        if (_p2LaserCount >= MaxPhase2DepthLasers)
            return;

        _p2Lasers[_p2LaserCount++] = new AbyssDepthLaser
        {
            TargetWorld = targetWorld,
            IsHorizontal = isHorizontal,
            DepthZ = spawnDepthZ,
            SpawnDepthZ = spawnDepthZ,
            SpeedZPerTick = speedZPerTick,
            PlaneFlash = 0f,
            Seed = Main.rand.NextFloat(100f),
            ColorKind = colorKind,
            PlaneCuePlayed = false
        };
    }

    private short AddConstellStar(Vector2 anchorWorld, Vector2 localXY, float spawnZ, float speedZ, byte colorKind)
    {
        if (_p2ConstellStarCount >= MaxPhase2ConstellStars)
            return -1;

        short idx = (short)_p2ConstellStarCount;
        _p2ConstellStars[_p2ConstellStarCount++] = new AbyssConstellStar
        {
            AnchorWorld = anchorWorld,
            LocalXY = localXY,
            DepthZ = spawnZ,
            SpawnDepthZ = spawnZ,
            SpeedZPerTick = speedZ,
            PlaneFlash = 0f,
            Seed = Main.rand.NextFloat(100f),
            ColorKind = colorKind,
            PlaneCuePlayed = false
        };
        return idx;
    }

    private void AddConstellEdge(short a, short b, byte colorKind, bool isLongitudinal = false)
    {
        if (a < 0 || b < 0 || a == b || _p2ConstellEdgeCount >= MaxPhase2ConstellEdges)
            return;

        _p2ConstellEdges[_p2ConstellEdgeCount++] = new AbyssConstellEdge
        {
            StarA = a,
            StarB = b,
            Seed = Main.rand.NextFloat(100f),
            ColorKind = colorKind,
            IsLongitudinal = isLongitudinal
        };
    }

    private void AddMinaWeaveTether(short starIndex, byte colorKind, int maxAge = 16, bool isFlipBurst = false)
    {
        if (starIndex < 0 || starIndex >= _p2ConstellStarCount)
            return;
        if (_p2WeaveTetherCount >= MaxMinaWeaveTethers)
        {
            int oldest = 0;
            for (int i = 1; i < _p2WeaveTetherCount; i++)
                if (_p2WeaveTethers[i].Age > _p2WeaveTethers[oldest].Age) oldest = i;
            _p2WeaveTethers[oldest] = _p2WeaveTethers[--_p2WeaveTetherCount];
        }

        _p2WeaveTethers[_p2WeaveTetherCount++] = new MinaWeaveTether
        {
            StarIndex = starIndex,
            Age = 0,
            MaxAge = maxAge,
            ColorKind = colorKind,
            IsFlipBurst = isFlipBurst
        };
    }

    private void BeginPhase2AbyssalFallAttack(Player target)
    {
        _p2StarfallAttackActive = false;
        _p2ShootingStarCount = 0;

        _p2FallAttackActive = true;
        _p2FallAttackTimer = 0;
        _p2VolleyCounter = 0;
        _p2ConstellCounter = 0;
        _p2NextLaserVolleyTick = Phase2FallRampInTicks + 4;
        _p2NextConstellTick = Phase2ConstellStartTicks + 6;
        _p2LaserCount = 0;
        _p2ConstellStarCount = 0;
        _p2ConstellEdgeCount = 0;
        ClearPrevWebRings();
        _p2SpaceRollDir = Main.rand.NextBool() ? 1f : -1f;
        _p2ForwardTwistFactor = 0f;
        _p2WebSurgeActive = false;
        _p2BlackHoleCenterBlend = 0f;
        _p2BlackHoleAnchorWorld = target.Center;
        _p2BgDriftOffset = Vector2.Zero;
        _p2BgDriftVel = Vector2.Zero;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 0.95f, Pitch = -0.30f }, target.Center);
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.80f, Pitch = -0.25f }, target.Center);
            PulseCamera(target.Center, Vector2.UnitY, 16f, 16f, 20);
            ScreenPostProcessSystem.TriggerEdgeDepth(target.Center, strength: 2.15f, radius: 0.76f, decay: 0.14f);
            ScreenPostProcessSystem.TriggerFisheye(target.Center, strength: -0.38f, radius: 1.00f, decay: 0.14f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(82, 214, 255), 0.20f, 2, 16, target.Center);
            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 36, 12f, 38f,
                new Color(255, 28, 68), new Color(92, 224, 255), lengthScale: 1.40f);
        }

        NPC.netUpdate = true;
    }

    private void TriggerPhase2ConstellationsEntryVfx(Player target)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.05f, Pitch = 0.08f }, target.Center);
        SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.0f, Pitch = 0.12f }, target.Center);
        PulseCamera(target.Center, Vector2.UnitX * _p2SpaceRollDir, 17f, 16f, 20);
        ScreenPostProcessSystem.TriggerPixelSort(target.Center, 1.05f, 0f, 0.12f, 0.28f, 0.18f);
        ScreenPostProcessSystem.TriggerFisheye(target.Center, -0.46f, 1.06f, 0.14f);
        ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 198, 128), 0.24f, 1, 16, target.Center);
        EffectDrawing.SpawnParallaxNeedleWave(target.Center, 42, 12f, 44f,
            new Color(255, 42, 92), new Color(118, 228, 255), lengthScale: 1.45f);
    }

    private void SpawnNextDepthLaserVolley(Player target)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        bool isHorizontal = (_p2VolleyCounter & 1) == 1;
        int pairIndex = _p2VolleyCounter / 2;

        float speedZ = MathHelper.Lerp(0.0285f, 0.0340f, Math.Clamp(pairIndex / 5f, 0f, 1f));
        byte colorKind = isHorizontal ? (byte)1 : (byte)(pairIndex % 2 == 0 ? 0 : 2);

        if (!isHorizontal)
        {
            const int halfCount = 4;
            const float spacing = 255f;
            float jitter = Main.rand.NextFloat(-88f, 88f);
            float centerX = target.Center.X + jitter;

            for (int i = -halfCount; i <= halfCount; i++)
            {
                float edgeFrac = MathF.Abs(i) / (float)halfCount;
                float spawnZ = MathHelper.Lerp(DepthLaserCenterSpawnZ, DepthLaserSideSpawnZ, MathF.Pow(edgeFrac, 1.08f));
                AddDepthLaser(new Vector2(centerX + i * spacing, target.Center.Y), isHorizontal: false, spawnZ, speedZ, colorKind);
            }
        }
        else
        {
            const int beamCount = 8;
            const float spacing = 205f;
            float jitter = Main.rand.NextFloat(-68f, 68f);
            float centerY = target.Center.Y + jitter;

            for (int i = 0; i < beamCount; i++)
            {
                float idx = i - (beamCount - 1) * 0.5f;
                float absIdx = MathF.Abs(idx);
                float spawnZ = absIdx switch
                {
                    <= 0.6f => DepthLaserCenterSpawnZ,
                    <= 1.6f => DepthLaserCenterSpawnZ - 0.08f,
                    <= 2.6f => MathHelper.Lerp(DepthLaserCenterSpawnZ, DepthLaserSideSpawnZ, 0.54f),
                    _ => DepthLaserSideSpawnZ
                };
                AddDepthLaser(new Vector2(target.Center.X, centerY + idx * spacing), isHorizontal: true, spawnZ, speedZ, colorKind);
            }
        }

        _p2VolleyCounter++;

        int nextGap = !isHorizontal
            ? Math.Max(42, 52 - pairIndex * 2)
            : Math.Max(74, 90 - pairIndex * 3);
        _p2NextLaserVolleyTick = _p2FallAttackTimer + nextGap;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with
            {
                Volume = 0.45f,
                Pitch = isHorizontal ? -0.15f : -0.32f
            }, target.Center);
        }

        NPC.netUpdate = true;
    }

    /// <summary>
    /// Генерирует 3D-срез собора-астролябии с нарастающей сакральной геометрией по 3 актам:
    ///   - Акт 1 (0..5.0 с): чистые Треугольники и Квадраты/Ромбы (дыхание витражной розы);
    ///   - Акт 2 (5.0..9.5 с): перекрытые Гексаграммы (Звезда Давида) и Ирис-Астролябия (под щелчки часов);
    ///   - Акт 3 (9.5..15.5 с): спиральные Лепестки-Ножницы и Двойной Калейдоскоп (под дуотон + штопор).
    /// Соединяет соседние срезы полным набором продольных 3D-струн (isLongitudinal: true)
    /// и выпускает золотисто-белые нити-натяжители прямо от Мины-звезды к новым вершинам!
    /// </summary>
    private void SpawnFullScreen3DWebSlice(Player target, float baseZOverride = -1f)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (_p2ConstellStarCount > MaxPhase2ConstellStars - 32 || _p2ConstellEdgeCount > MaxPhase2ConstellEdges - 72)
            return;

        int webAct = _p2FallAttackTimer >= Phase2ConstellSurgeTick
            ? 2
            : (_p2FallAttackTimer >= Phase2ConstellClockActTick ? 1 : 0);

        int subShape = (_p2ConstellCounter & 1);
        _p2LastConstellShape = webAct * 2 + subShape;

        byte primaryCol = (byte)(_p2ConstellCounter % 3);
        byte secondaryCol = (byte)((primaryCol + 1) % 3);
        byte tertiaryCol = (byte)((primaryCol + 2) % 3);

        float baseSpeedZ = MathHelper.Lerp(0.0245f, 0.0280f, Math.Clamp(_p2ConstellCounter / 12f, 0f, 1f));
        float speedZ = _p2WebSurgeActive ? baseSpeedZ * 1.30f : baseSpeedZ;

        float baseRot = (_p2ConstellCounter * (_p2WebSurgeActive ? 0.44f : 0.36f) + Main.rand.NextFloat(-0.12f, 0.12f)) - _p2SpaceRollAngle;
        float mirror = Main.rand.NextBool() ? 1f : -1f;

        Vector2 velLead = Vector2.Clamp(target.velocity * 24f, new Vector2(-240f), new Vector2(240f));
        Vector2 anchor = target.Center + velLead + Main.rand.NextVector2Circular(38f, 34f);
        float z0 = baseZOverride > 0f ? baseZOverride : ConstellBaseSpawnZ;

        Vector2 LocalPt(float x, float y) => new Vector2(x * mirror, y).RotatedBy(baseRot);

        const int ringCount = 7;
        Span<short> newExtended = stackalloc short[ringCount];
        Span<short> newOuter = stackalloc short[ringCount];
        Span<short> newMid = stackalloc short[ringCount];
        Span<short> tetherTargets = stackalloc short[8];
        int tetherTargetCount = 0;

        float extTwist = MathHelper.Pi / ringCount;
        for (int i = 0; i < ringCount; i++)
        {
            float ang = i * (MathHelper.TwoPi / ringCount) + extTwist + Main.rand.NextFloat(-0.06f, 0.06f);
            float rad = (i & 1) == 0 ? Main.rand.NextFloat(1980f, 2200f) : Main.rand.NextFloat(1860f, 2060f);
            float zOff = ((i & 1) == 0 ? -0.44f : -0.18f) + Main.rand.NextFloat(-0.06f, 0.06f);
            byte c = (i & 1) == 0 ? secondaryCol : primaryCol;
            newExtended[i] = AddConstellStar(anchor, LocalPt(MathF.Cos(ang) * rad, MathF.Sin(ang) * rad), z0 + zOff, speedZ, c);
        }

        for (int i = 0; i < ringCount; i++)
            AddConstellEdge(newExtended[i], newExtended[(i + 1) % ringCount], (i & 1) == 0 ? secondaryCol : primaryCol);

        for (int i = 0; i < ringCount; i++)
        {
            float ang = i * (MathHelper.TwoPi / ringCount) + Main.rand.NextFloat(-0.07f, 0.07f);
            float rad = (i & 1) == 0 ? Main.rand.NextFloat(1120f, 1300f) : Main.rand.NextFloat(1040f, 1200f);
            float zWave = ((i & 1) == 0 ? -0.52f : -0.26f) + Main.rand.NextFloat(-0.06f, 0.06f);
            byte c = (i & 1) == 0 ? primaryCol : secondaryCol;
            newOuter[i] = AddConstellStar(anchor, LocalPt(MathF.Cos(ang) * rad, MathF.Sin(ang) * rad), z0 + zWave, speedZ, c);
        }

        for (int i = 0; i < ringCount; i++)
        {
            AddConstellEdge(newOuter[i], newOuter[(i + 1) % ringCount], (i & 1) == 0 ? primaryCol : secondaryCol);
            AddConstellEdge(newOuter[i], newExtended[i], (i & 1) == 0 ? primaryCol : tertiaryCol);
        }

        float midTwist = MathHelper.Pi / ringCount;
        for (int i = 0; i < ringCount; i++)
        {
            float ang = i * (MathHelper.TwoPi / ringCount) + midTwist + Main.rand.NextFloat(-0.07f, 0.07f);
            float rad = Main.rand.NextFloat(540f, 725f);
            float zMidOff = webAct switch
            {
                1 => ((i & 1) == 0 ? -0.20f : 0.24f),
                2 => MathHelper.Lerp(-0.24f, 0.34f, i / (float)(ringCount - 1)),
                _ => ((i & 1) == 0 ? -0.10f : 0.14f)
            };
            byte c = (i % 3 == 0) ? tertiaryCol : ((i & 1) == 0 ? secondaryCol : primaryCol);
            newMid[i] = AddConstellStar(anchor, LocalPt(MathF.Cos(ang) * rad, MathF.Sin(ang) * rad), z0 + zMidOff, speedZ, c);
        }

        int openGapA = Main.rand.Next(ringCount);
        int openGapB = (openGapA + 3) % ringCount;
        for (int i = 0; i < ringCount; i++)
        {
            if (i != openGapA && i != openGapB)
                AddConstellEdge(newMid[i], newMid[(i + 1) % ringCount], (i & 1) == 0 ? secondaryCol : primaryCol);

            AddConstellEdge(newMid[i], newOuter[i], (i & 1) == 0 ? primaryCol : tertiaryCol);
        }

        // === ВНУТРЕННЯЯ САКРАЛЬНАЯ ГЕОМЕТРИЯ (НАРАСТАНИЕ ОТ АКТА 1 К АКТУ 3!) ===
        if (webAct == 0)
        {
            if (subShape == 0)
            {
                // Акт 1a: САКРАЛЬНЫЙ ТРЕУГОЛЬНИК
                const float triR = 315f;
                Span<short> tri = stackalloc short[3];
                for (int k = 0; k < 3; k++)
                {
                    float a = -MathHelper.PiOver2 + k * (MathHelper.TwoPi / 3f);
                    float zOff = 0.14f + k * 0.14f;
                    tri[k] = AddConstellStar(anchor, LocalPt(MathF.Cos(a) * triR, MathF.Sin(a) * triR), z0 + zOff, speedZ, (k == 0) ? tertiaryCol : primaryCol);
                    if (tetherTargetCount < tetherTargets.Length) tetherTargets[tetherTargetCount++] = tri[k];
                }
                AddConstellEdge(tri[0], tri[1], primaryCol);
                AddConstellEdge(tri[1], tri[2], secondaryCol);
                AddConstellEdge(tri[0], newMid[5], tertiaryCol);
                AddConstellEdge(tri[1], newMid[1], primaryCol);
                AddConstellEdge(tri[2], newMid[3], secondaryCol);
            }
            else
            {
                // Акт 1b: САКРАЛЬНЫЙ КВАДРАТ / ВИТРАЖНЫЙ РОМБ
                const float sqR = 325f;
                Span<short> sq = stackalloc short[4];
                for (int k = 0; k < 4; k++)
                {
                    float a = MathHelper.PiOver4 + k * MathHelper.PiOver2;
                    float zOff = (k & 1) == 0 ? 0.14f : 0.36f;
                    sq[k] = AddConstellStar(anchor, LocalPt(MathF.Cos(a) * sqR, MathF.Sin(a) * sqR), z0 + zOff, speedZ, (k & 1) == 0 ? primaryCol : secondaryCol);
                    if (tetherTargetCount < tetherTargets.Length) tetherTargets[tetherTargetCount++] = sq[k];
                }
                AddConstellEdge(sq[0], sq[1], primaryCol);
                AddConstellEdge(sq[2], sq[3], secondaryCol);
                AddConstellEdge(sq[0], newMid[0], tertiaryCol);
                AddConstellEdge(sq[1], newMid[2], primaryCol);
                AddConstellEdge(sq[2], newMid[4], secondaryCol);
                AddConstellEdge(sq[3], newMid[6], tertiaryCol);
            }
        }
        else if (webAct == 1)
        {
            if (subShape == 0)
            {
                // Акт 2a: ПЕРЕКРЫТАЯ ГЕКСАГРАММА (Звезда Давида — два встречных треугольника!)
                const float hexR = 355f;
                Span<short> tUp = stackalloc short[3];
                Span<short> tDn = stackalloc short[3];
                for (int k = 0; k < 3; k++)
                {
                    float aUp = -MathHelper.PiOver2 + k * (MathHelper.TwoPi / 3f);
                    float aDn = MathHelper.PiOver2 + k * (MathHelper.TwoPi / 3f);
                    tUp[k] = AddConstellStar(anchor, LocalPt(MathF.Cos(aUp) * hexR, MathF.Sin(aUp) * hexR), z0 + 0.08f, speedZ, primaryCol);
                    tDn[k] = AddConstellStar(anchor, LocalPt(MathF.Cos(aDn) * hexR, MathF.Sin(aDn) * hexR), z0 + 0.34f, speedZ, secondaryCol);
                    if (tetherTargetCount < tetherTargets.Length) tetherTargets[tetherTargetCount++] = tUp[k];
                    if (tetherTargetCount < tetherTargets.Length) tetherTargets[tetherTargetCount++] = tDn[k];
                }
                AddConstellEdge(tUp[0], tUp[1], primaryCol);
                AddConstellEdge(tUp[1], tUp[2], primaryCol);
                AddConstellEdge(tDn[0], tDn[1], secondaryCol);
                AddConstellEdge(tDn[2], tDn[0], secondaryCol);
                AddConstellEdge(tUp[0], newMid[5], tertiaryCol);
                AddConstellEdge(tUp[2], newMid[3], primaryCol);
                AddConstellEdge(tDn[0], newMid[1], secondaryCol);
                AddConstellEdge(tDn[1], newMid[6], tertiaryCol);
            }
            else
            {
                // Акт 2b: ИРИС АСТРОЛЯБИИ (4 парных угловых шеврона вокруг центра!)
                const float irisOuterR = 405f;
                const float irisInnerR = 235f;
                for (int k = 0; k < 4; k++)
                {
                    float aBase = k * MathHelper.PiOver2;
                    float zOff = (k & 1) == 0 ? 0.12f : 0.36f;
                    short sIn = AddConstellStar(anchor, LocalPt(MathF.Cos(aBase + 0.36f) * irisInnerR, MathF.Sin(aBase + 0.36f) * irisInnerR), z0 + zOff, speedZ, tertiaryCol);
                    short sOut = AddConstellStar(anchor, LocalPt(MathF.Cos(aBase - 0.18f) * irisOuterR, MathF.Sin(aBase - 0.18f) * irisOuterR), z0 + zOff + 0.18f, speedZ, (k & 1) == 0 ? primaryCol : secondaryCol);
                    AddConstellEdge(sIn, sOut, (k & 1) == 0 ? primaryCol : secondaryCol);
                    AddConstellEdge(sOut, newMid[(k * 2) % ringCount], tertiaryCol);
                    if (tetherTargetCount < tetherTargets.Length) tetherTargets[tetherTargetCount++] = sIn;
                }
            }
        }
        else
        {
            if (subShape == 0)
            {
                // Акт 3a: СПИРАЛЬНЫЕ ЛЕПЕСТКИ-НОЖНИЦЫ (калейдоскоп вокруг чистого кармана!)
                const int blades = 3;
                for (int k = 0; k < blades; k++)
                {
                    float a0 = k * (MathHelper.TwoPi / blades);
                    float a1 = a0 + 0.78f;
                    short pInner = AddConstellStar(anchor, LocalPt(MathF.Cos(a0) * 230f, MathF.Sin(a0) * 230f), z0 + 0.08f, speedZ, tertiaryCol);
                    short pTip = AddConstellStar(anchor, LocalPt(MathF.Cos(a1) * 440f, MathF.Sin(a1) * 440f), z0 + 0.44f, speedZ, (k & 1) == 0 ? primaryCol : secondaryCol);
                    AddConstellEdge(pInner, pTip, (k & 1) == 0 ? primaryCol : secondaryCol);
                    AddConstellEdge(pTip, newMid[(k * 2 + 1) % ringCount], tertiaryCol);
                    if (tetherTargetCount < tetherTargets.Length) tetherTargets[tetherTargetCount++] = pInner;
                    if (tetherTargetCount < tetherTargets.Length) tetherTargets[tetherTargetCount++] = pTip;
                }
            }
            else
            {
                // Акт 3b: ДВОЙНОЙ КАЛЕЙДОСКОП (смещённая по Z трёхлучевая турбина!)
                for (int k = 0; k < 3; k++)
                {
                    float aA = k * (MathHelper.TwoPi / 3f) + 0.25f;
                    float aB = aA + 0.92f;
                    short sA = AddConstellStar(anchor, LocalPt(MathF.Cos(aA) * 260f, MathF.Sin(aA) * 260f), z0 + 0.10f, speedZ, primaryCol);
                    short sB = AddConstellStar(anchor, LocalPt(MathF.Cos(aB) * 395f, MathF.Sin(aB) * 395f), z0 + 0.48f, speedZ, secondaryCol);
                    AddConstellEdge(sA, sB, primaryCol);
                    AddConstellEdge(sB, newMid[(k * 2) % ringCount], secondaryCol);
                    if (tetherTargetCount < tetherTargets.Length) tetherTargets[tetherTargetCount++] = sA;
                }
            }
        }

        // === ПОЛНЫЕ ПРОДОЛЬНЫЕ 3D-СТРУНЫ СОБОРА (isLongitudinal: true -> бегущая волна тока!) ===
        int twistStep = _p2SpaceRollDir >= 0f ? 1 : (ringCount - 1);

        if (_p2PrevExtendedCount > 0)
        {
            for (int i = 0; i < ringCount; i++)
            {
                short prevExt = _p2PrevExtendedRing[i % _p2PrevExtendedCount];
                short curExt = newExtended[(i + twistStep) % ringCount];
                if (prevExt >= 0 && curExt >= 0)
                    AddConstellEdge(prevExt, curExt, (i & 1) == 0 ? secondaryCol : primaryCol, isLongitudinal: true);
            }
        }

        if (_p2PrevOuterCount > 0)
        {
            for (int i = 0; i < ringCount; i++)
            {
                short prevStar = _p2PrevOuterRing[i % _p2PrevOuterCount];
                short curStar = newOuter[(i + twistStep) % ringCount];
                if (prevStar >= 0 && curStar >= 0)
                    AddConstellEdge(prevStar, curStar, (i & 1) == 0 ? primaryCol : secondaryCol, isLongitudinal: true);
            }
        }

        if (_p2PrevMidCount > 0)
        {
            for (int i = 0; i < ringCount; i++)
            {
                short prevMid = _p2PrevMidRing[i % _p2PrevMidCount];
                short curMid = newMid[i];
                if (prevMid >= 0 && curMid >= 0)
                    AddConstellEdge(prevMid, curMid, (i & 1) == 0 ? tertiaryCol : secondaryCol, isLongitudinal: true);
            }
        }

        // === МИНА-ЗВЕЗДА ФИЗИЧЕСКИ «ПЛЕТЁТ» СРЕЗ: выстреливает золотисто-белые нити-натяжители к вершинам! ===
        int tCap = Math.Min(6, tetherTargetCount);
        for (int i = 0; i < tCap; i++)
            AddMinaWeaveTether(tetherTargets[i], tertiaryCol, maxAge: _p2WebSurgeActive ? 14 : 17, isFlipBurst: false);
        for (int i = 0; i < 2; i++)
            AddMinaWeaveTether(newMid[(i * 3 + _p2ConstellCounter) % ringCount], primaryCol, maxAge: 15, isFlipBurst: false);

        _p2PrevMidCount = ringCount;
        for (int i = 0; i < ringCount; i++)
            _p2PrevMidRing[i] = newMid[i];

        _p2PrevOuterCount = ringCount;
        for (int i = 0; i < ringCount; i++)
            _p2PrevOuterRing[i] = newOuter[i];

        _p2PrevExtendedCount = ringCount;
        for (int i = 0; i < ringCount; i++)
            _p2PrevExtendedRing[i] = newExtended[i];

        _p2ConstellCounter++;
        int baseGap = Math.Max(46, 54 - _p2ConstellCounter / 2);
        int nextGap = _p2WebSurgeActive ? (int)MathF.Round(baseGap / 1.30f) : baseGap;
        _p2NextConstellTick = _p2FallAttackTimer + nextGap;

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.36f, Pitch = _p2WebSurgeActive ? 0.42f : 0.24f }, target.Center);

        NPC.netUpdate = true;
    }

    private void RunPhase2AbyssalPressure(Player target)
    {
        if (_p2FallAttackActive)
        {
            _p2FallAttackTimer++;

            if (_p2FallAttackTimer < Phase2ConstellStartTicks &&
                _p2FallAttackTimer >= _p2NextLaserVolleyTick &&
                _p2FallAttackTimer <= Phase2LaserStopSpawnTicks)
            {
                SpawnNextDepthLaserVolley(target);
            }

            if (_p2FallAttackTimer == Phase2ConstellStartTicks)
            {
                EnterPhase2ConstellationsSubphase(target);
            }

            if (_p2FallAttackTimer == Phase2ConstellSurgeTick && !_p2WebSurgeActive)
            {
                TriggerPhase2FinalSixSecondSurge(target);
            }

            // АКТ 2 (5.0..9.5 с): ЩЕЛЧКИ АСТРОНОМИЧЕСКИХ ЧАСОВ каждые ~1.3 с (3-тиковое зависание + резкий доворот на 38°!)
            if (_p2FallAttackTimer >= Phase2ConstellClockActTick &&
                _p2FallAttackTimer < Phase2ConstellSurgeTick - 12 &&
                _p2FallAttackTimer >= _p2NextWebClockSnapTick)
            {
                _p2NextWebClockSnapTick = _p2FallAttackTimer + 78;
                _p2WebClockFreezeTicks = 3;
                _p2WebSnapAngleRemaining = _p2SpaceRollDir * 0.66f;
                _p2WebSnapGlint = 1.0f;
                TriggerMinaStarClockWhip();

                int linked = 0;
                for (int i = 0; i < _p2PrevMidCount && linked < 4; i += 2)
                {
                    if (_p2PrevMidRing[i] >= 0)
                    {
                        AddMinaWeaveTether(_p2PrevMidRing[i], colorKind: 2, maxAge: 14, isFlipBurst: false);
                        linked++;
                    }
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Tink with
                    {
                        Volume = 0.96f,
                        Pitch = 0.66f,
                        PitchVariance = 0f,
                        MaxInstances = 1,
                        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
                    }, target.Center);
                    SoundEngine.PlaySound(SoundID.Item29 with
                    {
                        Volume = 0.72f,
                        Pitch = 0.44f,
                        PitchVariance = 0f,
                        MaxInstances = 1,
                        SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
                    }, target.Center);
                    PulseCamera(target.Center, new Vector2(_p2SpaceRollDir, 0f), 11f, 16f, 10);
                    ScreenPostProcessSystem.RequestFocusWarp(target.Center, 0.72f, powerScale: 0.16f, maxRadius: 0.45f);
                }
            }

            // АКТ 3 — МОМЕНТ ИНВЕРСИИ (RED+BLACK, 1645):
            // Мина-звезда проносится по дуге и ФИЗИЧЕСКИ ПЕРЕВОРАЧИВАЕТ направление вращения всей паутины!
            if (_p2FallAttackTimer == Phase2ConstellInvertTick)
            {
                _p2SpaceRollDir = -_p2SpaceRollDir;
                _p2WebSnapGlint = 1.0f;
                _p2WebSnapAngleRemaining = _p2SpaceRollDir * 0.42f;
                TriggerMinaStarInversionSweep(target);

                for (int i = 0; i < _p2PrevMidCount; i++)
                    if (_p2PrevMidRing[i] >= 0)
                        AddMinaWeaveTether(_p2PrevMidRing[i], colorKind: 0, maxAge: 22, isFlipBurst: true);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.98f, Pitch = 0.28f }, target.Center);
                    SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.92f, Pitch = -0.18f }, target.Center);
                    PulseCamera(target.Center, Vector2.UnitY, 15f, 18f, 14);
                }
            }
            else if (_p2FallAttackTimer == Phase2ConstellBwExitTick && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.85f, Pitch = 0.62f }, target.Center);
                SoundEngine.PlaySound(SoundID.Tink with { Volume = 0.80f, Pitch = 0.70f }, target.Center);
            }

            if (_p2FallAttackTimer > Phase2ConstellStartTicks &&
                _p2FallAttackTimer >= _p2NextConstellTick &&
                _p2FallAttackTimer <= Phase2ConstellStopSpawnTicks)
            {
                SpawnFullScreen3DWebSlice(target);
            }

            if (_p2FallAttackTimer >= Phase2FallAttackDurationTicks)
            {
                // Сразу ПОСЛЕ 3D-паутины: выход из формы звезды и мгновенный запуск Скоростного Лазерного Коридора!
                _p2FallAttackActive = false;
                _p2FallAttackTimer = 0;
                _p2WebSurgeActive = false;
                _p2BlackHoleCenterBlend = 0f;
                _p2ForwardTwistFactor = 0f;
                SetMinaStarForm(false, NPC.Center);
                if (Main.netMode != NetmodeID.MultiplayerClient)
                    BeginPhase2LaserCorridorAttack(target);
            }
        }
        else if (_p2CorridorAttackActive)
        {
            StepPhase2CorridorChoreography(target);
        }
        else if (_p2StarfallAttackActive)
        {
            _p2StarfallTimer++;

            if (_p2StarfallTimer == Phase2StarfallFlipTick)
            {
                TriggerPhase2StarfallFlipSnap(target);
            }
            else if (_p2StarfallTimer == Phase2StarfallTornadoTick)
            {
                _p2TiltAngleCurrent = MathHelper.WrapAngle(_p2TiltAngleCurrent);
                _p2SpaceRollAngle = MathHelper.WrapAngle(_p2SpaceRollAngle);
                _p2TornadoCenter = target.Center;
                NPC.damage = Balance.BaseContactDamage;
                _p2AggressiveHoverCooldown = 14;
                SetAnimState(MinaAnimState.Hover, forceRestart: true);
                TriggerPhase2TornadoTransitionVfx(target);
            }
            else if (_p2StarfallTimer == Phase2StarfallTornadoEndTick)
            {
                CancelActivePhase2DuelMovesForMeditation();
                ResetAttackTransientState();
                NPC.damage = 0;
                SetAnimState(MinaAnimState.Meditation, forceRestart: true);
                _p2LastRedRainWorldX = float.NaN;
                NPC.netUpdate = true;
            }
            else if (_p2StarfallTimer == Phase2StarfallRainStartTick && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Volume = 0.92f, Pitch = -0.22f }, target.Center);
                SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.78f, Pitch = 0.35f }, target.Center);
                PulseCamera(target.Center, Vector2.UnitY, 14f, 16f, 14);
                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 224, 232), 0.28f, 1, 12, target.Center);
            }
            else if (_p2StarfallTimer >= Phase2StarfallTotalTicks)
            {
                _p2StarfallAttackActive = false;
                _p2StarfallTimer = 0;
                _p2NextSpecialIndex = 0;
                _p2FallCooldownTicks = Phase2BetweenSpecialsTicks;
                NPC.damage = Balance.BaseContactDamage;
                _p2AggressiveHoverCooldown = 26;
                SetAnimState(MinaAnimState.Hover, forceRestart: true);
                NPC.netUpdate = true;
            }
        }
        else
        {
            if (_p2OpeningBallisticTicks > 0)
                _p2OpeningBallisticTicks--;

            if (Main.netMode != NetmodeID.MultiplayerClient && --_p2FallCooldownTicks <= 0)
            {
                _p2OpeningBallisticTicks = 0;
                if (_p2NextSpecialIndex == 0)
                    BeginPhase2AbyssalFallAttack(target);
                else
                    BeginPhase2StarfallTornadoAttack(target);
            }
        }

        // Во время 3D-паутины Мина превращается в летающую звезду (не атакует);
        // во время падающих звёзд (0..10 с) спокойно парит в медитации (не атакует)!
        if (IsPhase2ChannelingAttack)
        {
            _palmAge = 0;
            NPC.damage = 0;
            if (IsPhase2ConstellationsActive)
            {
                if (!_p2MinaStarFormActive)
                    SetMinaStarForm(true, NPC.Center);
                TickMinaStarFormFlight(target);
            }
            else
            {
                if (_p2MinaStarFormActive)
                    SetMinaStarForm(false, NPC.Center);
                SetAnimState(MinaAnimState.Meditation);
                float swayX = MathF.Sin(_stateTimer * 0.028f) * 260f;
                float swayY = -285f + MathF.Cos(_stateTimer * 0.045f) * 34f;
                Vector2 vantage = target.Center + new Vector2(swayX, swayY);
                Vector2 toVantage = vantage - NPC.Center;
                if (toVantage.Length() > 24f)
                    toVantage = Vector2.Normalize(toVantage) * 24f;
                NPC.velocity = Vector2.Lerp(NPC.velocity, toVantage, 0.10f);
                NPC.spriteDirection = target.Center.X >= NPC.Center.X ? 1 : -1;
            }
            return;
        }

        if (_p2MinaStarFormActive)
            SetMinaStarForm(false, NPC.Center);

        RunPhase2DuelChoreography(target);
    }

    private void BuildPhase2DrawSnapshots(out int lCount, out int sCount, out int eCount, out int stCount)
    {
        lCount = _p2LaserCount;
        for (int i = 0; i < lCount; i++)
        {
            ref readonly AbyssDepthLaser l = ref _p2Lasers[i];
            _p2LaserSnapBuf[i] = new EffectDrawing.AbyssDepthLaserSnapshot(
                l.TargetWorld, l.IsHorizontal, l.DepthZ, l.SpawnDepthZ, l.PlaneFlash, l.Seed, l.ColorKind
            );
        }

        sCount = _p2ConstellStarCount;
        for (int i = 0; i < sCount; i++)
        {
            ref readonly AbyssConstellStar s = ref _p2ConstellStars[i];
            _p2StarSnapBuf[i] = new EffectDrawing.AbyssConstellStarSnapshot(
                GetConstellStarWorldAtZ1(in s), s.DepthZ, s.SpawnDepthZ, s.PlaneFlash, s.Seed, s.ColorKind
            );
        }

        eCount = _p2ConstellEdgeCount;
        for (int i = 0; i < eCount; i++)
        {
            ref readonly AbyssConstellEdge e = ref _p2ConstellEdges[i];
            ref readonly AbyssConstellStar sA = ref _p2ConstellStars[e.StarA];
            ref readonly AbyssConstellStar sB = ref _p2ConstellStars[e.StarB];
            _p2EdgeSnapBuf[i] = new EffectDrawing.AbyssConstellEdgeSnapshot(
                GetConstellStarWorldAtZ1(in sA), sA.DepthZ,
                GetConstellStarWorldAtZ1(in sB), sB.DepthZ,
                Math.Max(sA.SpawnDepthZ, sB.SpawnDepthZ),
                e.Seed, e.ColorKind, e.IsLongitudinal
            );
        }

        stCount = _p2ShootingStarCount;
        for (int i = 0; i < stCount; i++)
        {
            ref readonly AbyssShootingStar st = ref _p2ShootingStars[i];
            float cueStrength = 0f;
            float passWorldY = st.Position.Y;

            if (st.IsCombatTornadoStar && _p2TornadoVisual01 > 0.05f)
            {
                // Пока боевая звезда заходит справа (-0.65..+1.50 рад), показываем подсказку на её точной высоте пролёта!
                float a = st.OrbitAngle;
                if (a >= -0.65f && a <= 1.50f)
                {
                    float fadeIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp((a + 0.65f) / 0.55f, 0f, 1f));
                    float fadeOut = MathHelper.SmoothStep(0f, 1f, Math.Clamp((1.50f - a) / 0.55f, 0f, 1f));
                    cueStrength = fadeIn * fadeOut * _p2TornadoVisual01;
                    passWorldY = _p2TornadoCenter.Y + st.OrbitYOffset + st.OrbitArcDip;
                }
            }

            _p2ShootingSnapBuf[i] = new EffectDrawing.AbyssShootingStarSnapshot(
                st.Position, st.DepthZ, st.Velocity, GetShootingStarAlpha(in st), st.SizeScale, st.Seed, st.ColorKind,
                i * ShootingStarTrailLen, st.TrailCount, cueStrength, passWorldY
            );
        }
    }

    internal void DrawPhase2AbyssBackgroundLayer(SpriteBatch sb, int viewportWidth, int viewportHeight)
    {
        if (!IsPhase2AbyssActive)
            return;

        BuildPhase2DrawSnapshots(out int lCount, out int sCount, out int eCount, out int stCount);
        BuildPhase2DuelSnapshots(out var ambushSnap, out int trailCount, out _, out _);
        BuildPhase2CorridorSnapshots(out int corrCount);

        float bhIntensity = _p2WebSurgeActive ? 1.14f : (_p2CorridorAttackActive ? 1.08f : (_p2TornadoVisual01 > 0.1f ? 1.06f : 0.98f));

        EffectDrawing.DrawPhase2AbyssBackground(
            sb: sb,
            opacity: _p2AbyssFade,
            fallOffsetZ: _p2FallOffsetZ,
            fallSpeed01: _p2FallSpeed01,
            spaceRollAngle: _p2SpaceRollAngle,
            lasers: _p2LaserSnapBuf.AsSpan(0, lCount),
            constellStars: _p2StarSnapBuf.AsSpan(0, sCount),
            constellEdges: _p2EdgeSnapBuf.AsSpan(0, eCount),
            shootingStars: _p2ShootingSnapBuf.AsSpan(0, stCount),
            shootingTrailBuffer: _p2ShootingTrails,
            viewportWidth: viewportWidth,
            viewportHeight: viewportHeight,
            forwardTwistPerZ: _p2ForwardTwistFactor * _p2SpaceRollDir,
            blackHoleScale: _p2BlackHoleScale,
            blackHoleTiltRad: _p2BlackHoleTilt,
            blackHoleIntensity: bhIntensity,
            blackHoleAnchorWorld: _p2BlackHoleAnchorWorld,
            bgDriftOffset: _p2BgDriftOffset,
            tornadoIntensity: _p2TornadoVisual01,
            ambush: ambushSnap,
            ambushBallisticTrail: _p2AmbushBallisticTrail.AsSpan(0, trailCount),
            corridorLayers: _p2CorridorSnapBuf.AsSpan(0, corrCount),
            blackHoleCenterBlend: _p2BlackHoleCenterBlend,
            webGlint01: _p2WebSnapGlint,
            webSurgeBoost: _p2WebSurgeActive ? 1.0f : 0f
        );
    }

    internal void DrawPhase2AbyssForegroundLayer(SpriteBatch sb, int canvasWidth, int canvasHeight)
    {
        if (!IsPhase2AbyssActive)
            return;

        BuildPhase2DrawSnapshots(out int lCount, out int sCount, out int eCount, out int stCount);
        BuildPhase2DuelSnapshots(out var ambushSnap, out int trailCount, out var rhythmSnap, out var starFormSnap);
        BuildPhase2CorridorSnapshots(out int corrCount);

        int tetherCount = 0;
        for (int i = 0; i < _p2WeaveTetherCount; i++)
        {
            ref readonly MinaWeaveTether wt = ref _p2WeaveTethers[i];
            if ((uint)wt.StarIndex >= (uint)_p2ConstellStarCount)
                continue;
            ref readonly AbyssConstellStar targetStar = ref _p2ConstellStars[wt.StarIndex];
            float p01 = Math.Clamp(wt.Age / (float)Math.Max(1, wt.MaxAge), 0f, 1f);
            float fadeOut = MathHelper.SmoothStep(1f, 0f, Math.Clamp((p01 - 0.55f) / 0.45f, 0f, 1f));
            _p2WeaveTetherSnapBuf[tetherCount++] = new EffectDrawing.AbyssWeaveTetherSnapshot(
                MinaWorld: NPC.Center,
                TargetWorld: GetConstellStarWorldAtZ1(in targetStar),
                TargetZ: targetStar.DepthZ,
                Progress01: p01,
                Alpha: fadeOut,
                ColorKind: wt.ColorKind,
                IsFlipBurst: wt.IsFlipBurst
            );
        }

        EffectDrawing.DrawPhase2AbyssForeground(
            sb: sb,
            opacity: _p2AbyssFade,
            fallOffsetZ: _p2FallOffsetZ,
            fallSpeed01: _p2FallSpeed01,
            spaceRollAngle: _p2SpaceRollAngle,
            lasers: _p2LaserSnapBuf.AsSpan(0, lCount),
            constellStars: _p2StarSnapBuf.AsSpan(0, sCount),
            constellEdges: _p2EdgeSnapBuf.AsSpan(0, eCount),
            shootingStars: _p2ShootingSnapBuf.AsSpan(0, stCount),
            shootingTrailBuffer: _p2ShootingTrails,
            canvasWidth: canvasWidth,
            canvasHeight: canvasHeight,
            forwardTwistPerZ: _p2ForwardTwistFactor * _p2SpaceRollDir,
            bgDriftOffset: _p2BgDriftOffset,
            tornadoIntensity: _p2TornadoVisual01,
            blackHoleAnchorWorld: _p2BlackHoleAnchorWorld,
            ambush: ambushSnap,
            ambushBallisticTrail: _p2AmbushBallisticTrail.AsSpan(0, trailCount),
            rhythm: rhythmSnap,
            corridorLayers: _p2CorridorSnapBuf.AsSpan(0, corrCount),
            minaStarForm: starFormSnap,
            minaStarTrail: _p2MinaStarTrail,
            webGlint01: _p2WebSnapGlint,
            webSurgeBoost: _p2WebSurgeActive ? 1.0f : 0f,
            weaveTethers: _p2WeaveTetherSnapBuf.AsSpan(0, tetherCount)
        );
    }
}
