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

/// <summary>
/// Форма изумрудно-зелёной звёздочки игрока во время Phase3Transition:
/// - В обоих актах: `W/A/S/D` = свободное отзывчивое движение по арене (W — ВВЕРХ!);
/// - `SPACEBAR` = ФОРСАЖ: в Акте 1 ускоряет Z-полёт вперёд (×1.92), в Акте 2 ускоряет звёздочку на +40%!
/// </summary>
public sealed class MinaPhase3StarPlayer : ModPlayer
{
    private const int StarTrailCap = 14;
    private readonly Vector2[] _starTrail = new Vector2[StarTrailCap];
    private int _starTrailCount;
    private Vector2 _starVel;
    private int _hurtFlashTicks;
    private int _dashImpulseTicks;
    private Vector2 _dashImpulseDir;

    public bool StarFormActive { get; private set; }
    public bool HoldingSpaceBoost { get; private set; }
    public bool IsHurtFlashing => _hurtFlashTicks > 0;
    public Vector2 StarVelocity => _starVel;

    internal ReadOnlySpan<Vector2> TrailSpan => _starTrail.AsSpan(0, _starTrailCount);

    internal void NotifyStarHit() => _hurtFlashTicks = 18;

    internal void TriggerStarDashBurst(Vector2 dir)
    {
        if (!StarFormActive) return;
        _dashImpulseDir = dir.SafeNormalize(Vector2.UnitX);
        _dashImpulseTicks = 8;
        _starVel = _dashImpulseDir * 24f;
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (!StarFormActive || drawInfo.drawPlayer.dead)
            return;

        foreach (PlayerDrawLayer layer in PlayerDrawLayerLoader.Layers)
            layer.Hide();
    }

    public override bool CanUseItem(Item item)
    {
        if (StarFormActive)
            return false;
        return base.CanUseItem(item);
    }

    public override void PreUpdateMovement()
    {
        bool active = MinaScenePass.TryGetPhase3TransitionBoss(out MinaTheWitchBoss? boss) && !Player.dead;
        if (!active || boss == null)
        {
            if (StarFormActive)
            {
                StarFormActive = false;
                HoldingSpaceBoost = false;
                _starVel = Vector2.Zero;
                _starTrailCount = 0;
                _dashImpulseTicks = 0;
            }
            return;
        }

        if (!StarFormActive)
        {
            StarFormActive = true;
            _starVel = Vector2.Zero;
            _starTrailCount = 1;
            _starTrail[0] = Player.Center;
            _dashImpulseTicks = 0;
        }

        if (Player.mount.Active)
            Player.mount.Dismount(Player);
        Player.RemoveAllGrapplingHooks();

        Player.gravity = 0f;
        Player.maxFallSpeed = 0f;
        Player.noFallDmg = true;
        Player.ignoreWater = true;
        Player.velocity = Vector2.Zero;
        Player.fallStart = (int)(Player.position.Y / 16f);
    }

    public override void PostUpdate()
    {
        if (_hurtFlashTicks > 0)
            _hurtFlashTicks--;

        if (!StarFormActive || Player.dead)
            return;

        if (!MinaScenePass.TryGetPhase3TransitionBoss(out MinaTheWitchBoss? boss) || boss == null)
        {
            StarFormActive = false;
            HoldingSpaceBoost = false;
            return;
        }

        bool isAct1 = boss.Phase3Stage == 2;
        bool isAct2 = boss.Phase3Stage == 4;
        HoldingSpaceBoost = (isAct1 || isAct2) && Player.controlJump;

        // W всегда отвечает за движение ВВЕРХ, а SPACEBAR (controlJump) — за ФОРСАЖ!
        int dx = (Player.controlRight ? 1 : 0) - (Player.controlLeft ? 1 : 0);
        int dy = (Player.controlDown ? 1 : 0) - (Player.controlUp ? 1 : 0);
        Vector2 input = new(dx, dy);
        if (input.LengthSquared() > 0.01f)
            input.Normalize();

        if (_dashImpulseTicks > 0)
        {
            _dashImpulseTicks--;
            _starVel = Vector2.Lerp(_starVel, _dashImpulseDir * 22f, 0.35f);
        }
        else if (input.LengthSquared() > 0.01f)
        {
            // В Акте 2 базовая скорость поднята ещё на +30% (28.76 px/тик),
            // а при удержании SPACEBAR сверху сохраняется ещё +40% (~40.26 px/тик)!
            float baseSpd = isAct1 ? 14.8f : (15.8f * 1.40f * 1.30f);
            float maxSpd = (isAct2 && HoldingSpaceBoost) ? (baseSpd * 1.40f) : baseSpd;
            float accelLerp = isAct2 ? (HoldingSpaceBoost ? 0.50f : 0.42f) : 0.31f;
            _starVel = Vector2.Lerp(_starVel, input * maxSpd, accelLerp);
        }
        else
        {
            _starVel *= isAct2 ? 0.78f : 0.84f;
            if (_starVel.LengthSquared() < 0.04f)
                _starVel = Vector2.Zero;
        }

        Vector2 arenaCenter = boss.Phase3ArenaCenter;
        float halfW = MinaTheWitchBoss.Phase3ArenaHalfWidthPx;
        float halfH = MinaTheWitchBoss.Phase3ArenaHalfHeightPx;

        Vector2 nextCenter = Player.Center + _starVel;
        nextCenter.X = Math.Clamp(nextCenter.X, arenaCenter.X - halfW, arenaCenter.X + halfW);
        nextCenter.Y = Math.Clamp(nextCenter.Y, arenaCenter.Y - halfH, arenaCenter.Y + halfH);

        Player.Center = nextCenter;
        Player.velocity = Vector2.Zero;
        Player.fallStart = (int)(Player.position.Y / 16f);
        Player.GetModPlayer<MinaAntiCheesePlayer>().SyncRelocatedPosition(nextCenter);

        int newCount = Math.Min(StarTrailCap, _starTrailCount + 1);
        for (int k = newCount - 1; k > 0; k--)
            _starTrail[k] = _starTrail[k - 1];
        _starTrail[0] = nextCenter;
        _starTrailCount = newCount;
    }
}

/// <summary>
/// Декларативные типы волн Акта 2 (ознакомительные 6с + основные тяжёлые комбинации).
/// </summary>
public enum Phase3Act2WaveKind : byte
{
    // === ОЗНАКОМИТЕЛЬНЫЕ ВОЛНЫ (ПЕРВЫЕ ~6 СЕКУНД АКТА 2) ===
    Intro_SingleHorizontalWall = 0,   // 1 простая горизонтальная стена (вверх или вниз)
    Intro_SingleSideWall = 1,         // 1 простая боковая стена (влево или вправо)
    Intro_PairOpposingWalls = 2,      // 2 простые стены подряд (горизонталь -> бок)
    Intro_PairWallThenTriangle = 3,   // Простая стена -> одиночный угловой треугольник
    Intro_PairWallThenRing45 = 4,     // Простая стена -> одиночное кольцо с широким карманом
    Intro_PairTwoTriangles = 5,       // 2 одиночных отражённых треугольника с комфортным зазором

    // === ОСНОВНЫЕ ТЯЖЁЛЫЕ КОМБИНАЦИИ (ПОСЛЕ 6 СЕК ОЗНАКОМЛЕНИЯ) ===
    ClassicSpiral360 = 10,            // 8 колец с шагом 45° (чуть просторнее: zOffset = k * 0.94f)
    TriangleCascade4 = 11,            // 4 отражённых треугольника подряд (старт TL)
    TriangleFlurry5 = 12,             // 5 быстрых отражённых треугольников
    DoubleMovingPocket = 13,          // Движущийся карман X -> Y
    GridThenWall = 14,                // Сетка 3x3 -> Горизонтальный заслон
    DoubleGridCascade = 15,           // 2 смещённые сетки 3x3 подряд
    DoubleTriCutoutCircles = 16,      // 2 встречных круга с 3 треугольными вырезами (смещены на 60°)
    CornerWallThenTriangle = 17,      // Г-стена -> Отражённый треугольник
    TriangleRing45Sandwich = 18,      // Треугольник -> 45°-Кольцо -> Обратный треугольник
    TwinSidesSlotMoving = 19,         // Двойные боковые -> Щель -> Движущийся карман
    TriCutoutThenGrid = 20,           // Круг с 3 вырезами -> 45°-Кольцо -> Сетка 3x3
    MovingPocketTriangleCombo = 21    // Движущийся карман -> 2 отражённых треугольника
}

/// <summary>
/// Иммутабельный декларативный профиль последовательности фигур Акта 2 (без хардкода в логике):
/// каждый профиль открывается ~6-секундной ознакомительной фазой (IntroWaves),
/// а затем переходит в уникальную череду тяжёлых комбинаций (MainWaves).
/// </summary>
public sealed record Phase3Act2Profile(
    string Name,
    Phase3Act2WaveKind[] IntroWaves,
    Phase3Act2WaveKind[] MainWaves,
    float SpeedMultiplier = 1.0f
)
{
    public static readonly Phase3Act2Profile[] All =
    [
        // ПРОФИЛЬ 0 — «Зеркальный Клинок» (треугольные каскады, 360°-спираль, сетки и движущиеся карманы)
        new Phase3Act2Profile(
            Name: "Mirror Blade",
            IntroWaves: [Phase3Act2WaveKind.Intro_SingleHorizontalWall, Phase3Act2WaveKind.Intro_PairWallThenTriangle],
            MainWaves:
            [
                Phase3Act2WaveKind.TriangleCascade4,
                Phase3Act2WaveKind.ClassicSpiral360,
                Phase3Act2WaveKind.GridThenWall,
                Phase3Act2WaveKind.DoubleMovingPocket,
                Phase3Act2WaveKind.TriangleFlurry5,
                Phase3Act2WaveKind.DoubleTriCutoutCircles,
                Phase3Act2WaveKind.ClassicSpiral360,
                Phase3Act2WaveKind.TriangleRing45Sandwich
            ],
            SpeedMultiplier: 1.00f
        ),

        // ПРОФИЛЬ 1 — «Небесная Спираль» (акцент на 360°-спирали, круги с 3 вырезами и отражённые треугольники)
        new Phase3Act2Profile(
            Name: "Celestial Spiral",
            IntroWaves: [Phase3Act2WaveKind.Intro_SingleSideWall, Phase3Act2WaveKind.Intro_PairWallThenRing45],
            MainWaves:
            [
                Phase3Act2WaveKind.ClassicSpiral360,
                Phase3Act2WaveKind.DoubleTriCutoutCircles,
                Phase3Act2WaveKind.TriangleCascade4,
                Phase3Act2WaveKind.DoubleGridCascade,
                Phase3Act2WaveKind.TwinSidesSlotMoving,
                Phase3Act2WaveKind.ClassicSpiral360,
                Phase3Act2WaveKind.TriangleFlurry5,
                Phase3Act2WaveKind.CornerWallThenTriangle
            ],
            SpeedMultiplier: 1.00f
        ),

        // ПРОФИЛЬ 2 — «Решётка Астролябии» (движущиеся карманы, двойные 3x3-сетки и перехлёсты)
        new Phase3Act2Profile(
            Name: "Astrolabe Lattice",
            IntroWaves: [Phase3Act2WaveKind.Intro_SingleHorizontalWall, Phase3Act2WaveKind.Intro_PairOpposingWalls],
            MainWaves:
            [
                Phase3Act2WaveKind.DoubleMovingPocket,
                Phase3Act2WaveKind.DoubleGridCascade,
                Phase3Act2WaveKind.TriangleCascade4,
                Phase3Act2WaveKind.TwinSidesSlotMoving,
                Phase3Act2WaveKind.ClassicSpiral360,
                Phase3Act2WaveKind.TriangleRing45Sandwich,
                Phase3Act2WaveKind.TriangleFlurry5,
                Phase3Act2WaveKind.DoubleTriCutoutCircles
            ],
            SpeedMultiplier: 1.02f
        ),

        // ПРОФИЛЬ 3 (НОВЫЙ) — «Осколки Призмы» (3-вырезные круги, связки карманов с треугольниками и спираль)
        new Phase3Act2Profile(
            Name: "Shattered Prism",
            IntroWaves: [Phase3Act2WaveKind.Intro_SingleSideWall, Phase3Act2WaveKind.Intro_PairTwoTriangles],
            MainWaves:
            [
                Phase3Act2WaveKind.DoubleTriCutoutCircles,
                Phase3Act2WaveKind.MovingPocketTriangleCombo,
                Phase3Act2WaveKind.ClassicSpiral360,
                Phase3Act2WaveKind.TriangleFlurry5,
                Phase3Act2WaveKind.TriCutoutThenGrid,
                Phase3Act2WaveKind.DoubleMovingPocket,
                Phase3Act2WaveKind.CornerWallThenTriangle,
                Phase3Act2WaveKind.TriangleRing45Sandwich
            ],
            SpeedMultiplier: 1.02f
        ),

        // ПРОФИЛЬ 4 (НОВЫЙ) — «Вихрь Бездны» (Г-манёвры, 3-вырезные комбо, скользящие пролёты и быстрый финиш)
        new Phase3Act2Profile(
            Name: "Abyssal Vortex",
            IntroWaves: [Phase3Act2WaveKind.Intro_SingleHorizontalWall, Phase3Act2WaveKind.Intro_PairWallThenRing45],
            MainWaves:
            [
                Phase3Act2WaveKind.CornerWallThenTriangle,
                Phase3Act2WaveKind.TriCutoutThenGrid,
                Phase3Act2WaveKind.DoubleMovingPocket,
                Phase3Act2WaveKind.ClassicSpiral360,
                Phase3Act2WaveKind.TriangleCascade4,
                Phase3Act2WaveKind.MovingPocketTriangleCombo,
                Phase3Act2WaveKind.DoubleGridCascade,
                Phase3Act2WaveKind.TwinSidesSlotMoving
            ],
            SpeedMultiplier: 1.03f
        )
    ];
}

