#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using helluvia01.Content.Graphics;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

public sealed partial class MinaTheWitchBoss
{
    // === КОНСТАНТЫ DESPERATE — ЭТАП 1 (АКТ 1: ОХОТА НА МИНУ НА 80% БЕЛОЙ АРЕНЕ!) ===
    private const float Phase3DesperateAct1Zoom = 0.80f;      // Отдаление экрана ровно на 80% для простора рывков и уворотов!
    private const int DesperateGodsIntroTotalTicks = 112;     // ~1.87 с: глухой белый Over-HUD + "THE GODS ARE WATCHING"
    private const int DesperateGodsIntroHoldTicks = 78;       // ~1.30 с полный белый экран поверх всего HUD
    private const int DesperateAct1HitsTarget = 5;            // 5 попаданий игрока по Мине -> переход в Акт 2!
    private const int DesperatePlayerDashTicks = 6;           // 6 тиков: молниеносный 1-в-1 рывок Мины от лица игрока!
    private const int DesperatePlayerSlideTicks = 4;          // 4 тика: инерционный проскок после рывка
    private const int DesperatePlayerDashCooldownTicks = 11;  // ~0.18 с КД — можно спамить сериями рывков как сама Мина!
    private const float DesperatePlayerDashDistancePx = 680f; // Длинный размашистый рывок через 80%-экран!
    private const float DesperateMinaMinPlayerDistPx = 150f;  // Насколько максимально близко к игроку может приземлиться рывок Мины (~150 px)
    private const float DesperateMinaDashMinScreenFrac = 0.22f; // Минимальная длина рывка: 22% ширины экрана (не топчется на месте!)
    private const float DesperateMinaDashMaxScreenFrac = 0.40f; // Максимальная длина рывка: ровно 40% ширины экрана!
    private const int DesperateMinaHoverMinTicks = 22;        // +6 тиков реже (было 16..30 -> 22..36)
    private const int DesperateMinaHoverMaxTicks = 36;
    private const int DesperatePierceImpactCharge = 8;        // 1-в-1 8 тиков компрессии PalmHit перед взрывом из спины!
    private const int DesperatePierceMaxLife = 52;            // 8 + 44 = 52 тика (полная длительность ThroughPierceEruption!)
    private const int DesperateAct1ClimaxHoldTicks = 56;      // Даём 5-му ThroughPierce-взрыву отгреметь целиком перед Актом 2!
    // === КОНСТАНТЫ ЭТАПА 2 (АКТ 2: ГЛАЗА -> КОСМОС ГАРГАНТЮА -> БЕЛЫЙ ГЛИТЧ-ПОРТАЛ -> 3D-ЧЕРВОТОЧИНА) ===
    private const int DesperateAct2EyeFlashesTicks = 68;      // ~1.13 с: 3 резкие вспышки множества чёрных глаз на белом фоне!
    private const int DesperateAct2CosmicChaseTicks = 228;    // 3.80 с: погоня красной и синей звёзд к Гаргантюа по Z!
    private const int DesperateAct2MinaVanishTicks = 32;      // ~0.53 с: алая вспышка исчезновения Мины!
    private const int DesperateAct2WhitePortalTicks = 156;    // 2.60 с: белый глитч-прямоугольник (лёгкое управление -> сильный магнит!)
    private const int DesperateAct3WormholeTicks = 180;       // Ровно 3.00 с (180 тиков): 3D-труба (червоточина) из чёрных глаз!
    private const int DesperateAct3BlackPortalTicks = 96;     // 1.60 с: приближение чёрного глитч-прямоугольника в бездну 3-й фазы!
    private const int DesperateStarTrailCapacity = 26;
    private const int MaxDesperatePlayerSlashes = 8;
    private const int MaxDesperateLaunchPortals = 8;
    private const int MaxDesperatePierceEruptions = 4;

    private enum Phase3DesperateStage : byte
    {
        None = 0,
        Act1_GodsIntro = 1,
        Act1_HuntMina = 2,
        Act1_CompleteClimax = 3,
        Act2_EyeFlashes = 4,
        Act2_CosmicChase = 5,
        Act2_MinaVanish = 6,
        Act2_WhiteGlitchPortal = 7,
        Act3_EyesWormhole = 8,
        Act3_BlackGlitchPortal = 9
    }

    private enum DesperateMinaEvasionState : byte
    {
        Hover = 0,
        EvasiveDash = 1,
        HitRecoil = 2
    }

    private struct DesperatePlayerSlash
    {
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public Vector2 ImpactWorld;
        public bool ConnectedHit;
        public int Age;
        public int MaxAge;
    }

    private struct DesperateLaunchPortal
    {
        public Vector2 OriginWorld;
        public float DashAngle;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private struct DesperatePierceEruption
    {
        public Vector2 ExitWorldPos;
        public Vector2 DashHitOriginWorld;
        public float ExitAngle;
        public int Age;
        public int MaxAge;
        public float Seed;
    }

    private bool _despInitialized;
    private Vector2 _despArenaCenter;
    private Phase3DesperateStage _despStage;
    private int _despStageTick;

    // Over-HUD оверлей (переиспользуется для "THE GODS ARE WATCHING", "GET READY" и финальной белой заливки!)
    private float _despOverHudWhiteAlpha;
    private float _despOverHudTextAlpha;
    private string _despOverHudText = string.Empty;

    // Акт 1: прогресс 5 попаданий + проявляющиеся лазурные глифы
    private int _despAct1Hits;
    private float _despHitPop01;
    private float _despGlyphRevealRatio;
    private float _despGlyphRevealTarget;
    private int _despGlyphCharOffset;
    private float _despAzureGlyphFlash;

    // Диагональный WASD грейс (4 тика) + защита от дублей ввода
    private int _despLastDiagSector = -1;
    private int _despLastDiagAge = 99;
    private ulong _despDashHandledUpdate;

    // Активный рывок САМОГО ИГРОКА (повторяет рывок Мины 1-в-1 и при попадании, и при промахе!)
    private bool _despPlayerDashing;
    private int _despPlayerDashTick;
    private int _despPlayerSlideTick;
    private int _despPlayerDashCooldown;
    private bool _despPlayerCurrentDashHit;
    private Vector2 _despPlayerDashStart;
    private Vector2 _despPlayerDashEnd;
    private Vector2 _despPlayerDashDir;
    private float _despPlayerDashAngle;

    // Хаотичные увороты Мины (пытается увернуться от игрока по всему 80%-экрану!)
    private DesperateMinaEvasionState _despMinaState;
    private int _despMinaStateTick;
    private int _despMinaStateDuration;
    private int _despMinaHitInvulnTicks;
    private int _despMinaReflexCooldown;
    private Vector2 _despMinaDashStart;
    private Vector2 _despMinaDashEnd;
    private float _despMinaDashAngle;
    private Vector2 _despMinaLastDashDir;
    private bool _despMinaDoubleFeintUsed;

    // VFX-буферы игрока (порталы запуска, росчерки, полные PalmHit ThroughPierce-взрывы!)
    private readonly DesperatePlayerSlash[] _despPlayerSlashes = new DesperatePlayerSlash[MaxDesperatePlayerSlashes];
    private int _despPlayerSlashCount;
    private readonly EffectDrawing.DesperatePlayerSlashSnapshot[] _despSlashSnapBuf = new EffectDrawing.DesperatePlayerSlashSnapshot[MaxDesperatePlayerSlashes];

    private readonly DesperateLaunchPortal[] _despLaunchPortals = new DesperateLaunchPortal[MaxDesperateLaunchPortals];
    private int _despLaunchPortalCount;
    private readonly EffectDrawing.DesperateLaunchPortalSnapshot[] _despPortalSnapBuf = new EffectDrawing.DesperateLaunchPortalSnapshot[MaxDesperateLaunchPortals];

    private readonly DesperatePierceEruption[] _despPierceEruptions = new DesperatePierceEruption[MaxDesperatePierceEruptions];
    private int _despPierceEruptionCount;
    private readonly EffectDrawing.DesperatePierceEruptionSnapshot[] _despPierceSnapBuf = new EffectDrawing.DesperatePierceEruptionSnapshot[MaxDesperatePierceEruptions];

    // Этап 2: состояние звёздного полёта, глаз, порталов и 3D-червоточины!
    private float _despFlightTime;
    private float _despEyeFlashAlpha;
    private int _despEyeFlashSeed;
    private Vector2 _despPlayerStarNorm;
    private Vector2 _despPlayerStarVel;
    private float _despPlayerStarZ;
    private Vector2 _despMinaStarNorm;
    private float _despMinaStarZ;
    private float _despMinaVanishFlash01;
    private float _despGargantuaApproach01;
    private float _despPortalProgress01;

    private readonly EffectDrawing.DesperateStarTrailPoint[] _despPlayerTrail = new EffectDrawing.DesperateStarTrailPoint[DesperateStarTrailCapacity];
    private int _despPlayerTrailCount;
    private readonly EffectDrawing.DesperateStarTrailPoint[] _despMinaTrail = new EffectDrawing.DesperateStarTrailPoint[DesperateStarTrailCapacity];
    private int _despMinaTrailCount;

    // === СВОЙСТВА СОСТОЯНИЯ DESPERATE ===
    internal bool IsPhase3DesperateActive => _state == BossPhaseState.Phase3Desperate_FinalAxiom;
    internal bool IsPhase3DesperateReady => IsPhase3DesperateActive && _despInitialized && _despArenaCenter != Vector2.Zero;
    internal bool IsPhase3DesperateLockingPlayer => IsPhase3DesperateReady;
    // Спрайты Мины и игрока скрываются, когда они превращаются в алую и синюю звёзды (Акт 2 и Червоточина Акта 3)!
    internal bool IsPhase3DesperateStarFlightActive => IsPhase3DesperateReady && _despStage >= Phase3DesperateStage.Act2_CosmicChase;
    internal bool IsPhase3DesperateAnchorStrict => IsPhase3DesperateReady && (_despStage == Phase3DesperateStage.Act1_GodsIntro || IsPhase3DesperateStarFlightActive);
    internal bool IsPhase3DesperatePlayerDashingNow => IsPhase3DesperateReady && (_despPlayerDashing || _despPlayerSlideTick > 0);
    internal Vector2 Phase3DesperateArenaCenter => _despArenaCenter;

