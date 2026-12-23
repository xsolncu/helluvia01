#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTheWitchBoss
{
    // === КОНСТАНТЫ АТАКИ 3 — АКТ 1 (2 ФАНТОМА + НАСТОЯЩАЯ МИНА) ===
    private const int Phase3MirageCloneCount = 2;                   // Ровно 2 фантома (+ настоящая Мина = 3 на экране!)
    private const int Phase3MirageAct1ParryTarget = 2;              // 2 парирования настоящей Мины -> переход в Акт 2 (Напёрстки)!
    private const float Phase3MirageMinaBaseChance = 0.20f;         // Шанс что настоящая Мина атакует первой = 20%
    private const float Phase3MirageMinaChancePerPhantom = 0.05f;   // +5% за КАЖДЫЙ выпад любого фантома!
    private const float Phase3MiragePhantomBaseChance = 0.56f;      // Собственный высокий шанс атаки каждого фантома
    private const float Phase3MiragePhantomChanceStep = 0.20f;      // Рост шанса фантома при пропуске цикла (атакуют часто и могут одновременно!)

    // === КОНСТАНТЫ АТАКИ 3 — АКТ 2 (НАПЁРСТКИ / SHELL GAME ДО 4 ПОБЕД + ОБМАННЫЙ 4-Й РАУНД!) ===
    private const int Phase3ShellSlotCount = 3;                     // 3 слота сверху: 0 = Лево, 1 = Центр, 2 = Право
    private const int Phase3ShellWinsTarget = 4;                    // 3 честных раунда + 4-й обманный раунд-засада!
    private const int Phase3ShellIntroTicks = 100;                  // ~1.67 с показ настоящей Мины в центре сверху + фраза над головой
    private const int Phase3ShellNextRoundIntroTicks = 66;          // ~1.10 с показ настоящей Мины в начале раундов 2–4
    private const int Phase3ShellRetryIntroTicks = 56;              // ~0.93 с повторный показ при перезапуске раунда после промаха
    private const int Phase3ShellSwapSlowTicks = 22;                // База Раунда 1 (1.0×): старт разгона = 22 тика (~0.37 с)
    private const int Phase3ShellSwapMidTicks = 17;                 // База Раунда 1 (1.0×): середина = 17 тиков (~0.28 с)
    private const int Phase3ShellSwapFastTicks = 13;                // База Раунда 1 (1.0×): финал = 13 тиков (~0.22 с)
    private const float Phase3ShellArcHeightPx = 112f;              // Высота встречных дуг (чтобы спрайты не сливались в кашу!)
    private const int Phase3ShellFirstAttackDelayTicks = 42;        // 0.70 с пауза после последнего свапа перед 1-м ударом (слева)
    private const int Phase3ShellBetweenAttacksTicks = 120;         // Ровно 2.00 с (120 тиков) задержка между ударами слева-направо!
    private const int Phase3ShellAmbushTelegraphTicks = 33;         // Ровно 550.0 мс (33 тика при 60 FPS) красный крест-засада в 4-м раунде!
    private const int Phase3ShellReturnTicks = 10;                  // 10 тиков возврата Мины/клона в свой верхний слот после выпада
    private const int Phase3ShellRoundWinHoldTicks = 28;            // ~0.47 с клэш-пауза после победы в раунде перед ускорением!
    private const int Phase3ShellPunishResetTicks = 40;             // ~0.67 с BLACK+RED наказание -> рестарт текущего раунда Акта 2!
    private const int Phase3MirageStunTicks = 240;                  // Ровно 4.00 с (240 тиков) стан после 4-го раунда!

    private readonly record struct ShellRoundProfile(
        float SpeedMult,
        int TotalSwaps,
        int PauseTicks,
        bool IsAmbushFakeout,
        string IntroPhrase,
        string RetryPhrase
    );

    private static readonly ShellRoundProfile[] ShellRoundProfiles =
    [
        // Раунд 1: базовая скорость (1.0×), 9 свапов
        new(1.00f,  9, 3, false, "Let's see if your eyes are quick enough.", "Watch closely this time."),
        // Раунд 2: +50% скорость (1.5×), +50% шафлов (14 свапов)
        new(1.50f, 14, 2, false, "Too easy? Let's pick up the pace!", "Watch closely this time."),
        // Раунд 3: снижена на 30% от +100% -> +70% скорость (1.7×), +100% шафлов (18 свапов)
        new(1.70f, 18, 2, false, "Still following? Let's see how long you last!", "Don't lose sight of me."),
        // Раунд 4 (обманный!): +150% скорость (2.5×), длительность как у 3-го раунда (28 свапов), на 60–80% внезапный 550 мс красный крест!
        new(2.50f, 28, 1, true,  "Enough games. Try tracking THIS!", "Blink and you'll miss it.")
    ];

    private ShellRoundProfile CurrentShellRoundProfile =>
        ShellRoundProfiles[Math.Clamp(_p3ShellWinsCount, 0, ShellRoundProfiles.Length - 1)];

    private enum MirageActStage : byte
    {
        None = 0,
        Act1_Phantoms = 1,
        Act2_ShellIntro = 2,
        Act2_ShellShuffle = 3,
        Act2_ShellWaitAttack = 4,
        Act2_ShellTelegraph = 5,
        Act2_ShellLunge = 6,
        Act2_ShellReturn = 7,
        Act2_ShellPunishReset = 8,
        Act2_ShellRoundWin = 9,
        Act2_ShellAmbushTelegraph = 10, // 4-й обманный раунд: внезапный красный крест за 550 мс на 60–80% шафла!
        Act2_ShellAmbushLunge = 11      // Молниеносный рывок из-под шафла в 4-м раунде!
    }

    private enum MirageUnitAction : byte
    {
        HoverDrift = 0,
        FeintDash = 1,
        CrossTelegraph = 2,
        LungeStrike = 3,
        LungeSlide = 4
    }

    private struct Phase3MirageClone
    {
        public Vector2 Center;
        public Vector2 Velocity;
        public float Rotation;
        public int SpriteDir;
        public int FrameIndex;
        public float BaseAlpha;
        public float BlurIntensity;

        public MirageUnitAction Action;
        public int ActionTick;
        public int ActionDuration;
        public int AttackCooldown;
        public float AttackChance;

        public Vector2 DashStart;
        public Vector2 DashEnd;
        public float DashAngle;
        public Vector2 CrossMoveVel;
        public Vector2 CrossCurveAccel;
        public Vector2 LungeDir;
        public Vector2 LockedTarget;

        public Vector2 LastLungeStart;
        public Vector2 LastLungeEnd;
        public float LungeFlash01;
        public float Seed;
    }

    private readonly Phase3MirageClone[] _p3MirageClones = new Phase3MirageClone[Phase3MirageCloneCount];
    private bool _p3MirageInitialized;
    private MirageActStage _p3MirageActStage;
    private int _p3MirageStageTick;

    // Акт 1: счётчик парирований (2 -> Акт 2) + шанс атаки Мины (20% + 5% за каждый выпад фантома)
    private int _p3MirageParryCount;
    private int _p3MiragePhantomLungesSinceMina;
    private int _p3MirageMinaCheckTimer;
    private bool _p3MirageCurrentLungeParried;
    private MirageUnitAction _p3MirageMinaAction;
    private int _p3MirageMinaTick;
    private int _p3MirageMinaDuration;

    // Акт 2 (Напёрстки / Shell Game)
    private Vector2 _p3ShellPlayerAnchor;
    private readonly Vector2[] _p3ShellSlotPos = new Vector2[Phase3ShellSlotCount];
    // _p3ShellSlotUnit[slot] = какой юнит стоит в слоте: 0 = клон 0, 1 = клон 1, 2 = настоящая Мина!
    private readonly int[] _p3ShellSlotUnit = new int[Phase3ShellSlotCount];
    private int _p3ShellSwapsDone;
    private int _p3ShellSwapA;
    private int _p3ShellSwapB;
    private int _p3ShellLastSwapMask;
    private int _p3ShellSwapTick;
    private int _p3ShellSwapDuration;
    private int _p3ShellSwapPauseLeft;
    private float _p3ShellArcDir;

    private int _p3ShellAttackSlot;          // 0 (Лево) -> 1 (Центр) -> 2 (Право)
    private int _p3ShellWaitTicksLeft;
    private int _p3ShellWaitGraceTicks;
    private int _p3ShellWinsCount;
    private bool _p3ShellIsRetry;
    private float _p3ShellRevealAlpha;
    private string _p3ShellOverheadPhrase = string.Empty;
    private Vector2 _p3ShellReturnStart;
    private int _p3ShellAmbushSwapTarget;     // На каком свапе (60–80% от 28) в 4-м раунде вспыхнет красный крест!
    private Vector2 _p3ShellAmbushOrigin;    // Позиция Мины в момент обрыва шафла на 550 мс засаду
    private int _p3ShellAmbushCloneSlotA;
    private int _p3ShellAmbushCloneSlotB;

    // === СВОЙСТВА СОСТОЯНИЯ АТАКИ 3 ===
    internal bool IsPhase3MirageActive => IsPhase3VoidActive && _p3VoidMode == Phase3VoidMode.Attack3_MirageEclipse;
    internal bool IsPhase3MirageAct2ShellActive => IsPhase3MirageActive && _p3MirageActStage >= MirageActStage.Act2_ShellIntro;
    internal bool IsPhase3MirageShellLockingPlayer => IsPhase3MirageAct2ShellActive;
    internal bool IsPhase3MirageShellIndistinguishable => IsPhase3MirageActive && _p3MirageActStage >= MirageActStage.Act2_ShellShuffle;
    internal Vector2 Phase3ShellPlayerAnchor => _p3ShellPlayerAnchor;

    internal bool IsPhase3MirageDashing => IsPhase3MirageActive && (
        (_p3MirageActStage == MirageActStage.Act1_Phantoms && _p3MirageMinaAction is MirageUnitAction.FeintDash or MirageUnitAction.CrossTelegraph or MirageUnitAction.LungeSlide)
        || _p3MirageActStage is MirageActStage.Act2_ShellShuffle or MirageActStage.Act2_ShellReturn
    );
    internal bool IsPhase3MirageLunging => IsPhase3MirageActive && (
        (_p3MirageActStage == MirageActStage.Act1_Phantoms && _p3MirageMinaAction == MirageUnitAction.LungeStrike)
        || (_p3MirageActStage == MirageActStage.Act2_ShellLunge && GetShellUnitAtSlot(_p3ShellAttackSlot) == Phase3MirageCloneCount)
        || _p3MirageActStage is MirageActStage.Act2_ShellPunishReset or MirageActStage.Act2_ShellAmbushLunge
    );

    private int GetShellUnitAtSlot(int slot) =>
        slot is >= 0 and < Phase3ShellSlotCount ? _p3ShellSlotUnit[slot] : -1;

    private int FindShellSlotOfUnit(int unitId)
    {
        for (int s = 0; s < Phase3ShellSlotCount; s++)
            if (_p3ShellSlotUnit[s] == unitId) return s;
        return 1;
    }

    private void ResetPhase3MirageState()
    {
        _p3MirageInitialized = false;
        _p3MirageActStage = MirageActStage.None;
        _p3MirageStageTick = 0;
        _p3MirageParryCount = 0;
        _p3MiragePhantomLungesSinceMina = 0;
        _p3MirageMinaCheckTimer = 0;
        _p3MirageCurrentLungeParried = false;
        _p3MirageMinaAction = MirageUnitAction.HoverDrift;
        _p3MirageMinaTick = 0;
        _p3MirageMinaDuration = 0;

        _p3ShellSwapsDone = 0;
        _p3ShellSwapA = 0;
        _p3ShellSwapB = 1;
        _p3ShellLastSwapMask = 0;
        _p3ShellSwapTick = 0;
        _p3ShellSwapDuration = Phase3ShellSwapSlowTicks;
        _p3ShellSwapPauseLeft = 0;
        _p3ShellArcDir = 1f;
        _p3ShellAttackSlot = 0;
        _p3ShellWaitTicksLeft = 0;
        _p3ShellWaitGraceTicks = 0;
        _p3ShellWinsCount = 0;
        _p3ShellIsRetry = false;
        _p3ShellRevealAlpha = 0f;
        _p3ShellOverheadPhrase = string.Empty;
        _p3ShellAmbushSwapTarget = -1;
        _p3ShellOverheadPhrase = string.Empty;

        for (int i = 0; i < Phase3MirageCloneCount; i++)
            _p3MirageClones[i] = default;
    }

    private void WritePhase3MirageSync(BinaryWriter writer)
    {
        writer.Write((byte)_p3MirageActStage);
        writer.Write((byte)_p3MirageParryCount);
        writer.Write((byte)_p3MiragePhantomLungesSinceMina);
        writer.Write((byte)_p3MirageMinaAction);
        writer.Write((byte)_p3ShellAttackSlot);
        writer.Write((byte)_p3ShellWinsCount);
        writer.WriteVector2(_p3ShellPlayerAnchor);
    }

    private void ReadPhase3MirageSync(BinaryReader reader)
    {
        _p3MirageActStage = (MirageActStage)reader.ReadByte();
        _p3MirageParryCount = reader.ReadByte();
        _p3MiragePhantomLungesSinceMina = reader.ReadByte();
        _p3MirageMinaAction = (MirageUnitAction)reader.ReadByte();
        _p3ShellAttackSlot = reader.ReadByte();
        _p3ShellWinsCount = reader.ReadByte();
        _p3ShellPlayerAnchor = reader.ReadVector2();
    }

    // =========================================================================
    // СТАРТ АТАКИ 3 (АКТ 1: 2 ФАНТОМА ИЛИ ПРЯМОЙ СТАРТ АКТА 2: НАПЁРСТКИ)
    // =========================================================================
    internal void BeginPhase3Attack3Mirage(Player target, bool startAtAct2Shells = false, int startShellWins = 0)
    {
        ResetPhase3MirageState();

        _p3VoidMode = Phase3VoidMode.Attack3_MirageEclipse;
        _p3NextModeAfterVuln = Phase3VoidMode.Attack1_HyperBlitz;
        _p3VoidAction = Phase3VoidAction.None;
        _p3IaijutsuStage = Phase3IaijutsuStage.None;
        _p3MirageInitialized = true;

        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        NPC.rotation = 0f;

        if (startAtAct2Shells)
        {
            _p3MirageParryCount = Phase3MirageAct1ParryTarget;
            _p3ShellWinsCount = Math.Clamp(startShellWins, 0, Phase3ShellWinsTarget - 1);
            BeginPhase3MirageAct2ShellRound(target, isRetry: false);
            return;
        }

        _p3MirageActStage = MirageActStage.Act1_Phantoms;
        _p3MirageStageTick = 0;

        GetPhase3ScreenWorldBounds(screenMarginX: 86f, screenMarginY: 94f, out float minX, out float maxX, out float minY, out float maxY);
        Vector2 screenCenter = new((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
        float rx = Math.Max(180f, (maxX - minX) * 0.38f);
        float ry = Math.Max(120f, (maxY - minY) * 0.36f);

        // Расставляем 3 Мины треугольником по экрану (2 фантома + 1 настоящая)
        int minaSlot = Main.rand.Next(3);
        float baseAngle = Main.rand.NextFloat(MathHelper.TwoPi);
        int cloneCursor = 0;

        for (int s = 0; s < 3; s++)
        {
            float ang = baseAngle + s * (MathHelper.TwoPi / 3f);
            Vector2 pos = ClampMinaToPhase3Screen(screenCenter + new Vector2(MathF.Cos(ang) * rx, MathF.Sin(ang) * ry));

            if (s == minaSlot)
            {
                NPC.Center = pos;
                NPC.oldPosition = NPC.position;
                NPC.velocity = Vector2.Zero;
                NPC.spriteDirection = target.Center.X >= pos.X ? 1 : -1;
                SetAnimState(MinaAnimState.Hover, forceRestart: true);
            }
            else
            {
                _p3MirageClones[cloneCursor++] = new Phase3MirageClone
                {
                    Center = pos,
                    Velocity = Vector2.Zero,
                    Rotation = 0f,
                    SpriteDir = target.Center.X >= pos.X ? 1 : -1,
                    FrameIndex = Main.rand.Next(0, 4),
                    BaseAlpha = Main.rand.NextFloat(0.62f, 0.72f), // Полупрозрачные фантомы в Акте 1!
                    BlurIntensity = 0f,
                    Action = MirageUnitAction.HoverDrift,
                    ActionTick = 0,
                    ActionDuration = Main.rand.Next(6, 16),
                    AttackCooldown = Main.rand.Next(18, 44), // Быстрый первый заход фантомов!
                    AttackChance = Phase3MiragePhantomBaseChance,
                    LungeDir = (target.Center - pos).SafeNormalize(Vector2.UnitX),
                    Seed = Main.rand.NextFloat(100f)
                };
            }
        }

        _p3MirageMinaAction = MirageUnitAction.HoverDrift;
        _p3MirageMinaTick = 0;
        _p3MirageMinaDuration = Main.rand.Next(8, 18);
        _p3MiragePhantomLungesSinceMina = 0; // Первый ролл настоящей Мины = ровно 20%!
        _p3MirageMinaCheckTimer = Main.rand.Next(24, 42);

        if (!Main.dedServ)
        {
            AddPhase3VoidRing(screenCenter, 220f, kind: 0, maxAge: 20);
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 0.85f, Pitch = 0.28f }, screenCenter);
            for (int i = 0; i < Phase3MirageCloneCount; i++)
                AddPhase3VoidRing(_p3MirageClones[i].Center, 84f, kind: 4, maxAge: 14);
        }

        NPC.netUpdate = true;
    }

    // =========================================================================
    // ГЛАВНЫЙ ТИК АТАКИ 3 (АКТ 1 + АКТ 2)
    // =========================================================================
    private void TickPhase3Attack3Mirage(Player target)
    {
        if (!_p3MirageInitialized)
            BeginPhase3Attack3Mirage(target);

        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        _p3MirageStageTick++;

        for (int i = 0; i < Phase3MirageCloneCount; i++)
        {
            if (_p3MirageClones[i].LungeFlash01 > 0f)
                _p3MirageClones[i].LungeFlash01 = Math.Max(0f, _p3MirageClones[i].LungeFlash01 - 0.14f);
        }

        if (_p3MirageActStage == MirageActStage.Act1_Phantoms)
            TickPhase3MirageAct1(target);
        else
            TickPhase3MirageAct2ShellGame(target);
    }

    // =========================================================================
    // АКТ 1: 2 ФАНТОМА (ЧАСТЫЕ / ОДНОВРЕМЕННЫЕ АТАКИ) + МИНА (20% + 5% ЗА ФАНТОМА)
    // =========================================================================
    private void TickPhase3MirageAct1(Player target)
    {
        // 1. Каждый из 2 фантомов работает абсолютно независимо и может атаковать одновременно с другим фантомом или Миной!
        for (int i = 0; i < Phase3MirageCloneCount; i++)
            TickPhase3MirageAct1Clone(i, target);

        // 2. Настоящая Мина тоже постоянно делает рывки и независимо проверяет свой шанс атаки (20% + 5% за каждый выпад фантома)!
        TickPhase3MirageAct1RealMina(target);
    }

    private Vector2 PickMirageDashDestination(Vector2 fromPos, Player target)
    {
        GetPhase3ScreenWorldBounds(screenMarginX: 66f, screenMarginY: 74f, out float minX, out float maxX, out float minY, out float maxY);
        Vector2 screenCenter = new((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
        float boundX = Math.Max(160f, (maxX - minX) * 0.5f);
        float boundY = Math.Max(110f, (maxY - minY) * 0.5f);

        Vector2 dest = fromPos;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            int style = Main.rand.Next(3);
            dest = style switch
            {
                0 => new Vector2(
                    screenCenter.X + (fromPos.X >= target.Center.X ? -1f : 1f) * Main.rand.NextFloat(boundX * 0.35f, boundX * 0.96f),
                    screenCenter.Y + Main.rand.NextFloat(-boundY * 0.88f, boundY * 0.88f)
                ),
                1 => target.Center + Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2() * Main.rand.NextFloat(220f, 400f),
                _ => screenCenter + new Vector2(
                    Main.rand.NextFloat(-boundX * 0.96f, boundX * 0.96f),
                    Main.rand.NextFloat(-boundY * 0.92f, boundY * 0.92f)
                )
            };

            dest = ClampMinaToPhase3Screen(dest);
            if (Vector2.DistanceSquared(dest, fromPos) >= 220f * 220f)
                break;
        }
        return dest;
    }

    private void StartPhase3MirageCloneFeint(ref Phase3MirageClone c, Player target)
    {
        Vector2 dest = PickMirageDashDestination(c.Center, target);
        c.Action = MirageUnitAction.FeintDash;
        c.ActionTick = 0;
        c.ActionDuration = Main.rand.Next(4, 7);
        c.DashStart = c.Center;
        c.DashEnd = dest;
        Vector2 delta = dest - c.Center;
        c.DashAngle = delta.LengthSquared() > 4f ? delta.ToRotation() : (target.Center - c.Center).ToRotation();
        c.SpriteDir = delta.X >= 0f ? 1 : -1;
        c.FrameIndex = 5;

        // За КАЖДОЙ Миной (и за фантомами тоже!) остаются созвездия!
        AddPhase3DashConstellation(c.DashStart, c.DashEnd, isLunge: false);
        TriggerPhase3GlyphDashPulse(isAttackingLunge: false);

        if (!Main.dedServ)
        {
            AddPhase3VoidRing(c.DashStart, 68f, kind: 0, maxAge: 12);
            SoundEngine.PlaySound(SoundID.Item71 with
            {
                Volume = 0.30f,
                Pitch = Main.rand.NextFloat(0.55f, 0.95f),
                PitchVariance = 0f,
                MaxInstances = 2,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, c.Center);
        }
    }

    private void StartPhase3MirageCloneCross(ref Phase3MirageClone c, Player target)
    {
        c.Action = MirageUnitAction.CrossTelegraph;
        c.ActionTick = 0;
        c.ActionDuration = Phase3VoidCrossTelegraphTicks; // 19 тиков (~317 мс)
        c.AttackChance = Phase3MiragePhantomBaseChance;

        Vector2 toP = (target.Center - c.Center).SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-toP.Y, toP.X);
        float flankSide = Main.rand.NextBool() ? 1f : -1f;
        Vector2 desired = ClampMinaToPhase3Screen(target.Center - toP * Main.rand.NextFloat(260f, 380f) + perp * (flankSide * Main.rand.NextFloat(210f, 330f)));
        Vector2 travel = desired - c.Center;
        if (travel.Length() < 160f)
        {
            desired = ClampMinaToPhase3Screen(c.Center + perp * (flankSide * 290f));
            travel = desired - c.Center;
        }

        c.CrossMoveVel = travel / Phase3VoidCrossTelegraphTicks;
        c.CrossCurveAccel = new Vector2(-c.CrossMoveVel.Y, c.CrossMoveVel.X).SafeNormalize(Vector2.UnitY) * (flankSide * 1.10f);
        c.LockedTarget = target.Center;
        c.LungeDir = (c.LockedTarget - c.Center).SafeNormalize(Vector2.UnitX);
        c.SpriteDir = c.LungeDir.X >= 0f ? 1 : -1;
        c.FrameIndex = 8;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item29 with
            {
                Volume = 0.78f,
                Pitch = 0.88f,
                PitchVariance = 0f,
                MaxInstances = 2,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, c.Center);
            AddPhase3VoidRing(c.Center, 128f, kind: 4, maxAge: 14);
        }
    }

    private void StartPhase3MirageCloneLunge(ref Phase3MirageClone c, Player target)
    {
        c.Action = MirageUnitAction.LungeStrike;
        c.ActionTick = 0;
        c.ActionDuration = Phase3VoidLungeTicks;

        Vector2 start = ClampMinaToPhase3Screen(c.Center);
        c.Center = start;
        Vector2 toLocked = c.LockedTarget - start;
        c.LungeDir = toLocked.LengthSquared() > 16f
            ? Vector2.Normalize(toLocked)
            : (target.Center - start).SafeNormalize(Vector2.UnitX);

        float dist = Math.Max(Vector2.Distance(start, c.LockedTarget), Vector2.Distance(start, target.Center));
        Vector2 end = ClipRayToPhase3Screen(start, c.LungeDir, Math.Clamp(dist + 310f, 340f, 1360f));
        if (Vector2.DistanceSquared(start, end) < 90f * 90f)
            end = ClampMinaToPhase3Screen(c.LockedTarget);

        c.DashStart = start;
        c.DashEnd = end;
        c.DashAngle = (end - start).LengthSquared() > 4f ? (end - start).ToRotation() : c.LungeDir.ToRotation();
        c.SpriteDir = c.LungeDir.X >= 0f ? 1 : -1;
        c.FrameIndex = 10;

        c.LastLungeStart = start;
        c.LastLungeEnd = end;
        c.LungeFlash01 = 1.0f;

        // Каждый выпад фантома добавляет +5% к шансу атаки настоящей Мины!
        _p3MiragePhantomLungesSinceMina = Math.Min(20, _p3MiragePhantomLungesSinceMina + 1);

        TriggerPhase3GlyphDashPulse(isAttackingLunge: false);
        AddPhase3DashConstellation(start, end, isLunge: false);

        if (!Main.dedServ)
        {
            AddPhase3VoidRing(start, 140f, kind: 4, maxAge: 16);
            SoundEngine.PlaySound(SoundID.Item71 with
            {
                Volume = 0.72f,
                Pitch = 0.65f,
                PitchVariance = 0f,
                MaxInstances = 2,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, start);
        }
    }

    private void TickPhase3MirageAct1Clone(int idx, Player target)
    {
        ref Phase3MirageClone c = ref _p3MirageClones[idx];
        c.ActionTick++;
        if (c.AttackCooldown > 0) c.AttackCooldown--;

        switch (c.Action)
        {
            case MirageUnitAction.HoverDrift:
            {
                float t = Main.GlobalTimeWrappedHourly;
                c.Velocity *= 0.86f;
                Vector2 bob = new(MathF.Cos(t * 2.8f + c.Seed) * 1.4f, MathF.Sin(t * 3.5f + c.Seed) * 1.4f);
                c.Center = ClampMinaToPhase3Screen(c.Center + c.Velocity + bob);
                c.Rotation = MathHelper.Lerp(c.Rotation, 0f, 0.22f);
                c.SpriteDir = target.Center.X >= c.Center.X ? 1 : -1;
                c.FrameIndex = ((int)(t * 8.5f + c.Seed)) & 3;
                c.BlurIntensity = MathHelper.Lerp(c.BlurIntensity, 0f, 0.25f);

                if (c.ActionTick >= c.ActionDuration)
                {
                    // Каждый фантом независимо роллит собственный шанс на атаку (атакуют часто, могут одновременно!)
                    if (c.AttackCooldown <= 0 && Main.rand.NextFloat() < c.AttackChance)
                    {
                        StartPhase3MirageCloneCross(ref c, target);
                    }
                    else
                    {
                        if (c.AttackCooldown <= 0)
                            c.AttackChance = Math.Min(1.0f, c.AttackChance + Phase3MiragePhantomChanceStep);
                        StartPhase3MirageCloneFeint(ref c, target);
                    }
                }
                break;
            }

            case MirageUnitAction.FeintDash:
            {
                float u = Math.Clamp(c.ActionTick / (float)Math.Max(1, c.ActionDuration), 0f, 1f);
                float prevU = Math.Clamp((c.ActionTick - 1) / (float)Math.Max(1, c.ActionDuration), 0f, 1f);
                float ease = 1f - MathF.Pow(1f - u, 3.4f);
                float prevEase = 1f - MathF.Pow(1f - prevU, 3.4f);

                Vector2 prevPos = Vector2.Lerp(c.DashStart, c.DashEnd, prevEase);
                Vector2 nextPos = ClampMinaToPhase3Screen(Vector2.Lerp(c.DashStart, c.DashEnd, ease));
                c.Center = nextPos;
                c.Velocity = nextPos - prevPos;
                c.FrameIndex = u < 0.35f ? 5 : (u < 0.80f ? 6 : 7);
                float tilt = c.SpriteDir == 1 ? c.DashAngle : MathHelper.WrapAngle(c.DashAngle - MathHelper.Pi);
                c.Rotation = MathHelper.Clamp(tilt * 0.28f, -0.32f, 0.32f) * (1f - u * 0.5f);
                c.BlurIntensity = MathHelper.Lerp(c.BlurIntensity, 0.65f, 0.45f);

                if (c.ActionTick >= c.ActionDuration)
                {
                    c.Rotation = 0f;
                    // Сразу после рывка фантом тоже может пойти в атаку, если его личный КД готов!
                    if (c.AttackCooldown <= 0 && Main.rand.NextFloat() < c.AttackChance)
                    {
                        StartPhase3MirageCloneCross(ref c, target);
                    }
                    else
                    {
                        if (c.AttackCooldown <= 0)
                            c.AttackChance = Math.Min(1.0f, c.AttackChance + Phase3MiragePhantomChanceStep);
                        c.Action = MirageUnitAction.HoverDrift;
                        c.ActionTick = 0;
                        c.ActionDuration = Main.rand.Next(5, 14);
                    }
                }
                break;
            }

            case MirageUnitAction.CrossTelegraph:
            {
                float u = Math.Clamp(c.ActionTick / (float)Phase3VoidCrossTelegraphTicks, 0f, 1f);
                Vector2 prev = c.Center;
                float curveEnv = MathF.Sin(u * MathHelper.Pi);
                c.Center = ClampMinaToPhase3Screen(c.Center + c.CrossMoveVel + c.CrossCurveAccel * (curveEnv * 4.2f));
                c.Velocity = c.Center - prev;

                if (c.ActionTick <= Phase3VoidCrossTelegraphTicks - Phase3VoidCrossLockLastTicks)
                {
                    Vector2 lead = Vector2.Clamp(target.velocity * 3.5f, new Vector2(-64f), new Vector2(64f));
                    c.LockedTarget = ClampMinaToPhase3Screen(target.Center + lead);
                }
                c.LungeDir = (c.LockedTarget - c.Center).SafeNormalize(c.LungeDir);
                c.SpriteDir = c.LungeDir.X >= 0f ? 1 : -1;
                c.FrameIndex = u < 0.60f ? 8 : 9;
                c.Rotation = MathHelper.Clamp(c.Velocity.X * 0.012f, -0.26f, 0.26f);
                c.BlurIntensity = MathHelper.Lerp(c.BlurIntensity, 0.58f, 0.35f);

                if (c.ActionTick >= Phase3VoidCrossTelegraphTicks)
                    StartPhase3MirageCloneLunge(ref c, target);
                break;
            }

            case MirageUnitAction.LungeStrike:
            {
                // Клон прошивает игрока насквозь, НЕ нанося урона!
                float u = Math.Clamp(c.ActionTick / (float)Math.Max(1, c.ActionDuration), 0f, 1f);
                Vector2 prev = c.Center;
                c.Center = ClampMinaToPhase3Screen(Vector2.Lerp(c.DashStart, c.DashEnd, MathF.Pow(u, 0.78f)));
                c.Velocity = c.Center - prev;
                c.SpriteDir = c.LungeDir.X >= 0f ? 1 : -1;
                c.FrameIndex = 10;
                float tilt = c.SpriteDir == 1 ? c.DashAngle : MathHelper.WrapAngle(c.DashAngle - MathHelper.Pi);
                c.Rotation = MathHelper.Clamp(tilt * 0.42f, -0.52f, 0.52f);
                c.BlurIntensity = 1.0f;

                if (c.ActionTick >= c.ActionDuration)
                {
                    c.Action = MirageUnitAction.LungeSlide;
                    c.ActionTick = 0;
                    c.ActionDuration = Phase3VoidLungeSlideTicks;
                    c.Velocity = c.LungeDir * 22f;
                    c.FrameIndex = 11;
                }
                break;
            }

            case MirageUnitAction.LungeSlide:
            {
                c.Velocity *= 0.84f;
                c.Center = ClampMinaToPhase3Screen(c.Center + c.Velocity);
                c.Rotation = MathHelper.Lerp(c.Rotation, 0f, 0.35f);
                c.FrameIndex = 11;
                c.BlurIntensity = MathHelper.Lerp(c.BlurIntensity, 0.25f, 0.30f);

                if (c.ActionTick >= c.ActionDuration)
                {
                    c.Action = MirageUnitAction.HoverDrift;
                    c.ActionTick = 0;
                    c.ActionDuration = Main.rand.Next(5, 14);
                    c.AttackCooldown = Main.rand.Next(26, 68); // 0.43..1.13 с до следующей попытки фантома!
                    c.Rotation = 0f;
                }
                break;
            }
        }
    }

    private void StartPhase3MirageMinaFeint(Player target)
    {
        Vector2 dest = PickMirageDashDestination(NPC.Center, target);
        _p3MirageMinaAction = MirageUnitAction.FeintDash;
        _p3MirageMinaTick = 0;
        _p3MirageMinaDuration = Main.rand.Next(4, 7);
        _p3VoidDashStart = NPC.Center;
        _p3VoidDashEnd = dest;
        Vector2 delta = dest - NPC.Center;
        _p3VoidDashAngle = delta.LengthSquared() > 4f ? delta.ToRotation() : (target.Center - NPC.Center).ToRotation();
        NPC.spriteDirection = delta.X >= 0f ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.SnapDash, 1);

        TriggerPhase3GlyphDashPulse(isAttackingLunge: false);
        AddPhase3DashConstellation(_p3VoidDashStart, _p3VoidDashEnd, isLunge: false);
        AddPhase3VoidRing(_p3VoidDashStart, 76f, kind: 0, maxAge: 13);
        EmitPhase3FastFeintVfx(_p3VoidDashStart, _p3VoidDashAngle);
    }

    private void StartPhase3MirageMinaCross(Player target)
    {
        _p3MirageMinaAction = MirageUnitAction.CrossTelegraph;
        _p3MirageMinaTick = 0;
        _p3MirageMinaDuration = Phase3VoidCrossTelegraphTicks; // 19 тиков (~317 мс)
        _p3MirageCurrentLungeParried = false;
        _p3VoidLungeHitDealt = false;
        _p3MiragePhantomLungesSinceMina = 0; // Сбрасываем накопленный бонус обратно к базе 20%!

        Vector2 toP = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-toP.Y, toP.X);
        float flankSide = Main.rand.NextBool() ? 1f : -1f;
        Vector2 desired = ClampMinaToPhase3Screen(target.Center - toP * Main.rand.NextFloat(260f, 390f) + perp * (flankSide * Main.rand.NextFloat(220f, 340f)));
        Vector2 travel = desired - NPC.Center;
        if (travel.Length() < 160f)
        {
            desired = ClampMinaToPhase3Screen(NPC.Center + perp * (flankSide * 300f));
            travel = desired - NPC.Center;
        }

        _p3VoidCrossMoveVel = travel / Phase3VoidCrossTelegraphTicks;
        _p3VoidCrossCurveAccel = new Vector2(-_p3VoidCrossMoveVel.Y, _p3VoidCrossMoveVel.X).SafeNormalize(Vector2.UnitY) * (flankSide * 1.15f);
        _p3VoidLockedTargetWorld = target.Center;
        _p3VoidLungeDir = (_p3VoidLockedTargetWorld - NPC.Center).SafeNormalize(Vector2.UnitX);

        NPC.spriteDirection = _p3VoidLungeDir.X >= 0f ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.PalmStrike, 0);

        if (!Main.dedServ)
        {
            ScreenPostProcessSystem.RequestFocusWarp(NPC.Center, 0.72f, powerScale: 0.16f, maxRadius: 0.44f);
            SoundEngine.PlaySound(SoundID.Tink with
            {
                Volume = 1.05f,
                Pitch = 0.74f,
                PitchVariance = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, NPC.Center);
            SoundEngine.PlaySound(SoundID.Item29 with
            {
                Volume = 0.90f,
                Pitch = 0.48f,
                PitchVariance = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, NPC.Center);
        }

        NPC.netUpdate = true;
    }

    private void StartPhase3MirageMinaLunge(Player target)
    {
        _p3MirageMinaAction = MirageUnitAction.LungeStrike;
        _p3MirageMinaTick = 0;
        _p3MirageMinaDuration = Phase3VoidLungeTicks;
        _p3VoidLungeHitDealt = false;

        Vector2 start = ClampMinaToPhase3Screen(NPC.Center);
        NPC.Center = start;

        Vector2 toLocked = _p3VoidLockedTargetWorld - start;
        _p3VoidLungeDir = toLocked.LengthSquared() > 16f
            ? Vector2.Normalize(toLocked)
            : (target.Center - start).SafeNormalize(Vector2.UnitX);

        float distToTarget = Math.Max(Vector2.Distance(start, _p3VoidLockedTargetWorld), Vector2.Distance(start, target.Center));
        Vector2 clampedEnd = ClipRayToPhase3Screen(start, _p3VoidLungeDir, Math.Clamp(distToTarget + 320f, 340f, 1360f));
        if (Vector2.DistanceSquared(start, clampedEnd) < 90f * 90f)
            clampedEnd = ClampMinaToPhase3Screen(_p3VoidLockedTargetWorld);

        _p3VoidDashStart = start;
        _p3VoidDashEnd = clampedEnd;
        _p3VoidLastLungeStart = start;
        _p3VoidLastLungeEnd = clampedEnd;
        _p3VoidLungeFlash = 1.0f;
        _p3VoidDashAngle = (clampedEnd - start).LengthSquared() > 4f
            ? (clampedEnd - start).ToRotation()
            : _p3VoidLungeDir.ToRotation();

        NPC.spriteDirection = _p3VoidLungeDir.X >= 0f ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.PalmStrike, 2);

        TriggerPhase3GlyphDashPulse(isAttackingLunge: true);
        AddPhase3VoidRing(start, 165f, kind: 2, maxAge: 18);
        AddPhase3DashConstellation(start, clampedEnd, isLunge: true);
        EmitPhase3LungeVfx(start, _p3VoidDashAngle);
        NPC.netUpdate = true;
    }

    private void TickPhase3MirageAct1RealMina(Player target)
    {
        _p3MirageMinaTick++;
        if (_p3MirageMinaCheckTimer > 0) _p3MirageMinaCheckTimer--;

        switch (_p3MirageMinaAction)
        {
            case MirageUnitAction.HoverDrift:
            {
                NPC.velocity *= 0.86f;
                Vector2 bob = new(MathF.Cos(Main.GlobalTimeWrappedHourly * 2.9f) * 1.4f, MathF.Sin(Main.GlobalTimeWrappedHourly * 3.4f) * 1.4f);
                NPC.Center = ClampMinaToPhase3Screen(NPC.Center + NPC.velocity + bob);
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.22f);
                NPC.spriteDirection = target.Center.X >= NPC.Center.X ? 1 : -1;
                SetAnimState(MinaAnimState.Hover);

                if (_p3MirageMinaTick >= _p3MirageMinaDuration)
                {
                    if (TryRollMirageAct1MinaAttack(target))
                        return;
                    StartPhase3MirageMinaFeint(target);
                }
                break;
            }

            case MirageUnitAction.FeintDash:
            {
                float u = Math.Clamp(_p3MirageMinaTick / (float)Math.Max(1, _p3MirageMinaDuration), 0f, 1f);
                float prevU = Math.Clamp((_p3MirageMinaTick - 1) / (float)Math.Max(1, _p3MirageMinaDuration), 0f, 1f);
                float ease = 1f - MathF.Pow(1f - u, 3.4f);
                float prevEase = 1f - MathF.Pow(1f - prevU, 3.4f);

                Vector2 prevPos = Vector2.Lerp(_p3VoidDashStart, _p3VoidDashEnd, prevEase);
                Vector2 nextPos = ClampMinaToPhase3Screen(Vector2.Lerp(_p3VoidDashStart, _p3VoidDashEnd, ease));
                NPC.Center = nextPos;
                NPC.velocity = nextPos - prevPos;
                SetAnimFrameDirect(MinaAnimState.SnapDash, u < 0.35f ? 1 : (u < 0.80f ? 2 : 3));

                MovingNeedles(prevPos, NPC.Center, false);
                if (!Main.dedServ && u < 0.75f)
                    MinaRupture.Trace(_p3VoidDashStart, NPC.Center, false);

                float tilt = NPC.spriteDirection == 1 ? _p3VoidDashAngle : MathHelper.WrapAngle(_p3VoidDashAngle - MathHelper.Pi);
                NPC.rotation = MathHelper.Clamp(tilt * 0.28f, -0.32f, 0.32f) * (1f - u * 0.5f);

                if (_p3MirageMinaTick >= _p3MirageMinaDuration)
                {
                    ResonantNeedlePath(_p3VoidDashStart, NPC.Center, false);
                    NPC.rotation = 0f;

                    if (TryRollMirageAct1MinaAttack(target))
                        return;

                    _p3MirageMinaAction = MirageUnitAction.HoverDrift;
                    _p3MirageMinaTick = 0;
                    _p3MirageMinaDuration = Main.rand.Next(5, 14);
                }
                break;
            }

            case MirageUnitAction.CrossTelegraph:
            {
                float u = Math.Clamp(_p3MirageMinaTick / (float)Phase3VoidCrossTelegraphTicks, 0f, 1f);
                Vector2 prevPos = NPC.Center;
                float curveEnv = MathF.Sin(u * MathHelper.Pi);
                NPC.Center = ClampMinaToPhase3Screen(NPC.Center + _p3VoidCrossMoveVel + _p3VoidCrossCurveAccel * (curveEnv * 4.5f));
                NPC.velocity = NPC.Center - prevPos;

                if (_p3MirageMinaTick <= Phase3VoidCrossTelegraphTicks - Phase3VoidCrossLockLastTicks)
                {
                    Vector2 lead = Vector2.Clamp(target.velocity * 3.5f, new Vector2(-64f), new Vector2(64f));
                    _p3VoidLockedTargetWorld = ClampMinaToPhase3Screen(target.Center + lead);
                }
                _p3VoidLungeDir = (_p3VoidLockedTargetWorld - NPC.Center).SafeNormalize(_p3VoidLungeDir);
                NPC.spriteDirection = _p3VoidLungeDir.X >= 0f ? 1 : -1;
                SetAnimFrameDirect(MinaAnimState.PalmStrike, u < 0.60f ? 0 : 1);
                NPC.rotation = MathHelper.Clamp(NPC.velocity.X * 0.012f, -0.26f, 0.26f);

                if (_p3MirageMinaTick % 2 == 0)
                    MovingNeedles(prevPos, NPC.Center, true);

                if (!Main.dedServ && _p3MirageMinaTick >= Phase3VoidCrossTelegraphTicks - 1)
                {
                    ScreenPostProcessSystem.RequestSustainedDuotone(
                        bgColor: Color.Black,
                        fgColor: Color.White,
                        intensity: 1.0f,
                        shadowFloor: 0.14f,
                        highlightCeil: 0.56f,
                        edgeAccent: 0.44f,
                        snapIn: true
                    );
                }

                if (_p3MirageMinaTick >= Phase3VoidCrossTelegraphTicks)
                    StartPhase3MirageMinaLunge(target);
                break;
            }

            case MirageUnitAction.LungeStrike:
            {
                float u = Math.Clamp(_p3MirageMinaTick / (float)Math.Max(1, _p3MirageMinaDuration), 0f, 1f);
                Vector2 prevPos = NPC.Center;
                Vector2 nextPos = ClampMinaToPhase3Screen(Vector2.Lerp(_p3VoidDashStart, _p3VoidDashEnd, MathF.Pow(u, 0.78f)));
                NPC.Center = nextPos;
                NPC.velocity = nextPos - prevPos;
                NPC.spriteDirection = _p3VoidLungeDir.X >= 0f ? 1 : -1;
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 2);

                float tilt = NPC.spriteDirection == 1 ? _p3VoidDashAngle : MathHelper.WrapAngle(_p3VoidDashAngle - MathHelper.Pi);
                NPC.rotation = MathHelper.Clamp(tilt * 0.42f, -0.52f, 0.52f);

                MovingNeedles(prevPos, NPC.Center, true);
                if (!Main.dedServ)
                    MinaRupture.Trace(_p3VoidDashStart, NPC.Center, true);

                if (!_p3VoidLungeHitDealt && !_p3MirageCurrentLungeParried && !Main.dedServ && Main.LocalPlayer is { active: true, dead: false } lp)
                {
                    float cp = 0f;
                    bool hit = Collision.CheckAABBvLineCollision(lp.position, lp.Size, prevPos, NPC.Center, Phase3VoidLungeHalfWidthPx * 2f, ref cp)
                        || Vector2.DistanceSquared(lp.Center, NPC.Center) <= 44f * 44f;

                    if (hit)
                    {
                        bool isDashing = lp.GetModPlayer<VectorOfPerditionPlayer>().IsDashing
                            || lp.GetModPlayer<MinaPhase3ScreenLockPlayer>().HasVirtualDashProtection
                            || lp.dashDelay < 0
                            || lp.eocDash > 0;

                        if (isDashing)
                        {
                            _p3VoidLungeHitDealt = true;
                            RegisterPhase3MirageAct1Parry(lp);
                        }
                        else if (_p3VoidLocalHitCooldown <= 0 && !lp.creativeGodMode)
                        {
                            _p3VoidLungeHitDealt = true;
                            _p3VoidLocalHitCooldown = 26;

                            int damage = Math.Max(34, (int)(Balance.BasePalmStrikeDamage * 0.60f));
                            int hitDir = _p3VoidLungeDir.X >= 0f ? 1 : -1;
                            double dealt = lp.Hurt(PlayerDeathReason.ByNPC(NPC.whoAmI), damage, hitDir, dodgeable: true);
                            if (dealt > 0)
                            {
                                lp.GetModPlayer<FlawlessAdvancePlayer>().BreakOnPalmHit();
                                TriggerThroughPierceEruption(lp, _p3VoidLungeDir, confirmedDashHit: true);
                                ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 24, 56), 0.30f, 1, 12, lp.Center);
                                PulseCamera(lp.Center, _p3VoidLungeDir, 19f, 18f, 15);
                            }
                        }
                    }
                }

                if (_p3MirageActStage != MirageActStage.Act1_Phantoms)
                    return;

                if (_p3MirageMinaTick >= _p3MirageMinaDuration)
                {
                    ResonantNeedlePath(_p3VoidDashStart, NPC.Center, true);
                    _p3MirageMinaAction = MirageUnitAction.LungeSlide;
                    _p3MirageMinaTick = 0;
                    _p3MirageMinaDuration = Phase3VoidLungeSlideTicks;
                    NPC.velocity = _p3VoidLungeDir * 24f;
                    SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);
                }
                break;
            }

            case MirageUnitAction.LungeSlide:
            {
                NPC.velocity *= 0.84f;
                NPC.Center = ClampMinaToPhase3Screen(NPC.Center + NPC.velocity);
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.35f);
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);

                if (_p3MirageMinaTick >= _p3MirageMinaDuration)
                {
                    NPC.rotation = 0f;
                    _p3MirageMinaAction = MirageUnitAction.HoverDrift;
                    _p3MirageMinaTick = 0;
                    _p3MirageMinaDuration = Main.rand.Next(6, 16);
                    _p3MirageMinaCheckTimer = Main.rand.Next(40, 74);
                }
                break;
            }
        }
    }

    /// <summary>
    /// Шанс атаки настоящей Мины в Акте 1:
    /// База 20% (может атаковать первой!) + 5% за КАЖДЫЙ выпад фантома!
    /// </summary>
    private bool TryRollMirageAct1MinaAttack(Player target)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || _p3MirageMinaCheckTimer > 0)
            return false;

        float chance = Math.Clamp(
            Phase3MirageMinaBaseChance + _p3MiragePhantomLungesSinceMina * Phase3MirageMinaChancePerPhantom,
            Phase3MirageMinaBaseChance,
            1.0f
        );

        _p3MirageMinaCheckTimer = Main.rand.Next(36, 68);
        if (Main.rand.NextFloat() < chance)
        {
            StartPhase3MirageMinaCross(target);
            return true;
        }
        return false;
    }

    private void RegisterPhase3MirageAct1Parry(Player player)
    {
        if (_p3MirageCurrentLungeParried || _p3MirageActStage != MirageActStage.Act1_Phantoms)
            return;

        _p3MirageCurrentLungeParried = true;
        _p3MirageParryCount = Math.Min(Phase3MirageAct1ParryTarget, _p3MirageParryCount + 1);
        _p3VoidParryPop01 = 1.0f;

        player.GetModPlayer<MinaPhase3ScreenLockPlayer>().GrantVirtualDashParryProtection(22);

        bool enterAct2 = _p3MirageParryCount >= Phase3MirageAct1ParryTarget;

        if (!Main.dedServ)
        {
            float pitch = enterAct2 ? 0.78f : 0.36f;
            SoundEngine.PlaySound(SoundID.Item37 with { Volume = 1.08f, Pitch = pitch }, player.Center);
            SoundEngine.PlaySound(SoundID.Tink with { Volume = 1.0f, Pitch = pitch + 0.16f }, player.Center);
            AddPhase3VoidRing(player.Center, enterAct2 ? 230f : 145f, kind: (byte)(enterAct2 ? 3 : 1), maxAge: enterAct2 ? 24 : 18);
            PulseCamera(player.Center, (player.Center - NPC.Center).SafeNormalize(Vector2.UnitX), enterAct2 ? 20f : 14f, 20f, enterAct2 ? 18 : 12);
            EffectDrawing.SpawnParallaxNeedleWave(player.Center, enterAct2 ? 36 : 24, 10f, 36f,
                new Color(255, 224, 128), Color.White, lengthScale: 1.30f);
        }

        if (enterAct2)
            BeginPhase3MirageAct2ShellRound(player, isRetry: false);
        else
            NPC.netUpdate = true;
    }

    // =========================================================================
    // АКТ 2: ИГРА В НАПЁРСТКИ (3 НЕРАЗЛИЧИМЫЕ МИНЫ -> ШАФЛ -> АТАКИ СЛЕВА-НАПРАВО!)
    // =========================================================================
    private void ComputeShellGamePositions()
    {
        GetPhase3ScreenWorldBounds(screenMarginX: 90f, screenMarginY: 82f, out float minX, out float maxX, out float minY, out float maxY);
        float centerX = (minX + maxX) * 0.5f;
        float halfSpanX = Math.Max(220f, (maxX - minX) * 0.30f);
        float topY = MathHelper.Lerp(minY, maxY, 0.24f);
        float playerY = MathHelper.Lerp(minY, maxY, 0.78f);

        _p3ShellSlotPos[0] = new Vector2(centerX - halfSpanX, topY); // Лево
        _p3ShellSlotPos[1] = new Vector2(centerX, topY);             // Центр (старт настоящей Мины!)
        _p3ShellSlotPos[2] = new Vector2(centerX + halfSpanX, topY); // Право
        _p3ShellPlayerAnchor = new Vector2(centerX, playerY);        // Игрок по центру в нижней части экрана!
    }

    private void BeginPhase3MirageAct2ShellRound(Player target, bool isRetry)
    {
        ComputeShellGamePositions();

        _p3MirageActStage = MirageActStage.Act2_ShellIntro;
        _p3MirageStageTick = 0;
        _p3ShellIsRetry = isRetry;
        _p3ShellRevealAlpha = 1.0f;

        _p3ShellSwapsDone = 0;
        _p3ShellLastSwapMask = 0;
        _p3ShellSwapTick = 0;
        _p3ShellSwapPauseLeft = 0;
        _p3ShellAttackSlot = 0;
        _p3ShellWaitTicksLeft = 0;
        _p3ShellWaitGraceTicks = 0;
        _p3VoidLungeFlash = 0f;

        // Начальная расстановка: Клон 0 — СЛЕВА (0), Настоящая Мина (2) — В ЦЕНТРЕ (1), Клон 1 — СПРАВА (2)!
        _p3ShellSlotUnit[0] = 0;
        _p3ShellSlotUnit[1] = Phase3MirageCloneCount; // 2 = реальная Мина
        _p3ShellSlotUnit[2] = 1;

        // Ставим настоящую Мину в Центр сверху
        NPC.Center = _p3ShellSlotPos[1];
        NPC.oldPosition = NPC.position;
        NPC.velocity = Vector2.Zero;
        NPC.rotation = 0f;
        NPC.spriteDirection = 1;
        SetAnimState(MinaAnimState.Hover, forceRestart: true);

        // Ставим 2 клонов по бокам (в Акте 2 они становятся 100% НЕРАЗЛИЧИМЫМИ от Мины!)
        for (int i = 0; i < Phase3MirageCloneCount; i++)
        {
            int slot = i == 0 ? 0 : 2;
            _p3MirageClones[i] = new Phase3MirageClone
            {
                Center = _p3ShellSlotPos[slot],
                Velocity = Vector2.Zero,
                Rotation = 0f,
                SpriteDir = slot == 0 ? 1 : -1,
                FrameIndex = 0,
                BaseAlpha = 1.0f, // 100% полная непрозрачность — неотличимы от оригинала!
                BlurIntensity = 0f,
                Action = MirageUnitAction.HoverDrift,
                LungeDir = Vector2.UnitY,
                LungeFlash01 = 0f,
                Seed = i * 31.7f + 7.1f
            };
        }

        // Телепортируем игрока в центр нижней части экрана!
        if (target.active && !target.dead)
        {
            target.Center = _p3ShellPlayerAnchor;
            target.oldPosition = target.position;
            target.velocity = Vector2.Zero;
            if (target.dashDelay > 0) target.dashDelay = 0;
            target.GetModPlayer<MinaAntiCheesePlayer>().SyncRelocatedPosition(_p3ShellPlayerAnchor);
        }

        ShellRoundProfile profile = CurrentShellRoundProfile;
        _p3ShellOverheadPhrase = isRetry ? profile.RetryPhrase : profile.IntroPhrase;

        if (profile.IsAmbushFakeout)
        {
            // На 60–80% шафла 4-го раунда (свапы 17..22 из 28) внезапно зажигается красный крест за 550 мс до рывка!
            int minSwap = Math.Max(1, (int)MathF.Ceiling(profile.TotalSwaps * 0.60f));
            int maxSwap = Math.Max(minSwap, (int)MathF.Floor(profile.TotalSwaps * 0.80f));
            _p3ShellAmbushSwapTarget = Main.rand.Next(minSwap, maxSwap + 1);
        }
        else
        {
            _p3ShellAmbushSwapTarget = -1;
        }

        if (!Main.dedServ)
        {
            AddPhase3VoidRing(_p3ShellSlotPos[1], 190f, kind: 3, maxAge: 22);
            AddPhase3VoidRing(_p3ShellPlayerAnchor, 110f, kind: 0, maxAge: 16);
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 0.90f, Pitch = 0.10f }, _p3ShellSlotPos[1]);
        }

        NPC.netUpdate = true;
    }

    private Vector2 GetShellUnitPos(int unitId) =>
        unitId == Phase3MirageCloneCount ? NPC.Center : _p3MirageClones[unitId].Center;

    private void SetShellUnitTransform(int unitId, Vector2 center, Vector2 vel, float rot, int dir, int frameIdx, float blur)
    {
        if (unitId == Phase3MirageCloneCount)
        {
            NPC.Center = center;
            NPC.velocity = vel;
            NPC.rotation = rot;
            NPC.spriteDirection = dir;
            if (frameIdx < 4)
                SetAnimState(MinaAnimState.Hover);
            else if (frameIdx < 8)
                SetAnimFrameDirect(MinaAnimState.SnapDash, frameIdx - 4);
            else
                SetAnimFrameDirect(MinaAnimState.PalmStrike, Math.Clamp(frameIdx - 8, 0, 3));
        }
        else
        {
            ref Phase3MirageClone c = ref _p3MirageClones[unitId];
            c.Center = center;
            c.Velocity = vel;
            c.Rotation = rot;
            c.SpriteDir = dir;
            c.FrameIndex = frameIdx;
            c.BlurIntensity = blur;
        }
    }

    private void HoverIdleAllShellUnitsExcept(int excludedUnitId, Player target)
    {
        float t = Main.GlobalTimeWrappedHourly;
        int hoverFrame = ((int)(t * 8.5f)) & 3;
        float bob = MathF.Sin(t * 3.4f) * 6f;

        for (int s = 0; s < Phase3ShellSlotCount; s++)
        {
            int u = _p3ShellSlotUnit[s];
            if (u == excludedUnitId)
                continue;

            Vector2 goal = _p3ShellSlotPos[s] + new Vector2(0f, bob);
            int dir = target.Center.X >= goal.X ? 1 : -1;
            SetShellUnitTransform(u, goal, Vector2.Zero, 0f, dir, hoverFrame, 0f);
        }
    }

    private void StartNextShellSwap()
    {
        // Выбираем пару слотов (не повторяя ту же пару дважды подряд; в 75% случаев двигаем слот с реальной Миной!)
        int realSlot = FindShellSlotOfUnit(Phase3MirageCloneCount);
        int a = 0, b = 1;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            if (Main.rand.NextFloat() < 0.78f)
            {
                a = realSlot;
                b = (realSlot + (Main.rand.NextBool() ? 1 : 2)) % Phase3ShellSlotCount;
            }
            else
            {
                a = Main.rand.Next(Phase3ShellSlotCount);
                b = (a + (Main.rand.NextBool() ? 1 : 2)) % Phase3ShellSlotCount;
            }

            int mask = (1 << a) | (1 << b);
            if (mask != _p3ShellLastSwapMask)
            {
                _p3ShellLastSwapMask = mask;
                break;
            }
        }

        _p3ShellSwapA = a;
        _p3ShellSwapB = b;
        _p3ShellSwapTick = 0;
        _p3ShellArcDir = Main.rand.NextBool() ? 1f : -1f;

        ShellRoundProfile profile = CurrentShellRoundProfile;
        float progress01 = _p3ShellSwapsDone / (float)Math.Max(1, profile.TotalSwaps);
        int baseTicks = progress01 switch
        {
            < 0.25f => Phase3ShellSwapSlowTicks,
            < 0.56f => Phase3ShellSwapMidTicks,
            _ => Phase3ShellSwapFastTicks
        };
        _p3ShellSwapDuration = Math.Max(5, (int)MathF.Round(baseTicks / profile.SpeedMult));

        TriggerPhase3GlyphDashPulse(isAttackingLunge: false);
        if (!Main.dedServ)
        {
            float pitch = MathHelper.Lerp(0.18f, 0.88f, Math.Clamp(progress01, 0f, 1f));
            SoundEngine.PlaySound(SoundID.Item71 with
            {
                Volume = 0.56f,
                Pitch = pitch,
                PitchVariance = 0f,
                MaxInstances = 2,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, _p3ShellSlotPos[1]);
        }
    }

    private void TickPhase3MirageAct2ShellGame(Player target)
    {
        switch (_p3MirageActStage)
        {
            case MirageActStage.Act2_ShellIntro:
            {
                int introDur = _p3ShellIsRetry
                    ? Phase3ShellRetryIntroTicks
                    : (_p3ShellWinsCount == 0 ? Phase3ShellIntroTicks : Phase3ShellNextRoundIntroTicks);
                float u = Math.Clamp(_p3MirageStageTick / (float)Math.Max(1, introDur), 0f, 1f);
                // Плавно гасим золотой маркер настоящей Мины в конце интро — дальше все 3 неотличимы!
                _p3ShellRevealAlpha = u < 0.72f ? 1.0f : Math.Clamp(1f - (u - 0.72f) / 0.28f, 0f, 1f);
                HoverIdleAllShellUnitsExcept(-1, target);

                if (_p3MirageStageTick >= introDur)
                {
                    _p3ShellRevealAlpha = 0f;
                    _p3MirageActStage = MirageActStage.Act2_ShellShuffle;
                    _p3MirageStageTick = 0;
                    _p3ShellSwapsDone = 0;
                    _p3ShellSwapPauseLeft = 0;
                    StartNextShellSwap();
                }
                break;
            }

            case MirageActStage.Act2_ShellShuffle:
            {
                _p3ShellRevealAlpha = 0f;

                if (_p3ShellSwapPauseLeft > 0)
                {
                    _p3ShellSwapPauseLeft--;
                    HoverIdleAllShellUnitsExcept(-1, target);
                    if (_p3ShellSwapPauseLeft == 0)
                    {
                        ShellRoundProfile profile = CurrentShellRoundProfile;
                        if (profile.IsAmbushFakeout && _p3ShellAmbushSwapTarget > 0 && _p3ShellSwapsDone >= _p3ShellAmbushSwapTarget)
                        {
                            // ОБМАННЫЙ 4-Й РАУНД: на 60–80% безумного шафла внезапно вспыхивает красный крест за 550 мс до рывка!
                            StartShellRound4AmbushTelegraph(target);
                        }
                        else if (_p3ShellSwapsDone >= profile.TotalSwaps)
                        {
                            // Шафл завершён -> переходим к поочерёдным атакам СЛЕВА-НАПРАВО (0 -> 1 -> 2)!
                            _p3MirageActStage = MirageActStage.Act2_ShellWaitAttack;
                            _p3MirageStageTick = 0;
                            _p3ShellAttackSlot = 0;
                            _p3ShellWaitTicksLeft = Phase3ShellFirstAttackDelayTicks;
                            _p3ShellWaitGraceTicks = 18;
                        }
                        else
                        {
                            StartNextShellSwap();
                        }
                    }
                    break;
                }

                _p3ShellSwapTick++;
                float t = Math.Clamp(_p3ShellSwapTick / (float)Math.Max(1, _p3ShellSwapDuration), 0f, 1f);
                float prevT = Math.Clamp((_p3ShellSwapTick - 1) / (float)Math.Max(1, _p3ShellSwapDuration), 0f, 1f);
                float ease = t * t * (3f - 2f * t);
                float prevEase = prevT * prevT * (3f - 2f * prevT);

                int unitA = _p3ShellSlotUnit[_p3ShellSwapA];
                int unitB = _p3ShellSlotUnit[_p3ShellSwapB];
                Vector2 pA0 = _p3ShellSlotPos[_p3ShellSwapA];
                Vector2 pB0 = _p3ShellSlotPos[_p3ShellSwapB];

                // Встречные эллиптические дуги (одна чуть выше, другая чуть ниже) -> глаза честно могут отследить Мину!
                float arcOffset = MathF.Sin(ease * MathHelper.Pi) * Phase3ShellArcHeightPx * _p3ShellArcDir;
                float prevArcOffset = MathF.Sin(prevEase * MathHelper.Pi) * Phase3ShellArcHeightPx * _p3ShellArcDir;

                Vector2 posA = Vector2.Lerp(pA0, pB0, ease) + new Vector2(0f, -arcOffset);
                Vector2 prevPosA = Vector2.Lerp(pA0, pB0, prevEase) + new Vector2(0f, -prevArcOffset);
                Vector2 posB = Vector2.Lerp(pB0, pA0, ease) + new Vector2(0f, arcOffset);
                Vector2 prevPosB = Vector2.Lerp(pB0, pA0, prevEase) + new Vector2(0f, prevArcOffset);

                int dashFrame = t < 0.35f ? 5 : (t < 0.80f ? 6 : 7);
                Vector2 velA = posA - prevPosA;
                Vector2 velB = posB - prevPosB;

                SetShellUnitTransform(unitA, posA, velA, MathHelper.Clamp(velA.X * 0.010f, -0.28f, 0.28f), velA.X >= 0f ? 1 : -1, dashFrame, 0.55f);
                SetShellUnitTransform(unitB, posB, velB, MathHelper.Clamp(velB.X * 0.010f, -0.28f, 0.28f), velB.X >= 0f ? 1 : -1, dashFrame, 0.55f);

                // Третий юнит спокойно парит на своём месте
                for (int s = 0; s < Phase3ShellSlotCount; s++)
                {
                    if (s == _p3ShellSwapA || s == _p3ShellSwapB) continue;
                    int idleU = _p3ShellSlotUnit[s];
                    float bob = MathF.Sin(Main.GlobalTimeWrappedHourly * 3.4f) * 6f;
                    int hoverF = ((int)(Main.GlobalTimeWrappedHourly * 8.5f)) & 3;
                    SetShellUnitTransform(idleU, _p3ShellSlotPos[s] + new Vector2(0f, bob), Vector2.Zero, 0f, target.Center.X >= _p3ShellSlotPos[s].X ? 1 : -1, hoverF, 0f);
                }

                if (_p3ShellSwapTick >= _p3ShellSwapDuration)
                {
                    // Меняем местами владельцев слотов и фиксируем их!
                    _p3ShellSlotUnit[_p3ShellSwapA] = unitB;
                    _p3ShellSlotUnit[_p3ShellSwapB] = unitA;
                    SetShellUnitTransform(unitB, _p3ShellSlotPos[_p3ShellSwapA], Vector2.Zero, 0f, 1, 0, 0f);
                    SetShellUnitTransform(unitA, _p3ShellSlotPos[_p3ShellSwapB], Vector2.Zero, 0f, 1, 0, 0f);

                    _p3ShellSwapsDone++;
                    _p3ShellSwapPauseLeft = CurrentShellRoundProfile.PauseTicks;
                }
                break;
            }

            case MirageActStage.Act2_ShellWaitAttack:
            {
                if (_p3ShellWaitGraceTicks > 0) _p3ShellWaitGraceTicks--;
                HoverIdleAllShellUnitsExcept(-1, target);

                if (--_p3ShellWaitTicksLeft <= 0)
                    StartShellSlotTelegraph(target);
                break;
            }

            case MirageActStage.Act2_ShellTelegraph:
            {
                int attUnit = GetShellUnitAtSlot(_p3ShellAttackSlot);
                HoverIdleAllShellUnitsExcept(attUnit, target);

                float u = Math.Clamp(_p3MirageStageTick / (float)Phase3VoidCrossTelegraphTicks, 0f, 1f);
                Vector2 slotPos = _p3ShellSlotPos[_p3ShellAttackSlot];
                Vector2 aim = (_p3ShellPlayerAnchor - slotPos).SafeNormalize(Vector2.UnitY);
                _p3VoidLungeDir = aim;

                // Небольшой замах назад перед броском сверху вниз!
                Vector2 windupPos = slotPos - aim * (MathF.Sin(u * MathHelper.PiOver2) * 28f);
                int frame = u < 0.60f ? 8 : 9;
                SetShellUnitTransform(attUnit, windupPos, Vector2.Zero, 0f, aim.X >= 0f ? 1 : -1, frame, 0.30f);

                if (!Main.dedServ && _p3MirageStageTick >= Phase3VoidCrossTelegraphTicks - 1)
                {
                    ScreenPostProcessSystem.RequestSustainedDuotone(
                        bgColor: Color.Black,
                        fgColor: Color.White,
                        intensity: 1.0f,
                        shadowFloor: 0.14f,
                        highlightCeil: 0.56f,
                        edgeAccent: 0.44f,
                        snapIn: true
                    );
                }

                if (_p3MirageStageTick >= Phase3VoidCrossTelegraphTicks)
                    StartShellSlotLunge(target);
                break;
            }

            case MirageActStage.Act2_ShellLunge:
            {
                int attUnit = GetShellUnitAtSlot(_p3ShellAttackSlot);
                HoverIdleAllShellUnitsExcept(attUnit, target);

                float u = Math.Clamp(_p3MirageStageTick / (float)Phase3VoidLungeTicks, 0f, 1f);
                Vector2 prev = GetShellUnitPos(attUnit);
                Vector2 next = ClampMinaToPhase3Screen(Vector2.Lerp(_p3VoidDashStart, _p3VoidDashEnd, MathF.Pow(u, 0.78f)));
                int dir = _p3VoidLungeDir.X >= 0f ? 1 : -1;
                float tilt = dir == 1 ? _p3VoidDashAngle : MathHelper.WrapAngle(_p3VoidDashAngle - MathHelper.Pi);
                SetShellUnitTransform(attUnit, next, next - prev, MathHelper.Clamp(tilt * 0.42f, -0.52f, 0.52f), dir, 10, 1.0f);

                if (_p3MirageStageTick >= Phase3VoidLungeTicks)
                {
                    // Если это была НАСТОЯЩАЯ Мина и игрок НЕ нажал дэш -> пропуск удара! BLACK+RED + рестарт раунда!
                    if (attUnit == Phase3MirageCloneCount)
                    {
                        TriggerShellPunishReset(target, "You let the real one slip right through!");
                        return;
                    }

                    // Если это был клон и игрок спокойно НЕ дёргался -> безвредно возвращаем клона в слот и идём к следующей Мине через 2.0 с!
                    _p3ShellReturnStart = next;
                    _p3MirageActStage = MirageActStage.Act2_ShellReturn;
                    _p3MirageStageTick = 0;
                }
                break;
            }

            case MirageActStage.Act2_ShellReturn:
            {
                int attUnit = GetShellUnitAtSlot(_p3ShellAttackSlot);
                HoverIdleAllShellUnitsExcept(attUnit, target);

                float u = Math.Clamp(_p3MirageStageTick / (float)Phase3ShellReturnTicks, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - u, 3f);
                Vector2 dest = _p3ShellSlotPos[_p3ShellAttackSlot];
                Vector2 prev = GetShellUnitPos(attUnit);
                Vector2 next = Vector2.Lerp(_p3ShellReturnStart, dest, ease);
                SetShellUnitTransform(attUnit, next, next - prev, 0f, dest.X >= prev.X ? 1 : -1, u < 0.7f ? 6 : 0, 0.35f * (1f - u));

                if (_p3MirageStageTick >= Phase3ShellReturnTicks)
                {
                    SetShellUnitTransform(attUnit, dest, Vector2.Zero, 0f, target.Center.X >= dest.X ? 1 : -1, 0, 0f);
                    _p3ShellAttackSlot++;
                    if (_p3ShellAttackSlot >= Phase3ShellSlotCount)
                    {
                        // Страховка на случай редкой рассинхронизации — перезапуск раунда
                        BeginPhase3MirageAct2ShellRound(target, isRetry: true);
                    }
                    else
                    {
                        // Очередь следующей Мины слева-направо с задержкой ровно 2.0 секунды (120 тиков)!
                        _p3MirageActStage = MirageActStage.Act2_ShellWaitAttack;
                        _p3MirageStageTick = 0;
                        _p3ShellWaitTicksLeft = Phase3ShellBetweenAttacksTicks;
                        _p3ShellWaitGraceTicks = 12;
                    }
                }
                break;
            }

            case MirageActStage.Act2_ShellPunishReset:
            {
                if (!Main.dedServ && _p3MirageStageTick <= Phase3ShellPunishResetTicks - 4)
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

                HoverIdleAllShellUnitsExcept(Phase3MirageCloneCount, target);

                float u = Math.Clamp(_p3MirageStageTick / 4f, 0f, 1f);
                Vector2 prev = NPC.Center;
                NPC.Center = ClampMinaToPhase3Screen(Vector2.Lerp(_p3VoidDashStart, _p3VoidDashEnd, MathF.Pow(u, 0.72f)));
                NPC.velocity = NPC.Center - prev;
                SetAnimFrameDirect(MinaAnimState.PalmStrike, u < 0.7f ? 2 : 3);

                // После BLACK+RED текущий раунд напёрстков начинается заново!
                if (_p3MirageStageTick >= Phase3ShellPunishResetTicks)
                    BeginPhase3MirageAct2ShellRound(target, isRetry: true);
                break;
            }

            case MirageActStage.Act2_ShellRoundWin:
            {
                // Короткая эффектная клэш-пауза после успешного парирования перед следующим (более быстрым!) раундом
                HoverIdleAllShellUnitsExcept(Phase3MirageCloneCount, target);
                NPC.velocity *= 0.82f;
                NPC.Center = ClampMinaToPhase3Screen(NPC.Center + NPC.velocity);
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.28f);
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);

                if (_p3MirageStageTick >= Phase3ShellRoundWinHoldTicks)
                    BeginPhase3MirageAct2ShellRound(target, isRetry: false);
                break;
            }

            case MirageActStage.Act2_ShellAmbushTelegraph:
            {
                // 4-Й ОБМАННЫЙ РАУНД: 550 мс (33 тика) красный крест прямо посреди безумного шафла!
                // Пока у настоящей Мины разгорается алый крест, 2 клона продолжают лихорадочно перескакивать между остальными 2 слотами!
                float u = Math.Clamp(_p3MirageStageTick / (float)Phase3ShellAmbushTelegraphTicks, 0f, 1f);
                Vector2 aim = (_p3ShellPlayerAnchor - _p3ShellAmbushOrigin).SafeNormalize(Vector2.UnitY);
                _p3VoidLungeDir = aim;

                // Настоящая Мина напряжённо подаётся чуть назад-вверх, фокусируя алый крест на игроке
                Vector2 windupPos = _p3ShellAmbushOrigin - aim * (MathF.Sin(u * MathHelper.PiOver2) * 34f);
                SetShellUnitTransform(Phase3MirageCloneCount, windupPos, Vector2.Zero, 0f, aim.X >= 0f ? 1 : -1, u < 0.65f ? 8 : 9, 0.35f);

                // 2 клона продолжают бешено меняться местами между двумя другими слотами (отвлекают глаз до самого рывка!)
                float cycle = (_p3MirageStageTick / 6.0f);
                int cycleIdx = (int)MathF.Floor(cycle);
                float ct = cycle - cycleIdx;
                float cEase = ct * ct * (3f - 2f * ct);
                bool flip = (cycleIdx & 1) == 1;
                Vector2 sA = _p3ShellSlotPos[flip ? _p3ShellAmbushCloneSlotB : _p3ShellAmbushCloneSlotA];
                Vector2 sB = _p3ShellSlotPos[flip ? _p3ShellAmbushCloneSlotA : _p3ShellAmbushCloneSlotB];
                float cArc = MathF.Sin(cEase * MathHelper.Pi) * (Phase3ShellArcHeightPx * 0.82f);
                Vector2 c0Pos = Vector2.Lerp(sA, sB, cEase) + new Vector2(0f, -cArc);
                Vector2 c1Pos = Vector2.Lerp(sB, sA, cEase) + new Vector2(0f, cArc);
                int cFrame = ct < 0.5f ? 5 : 6;
                SetShellUnitTransform(0, c0Pos, sB - sA, 0f, sB.X >= sA.X ? 1 : -1, cFrame, 0.62f);
                SetShellUnitTransform(1, c1Pos, sA - sB, 0f, sA.X >= sB.X ? 1 : -1, cFrame, 0.62f);

                // Резкий 2-тиковый BW перед самым рывком (на последних 2 тиках 550 мс окна!)
                if (!Main.dedServ && _p3MirageStageTick >= Phase3ShellAmbushTelegraphTicks - 1)
                {
                    ScreenPostProcessSystem.RequestSustainedDuotone(
                        bgColor: Color.Black,
                        fgColor: Color.White,
                        intensity: 1.0f,
                        shadowFloor: 0.14f,
                        highlightCeil: 0.56f,
                        edgeAccent: 0.44f,
                        snapIn: true
                    );
                }

                if (_p3MirageStageTick >= Phase3ShellAmbushTelegraphTicks)
                    StartShellRound4AmbushLunge(target);
                break;
            }

            case MirageActStage.Act2_ShellAmbushLunge:
            {
                HoverIdleAllShellUnitsExcept(Phase3MirageCloneCount, target);

                float u = Math.Clamp(_p3MirageStageTick / (float)Phase3VoidLungeTicks, 0f, 1f);
                Vector2 prev = NPC.Center;
                Vector2 next = ClampMinaToPhase3Screen(Vector2.Lerp(_p3VoidDashStart, _p3VoidDashEnd, MathF.Pow(u, 0.78f)));
                int dir = _p3VoidLungeDir.X >= 0f ? 1 : -1;
                float tilt = dir == 1 ? _p3VoidDashAngle : MathHelper.WrapAngle(_p3VoidDashAngle - MathHelper.Pi);
                SetShellUnitTransform(Phase3MirageCloneCount, next, next - prev, MathHelper.Clamp(tilt * 0.42f, -0.52f, 0.52f), dir, 10, 1.0f);

                if (_p3MirageStageTick >= Phase3VoidLungeTicks)
                {
                    // Не успел нажать дэш на 550 мс красный крест -> пропуск засады! BLACK+RED + рестарт 4-го раунда!
                    TriggerShellPunishReset(target, "Gotcha! You thought I'd keep playing fair?");
                    return;
                }
                break;
            }
        }
    }

    private void StartShellRound4AmbushTelegraph(Player target)
    {
        _p3MirageActStage = MirageActStage.Act2_ShellAmbushTelegraph;
        _p3MirageStageTick = 0;

        int realSlot = FindShellSlotOfUnit(Phase3MirageCloneCount);
        _p3ShellAmbushOrigin = _p3ShellSlotPos[realSlot];
        _p3ShellAmbushCloneSlotA = (realSlot + 1) % Phase3ShellSlotCount;
        _p3ShellAmbushCloneSlotB = (realSlot + 2) % Phase3ShellSlotCount;
        _p3VoidLungeDir = (_p3ShellPlayerAnchor - _p3ShellAmbushOrigin).SafeNormalize(Vector2.UnitY);

        NPC.Center = _p3ShellAmbushOrigin;
        NPC.velocity = Vector2.Zero;
        NPC.spriteDirection = _p3VoidLungeDir.X >= 0f ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.PalmStrike, 0);

        if (!Main.dedServ)
        {
            AddPhase3VoidRing(_p3ShellAmbushOrigin, 190f, kind: 2, maxAge: 18);
            ScreenPostProcessSystem.RequestFocusWarp(_p3ShellAmbushOrigin, 0.85f, powerScale: 0.18f, maxRadius: 0.52f);
            SoundEngine.PlaySound(SoundID.Tink with
            {
                Volume = 1.15f,
                Pitch = 0.82f,
                PitchVariance = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, _p3ShellAmbushOrigin);
            SoundEngine.PlaySound(SoundID.Item29 with
            {
                Volume = 0.98f,
                Pitch = 0.54f,
                PitchVariance = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, _p3ShellAmbushOrigin);
        }

        NPC.netUpdate = true;
    }

    private void StartShellRound4AmbushLunge(Player target)
    {
        _p3MirageActStage = MirageActStage.Act2_ShellAmbushLunge;
        _p3MirageStageTick = 0;

        Vector2 start = ClampMinaToPhase3Screen(NPC.Center);
        Vector2 dir = (_p3ShellPlayerAnchor - start).SafeNormalize(Vector2.UnitY);
        float dist = Vector2.Distance(start, _p3ShellPlayerAnchor);
        Vector2 end = ClipRayToPhase3Screen(start, dir, dist + 170f);

        _p3VoidDashStart = start;
        _p3VoidDashEnd = end;
        _p3VoidLastLungeStart = start;
        _p3VoidLastLungeEnd = end;
        _p3VoidLungeFlash = 1.0f;
        _p3VoidLungeDir = dir;
        _p3VoidDashAngle = dir.ToRotation();

        TriggerPhase3GlyphDashPulse(isAttackingLunge: true);
        AddPhase3DashConstellation(start, end, isLunge: true);
        AddPhase3VoidRing(start, 180f, kind: 2, maxAge: 18);
        EmitPhase3LungeVfx(start, _p3VoidDashAngle);
        NPC.netUpdate = true;
    }

    private void StartShellSlotTelegraph(Player target)
    {
        _p3MirageActStage = MirageActStage.Act2_ShellTelegraph;
        _p3MirageStageTick = 0;
        Vector2 slotPos = _p3ShellSlotPos[_p3ShellAttackSlot];
        _p3VoidLungeDir = (_p3ShellPlayerAnchor - slotPos).SafeNormalize(Vector2.UnitY);

        // ОДИНАКОВАЯ АЛАЯ ЗВЕЗДА И ОДИНАКОВЫЙ ЗВУК У ВСЕХ 3 МИН!
        if (!Main.dedServ)
        {
            ScreenPostProcessSystem.RequestFocusWarp(slotPos, 0.70f, powerScale: 0.16f, maxRadius: 0.44f);
            SoundEngine.PlaySound(SoundID.Tink with
            {
                Volume = 1.05f,
                Pitch = 0.74f,
                PitchVariance = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, slotPos);
            SoundEngine.PlaySound(SoundID.Item29 with
            {
                Volume = 0.90f,
                Pitch = 0.48f,
                PitchVariance = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, slotPos);
        }
    }

    private void StartShellSlotLunge(Player target)
    {
        _p3MirageActStage = MirageActStage.Act2_ShellLunge;
        _p3MirageStageTick = 0;

        int attUnit = GetShellUnitAtSlot(_p3ShellAttackSlot);
        Vector2 start = ClampMinaToPhase3Screen(GetShellUnitPos(attUnit));
        Vector2 dir = (_p3ShellPlayerAnchor - start).SafeNormalize(Vector2.UnitY);
        float dist = Vector2.Distance(start, _p3ShellPlayerAnchor);
        Vector2 end = ClipRayToPhase3Screen(start, dir, dist + 150f);

        _p3VoidDashStart = start;
        _p3VoidDashEnd = end;
        _p3VoidLastLungeStart = start;
        _p3VoidLastLungeEnd = end;
        _p3VoidLungeFlash = 1.0f;
        _p3VoidLungeDir = dir;
        _p3VoidDashAngle = dir.ToRotation();

        // Одинаковый алый визуал выпада и созвездие у всех 3!
        TriggerPhase3GlyphDashPulse(isAttackingLunge: true);
        AddPhase3DashConstellation(start, end, isLunge: true);
        AddPhase3VoidRing(start, 155f, kind: 2, maxAge: 18);
        EmitPhase3LungeVfx(start, _p3VoidDashAngle);
    }

    private void TriggerShellPunishReset(Player player, string chatLine)
    {
        _p3MirageActStage = MirageActStage.Act2_ShellPunishReset;
        _p3MirageStageTick = 0;

        // Наказание всегда наносит НАСТОЯЩАЯ Мина из своего текущего слота!
        int realSlot = FindShellSlotOfUnit(Phase3MirageCloneCount);
        Vector2 start = ClampMinaToPhase3Screen(_p3ShellSlotPos[realSlot]);
        NPC.Center = start;
        Vector2 dir = (player.Center - start).SafeNormalize(Vector2.UnitY);
        float dist = Vector2.Distance(start, player.Center);
        Vector2 end = ClipRayToPhase3Screen(start, dir, dist + 210f);

        _p3VoidDashStart = start;
        _p3VoidDashEnd = end;
        _p3VoidLastLungeStart = start;
        _p3VoidLastLungeEnd = end;
        _p3VoidLungeFlash = 1.0f;
        _p3VoidLungeDir = dir;
        _p3VoidDashAngle = dir.ToRotation();

        NPC.spriteDirection = dir.X >= 0f ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.PalmStrike, 2);

        TriggerPhase3GlyphDashPulse(isAttackingLunge: true);
        AddPhase3DashConstellation(start, end, isLunge: true);

        if (!player.creativeGodMode && !player.dead)
        {
            int damage = Math.Max(42, (int)(Balance.BasePalmStrikeDamage * 0.65f));
            int hitDir = dir.X >= 0f ? 1 : -1;
            bool prevImmune = player.immune;
            int prevImmuneTime = player.immuneTime;
            double dealt;
            try
            {
                player.immune = false;
                player.immuneTime = 0;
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
                player.GetModPlayer<FlawlessAdvancePlayer>().BreakOnPalmHit();
                TriggerThroughPierceEruption(player, dir, confirmedDashHit: true);
            }
        }

        if (!Main.dedServ)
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
            ScreenPostProcessSystem.TriggerImpactFrame(player.Center, ticks: 3, withDesaturate: false);
            ScreenPostProcessSystem.MinaImpact(true);
            ScreenPostProcessSystem.TriggerPixelSort(player.Center, 0.92f, _p3VoidDashAngle, 0.14f, 0.24f, 0.20f);
            AddPhase3VoidRing(player.Center, 220f, kind: 2, maxAge: 22);
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.10f, Pitch = -0.10f }, player.Center);
            MinaAudio.PlayOneShot(MinaCue.SuddenStrikeLaunch, start);
            PulseCamera(player.Center, dir, 22f, 20f, 18);
            EffectDrawing.SpawnParallaxNeedleWave(player.Center, 44, 12f, 46f,
                new Color(255, 20, 52), Color.White, lengthScale: 1.55f);
        }

        BroadcastLine(chatLine, Visuals.Palette.AmuletRuby);
        NPC.netUpdate = true;
    }

    private void RegisterShellRoundWin(Player player)
    {
        _p3ShellWinsCount = Math.Min(Phase3ShellWinsTarget, _p3ShellWinsCount + 1);
        _p3VoidParryPop01 = 1.0f;
        player.GetModPlayer<MinaPhase3ScreenLockPlayer>().GrantVirtualDashParryProtection(28);

        if (_p3ShellWinsCount >= Phase3ShellWinsTarget)
        {
            CompletePhase3Attack3Mirage(player);
            return;
        }

        // Раунд 1 или Раунд 2 выигран -> клэш-отскок и сразу переход к более быстрому раунду (+50% / +100%)!
        _p3MirageActStage = MirageActStage.Act2_ShellRoundWin;
        _p3MirageStageTick = 0;

        Vector2 repelDir = (NPC.Center - player.Center).SafeNormalize(-Vector2.UnitY);
        NPC.velocity = repelDir * 14f;

        if (!Main.dedServ)
        {
            float pitch = MathHelper.Lerp(0.35f, 0.78f, (_p3ShellWinsCount - 1) / (float)Math.Max(1, Phase3ShellWinsTarget - 2));
            SoundEngine.PlaySound(SoundID.Item37 with { Volume = 1.12f, Pitch = pitch }, player.Center);
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.88f, Pitch = 0.28f }, player.Center);
            AddPhase3VoidRing(player.Center, 190f, kind: 3, maxAge: 20);
            AddPhase3VoidRing(NPC.Center, 150f, kind: 1, maxAge: 18);
            PulseCamera(player.Center, repelDir, 18f, 20f, 14);
            ScreenPostProcessSystem.TriggerImpactFrame(player.Center, ticks: 2, withDesaturate: false);
            ScreenPostProcessSystem.TriggerBlackFlash(player.Center, angle: _p3VoidDashAngle, intensity: 0.82f, durationTicks: 12);
            EffectDrawing.SpawnParallaxNeedleWave(player.Center, 34, 10f, 40f,
                new Color(255, 224, 128), Color.White, lengthScale: 1.40f);
        }

        NPC.netUpdate = true;
    }

    private void CompletePhase3Attack3Mirage(Player player)
    {
        player.GetModPlayer<MinaPhase3ScreenLockPlayer>().GrantVirtualDashParryProtection(28);
        _p3MirageActStage = MirageActStage.None;
        _p3ShellRevealAlpha = 0f;

        BroadcastLine("Tch—you even caught my cheap shot?! Fine, take your opening!", Visuals.Palette.AmuletGold);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.18f, Pitch = -0.14f }, NPC.Center);
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.10f, Pitch = 0.22f }, NPC.Center);
            SoundEngine.PlaySound(SoundID.Item37 with { Volume = 1.12f, Pitch = 0.65f }, player.Center);
            ScreenPostProcessSystem.TriggerImpactFrame(NPC.Center, ticks: 4, withDesaturate: false);
            ScreenPostProcessSystem.TriggerBlackFlash(NPC.Center, angle: -0.32f, intensity: 0.98f, durationTicks: 16);
            ScreenPostProcessSystem.TriggerPixelSort(NPC.Center, 1.08f, 0f, 0.14f, 0.28f, 0.18f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 226, 148), 0.45f, 1, 18, NPC.Center);
            AddPhase3VoidRing(NPC.Center, 290f, kind: 3, maxAge: 28);
            AddPhase3VoidRing(player.Center, 180f, kind: 1, maxAge: 20);

            for (int i = 0; i < Phase3MirageCloneCount; i++)
            {
                EffectDrawing.SpawnParallaxNeedleWave(_p3MirageClones[i].Center, 22, 8f, 34f,
                    new Color(96, 232, 255), Color.White, lengthScale: 1.25f);
            }
        }

        EnterPhase3VulnerableWindow(player, durationTicks: Phase3MirageStunTicks, isStunned: true);
    }

    // =========================================================================
    // ОБРАБОТКА ДЭША В АКТЕ 1 И АКТЕ 2 (УНИВЕРСАЛЬНЫЙ DASH INPUT!)
    // =========================================================================
    private void HandlePhase3MirageAct1Dash(Player player)
    {
        bool realMinaAttackWindow =
            _p3MirageMinaAction is MirageUnitAction.CrossTelegraph or MirageUnitAction.LungeStrike
            || (_p3MirageMinaAction == MirageUnitAction.LungeSlide && _p3MirageMinaTick <= 2);

        if (realMinaAttackWindow)
            RegisterPhase3MirageAct1Parry(player);
    }

    internal void OnPhase3MirageShellDashInput(Player player)
    {
        if (!IsPhase3MirageAct2ShellActive || player.dead)
            return;

        if (_p3VoidDashHandledUpdate == Main.GameUpdateCount)
            return;
        _p3VoidDashHandledUpdate = Main.GameUpdateCount;

        // Во время интро, шафла и ресета нажатия безопасно игнорируем
        if (_p3MirageActStage is MirageActStage.Act2_ShellIntro or MirageActStage.Act2_ShellShuffle or MirageActStage.Act2_ShellPunishReset or MirageActStage.Act2_ShellRoundWin)
            return;

        // В обманном 4-м раунде: реакция на внезапный 550 мс красный крест (или сам рывок засады) -> ПОБЕДА И 4с СТАН!
        if (_p3MirageActStage is MirageActStage.Act2_ShellAmbushTelegraph or MirageActStage.Act2_ShellAmbushLunge)
        {
            RegisterShellRoundWin(player);
            return;
        }

        // В окне атаки текущей Мины (раунды 1–3, телеграф или сам выпад):
        if (_p3MirageActStage is MirageActStage.Act2_ShellTelegraph or MirageActStage.Act2_ShellLunge)
        {
            int attUnit = GetShellUnitAtSlot(_p3ShellAttackSlot);
            if (attUnit == Phase3MirageCloneCount)
            {
                // УСЛЕДИЛ ЗА НАСТОЯЩЕЙ МИНОЙ И НАЖАЛ DASH INPUT ИМЕННО В ЕЁ АТАКУ -> +1 ПОБЕДА (ИЗ 4)!
                RegisterShellRoundWin(player);
            }
            else
            {
                // НАЖАЛ DASH INPUT В АТАКУ КЛОНА -> НАСТОЯЩАЯ МИНА БЬЁТ И РАУНД НАЧИНАЕТСЯ ЗАНОВО!
                TriggerShellPunishReset(player, "Wrong one! Your eyes lost me.");
            }
            return;
        }

        // Фальстарт между атаками (после короткого грейса) -> тоже наказывается и перезапускает раунд!
        if (_p3MirageActStage == MirageActStage.Act2_ShellWaitAttack && _p3ShellWaitGraceTicks <= 0)
            TriggerShellPunishReset(player, "Too early! Wait for my strike.");
    }

    // =========================================================================
    // СБОР ВСЕХ ОДНОВРЕМЕННЫХ КРЕСТОВ И РОСЧЕРКОВ ДЛЯ `DrawPhase3VoidForegroundLayer`
    // =========================================================================
    private int FillPhase3MirageCrossSnapshots(Span<EffectDrawing.Phase3VoidCrossSnapshot> dest)
    {
        int count = 0;

        if (_p3MirageActStage == MirageActStage.Act1_Phantoms)
        {
            // 1. Оба фантома (могут атаковать одновременно — бело-лазурные кресты и росчерки!)
            for (int i = 0; i < Phase3MirageCloneCount && count < dest.Length; i++)
            {
                ref readonly Phase3MirageClone c = ref _p3MirageClones[i];
                bool active = c.Action == MirageUnitAction.CrossTelegraph;
                bool hasFlash = c.LungeFlash01 > 0.02f;
                if (!active && !hasFlash)
                    continue;

                dest[count++] = new EffectDrawing.Phase3VoidCrossSnapshot(
                    Active: active,
                    MinaWorld: c.Center,
                    AimDir: c.LungeDir,
                    Progress01: active ? Math.Clamp(c.ActionTick / (float)Math.Max(1, c.ActionDuration), 0f, 1f) : 0f,
                    IsDoubleFollowup: false,
                    IsLungingNow: c.Action == MirageUnitAction.LungeStrike,
                    LungeStartWorld: c.LastLungeStart,
                    LungeEndWorld: c.LastLungeEnd,
                    LungeFlash01: c.LungeFlash01,
                    IsCloneAzure: true,
                    IsLungeAzure: true
                );
            }

            // 2. Настоящая Мина (алый крест и алый росчерк!)
            bool minaActive = _p3MirageMinaAction == MirageUnitAction.CrossTelegraph;
            if ((minaActive || _p3VoidLungeFlash > 0.02f) && count < dest.Length)
            {
                dest[count++] = new EffectDrawing.Phase3VoidCrossSnapshot(
                    Active: minaActive,
                    MinaWorld: NPC.Center,
                    AimDir: _p3VoidLungeDir,
                    Progress01: minaActive ? Math.Clamp(_p3MirageMinaTick / (float)Math.Max(1, _p3MirageMinaDuration), 0f, 1f) : 0f,
                    IsDoubleFollowup: false,
                    IsLungingNow: _p3MirageMinaAction == MirageUnitAction.LungeStrike,
                    LungeStartWorld: _p3VoidLastLungeStart,
                    LungeEndWorld: _p3VoidLastLungeEnd,
                    LungeFlash01: _p3VoidLungeFlash,
                    IsCloneAzure: false,
                    IsLungeAzure: false
                );
            }
            return count;
        }

        // Акт 2 (Напёрстки): одинаковая АЛАЯ звезда у всех 3 (и 550 мс красный крест-засада на настоящей Мине в 4-м раунде!)
        bool isAmbushCross = _p3MirageActStage == MirageActStage.Act2_ShellAmbushTelegraph;
        bool shellCross = _p3MirageActStage == MirageActStage.Act2_ShellTelegraph || isAmbushCross;
        if ((shellCross || _p3VoidLungeFlash > 0.02f) && count < dest.Length)
        {
            Vector2 crossPos;
            float crossDur;
            if (isAmbushCross)
            {
                crossPos = NPC.Center;
                crossDur = Phase3ShellAmbushTelegraphTicks;
            }
            else
            {
                int attUnit = GetShellUnitAtSlot(_p3ShellAttackSlot);
                crossPos = attUnit >= 0 ? GetShellUnitPos(attUnit) : NPC.Center;
                crossDur = Phase3VoidCrossTelegraphTicks;
            }

            dest[count++] = new EffectDrawing.Phase3VoidCrossSnapshot(
                Active: shellCross,
                MinaWorld: crossPos,
                AimDir: _p3VoidLungeDir,
                Progress01: shellCross ? Math.Clamp(_p3MirageStageTick / crossDur, 0f, 1f) : 0f,
                IsDoubleFollowup: false,
                IsLungingNow: _p3MirageActStage is MirageActStage.Act2_ShellLunge or MirageActStage.Act2_ShellAmbushLunge or MirageActStage.Act2_ShellPunishReset,
                LungeStartWorld: _p3VoidLastLungeStart,
                LungeEndWorld: _p3VoidLastLungeEnd,
                LungeFlash01: _p3VoidLungeFlash,
                IsCloneAzure: false,
                IsLungeAzure: false
            );
        }

        return count;
    }

    // =========================================================================
    // ОТРИСОВКА 2 КОПИЙ МИНЫ (В АКТЕ 1 ПОЛУПРОЗРАЧНЫЕ, В АКТЕ 2 — 100% НЕОТЛИЧИМЫ!)
    // =========================================================================
    private void DrawPhase3MirageClones(
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        Texture2D tex,
        Texture2D? glowTex,
        EffectDrawing.MinaBossPalette resonance,
        Color drawColor,
        float time)
    {
        if (!IsPhase3MirageActive || !_p3MirageInitialized)
            return;

        bool indistinguishable = IsPhase3MirageAct2ShellActive;
        float pulse = 0.85f + 0.15f * MathF.Sin(time * 8f);

        for (int i = 0; i < Phase3MirageCloneCount; i++)
        {
            ref readonly Phase3MirageClone c = ref _p3MirageClones[i];
            int frameIdx = Math.Clamp(c.FrameIndex, 0, Visuals.FrameAnchors.Length - 1);
            Rectangle frameRect = GetFrameRect(tex, frameIdx);
            Vector2 origin = frameRect.Size() * 0.5f;
            float scale = GetDrawScale(frameRect);
            Vector2 drawCenter = c.Center - screenPos;
            SpriteEffects fx = c.SpriteDir == 1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

            float alpha;
            if (indistinguishable)
            {
                alpha = 1.0f;
            }
            else
            {
                bool attacking = c.Action is MirageUnitAction.CrossTelegraph or MirageUnitAction.LungeStrike;
                float shimmer = 0.94f + 0.06f * MathF.Sin(time * 6.5f + c.Seed);
                alpha = Math.Clamp((attacking ? c.BaseAlpha + 0.12f : c.BaseAlpha) * shimmer, 0f, 0.85f);
            }

            if (c.BlurIntensity > 0.06f)
            {
                EffectDrawing.DrawMinaSpriteMotionBlur(
                    sb: spriteBatch,
                    texture: tex,
                    sourceRect: frameRect,
                    screenPos: drawCenter,
                    velocityWorld: c.Velocity,
                    rotation: c.Rotation,
                    origin: origin,
                    scale: scale,
                    effects: fx,
                    blurStrength: c.BlurIntensity * alpha,
                    isSuddenStrike: false,
                    palette: resonance
                );
            }

            spriteBatch.Draw(tex, drawCenter, frameRect, drawColor * alpha, c.Rotation, origin, scale, fx, 0f);

            if (glowTex != null)
            {
                spriteBatch.Draw(glowTex, drawCenter, frameRect,
                    EffectDrawing.Emission(resonance.HotCore, pulse * alpha),
                    c.Rotation, origin, scale, fx, 0f);
            }

            MinaFrameAnchors anchors = Visuals.FrameAnchors[frameIdx];
            Vector2 eyeL = GetMirageCloneAnchorWorld(in c, new Vector2(anchors.EyeMidX - anchors.EyeHalfSpreadX, anchors.EyeMidY), frameRect, scale) - screenPos;
            Vector2 eyeR = GetMirageCloneAnchorWorld(in c, new Vector2(anchors.EyeMidX + anchors.EyeHalfSpreadX, anchors.EyeMidY), frameRect, scale) - screenPos;
            Vector2 amulet = GetMirageCloneAnchorWorld(in c, new Vector2(anchors.AmuletX, anchors.AmuletY), frameRect, scale) - screenPos;
            float amuletPow = indistinguishable
                ? _amuletPower
                : (c.Action is MirageUnitAction.CrossTelegraph or MirageUnitAction.LungeStrike ? 0.82f : (c.Action == MirageUnitAction.FeintDash ? 0.52f : 0.16f));
            EffectDrawing.DrawMinaAmuletAndEyes(spriteBatch, eyeL, eyeR, amulet, amuletPow, time, alpha, resonance);
        }
    }

    private static Vector2 GetMirageCloneAnchorWorld(in Phase3MirageClone c, Vector2 normalizedInFrame, Rectangle frameRect, float scale)
    {
        Vector2 local = new(
            (normalizedInFrame.X - 0.5f) * frameRect.Width * scale,
            (normalizedInFrame.Y - 0.5f) * frameRect.Height * scale
        );
        if (c.SpriteDir == 1)
            local.X = -local.X;
        return c.Center + local.RotatedBy(c.Rotation);
    }
}