public sealed partial class MinaTheWitchBoss
{
    // === КОНСТАНТЫ PHASE 3 TRANSITION (45.0 СЕКУНД В СУММЕ: Акт 2 удлинён ещё на +10 с!) ===
    internal const float Phase3ArenaHalfWidthPx = 530f;
    internal const float Phase3ArenaHalfHeightPx = 295f;

    private const int Phase3TransTotalTicks = 2700;          // 45.0 с ровно (+10 с к Акту 2!)
    private const int Phase3WhiteoutTicks = 90;              // 1.5 с — полностью белый экран
    private const float Phase3Act1TargetDist = 360f;         // ~6.0 с с зажатым SPACEBAR (360 / 1.00), ~10.7 с без него!
    private const int Phase3Act1HardCapTicks = 720;          // макс 12.0 с на Акт 1
    private const int Phase3Act1HintDurationTicks = 165;     // ~2.75 с надпись "SPACEBAR MOVE FASTER" в Акте 1
    private const int Phase3Act2HintDurationTicks = 180;     // 3.0 с надпись "SPACEBAR MOVE FASTER" в Акте 2!
    private const int Phase3WebSurgeDurationTicks = 120;     // 2.0 с — сильное ускорение паутины с ease-in (БЕЗ телепортации!)
    private const int Phase3FlickerTicks = 24;               // 0.40 с — 4 резких переключения RED+BLACK <-> BLACK+RED!
    private const int Phase3Act2CalmLeadTicks = 90;          // 1.5 с — чистый вход в туманность перед 6с ознакомлением
    private const int Phase3Act2BallisticDelayTicks = 355;   // После ~6.0 с ознакомительной фазы -> баллистика ведьмы каждые 2.0 с!
    private const int Phase3Act2BallisticIntervalTicks = 120;// 2.0 с между баллистическими рывками ведьмы!

    private const float Phase3WebSpawnZ = 6.20f;
    private const float Phase3BlockSpawnZ = 5.45f;
    private const float Phase3ActiveZMin = 0.92f;
    private const float Phase3ActiveZMax = 1.08f;
    private const float Phase3PlayerStarHitRadiusPx = 10f;

    private const int MaxPhase3WebNodes = 320;
    private const int MaxPhase3WebEdges = 640;
    private const int MaxPhase3Obstacles = 96;
    private const int MaxPhase3ScenicBodies = 64;
    private const int Phase3FleeingTrailCap = 12;

    private struct Phase3WebNode
    {
        public Vector2 AnchorWorld;
        public Vector2 LocalXY;
        public float DepthZ;
        public float SpawnDepthZ;
        public float SpeedZ;
        public float TwistAngle;
        public float Seed;
    }

    private struct Phase3WebEdge
    {
        public short NodeA;
        public short NodeB;
        public float Seed;
        public bool IsLongitudinal;
    }

    private struct Phase3ConstellObstacle
    {
        public Vector2 CenterWorld;
        public float HalfSizeX;
        public float HalfSizeY;
        public float DepthZ;
        public float SpawnDepthZ;
        public float SpeedZ;
        public float Rotation;
        public float RotVel;
        public float AuxA;       // Spiral: twistTotal; Ring45: gapHalfAngle; MovingPocket: current pocketOffset
        public float AuxB;       // MovingPocket: pocketHalfWidth
        public float MoveAmp;    // MovingPocket: oscillation amplitude
        public float MoveFreq;   // MovingPocket: oscillation speed
        public float MovePhase;  // MovingPocket: oscillation phase
        public int AuxInt;       // Spiral: arms (2..3); Grid: openIdxA | (openIdxB << 8); MovingPocket: 0=Horiz/1=Vert
        public float Seed;
        public byte Kind;        // 0=HorizWall, 1=SideWall, 2=Spiral, 3=Ring45Pocket, 4=Grid3x3, 5=MovingPocketWall
        public byte PaletteId;
        public float PlaneFlash;
        public float RedHighlight01;
        public bool PlaneCuePlayed;
        public bool LocalHitConsumed;
    }

    private struct Phase3ScenicBody
    {
        public Vector2 CenterWorld;
        public float RadiusWorld;
        public float DepthZ;
        public float SpawnDepthZ;
        public float SpeedZ;
        public float TiltRad;
        public float TiltVel;
        public float Seed;
        public byte Kind;        // 0..6=Planets/Saturn/Giants/Pulsar, 7=FlankConstellation, 8=FlankGlyph
    }

    // === ПОЛЯ PHASE 3 TRANSITION ===
    private byte _p3Stage; // 0=Off, 1=Whiteout, 2=Act1 (White/InkWeb), 3=Flicker, 4=Act2 (Black/ConstellBlocks)
    private int _p3TotalTimer;
    private int _p3StageTimer;
    private Vector2 _p3ArenaCenter;
    private float _p3ZOffset;
    private float _p3ZSpeed01;
    private float _p3Act1Dist;

    // Act 1: Запутанная чёрная паутина v2 + 3D-убегающая Мина-звезда
    private readonly Phase3WebNode[] _p3WebNodes = new Phase3WebNode[MaxPhase3WebNodes];
    private int _p3WebNodeCount;
    private readonly Phase3WebEdge[] _p3WebEdges = new Phase3WebEdge[MaxPhase3WebEdges];
    private int _p3WebEdgeCount;
    private readonly short[] _p3PrevOuterRing = new short[12];
    private int _p3PrevOuterRingCount;
    private float _p3WebRollAngle;
    private float _p3WebRollDir = 1f;
    private float _p3WebRollVel;
    private int _p3WebSurgeTicksLeft;
    private int _p3WebSurgeCooldown;
    private int _p3WebSliceCounter;
    private int _p3NextWebSliceTick;

    private Vector2 _p3FleeingMinaWorld;
    private float _p3FleeingMinaZ = 3.6f;
    private readonly Vector3[] _p3FleeingMinaTrail = new Vector3[Phase3FleeingTrailCap];
    private int _p3FleeingMinaTrailCount;

    // Act 2: Боевые созвездия (Approaching Blocks) + Фланговые декоративные планеты/Сатурн/пульсары
    private readonly Phase3ConstellObstacle[] _p3Obstacles = new Phase3ConstellObstacle[MaxPhase3Obstacles];
    private int _p3ObstacleCount;
    private readonly Phase3ScenicBody[] _p3ScenicBodies = new Phase3ScenicBody[MaxPhase3ScenicBodies];
    private int _p3ScenicBodyCount;
    private int _p3NextScenicTick;
    private int _p3ScenicCounter;

    private int _p3NextWaveTick;
    private int _p3WaveCounter;
    private int _p3Act2PatternId;
    private int _p3Act2PatternStep;
    private static int _p3LastAct2PatternId = -1;
    private int _p3NextBallisticTick;
    private int _p3LocalHitCooldown;
    private int _p3CueCooldown;

    // Снапшот-буферы рендера
    private readonly EffectDrawing.Phase3WebNodeSnapshot[] _p3WebNodeSnapBuf = new EffectDrawing.Phase3WebNodeSnapshot[MaxPhase3WebNodes];
    private readonly EffectDrawing.Phase3WebEdgeSnapshot[] _p3WebEdgeSnapBuf = new EffectDrawing.Phase3WebEdgeSnapshot[MaxPhase3WebEdges];
    private readonly EffectDrawing.Phase3ConstellObstacleSnapshot[] _p3ObstacleSnapBuf = new EffectDrawing.Phase3ConstellObstacleSnapshot[MaxPhase3Obstacles];
    private readonly EffectDrawing.Phase3ScenicBodySnapshot[] _p3ScenicSnapBuf = new EffectDrawing.Phase3ScenicBodySnapshot[MaxPhase3ScenicBodies];

    internal bool IsPhase3TransitionActive =>
        _state == BossPhaseState.Phase3Transition_CosmicDescent && _p3Stage != 0;

    internal byte Phase3Stage => _p3Stage;
    internal Vector2 Phase3ArenaCenter => _p3ArenaCenter;

    internal bool IsMinaHiddenForPhase3Transition =>
        IsPhase3TransitionActive && !(_p3Stage == 4 && _p2AmbushStage is 3 or 5 or 6);

    private void ResetPhase3TransitionState()
    {
        _p3Stage = 0;
        _p3TotalTimer = 0;
        _p3StageTimer = 0;
        _p3ZOffset = 0f;
        _p3ZSpeed01 = 0f;
        _p3Act1Dist = 0f;
        _p3WebNodeCount = 0;
        _p3WebEdgeCount = 0;
        _p3PrevOuterRingCount = 0;
        Array.Fill(_p3PrevOuterRing, (short)-1);
        _p3WebRollAngle = 0f;
        _p3WebRollDir = 1f;
        _p3WebRollVel = 0f;
        _p3WebSurgeTicksLeft = 0;
        _p3WebSurgeCooldown = 76;
        _p3WebSliceCounter = 0;
        _p3NextWebSliceTick = 0;
        _p3FleeingMinaZ = 3.6f;
        _p3FleeingMinaTrailCount = 0;
        _p3ObstacleCount = 0;
        _p3ScenicBodyCount = 0;
        _p3NextScenicTick = 0;
        _p3ScenicCounter = 0;
        _p3NextWaveTick = 0;
        _p3WaveCounter = 0;
        _p3Act2PatternId = 0;
        _p3Act2PatternStep = 0;
        _p3NextBallisticTick = 0;
        _p3LocalHitCooldown = 0;
        _p3CueCooldown = 0;
    }

    private void WritePhase3TransitionSync(BinaryWriter writer)
    {
        writer.Write(_p3Stage);
        writer.Write(_p3TotalTimer);
        writer.Write(_p3StageTimer);
        writer.WriteVector2(_p3ArenaCenter);
        writer.Write(_p3Act1Dist);
        writer.Write(_p3WebRollAngle);
        writer.Write(_p3WebRollDir);
        writer.WriteVector2(_p3FleeingMinaWorld);
        writer.Write(_p3FleeingMinaZ);
        writer.Write((byte)_p3Act2PatternId);
    }