    private void ResetPhase3DesperateState()
    {
        _despInitialized = false;
        _despArenaCenter = Vector2.Zero;
        _despStage = Phase3DesperateStage.None;
        _despStageTick = 0;

        _despOverHudWhiteAlpha = 0f;
        _despOverHudTextAlpha = 0f;
        _despOverHudText = string.Empty;

        _despAct1Hits = 0;
        _despHitPop01 = 0f;
        _despGlyphRevealRatio = 0f;
        _despGlyphRevealTarget = 0f;
        _despGlyphCharOffset = 0;
        _despAzureGlyphFlash = 0f;

        _despLastDiagSector = -1;
        _despLastDiagAge = 99;
        _despDashHandledUpdate = 0;

        _despPlayerDashing = false;
        _despPlayerDashTick = 0;
        _despPlayerSlideTick = 0;
        _despPlayerDashCooldown = 0;
        _despPlayerCurrentDashHit = false;

        _despMinaState = DesperateMinaEvasionState.Hover;
        _despMinaStateTick = 0;
        _despMinaStateDuration = 20;
        _despMinaHitInvulnTicks = 0;
        _despMinaReflexCooldown = 0;
        _despMinaLastDashDir = Vector2.Zero;
        _despMinaDoubleFeintUsed = false;

        _despPlayerSlashCount = 0;
        _despLaunchPortalCount = 0;
        _despPierceEruptionCount = 0;

        _despFlightTime = 0f;
        _despEyeFlashAlpha = 0f;
        _despEyeFlashSeed = 0;
        _despPlayerStarNorm = Vector2.Zero;
        _despPlayerStarVel = Vector2.Zero;
        _despPlayerStarZ = 0.85f;
        _despMinaStarNorm = Vector2.Zero;
        _despMinaStarZ = 1.65f;
        _despMinaVanishFlash01 = 0f;
        _despGargantuaApproach01 = 0f;
        _despPortalProgress01 = 0f;
        _despPlayerTrailCount = 0;
        _despMinaTrailCount = 0;
    }

    private void WritePhase3DesperateSync(BinaryWriter writer)
    {
        writer.Write(_despInitialized);
        writer.WriteVector2(_despArenaCenter);
        writer.Write((byte)_despStage);
        writer.Write(_despStageTick);
        writer.Write((byte)_despAct1Hits);
        writer.Write((byte)_despMinaState);
        writer.Write(_despGlyphCharOffset);
    }

    private void ReadPhase3DesperateSync(BinaryReader reader)
    {
        _despInitialized = reader.ReadBoolean();
        _despArenaCenter = reader.ReadVector2();
        _despStage = (Phase3DesperateStage)reader.ReadByte();
        _despStageTick = reader.ReadInt32();
        _despAct1Hits = reader.ReadByte();
        _despMinaState = (DesperateMinaEvasionState)reader.ReadByte();
        int netOffset = reader.ReadInt32();
        if (netOffset != _despGlyphCharOffset)
        {
            _despGlyphCharOffset = netOffset;
            _despAzureGlyphFlash = 1.0f;
        }
        _despGlyphRevealTarget = Math.Clamp(_despAct1Hits / (float)DesperateAct1HitsTarget, 0f, 1f);
    }

    // =========================================================================
    // ТОЧНЫЕ ГРАНИЦЫ 80%-ЭКРАНА DESPERATE (Matrix.Invert)
    // =========================================================================
    internal void GetDesperateScreenWorldBounds(
        float screenMarginX,
        float screenMarginY,
        out float minX,
        out float maxX,
        out float minY,
        out float maxY)
    {
        if (!Main.dedServ && Main.screenWidth > 64 && Main.screenHeight > 64)
        {
            Matrix view = Main.GameViewMatrix.TransformationMatrix;
            if (MathF.Abs(view.Determinant()) > 0.0001f)
            {
                Matrix invView = Matrix.Invert(view);
                float sx0 = Math.Clamp(screenMarginX, 0f, Main.screenWidth * 0.42f);
                float sx1 = Main.screenWidth - sx0;
                float sy0 = Math.Clamp(screenMarginY, 0f, Main.screenHeight * 0.42f);
                float sy1 = Main.screenHeight - sy0;

                Vector2 wTL = Vector2.Transform(new Vector2(sx0, sy0), invView) + Main.screenPosition;
                Vector2 wBR = Vector2.Transform(new Vector2(sx1, sy1), invView) + Main.screenPosition;

                minX = Math.Min(wTL.X, wBR.X);
                maxX = Math.Max(wTL.X, wBR.X);
                minY = Math.Min(wTL.Y, wBR.Y);
                maxY = Math.Max(wTL.Y, wBR.Y);
                return;
            }
        }

        const float srvHalfW = 1140f;
        const float srvHalfH = 640f;
        minX = _despArenaCenter.X - srvHalfW;
        maxX = _despArenaCenter.X + srvHalfW;
        minY = _despArenaCenter.Y - srvHalfH;
        maxY = _despArenaCenter.Y + srvHalfH;
    }

    internal void GetDesperateScreenHalfExtents(out float halfW, out float halfH)
    {
        GetDesperateScreenWorldBounds(0f, 0f, out float minX, out float maxX, out float minY, out float maxY);
        halfW = Math.Max(180f, (maxX - minX) * 0.5f);
        halfH = Math.Max(120f, (maxY - minY) * 0.5f);
    }

    private Vector2 ClampPointToDesperateScreen(Vector2 pos, float marginX = 56f, float marginY = 64f)
    {
        GetDesperateScreenWorldBounds(marginX, marginY, out float minX, out float maxX, out float minY, out float maxY);
        return new Vector2(Math.Clamp(pos.X, minX, maxX), Math.Clamp(pos.Y, minY, maxY));
    }

    private Vector2 ClipRayToDesperateScreen(Vector2 start, Vector2 dir, float maxDist, float marginX = 48f, float marginY = 54f)
    {
        GetDesperateScreenWorldBounds(marginX, marginY, out float minX, out float maxX, out float minY, out float maxY);
        Vector2 origin = new(Math.Clamp(start.X, minX, maxX), Math.Clamp(start.Y, minY, maxY));
        Vector2 d = dir.SafeNormalize(Vector2.UnitX);
        float tMax = Math.Max(1f, maxDist);

        if (d.X > 0.0001f) tMax = Math.Min(tMax, (maxX - origin.X) / d.X);
        else if (d.X < -0.0001f) tMax = Math.Min(tMax, (minX - origin.X) / d.X);

        if (d.Y > 0.0001f) tMax = Math.Min(tMax, (maxY - origin.Y) / d.Y);
        else if (d.Y < -0.0001f) tMax = Math.Min(tMax, (minY - origin.Y) / d.Y);

        tMax = Math.Max(0f, tMax);
        return new Vector2(
            Math.Clamp(origin.X + d.X * tMax, minX, maxX),
            Math.Clamp(origin.Y + d.Y * tMax, minY, maxY)
        );
    }

    // =========================================================================
    // ВХОД В DESPERATE (АКТ 1: "THE GODS ARE WATCHING" ПОВЕРХ HUD -> 80% БЕЛАЯ АРЕНА)
    // =========================================================================
    internal void BeginPhase3Desperate(Player target)
    {
        ResetPhase3DesperateState();
        ResetPhase3VoidState();
        ResetPhase2AbyssState(enteringPhase2: false);
        ResetPhase3TransitionState();
        ResetAttackTransientState();
        ClearTransientAttackProjectiles(includeWards: true);

        Vector2 rawCenter = (!Main.dedServ && Main.screenWidth > 64 && Main.screenHeight > 64)
            ? (Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f))
            : target.Center;

        float safeWorldPadX = (!Main.dedServ ? Main.screenWidth * 0.62f : 1140f) + 700f;
        float safeWorldPadY = (!Main.dedServ ? Main.screenHeight * 0.62f : 640f) + 700f;
        if (Main.rightWorld - Main.leftWorld > safeWorldPadX * 2f)
            rawCenter.X = Math.Clamp(rawCenter.X, Main.leftWorld + safeWorldPadX, Main.rightWorld - safeWorldPadX);
        if (Main.bottomWorld - Main.topWorld > safeWorldPadY * 2f)
            rawCenter.Y = Math.Clamp(rawCenter.Y, Main.topWorld + safeWorldPadY, Main.bottomWorld - safeWorldPadY);

        _despArenaCenter = rawCenter;
        _despInitialized = true;
        _despStage = Phase3DesperateStage.Act1_GodsIntro;
        _despStageTick = 0;

        _despOverHudWhiteAlpha = 1.0f;
        _despOverHudTextAlpha = 0f;
        _despOverHudText = "THE GODS ARE WATCHING";

        NPC.life = 1;
        NPC.hide = false;
        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        NPC.rotation = 0f;
        NPC.velocity = Vector2.Zero;

        if (target.active && !target.dead)
        {
            target.Center = _despArenaCenter;
            target.oldPosition = target.position;
            target.velocity = Vector2.Zero;
            if (target.dashDelay > 0) target.dashDelay = 0;
            target.GetModPlayer<MinaAntiCheesePlayer>().SyncRelocatedPosition(_despArenaCenter);
        }

        int startSec = Main.rand.Next(8);
        NPC.Center = _despArenaCenter + SectorUnitVector(startSec) * 340f;
        NPC.oldPosition = NPC.position;
        NPC.spriteDirection = _despArenaCenter.X >= NPC.Center.X ? 1 : -1;
        SetAnimState(MinaAnimState.Hover, forceRestart: true);