    private void ReadPhase3TransitionSync(BinaryReader reader)
    {
        _p3Stage = reader.ReadByte();
        _p3TotalTimer = reader.ReadInt32();
        _p3StageTimer = reader.ReadInt32();
        _p3ArenaCenter = reader.ReadVector2();
        _p3Act1Dist = reader.ReadSingle();
        _p3WebRollAngle = reader.ReadSingle();
        _p3WebRollDir = reader.ReadSingle();
        _p3FleeingMinaWorld = reader.ReadVector2();
        _p3FleeingMinaZ = reader.ReadSingle();
        _p3Act2PatternId = reader.ReadByte();
    }

    internal void DebugStartPhase3Transition(Player target, bool startAtAct2 = false)
    {
        _phase2Triggered = true;
        _phase3Triggered = true;
        TransitionTo(BossPhaseState.Phase3Transition_CosmicDescent);
        BeginPhase3Transition(target);
        if (startAtAct2)
        {
            _p3TotalTimer = 460;
            EnterPhase3Act2(target);
        }
        NPC.netUpdate = true;
    }

    internal void BeginPhase3Transition(Player target)
    {
        ResetPhase2AbyssState(enteringPhase2: false);
        ResetPhase3TransitionState();
        ResetAttackTransientState();
        ClearTransientAttackProjectiles(includeWards: true);

        _p3Stage = 1;
        _p3TotalTimer = 0;
        _p3StageTimer = 0;
        _p3ArenaCenter = target.Center;
        _meditationAnchor = _p3ArenaCenter;
        _p3FleeingMinaWorld = _p3ArenaCenter + new Vector2(0f, -120f);
        _p3FleeingMinaZ = 3.6f;

        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        NPC.velocity = Vector2.Zero;
        NPC.Center = _p3ArenaCenter + new Vector2(0f, -220f);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.10f, Pitch = 0.25f }, target.Center);
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.05f, Pitch = 0.35f }, target.Center);
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.95f, Pitch = 0.42f }, target.Center);
            PulseCamera(target.Center, Vector2.UnitY, 22f, 20f, 24);
        }

        NPC.netUpdate = true;
    }

    private void EnterPhase3Act1(Player target)
    {
        _p3Stage = 2;
        _p3StageTimer = 0;
        _p3Act1Dist = 0f;
        _p3WebNodeCount = 0;
        _p3WebEdgeCount = 0;
        _p3PrevOuterRingCount = 0;
        Array.Fill(_p3PrevOuterRing, (short)-1);
        _p3WebRollAngle = 0f;
        _p3WebRollDir = Main.rand.NextBool() ? 1f : -1f;
        _p3WebRollVel = _p3WebRollDir * 0.0052f;
        _p3WebSurgeTicksLeft = 0;
        _p3WebSurgeCooldown = 76;
        _p3WebSliceCounter = 0;
        _p3FleeingMinaZ = 3.60f;
        _p3FleeingMinaTrailCount = 0;

        SpawnPhase3InkWebSlice(zOverride: 3.15f);
        SpawnPhase3InkWebSlice(zOverride: 4.55f);
        SpawnPhase3InkWebSlice(zOverride: 5.95f);
        _p3NextWebSliceTick = 24;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.92f, Pitch = 0.20f }, target.Center);
            PulseCamera(target.Center, Vector2.UnitX, 14f, 18f, 14);
        }
    }

    private void EnterPhase3FlickerTransition(Player target)
    {
        _p3Stage = 3;
        _p3StageTimer = 0;
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.05f, Pitch = -0.15f }, target.Center);
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.98f, Pitch = 0.30f }, target.Center);
            PulseCamera(target.Center, Vector2.UnitY, 20f, 20f, 20);
            ScreenPostProcessSystem.TriggerPixelSort(target.Center, 1.12f, 0f, 0.12f, 0.30f, 0.16f);
        }
    }

    private void EnterPhase3Act2(Player target)
    {
        _p3Stage = 4;
        _p3StageTimer = 0;
        _p3WebNodeCount = 0;
        _p3WebEdgeCount = 0;
        _p3ObstacleCount = 0;
        _p3ScenicBodyCount = 0;
        _p3ScenicCounter = 0;
        _p3WaveCounter = 0;
        // Честно выбираем один из 5 декларативных профилей Акта 2 (никогда не повторяя предыдущий подряд!)
        int profileCount = Phase3Act2Profile.All.Length;
        int chosenProfile = Main.rand.Next(profileCount);
        if (chosenProfile == _p3LastAct2PatternId)
            chosenProfile = (chosenProfile + 1 + Main.rand.Next(Math.Max(1, profileCount - 1))) % profileCount;
        _p3LastAct2PatternId = chosenProfile;
        _p3Act2PatternId = chosenProfile;
        _p3Act2PatternStep = 0;

        _p3NextWaveTick = Phase3Act2CalmLeadTicks;
        _p3NextBallisticTick = Phase3Act2CalmLeadTicks + Phase3Act2BallisticDelayTicks;
        _p3NextScenicTick = 10;

        _p2AmbushStage = 0;
        _p2AmbushVanishFlash = 0f;
        _p2AmbushWhiteFlash = 0f;
        _p2AmbushSpawnFlash = 0f;

        // Заселяем 10 разноразмерных планет, созвездий и глифов глубоко вдали (z = 4.0..12.8)!
        for (int k = 0; k < 10; k++)
            SpawnPhase3ScenicFlyby(zOverride: MathHelper.Lerp(4.0f, 12.8f, k / 9f));

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.0f, Pitch = -0.25f }, target.Center);
            ScreenPostProcessSystem.TriggerFisheye(target.Center, -0.45f, 1.05f, 0.14f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(Color.Black, 0.35f, 1, 14, target.Center);
        }
    }

    private void FinishPhase3Transition(Player target)
    {
        ResetPhase3TransitionState();
        CancelActivePhase2DuelMovesForMeditation();
        RestoreVisibilityAfterAmbush();
        NPC.hide = false;
        NPC.dontTakeDamage = false;
        NPC.damage = Balance.BaseContactDamage;
        NPC.Center = target.Center + new Vector2(360f, -150f);
        NPC.velocity = Vector2.Zero;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.10f, Pitch = 0.15f }, target.Center);
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.05f, Pitch = 0.22f }, target.Center);
            PulseCamera(target.Center, Vector2.UnitY, 22f, 18f, 24);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 224, 152), 0.42f, 1, 18, target.Center);
            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 54, 12f, 48f,
                new Color(255, 214, 118), Color.White, lengthScale: 1.55f);
        }

        BroadcastLine("The cosmos bends to my axiom now.", Visuals.Palette.AmuletGold);
        TransitionTo(BossPhaseState.Phase3_StarlightCollapse);
    }

    // =========================================================================
    // MAIN TICK: PHASE 3 TRANSITION (30 SECONDS TOTAL)
    // =========================================================================
    private void RunPhase3CosmicDescent(Player target)
    {
        if (_p3Stage == 0)
            BeginPhase3Transition(target);

        _p3TotalTimer++;
        _p3StageTimer++;
        if (_p3LocalHitCooldown > 0) _p3LocalHitCooldown--;
        if (_p3CueCooldown > 0) _p3CueCooldown--;
        if (_p2LocalParryCooldown > 0) _p2LocalParryCooldown--;
        if (_p2AmbushVanishFlash > 0f) _p2AmbushVanishFlash = Math.Max(0f, _p2AmbushVanishFlash - 0.085f);

        NPC.dontTakeDamage = true;
        NPC.damage = 0;

        if (_p3TotalTimer >= Phase3TransTotalTicks)
        {
            FinishPhase3Transition(target);
            return;
        }

        switch (_p3Stage)
        {
            case 1:
                NPC.Center = _p3ArenaCenter + new Vector2(0f, -220f);
                NPC.velocity = Vector2.Zero;
                if (_p3StageTimer >= Phase3WhiteoutTicks)
                    EnterPhase3Act1(target);
                break;

            case 2:
                TickPhase3Act1(target);
                break;

            case 3:
                if (!Main.dedServ)
                {
                    int step = (_p3StageTimer - 1) / 6;
                    bool redBg = (step & 1) == 0;
                    ScreenPostProcessSystem.RequestSustainedDuotone(
                        bgColor: redBg ? new Color(235, 16, 46) : Color.Black,
                        fgColor: redBg ? Color.Black : new Color(244, 16, 46),
                        intensity: 1.0f,
                        shadowFloor: 0.14f,
                        highlightCeil: 0.56f,
                        edgeAccent: 0.44f,
                        snapIn: true
                    );
                }
                if (_p3StageTimer >= Phase3FlickerTicks)
                    EnterPhase3Act2(target);
                break;

            case 4:
                TickPhase3Act2(target);
                break;
        }
    }

    // =========================================================================
    // ACT 1: TANGLED PERIPHERAL & CENTER-CUTTING BLACK WEB + TRUE 3D MINA ESCAPE
    // =========================================================================
    private void TickPhase3Act1(Player target)
    {
        bool holdingSpace = target.controlJump;
        float zBoostMul = holdingSpace ? 1.92f : 1.00f;
        float distGain = holdingSpace ? 1.00f : 0.54f; // 6.0 с с зажатым SPACEBAR!
        _p3Act1Dist = Math.Min(Phase3Act1TargetDist, _p3Act1Dist + distGain);
        float distProg = Math.Clamp(_p3Act1Dist / Phase3Act1TargetDist, 0f, 1f);

        _p3ZSpeed01 = MathHelper.Lerp(_p3ZSpeed01, zBoostMul, 0.16f);
        _p3ZOffset += 0.044f * _p3ZSpeed01;

        // === БЕЗ ТЕЛЕПОРТАЦИИ: 2.0-секундное сильное ускорение паутины с плавным EASE-IN! ===
        float surge01 = 0f;
        if (_p3WebSurgeTicksLeft > 0)
        {
            int elapsed = Phase3WebSurgeDurationTicks - _p3WebSurgeTicksLeft;
            float u = Math.Clamp(elapsed / (float)Phase3WebSurgeDurationTicks, 0f, 1f);
            // 0..72% (1.44 с) — выраженный EASE-IN (t^2.2); 72..100% (0.56 с) — мягкое торможение!
            surge01 = u < 0.72f
                ? MathF.Pow(u / 0.72f, 2.2f)
                : 0.5f * (1f + MathF.Cos(MathHelper.Pi * (u - 0.72f) / 0.28f));
            _p3WebSurgeTicksLeft--;
        }
        else if (--_p3WebSurgeCooldown <= 0)
        {
            _p3WebSurgeTicksLeft = Phase3WebSurgeDurationTicks; // Ровно 2.0 секунды!
            _p3WebSurgeCooldown = Main.rand.Next(100, 145);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item15 with
                {
                    Volume = 0.76f, Pitch = 0.18f, PitchVariance = 0f,
                    MaxInstances = 1, SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
                }, target.Center);
            }
        }

        float baseRoll = MathHelper.Lerp(0.0044f, 0.0064f, distProg);
        float desiredRollVel = _p3WebRollDir * (baseRoll + 0.0215f * surge01);
        _p3WebRollVel = MathHelper.Lerp(_p3WebRollVel, desiredRollVel, 0.18f);
        _p3WebRollAngle = MathHelper.WrapAngle(_p3WebRollAngle + _p3WebRollVel);

        // === НАСТОЯЩИЙ 3D-ПОЛЁТ УБЕГАЮЩЕЙ МИНЫ (ныряет вглубь Z = 1.55..4.55 и виляет по всей 3D-арене!) ===
        float mT = _p3StageTimer * 0.056f;
        float baseZ = MathHelper.Lerp(3.35f, 1.38f, MathF.Pow(distProg, 0.92f));
        float zDiveWave = MathF.Sin(mT * 1.45f) * 1.08f + MathF.Cos(mT * 0.68f) * 0.42f;
        _p3FleeingMinaZ = Math.Clamp(baseZ + zDiveWave * (1f - 0.55f * distProg), 1.15f, 4.75f);

        float wideRadX = 460f + 130f * MathF.Sin(mT * 0.72f);
        float wideRadY = 255f + 75f * MathF.Cos(mT * 0.95f);
        _p3FleeingMinaWorld = _p3ArenaCenter + new Vector2(
            MathF.Sin(mT * 1.08f) * wideRadX + MathF.Cos(mT * 2.1f) * 110f,
            MathF.Cos(mT * 1.35f) * wideRadY + MathF.Sin(mT * 0.62f) * 80f
        );
        NPC.Center = _p3FleeingMinaWorld;

        // Записываем 3D-координаты (X, Y, Z) шлейфа Мины — каждая точка уходит в глубину со своим Z!
        int newTCount = Math.Min(Phase3FleeingTrailCap, _p3FleeingMinaTrailCount + 1);
        for (int k = newTCount - 1; k > 0; k--)
            _p3FleeingMinaTrail[k] = _p3FleeingMinaTrail[k - 1];
        _p3FleeingMinaTrail[0] = new Vector3(_p3FleeingMinaWorld.X, _p3FleeingMinaWorld.Y, _p3FleeingMinaZ);
        _p3FleeingMinaTrailCount = newTCount;

        if (_p3StageTimer >= _p3NextWebSliceTick)
        {
            SpawnPhase3InkWebSlice();
            int baseGap = holdingSpace ? 25 : 38;
            _p3NextWebSliceTick = _p3StageTimer + baseGap;
        }

        // При ускорении паутины плавно интегрируем закрут каждой вершины — математически 0 телепортации!
        float zMoveMul = _p3ZSpeed01 * (1f + 0.24f * surge01);
        Player? localPlayer = !Main.dedServ && Main.LocalPlayer is { active: true, dead: false } lp ? lp : null;
        for (int i = 0; i < _p3WebNodeCount; i++)
        {
            float dz = _p3WebNodes[i].SpeedZ * zMoveMul;
            _p3WebNodes[i].DepthZ -= dz;
            _p3WebNodes[i].TwistAngle += dz * 0.22f * _p3WebRollDir;
        }

        for (int i = _p3WebEdgeCount - 1; i >= 0; i--)
        {
            ref readonly Phase3WebEdge e = ref _p3WebEdges[i];
            if ((uint)e.NodeA >= (uint)_p3WebNodeCount || (uint)e.NodeB >= (uint)_p3WebNodeCount)
            {
                _p3WebEdges[i] = _p3WebEdges[--_p3WebEdgeCount];
                continue;
            }

            ref readonly Phase3WebNode nA = ref _p3WebNodes[e.NodeA];
            ref readonly Phase3WebNode nB = ref _p3WebNodes[e.NodeB];

            if (localPlayer != null && !e.IsLongitudinal)
                CheckPhase3InkEdgeHit(localPlayer, in nA, in nB);

            if (nA.DepthZ <= ConstellDespawnZ && nB.DepthZ <= ConstellDespawnZ)
                _p3WebEdges[i] = _p3WebEdges[--_p3WebEdgeCount];
        }

        CompactPhase3WebNodes();

        if (!Main.dedServ && localPlayer != null)
        {
            float edgeStr = (holdingSpace ? 1.55f : 0.72f) + 0.55f * surge01;
            ScreenPostProcessSystem.TriggerEdgeDepth(localPlayer.Center, strength: edgeStr, radius: holdingSpace ? 0.76f : 0.94f, decay: 0.16f);
        }

        if (_p3Act1Dist >= Phase3Act1TargetDist || _p3StageTimer >= Phase3Act1HardCapTicks)
            EnterPhase3FlickerTransition(target);
    }

    private Vector2 GetPhase3WebNodeWorld(in Phase3WebNode node)
    {
        Vector2 drift = new(
            MathF.Sin(_p3StageTimer * 0.026f + node.Seed * 0.1f) * 34f,
            MathF.Cos(_p3StageTimer * 0.022f + node.Seed * 0.1f) * 24f
        );
        return node.AnchorWorld + drift + node.LocalXY.RotatedBy(_p3WebRollAngle + node.TwistAngle);
    }

    private short AddPhase3WebNode(Vector2 anchor, Vector2 localXY, float z, float speedZ)
    {
        if (_p3WebNodeCount >= MaxPhase3WebNodes) return -1;
        short idx = (short)_p3WebNodeCount++;
        _p3WebNodes[idx] = new Phase3WebNode
        {
            AnchorWorld = anchor,
            LocalXY = localXY,
            DepthZ = z,
            SpawnDepthZ = z,
            SpeedZ = speedZ,
            Seed = Main.rand.NextFloat(100f)
        };
        return idx;
    }

    private void AddPhase3WebEdge(short a, short b, bool isLongitudinal = false)
    {
        if (a < 0 || b < 0 || a == b || _p3WebEdgeCount >= MaxPhase3WebEdges) return;
        _p3WebEdges[_p3WebEdgeCount++] = new Phase3WebEdge
        {
            NodeA = a,
            NodeB = b,
            Seed = Main.rand.NextFloat(100f),
            IsLongitudinal = isLongitudinal
        };
    }

    /// <summary>
    /// Полностью рандомная запутанная чёрная паутина v2 (БЕЗ искусственного гарантированного кармана):
    /// густая переплетённая сеть по краям экрана + случайные внутренние узлы и хорды по всей арене —
    /// в каждом слое естественным образом образуются разные просветы, и игрок сам ищет путь!
    /// </summary>
    private void SpawnPhase3InkWebSlice(float zOverride = -1f)
    {
        if (_p3WebNodeCount > MaxPhase3WebNodes - 34 || _p3WebEdgeCount > MaxPhase3WebEdges - 72)
            return;

        float z0 = zOverride > 0f ? zOverride : Phase3WebSpawnZ;
        float speedZ = 0.044f;
        float baseRot = Main.rand.NextFloat(MathHelper.TwoPi) - _p3WebRollAngle;

        // 1. ВНЕШНИЙ ГУСТОЙ ПЕРИФЕРИЙНЫЙ ВЕНЕЦ (12 узлов ближе к краям экрана: r = 610..980 px!)
        const int outerCount = 12;
        Span<short> outerRing = stackalloc short[outerCount];
        Span<Vector2> outerPts = stackalloc Vector2[outerCount];
        for (int i = 0; i < outerCount; i++)
        {
            float a = baseRot + i * (MathHelper.TwoPi / outerCount) + Main.rand.NextFloat(-0.14f, 0.14f);
            float rad = (i & 1) == 0 ? Main.rand.NextFloat(780f, 980f) : Main.rand.NextFloat(610f, 760f);
            Vector2 pt = a.ToRotationVector2() * rad;
            outerPts[i] = pt;
            outerRing[i] = AddPhase3WebNode(_p3ArenaCenter, pt, z0 + Main.rand.NextFloat(-0.30f, 0.26f), speedZ);
        }

        for (int i = 0; i < outerCount; i++)
        {
            AddPhase3WebEdge(outerRing[i], outerRing[(i + 1) % outerCount]);
            if (Main.rand.NextFloat() < 0.44f)
                AddPhase3WebEdge(outerRing[i], outerRing[(i + 2) % outerCount]);
            if (Main.rand.NextFloat() < 0.22f)
                AddPhase3WebEdge(outerRing[i], outerRing[(i + 3) % outerCount]);
        }

        // 2. СРЕДНИЙ РАНДОМНЫЙ ПОЯС (8 узлов — чуть чище и легче читается, но всё ещё живая паутина к краям!)
        const int midCount = 8;
        Span<short> midRing = stackalloc short[midCount];
        Span<Vector2> midPts = stackalloc Vector2[midCount];
        for (int i = 0; i < midCount; i++)
        {
            float a = baseRot + Main.rand.NextFloat(0.05f, 0.35f) + i * (MathHelper.TwoPi / midCount) + Main.rand.NextFloat(-0.22f, 0.22f);
            float rad = Main.rand.NextFloat(320f, 540f);
            Vector2 pt = a.ToRotationVector2() * rad;
            midPts[i] = pt;
            midRing[i] = AddPhase3WebNode(_p3ArenaCenter, pt, z0 + Main.rand.NextFloat(-0.18f, 0.20f), speedZ);
        }

        for (int i = 0; i < midCount; i++)
        {
            int oIdxA = (i * outerCount) / midCount;
            int oIdxB = (oIdxA + 1) % outerCount;
            if (Main.rand.NextFloat() < 0.66f)
                AddPhase3WebEdge(midRing[i], outerRing[oIdxA]);
            if (Main.rand.NextFloat() < 0.42f)
                AddPhase3WebEdge(midRing[i], outerRing[oIdxB]);

            if (Main.rand.NextFloat() < 0.56f)
                AddPhase3WebEdge(midRing[i], midRing[(i + 1) % midCount]);
            if (Main.rand.NextFloat() < 0.20f)
                AddPhase3WebEdge(midRing[i], midRing[(i + 2) % midCount]);
        }

        // 3. СЛУЧАЙНЫЕ ВНУТРЕННИЕ УЗЛЫ И ХОРДЫ (4 узла — чуть свободнее, но полностью рандомно без искусственного кармана!)
        const int coreCount = 4;
        Span<short> coreNodes = stackalloc short[coreCount];
        Span<Vector2> corePts = stackalloc Vector2[coreCount];
        for (int i = 0; i < coreCount; i++)
        {
            float a = Main.rand.NextFloat(MathHelper.TwoPi);
            float rad = (i == 0) ? Main.rand.NextFloat(24f, 125f) : Main.rand.NextFloat(95f, 290f);
            Vector2 pt = a.ToRotationVector2() * rad;
            corePts[i] = pt;
            coreNodes[i] = AddPhase3WebNode(_p3ArenaCenter, pt, z0 + Main.rand.NextFloat(-0.10f, 0.14f), speedZ);
        }

        for (int i = 0; i < coreCount; i++)
        {
            if (Main.rand.NextFloat() < 0.62f)
                AddPhase3WebEdge(coreNodes[i], coreNodes[(i + 1) % coreCount]);
            if (Main.rand.NextFloat() < 0.24f)
                AddPhase3WebEdge(coreNodes[i], coreNodes[(i + 2) % coreCount]);

            int bestMid = -1;
            float bestD = float.MaxValue;
            for (int m = 0; m < midCount; m++)
            {
                float d = Vector2.DistanceSquared(corePts[i], midPts[m]);
                if (d < bestD)
                {
                    bestD = d;
                    bestMid = m;
                }
            }
            if (bestMid >= 0 && Main.rand.NextFloat() < 0.66f)
                AddPhase3WebEdge(coreNodes[i], midRing[bestMid]);
        }

        // Продольные чёрные струны, сшивающие внешние 12 узлов в глубокий туннель!
        if (_p3PrevOuterRingCount > 0)
        {
            int twistStep = _p3WebRollDir >= 0f ? 1 : (outerCount - 1);
            for (int i = 0; i < outerCount; i++)
            {
                short prev = _p3PrevOuterRing[i % _p3PrevOuterRingCount];
                short cur = outerRing[(i + twistStep) % outerCount];
                if (prev >= 0 && cur >= 0)
                    AddPhase3WebEdge(prev, cur, isLongitudinal: true);
            }
        }

        _p3PrevOuterRingCount = outerCount;
        for (int i = 0; i < outerCount; i++)
            _p3PrevOuterRing[i] = outerRing[i];
        _p3WebSliceCounter++;
    }

    private void CompactPhase3WebNodes()
    {
        if (_p3WebNodeCount == 0) return;
        Span<bool> keep = stackalloc bool[_p3WebNodeCount];
        bool anyDrop = false;
        for (int i = 0; i < _p3WebNodeCount; i++)
            keep[i] = _p3WebNodes[i].DepthZ > ConstellDespawnZ;
        for (int i = 0; i < _p3WebEdgeCount; i++)
        {
            keep[_p3WebEdges[i].NodeA] = true;
            keep[_p3WebEdges[i].NodeB] = true;
        }
        for (int i = 0; i < _p3WebNodeCount; i++)
            if (!keep[i]) { anyDrop = true; break; }
        if (!anyDrop) return;

        Span<short> remap = stackalloc short[_p3WebNodeCount];
        int nc = 0;
        for (int i = 0; i < _p3WebNodeCount; i++)
        {
            if (keep[i])
            {
                remap[i] = (short)nc;
                if (nc != i) _p3WebNodes[nc] = _p3WebNodes[i];
                nc++;
            }
            else remap[i] = -1;
        }
        _p3WebNodeCount = nc;

        for (int i = _p3WebEdgeCount - 1; i >= 0; i--)
        {
            short na = remap[_p3WebEdges[i].NodeA];
            short nb = remap[_p3WebEdges[i].NodeB];
            if (na < 0 || nb < 0) _p3WebEdges[i] = _p3WebEdges[--_p3WebEdgeCount];
            else { _p3WebEdges[i].NodeA = na; _p3WebEdges[i].NodeB = nb; }
        }
        for (int i = 0; i < _p3PrevOuterRingCount; i++)
        {
            short old = _p3PrevOuterRing[i];
            _p3PrevOuterRing[i] = (old >= 0 && old < remap.Length) ? remap[old] : (short)-1;
        }
    }

    /// <summary>
    /// ТОЧНАЯ 3D-проверка столкновения с ребром чёрной паутины:
    /// отсекает отрезок (wA, zA) -> (wB, zB) строго на интервале z ∈ [0.92, 1.08],
    /// полностью устраняя фантомные попадания от дальних концов наклонных линий!
    /// </summary>
    private void CheckPhase3InkEdgeHit(Player player, in Phase3WebNode nA, in Phase3WebNode nB)
    {
        if (_p3LocalHitCooldown > 0 || player.creativeGodMode) return;
        float zA = nA.DepthZ;
        float zB = nB.DepthZ;
        float zMin = Math.Min(zA, zB);
        float zMax = Math.Max(zA, zB);
        if (zMax < Phase3ActiveZMin || zMin > Phase3ActiveZMax) return;

        float u0, u1;
        float dz = zB - zA;
        if (MathF.Abs(dz) < 0.002f)
        {
            u0 = 0f;
            u1 = 1f;
        }
        else
        {
            float t1 = (Phase3ActiveZMin - zA) / dz;
            float t2 = (Phase3ActiveZMax - zA) / dz;
            u0 = Math.Clamp(Math.Min(t1, t2), 0f, 1f);
            u1 = Math.Clamp(Math.Max(t1, t2), 0f, 1f);
        }

        Vector2 wA = GetPhase3WebNodeWorld(in nA);
        Vector2 wB = GetPhase3WebNodeWorld(in nB);
        Vector2 segA = Vector2.Lerp(wA, wB, u0);
        Vector2 segB = Vector2.Lerp(wA, wB, u1);

        if (DistancePointToSegment(player.Center, segA, segB) <= Phase3PlayerStarHitRadiusPx + 5.0f)
            ApplyPhase3StarDamage(player, player.Center.X >= _p3ArenaCenter.X ? 1 : -1, damageScale: 1.05f, isWhiteAct: true);
    }

    // =========================================================================
    // ACT 2: CONSTELLATION GEOMETRIES + COMBINATIONS + FLANKING SCENIC PLANETS/PULSARS
    // =========================================================================
    private void TickPhase3Act2(Player target)
    {
        float act2FlightTicks = Math.Max(0, _p3StageTimer - Phase3Act2CalmLeadTicks);
        float ramp = MathHelper.SmoothStep(0f, 1f, Math.Clamp(_p3StageTimer / 90f, 0f, 1f));
        float accel = Math.Clamp(act2FlightTicks / 720f, 0f, 1f);
        _p3ZSpeed01 = MathHelper.Lerp(0.35f, 1.38f, ramp) * MathHelper.Lerp(1.0f, 1.24f, accel);
        _p3ZOffset += 0.048f * _p3ZSpeed01;

        // 1. Высокоскоростной спавн декоративной космической массовки ПО БОКАМ (планеты, Сатурн, гиганты, пульсары — 0 урона!)
        if (_p3StageTimer >= _p3NextScenicTick)
        {
            SpawnPhase3ScenicFlyby();
            _p3NextScenicTick = _p3StageTimer + Main.rand.Next(10, 18);
        }

        for (int i = _p3ScenicBodyCount - 1; i >= 0; i--)
        {
            ref Phase3ScenicBody b = ref _p3ScenicBodies[i];
            // Глубоко вдали тела плывут чуть спокойнее, а ближе к экрану (z < 5) выходят на полный гиперскоростной пролёт!
            float approachMul = MathHelper.Lerp(1.12f, 0.78f, Math.Clamp((b.DepthZ - 2.2f) / 8.5f, 0f, 1f));
            b.DepthZ -= b.SpeedZ * approachMul;
            b.TiltRad += b.TiltVel;
            if (b.DepthZ <= ConstellDespawnZ)
                _p3ScenicBodies[i] = _p3ScenicBodies[--_p3ScenicBodyCount];
        }

        // 2. Спавн боевых волн и сложных комбинаций СОЗВЕЗДИЙ-ПРЕПЯТСТВИЙ!
        if (_p3StageTimer >= _p3NextWaveTick && _p3TotalTimer < Phase3TransTotalTicks - 75)
        {
            int waveGap = SpawnPhase3ApproachingWave(accel);
            _p3NextWaveTick = _p3StageTimer + waveGap;
        }

        // 3. Баллистические рывки ведьмы Мины каждые 2.0 с (начинаются спустя 3.0 с полёта Акта 2!)
        if (_p2AmbushStage != 0)
        {
            TickPhase2BallisticCrossDash(target);
        }
        else
        {
            NPC.Center = _p3ArenaCenter + new Vector2(0f, -260f);
            if (_p3StageTimer >= _p3NextBallisticTick && _p3TotalTimer < Phase3TransTotalTicks - 55)
            {
                _p3NextBallisticTick = _p3StageTimer + Phase3Act2BallisticIntervalTicks;
                StartPhase2BallisticCrossDash(target, forceCrossFollowup: false);
            }
        }

        // 4. Обновление боевых созвездий + проверка честных геометрических столкновений!
        Player? localPlayer = !Main.dedServ && Main.LocalPlayer is { active: true, dead: false } lp ? lp : null;
        for (int i = _p3ObstacleCount - 1; i >= 0; i--)
        {
            ref Phase3ConstellObstacle obs = ref _p3Obstacles[i];
            float prevZ = obs.DepthZ;
            obs.DepthZ -= obs.SpeedZ;
            obs.Rotation = MathHelper.WrapAngle(obs.Rotation + obs.RotVel);

            // Для стены с движущимся карманом (Kind 5) плавно двигаем карман по синусу!
            if (obs.Kind == 5 && obs.MoveAmp > 0.5f)
            {
                obs.MovePhase += obs.MoveFreq;
                obs.AuxA = MathF.Sin(obs.MovePhase) * obs.MoveAmp;
            }

            if (obs.PlaneFlash > 0f)
                obs.PlaneFlash = Math.Max(0f, obs.PlaneFlash - 0.11f);

            if (!obs.PlaneCuePlayed && prevZ > 1.0f && obs.DepthZ <= 1.0f)
            {
                obs.PlaneCuePlayed = true;
                obs.PlaneFlash = 1.0f;
                if (localPlayer != null && _p3CueCooldown <= 0 && !Main.dedServ)
                {
                    _p3CueCooldown = 6;
                    SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.28f, Pitch = 0.25f }, localPlayer.Center);
                }
            }

            if (localPlayer != null && !obs.LocalHitConsumed &&
                obs.DepthZ >= Phase3ActiveZMin && obs.DepthZ <= Phase3ActiveZMax)
            {
                if (CheckPhase3ConstellObstacleHit(localPlayer.Center, in obs))
                {
                    obs.LocalHitConsumed = true;
                    int hitDir = localPlayer.Center.X >= obs.CenterWorld.X ? 1 : -1;
                    ApplyPhase3StarDamage(localPlayer, hitDir, damageScale: 1.20f, isWhiteAct: false);
                }
            }

            if (obs.DepthZ <= ConstellDespawnZ)
                _p3Obstacles[i] = _p3Obstacles[--_p3ObstacleCount];
        }

        // 5. Подсветка красного окна пролёта для 1–3 ближайших фигур (дальние 4+ остаются чисто белыми, чтобы не сливались!)
        float zLayer1 = float.MaxValue;
        for (int i = 0; i < _p3ObstacleCount; i++)
        {
            float z = _p3Obstacles[i].DepthZ;
            if (z >= 0.88f && z < zLayer1)
                zLayer1 = z;
        }
        float zLayer2 = float.MaxValue;
        if (zLayer1 < float.MaxValue)
        {
            for (int i = 0; i < _p3ObstacleCount; i++)
            {
                float z = _p3Obstacles[i].DepthZ;
                if (z >= zLayer1 + 0.22f && z < zLayer2)
                    zLayer2 = z;
            }
        }
        float zLayer3 = float.MaxValue;
        if (zLayer2 < float.MaxValue)
        {
            for (int i = 0; i < _p3ObstacleCount; i++)
            {
                float z = _p3Obstacles[i].DepthZ;
                if (z >= zLayer2 + 0.22f && z < zLayer3)
                    zLayer3 = z;
            }
        }
        for (int i = 0; i < _p3ObstacleCount; i++)
        {
            ref Phase3ConstellObstacle obs = ref _p3Obstacles[i];
            float z = obs.DepthZ;
            if (z < 0.88f)
                continue; // Уже пролетает мимо камеры — сохраняем красный цвет, пока плавно исчезает!

            float targetRed;
            if (z <= zLayer1 + 0.22f)
            {
                // 1-я ближайшая фигура (или синхронная пара стен на одном Z): полная яркая красная подсветка!
                float distGate = MathHelper.SmoothStep(0f, 1f, Math.Clamp((5.10f - z) / 0.85f, 0f, 1f));
                targetRed = 1.0f * distGate;
            }
            else if (z <= zLayer2 + 0.22f)
            {
                // 2-я фигура следом: уверенная красная подсветка окна
                float distGate = MathHelper.SmoothStep(0f, 1f, Math.Clamp((4.75f - z) / 1.05f, 0f, 1f));
                targetRed = 0.78f * distGate;
            }
            else if (z <= zLayer3 + 0.22f)
            {
                // 3-я фигура следом: мягкий ранний красный предпросмотр окна (плавно разгорается при подлёте!)
                float distGate = MathHelper.SmoothStep(0f, 1f, Math.Clamp((4.45f - z) / 1.15f, 0f, 1f));
                targetRed = 0.44f * distGate;
            }
            else
            {
                // 4-я и далее фигуры в глубине: 100% чистые белые созвездия (НЕ сливаются в красную кашу!)
                targetRed = 0f;
            }

            obs.RedHighlight01 = MathHelper.Lerp(obs.RedHighlight01, targetRed, targetRed > obs.RedHighlight01 ? 0.20f : 0.14f);
            if (obs.RedHighlight01 < 0.005f && targetRed <= 0f)
                obs.RedHighlight01 = 0f;
        }

        if (!Main.dedServ && localPlayer != null)
        {
            float eStr = MathHelper.Lerp(0.45f, 1.50f, ramp);
            ScreenPostProcessSystem.TriggerEdgeDepth(localPlayer.Center, strength: eStr, radius: 0.84f, decay: 0.16f);
        }
    }

    private void SpawnPhase3ScenicFlyby(float zOverride = -1f)
    {
        if (_p3ScenicBodyCount >= MaxPhase3ScenicBodies)
            return;

        // 12-шаговый цикл: 9 разнообразных планет/Сатурн/гигантов/пульсаров + 2 обычных созвездия + 1 глиф!
        int slot = _p3ScenicCounter % 12;
        _p3ScenicCounter++;
        byte kind = slot switch
        {
            3 => 7,  // Боковое созвездие
            7 => 8,  // Боковой глиф
            11 => 7, // Боковое созвездие
            _ => (byte)((_p3ScenicCounter * 3 + slot) % 7)
        };

        // ГЛУБОКИЙ ДАЛЬНИЙ СПАВН (z = 10.5..13.5) + ШИРОКИЙ ФЛАНГОВЫЙ РАЗНОС + ШАФЛ РАЗМЕРОВ ПЛАНЕТ!
        float side = ((_p3ScenicCounter & 1) == 0) ? -1f : 1f;
        bool isPlanet = kind <= 6;
        float offX = side * (isPlanet ? Main.rand.NextFloat(940f, 1740f) : Main.rand.NextFloat(820f, 1520f));
        float offY = Main.rand.NextFloat(-640f, 640f);
        if (isPlanet && MathF.Abs(offY) < 160f)
            offY = (offY >= 0f ? 1f : -1f) * Main.rand.NextFloat(180f, 560f);

        // Шафл размеров: ~30% мелкие луны/карлики, ~45% средние миры, ~25% гигантские исполины!
        float sizeRoll = Main.rand.NextFloat();
        float planetSizeMul = sizeRoll < 0.30f
            ? Main.rand.NextFloat(0.54f, 0.76f)
            : (sizeRoll < 0.75f ? Main.rand.NextFloat(0.88f, 1.18f) : Main.rand.NextFloat(1.28f, 1.66f));

        float baseRadius = kind switch
        {
            2 or 3 => Main.rand.NextFloat(180f, 245f), // Сатурн и кольцевой гигант
            6 => Main.rand.NextFloat(115f, 160f),      // Релятивистский пульсар
            7 => Main.rand.NextFloat(175f, 260f),      // Размах бокового созвездия
            8 => Main.rand.NextFloat(42f, 64f),        // Масштаб бокового глифа
            _ => Main.rand.NextFloat(145f, 220f)
        };
        float radius = isPlanet ? (baseRadius * planetSizeMul) : baseRadius;

        float z0 = zOverride > 0f
            ? zOverride
            : (isPlanet ? Main.rand.NextFloat(10.5f, 13.5f) : Main.rand.NextFloat(8.8f, 11.4f));
        float spdZ = isPlanet ? Main.rand.NextFloat(0.115f, 0.165f) : Main.rand.NextFloat(0.105f, 0.150f);

        _p3ScenicBodies[_p3ScenicBodyCount++] = new Phase3ScenicBody
        {
            CenterWorld = _p3ArenaCenter + new Vector2(offX, offY),
            RadiusWorld = radius,
            DepthZ = z0,
            SpawnDepthZ = z0,
            SpeedZ = spdZ,
            TiltRad = Main.rand.NextFloat(-0.55f, 0.55f),
            TiltVel = kind == 6 ? Main.rand.NextFloat(-0.016f, 0.016f) : Main.rand.NextFloat(-0.005f, 0.005f),
            Seed = Main.rand.NextFloat(100f),
            Kind = kind
        };
    }

    private void AddPhase3ConstellObstacle(
        Vector2 offsetFromArena,
        float halfX,
        float halfY,
        byte kind,
        byte paletteId,
        float speedZ,
        float rot = 0f,
        float rotVel = 0f,
        float auxA = 0f,
        float auxB = 0f,
        int auxInt = 0,
        float moveAmp = 0f,
        float moveFreq = 0f,
        float movePhase = 0f,
        float zOffset = 0f)
    {
        if (_p3ObstacleCount >= MaxPhase3Obstacles) return;
        float z0 = Phase3BlockSpawnZ + zOffset;
        _p3Obstacles[_p3ObstacleCount++] = new Phase3ConstellObstacle
        {
            CenterWorld = _p3ArenaCenter + offsetFromArena,
            HalfSizeX = halfX,
            HalfSizeY = halfY,
            DepthZ = z0,
            SpawnDepthZ = z0,
            SpeedZ = speedZ,
            Rotation = rot,
            RotVel = rotVel,
            AuxA = auxA,
            AuxB = auxB,
            MoveAmp = moveAmp,
            MoveFreq = moveFreq,
            MovePhase = movePhase,
            AuxInt = auxInt,
            Seed = Main.rand.NextFloat(100f),
            Kind = kind,
            PaletteId = paletteId,
            PlaneFlash = 0f,
            RedHighlight01 = 0f,
            PlaneCuePlayed = false,
            LocalHitConsumed = false
        };
    }

    /// <summary>
    /// Выполняет активный декларативный профиль `Phase3Act2Profile`:
    /// - Первые ~6 секунд (`step < profile.IntroWaves.Length`): ознакомительная фаза
    ///   (сначала 1 простая одиночная стена, затем 2 простые фигуры друг за другом с комфортным зазором);
    /// - Далее: основная тяжёлая последовательность фигур и комбинаций профиля.
    /// </summary>
    private int SpawnPhase3ApproachingWave(float accel01)
    {
        Phase3Act2Profile profile = Phase3Act2Profile.All[Math.Clamp(_p3Act2PatternId, 0, Phase3Act2Profile.All.Length - 1)];
        int step = _p3Act2PatternStep++;
        _p3WaveCounter++;

        bool isIntro = step < profile.IntroWaves.Length;
        Phase3Act2WaveKind waveKind = isIntro
            ? profile.IntroWaves[step]
            : profile.MainWaves[(step - profile.IntroWaves.Length) % profile.MainWaves.Length];

        float spd = MathHelper.Lerp(0.045f, 0.056f, accel01) * profile.SpeedMultiplier;
        float introSpd = 0.041f; // Спокойная читаемая скорость на первые 6 с ознакомления!
        byte pA = (byte)(_p3WaveCounter % 3);
        byte pB = (byte)((pA + 1) % 3);

        switch (waveKind)
        {
            // =================================================================
            // ОЗНАКОМИТЕЛЬНАЯ ФАЗА (~6.0 СЕКУНД): 1 простая стена -> 2 простые фигуры!
            // =================================================================
            case Phase3Act2WaveKind.Intro_SingleHorizontalWall:
            {
                float topOrBot = Main.rand.NextBool() ? -1f : 1f;
                AddPhase3ConstellObstacle(new Vector2(0f, topOrBot * 155f), 540f, 155f, kind: 0, pA, introSpd);
                return 118; // ~1.97 с — спокойно понять принцип «белое = стена, красное = окно»!
            }

            case Phase3Act2WaveKind.Intro_SingleSideWall:
            {
                float leftOrRight = Main.rand.NextBool() ? -1f : 1f;
                AddPhase3ConstellObstacle(new Vector2(leftOrRight * 265f, 0f), 275f, 300f, kind: 1, pA, introSpd);
                return 118; // ~1.97 с
            }

            case Phase3Act2WaveKind.Intro_PairOpposingWalls:
            {
                float topOrBot = Main.rand.NextBool() ? -1f : 1f;
                float leftOrRight = Main.rand.NextBool() ? -1f : 1f;
                AddPhase3ConstellObstacle(new Vector2(0f, topOrBot * 155f), 540f, 155f, kind: 0, pA, introSpd);
                AddPhase3ConstellObstacle(new Vector2(leftOrRight * 265f, 0f), 275f, 300f, kind: 1, pB, introSpd, zOffset: 1.85f);
                return 236; // ~3.93 с (в сумме с 1-й стеной ровно ~6.0 с ознакомления!)
            }

            case Phase3Act2WaveKind.Intro_PairWallThenTriangle:
            {
                float leftOrRight = Main.rand.NextBool() ? -1f : 1f;
                AddPhase3ConstellObstacle(new Vector2(leftOrRight * 265f, 0f), 275f, 300f, kind: 1, pA, introSpd);
                int openCorner = leftOrRight > 0f ? 0 : 1; // Верхний свободный угол (TL или TR)
                AddPhase3ConstellObstacle(Vector2.Zero, Phase3ArenaHalfWidthPx, Phase3ArenaHalfHeightPx,
                    kind: 6, pB, introSpd, auxInt: openCorner, zOffset: 1.95f);
                return 236;
            }

            case Phase3Act2WaveKind.Intro_PairWallThenRing45:
            {
                float topOrBot = Main.rand.NextBool() ? -1f : 1f;
                AddPhase3ConstellObstacle(new Vector2(0f, topOrBot * 155f), 540f, 155f, kind: 0, pA, introSpd);
                float pocketAng = topOrBot < 0f ? MathHelper.PiOver2 : -MathHelper.PiOver2;
                AddPhase3ConstellObstacle(Vector2.Zero, 490f, 92f, kind: 3, pB, introSpd,
                    rot: pocketAng + Main.rand.NextFloat(-0.35f, 0.35f), rotVel: 0f, auxA: 0.56f, zOffset: 1.95f);
                return 236;
            }

            case Phase3Act2WaveKind.Intro_PairTwoTriangles:
            {
                AddPhase3ConstellObstacle(Vector2.Zero, Phase3ArenaHalfWidthPx, Phase3ArenaHalfHeightPx,
                    kind: 6, pA, introSpd, auxInt: 0); // Свободный угол TL
                AddPhase3ConstellObstacle(Vector2.Zero, Phase3ArenaHalfWidthPx, Phase3ArenaHalfHeightPx,
                    kind: 6, pB, introSpd, auxInt: 3, zOffset: 2.05f); // Свободный угол BR
                return 236;
            }

            // =================================================================
            // ОСНОВНЫЕ ТЯЖЁЛЫЕ КОМБИНАЦИИ
            // =================================================================
            case Phase3Act2WaveKind.ClassicSpiral360: // Классическая 360°-спираль (сегменты слегка разнесены: 0.94f!)
            {
                float dir = ((_p3WaveCounter & 1) == 0) ? 1f : -1f;
                float startAng = Main.rand.NextFloat(MathHelper.TwoPi);
                float spiralSpd = MathHelper.Lerp(0.046f, 0.052f, accel01) * profile.SpeedMultiplier;
                const int layers = 8;
                for (int k = 0; k < layers; k++)
                {
                    float pocketAng = MathHelper.WrapAngle(startAng + dir * k * MathHelper.PiOver4);
                    byte col = (byte)((pA + (k / 2)) % 3);
                    AddPhase3ConstellObstacle(Vector2.Zero, 495f, 90f, kind: 3, col, spiralSpd,
                        rot: pocketAng, rotVel: 0f, auxA: 0.54f, zOffset: k * 0.94f);
                }
                return 192;
            }

            case Phase3Act2WaveKind.TriangleCascade4: // Каскад из 4 отражённых треугольников (старт TL!)
            {
                int[] seq = Main.rand.Next(3) switch
                {
                    0 => [0, 3, 1, 2],
                    1 => [0, 1, 3, 2],
                    _ => [0, 2, 1, 3]
                };
                for (int k = 0; k < seq.Length; k++)
                {
                    AddPhase3ConstellObstacle(Vector2.Zero, Phase3ArenaHalfWidthPx, Phase3ArenaHalfHeightPx,
                        kind: 6, (byte)((pA + k) % 3), spd, auxInt: seq[k], zOffset: k * 1.24f);
                }
                return 134;
            }

            case Phase3Act2WaveKind.TriangleFlurry5: // Быстрый 5-треугольный зеркальный шквал
            {
                int[] seq = Main.rand.NextBool() ? [0, 3, 2, 1, 0] : [0, 1, 2, 3, 0];
                float fastSpd = MathHelper.Lerp(0.048f, 0.058f, accel01) * profile.SpeedMultiplier;
                for (int k = 0; k < seq.Length; k++)
                {
                    AddPhase3ConstellObstacle(Vector2.Zero, Phase3ArenaHalfWidthPx, Phase3ArenaHalfHeightPx,
                        kind: 6, (byte)((pA + k) % 3), fastSpd, auxInt: seq[k], zOffset: k * 1.12f);
                }
                return 146;
            }

            case Phase3Act2WaveKind.DoubleMovingPocket: // Движущийся карман по X -> по Y
            {
                float phA = Main.rand.NextFloat(MathHelper.TwoPi);
                float phB = Main.rand.NextFloat(MathHelper.TwoPi);
                AddPhase3ConstellObstacle(Vector2.Zero, 540f, 295f, kind: 5, pA, spd,
                    auxA: MathF.Sin(phA) * 285f, auxB: 102f, auxInt: 0,
                    moveAmp: 285f, moveFreq: 0.044f, movePhase: phA);
                AddPhase3ConstellObstacle(Vector2.Zero, 540f, 295f, kind: 5, pB, spd,
                    auxA: MathF.Sin(phB) * 165f, auxB: 84f, auxInt: 1,
                    moveAmp: 165f, moveFreq: 0.048f, movePhase: phB, zOffset: 1.55f);
                return 96;
            }

            case Phase3Act2WaveKind.GridThenWall: // Сетка 3x3 -> Горизонтальный заслон
            {
                int row = Main.rand.Next(3);
                int colA = Main.rand.Next(2);
                int cellA = row * 3 + colA;
                int cellB = row * 3 + colA + 1;
                AddPhase3ConstellObstacle(Vector2.Zero, 520f, 295f, kind: 4, pA, spd, auxInt: cellA | (cellB << 8));
                float blockY = row == 0 ? 155f : (row == 2 ? -155f : (Main.rand.NextBool() ? -168f : 168f));
                AddPhase3ConstellObstacle(new Vector2(0f, blockY), 540f, 148f, kind: 0, pB, spd, zOffset: 1.42f);
                return 88;
            }

            case Phase3Act2WaveKind.DoubleGridCascade: // 2 смещённые сетки 3x3 подряд
            {
                int c1 = Main.rand.Next(9);
                int r1 = c1 / 3;
                int col1 = c1 % 3;
                int r2 = (r1 + (Main.rand.NextBool() ? 1 : 2)) % 3;
                int col2 = (col1 + (Main.rand.NextBool() ? 1 : 2)) % 3;
                int c2 = r2 * 3 + col2;
                AddPhase3ConstellObstacle(Vector2.Zero, 520f, 295f, kind: 4, pA, spd, auxInt: c1 | (255 << 8));
                AddPhase3ConstellObstacle(Vector2.Zero, 520f, 295f, kind: 4, pB, spd, auxInt: c2 | (255 << 8), zOffset: 1.62f);
                return 104;
            }

            case Phase3Act2WaveKind.DoubleTriCutoutCircles: // 2 встречных круга с 3 треугольными вырезами (смещены на 60°!)
            {
                float dir = Main.rand.NextBool() ? 1f : -1f;
                float startRot = Main.rand.NextFloat(MathHelper.TwoPi);
                AddPhase3ConstellObstacle(Vector2.Zero, 495f, 105f, kind: 2, pA, spd,
                    rot: startRot, rotVel: dir * 0.0045f, auxA: 0.42f, auxInt: 3);
                AddPhase3ConstellObstacle(Vector2.Zero, 495f, 105f, kind: 2, pB, spd,
                    rot: startRot + MathHelper.Pi / 3f, rotVel: -dir * 0.0045f, auxA: 0.42f, auxInt: 3, zOffset: 1.72f);
                return 112;
            }

            case Phase3Act2WaveKind.CornerWallThenTriangle: // Г-стена -> Отражённый треугольник
            {
                float topOrBot = Main.rand.NextBool() ? -1f : 1f;
                float leftOrRight = Main.rand.NextBool() ? -1f : 1f;
                AddPhase3ConstellObstacle(new Vector2(0f, topOrBot * 155f), 540f, 155f, kind: 0, pA, spd);
                AddPhase3ConstellObstacle(new Vector2(leftOrRight * 265f, 0f), 275f, 300f, kind: 1, pB, spd, zOffset: 1.15f);
                int triCorner = (topOrBot < 0f ? 0 : 2) + (leftOrRight < 0f ? 0 : 1);
                AddPhase3ConstellObstacle(Vector2.Zero, Phase3ArenaHalfWidthPx, Phase3ArenaHalfHeightPx,
                    kind: 6, (byte)((pB + 1) % 3), spd, auxInt: triCorner, zOffset: 2.35f);
                return 118;
            }

            case Phase3Act2WaveKind.TriangleRing45Sandwich: // Треугольник -> 45°-Кольцо -> Обратный треугольник
            {
                int cA = Main.rand.Next(2);
                int cB = cA == 0 ? 3 : 2;
                float pocketAng = cA == 0 ? -MathHelper.PiOver4 : -(MathHelper.Pi - MathHelper.PiOver4);
                AddPhase3ConstellObstacle(Vector2.Zero, Phase3ArenaHalfWidthPx, Phase3ArenaHalfHeightPx,
                    kind: 6, pA, spd, auxInt: cA);
                AddPhase3ConstellObstacle(Vector2.Zero, 490f, 92f, kind: 3, pB, spd,
                    rot: pocketAng, rotVel: 0.004f, auxA: 0.48f, zOffset: 1.35f);
                AddPhase3ConstellObstacle(Vector2.Zero, Phase3ArenaHalfWidthPx, Phase3ArenaHalfHeightPx,
                    kind: 6, (byte)((pB + 1) % 3), spd, auxInt: cB, zOffset: 2.75f);
                return 126;
            }

            case Phase3Act2WaveKind.TriCutoutThenGrid: // НОВОЕ КОМБО: Круг с 3 вырезами -> 45°-Кольцо -> Сетка 3x3!
            {
                float rot0 = Main.rand.NextFloat(MathHelper.TwoPi);
                AddPhase3ConstellObstacle(Vector2.Zero, 495f, 105f, kind: 2, pA, spd,
                    rot: rot0, rotVel: 0.004f, auxA: 0.42f, auxInt: 3);
                AddPhase3ConstellObstacle(Vector2.Zero, 490f, 92f, kind: 3, pB, spd,
                    rot: rot0 + MathHelper.PiOver2, rotVel: -0.004f, auxA: 0.48f, zOffset: 1.48f);
                int openCell = Main.rand.Next(9);
                AddPhase3ConstellObstacle(Vector2.Zero, 520f, 295f, kind: 4, (byte)((pB + 1) % 3), spd,
                    auxInt: openCell | (255 << 8), zOffset: 2.95f);
                return 134;
            }

            case Phase3Act2WaveKind.MovingPocketTriangleCombo: // НОВОЕ КОМБО: Движущийся карман -> 2 отражённых треугольника!
            {
                float ph = Main.rand.NextFloat(MathHelper.TwoPi);
                AddPhase3ConstellObstacle(Vector2.Zero, 540f, 295f, kind: 5, pA, spd,
                    auxA: MathF.Sin(ph) * 265f, auxB: 100f, auxInt: 0,
                    moveAmp: 265f, moveFreq: 0.046f, movePhase: ph);
                int cA = Main.rand.Next(4);
                int cB = cA ^ 3; // Противоположный по диагонали угол!
                AddPhase3ConstellObstacle(Vector2.Zero, Phase3ArenaHalfWidthPx, Phase3ArenaHalfHeightPx,
                    kind: 6, pB, spd, auxInt: cA, zOffset: 1.45f);
                AddPhase3ConstellObstacle(Vector2.Zero, Phase3ArenaHalfWidthPx, Phase3ArenaHalfHeightPx,
                    kind: 6, (byte)((pB + 1) % 3), spd, auxInt: cB, zOffset: 2.75f);
                return 132;
            }

            default: // TwinSidesSlotMoving: Двойные боковые -> Щель -> Движущийся карман
            {
                AddPhase3ConstellObstacle(new Vector2(-365f, 0f), 185f, 300f, kind: 1, pA, spd);
                AddPhase3ConstellObstacle(new Vector2(365f, 0f), 185f, 300f, kind: 1, pA, spd);
                AddPhase3ConstellObstacle(Vector2.Zero, 540f, 112f, kind: 0, pB, spd, zOffset: 1.30f);
                float ph = Main.rand.NextFloat(MathHelper.TwoPi);
                AddPhase3ConstellObstacle(Vector2.Zero, 540f, 295f, kind: 5, (byte)((pB + 1) % 3), spd,
                    auxA: MathF.Sin(ph) * 260f, auxB: 100f, auxInt: 0,
                    moveAmp: 260f, moveFreq: 0.044f, movePhase: ph, zOffset: 2.65f);
                return 122;
            }
        }
    }

    private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = (p.X - b.X) * (a.Y - b.Y) - (a.X - b.X) * (p.Y - b.Y);
        float d2 = (p.X - c.X) * (b.Y - c.Y) - (b.X - c.X) * (p.Y - c.Y);
        float d3 = (p.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (p.Y - a.Y);
        bool hasNeg = (d1 < 0f) || (d2 < 0f) || (d3 < 0f);
        bool hasPos = (d1 > 0f) || (d2 > 0f) || (d3 > 0f);
        return !(hasNeg && hasPos);
    }

    private static bool CheckPhase3ConstellObstacleHit(Vector2 playerCenter, in Phase3ConstellObstacle obs)
    {
        float pad = Phase3PlayerStarHitRadiusPx;
        Vector2 rel = playerCenter - obs.CenterWorld;

        switch (obs.Kind)
        {
            case 0: // HorizontalWall
            case 1: // SideWall
            {
                float hx = Math.Max(10f, obs.HalfSizeX - 10f) + pad;
                float hy = Math.Max(10f, obs.HalfSizeY - 10f) + pad;
                return MathF.Abs(rel.X) <= hx && MathF.Abs(rel.Y) <= hy;
            }

            case 2: // TriCutoutCircle (круговое созвездие с 3 треугольными вырезами для пролёта!)
            {
                float outerR = obs.HalfSizeX;
                if (rel.Length() > outerR - 6f + pad)
                    return false;

                float safeInR = Math.Max(46f, obs.HalfSizeY - 10f);
                float safeHalfAng = Math.Max(0.24f, obs.AuxA) + 0.035f;
                float safeOutR = outerR + 38f;

                // Проверяем попадание в любой из 3 безопасных треугольных вырезов (120° друг от друга!)
                for (int m = 0; m < 3; m++)
                {
                    float cutCenter = obs.Rotation + m * (MathHelper.TwoPi / 3f);
                    Vector2 pIn = cutCenter.ToRotationVector2() * safeInR;
                    Vector2 pLeft = (cutCenter - safeHalfAng).ToRotationVector2() * safeOutR;
                    Vector2 pRight = (cutCenter + safeHalfAng).ToRotationVector2() * safeOutR;
                    if (PointInTriangle(rel, pIn, pLeft, pRight))
                        return false; // Внутри треугольного окна пролёта — безопасно!
                }
                return true;
            }

            case 3: // Ring45Pocket / Classic 360° Spiral ring
            {
                float dist = rel.Length();
                if (dist > obs.HalfSizeX - 6f + pad)
                    return false;
                if (dist < obs.HalfSizeY - 12f)
                    return true;

                float ang = rel.ToRotation();
                float diff = MathF.Abs(MathHelper.WrapAngle(ang - obs.Rotation));
                return diff >= Math.Max(0.18f, obs.AuxA - 0.045f);
            }

            case 4: // GridConstell 3x3
            {
                if (MathF.Abs(rel.X) > obs.HalfSizeX || MathF.Abs(rel.Y) > obs.HalfSizeY)
                    return false;
                float cellW = (obs.HalfSizeX * 2f) / 3f;
                float cellH = (obs.HalfSizeY * 2f) / 3f;
                int col = Math.Clamp((int)MathF.Floor((rel.X + obs.HalfSizeX) / cellW), 0, 2);
                int row = Math.Clamp((int)MathF.Floor((rel.Y + obs.HalfSizeY) / cellH), 0, 2);
                int cellId = row * 3 + col;
                int openA = obs.AuxInt & 0xFF;
                int openB = (obs.AuxInt >> 8) & 0xFF;
                if (cellId == openA || cellId == openB)
                    return false;

                float cx = -obs.HalfSizeX + (col + 0.5f) * cellW;
                float cy = -obs.HalfSizeY + (row + 0.5f) * cellH;
                return MathF.Abs(rel.X - cx) <= (cellW * 0.46f - 6f + pad)
                    && MathF.Abs(rel.Y - cy) <= (cellH * 0.46f - 6f + pad);
            }

            case 5: // MovingPocketWall
            {
                if (MathF.Abs(rel.X) > obs.HalfSizeX || MathF.Abs(rel.Y) > obs.HalfSizeY)
                    return false;
                bool verticalGlide = obs.AuxInt == 1;
                if (!verticalGlide)
                    return MathF.Abs(rel.X - obs.AuxA) >= Math.Max(22f, obs.AuxB - pad);
                else
                    return MathF.Abs(rel.Y - obs.AuxA) >= Math.Max(22f, obs.AuxB - pad);
            }

            case 6: // CornerTriangle (0=TL safe, 1=TR safe, 2=BL safe, 3=BR safe — отражённый угловой треугольник!)
            {
                int cornerId = obs.AuxInt & 3;
                float sx = (cornerId == 1 || cornerId == 3) ? -1f : 1f;
                float sy = (cornerId == 2 || cornerId == 3) ? -1f : 1f;
                Vector2 v0 = new(obs.HalfSizeX * 1.05f * sx, obs.HalfSizeY * 1.05f * sy);
                Vector2 v1 = new(obs.HalfSizeX * 1.05f * sx, -obs.HalfSizeY * 1.25f * sy);
                Vector2 v2 = new(-obs.HalfSizeX * 1.25f * sx, obs.HalfSizeY * 1.05f * sy);

                // Слегка щадящий отступ 6px у гипотенузы, чтобы чистый пролёт вдоль кромки не цеплял!
                if (!PointInTriangle(rel, v0, v1, v2))
                    return false;
                return DistancePointToSegment(rel, v1, v2) >= 6f;
            }

            default:
                return false;
        }
    }

    private static float DistancePointToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq < 0.0001f) return Vector2.Distance(p, a);
        float t = Math.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0f, 1f);
        return Vector2.Distance(p, a + ab * t);
    }

    private void ApplyPhase3StarDamage(Player player, int hitDir, float damageScale, bool isWhiteAct)
    {
        if (_p3LocalHitCooldown > 0 || player.creativeGodMode)
            return;

        _p3LocalHitCooldown = 34;
        int damage = GetScaledProjectileDamage(damageScale);
        bool prevImmune = player.immune;
        int prevImmuneTime = player.immuneTime;
        double dealt;
        try
        {
            player.immune = false;
            dealt = player.Hurt(PlayerDeathReason.ByNPC(NPC.whoAmI), damage, hitDir, dodgeable: false);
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
            player.GetModPlayer<MinaPhase3StarPlayer>().NotifyStarHit();
            SoundEngine.PlaySound(SoundID.Item12 with { Volume = 0.85f, Pitch = 0.15f }, player.Center);
            Color c = isWhiteAct ? new Color(210, 16, 48) : new Color(255, 62, 92);
            EffectDrawing.SpawnParallaxNeedleWave(player.Center, 18, 8f, 28f, c, Color.White, lengthScale: 1.15f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(c, 0.20f, 1, 9, player.Center);
            PulseCamera(player.Center, new Vector2(hitDir, 0f), 14f, 18f, 12);
        }
    }

    internal bool TryHandlePhase3TransitionDash(Player player)
    {
        if (!IsPhase3TransitionActive)
            return false;

        var starPlayer = player.GetModPlayer<MinaPhase3StarPlayer>();
        Vector2 dashDir = starPlayer.StarVelocity.LengthSquared() > 1f
            ? Vector2.Normalize(starPlayer.StarVelocity)
            : new Vector2(player.direction >= 0 ? 1f : -1f, 0f);
        starPlayer.TriggerStarDashBurst(dashDir);

        // В Акте 2: строгое парирование баллистической звезды ведьмы на белой вспышке (>= 0.85)!
        if (_p3Stage == 4 && _p2LocalParryCooldown <= 0 && !_p2Dash1Parried &&
            ((_p2AmbushStage == 2 && _p2AmbushWhiteFlash >= 0.85f) ||
             (_p2AmbushStage == 3 && _p2AmbushTick <= Phase2AmbushDashTicks)))
        {
            _p2Dash1Parried = true;
            _p2LocalParryCooldown = 14;
            player.dashDelay = 0;
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item37 with { Volume = 1.0f, Pitch = 0.42f }, player.Center);
                SoundEngine.PlaySound(SoundID.Tink with { Volume = 0.95f, Pitch = 0.78f }, player.Center);
                PulseCamera(player.Center, dashDir, 15f, 18f, 11);
                EffectDrawing.SpawnParallaxNeedleWave(player.Center, 32, 10f, 40f,
                    new Color(42, 240, 148), Color.White, lengthScale: 1.35f);
            }
        }

        return true;
    }

    // =========================================================================
    // PHASE 3 PLACEHOLDER COMBAT (до создания новых атак 3-й фазы!)
    // =========================================================================
    private void RunPhase3StarlightCollapse(Player target)
    {
        if (TickSharpDashEngine(target))
            return;

        HoverWithPeriodicReposition(target, 340f, 165f, 0.16f, 24f, allowChain: false);
        if (_stateTimer % 105 == 18)
            StartSplitBaitDashChain(target, firstWaveFeints: 2, baitPauseTicks: 38, secondWaveFeints: 2, strikesAtEnd: 1);
    }

    // =========================================================================
    // SNAPSHOTS & RENDER HOOKS FOR MinaScenePass
    // =========================================================================
    private EffectDrawing.Phase3TransitionRenderState BuildPhase3RenderState(
        out int nodeCount, out int edgeCount, out int obsCount, out int scenicCount, out int bTrailCount)
    {
        nodeCount = _p3WebNodeCount;
        for (int i = 0; i < nodeCount; i++)
        {
            ref readonly Phase3WebNode n = ref _p3WebNodes[i];
            _p3WebNodeSnapBuf[i] = new EffectDrawing.Phase3WebNodeSnapshot(
                GetPhase3WebNodeWorld(in n), n.DepthZ, n.SpawnDepthZ, n.Seed);
        }

        edgeCount = _p3WebEdgeCount;
        for (int i = 0; i < edgeCount; i++)
        {
            ref readonly Phase3WebEdge e = ref _p3WebEdges[i];
            ref readonly Phase3WebNode a = ref _p3WebNodes[e.NodeA];
            ref readonly Phase3WebNode b = ref _p3WebNodes[e.NodeB];
            _p3WebEdgeSnapBuf[i] = new EffectDrawing.Phase3WebEdgeSnapshot(
                GetPhase3WebNodeWorld(in a), a.DepthZ,
                GetPhase3WebNodeWorld(in b), b.DepthZ,
                Math.Max(a.SpawnDepthZ, b.SpawnDepthZ), e.Seed, e.IsLongitudinal);
        }

        obsCount = _p3ObstacleCount;
        for (int i = 0; i < obsCount; i++)
        {
            ref readonly Phase3ConstellObstacle o = ref _p3Obstacles[i];
            _p3ObstacleSnapBuf[i] = new EffectDrawing.Phase3ConstellObstacleSnapshot(
                o.CenterWorld, o.HalfSizeX, o.HalfSizeY, o.DepthZ, o.SpawnDepthZ,
                o.Rotation, o.AuxA, o.AuxB, o.AuxInt, o.Seed, o.Kind, o.PaletteId, o.PlaneFlash, o.RedHighlight01);
        }

        scenicCount = _p3ScenicBodyCount;
        for (int i = 0; i < scenicCount; i++)
        {
            ref readonly Phase3ScenicBody s = ref _p3ScenicBodies[i];
            _p3ScenicSnapBuf[i] = new EffectDrawing.Phase3ScenicBodySnapshot(
                s.CenterWorld, s.RadiusWorld, s.DepthZ, s.SpawnDepthZ, s.SpeedZ, s.TiltRad, s.Seed, s.Kind);
        }

        Player? lp = !Main.dedServ && Main.LocalPlayer is { active: true } p ? p : null;
        var sp = lp?.GetModPlayer<MinaPhase3StarPlayer>();

        float whiteAlpha = _p3Stage == 1
            ? MathHelper.SmoothStep(0f, 1f, Math.Clamp(_p3StageTimer / 6f, 0f, 1f))
            : 0f;

        var ballisticSnap = new EffectDrawing.AbyssZAmbushSnapshot(
            Active: _p3Stage == 4 && _p2AmbushStage != 0,
            Stage: _p2AmbushStage,
            DepthZ: _p2AmbushDepthZ,
            CrossWorld: _p2AmbushCrossWorld,
            VanishWorld: _p2AmbushVanishWorld,
            VanishFlash01: _p2AmbushVanishFlash,
            WhiteFlash01: _p2AmbushWhiteFlash,
            CrossSpinAngle: _p2AmbushCrossSpin,
            WasParried: _p2Dash1Parried,
            SpawnFlash01: _p2AmbushSpawnFlash
        );
        bTrailCount = (_p3Stage == 4 && _p2AmbushStage == 2) ? _p2AmbushTrailCount : 0;

        return new EffectDrawing.Phase3TransitionRenderState(
            Stage: _p3Stage,
            WhiteoutAlpha: whiteAlpha,
            ZOffset: _p3ZOffset,
            ZSpeed01: _p3ZSpeed01,
            TotalProgress01: Math.Clamp(_p3TotalTimer / (float)Phase3TransTotalTicks, 0f, 1f),
            Act1Distance01: Math.Clamp(_p3Act1Dist / Phase3Act1TargetDist, 0f, 1f),
            BoostingSpace: sp?.HoldingSpaceBoost ?? false,
            BoostHintAlpha: (_p3Stage == 2 && _p3StageTimer < Phase3Act1HintDurationTicks)
                ? MathHelper.SmoothStep(0f, 1f, Math.Clamp(_p3StageTimer / 14f, 0f, 1f))
                    * MathHelper.SmoothStep(0f, 1f, Math.Clamp((Phase3Act1HintDurationTicks - _p3StageTimer) / 30f, 0f, 1f))
                : (_p3Stage == 4 && _p3StageTimer < Phase3Act2HintDurationTicks)
                    ? MathHelper.SmoothStep(0f, 1f, Math.Clamp(_p3StageTimer / 16f, 0f, 1f))
                        * MathHelper.SmoothStep(0f, 1f, Math.Clamp((Phase3Act2HintDurationTicks - _p3StageTimer) / 32f, 0f, 1f))
                    : 0f,
            ArenaCenterWorld: _p3ArenaCenter,
            PlayerWorld: lp?.Center ?? _p3ArenaCenter,
            PlayerVelocity: sp?.StarVelocity ?? Vector2.Zero,
            PlayerHurting: sp?.IsHurtFlashing ?? false,
            FleeingMinaWorld: _p3FleeingMinaWorld,
            FleeingMinaZ: _p3FleeingMinaZ,
            FleeingMinaVisible: _p3Stage == 2,
            Act2Ballistic: ballisticSnap
        );
    }

    internal void DrawPhase3TransitionBackgroundLayer(SpriteBatch sb, int viewportWidth, int viewportHeight)
    {
        if (!IsPhase3TransitionActive) return;
        var state = BuildPhase3RenderState(out int nCount, out int eCount, out int oCount, out int scCount, out int btCount);
        EffectDrawing.DrawPhase3TransitionBackground(
            sb,
            in state,
            _p3WebNodeSnapBuf.AsSpan(0, nCount),
            _p3WebEdgeSnapBuf.AsSpan(0, eCount),
            _p3FleeingMinaTrail.AsSpan(0, _p3FleeingMinaTrailCount),
            _p3ObstacleSnapBuf.AsSpan(0, oCount),
            _p3ScenicSnapBuf.AsSpan(0, scCount),
            _p2AmbushBallisticTrail.AsSpan(0, btCount),
            viewportWidth,
            viewportHeight
        );
    }

    internal void DrawPhase3TransitionForegroundLayer(SpriteBatch sb, int canvasWidth, int canvasHeight)
    {
        if (!IsPhase3TransitionActive) return;
        var state = BuildPhase3RenderState(out int nCount, out int eCount, out int oCount, out int scCount, out int btCount);
        ReadOnlySpan<Vector2> pTrail = !Main.dedServ && Main.LocalPlayer is { active: true } lp
            ? lp.GetModPlayer<MinaPhase3StarPlayer>().TrailSpan
            : default;

        EffectDrawing.DrawPhase3TransitionForeground(
            sb,
            in state,
            _p3WebNodeSnapBuf.AsSpan(0, nCount),
            _p3WebEdgeSnapBuf.AsSpan(0, eCount),
            _p3FleeingMinaTrail.AsSpan(0, _p3FleeingMinaTrailCount),
            _p3ObstacleSnapBuf.AsSpan(0, oCount),
            _p3ScenicSnapBuf.AsSpan(0, scCount),
            pTrail,
            _p2AmbushBallisticTrail.AsSpan(0, btCount),
            canvasWidth,
            canvasHeight
        );
    }
}