        _despMinaState = DesperateMinaEvasionState.Hover;
        _despMinaStateTick = 0;
        _despMinaStateDuration = 28;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.15f, Pitch = -0.58f }, _despArenaCenter);
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.85f, Pitch = -0.32f }, _despArenaCenter);
        }

        NPC.netUpdate = true;
    }

    internal void BeginPhase3DesperateAtStage2(Player target, bool startAtWormhole = false)
    {
        BeginPhase3Desperate(target);
        _despOverHudWhiteAlpha = 0f;
        _despOverHudTextAlpha = 0f;
        _despOverHudText = string.Empty;
        _despAct1Hits = DesperateAct1HitsTarget;
        _despGlyphRevealRatio = 1f;
        _despGlyphRevealTarget = 1f;

        if (startAtWormhole)
            EnterDesperateAct3EyesWormhole(target);
        else
            EnterDesperateAct2EyeFlashes(target);
    }

    // =========================================================================
    // ГЛАВНЫЙ ЦИКЛ DESPERATE (АКТ 1: ОХОТА НА УВОРАЧИВАЮЩУЮСЯ МИНУ)
    // =========================================================================
    private void RunPhase3Desperate(Player target)
    {
        if (!_despInitialized || _despArenaCenter == Vector2.Zero)
            BeginPhase3Desperate(target);

        NPC.life = 1;
        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        _despStageTick++;

        if (_despHitPop01 > 0f) _despHitPop01 = Math.Max(0f, _despHitPop01 - 0.08f);
        if (_despAzureGlyphFlash > 0f) _despAzureGlyphFlash = Math.Max(0f, _despAzureGlyphFlash - 0.042f);
        if (_despPlayerDashCooldown > 0) _despPlayerDashCooldown--;
        if (_despMinaHitInvulnTicks > 0) _despMinaHitInvulnTicks--;
        if (_despMinaReflexCooldown > 0) _despMinaReflexCooldown--;
        _despGlyphRevealRatio = MathHelper.Lerp(_despGlyphRevealRatio, _despGlyphRevealTarget, 0.14f);

        // Обновляем 4-тиковый буфер диагонального WASD
        if (!Main.dedServ && Main.LocalPlayer is { active: true, dead: false } lp)
        {
            int curHeld = GetSectorFromHeldWASD(lp);
            if (curHeld >= 0 && (curHeld & 1) == 1)
            {
                _despLastDiagSector = curHeld;
                _despLastDiagAge = 0;
            }
            else if (_despLastDiagAge < 60)
            {
                _despLastDiagAge++;
            }
        }

        // Тикаем все 3 буфера VFX игрока (росчерки, порталы запуска, полные ThroughPierce-взрывы!)
        TickDesperateVfxBuffers();

        switch (_despStage)
        {
            case Phase3DesperateStage.Act1_GodsIntro:
                TickDesperateAct1GodsIntro(target);
                break;

            case Phase3DesperateStage.Act1_HuntMina:
                TickDesperateAct1HuntMina(target);
                break;

            case Phase3DesperateStage.Act1_CompleteClimax:
                TickDesperateAct1CompleteClimax(target);
                break;

            case Phase3DesperateStage.Act2_EyeFlashes:
                TickDesperateAct2EyeFlashes(target);
                break;

            case Phase3DesperateStage.Act2_CosmicChase:
                TickDesperateAct2CosmicChase(target);
                break;

            case Phase3DesperateStage.Act2_MinaVanish:
                TickDesperateAct2MinaVanish(target);
                break;

            case Phase3DesperateStage.Act2_WhiteGlitchPortal:
                TickDesperateAct2WhiteGlitchPortal(target);
                break;

            case Phase3DesperateStage.Act3_EyesWormhole:
                TickDesperateAct3EyesWormhole(target);
                break;

            case Phase3DesperateStage.Act3_BlackGlitchPortal:
                TickDesperateAct3BlackGlitchPortal(target);
                break;
        }
    }

    private void TickDesperateVfxBuffers()
    {
        // 1. Росчерки рывков
        for (int i = _despPlayerSlashCount - 1; i >= 0; i--)
        {
            _despPlayerSlashes[i].Age++;
            if (_despPlayerSlashes[i].Age >= _despPlayerSlashes[i].MaxAge)
                _despPlayerSlashes[i] = _despPlayerSlashes[--_despPlayerSlashCount];
        }

        // 2. Порталы запуска рывка (1-в-1 `MinaTransientVfxProjectile` Mode 0: в первые 6 тиков бьют сапфировые иглы и пыль назад!)
        for (int i = _despLaunchPortalCount - 1; i >= 0; i--)
        {
            ref DesperateLaunchPortal p = ref _despLaunchPortals[i];
            if (!Main.dedServ && p.Age <= 6)
            {
                float backAngle = p.DashAngle + MathHelper.Pi;
                Vector2 backDir = backAngle.ToRotationVector2();
                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: p.OriginWorld + backDir * (p.Age * 6f),
                    count: 7,
                    minSpeed: 10f,
                    maxSpeed: 32f,
                    glowColor: new Color(20, 148, 255),
                    coreColor: Color.White,
                    drag: 0.88f,
                    minLife: 12,
                    maxLife: 24,
                    lengthScale: 1.25f,
                    coneAngle: backAngle,
                    coneSpread: 0.90f
                );

                for (int d = 0; d < 5; d++)
                {
                    Vector2 vel = backDir.RotatedByRandom(0.55f) * Main.rand.NextFloat(8f, 22f);
                    Dust dust = Dust.NewDustPerfect(
                        p.OriginWorld + Main.rand.NextVector2Circular(22f, 22f),
                        DustID.UltraBrightTorch, vel, 25,
                        d % 2 == 0 ? new Color(18, 128, 255) : new Color(128, 236, 255),
                        Main.rand.NextFloat(1.3f, 2.2f)
                    );
                    dust.noGravity = true;
                }
            }

            p.Age++;
            if (p.Age >= p.MaxAge)
                _despLaunchPortals[i] = _despLaunchPortals[--_despLaunchPortalCount];
        }

        // 3. Полный 1-в-1 `TickPierce` для каждого `palmHit` по Мине (8 тиков компрессии -> взрыв лазеров и молний из спины Мины!)
        for (int i = _despPierceEruptionCount - 1; i >= 0; i--)
        {
            ref DesperatePierceEruption e = ref _despPierceEruptions[i];
            Vector2 axis = e.ExitAngle.ToRotationVector2();

            // Во время 8 тиков компрессии точка пробития следует ровно за спиной Мины!
            if (e.Age <= DesperatePierceImpactCharge && NPC.active)
                e.ExitWorldPos = NPC.Center + axis * 32f;

            if (!Main.dedServ)
            {
                Vector2 at = e.ExitWorldPos;
                int tick = e.Age - DesperatePierceImpactCharge;
                Color azure = new(20, 148, 255);
                Color cyan = new(96, 232, 255);

                if (e.Age == 0)
                {
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.34f }, at);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(at, axis, 11f, 22f, 7, 2200f, "DespPlayerPrimer"));
                    EffectDrawing.SpawnParallaxNeedleWave(at, 19, 5f, 16f, azure, Color.White,
                        drag: 0.76f, minLife: 6, maxLife: 10, coneAngle: e.ExitAngle, coneSpread: 1.45f);
                }

                if (tick < 0)
                {
                    ScreenPostProcessSystem.RequestFocusWarp(at, 0.9f, powerScale: 0.17f, maxRadius: 0.13f);
                }
                else
                {
                    if (tick == 0)
                    {
                        MinaAudio.PlayOneShot(MinaCue.ThroughPierceHit, at);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(at, axis, 39f, 17f, 28, 2600f, "DespPlayerDischarge"));
                        ScreenPostProcessSystem.TriggerFisheye(at, -0.57f, 1.18f, 0.15f);
                        ScreenPostProcessSystem.RequestSoftScreenFlash(azure, 0.30f, 1, 12, at);
                        ScreenPostProcessSystem.TriggerImpactFrame(at, ticks: _despAct1Hits >= DesperateAct1HitsTarget ? 4 : 2, withDesaturate: false);
                        ScreenPostProcessSystem.TriggerBlackFlash(at, angle: e.ExitAngle, intensity: _despAct1Hits >= DesperateAct1HitsTarget ? 1.0f : 0.82f, durationTicks: _despAct1Hits >= DesperateAct1HitsTarget ? 16 : 10);

                        EffectDrawing.SpawnParallaxNeedleWave(at, 74, 25f, 78f, azure, cyan,
                            drag: 0.94f, minLife: 16, maxLife: 34, lengthScale: 2.1f, coneAngle: e.ExitAngle, coneSpread: 1.28f);
                        EffectDrawing.SpawnParallaxNeedleWave(at, 38, 45f, 106f, cyan, Color.White,
                            drag: 0.95f, minLife: 12, maxLife: 24, lengthScale: 2.7f, coneAngle: e.ExitAngle, coneSpread: 0.39f);
                    }

                    if (tick is 0 or 5 or 11)
                    {
                        Vector2 focus = at + axis * (24f + tick * 28f);
                        ScreenPostProcessSystem.TriggerPixelSort(focus, tick == 0 ? 1.0f : 0.76f, e.ExitAngle,
                            threshold: 0.065f, streakLength: tick == 0 ? 0.39f : 0.28f, decay: 0.16f);
                        if (tick > 0)
                        {
                            EffectDrawing.SpawnParallaxNeedleWave(focus, 20, 18f, 64f, azure, Color.White,
                                minLife: 10, maxLife: 21, lengthScale: 1.9f, coneAngle: e.ExitAngle, coneSpread: 0.91f);
                        }
                    }

                    if (tick < 14)
                    {
                        for (int d = 0; d < 5; d++)
                        {
                            Vector2 dir = axis.RotatedByRandom(0.58f);
                            Dust dust = Dust.NewDustPerfect(at + dir * (tick * 29f + 5f),
                                DustID.UltraBrightTorch,
                                dir * Main.rand.NextFloat(15f, 50f), 12,
                                d % 3 == 0 ? Color.White : (d % 2 == 0 ? cyan : azure),
                                Main.rand.NextFloat(1.4f, 3.0f));
                            dust.noGravity = true;
                        }
                    }
                }
            }

            e.Age++;
            if (e.Age >= e.MaxAge)
                _despPierceEruptions[i] = _despPierceEruptions[--_despPierceEruptionCount];
        }
    }

    private void TickDesperateAct1GodsIntro(Player target)
    {
        float bob = MathF.Sin(Main.GlobalTimeWrappedHourly * 3.4f) * 6f;
        NPC.Center = ClampPointToDesperateScreen(NPC.Center + new Vector2(0f, bob * 0.08f));
        NPC.velocity = Vector2.Zero;
        NPC.spriteDirection = _despArenaCenter.X >= NPC.Center.X ? 1 : -1;
        SetAnimState(MinaAnimState.Hover);

        if (_despStageTick <= DesperateGodsIntroHoldTicks)
        {
            _despOverHudWhiteAlpha = 1.0f;
            float textIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp((_despStageTick - 6) / 14f, 0f, 1f));
            float textOut = MathHelper.SmoothStep(1f, 0f, Math.Clamp((_despStageTick - (DesperateGodsIntroHoldTicks - 14)) / 14f, 0f, 1f));
            _despOverHudTextAlpha = textIn * textOut;
        }
        else
        {
            float fadeU = Math.Clamp((_despStageTick - DesperateGodsIntroHoldTicks) / (float)(DesperateGodsIntroTotalTicks - DesperateGodsIntroHoldTicks), 0f, 1f);
            _despOverHudWhiteAlpha = MathF.Pow(1f - fadeU, 1.5f);
            _despOverHudTextAlpha = 0f;
        }

        if (_despStageTick >= DesperateGodsIntroTotalTicks)
        {
            _despOverHudWhiteAlpha = 0f;
            _despOverHudTextAlpha = 0f;
            _despOverHudText = string.Empty;
            _despStage = Phase3DesperateStage.Act1_HuntMina;
            _despStageTick = 0;
            _despMinaState = DesperateMinaEvasionState.Hover;
            _despMinaStateTick = 0;
            _despMinaStateDuration = 28;
            NPC.netUpdate = true;
        }
    }

    // =========================================================================
    // АКТ 1: СВОБОДНАЯ ОХОТА НА МИНУ (ИГРОК ДЕЛАЕТ 1-В-1 РЫВКИ МИНЫ, МИНА ХАОТИЧНО УВОРАЧИВАЕТСЯ!)
    // =========================================================================
    private void TickDesperateAct1HuntMina(Player target)
    {
        // 1. Обновляем активный 1-в-1 рывок самого игрока (и проверяем пробитие Мины!)
        TickDesperateAct1PlayerDash(target);

        // 2. Обновляем хаотичные увороты Мины по всему 80%-экрану!
        TickDesperateAct1MinaEvasion(target);
    }

    internal void OnPhase3DesperateDashInput(Player player)
    {
        if (!IsPhase3DesperateReady || player.dead)
            return;

        if (_despDashHandledUpdate == Main.GameUpdateCount)
            return;
        _despDashHandledUpdate = Main.GameUpdateCount;

        if (_despStage != Phase3DesperateStage.Act1_HuntMina)
            return;

        if (_despPlayerDashing || _despPlayerDashCooldown > 0)
            return;

        // Определяем выбранное игроком направление (W/A/S/D/WA/WD/SA/SD с 4-тиковым диагональным грейсом!)
        int heldSector = GetSectorFromHeldWASD(player);
        int chosenSector;
        if (heldSector >= 0)
        {
            // Если игрок только что отпустил одну из 2 диагональных клавиш в пределах 4 тиков, сохраняем диагональ!
            if ((heldSector & 1) == 0 && _despLastDiagSector >= 0 && _despLastDiagAge <= 4)
            {
                int diff = Math.Abs(heldSector - _despLastDiagSector);
                if (diff == 1 || diff == 7)
                    chosenSector = _despLastDiagSector;
                else
                    chosenSector = heldSector;
            }
            else
            {
                chosenSector = heldSector;
            }
        }
        else if (!Main.dedServ)
        {
            Vector2 toMouse = Main.MouseWorld - player.Center;
            chosenSector = toMouse.LengthSquared() > 16f
                ? GetSectorFromVector(toMouse)
                : (player.direction >= 0 ? 2 : 6);
        }
        else
        {
            chosenSector = player.direction >= 0 ? 2 : 6;
        }

        LaunchDesperatePlayerMinaDash(player, chosenSector);
    }

    /// <summary>
    /// Запускает 1-в-1 рывок Мины ОТ ЛИЦА ИГРОКА (в сапфирово-лазурно-белой палитре):
    /// одинаково мощный и при попадании, и при промахе — с порталом запуска, молниями из спины,
    /// разрывом пространства MinaRupture, иглами, PixelSort и Fisheye!
    /// </summary>
    private void LaunchDesperatePlayerMinaDash(Player player, int sector)
    {
        Vector2 start = ClampPointToDesperateScreen(player.Center, marginX: 38f, marginY: 46f);
        Vector2 dir = SectorUnitVector(sector);
        Vector2 end = ClipRayToDesperateScreen(start, dir, DesperatePlayerDashDistancePx, marginX: 38f, marginY: 46f);
        float dashAngle = dir.ToRotation();

        _despPlayerDashing = true;
        _despPlayerDashTick = 0;
        _despPlayerSlideTick = 0;
        _despPlayerDashCooldown = DesperatePlayerDashCooldownTicks;
        _despPlayerCurrentDashHit = false;
        _despPlayerDashStart = start;
        _despPlayerDashEnd = end;
        _despPlayerDashDir = dir;
        _despPlayerDashAngle = dashAngle;

        player.direction = dir.X >= 0f ? 1 : -1;
        player.GetModPlayer<MinaPhase3ScreenLockPlayer>().GrantVirtualDashParryProtection(18);

        // 1-в-1 ПОРТАЛ ЗАПУСКА МИНЫ (2.5D пентаграмма, 3D гироскоп, AbyssWindow, 16 лучей отдачи,
        // 4 каскадных 2.5D shockwave назад, CrimsonLightning + 3 UltraHDLightning ИЗ СПИНЫ ИГРОКА!)
        AddDesperateLaunchPortal(start, dashAngle, maxAge: 32);
        AddDesperatePlayerSlash(start, end, Vector2.Lerp(start, end, 0.5f), connectedHit: false, maxAge: 22);

        // 1-в-1 `EmitSignatureDashLaunchVfx` в сапфирово-лазурно-белой палитре!
        if (!Main.dedServ)
        {
            Vector2 backward = -dir;
            float backAngle = dashAngle + MathHelper.Pi;

            MinaAudio.PlayOneShot(MinaCue.SuddenStrikeLaunch, start);
            SoundEngine.PlaySound(SoundID.Item71 with { Volume = 0.96f, Pitch = 0.34f }, start);
            PulseCamera(start, backward, strength: 15.5f, vibrationCps: 18f, frames: 13);

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: start,
                count: 48,
                minSpeed: 14f,
                maxSpeed: 42f,
                glowColor: new Color(18, 128, 255),
                coreColor: Color.White,
                drag: 0.89f,
                minLife: 18,
                maxLife: 34,
                lengthScale: 1.48f,
                coneAngle: backAngle,
                coneSpread: 1.15f
            );
            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: start,
                count: 26,
                minSpeed: 8f,
                maxSpeed: 28f,
                glowColor: new Color(92, 228, 255),
                coreColor: Color.White,
                drag: 0.86f,
                minLife: 14,
                maxLife: 24,
                lengthScale: 1.05f,
                coneAngle: backAngle,
                coneSpread: 1.55f
            );

            ScreenPostProcessSystem.TriggerPixelSort(
                worldCenter: start,
                strength: 0.82f,
                angle: backAngle,
                threshold: 0.12f,
                streakLength: 0.25f,
                decay: 0.16f
            );
            ScreenPostProcessSystem.TriggerFisheye(start, strength: -0.34f, radius: 1.05f, decay: 0.16f);
            ScreenPostProcessSystem.TriggerEdgeDepth(start, strength: 0.52f, radius: 1.22f, decay: 0.16f);

            for (int d = 0; d < 32; d++)
            {
                Vector2 sprayDir = backward.RotatedByRandom(0.72f);
                Dust dust = Dust.NewDustPerfect(
                    start + Main.rand.NextVector2Circular(18f, 18f),
                    DustID.UltraBrightTorch,
                    sprayDir * Main.rand.NextFloat(7f, 26f),
                    Alpha: 20,
                    newColor: d % 3 == 0 ? Color.White : (d % 2 == 0 ? new Color(24, 152, 255) : new Color(92, 228, 255)),
                    Scale: Main.rand.NextFloat(1.4f, 2.5f)
                );
                dust.noGravity = true;
            }
        }

        // Рефлекторный уворот Мины: если игрок бросился прямо на неё — иногда (35%) пытается выскользнуть боковым рывком (до 40% экрана)!
        if (_despMinaState == DesperateMinaEvasionState.Hover && _despMinaHitInvulnTicks <= 0 && _despMinaReflexCooldown <= 0)
        {
            Vector2 toMina = NPC.Center - start;
            float dist = toMina.Length();
            if (dist > 170f && Vector2.Dot(toMina / dist, dir) > 0.72f && Main.rand.NextFloat() < 0.35f)
            {
                _despMinaReflexCooldown = 56;
                _despMinaDoubleFeintUsed = false;
                LaunchDesperateMinaEvasiveDash(player, perpendicularDodgeDir: new Vector2(-dir.Y, dir.X) * (Main.rand.NextBool() ? 1f : -1f));
            }
        }
    }

    private void TickDesperateAct1PlayerDash(Player target)
    {
        if (_despPlayerDashing)
        {
            _despPlayerDashTick++;
            float u = Math.Clamp(_despPlayerDashTick / (float)DesperatePlayerDashTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.75f);

            Vector2 prevPos = target.Center;
            Vector2 nextPos = ClampPointToDesperateScreen(Vector2.Lerp(_despPlayerDashStart, _despPlayerDashEnd, ease), marginX: 38f, marginY: 46f);

            if (target.active && !target.dead)
            {
                target.Center = nextPos;
                target.velocity = nextPos - prevPos;
                target.fallStart = (int)(target.position.Y / 16f);
                target.GetModPlayer<MinaAntiCheesePlayer>().SyncRelocatedPosition(nextPos);
            }

            // 1-в-1 разрыв пространства `MinaRupture` + направленный MotionBlur + иглы вдоль рывка!
            if (!Main.dedServ)
            {
                MinaRupture.Trace(_despPlayerDashStart, nextPos, palm: true);
                Vector2 velUv = Vector2.Clamp(-_despPlayerDashDir * 0.016f, new Vector2(-0.022f), new Vector2(0.022f));
                ScreenPostProcessSystem.RequestNineLivesPostProcess(new NineLivesPostProcessParams
                {
                    Active = true,
                    PlayerWorldCenter = nextPos,
                    VelocityUv = velUv,
                    MotionBlurStrength = 0.22f
                });

                EffectDrawing.SpawnParallaxNeedleWave(
                    epicenterWorld: Vector2.Lerp(prevPos, nextPos, 0.5f),
                    count: 5,
                    minSpeed: 4f,
                    maxSpeed: 16f,
                    glowColor: new Color(24, 152, 255),
                    coreColor: Color.White,
                    drag: 0.85f,
                    minLife: 8,
                    maxLife: 14,
                    lengthScale: 1.15f,
                    coneAngle: _despPlayerDashAngle + MathHelper.Pi,
                    coneSpread: 0.65f
                );
            }

            // Проверяем попадание по Мине вдоль отрезка рывка игрока!
            if (!_despPlayerCurrentDashHit && _despMinaHitInvulnTicks <= 0 && NPC.active)
            {
                float cp = 0f;
                bool hit = Collision.CheckAABBvLineCollision(
                        NPC.Center - new Vector2(44f, 52f),
                        new Vector2(88f, 104f),
                        prevPos,
                        nextPos,
                        72f,
                        ref cp
                    )
                    || Vector2.DistanceSquared(nextPos, NPC.Center) <= 72f * 72f;

                if (hit)
                    TriggerDesperatePlayerPalmHitOnMina(target);
            }

            if (_despPlayerDashTick >= DesperatePlayerDashTicks)
            {
                _despPlayerDashing = false;
                _despPlayerSlideTick = DesperatePlayerSlideTicks;
                if (target.active && !target.dead)
                    target.velocity = _despPlayerDashDir * 16f;
            }
            return;
        }

        if (_despPlayerSlideTick > 0)
        {
            _despPlayerSlideTick--;
            if (target.active && !target.dead)
            {
                target.velocity *= 0.72f;
                Vector2 clamped = ClampPointToDesperateScreen(target.Center + target.velocity, marginX: 38f, marginY: 46f);
                target.Center = clamped;
                target.fallStart = (int)(target.position.Y / 16f);
                target.GetModPlayer<MinaAntiCheesePlayer>().SyncRelocatedPosition(clamped);
            }
        }
    }

    /// <summary>
    /// ПОПАДАНИЕ ИГРОКА ПО МИНЕ: запускает 1-в-1 полный набор `palmHit` / `ThroughPierceEruption`
    /// (8 тиков компрессии + вспышка + лазеры + 17 лезвий + 5 гигантских молний из спины Мины + 8 shockwave-колец),
    /// проявляет очередную волну лазурных глифов и отбрасывает Мину!
    /// </summary>
    private void TriggerDesperatePlayerPalmHitOnMina(Player player)
    {
        _despPlayerCurrentDashHit = true;
        _despMinaHitInvulnTicks = 24;

        _despAct1Hits = Math.Min(DesperateAct1HitsTarget, _despAct1Hits + 1);
        _despHitPop01 = 1.0f;

        // Проявляем следующую волну лазурных глифов + яркая вспышка всех проявленных глифов!
        _despGlyphRevealTarget = Math.Clamp(_despAct1Hits / (float)DesperateAct1HitsTarget, 0f, 1f);
        _despGlyphCharOffset++;
        _despAzureGlyphFlash = 1.0f;

        // Обновляем последний росчерк как подтверждённый хит
        if (_despPlayerSlashCount > 0)
        {
            ref DesperatePlayerSlash sl = ref _despPlayerSlashes[_despPlayerSlashCount - 1];
            sl.ConnectedHit = true;
            sl.ImpactWorld = NPC.Center;
            sl.MaxAge = 34;
        }

        // ЗАПУСКАЕМ ПОЛНЫЙ 1-В-1 `palmHit` / `ThroughPierceEruption` ИЗ СПИНЫ МИНЫ!
        Vector2 exitWorld = NPC.Center + _despPlayerDashDir * 32f;
        AddDesperatePierceEruption(exitWorld, dashHitOrigin: NPC.Center, _despPlayerDashAngle);

        // Отбрасываем Мину в hit-recoil!
        _despMinaState = DesperateMinaEvasionState.HitRecoil;
        _despMinaStateTick = 0;
        _despMinaStateDuration = 26;
        NPC.velocity = _despPlayerDashDir * 26f;
        NPC.rotation = MathHelper.Clamp(_despPlayerDashDir.X * 0.40f, -0.40f, 0.40f);
        SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item37 with { Volume = 1.12f, Pitch = 0.24f + _despAct1Hits * 0.12f }, NPC.Center);
        }

        if (_despAct1Hits >= DesperateAct1HitsTarget)
        {
            _despStage = Phase3DesperateStage.Act1_CompleteClimax;
            _despStageTick = 0;
            _despAzureGlyphFlash = 1.0f;
            BroadcastLine("You turned my own axiom against me...?!", new Color(24, 152, 255));
        }

        NPC.netUpdate = true;
    }

    // =========================================================================
    // УСИЛЕННЫЕ РЫВКИ МИНЫ (ДЛИНА ДО 40% ЭКРАНА, НЕ БЛИЖЕ ~150 PX К ИГРОКУ, БЕЗ БЕГА ПО ТРЕУГОЛЬНИКУ!)
    // =========================================================================
    private void LaunchDesperateMinaEvasiveDash(Player target, Vector2? perpendicularDodgeDir = null, bool isDoubleFeintFollowup = false)
    {
        GetDesperateScreenWorldBounds(screenMarginX: 78f, screenMarginY: 86f, out float minX, out float maxX, out float minY, out float maxY);
        Vector2 screenCenter = new((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
        float screenSpanW = Math.Max(600f, maxX - minX);
        float minDashPx = screenSpanW * DesperateMinaDashMinScreenFrac; // ~22% ширины экрана
        float maxDashPx = screenSpanW * DesperateMinaDashMaxScreenFrac; // ровно 40% ширины экрана!

        Vector2 awayFromPlayer = (NPC.Center - target.Center).SafeNormalize(Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2());
        Vector2 tangent = new(-awayFromPlayer.Y, awayFromPlayer.X);

        Vector2 bestDest = NPC.Center;
        float bestScore = float.NegativeInfinity;

        for (int attempt = 0; attempt < 12; attempt++)
        {
            Vector2 dir;
            float hopLen;

            if (attempt == 0 && perpendicularDodgeDir.HasValue)
            {
                dir = perpendicularDodgeDir.Value.SafeNormalize(tangent);
                hopLen = Main.rand.NextFloat(minDashPx * 1.15f, maxDashPx);
            }
            else if (attempt < 5)
            {
                // Фланговый обход вокруг игрока под рваным углом (как усиленные рывки 2-й фазы!)
                float side = Main.rand.NextBool() ? 1f : -1f;
                dir = (tangent * side + awayFromPlayer * Main.rand.NextFloat(-0.20f, 0.50f)).SafeNormalize(tangent);
                hopLen = Main.rand.NextFloat(minDashPx, maxDashPx);
            }
            else if (attempt < 8)
            {
                // Резкий слом траектории относительно прошлого рывка (особенно на двойном финте!)
                float baseAng = _despMinaLastDashDir.LengthSquared() > 0.01f
                    ? _despMinaLastDashDir.ToRotation()
                    : Main.rand.NextFloat(MathHelper.TwoPi);
                float turn = (Main.rand.NextBool() ? 1f : -1f) * Main.rand.NextFloat(0.95f, 2.05f);
                dir = (baseAng + turn).ToRotationVector2();
                hopLen = Main.rand.NextFloat(minDashPx, maxDashPx);
            }
            else
            {
                // Свободный случайный вектор в пределах 22%..40% экрана (мягко подтягивает от самых углов)
                Vector2 toMid = (screenCenter - NPC.Center).SafeNormalize(Vector2.UnitX);
                dir = (Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2() + toMid * 0.35f).SafeNormalize(Vector2.UnitX);
                hopLen = Main.rand.NextFloat(minDashPx, maxDashPx);
            }

            Vector2 cand = ClampPointToDesperateScreen(NPC.Center + dir * hopLen, marginX: 78f, marginY: 86f);
            Vector2 realDelta = cand - NPC.Center;
            float moveDist = realDelta.Length();
            if (moveDist < minDashPx * 0.65f)
                continue;

            // Жёсткий потолок: рывок Мины НИКОГДА не превышает 40% ширины экрана!
            if (moveDist > maxDashPx)
            {
                realDelta = Vector2.Normalize(realDelta) * maxDashPx;
                cand = NPC.Center + realDelta;
                moveDist = maxDashPx;
            }

            Vector2 moveDir = realDelta / moveDist;
            float playerDist = Vector2.Distance(cand, target.Center);

            // Максимально близко к игроку — в районе ~150 px (ближе жёстко штрафуем!),
            // держимся в сочной боевой дистанции 150..560 px от игрока!
            float score = moveDist * 0.55f;
            if (playerDist < DesperateMinaMinPlayerDistPx)
                score -= (DesperateMinaMinPlayerDistPx - playerDist) * 4.5f;
            else if (playerDist > 580f)
                score -= (playerDist - 580f) * 0.65f;
            else
                score += 110f;

            if (_despMinaLastDashDir.LengthSquared() > 0.01f)
            {
                float dot = Vector2.Dot(moveDir, _despMinaLastDashDir);
                // Штрафуем откат ровно назад (пинг-понг) и движение строго по старой линии
                if (dot < -0.72f) score -= 140f;
                else if (isDoubleFeintFollowup && MathF.Abs(dot) < 0.55f) score += 75f; // На двойном финте — резкий угол ~90°!
            }

            // Лёгкий бонус за отход от самых стенок, чтобы не застревать у границы
            float edgeClearX = Math.Min(cand.X - minX, maxX - cand.X);
            float edgeClearY = Math.Min(cand.Y - minY, maxY - cand.Y);
            if (edgeClearX < 40f || edgeClearY < 40f)
                score -= 55f;

            if (score > bestScore)
            {
                bestScore = score;
                bestDest = cand;
            }
        }

        _despMinaState = DesperateMinaEvasionState.EvasiveDash;
        _despMinaStateTick = 0;
        _despMinaStateDuration = Main.rand.Next(6, 9); // Быстрые, резкие 6–8 тиковые рывки до 40% экрана!
        _despMinaDashStart = NPC.Center;
        _despMinaDashEnd = bestDest;
        Vector2 delta = bestDest - NPC.Center;
        _despMinaLastDashDir = delta.LengthSquared() > 4f ? Vector2.Normalize(delta) : _despMinaLastDashDir;
        _despMinaDashAngle = delta.LengthSquared() > 4f ? delta.ToRotation() : (target.Center - NPC.Center).ToRotation();

        NPC.spriteDirection = delta.X >= 0f ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.SnapDash, 1);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with
            {
                Volume = 0.54f,
                Pitch = Main.rand.NextFloat(0.45f, 0.88f),
                PitchVariance = 0f,
                MaxInstances = 2,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, NPC.Center);

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: NPC.Center,
                count: 16,
                minSpeed: 8f,
                maxSpeed: 26f,
                glowColor: Visuals.Palette.AmuletRuby,
                coreColor: Visuals.Palette.ObsidianVoid,
                drag: 0.87f,
                minLife: 9,
                maxLife: 16,
                lengthScale: 1.10f,
                coneAngle: _despMinaDashAngle + MathHelper.Pi,
                coneSpread: 0.90f
            );
        }

        NPC.netUpdate = true;
    }

    private void TickDesperateAct1MinaEvasion(Player target)
    {
        _despMinaStateTick++;

        switch (_despMinaState)
        {
            case DesperateMinaEvasionState.Hover:
            {
                float t = Main.GlobalTimeWrappedHourly;
                NPC.velocity *= 0.84f;
                Vector2 bob = new(MathF.Cos(t * 3.1f) * 1.6f, MathF.Sin(t * 3.8f) * 1.6f);
                NPC.Center = ClampPointToDesperateScreen(NPC.Center + NPC.velocity + bob, marginX: 74f, marginY: 82f);
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.24f);
                NPC.spriteDirection = target.Center.X >= NPC.Center.X ? 1 : -1;
                SetAnimState(MinaAnimState.Hover);

                // На 6 тиков реже: ждём 22..36 тиков (и при близком сближении < 150 px — минимум 16 тиков!)
                bool tooClose = Vector2.DistanceSquared(NPC.Center, target.Center) < 150f * 150f && _despMinaStateTick >= 16;
                if (_despMinaStateTick >= _despMinaStateDuration || tooClose)
                {
                    _despMinaDoubleFeintUsed = false;
                    LaunchDesperateMinaEvasiveDash(target);
                }
                break;
            }

            case DesperateMinaEvasionState.EvasiveDash:
            {
                float u = Math.Clamp(_despMinaStateTick / (float)Math.Max(1, _despMinaStateDuration), 0f, 1f);
                float prevU = Math.Clamp((_despMinaStateTick - 1) / (float)Math.Max(1, _despMinaStateDuration), 0f, 1f);
                float ease = 1f - MathF.Pow(1f - u, 3.4f);
                float prevEase = 1f - MathF.Pow(1f - prevU, 3.4f);

                Vector2 prevPos = Vector2.Lerp(_despMinaDashStart, _despMinaDashEnd, prevEase);
                Vector2 nextPos = ClampPointToDesperateScreen(Vector2.Lerp(_despMinaDashStart, _despMinaDashEnd, ease), marginX: 74f, marginY: 82f);
                NPC.Center = nextPos;
                NPC.velocity = nextPos - prevPos;

                SetAnimFrameDirect(MinaAnimState.SnapDash, u < 0.35f ? 1 : (u < 0.80f ? 2 : 3));
                float tilt = NPC.spriteDirection == 1 ? _despMinaDashAngle : MathHelper.WrapAngle(_despMinaDashAngle - MathHelper.Pi);
                NPC.rotation = MathHelper.Clamp(tilt * 0.28f, -0.32f, 0.32f) * (1f - u * 0.5f);

                if (_despMinaStateTick >= _despMinaStateDuration)
                {
                    NPC.rotation = 0f;
                    // Фишка с двойным финтом (38%): резкий второй короткий рывок под углом ~90° (<= 150 px)!
                    if (!_despMinaDoubleFeintUsed && Main.rand.NextFloat() < 0.38f)
                    {
                        _despMinaDoubleFeintUsed = true;
                        LaunchDesperateMinaEvasiveDash(target, isDoubleFeintFollowup: true);
                    }
                    else
                    {
                        _despMinaDoubleFeintUsed = false;
                        _despMinaState = DesperateMinaEvasionState.Hover;
                        _despMinaStateTick = 0;
                        _despMinaStateDuration = Main.rand.Next(DesperateMinaHoverMinTicks, DesperateMinaHoverMaxTicks);
                    }
                }
                break;
            }

            case DesperateMinaEvasionState.HitRecoil:
            {
                NPC.velocity *= 0.84f;
                NPC.Center = ClampPointToDesperateScreen(NPC.Center + NPC.velocity, marginX: 74f, marginY: 82f);
                NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.14f);
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);

                if (_despMinaStateTick >= _despMinaStateDuration)
                {
                    NPC.rotation = 0f;
                    _despMinaDoubleFeintUsed = false;
                    LaunchDesperateMinaEvasiveDash(target);
                }
                break;
            }
        }
    }

    private void TickDesperateAct1CompleteClimax(Player target)
    {
        // Даём завершить текущий рывок игрока и отгреметь 5-му ThroughPierce-взрыву целиком!
        if (_despPlayerDashing || _despPlayerSlideTick > 0)
            TickDesperateAct1PlayerDash(target);

        NPC.velocity *= 0.88f;
        NPC.Center = ClampPointToDesperateScreen(NPC.Center + NPC.velocity, marginX: 74f, marginY: 82f);
        NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.18f);
        SetAnimState(MinaAnimState.Meditation);

        if (_despStageTick >= DesperateAct1ClimaxHoldTicks)
            EnterDesperateAct2EyeFlashes(target);
    }

    // =========================================================================
    // ЭТАП 2 — АКТ 2 (ВСПЫШКИ ЧЁРНЫХ ГЛАЗ -> КОСМОС ГАРГАНТЮА -> БЕЛЫЙ ГЛИТЧ-ПОРТАЛ)
    //           + АКТ 3 ЧАСТЬ 1 (3D-ЧЕРВОТОЧИНА ИЗ ЧЁРНЫХ ГЛАЗ -> ЧЁРНЫЙ ГЛИТЧ-ПОРТАЛ)
    // =========================================================================
    private static void PushStarTrail(
        EffectDrawing.DesperateStarTrailPoint[] buf,
        ref int count,
        Vector2 normPos,
        float depthZ,
        float zDriftPerTick)
    {
        int newCount = Math.Min(count + 1, buf.Length);
        for (int i = newCount - 1; i > 0; i--)
        {
            var prev = buf[i - 1];
            buf[i] = new EffectDrawing.DesperateStarTrailPoint(prev.NormPos * 1.015f, Math.Max(0.18f, prev.DepthZ - zDriftPerTick));
        }
        buf[0] = new EffectDrawing.DesperateStarTrailPoint(normPos, depthZ);
        count = newCount;
    }

    private void EnterDesperateAct2EyeFlashes(Player target)
    {
        _despStage = Phase3DesperateStage.Act2_EyeFlashes;
        _despStageTick = 0;
        _despEyeFlashAlpha = 0f;
        _despEyeFlashSeed = 1;
        _despPlayerDashing = false;
        _despPlayerSlideTick = 0;
        NPC.netUpdate = true;
    }

    private void TickDesperateAct2EyeFlashes(Player target)
    {
        NPC.velocity *= 0.88f;
        NPC.Center = ClampPointToDesperateScreen(NPC.Center + NPC.velocity, marginX: 74f, marginY: 82f);
        SetAnimState(MinaAnimState.Meditation);

        // 3 резкие вспышки множества чёрных глаз на кристально-белом фоне (тики 8..20, 28..42, 50..64)!
        int t = _despStageTick;
        if (t == 8 || t == 28 || t == 50)
        {
            _despEyeFlashSeed++;
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Volume = 0.92f, Pitch = -0.45f - _despEyeFlashSeed * 0.12f }, _despArenaCenter);
                ScreenPostProcessSystem.TriggerScreenFlicker(intensity: 0.72f, durationTicks: 10);
                PulseCamera(_despArenaCenter, Vector2.UnitY, 10f, 18f, 8);
            }
        }

        _despEyeFlashAlpha =
            (t is >= 8 and <= 20) ? MathF.Sin(((t - 8) / 12f) * MathHelper.Pi) :
            (t is >= 28 and <= 42) ? MathF.Sin(((t - 28) / 14f) * MathHelper.Pi) :
            (t is >= 50 and <= 65) ? MathF.Sin(((t - 50) / 15f) * MathHelper.Pi) : 0f;

        if (_despStageTick >= DesperateAct2EyeFlashesTicks)
            EnterDesperateAct2CosmicChase(target);
    }

    private void EnterDesperateAct2CosmicChase(Player target)
    {
        _despStage = Phase3DesperateStage.Act2_CosmicChase;
        _despStageTick = 0;
        _despFlightTime = 0f;
        _despEyeFlashAlpha = 0f;
        _despGargantuaApproach01 = 0f;
        _despMinaVanishFlash01 = 0f;
        _despPortalProgress01 = 0f;

        _despPlayerStarNorm = new Vector2(-0.18f, 0.24f);
        _despPlayerStarVel = Vector2.Zero;
        _despPlayerStarZ = 0.88f;
        _despMinaStarNorm = new Vector2(0.16f, -0.14f);
        _despMinaStarZ = 1.45f;
        _despPlayerTrailCount = 0;
        _despMinaTrailCount = 0;

        NPC.Center = _despArenaCenter;
        NPC.velocity = Vector2.Zero;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.18f, Pitch = -0.25f }, _despArenaCenter);
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.05f, Pitch = 0.15f }, _despArenaCenter);
            ScreenPostProcessSystem.TriggerImpactFrame(_despArenaCenter, ticks: 3, withDesaturate: false);
            ScreenPostProcessSystem.TriggerFisheye(_despArenaCenter, strength: -0.48f, radius: 1.10f, decay: 0.16f);
        }

        NPC.netUpdate = true;
    }

    private void TickDesperateAct2CosmicChase(Player target)
    {
        _despFlightTime += 1f / 60f;
        float u = Math.Clamp(_despStageTick / (float)DesperateAct2CosmicChaseTicks, 0f, 1f);
        _despGargantuaApproach01 = MathHelper.SmoothStep(0f, 0.82f, u);

        // Алая звезда Мины виляет и стремительно уносится вглубь по Z к Гаргантюа!
        float ft = _despFlightTime;
        _despMinaStarNorm = new Vector2(
            MathF.Sin(ft * 2.5f) * 0.42f * (1f - u * 0.55f),
            -0.08f + MathF.Cos(ft * 3.1f) * 0.26f * (1f - u * 0.55f)
        );
        _despMinaStarZ = MathHelper.Lerp(1.35f, 3.15f, MathF.Pow(u, 1.25f));

        // Синяя звезда игрока стремительно преследует её по Z (с лёгким живым подруливанием WASD!)
        Vector2 steer = Vector2.Zero;
        if (!Main.dedServ && Main.LocalPlayer is { active: true } lp)
        {
            if (lp.controlLeft) steer.X -= 1f;
            if (lp.controlRight) steer.X += 1f;
            if (lp.controlUp) steer.Y -= 1f;
            if (lp.controlDown) steer.Y += 1f;
            if (steer.LengthSquared() > 1f) steer.Normalize();
        }
        Vector2 cineGoal = new(MathF.Sin(ft * 2.1f - 0.55f) * 0.24f, 0.14f + MathF.Cos(ft * 2.6f - 0.4f) * 0.14f);
        _despPlayerStarNorm = Vector2.Lerp(_despPlayerStarNorm, cineGoal + steer * 0.28f, 0.10f);
        _despPlayerStarZ = MathHelper.Lerp(0.88f, 1.08f, u);

        PushStarTrail(_despMinaTrail, ref _despMinaTrailCount, _despMinaStarNorm, _despMinaStarZ, zDriftPerTick: 0.045f);
        PushStarTrail(_despPlayerTrail, ref _despPlayerTrailCount, _despPlayerStarNorm, _despPlayerStarZ, zDriftPerTick: 0.032f);

        if (_despStageTick >= DesperateAct2CosmicChaseTicks)
        {
            // Мина исчезает с резкой алой вспышкой!
            _despStage = Phase3DesperateStage.Act2_MinaVanish;
            _despStageTick = 0;
            _despMinaVanishFlash01 = 1.0f;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.15f, Pitch = 0.28f }, _despArenaCenter);
                SoundEngine.PlaySound(SoundID.Item122 with { Volume = 1.05f, Pitch = 0.42f }, _despArenaCenter);
                ScreenPostProcessSystem.TriggerImpactFrame(_despArenaCenter, ticks: 3, withDesaturate: false);
                ScreenPostProcessSystem.TriggerPixelSort(_despArenaCenter, 0.88f, 0f, 0.14f, 0.26f, 0.18f);
                PulseCamera(_despArenaCenter, Vector2.UnitX, 18f, 20f, 14);
            }
            NPC.netUpdate = true;
        }
    }

    private void TickDesperateAct2MinaVanish(Player target)
    {
        _despFlightTime += 1f / 60f;
        _despMinaVanishFlash01 = Math.Max(0f, 1f - _despStageTick / (float)DesperateAct2MinaVanishTicks);
        _despGargantuaApproach01 = MathHelper.Lerp(_despGargantuaApproach01, 0.92f, 0.04f);

        PushStarTrail(_despPlayerTrail, ref _despPlayerTrailCount, _despPlayerStarNorm, _despPlayerStarZ, zDriftPerTick: 0.032f);

        if (_despStageTick >= DesperateAct2MinaVanishTicks)
        {
            _despStage = Phase3DesperateStage.Act2_WhiteGlitchPortal;
            _despStageTick = 0;
            _despPortalProgress01 = 0.02f;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Volume = 0.95f, Pitch = 0.65f }, _despArenaCenter);
                ScreenPostProcessSystem.TriggerScreenFlicker(0.55f, 12);
            }
            NPC.netUpdate = true;
        }
    }

    private void TickDesperateAct2WhiteGlitchPortal(Player target)
    {
        _despFlightTime += 1f / 60f;
        float u = Math.Clamp(_despStageTick / (float)DesperateAct2WhitePortalTicks, 0f, 1f);
        _despPortalProgress01 = u;
        _despGargantuaApproach01 = MathHelper.Lerp(0.92f, 1.0f, u);

        // Первые ~58% пути — лёгкое «бессмысленное» управление WASD; затем управление отключается,
        // а СИЛЬНЫЙ МАГНИТ в любом случае затягивает синюю звезду точно в центр белого глитч-прямоугольника!
        float controlWeight = Math.Clamp(1f - (u - 0.35f) / 0.28f, 0f, 1f);
        float magnetWeight = MathHelper.SmoothStep(0.02f, 0.28f, Math.Clamp((u - 0.42f) / 0.45f, 0f, 1f));

        Vector2 steer = Vector2.Zero;
        if (controlWeight > 0.02f && !Main.dedServ && Main.LocalPlayer is { active: true } lp)
        {
            if (lp.controlLeft) steer.X -= 1f;
            if (lp.controlRight) steer.X += 1f;
            if (lp.controlUp) steer.Y -= 1f;
            if (lp.controlDown) steer.Y += 1f;
            if (steer.LengthSquared() > 1f) steer.Normalize();
        }

        _despPlayerStarVel = _despPlayerStarVel * 0.86f + steer * (0.026f * controlWeight);
        _despPlayerStarNorm += _despPlayerStarVel;
        // Сильный магнит к центру (0, 0) белого портала!
        _despPlayerStarNorm = Vector2.Lerp(_despPlayerStarNorm, Vector2.Zero, magnetWeight);
        _despPlayerStarNorm = Vector2.Clamp(_despPlayerStarNorm, new Vector2(-0.78f, -0.72f), new Vector2(0.78f, 0.72f));
        _despPlayerStarZ = MathHelper.Lerp(1.05f, 0.72f, u);

        PushStarTrail(_despPlayerTrail, ref _despPlayerTrailCount, _despPlayerStarNorm, _despPlayerStarZ, zDriftPerTick: 0.036f);

        if (_despStageTick >= DesperateAct2WhitePortalTicks)
            EnterDesperateAct3EyesWormhole(target);
    }

    private void EnterDesperateAct3EyesWormhole(Player target)
    {
        _despStage = Phase3DesperateStage.Act3_EyesWormhole;
        _despStageTick = 0;
        _despFlightTime = 0f;
        _despPortalProgress01 = 0f;
        _despPlayerStarNorm = Vector2.Zero;
        _despPlayerStarVel = Vector2.Zero;
        _despPlayerStarZ = 0.82f;
        _despPlayerTrailCount = 0;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.10f, Pitch = 0.40f }, _despArenaCenter);
            ScreenPostProcessSystem.TriggerFisheye(_despArenaCenter, strength: -0.45f, radius: 1.05f, decay: 0.16f);
        }

        NPC.netUpdate = true;
    }

    private void TickDesperateAct3EyesWormhole(Player target)
    {
        _despFlightTime += 1f / 60f;
        float ft = _despFlightTime;

        // Плавное покачивание синей звезды внутри 3D-трубы из чёрных глаз (ровно 3.0 секунды = 180 тиков!)
        _despPlayerStarNorm = new Vector2(MathF.Sin(ft * 2.3f) * 0.14f, MathF.Cos(ft * 1.9f) * 0.10f);
        _despPlayerStarZ = 0.82f;
        PushStarTrail(_despPlayerTrail, ref _despPlayerTrailCount, _despPlayerStarNorm, _despPlayerStarZ, zDriftPerTick: 0.036f);

        if (_despStageTick >= DesperateAct3WormholeTicks)
        {
            _despStage = Phase3DesperateStage.Act3_BlackGlitchPortal;
            _despStageTick = 0;
            _despPortalProgress01 = 0.02f;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.05f, Pitch = -0.52f }, _despArenaCenter);
                ScreenPostProcessSystem.TriggerScreenFlicker(0.65f, 10);
            }
            NPC.netUpdate = true;
        }
    }

    private void TickDesperateAct3BlackGlitchPortal(Player target)
    {
        _despFlightTime += 1f / 60f;
        float u = Math.Clamp(_despStageTick / (float)DesperateAct3BlackPortalTicks, 0f, 1f);
        _despPortalProgress01 = u;

        _despPlayerStarNorm = Vector2.Lerp(_despPlayerStarNorm, Vector2.Zero, 0.12f);
        _despPlayerStarZ = MathHelper.Lerp(0.82f, 0.65f, u);
        PushStarTrail(_despPlayerTrail, ref _despPlayerTrailCount, _despPlayerStarNorm, _despPlayerStarZ, zDriftPerTick: 0.038f);

        if (_despStageTick >= DesperateAct3BlackPortalTicks)
        {
            // Точка стыковки с Этапом 3 (Акт 3 Часть 2: "GET READY" -> Дуэль звёзд -> Финальное 3D-столкновение -> Победа)!
            TransitionTo(BossPhaseState.DeathSupernova);
        }
    }

    // =========================================================================
    // VFX BUFFER HELPERS
    // =========================================================================
    private void AddDesperatePlayerSlash(Vector2 start, Vector2 end, Vector2 impact, bool connectedHit, int maxAge)
    {
        if (_despPlayerSlashCount >= MaxDesperatePlayerSlashes)
        {
            int oldest = 0;
            for (int i = 1; i < _despPlayerSlashCount; i++)
                if (_despPlayerSlashes[i].Age > _despPlayerSlashes[oldest].Age) oldest = i;
            _despPlayerSlashes[oldest] = _despPlayerSlashes[--_despPlayerSlashCount];
        }

        _despPlayerSlashes[_despPlayerSlashCount++] = new DesperatePlayerSlash
        {
            StartWorld = start,
            EndWorld = end,
            ImpactWorld = impact,
            ConnectedHit = connectedHit,
            Age = 0,
            MaxAge = maxAge
        };
    }

    private void AddDesperateLaunchPortal(Vector2 originWorld, float dashAngle, int maxAge)
    {
        if (_despLaunchPortalCount >= MaxDesperateLaunchPortals)
        {
            int oldest = 0;
            for (int i = 1; i < _despLaunchPortalCount; i++)
                if (_despLaunchPortals[i].Age > _despLaunchPortals[oldest].Age) oldest = i;
            _despLaunchPortals[oldest] = _despLaunchPortals[--_despLaunchPortalCount];
        }

        _despLaunchPortals[_despLaunchPortalCount++] = new DesperateLaunchPortal
        {
            OriginWorld = originWorld,
            DashAngle = dashAngle,
            Age = 0,
            MaxAge = maxAge,
            Seed = Main.rand.NextFloat(100f)
        };
    }

    private void AddDesperatePierceEruption(Vector2 exitWorldPos, Vector2 dashHitOrigin, float exitAngle)
    {
        if (_despPierceEruptionCount >= MaxDesperatePierceEruptions)
        {
            int oldest = 0;
            for (int i = 1; i < _despPierceEruptionCount; i++)
                if (_despPierceEruptions[i].Age > _despPierceEruptions[oldest].Age) oldest = i;
            _despPierceEruptions[oldest] = _despPierceEruptions[--_despPierceEruptionCount];
        }

        _despPierceEruptions[_despPierceEruptionCount++] = new DesperatePierceEruption
        {
            ExitWorldPos = exitWorldPos,
            DashHitOriginWorld = dashHitOrigin,
            ExitAngle = exitAngle,
            Age = 0,
            MaxAge = DesperatePierceMaxLife,
            Seed = Main.rand.NextFloat(100f)
        };
    }

    // =========================================================================
    // RENDER HOOKS FOR MinaScenePass (BACKGROUND, WORLD VFX, FOREGROUND & OVER-HUD)
    // =========================================================================
    internal void DrawPhase3DesperateBackgroundLayer(SpriteBatch sb, int viewportWidth, int viewportHeight)
    {
        if (!IsPhase3DesperateReady)
            return;

        if (_despStage is Phase3DesperateStage.Act2_CosmicChase or Phase3DesperateStage.Act2_MinaVanish or Phase3DesperateStage.Act2_WhiteGlitchPortal)
        {
            var cosmic = new EffectDrawing.DesperateAct2CosmicSnapshot(
                FlightTime: _despFlightTime,
                GargantuaApproach01: _despGargantuaApproach01,
                MinaVisible: _despStage == Phase3DesperateStage.Act2_CosmicChase,
                MinaNormPos: _despMinaStarNorm,
                MinaDepthZ: _despMinaStarZ,
                MinaVanishFlash01: _despMinaVanishFlash01,
                PlayerNormPos: _despPlayerStarNorm,
                PlayerDepthZ: _despPlayerStarZ,
                WhitePortalActive: _despStage == Phase3DesperateStage.Act2_WhiteGlitchPortal,
                WhitePortalProgress01: _despPortalProgress01
            );
            EffectDrawing.DrawDesperateCosmicChaseScene(
                sb, 1f, in cosmic,
                _despMinaTrail.AsSpan(0, _despMinaTrailCount),
                _despPlayerTrail.AsSpan(0, _despPlayerTrailCount),
                viewportWidth, viewportHeight
            );
            return;
        }

        if (_despStage is Phase3DesperateStage.Act3_EyesWormhole or Phase3DesperateStage.Act3_BlackGlitchPortal)
        {
            var wormhole = new EffectDrawing.DesperateWormholeSnapshot(
                TunnelTime: _despFlightTime,
                PlayerNormPos: _despPlayerStarNorm,
                PlayerDepthZ: _despPlayerStarZ,
                BlackPortalActive: _despStage == Phase3DesperateStage.Act3_BlackGlitchPortal,
                BlackPortalProgress01: _despPortalProgress01
            );
            EffectDrawing.DrawDesperateEyesWormholeScene(
                sb, 1f, in wormhole,
                _despPlayerTrail.AsSpan(0, _despPlayerTrailCount),
                viewportWidth, viewportHeight
            );
            return;
        }

        GetDesperateScreenHalfExtents(out float halfW, out float halfH);
        Player? lp = !Main.dedServ && Main.LocalPlayer is { active: true } p ? p : null;

        var bg = new EffectDrawing.DesperateAct1BgSnapshot(
            ArenaCenterWorld: _despArenaCenter,
            HalfWidthWorld: halfW,
            HalfHeightWorld: halfH,
            PlayerWorld: lp?.Center ?? _despArenaCenter,
            MinaWorld: NPC.Center,
            GlyphRevealRatio: _despGlyphRevealRatio,
            GlyphCharOffset: _despGlyphCharOffset,
            AzureGlyphFlash: _despAzureGlyphFlash
        );

        EffectDrawing.DrawPhase3DesperateAct1Background(sb, 1f, in bg, viewportWidth, viewportHeight);

        if (_despStage == Phase3DesperateStage.Act2_EyeFlashes && _despEyeFlashAlpha > 0.01f)
            EffectDrawing.DrawDesperateWhiteEyeFlashOverlay(sb, _despEyeFlashAlpha, _despEyeFlashSeed, Vector2.Zero, viewportWidth, viewportHeight);
    }

    internal void DrawPhase3DesperateWorldVfxLayer(SpriteBatch sb, Matrix targetTransform)
    {
        if (!IsPhase3DesperateReady || IsPhase3DesperateStarFlightActive)
            return;

        int pCount = _despLaunchPortalCount;
        for (int i = 0; i < pCount; i++)
        {
            ref readonly DesperateLaunchPortal p = ref _despLaunchPortals[i];
            _despPortalSnapBuf[i] = new EffectDrawing.DesperateLaunchPortalSnapshot(
                OriginWorld: p.OriginWorld,
                DashAngle: p.DashAngle,
                Progress01: Math.Clamp(p.Age / (float)Math.Max(1, p.MaxAge), 0f, 1f),
                Seed: p.Seed
            );
        }

        int eCount = _despPierceEruptionCount;
        for (int i = 0; i < eCount; i++)
        {
            ref readonly DesperatePierceEruption e = ref _despPierceEruptions[i];
            _despPierceSnapBuf[i] = new EffectDrawing.DesperatePierceEruptionSnapshot(
                ExitWorldPos: e.ExitWorldPos,
                DashHitOriginWorld: e.DashHitOriginWorld,
                ExitAngle: e.ExitAngle,
                AgeTicks: e.Age,
                ImpactChargeTicks: DesperatePierceImpactCharge,
                MaxLifeTicks: e.MaxAge,
                Seed: e.Seed
            );
        }

        EffectDrawing.DrawPhase3DesperateWorldVfx(
            sb,
            targetTransform,
            _despPortalSnapBuf.AsSpan(0, pCount),
            _despPierceSnapBuf.AsSpan(0, eCount)
        );
    }

    internal void DrawPhase3DesperateForegroundLayer(SpriteBatch sb, int canvasWidth, int canvasHeight)
    {
        if (!IsPhase3DesperateReady || IsPhase3DesperateStarFlightActive || _despStage == Phase3DesperateStage.Act2_EyeFlashes)
            return;

        GetDesperateScreenHalfExtents(out float halfW, out float halfH);
        Player? lp = !Main.dedServ && Main.LocalPlayer is { active: true } p ? p : null;
        Vector2 pWorld = lp?.Center ?? _despArenaCenter;
        int heldSector = lp != null ? GetSectorFromHeldWASD(lp) : -1;
        int liveMinaSector = GetSectorFromPlayerToPoint(pWorld, NPC.Center);

        bool showCompass = _despStage == Phase3DesperateStage.Act1_HuntMina;
        float ready01 = 1f - Math.Clamp(_despPlayerDashCooldown / (float)DesperatePlayerDashCooldownTicks, 0f, 1f);

        var compass = new EffectDrawing.DesperateAct1CompassSnapshot(
            Visible: showCompass,
            PlayerWorld: pWorld,
            TargetSector: liveMinaSector,
            PlayerHeldSector: heldSector,
            DashReady01: ready01,
            Alpha: _despPlayerDashing ? 0.42f : 1.0f,
            HitsCompleted: _despAct1Hits,
            HitsTarget: DesperateAct1HitsTarget,
            HitPop01: _despHitPop01,
            ArenaCenterWorld: _despArenaCenter,
            HalfWidthWorld: halfW - 36f,
            HalfHeightWorld: halfH - 42f
        );

        int sCount = _despPlayerSlashCount;
        for (int i = 0; i < sCount; i++)
        {
            ref readonly DesperatePlayerSlash sl = ref _despPlayerSlashes[i];
            _despSlashSnapBuf[i] = new EffectDrawing.DesperatePlayerSlashSnapshot(
                StartWorld: sl.StartWorld,
                EndWorld: sl.EndWorld,
                ImpactWorld: sl.ImpactWorld,
                ConnectedHit: sl.ConnectedHit,
                Age01: Math.Clamp(sl.Age / (float)Math.Max(1, sl.MaxAge), 0f, 1f)
            );
        }

        EffectDrawing.DrawPhase3DesperateAct1Foreground(
            sb,
            1f,
            in compass,
            _despSlashSnapBuf.AsSpan(0, sCount),
            SectorComboLabels,
            canvasWidth,
            canvasHeight
        );
    }

    internal void DrawPhase3DesperateOverHudLayer(SpriteBatch sb)
    {
        if (!IsPhase3DesperateReady)
            return;

        if (_despOverHudWhiteAlpha <= 0.005f && _despOverHudTextAlpha <= 0.005f)
            return;

        EffectDrawing.DrawPhase3DesperateOverHudBanner(
            sb,
            whiteAlpha: _despOverHudWhiteAlpha,
            titleText: _despOverHudText,
            textAlpha: _despOverHudTextAlpha
        );
    }
}
