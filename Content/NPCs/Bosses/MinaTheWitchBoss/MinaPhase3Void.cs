#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Particles;

namespace helluvia01.Content.NPCs.Bosses.MinaTheWitchBoss;

/// <summary>
/// Управляет игроком во время 3-й фазы Мины:
/// 1) Удерживает игрока строго внутри видимых границ заблокированного 85%-экрана;
/// 2) В Атаке 1 держит ванильный `dashDelay <= 10`;
/// 3) В Атаке 2 (Белая вспышка / 190 мс) полностью блокирует движение и использование предметов,
///    держа дэш всегда готовым для мгновенной реакции на белую вспышку;
/// 4) Хранит разблокированный флаг безупречного прохождения 10/10 Атаки 1 (`UnlockedPhase3BlitzFlawlessFlag`).
/// </summary>
public sealed class MinaPhase3ScreenLockPlayer : ModPlayer
{
    public bool UnlockedPhase3BlitzFlawlessFlag { get; internal set; }

    private int _virtualDashProtectionTicks;
    public bool HasVirtualDashProtection => _virtualDashProtectionTicks > 0;

    /// <summary>
    /// Навешивает игроку полноценную защиту, имитирующую успешный дэш-парирование (работает даже без аксессуаров на дэш!).
    /// </summary>
    internal void GrantVirtualDashParryProtection(int ticks = 24)
    {
        _virtualDashProtectionTicks = Math.Max(_virtualDashProtectionTicks, ticks);
        Player.SetImmuneTimeForAllTypes(ticks);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Volume = 0.72f, Pitch = 0.35f }, Player.Center);
            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: Player.Center,
                count: 14,
                minSpeed: 8f,
                maxSpeed: 24f,
                glowColor: new Color(96, 240, 255),
                coreColor: Color.White,
                drag: 0.85f,
                minLife: 10,
                maxLife: 18,
                lengthScale: 1.05f
            );
        }
    }

    public override void UpdateDead()
    {
        _virtualDashProtectionTicks = 0;
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (MinaScenePass.TryGetPhase3DesperateBoss(out MinaTheWitchBoss? despBoss) && despBoss != null && despBoss.IsPhase3DesperateStarFlightActive)
        {
            foreach (PlayerDrawLayer layer in PlayerDrawLayerLoader.Layers)
                layer.Hide();
        }
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (HasVirtualDashProtection)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (HasVirtualDashProtection)
            return false;
        return base.CanBeHitByProjectile(proj);
    }

    public override bool CanUseItem(Item item)
    {
        if (MinaScenePass.TryGetPhase3VoidBoss(out MinaTheWitchBoss? boss) && boss != null && boss.IsPhase3PlayerPositionLocked)
            return false;
        if (MinaScenePass.TryGetPhase3DesperateBoss(out MinaTheWitchBoss? despBoss) && despBoss != null && despBoss.IsPhase3DesperateLockingPlayer)
            return false;

        return base.CanUseItem(item);
    }

    public override void ProcessTriggers(TriggersSet triggersSet)
    {
        if (Player.whoAmI != Main.myPlayer || Player.dead)
            return;

        if (MinaScenePass.TryGetPhase3DesperateBoss(out MinaTheWitchBoss? despBoss) && despBoss != null && despBoss.IsPhase3DesperateLockingPlayer)
        {
            if (UniversalDashInput.JustPressedAnyDashKeybind())
                despBoss.OnPhase3DesperateDashInput(Player);
            return;
        }

        if (!MinaScenePass.TryGetPhase3VoidBoss(out MinaTheWitchBoss? boss) || boss == null || !boss.IsPhase3PlayerPositionLocked)
            return;

        // Универсальный перехват ВСЕХ возможных биндов дэша игрока (VectorOfPerdition, Calamity, Fargo's и др.) без проверки аксессуара!
        if (UniversalDashInput.JustPressedAnyDashKeybind())
            boss.OnPhase3LockedDashInput(Player);
    }

    public override void PostUpdateRunSpeeds()
    {
        if (Player.dead)
            return;

        bool despLocked = MinaScenePass.TryGetPhase3DesperateBoss(out MinaTheWitchBoss? despBoss) && despBoss != null && despBoss.IsPhase3DesperateLockingPlayer;
        bool voidLocked = MinaScenePass.TryGetPhase3VoidBoss(out MinaTheWitchBoss? boss) && boss != null && boss.IsPhase3VoidReady && boss.IsPhase3PlayerPositionLocked;

        if (despLocked || voidLocked)
        {
            Player.maxRunSpeed = 0f;
            Player.accRunSpeed = 0f;
            Player.runAcceleration = 0f;
            Player.runSlowdown = 2f;
            Player.jumpSpeedBoost = 0f;
            Player.wingTime = 0f;
            Player.rocketTime = 0;
        }
    }

    public override void PreUpdateMovement()
    {
        if (_virtualDashProtectionTicks > 0)
            _virtualDashProtectionTicks--;

        if (Player.dead)
            return;

        if (MinaScenePass.TryGetPhase3DesperateBoss(out MinaTheWitchBoss? despBoss) && despBoss != null && despBoss.IsPhase3DesperateLockingPlayer)
        {
            if (Player.mount.Active)
                Player.mount.Dismount(Player);
            Player.RemoveAllGrapplingHooks();

            Player.gravity = 0f;
            Player.maxFallSpeed = 0f;
            Player.noFallDmg = true;
            Player.ignoreWater = true;
            Player.fallStart = (int)(Player.position.Y / 16f);

            if (Player.whoAmI == Main.myPlayer && UniversalDashInput.JustTriggeredAnyDashInput(Player))
                despBoss.OnPhase3DesperateDashInput(Player);

            if (despBoss.IsPhase3DesperateAnchorStrict)
            {
                if (Player.dashDelay > 0)
                    Player.dashDelay = 0;
                Player.velocity = Vector2.Zero;
            }
            return;
        }

        if (!MinaScenePass.TryGetPhase3VoidBoss(out MinaTheWitchBoss? boss) || boss == null || !boss.IsPhase3VoidReady)
            return;

        if (boss.IsPhase3PlayerPositionLocked)
        {
            if (Player.mount.Active)
                Player.mount.Dismount(Player);
            Player.RemoveAllGrapplingHooks();

            Player.gravity = 0f;
            Player.maxFallSpeed = 0f;
            Player.noFallDmg = true;
            Player.ignoreWater = true;
            Player.fallStart = (int)(Player.position.Y / 16f);

            // Универсальный перехват и биндов, и двойного тапа (W/A/S/D) без проверки аксессуаров!
            if (Player.whoAmI == Main.myPlayer && UniversalDashInput.JustTriggeredAnyDashInput(Player))
                boss.OnPhase3LockedDashInput(Player);

            if (boss.IsPhase3LockedAnchorStrict)
            {
                if (Player.dashDelay > 0)
                    Player.dashDelay = 0;
                Player.velocity = Vector2.Zero;
            }
        }
    }

    public override void PostUpdate()
    {
        if (Player.dead)
            return;

        if (MinaScenePass.TryGetPhase3DesperateBoss(out MinaTheWitchBoss? despBoss) && despBoss != null && despBoss.IsPhase3DesperateLockingPlayer)
        {
            if (despBoss.IsPhase3DesperateAnchorStrict)
            {
                Vector2 anchor = despBoss.Phase3DesperateArenaCenter;
                Player.Center = anchor;
                Player.velocity = Vector2.Zero;
                Player.fallStart = (int)(Player.position.Y / 16f);
                Player.direction = despBoss.NPC.Center.X >= anchor.X ? 1 : -1;
                Player.GetModPlayer<MinaAntiCheesePlayer>().SyncRelocatedPosition(anchor);
            }
            else if (!despBoss.IsPhase3DesperatePlayerDashingNow)
            {
                Player.velocity *= 0.80f;
                Player.fallStart = (int)(Player.position.Y / 16f);
                ClampPlayerToDesperateScreen(despBoss);
            }
            return;
        }

        if (!MinaScenePass.TryGetPhase3VoidBoss(out MinaTheWitchBoss? boss) || boss == null || !boss.IsPhase3VoidReady)
            return;

        if (boss.IsPhase3PlayerPositionLocked)
        {
            if (boss.IsPhase3LockedAnchorStrict)
            {
                Vector2 anchor = boss.Phase3LockedPlayerAnchor;
                Player.Center = anchor;
                Player.velocity = Vector2.Zero;
                Player.fallStart = (int)(Player.position.Y / 16f);
                Player.direction = boss.IsPhase3MirageShellLockingPlayer ? 1 : (boss.NPC.Center.X >= anchor.X ? 1 : -1);
                Player.GetModPlayer<MinaAntiCheesePlayer>().SyncRelocatedPosition(anchor);
            }
            else
            {
                Player.velocity *= 0.78f;
                Player.fallStart = (int)(Player.position.Y / 16f);
                ClampPlayerToPhase3Screen(boss);
            }
            return;
        }

        // АТАКА 1 / ОКНО УЯЗВИМОСТИ: почти нулевой КД дэша (~10 тиков) + жёсткие границы 85%-экрана!
        if (Player.dashDelay > 10)
            Player.dashDelay = 10;

        ClampPlayerToPhase3Screen(boss);
    }

    private void ClampPlayerToPhase3Screen(MinaTheWitchBoss boss)
    {
        boss.GetPhase3ScreenWorldBounds(
            screenMarginX: 28f,
            screenMarginY: 36f,
            out float minX,
            out float maxX,
            out float minY,
            out float maxY
        );

        Vector2 pos = Player.Center;
        Vector2 clamped = new(Math.Clamp(pos.X, minX, maxX), Math.Clamp(pos.Y, minY, maxY));

        if (clamped.X != pos.X || clamped.Y != pos.Y)
        {
            if ((clamped.X == minX && Player.velocity.X < 0f) || (clamped.X == maxX && Player.velocity.X > 0f))
                Player.velocity.X = 0f;
            if ((clamped.Y == minY && Player.velocity.Y < 0f) || (clamped.Y == maxY && Player.velocity.Y > 0f))
                Player.velocity.Y = 0f;

            Player.Center = clamped;
            Player.GetModPlayer<MinaAntiCheesePlayer>().SyncRelocatedPosition(clamped);
        }
    }

    private void ClampPlayerToDesperateScreen(MinaTheWitchBoss boss)
    {
        boss.GetDesperateScreenWorldBounds(
            screenMarginX: 38f,
            screenMarginY: 46f,
            out float minX,
            out float maxX,
            out float minY,
            out float maxY
        );

        Vector2 pos = Player.Center;
        Vector2 clamped = new(Math.Clamp(pos.X, minX, maxX), Math.Clamp(pos.Y, minY, maxY));

        if (clamped.X != pos.X || clamped.Y != pos.Y)
        {
            if ((clamped.X == minX && Player.velocity.X < 0f) || (clamped.X == maxX && Player.velocity.X > 0f))
                Player.velocity.X = 0f;
            if ((clamped.Y == minY && Player.velocity.Y < 0f) || (clamped.Y == maxY && Player.velocity.Y > 0f))
                Player.velocity.Y = 0f;

            Player.Center = clamped;
            Player.GetModPlayer<MinaAntiCheesePlayer>().SyncRelocatedPosition(clamped);
        }
    }
}

public sealed partial class MinaTheWitchBoss
{
    // === КОНСТАНТЫ 3-Й ФАЗЫ ===
    private const float Phase3VoidCameraZoom = 0.85f;            // Камера отдаляется ровно до 85%

    // Атака 1 (2× хаотичные рывки + минимум 3 финта + 10 парирований)
    private const int Phase3VoidCrossTelegraphTicks = 19;        // 19 тиков = 316.7 мс (+10 мс к реакции, крест в движении!)
    private const int Phase3VoidCrossLockLastTicks = 3;          // Последние 3 тика (~50 мс) фиксируется точка цели
    private const int Phase3VoidMinFeintsBetweenLunges = 3;      // Минимум 3 обязательных рывка перед повторным ударом!
    private const int Phase3VoidLungeTicks = 4;                  // 4 тика — 2× скорость выпада!
    private const int Phase3VoidLungeSlideTicks = 4;             // 4 тика проскока без остановки
    private const int Phase3VoidPunishInterceptTicks = 3;        // 3 тика наказание за ложный дэш (сквозь уворот и i-frames!)
    private const float Phase3VoidLungeHalfWidthPx = 34f;
    private const int Phase3Attack1ParryTarget = 10;             // 10 парирований -> атака кончается, босс получает урон!
    private const int Phase3Attack1FlawlessStunTicks = 240;      // 4.0 с стан за 10/10 без единого хита + разблокировка флага!
    private const int Phase3Attack1NormalVulnTicks = 240;        // 4.0 с окно урона после 10 парирований (если был хит)

    // Атака 2 (Белая вспышка / Чистая 60 FPS дуэль: победа строго <= 232 мс, всё что выше — проигрыш!)
    private const int Phase3IaijutsuParryTarget = 4;             // 4 успешных парирования -> 3.0 с стан!
    private const int Phase3IaijutsuStunTicks = 180;             // 3.0 с стан после 4 парирований!
    private const int Phase3IaijutsuReactionWindowMs = 232;      // Ровно <= 232 мс = парирование, >= 233 мс = LATE!
    private const int Phase3IaijutsuFastCommentMs = 205;         // < 205 мс (тик ~200 мс и быстрее) -> Мина комментирует реакцию!
    private const double Phase3IaijutsuPresentCompMs = 16.7;     // Компенсация 1 кадра презентации GPU до глаз игрока
    private const int Phase3IaijutsuServerFallbackTicks = 20;    // 20 тиков (333 мс) — аварийный потолок для сервера / alt-tab
    private const int Phase3IaijutsuClashHoldTicks = 30;         // 0.5 с клэш после успешного парирования
    private const int Phase3IaijutsuFailHoldTicks = 34;          // ~0.56 с BLACK+RED после провала -> возврат на исходную!

    private const int MaxPhase3DashConstells = 28;
    private const int MaxPhase3VoidRings = 16;

    private enum Phase3VoidMode : byte
    {
        None = 0,
        Attack1_HyperBlitz = 1,
        Attack2_WhiteFlashIaijutsu = 2,
        VulnerableWindow = 3,
        Attack3_MirageEclipse = 4
    }

    private enum Phase3VoidAction : byte
    {
        None = 0,
        ChaoticFeintDash = 1,
        MovingCrossTelegraph = 2,
        HyperLungeStrike = 3,
        LungeSlideThrough = 4,
        PunishDashIntercept = 5
    }

    private enum Phase3IaijutsuStage : byte
    {
        None = 0,
        Waiting = 1,      // Чёрный фон + глифы, игрок и Мина в разных углах, таймер 1..5 с + дрожащая подсказка!
        WhiteFlash = 2,   // Белый фон + чёрные глифы/игрок/Мина! 190 мс окно на нажатие дэша!
        ParryClash = 3,   // Успешный клэш — Мина и игрок разминаются со вспышкой!
        FailBlackRed = 4  // Провал (>190 мс или ранний дэш): BLACK+RED + palm hit -> возврат в углы!
    }

    private struct Phase3DashConstellation
    {
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public int Age;
        public int MaxAge;
        public float Seed;
        public bool IsLunge;
    }

    private struct Phase3VoidRing
    {
        public Vector2 WorldPos;
        public int Age;
        public int MaxAge;
        public float MaxRadiusPx;
        public byte Kind;
        public float Seed;
    }

    // === ПУБЛИЧНЫЙ ФЛАГ БЕЗУПРЕЧНОЙ АТАКИ 1 (10/10 БЕЗ УРОНА) ===
    public bool FlawlessPhase3BlitzAchieved { get; private set; }

    // === ОСНОВНЫЕ ПОЛЯ 3-Й ФАЗЫ ===
    private bool _p3VoidInitialized;
    private Phase3VoidMode _p3VoidMode;
    private Phase3VoidMode _p3NextModeAfterVuln = Phase3VoidMode.Attack2_WhiteFlashIaijutsu;
    private Vector2 _p3VoidArenaCenter;
    private float _p3VoidBgFade;

    // Реакция фоновых 180 глифов
    private int _p3VoidGlyphCharOffset;
    private float _p3VoidGlyphShiftFlash;
    private float _p3VoidGlyphRedFlash;

    // Созвездия и ударные кольца
    private readonly Phase3DashConstellation[] _p3DashConstells = new Phase3DashConstellation[MaxPhase3DashConstells];
    private int _p3DashConstellCount;
    private readonly EffectDrawing.Phase3DashConstellationSnapshot[] _p3DashConstellSnapBuf = new EffectDrawing.Phase3DashConstellationSnapshot[MaxPhase3DashConstells];

    private readonly Phase3VoidRing[] _p3VoidRings = new Phase3VoidRing[MaxPhase3VoidRings];
    private int _p3VoidRingCount;
    private readonly EffectDrawing.Phase3VoidRingSnapshot[] _p3VoidRingSnapBuf = new EffectDrawing.Phase3VoidRingSnapshot[MaxPhase3VoidRings];

    // Атака 1: хаотичные 2×-рывки + счётчик 10 парирований + минимум 2 финта между ударами!
    private Phase3VoidAction _p3VoidAction;
    private int _p3VoidActionTick;
    private int _p3VoidActionDuration;
    private int _p3VoidFeintsQueued;
    private int _p3VoidFeintsSinceLastLunge;
    private bool _p3VoidHasLungedOnce;
    private int _p3VoidLastFeintStyle = -1;

    private int _p3VoidParryCount;
    private bool _p3VoidCurrentLungeParried;
    private bool _p3VoidTookHitInAttack1;
    private float _p3VoidParryPop01;
    private float _p3VoidFlickerBoost;

    private Vector2 _p3VoidDashStart;
    private Vector2 _p3VoidDashEnd;
    private float _p3VoidDashAngle;
    private Vector2 _p3VoidCrossStartPos;
    private Vector2 _p3VoidCrossMoveVel;
    private Vector2 _p3VoidCrossCurveAccel;
    private Vector2 _p3VoidLungeDir = Vector2.UnitX;
    private Vector2 _p3VoidLockedTargetWorld;

    private bool _p3VoidLungeHitDealt;
    private float _p3VoidLungeFlash;
    private Vector2 _p3VoidLastLungeStart;
    private Vector2 _p3VoidLastLungeEnd;
    private int _p3VoidLocalHitCooldown;
    private int _p3VoidLocalGrazeCooldown;
    private int _p3VoidPunishCooldown;

    // Атака 2: Белая вспышка / Дуэль 190 мс
    private Phase3IaijutsuStage _p3IaijutsuStage;
    private int _p3IaijutsuStageTick;
    private int _p3IaijutsuWaitDurationTicks;
    private int _p3IaijutsuParryCount;
    private int _p3IaijutsuCornerParity;
    private Vector2 _p3IaijutsuPlayerAnchor;
    private Vector2 _p3IaijutsuMinaAnchor;
    private bool _p3IaijutsuVisualShown;
    private long _p3IaijutsuVisualFlashStamp;
    private int _p3IaijutsuRoundGraceTicks;
    private bool _p3IaijutsuFakeoutArmed;
    private int _p3IaijutsuFakeoutDelayTicks;
    private float _p3IaijutsuFakeoutFlash;
    private int _p3IaijutsuFakeoutRecentTicks;
    private ulong _p3VoidDashHandledUpdate;
    private int _p3IaijutsuLastReactionMs;
    private float _p3IaijutsuReactionPop;
    private byte _p3IaijutsuReactionKind;       // 0=None, 1=Parry, 2=FastParry(<150ms), 3=Late(exact ms), 4=LateTimeout, 5=Early, 6=Fakeout
    private bool _p3IaijutsuAwaitingLateSample; // true после таймаута, чтобы поймать и показать точное `LATE XXX ms`!
    private int _p3IaijutsuFastLineIndex;

    // Окно уязвимости / Стан (4с или 3с)
    private int _p3VulnTicksLeft;
    private int _p3VulnDurationTicks;
    private bool _p3VulnIsStunned;

    // === СВОЙСТВА СОСТОЯНИЯ ===
    internal bool IsPhase3VoidActive => _state == BossPhaseState.Phase3_StarlightCollapse;
    internal bool IsPhase3VoidReady => IsPhase3VoidActive && _p3VoidInitialized && _p3VoidArenaCenter != Vector2.Zero;
    internal bool IsPhase3VoidInvulnerable => IsPhase3VoidActive && _p3VoidMode is Phase3VoidMode.Attack1_HyperBlitz or Phase3VoidMode.Attack2_WhiteFlashIaijutsu or Phase3VoidMode.Attack3_MirageEclipse;
    internal bool IsPhase3VoidStunned => IsPhase3VoidActive && _p3VoidMode == Phase3VoidMode.VulnerableWindow && _p3VulnIsStunned;

    internal bool IsPhase3IaijutsuLockingPlayer => IsPhase3VoidReady && _p3VoidMode == Phase3VoidMode.Attack2_WhiteFlashIaijutsu;
    internal bool IsPhase3IaijutsuWaitingOrFlashing => IsPhase3IaijutsuLockingPlayer && _p3IaijutsuStage is Phase3IaijutsuStage.Waiting or Phase3IaijutsuStage.WhiteFlash;
    internal bool IsPhase3IaijutsuWhiteWindowOpen => IsPhase3IaijutsuLockingPlayer && _p3IaijutsuStage == Phase3IaijutsuStage.WhiteFlash;
    internal Vector2 Phase3IaijutsuPlayerAnchor => _p3IaijutsuPlayerAnchor;

    internal bool IsPhase3PlayerPositionLocked => IsPhase3IaijutsuLockingPlayer || IsPhase3MirageShellLockingPlayer;
    internal bool IsPhase3LockedAnchorStrict => IsPhase3IaijutsuWaitingOrFlashing || IsPhase3MirageShellLockingPlayer;
    internal Vector2 Phase3LockedPlayerAnchor => IsPhase3MirageShellLockingPlayer ? _p3ShellPlayerAnchor : _p3IaijutsuPlayerAnchor;

    internal Vector2 Phase3VoidArenaCenter => _p3VoidArenaCenter;
    internal bool IsPhase3VoidDashing => IsPhase3VoidActive && (
        (_p3VoidMode == Phase3VoidMode.Attack1_HyperBlitz &&
            _p3VoidAction is Phase3VoidAction.ChaoticFeintDash or Phase3VoidAction.MovingCrossTelegraph or Phase3VoidAction.LungeSlideThrough)
        || IsPhase3MirageDashing
    );
    internal bool IsPhase3VoidLunging => IsPhase3VoidActive && (
        (_p3VoidMode == Phase3VoidMode.Attack1_HyperBlitz && _p3VoidAction is Phase3VoidAction.HyperLungeStrike or Phase3VoidAction.PunishDashIntercept)
        || (_p3VoidMode == Phase3VoidMode.Attack2_WhiteFlashIaijutsu && _p3IaijutsuStage is Phase3IaijutsuStage.ParryClash or Phase3IaijutsuStage.FailBlackRed)
        || IsPhase3MirageLunging
    );

    // =========================================================================
    // ТОЧНЫЕ ГРАНИЦЫ ЗАБЛОКИРОВАННОГО ЭКРАНА (Matrix.Invert)
    // =========================================================================
    internal void GetPhase3ScreenWorldBounds(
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

        const float srvHalfW = 1060f;
        const float srvHalfH = 590f;
        minX = _p3VoidArenaCenter.X - srvHalfW;
        maxX = _p3VoidArenaCenter.X + srvHalfW;
        minY = _p3VoidArenaCenter.Y - srvHalfH;
        maxY = _p3VoidArenaCenter.Y + srvHalfH;
    }

    internal void GetPhase3ScreenHalfExtents(out float halfW, out float halfH)
    {
        GetPhase3ScreenWorldBounds(0f, 0f, out float minX, out float maxX, out float minY, out float maxY);
        halfW = Math.Max(200f, (maxX - minX) * 0.5f);
        halfH = Math.Max(140f, (maxY - minY) * 0.5f);
    }

    private Vector2 ClampMinaToPhase3Screen(Vector2 worldPos)
    {
        GetPhase3ScreenWorldBounds(screenMarginX: 54f, screenMarginY: 62f, out float minX, out float maxX, out float minY, out float maxY);
        return new Vector2(
            Math.Clamp(worldPos.X, minX, maxX),
            Math.Clamp(worldPos.Y, minY, maxY)
        );
    }

    private Vector2 ClipRayToPhase3Screen(Vector2 start, Vector2 dir, float maxDist)
    {
        GetPhase3ScreenWorldBounds(screenMarginX: 46f, screenMarginY: 54f, out float minX, out float maxX, out float minY, out float maxY);
        Vector2 clampedStart = new(Math.Clamp(start.X, minX, maxX), Math.Clamp(start.Y, minY, maxY));
        Vector2 d = dir.SafeNormalize(Vector2.UnitX);
        float tMax = maxDist;

        if (d.X > 0.0001f)
            tMax = Math.Min(tMax, (maxX - clampedStart.X) / d.X);
        else if (d.X < -0.0001f)
            tMax = Math.Min(tMax, (minX - clampedStart.X) / d.X);

        if (d.Y > 0.0001f)
            tMax = Math.Min(tMax, (maxY - clampedStart.Y) / d.Y);
        else if (d.Y < -0.0001f)
            tMax = Math.Min(tMax, (minY - clampedStart.Y) / d.Y);

        tMax = Math.Max(0f, tMax);
        return clampedStart + d * tMax;
    }

    // =========================================================================
    // RESET & NETWORK SYNC
    // =========================================================================
    private void ResetPhase3VoidState()
    {
        _p3VoidInitialized = false;
        _p3VoidMode = Phase3VoidMode.None;
        _p3NextModeAfterVuln = Phase3VoidMode.Attack2_WhiteFlashIaijutsu;
        _p3VoidArenaCenter = Vector2.Zero;
        _p3VoidBgFade = 0f;

        _p3VoidGlyphCharOffset = 0;
        _p3VoidGlyphShiftFlash = 0f;
        _p3VoidGlyphRedFlash = 0f;
        _p3DashConstellCount = 0;
        _p3VoidRingCount = 0;

        _p3VoidAction = Phase3VoidAction.None;
        _p3VoidActionTick = 0;
        _p3VoidActionDuration = 0;
        _p3VoidFeintsQueued = 0;
        _p3VoidFeintsSinceLastLunge = 0;
        _p3VoidHasLungedOnce = false;
        _p3VoidLastFeintStyle = -1;

        _p3VoidParryCount = 0;
        _p3VoidCurrentLungeParried = false;
        _p3VoidTookHitInAttack1 = false;
        _p3VoidParryPop01 = 0f;
        _p3VoidFlickerBoost = 0f;

        _p3VoidLungeHitDealt = false;
        _p3VoidLungeFlash = 0f;
        _p3VoidLocalHitCooldown = 0;
        _p3VoidLocalGrazeCooldown = 0;
        _p3VoidPunishCooldown = 0;

        _p3IaijutsuStage = Phase3IaijutsuStage.None;
        _p3IaijutsuStageTick = 0;
        _p3IaijutsuWaitDurationTicks = 0;
        _p3IaijutsuParryCount = 0;
        _p3IaijutsuCornerParity = 0;
        _p3IaijutsuVisualShown = false;
        _p3IaijutsuVisualFlashStamp = 0;
        _p3IaijutsuRoundGraceTicks = 0;
        _p3IaijutsuFakeoutArmed = false;
        _p3IaijutsuFakeoutDelayTicks = 0;
        _p3IaijutsuFakeoutFlash = 0f;
        _p3IaijutsuFakeoutRecentTicks = 0;
        _p3IaijutsuAwaitingLateSample = false;
        _p3VoidDashHandledUpdate = 0;
        _p3IaijutsuLastReactionMs = 0;
        _p3IaijutsuReactionPop = 0f;
        _p3IaijutsuReactionKind = 0;
        _p3IaijutsuAwaitingLateSample = false;
        _p3IaijutsuReactionKind = 0;
        _p3IaijutsuAwaitingLateSample = false;

        _p3VulnTicksLeft = 0;
        _p3VulnDurationTicks = 0;
        _p3VulnIsStunned = false;
        ResetPhase3MirageState();
    }

    private void WritePhase3VoidSync(BinaryWriter writer)
    {
        writer.Write(_p3VoidInitialized);
        writer.Write((byte)_p3VoidMode);
        writer.WriteVector2(_p3VoidArenaCenter);
        writer.Write(_p3VoidGlyphCharOffset);
        writer.Write((byte)_p3VoidAction);
        writer.Write(_p3VoidActionTick);
        writer.Write(_p3VoidActionDuration);
        writer.Write((byte)_p3VoidParryCount);
        writer.Write(_p3VoidTookHitInAttack1);
        writer.Write(FlawlessPhase3BlitzAchieved);
        writer.Write((byte)_p3IaijutsuStage);
        writer.Write((byte)_p3IaijutsuParryCount);
        writer.WriteVector2(_p3IaijutsuPlayerAnchor);
        writer.Write(_p3VulnTicksLeft);
        writer.Write(_p3VulnIsStunned);
        writer.WriteVector2(_p3VoidDashStart);
        writer.WriteVector2(_p3VoidDashEnd);
        writer.WriteVector2(_p3VoidLungeDir);
        WritePhase3MirageSync(writer);
    }

    private void ReadPhase3VoidSync(BinaryReader reader)
    {
        _p3VoidInitialized = reader.ReadBoolean();
        _p3VoidMode = (Phase3VoidMode)reader.ReadByte();
        _p3VoidArenaCenter = reader.ReadVector2();
        int netOffset = reader.ReadInt32();
        if (netOffset != _p3VoidGlyphCharOffset)
        {
            _p3VoidGlyphCharOffset = netOffset;
            _p3VoidGlyphShiftFlash = 1.0f;
        }
        Phase3VoidAction prevAction = _p3VoidAction;
        _p3VoidAction = (Phase3VoidAction)reader.ReadByte();
        _p3VoidActionTick = reader.ReadInt32();
        _p3VoidActionDuration = reader.ReadInt32();
        _p3VoidParryCount = reader.ReadByte();
        _p3VoidTookHitInAttack1 = reader.ReadBoolean();
        FlawlessPhase3BlitzAchieved = reader.ReadBoolean();
        _p3IaijutsuStage = (Phase3IaijutsuStage)reader.ReadByte();
        _p3IaijutsuParryCount = reader.ReadByte();
        _p3IaijutsuPlayerAnchor = reader.ReadVector2();
        _p3VulnTicksLeft = reader.ReadInt32();
        _p3VulnIsStunned = reader.ReadBoolean();
        _p3VoidDashStart = reader.ReadVector2();
        _p3VoidDashEnd = reader.ReadVector2();
        _p3VoidLungeDir = reader.ReadVector2();
        ReadPhase3MirageSync(reader);

        if (Main.netMode == NetmodeID.MultiplayerClient && _p3VoidAction != prevAction)
        {
            if (_p3VoidAction is Phase3VoidAction.HyperLungeStrike or Phase3VoidAction.PunishDashIntercept)
            {
                _p3VoidGlyphRedFlash = 1.0f;
                AddPhase3DashConstellation(_p3VoidDashStart, _p3VoidDashEnd, isLunge: true);
            }
            else if (_p3VoidAction == Phase3VoidAction.ChaoticFeintDash)
            {
                AddPhase3DashConstellation(_p3VoidDashStart, _p3VoidDashEnd, isLunge: false);
            }
        }
    }

    // =========================================================================
    // VFX HELPERS
    // =========================================================================
    private void TriggerPhase3GlyphDashPulse(bool isAttackingLunge)
    {
        _p3VoidGlyphCharOffset++;
        _p3VoidGlyphShiftFlash = 1.0f;
        if (isAttackingLunge)
            _p3VoidGlyphRedFlash = 1.0f;
    }

    private void AddPhase3VoidRing(Vector2 worldPos, float maxRadiusPx, byte kind, int maxAge = 18)
    {
        if (_p3VoidRingCount >= MaxPhase3VoidRings)
        {
            int oldest = 0;
            for (int i = 1; i < _p3VoidRingCount; i++)
                if (_p3VoidRings[i].Age > _p3VoidRings[oldest].Age) oldest = i;
            _p3VoidRings[oldest] = _p3VoidRings[--_p3VoidRingCount];
        }

        _p3VoidRings[_p3VoidRingCount++] = new Phase3VoidRing
        {
            WorldPos = worldPos,
            Age = 0,
            MaxAge = maxAge,
            MaxRadiusPx = maxRadiusPx,
            Kind = kind,
            Seed = Main.rand.NextFloat(100f)
        };
    }

    private void AddPhase3DashConstellation(Vector2 startWorld, Vector2 endWorld, bool isLunge)
    {
        if (Vector2.DistanceSquared(startWorld, endWorld) < 60f * 60f)
            return;

        if (_p3DashConstellCount >= MaxPhase3DashConstells)
        {
            int oldest = 0;
            for (int i = 1; i < _p3DashConstellCount; i++)
                if (_p3DashConstells[i].Age > _p3DashConstells[oldest].Age) oldest = i;
            _p3DashConstells[oldest] = _p3DashConstells[--_p3DashConstellCount];
        }

        _p3DashConstells[_p3DashConstellCount++] = new Phase3DashConstellation
        {
            StartWorld = startWorld,
            EndWorld = endWorld,
            Age = 0,
            MaxAge = isLunge ? Main.rand.Next(66, 84) : Main.rand.Next(44, 60),
            Seed = Main.rand.NextFloat(100f),
            IsLunge = isLunge
        };
    }

    // =========================================================================
    // PHASE 3 ENTRY & DEBUG MODES
    // =========================================================================
    internal void BeginPhase3Void(Player target, bool startAtIaijutsu = false)
    {
        ResetPhase3VoidState();
        ResetPhase2AbyssState(enteringPhase2: false);
        ResetPhase3TransitionState();
        ResetAttackTransientState();
        ClearTransientAttackProjectiles(includeWards: true);

        Vector2 rawCenter = (!Main.dedServ && Main.screenWidth > 64 && Main.screenHeight > 64)
            ? (Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f))
            : target.Center;

        float safeWorldPadX = (!Main.dedServ ? Main.screenWidth * 0.5f : 960f) + 700f;
        float safeWorldPadY = (!Main.dedServ ? Main.screenHeight * 0.5f : 540f) + 700f;
        if (Main.rightWorld - Main.leftWorld > safeWorldPadX * 2f)
            rawCenter.X = Math.Clamp(rawCenter.X, Main.leftWorld + safeWorldPadX, Main.rightWorld - safeWorldPadX);
        if (Main.bottomWorld - Main.topWorld > safeWorldPadY * 2f)
            rawCenter.Y = Math.Clamp(rawCenter.Y, Main.topWorld + safeWorldPadY, Main.bottomWorld - safeWorldPadY);

        _p3VoidArenaCenter = rawCenter;
        _p3VoidInitialized = true;
        _p3VoidBgFade = 1f;

        NPC.hide = false;
        NPC.velocity = Vector2.Zero;

        if (startAtIaijutsu)
            BeginPhase3Attack2Iaijutsu(target);
        else
            BeginPhase3Attack1HyperBlitz(target);

        NPC.netUpdate = true;
    }

    internal void BeginPhase3VoidAtMirage(Player target, bool startAtAct2Shells = false, int startShellWins = 0)
    {
        BeginPhase3Void(target, startAtIaijutsu: false);
        BeginPhase3Attack3Mirage(target, startAtAct2Shells, startShellWins);
    }

    private void BeginPhase3Attack1HyperBlitz(Player target)
    {
        _p3VoidMode = Phase3VoidMode.Attack1_HyperBlitz;
        _p3NextModeAfterVuln = Phase3VoidMode.Attack2_WhiteFlashIaijutsu;
        _p3VoidParryCount = 0;
        _p3VoidTookHitInAttack1 = false;
        _p3VoidCurrentLungeParried = false;
        _p3VoidFeintsSinceLastLunge = 0;
        _p3VoidHasLungedOnce = false;
        _p3VoidAction = Phase3VoidAction.None;
        _p3VoidActionTick = 0;
        _p3IaijutsuStage = Phase3IaijutsuStage.None;

        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        NPC.Center = ClampMinaToPhase3Screen(target.Center + new Vector2(360f, -140f));

        RollNextPhase3ChaoticBurst(target);
        NPC.netUpdate = true;
    }

    private void BeginPhase3Attack2Iaijutsu(Player target)
    {
        _p3VoidMode = Phase3VoidMode.Attack2_WhiteFlashIaijutsu;
        _p3NextModeAfterVuln = Phase3VoidMode.Attack3_MirageEclipse;
        _p3VoidAction = Phase3VoidAction.None;
        _p3IaijutsuParryCount = 0;
        _p3IaijutsuCornerParity = Main.rand.Next(4);
        _p3IaijutsuLastReactionMs = 0;
        _p3IaijutsuReactionPop = 0f;

        NPC.dontTakeDamage = true;
        NPC.damage = 0;

        SetupPhase3IaijutsuRound(target);
        NPC.netUpdate = true;
    }

    private void EnterPhase3VulnerableWindow(Player target, int durationTicks, bool isStunned)
    {
        _p3VoidMode = Phase3VoidMode.VulnerableWindow;
        _p3VoidAction = Phase3VoidAction.None;
        _p3IaijutsuStage = Phase3IaijutsuStage.None;
        _p3VulnDurationTicks = Math.Max(60, durationTicks);
        _p3VulnTicksLeft = _p3VulnDurationTicks;
        _p3VulnIsStunned = isStunned;

        NPC.dontTakeDamage = false;
        NPC.damage = 0;
        NPC.rotation = 0f;

        Vector2 knock = (NPC.Center - target.Center).SafeNormalize(-Vector2.UnitY);
        NPC.velocity = knock * (isStunned ? 14f : 6f);
        SetAnimState(isStunned ? MinaAnimState.Meditation : MinaAnimState.Hover, forceRestart: true);
        NPC.netUpdate = true;
    }

    // =========================================================================
    // ГЛАВНЫЙ ЦИКЛ 3-Й ФАЗЫ
    // =========================================================================
    private void RunPhase3StarlightCollapse(Player target)
    {
        if (!_p3VoidInitialized || _p3VoidArenaCenter == Vector2.Zero)
            BeginPhase3Void(target);

        _p3VoidBgFade = MathHelper.Lerp(_p3VoidBgFade, 1f, 0.14f);
        if (_p3VoidLocalHitCooldown > 0) _p3VoidLocalHitCooldown--;
        if (_p3VoidLocalGrazeCooldown > 0) _p3VoidLocalGrazeCooldown--;
        if (_p3VoidPunishCooldown > 0) _p3VoidPunishCooldown--;
        if (_p3VoidLungeFlash > 0f) _p3VoidLungeFlash = Math.Max(0f, _p3VoidLungeFlash - 0.14f);
        if (_p3VoidGlyphShiftFlash > 0f) _p3VoidGlyphShiftFlash = Math.Max(0f, _p3VoidGlyphShiftFlash - 0.11f);
        if (_p3VoidGlyphRedFlash > 0f) _p3VoidGlyphRedFlash = Math.Max(0f, _p3VoidGlyphRedFlash - 0.045f);
        if (_p3VoidParryPop01 > 0f) _p3VoidParryPop01 = Math.Max(0f, _p3VoidParryPop01 - 0.08f);
        if (_p3VoidFlickerBoost > 0f) _p3VoidFlickerBoost = Math.Max(0f, _p3VoidFlickerBoost - 0.16f);
        if (_p3IaijutsuReactionPop > 0f) _p3IaijutsuReactionPop = Math.Max(0f, _p3IaijutsuReactionPop - 0.011f);
        if (_p3IaijutsuFakeoutFlash > 0f) _p3IaijutsuFakeoutFlash = Math.Max(0f, _p3IaijutsuFakeoutFlash - 0.095f);

        for (int i = _p3DashConstellCount - 1; i >= 0; i--)
        {
            _p3DashConstells[i].Age++;
            if (_p3DashConstells[i].Age >= _p3DashConstells[i].MaxAge)
                _p3DashConstells[i] = _p3DashConstells[--_p3DashConstellCount];
        }

        for (int i = _p3VoidRingCount - 1; i >= 0; i--)
        {
            _p3VoidRings[i].Age++;
            if (_p3VoidRings[i].Age >= _p3VoidRings[i].MaxAge)
                _p3VoidRings[i] = _p3VoidRings[--_p3VoidRingCount];
        }

        switch (_p3VoidMode)
        {
            case Phase3VoidMode.Attack1_HyperBlitz:
                TickPhase3Attack1HyperBlitz(target);
                break;

            case Phase3VoidMode.Attack2_WhiteFlashIaijutsu:
                TickPhase3Attack2Iaijutsu(target);
                break;

            case Phase3VoidMode.Attack3_MirageEclipse:
                TickPhase3Attack3Mirage(target);
                break;

            case Phase3VoidMode.VulnerableWindow:
                TickPhase3VulnerableWindow(target);
                break;

            default:
                BeginPhase3Attack1HyperBlitz(target);
                break;
        }

        NPC.Center = ClampMinaToPhase3Screen(NPC.Center);
    }

    // =========================================================================
    // АТАКА 1: ХАОТИЧНЫЕ 2×-РЫВКИ + МИНИМУМ 2 ФИНТА МЕЖДУ УДАРАМИ + 10 ПАРИРОВАНИЙ!
    // =========================================================================
    private void TickPhase3Attack1HyperBlitz(Player target)
    {
        NPC.dontTakeDamage = true;
        NPC.damage = 0;

        if (_p3VoidAction == Phase3VoidAction.None)
            RollNextPhase3ChaoticBurst(target);

        _p3VoidActionTick++;

        switch (_p3VoidAction)
        {
            case Phase3VoidAction.ChaoticFeintDash:
                TickPhase3ChaoticFeintDash(target);
                break;

            case Phase3VoidAction.MovingCrossTelegraph:
                TickPhase3MovingCrossTelegraph(target);
                break;

            case Phase3VoidAction.HyperLungeStrike:
                TickPhase3HyperLungeStrike(target);
                break;

            case Phase3VoidAction.LungeSlideThrough:
                TickPhase3LungeSlideThrough(target);
                break;

            case Phase3VoidAction.PunishDashIntercept:
                TickPhase3PunishDashIntercept(target);
                break;
        }

        // Небольшой атмосферный фликер на весь экран во время стремительных рывков Мины!
        if (!Main.dedServ && _p3VoidFlickerBoost > 0.02f)
        {
            ScreenPostProcessSystem.RequestScreenFlicker(
                intensity: 0.30f * _p3VoidFlickerBoost,
                frequencyHz: 28.0f,
                exposureBoost: 0.16f,
                vignetteBias: 0.44f,
                tint: new Color(214, 198, 255)
            );
        }
    }

    /// <summary>
    /// Генерирует хаотичную серию рывков:
    /// СТРОГОЕ ОГРАНИЧЕНИЕ: Мина НЕ может повторить удар, пока не сделает МИНИМУМ 2 рывка после последнего удара!
    /// (Разброс от 2 до 9 рывков подряд перед каждым выпадом.)
    /// </summary>
    private void RollNextPhase3ChaoticBurst(Player target)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        float roll = Main.rand.NextFloat();
        int feints = roll switch
        {
            < 0.30f => Main.rand.Next(3, 5),  // 30%: 3–4 быстрых рывка -> выпад (минимум 3!)
            < 0.60f => Main.rand.Next(5, 7),  // 30%: 5–6 хаотичных рывков -> выпад
            < 0.82f => Main.rand.Next(7, 9),  // 22%: 7–8 быстрых рывков -> выпад
            _ => 9                            // 18%: 9 сумасшедших рывков подряд -> выпад!
        };

        int minRequired = _p3VoidHasLungedOnce
            ? Math.Max(0, Phase3VoidMinFeintsBetweenLunges - _p3VoidFeintsSinceLastLunge)
            : Phase3VoidMinFeintsBetweenLunges;
        _p3VoidFeintsQueued = Math.Max(minRequired, feints);

        StartNextPhase3FeintDash(target);
    }

    private void StartNextPhase3FeintDash(Player target)
    {
        _p3VoidFeintsQueued = Math.Max(0, _p3VoidFeintsQueued - 1);
        _p3VoidFeintsSinceLastLunge++;

        GetPhase3ScreenWorldBounds(screenMarginX: 64f, screenMarginY: 72f, out float minX, out float maxX, out float minY, out float maxY);
        Vector2 screenCenter = new((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
        float boundX = Math.Max(160f, (maxX - minX) * 0.5f);
        float boundY = Math.Max(110f, (maxY - minY) * 0.5f);

        int style = Main.rand.Next(4);
        if (style == _p3VoidLastFeintStyle)
            style = (style + 1 + Main.rand.Next(3)) % 4;
        _p3VoidLastFeintStyle = style;

        Vector2 dest = NPC.Center;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            switch (style)
            {
                case 0:
                {
                    float sideX = NPC.Center.X >= target.Center.X ? -1f : 1f;
                    dest = new Vector2(
                        screenCenter.X + sideX * Main.rand.NextFloat(boundX * 0.42f, boundX * 0.96f),
                        screenCenter.Y + Main.rand.NextFloat(-boundY * 0.88f, boundY * 0.88f)
                    );
                    break;
                }
                case 1:
                {
                    float ang = Main.rand.NextFloat(MathHelper.TwoPi);
                    dest = target.Center + ang.ToRotationVector2() * Main.rand.NextFloat(200f, 360f);
                    break;
                }
                case 2:
                {
                    float sx = Main.rand.NextBool() ? 1f : -1f;
                    float sy = Main.rand.NextBool() ? 1f : -1f;
                    dest = screenCenter + new Vector2(
                        sx * Main.rand.NextFloat(boundX * 0.55f, boundX * 0.98f),
                        sy * Main.rand.NextFloat(boundY * 0.45f, boundY * 0.96f)
                    );
                    break;
                }
                default:
                {
                    Vector2 toP = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
                    Vector2 perp = new(-toP.Y, toP.X);
                    float side = Main.rand.NextBool() ? 1f : -1f;
                    dest = target.Center + toP * Main.rand.NextFloat(160f, 290f) + perp * (side * Main.rand.NextFloat(130f, 230f));
                    break;
                }
            }

            dest = ClampMinaToPhase3Screen(dest);
            if (Vector2.DistanceSquared(dest, NPC.Center) >= 240f * 240f)
                break;
            style = (style + 1) % 4;
        }

        _p3VoidAction = Phase3VoidAction.ChaoticFeintDash;
        _p3VoidActionTick = 0;
        _p3VoidActionDuration = Main.rand.Next(4, 6);
        _p3VoidDashStart = NPC.Center;
        _p3VoidDashEnd = dest;
        Vector2 delta = _p3VoidDashEnd - _p3VoidDashStart;
        _p3VoidDashAngle = delta.LengthSquared() > 4f ? delta.ToRotation() : (target.Center - NPC.Center).ToRotation();
        _p3VoidFlickerBoost = 1.0f;

        NPC.spriteDirection = delta.X >= 0f ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.SnapDash, 1);

        TriggerPhase3GlyphDashPulse(isAttackingLunge: false);
        AddPhase3DashConstellation(_p3VoidDashStart, _p3VoidDashEnd, isLunge: false);
        AddPhase3VoidRing(_p3VoidDashStart, 82f, kind: 0, maxAge: 14);
        EmitPhase3FastFeintVfx(_p3VoidDashStart, _p3VoidDashAngle);
        NPC.netUpdate = true;
    }

    private void TickPhase3ChaoticFeintDash(Player target)
    {
        _p3VoidFlickerBoost = 1.0f;
        float t = Math.Clamp(_p3VoidActionTick / (float)Math.Max(1, _p3VoidActionDuration), 0f, 1f);
        float prevT = Math.Clamp((_p3VoidActionTick - 1) / (float)Math.Max(1, _p3VoidActionDuration), 0f, 1f);
        float ease = 1f - MathF.Pow(1f - t, 3.6f);
        float prevEase = 1f - MathF.Pow(1f - prevT, 3.6f);

        Vector2 prevPos = Vector2.Lerp(_p3VoidDashStart, _p3VoidDashEnd, prevEase);
        Vector2 nextPos = Vector2.Lerp(_p3VoidDashStart, _p3VoidDashEnd, ease);
        NPC.Center = ClampMinaToPhase3Screen(nextPos);
        NPC.velocity = NPC.Center - prevPos;

        MovingNeedles(prevPos, NPC.Center, false);
        if (!Main.dedServ && t < 0.75f)
            MinaRupture.Trace(_p3VoidDashStart, NPC.Center, false);

        SetAnimFrameDirect(MinaAnimState.SnapDash, t < 0.35f ? 1 : (t < 0.80f ? 2 : 3));
        float tilt = NPC.spriteDirection == 1 ? _p3VoidDashAngle : MathHelper.WrapAngle(_p3VoidDashAngle - MathHelper.Pi);
        NPC.rotation = MathHelper.Clamp(tilt * 0.30f, -0.34f, 0.34f) * (1f - t * 0.5f);

        if (_p3VoidActionTick >= _p3VoidActionDuration)
        {
            ResonantNeedlePath(_p3VoidDashStart, NPC.Center, false);
            NPC.rotation = 0f;

            if (_p3VoidFeintsQueued > 0 || (_p3VoidHasLungedOnce && _p3VoidFeintsSinceLastLunge < Phase3VoidMinFeintsBetweenLunges))
                StartNextPhase3FeintDash(target);
            else
                StartPhase3MovingCrossTelegraph(target);
        }
    }

    private void StartPhase3MovingCrossTelegraph(Player target)
    {
        // Жёсткая страховка правила: НИКОГДА не повторять удар, пока не прошло минимум 2 рывка!
        if (_p3VoidHasLungedOnce && _p3VoidFeintsSinceLastLunge < Phase3VoidMinFeintsBetweenLunges)
        {
            StartNextPhase3FeintDash(target);
            return;
        }

        _p3VoidAction = Phase3VoidAction.MovingCrossTelegraph;
        _p3VoidActionTick = 0;
        _p3VoidActionDuration = Phase3VoidCrossTelegraphTicks; // 17 тиков = ~283 мс!
        _p3VoidCurrentLungeParried = false;
        _p3VoidCrossStartPos = NPC.Center;

        Vector2 toPlayer = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
        Vector2 perp = new(-toPlayer.Y, toPlayer.X);
        float flankSide = Main.rand.NextBool() ? 1f : -1f;

        Vector2 desiredPoint = target.Center - toPlayer * Main.rand.NextFloat(260f, 390f) + perp * (flankSide * Main.rand.NextFloat(220f, 340f));
        desiredPoint = ClampMinaToPhase3Screen(desiredPoint);

        Vector2 travel = desiredPoint - NPC.Center;
        if (travel.Length() < 180f)
        {
            Vector2 fallbackDir = perp * flankSide;
            desiredPoint = ClampMinaToPhase3Screen(NPC.Center + fallbackDir * 310f);
            travel = desiredPoint - NPC.Center;
            if (travel.Length() < 120f)
            {
                GetPhase3ScreenWorldBounds(120f, 120f, out float minX, out float maxX, out float minY, out float maxY);
                desiredPoint = new Vector2(Main.rand.NextFloat(minX, maxX), Main.rand.NextFloat(minY, maxY));
                travel = desiredPoint - NPC.Center;
            }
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
                Volume = 1.0f,
                Pitch = 0.74f,
                PitchVariance = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, NPC.Center);
            SoundEngine.PlaySound(SoundID.Item29 with
            {
                Volume = 0.85f,
                Pitch = 0.48f,
                PitchVariance = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, NPC.Center);
        }

        NPC.netUpdate = true;
    }

    private void TickPhase3MovingCrossTelegraph(Player target)
    {
        float u = Math.Clamp(_p3VoidActionTick / (float)Phase3VoidCrossTelegraphTicks, 0f, 1f);
        Vector2 prevPos = NPC.Center;

        float curveEnv = MathF.Sin(u * MathHelper.Pi);
        Vector2 stepVel = _p3VoidCrossMoveVel + _p3VoidCrossCurveAccel * (curveEnv * 4.5f);
        NPC.Center = ClampMinaToPhase3Screen(NPC.Center + stepVel);
        NPC.velocity = NPC.Center - prevPos;

        if (_p3VoidActionTick <= Phase3VoidCrossTelegraphTicks - Phase3VoidCrossLockLastTicks)
        {
            Vector2 lead = Vector2.Clamp(target.velocity * 3.5f, new Vector2(-64f), new Vector2(64f));
            _p3VoidLockedTargetWorld = ClampMinaToPhase3Screen(target.Center + lead);
        }
        _p3VoidLungeDir = (_p3VoidLockedTargetWorld - NPC.Center).SafeNormalize(_p3VoidLungeDir);

        NPC.spriteDirection = _p3VoidLungeDir.X >= 0f ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.PalmStrike, u < 0.60f ? 0 : 1);
        NPC.rotation = MathHelper.Clamp(NPC.velocity.X * 0.012f, -0.26f, 0.26f);

        if (_p3VoidActionTick % 2 == 0)
            MovingNeedles(prevPos, NPC.Center, true);

        // РЕЗКИЙ 2-ТИКОВЫЙ BW ПЕРЕД САМИМ ВЫПАДОМ (ровно последние 2 тика телеграфа!)
        if (!Main.dedServ && _p3VoidActionTick >= Phase3VoidCrossTelegraphTicks - 1)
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

        if (_p3VoidActionTick >= Phase3VoidCrossTelegraphTicks)
            StartPhase3HyperLungeStrike(target);
    }

    private void StartPhase3HyperLungeStrike(Player target)
    {
        _p3VoidAction = Phase3VoidAction.HyperLungeStrike;
        _p3VoidActionTick = 0;
        _p3VoidActionDuration = Phase3VoidLungeTicks;
        _p3VoidLungeHitDealt = false;
        _p3VoidHasLungedOnce = true;
        _p3VoidFeintsSinceLastLunge = 0; // Сбрасываем счётчик: следующий удар возможен только после >= 2 рывков!

        Vector2 start = ClampMinaToPhase3Screen(NPC.Center);
        NPC.Center = start;

        Vector2 toLocked = _p3VoidLockedTargetWorld - start;
        _p3VoidLungeDir = toLocked.LengthSquared() > 16f
            ? Vector2.Normalize(toLocked)
            : (target.Center - start).SafeNormalize(Vector2.UnitX);

        float distToTarget = Math.Max(Vector2.Distance(start, _p3VoidLockedTargetWorld), Vector2.Distance(start, target.Center));
        float totalDist = Math.Clamp(distToTarget + 320f, 340f, 1360f);
        Vector2 clampedEnd = ClipRayToPhase3Screen(start, _p3VoidLungeDir, totalDist);
        if (Vector2.DistanceSquared(start, clampedEnd) < 90f * 90f)
            clampedEnd = ClampMinaToPhase3Screen(_p3VoidLockedTargetWorld);

        _p3VoidDashStart = start;
        _p3VoidDashEnd = clampedEnd;
        _p3VoidLastLungeStart = start;
        _p3VoidLastLungeEnd = clampedEnd;
        _p3VoidLungeFlash = 1.0f;
        _p3VoidDashAngle = (_p3VoidDashEnd - _p3VoidDashStart).LengthSquared() > 4f
            ? (_p3VoidDashEnd - _p3VoidDashStart).ToRotation()
            : _p3VoidLungeDir.ToRotation();

        NPC.spriteDirection = _p3VoidLungeDir.X >= 0f ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.PalmStrike, 2);

        TriggerPhase3GlyphDashPulse(isAttackingLunge: true);
        AddPhase3DashConstellation(_p3VoidDashStart, _p3VoidDashEnd, isLunge: true);
        AddPhase3VoidRing(start, 145f, kind: 2, maxAge: 16);
        EmitPhase3LungeVfx(start, _p3VoidDashAngle);
        NPC.netUpdate = true;
    }

    private void TickPhase3HyperLungeStrike(Player target)
    {
        float u = Math.Clamp(_p3VoidActionTick / (float)Math.Max(1, _p3VoidActionDuration), 0f, 1f);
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

        if (!_p3VoidLungeHitDealt && !_p3VoidCurrentLungeParried && !Main.dedServ && Main.LocalPlayer is { active: true, dead: false } lp)
        {
            float cp = 0f;
            bool hit = Collision.CheckAABBvLineCollision(lp.position, lp.Size, prevPos, NPC.Center, Phase3VoidLungeHalfWidthPx * 2f, ref cp)
                || Vector2.DistanceSquared(lp.Center, NPC.Center) <= 44f * 44f;

            if (hit)
            {
                bool isDashing = lp.GetModPlayer<VectorOfPerditionPlayer>().IsDashing || lp.dashDelay < 0 || lp.eocDash > 0;
                if (isDashing)
                {
                    _p3VoidLungeHitDealt = true;
                    RegisterPhase3Attack1Parry(lp);
                }
                else if (_p3VoidLocalHitCooldown <= 0 && !lp.creativeGodMode)
                {
                    _p3VoidLungeHitDealt = true;
                    _p3VoidLocalHitCooldown = 26;
                    _p3VoidTookHitInAttack1 = true;

                    int damage = Math.Max(32, (int)(Balance.BasePalmStrikeDamage * 0.58f));
                    int hitDir = _p3VoidLungeDir.X >= 0f ? 1 : -1;
                    double dealt = lp.Hurt(PlayerDeathReason.ByNPC(NPC.whoAmI), damage, hitDir, dodgeable: true);
                    if (dealt > 0)
                    {
                        lp.GetModPlayer<FlawlessAdvancePlayer>().BreakOnPalmHit();
                        TriggerThroughPierceEruption(lp, _p3VoidLungeDir, confirmedDashHit: true);
                        ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 24, 56), 0.24f, 1, 10, lp.Center);
                        PulseCamera(lp.Center, _p3VoidLungeDir, 18f, 18f, 14);
                    }
                }
            }
        }

        if (_p3VoidMode != Phase3VoidMode.Attack1_HyperBlitz)
            return;

        if (_p3VoidActionTick >= _p3VoidActionDuration)
        {
            ResonantNeedlePath(_p3VoidDashStart, NPC.Center, true);
            _p3VoidAction = Phase3VoidAction.LungeSlideThrough;
            _p3VoidActionTick = 0;
            _p3VoidActionDuration = Phase3VoidLungeSlideTicks;
            NPC.velocity = _p3VoidLungeDir * 24f;
            SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);
        }
    }

    private void TickPhase3LungeSlideThrough(Player target)
    {
        NPC.velocity *= 0.84f;
        NPC.Center = ClampMinaToPhase3Screen(NPC.Center + NPC.velocity);
        NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.35f);
        SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);

        if (_p3VoidActionTick >= _p3VoidActionDuration)
        {
            NPC.rotation = 0f;
            RollNextPhase3ChaoticBurst(target);
        }
    }

    private void RegisterPhase3Attack1Parry(Player player)
    {
        if (_p3VoidCurrentLungeParried || _p3VoidMode != Phase3VoidMode.Attack1_HyperBlitz)
            return;

        _p3VoidCurrentLungeParried = true;
        _p3VoidParryCount = Math.Min(Phase3Attack1ParryTarget, _p3VoidParryCount + 1);
        _p3VoidParryPop01 = 1.0f;

        bool reachedTen = _p3VoidParryCount >= Phase3Attack1ParryTarget;

        if (!Main.dedServ)
        {
            float pitchClimb = MathHelper.Lerp(0.18f, 0.82f, _p3VoidParryCount / (float)Phase3Attack1ParryTarget);
            SoundEngine.PlaySound(SoundID.Item37 with { Volume = 1.0f, Pitch = pitchClimb }, player.Center);
            SoundEngine.PlaySound(SoundID.Tink with { Volume = 0.96f, Pitch = pitchClimb + 0.16f }, player.Center);

            AddPhase3VoidRing(player.Center, reachedTen ? 240f : 120f, kind: (byte)(reachedTen ? 3 : 1), maxAge: reachedTen ? 26 : 16);
            PulseCamera(player.Center, (player.Center - NPC.Center).SafeNormalize(Vector2.UnitX), reachedTen ? 22f : 13f, 20f, reachedTen ? 22 : 10);
            ScreenPostProcessSystem.RequestFocusWarp(player.Center, reachedTen ? 1.0f : 0.65f, powerScale: 0.18f, maxRadius: 0.52f);
            EffectDrawing.SpawnParallaxNeedleWave(player.Center, reachedTen ? 48 : 22, 10f, reachedTen ? 46f : 30f,
                _p3VoidTookHitInAttack1 ? new Color(92, 236, 255) : new Color(255, 224, 128), Color.White, lengthScale: reachedTen ? 1.55f : 1.15f);
        }

        if (reachedTen)
            CompletePhase3Attack1(player);
        else
            NPC.netUpdate = true;
    }

    private void CompletePhase3Attack1(Player player)
    {
        bool flawless = !_p3VoidTookHitInAttack1;

        if (flawless)
        {
            FlawlessPhase3BlitzAchieved = true;
            player.GetModPlayer<MinaPhase3ScreenLockPlayer>().UnlockedPhase3BlitzFlawlessFlag = true;
            BroadcastLine("Ten parries without a scratch...? Tch—impressive. Take your opening!", Visuals.Palette.AmuletGold);
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.15f, Pitch = -0.18f }, NPC.Center);
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.08f, Pitch = 0.16f }, NPC.Center);
            ScreenPostProcessSystem.TriggerImpactFrame(NPC.Center, ticks: 4, withDesaturate: false);
            ScreenPostProcessSystem.TriggerBlackFlash(NPC.Center, angle: -0.35f, intensity: 0.95f, durationTicks: 16);
            ScreenPostProcessSystem.TriggerPixelSort(NPC.Center, 1.05f, 0f, 0.14f, 0.28f, 0.18f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(
                flawless ? new Color(255, 224, 132) : new Color(118, 232, 255),
                flawless ? 0.42f : 0.26f, 1, 16, NPC.Center
            );
            AddPhase3VoidRing(NPC.Center, 280f, kind: 3, maxAge: 28);
        }

        EnterPhase3VulnerableWindow(
            player,
            durationTicks: flawless ? Phase3Attack1FlawlessStunTicks : Phase3Attack1NormalVulnTicks,
            isStunned: flawless
        );
    }

    // =========================================================================
    // АТАКА 2: БЕЛАЯ ВСПЫШКА / ДУЭЛЬ 190 мс (4 ПАРИРОВАНИЯ -> 3с СТАН!)
    // =========================================================================
    private void SetupPhase3IaijutsuRound(Player target)
    {
        _p3IaijutsuStage = Phase3IaijutsuStage.Waiting;
        _p3IaijutsuStageTick = 0;
        _p3IaijutsuRoundGraceTicks = 18;
        _p3IaijutsuVisualShown = false;
        _p3IaijutsuVisualFlashStamp = 0;
        _p3IaijutsuFakeoutFlash = 0f;
        _p3IaijutsuFakeoutRecentTicks = 0;

        // Обычный случайный таймер белого экрана: от 1.0 до 5.0 секунд (60..300 тиков)!
        _p3IaijutsuWaitDurationTicks = Main.rand.Next(60, 301);

        // НА 3-М ПАРИРОВАНИИ (`_p3IaijutsuParryCount == 2`): ОБМАНКА!
        // Сначала глифы на мгновенье резко белеют, и ТОЛЬКО ПОТОМ запускается обычный 1..5с таймер белого экрана!
        if (_p3IaijutsuParryCount == 2)
        {
            _p3IaijutsuFakeoutArmed = true;
            _p3IaijutsuFakeoutDelayTicks = Main.rand.Next(55, 130); // ~0.9..2.15 с до обманки глифами
        }
        else
        {
            _p3IaijutsuFakeoutArmed = false;
            _p3IaijutsuFakeoutDelayTicks = 0;
        }

        // Размещаем игрока и Мину в противоположных углах экрана с аккуратным отступом!
        float insetX = (!Main.dedServ && Main.screenWidth > 100) ? (Main.screenWidth * 0.19f) : 340f;
        float insetY = (!Main.dedServ && Main.screenHeight > 100) ? (Main.screenHeight * 0.22f) : 220f;
        GetPhase3ScreenWorldBounds(insetX, insetY, out float minX, out float maxX, out float minY, out float maxY);

        int corner = (_p3IaijutsuCornerParity++) & 3;
        Vector2 pPos = corner switch
        {
            0 => new Vector2(minX, maxY),
            1 => new Vector2(maxX, maxY),
            2 => new Vector2(minX, minY),
            _ => new Vector2(maxX, minY)
        };
        Vector2 mPos = corner switch
        {
            0 => new Vector2(maxX, minY),
            1 => new Vector2(minX, minY),
            2 => new Vector2(maxX, maxY),
            _ => new Vector2(minX, maxY)
        };

        _p3IaijutsuPlayerAnchor = pPos;
        _p3IaijutsuMinaAnchor = mPos;

        NPC.Center = mPos;
        NPC.oldPosition = NPC.position;
        NPC.velocity = Vector2.Zero;
        NPC.rotation = 0f;
        NPC.spriteDirection = pPos.X >= mPos.X ? 1 : -1;
        // Зацикленная Idle (Hover) анимация вместо застывшей позы рывка!
        SetAnimState(MinaAnimState.Hover, forceRestart: true);

        if (target.active && !target.dead)
        {
            target.Center = pPos;
            target.oldPosition = target.position;
            target.velocity = Vector2.Zero;
            if (target.dashDelay > 0) target.dashDelay = 0;
            target.GetModPlayer<MinaAntiCheesePlayer>().SyncRelocatedPosition(pPos);
        }

        if (!Main.dedServ)
        {
            AddPhase3VoidRing(mPos, 110f, kind: 0, maxAge: 16);
            AddPhase3VoidRing(pPos, 90f, kind: 0, maxAge: 16);
            SoundEngine.PlaySound(SoundID.Item15 with { Volume = 0.65f, Pitch = -0.35f }, mPos);
        }

        NPC.netUpdate = true;
    }

    private void TickPhase3Attack2Iaijutsu(Player target)
    {
        NPC.dontTakeDamage = true;
        NPC.damage = 0;
        _p3IaijutsuStageTick++;

        switch (_p3IaijutsuStage)
        {
            case Phase3IaijutsuStage.Waiting:
            {
                if (_p3IaijutsuRoundGraceTicks > 0) _p3IaijutsuRoundGraceTicks--;
                if (_p3IaijutsuFakeoutRecentTicks > 0) _p3IaijutsuFakeoutRecentTicks--;

                // Живая зацикленная Idle (Hover) анимация + лёгкое плавное парение в углу!
                float idleBob = MathF.Sin(Main.GlobalTimeWrappedHourly * 3.4f) * 8f;
                NPC.Center = _p3IaijutsuMinaAnchor + new Vector2(0f, idleBob);
                NPC.velocity = Vector2.Zero;
                NPC.rotation = 0f;
                NPC.spriteDirection = _p3IaijutsuPlayerAnchor.X >= NPC.Center.X ? 1 : -1;
                SetAnimState(MinaAnimState.Hover);

                if (_p3IaijutsuFakeoutArmed)
                {
                    if (_p3IaijutsuStageTick >= _p3IaijutsuFakeoutDelayTicks)
                    {
                        // ОБМАНКА НА 3-М ПАРИРОВАНИИ! Глифы на мгновенье белеют, затем стартует обычный 1..5с таймер!
                        _p3IaijutsuFakeoutArmed = false;
                        _p3IaijutsuStageTick = 0;
                        _p3IaijutsuFakeoutFlash = 1.0f;
                        _p3IaijutsuFakeoutRecentTicks = 36;
                        TriggerPhase3GlyphDashPulse(isAttackingLunge: false);

                        if (!Main.dedServ)
                        {
                            SoundEngine.PlaySound(SoundID.Tink with
                            {
                                Volume = 0.48f,
                                Pitch = 1.12f,
                                PitchVariance = 0f,
                                MaxInstances = 1,
                                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
                            }, target.Center);
                        }
                    }
                }
                else if (_p3IaijutsuStageTick >= _p3IaijutsuWaitDurationTicks)
                {
                    TriggerPhase3IaijutsuWhiteFlash(target);
                }
                break;
            }

            case Phase3IaijutsuStage.WhiteFlash:
            {
                // На экране чисто-БЕЛЫЙ фон, а глифы, игрок, Мина и эффекты — ЧЁРНЫЕ!
                if (!Main.dedServ)
                {
                    ScreenPostProcessSystem.RequestSustainedDuotone(
                        bgColor: Color.White,
                        fgColor: Color.Black,
                        intensity: 1.0f,
                        shadowFloor: 0.06f,
                        highlightCeil: 0.32f,
                        edgeAccent: 0.55f,
                        snapIn: true
                    );
                }

                NPC.Center = _p3IaijutsuMinaAnchor;
                NPC.velocity = Vector2.Zero;
                SetAnimFrameDirect(MinaAnimState.PalmStrike, 1);

                // Провал проверяем после реальной отрисовки белого кадра:
                // пока округлённое время <= 232 мс — окно открыто (победа на тике ~232 мс), всё что > 232 мс — проигрыш!
                bool timedOut = _p3IaijutsuVisualShown
                    ? ((int)Math.Round(GetPhase3IaijutsuElapsedMs()) > Phase3IaijutsuReactionWindowMs)
                    : (_p3IaijutsuStageTick >= Phase3IaijutsuServerFallbackTicks);

                if (timedOut || _p3IaijutsuStageTick >= Phase3IaijutsuServerFallbackTicks)
                    TriggerPhase3IaijutsuFail(target, wasEarlyFalseStart: false);
                break;
            }

            case Phase3IaijutsuStage.ParryClash:
            {
                if (!Main.dedServ && _p3IaijutsuStageTick <= 8)
                {
                    ScreenPostProcessSystem.RequestSustainedDuotone(
                        bgColor: Color.White,
                        fgColor: Color.Black,
                        intensity: 1.0f,
                        shadowFloor: 0.06f,
                        highlightCeil: 0.32f,
                        edgeAccent: 0.55f,
                        snapIn: true
                    );
                }

                float u = Math.Clamp(_p3IaijutsuStageTick / 5f, 0f, 1f);
                Vector2 prev = NPC.Center;
                NPC.Center = ClampMinaToPhase3Screen(Vector2.Lerp(_p3VoidDashStart, _p3VoidDashEnd, MathF.Pow(u, 0.72f)));
                NPC.velocity = NPC.Center - prev;
                SetAnimFrameDirect(MinaAnimState.PalmStrike, u < 0.7f ? 2 : 3);

                if (_p3IaijutsuStageTick >= Phase3IaijutsuClashHoldTicks)
                {
                    if (_p3IaijutsuParryCount >= Phase3IaijutsuParryTarget)
                    {
                        BroadcastLine("Four clean draws... alright, you've earned this.", Visuals.Palette.AmuletGold);
                        EnterPhase3VulnerableWindow(target, durationTicks: Phase3IaijutsuStunTicks, isStunned: true);
                    }
                    else
                    {
                        SetupPhase3IaijutsuRound(target);
                    }
                }
                break;
            }

            case Phase3IaijutsuStage.FailBlackRed:
            {
                if (!Main.dedServ && _p3IaijutsuStageTick <= Phase3IaijutsuFailHoldTicks - 4)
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

                float u = Math.Clamp(_p3IaijutsuStageTick / 4f, 0f, 1f);
                Vector2 prev = NPC.Center;
                NPC.Center = ClampMinaToPhase3Screen(Vector2.Lerp(_p3VoidDashStart, _p3VoidDashEnd, MathF.Pow(u, 0.72f)));
                NPC.velocity = NPC.Center - prev;
                SetAnimFrameDirect(MinaAnimState.PalmStrike, u < 0.7f ? 2 : 3);

                if (_p3IaijutsuStageTick >= Phase3IaijutsuFailHoldTicks)
                    SetupPhase3IaijutsuRound(target);
                break;
            }
        }
    }

    private void TriggerPhase3IaijutsuWhiteFlash(Player target)
    {
        _p3IaijutsuStage = Phase3IaijutsuStage.WhiteFlash;
        _p3IaijutsuStageTick = 0;
        // Секундомер запустится ровно на 1-м кадре РЕАЛЬНОЙ отрисовки белого экрана в DrawPhase3VoidBackgroundLayer!
        _p3IaijutsuVisualShown = false;
        _p3IaijutsuVisualFlashStamp = 0;
        _p3IaijutsuFakeoutFlash = 0f;
        TriggerPhase3GlyphDashPulse(isAttackingLunge: false);

        if (!Main.dedServ)
        {
            ScreenPostProcessSystem.RequestSustainedDuotone(
                bgColor: Color.White,
                fgColor: Color.Black,
                intensity: 1.0f,
                shadowFloor: 0.06f,
                highlightCeil: 0.32f,
                edgeAccent: 0.55f,
                snapIn: true
            );
            AddPhase3VoidRing(NPC.Center, 220f, kind: 3, maxAge: 14);
            SoundEngine.PlaySound(SoundID.Tink with
            {
                Volume = 1.15f,
                Pitch = 0.96f,
                PitchVariance = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, target.Center);
            SoundEngine.PlaySound(SoundID.Item29 with
            {
                Volume = 0.95f,
                Pitch = 0.72f,
                PitchVariance = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, target.Center);
        }

        NPC.netUpdate = true;
    }

    private double GetPhase3IaijutsuElapsedMs()
    {
        if (!_p3IaijutsuVisualShown || _p3IaijutsuVisualFlashStamp == 0)
            return 0.0;

        double rawMs = (Stopwatch.GetTimestamp() - _p3IaijutsuVisualFlashStamp) * 1000.0 / Stopwatch.Frequency;
        return Math.Max(1.0, rawMs - Phase3IaijutsuPresentCompMs);
    }

    private void ResolvePhase3IaijutsuPress(Player player)
    {
        double reactionMs = GetPhase3IaijutsuElapsedMs();
        int roundedMs = Math.Clamp((int)Math.Round(reactionMs), 1, 999);

        // Строгая граница на 60 FPS: <= 232 мс = ПАРИРОВАНИЕ, >= 233 мс = LATE!
        if (roundedMs <= Phase3IaijutsuReactionWindowMs)
            TriggerPhase3IaijutsuParrySuccess(player, roundedMs);
        else
            TriggerPhase3IaijutsuFail(player, wasEarlyFalseStart: false, lateReactionMs: roundedMs);
    }

    private void TriggerPhase3IaijutsuParrySuccess(Player player, int roundedMs)
    {
        _p3IaijutsuStage = Phase3IaijutsuStage.ParryClash;
        player.GetModPlayer<MinaPhase3ScreenLockPlayer>().GrantVirtualDashParryProtection(24);
        _p3IaijutsuStageTick = 0;
        _p3IaijutsuParryCount = Math.Min(Phase3IaijutsuParryTarget, _p3IaijutsuParryCount + 1);
        _p3VoidParryPop01 = 1.0f;

        roundedMs = Math.Clamp(roundedMs, 1, Phase3IaijutsuReactionWindowMs);
        bool isFast = roundedMs < Phase3IaijutsuFastCommentMs;
        _p3IaijutsuLastReactionMs = roundedMs;
        _p3IaijutsuReactionPop = 1.0f;
        _p3IaijutsuReactionKind = (byte)(isFast ? 2 : 1);
        _p3IaijutsuAwaitingLateSample = false;

        if (isFast)
        {
            string line = (_p3IaijutsuFastLineIndex++ % 3) switch
            {
                0 => $"Under {Phase3IaijutsuFastCommentMs}ms ({roundedMs}ms)? You moved before your eyes even caught the flash.",
                1 => $"{roundedMs}ms... Fast. Almost too fast for a mortal.",
                _ => $"Pure instinct at {roundedMs}ms—don't get cocky!"
            };
            BroadcastLine(line, Visuals.Palette.AmuletGold);
        }

        Vector2 start = _p3IaijutsuMinaAnchor;
        Vector2 dir = (_p3IaijutsuPlayerAnchor - start).SafeNormalize(Vector2.UnitX);
        float dist = Vector2.Distance(start, _p3IaijutsuPlayerAnchor);
        Vector2 end = ClipRayToPhase3Screen(start, dir, dist + 280f);

        _p3VoidDashStart = start;
        _p3VoidDashEnd = end;
        _p3VoidLastLungeStart = start;
        _p3VoidLastLungeEnd = end;
        _p3VoidLungeFlash = 1.0f;
        _p3VoidLungeDir = dir;
        _p3VoidDashAngle = dir.ToRotation();

        TriggerPhase3GlyphDashPulse(isAttackingLunge: false);
        AddPhase3DashConstellation(start, end, isLunge: false);

        Vector2 clashMid = Vector2.Lerp(start, _p3IaijutsuPlayerAnchor, 0.72f);
        if (!Main.dedServ)
        {
            AddPhase3VoidRing(clashMid, 240f, kind: 3, maxAge: 22);
            AddPhase3VoidRing(player.Center, 150f, kind: 1, maxAge: 18);
            SoundEngine.PlaySound(SoundID.Item37 with { Volume = 1.12f, Pitch = 0.35f + 0.14f * _p3IaijutsuParryCount }, clashMid);
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.92f, Pitch = 0.32f }, clashMid);
            PulseCamera(clashMid, dir, 20f, 22f, 16);
            ScreenPostProcessSystem.TriggerImpactFrame(clashMid, ticks: 3, withDesaturate: false);
            ScreenPostProcessSystem.TriggerBlackFlash(clashMid, angle: _p3VoidDashAngle, intensity: 0.96f, durationTicks: 14);
            ScreenPostProcessSystem.TriggerPixelSort(clashMid, 0.90f, _p3VoidDashAngle, 0.14f, 0.24f, 0.20f);
            EffectDrawing.SpawnParallaxNeedleWave(clashMid, 44, 12f, 48f,
                new Color(255, 224, 132), Color.White, lengthScale: 1.50f);
        }

        NPC.netUpdate = true;
    }

    private void TriggerPhase3IaijutsuFail(Player player, bool wasEarlyFalseStart, double? lateReactionMs = null)
    {
        bool fellForFakeout = wasEarlyFalseStart && (_p3IaijutsuFakeoutFlash > 0.04f || _p3IaijutsuFakeoutRecentTicks > 0);
        _p3IaijutsuStage = Phase3IaijutsuStage.FailBlackRed;
        _p3IaijutsuStageTick = 0;
        _p3IaijutsuFakeoutFlash = 0f;

        if (wasEarlyFalseStart)
        {
            _p3IaijutsuLastReactionMs = 0;
            _p3IaijutsuReactionKind = (byte)(fellForFakeout ? 6 : 5);
            _p3IaijutsuReactionPop = 1.0f;
            _p3IaijutsuAwaitingLateSample = false;
        }
        else if (lateReactionMs.HasValue)
        {
            _p3IaijutsuLastReactionMs = Math.Clamp((int)Math.Round(lateReactionMs.Value), Phase3IaijutsuReactionWindowMs + 1, 999);
            _p3IaijutsuReactionKind = 3; // Точное `LATE XXX ms`!
            _p3IaijutsuReactionPop = 1.0f;
            _p3IaijutsuAwaitingLateSample = false;
        }
        else
        {
            // Таймер 190 мс истёк: показываем `LATE >190 ms`, и если игрок нажмёт дэш чуть позже — сразу обновим до точных `LATE XXX ms`!
            _p3IaijutsuLastReactionMs = Phase3IaijutsuReactionWindowMs + 1;
            _p3IaijutsuReactionKind = 4;
            _p3IaijutsuReactionPop = 1.0f;
            _p3IaijutsuAwaitingLateSample = true;
        }

        Vector2 start = _p3IaijutsuMinaAnchor;
        Vector2 dir = (player.Center - start).SafeNormalize(Vector2.UnitX);
        float dist = Vector2.Distance(start, player.Center);
        Vector2 end = ClipRayToPhase3Screen(start, dir, dist + 240f);

        _p3VoidDashStart = start;
        _p3VoidDashEnd = end;
        _p3VoidLastLungeStart = start;
        _p3VoidLastLungeEnd = end;
        _p3VoidLungeFlash = 1.0f;
        _p3VoidLungeDir = dir;
        _p3VoidDashAngle = dir.ToRotation();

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
            EffectDrawing.SpawnParallaxNeedleWave(player.Center, 46, 12f, 48f,
                new Color(255, 20, 52), Color.White, lengthScale: 1.55f);
        }

        if (fellForFakeout)
            BroadcastLine("Fell for it! Wait for the white background!", Visuals.Palette.AmuletRuby);
        else if (wasEarlyFalseStart)
            BroadcastLine("Too early!", Visuals.Palette.AmuletRuby);

        NPC.netUpdate = true;
    }

    // =========================================================================
    // ОКНО УЯЗВИМОСТИ / СТАН (4с после Атаки 1, 3с после Атаки 2)
    // =========================================================================
    private void TickPhase3VulnerableWindow(Player target)
    {
        NPC.dontTakeDamage = false;
        NPC.damage = 0;

        if (_p3VulnIsStunned)
        {
            NPC.velocity *= 0.88f;
            NPC.Center = ClampMinaToPhase3Screen(NPC.Center + NPC.velocity);
            NPC.rotation = MathF.Sin(Main.GlobalTimeWrappedHourly * 14f) * 0.06f;
            SetAnimState(MinaAnimState.Meditation);
        }
        else
        {
            // Мягкое парение в пределах экрана, пока босс открыт для урона
            Vector2 hoverGoal = ClampMinaToPhase3Screen(_p3VoidArenaCenter + new Vector2(MathF.Sin(Main.GlobalTimeWrappedHourly * 1.4f) * 210f, -95f + MathF.Cos(Main.GlobalTimeWrappedHourly * 1.9f) * 65f));
            Vector2 toHover = (hoverGoal - NPC.Center) * 0.08f;
            NPC.velocity = Vector2.Lerp(NPC.velocity, toHover, 0.14f);
            NPC.Center = ClampMinaToPhase3Screen(NPC.Center + NPC.velocity);
            NPC.rotation = MathHelper.Lerp(NPC.rotation, 0f, 0.15f);
            SetAnimState(MinaAnimState.Hover);
        }

        if (--_p3VulnTicksLeft <= 0)
        {
            if (_p3NextModeAfterVuln == Phase3VoidMode.Attack2_WhiteFlashIaijutsu)
                BeginPhase3Attack2Iaijutsu(target);
            else if (_p3NextModeAfterVuln == Phase3VoidMode.Attack3_MirageEclipse)
                BeginPhase3Attack3Mirage(target);
            else
                BeginPhase3Attack1HyperBlitz(target);
        }
    }

    // =========================================================================
    // ПЕРЕХВАТ ДЭША ИГРОКА ДЛЯ ОБЕИХ АТАК 3-Й ФАЗЫ
    // =========================================================================

    /// <summary>
    /// Единая чистая точка входа для Атаки 2 (Белая вспышка / 190 мс):
    /// полностью отвязана от физики/КД дэша — проверяет ТОЛЬКО логический флаг `IsPhase3IaijutsuWhiteWindowOpen`
    /// и точное время реакции в миллисекундах (и фиксирует `LATE XXX ms`, если нажато чуть позже 190 мс)!
    /// </summary>
    internal void OnPhase3LockedDashInput(Player player)
    {
        if (IsPhase3MirageShellLockingPlayer)
            OnPhase3MirageShellDashInput(player);
        else
            OnPhase3IaijutsuDashInput(player);
    }

    internal void OnPhase3IaijutsuDashInput(Player player)
    {
        if (!IsPhase3IaijutsuLockingPlayer || player.dead)
            return;

        if (_p3VoidDashHandledUpdate == Main.GameUpdateCount)
            return;
        _p3VoidDashHandledUpdate = Main.GameUpdateCount;

        if (IsPhase3IaijutsuWhiteWindowOpen)
        {
            ResolvePhase3IaijutsuPress(player);
            return;
        }

        // Если окно 232 мс только что закрылось и пошёл FailBlackRed — фиксируем время опоздания (`LATE 233+ ms`)!
        if (_p3IaijutsuStage == Phase3IaijutsuStage.FailBlackRed && _p3IaijutsuAwaitingLateSample)
        {
            double lateMs = GetPhase3IaijutsuElapsedMs();
            if (lateMs > Phase3IaijutsuReactionWindowMs)
            {
                _p3IaijutsuLastReactionMs = Math.Clamp((int)Math.Round(lateMs), Phase3IaijutsuReactionWindowMs + 1, 999);
                _p3IaijutsuReactionKind = 3;
                _p3IaijutsuReactionPop = 1.0f;
                _p3IaijutsuAwaitingLateSample = false;
            }
            return;
        }

        // Фальстарт во время ожидания (или если повёлся на обманку на 3-м парировании!)
        if (_p3IaijutsuStage == Phase3IaijutsuStage.Waiting && _p3IaijutsuRoundGraceTicks <= 0)
            TriggerPhase3IaijutsuFail(player, wasEarlyFalseStart: true);
    }

    internal bool TryHandlePhase3VoidDash(Player player)
    {
        if (!IsPhase3VoidReady || player.dead)
            return false;

        // В окне уязвимости / стана дэш полностью свободный — никаких наказаний!
        if (_p3VoidMode == Phase3VoidMode.VulnerableWindow)
            return true;

        // АТАКА 2 (Белая вспышка / 190 мс): передаём в единый input-first гейт (там своя дедупликация по тику!)
        if (_p3VoidMode == Phase3VoidMode.Attack2_WhiteFlashIaijutsu)
        {
            OnPhase3IaijutsuDashInput(player);
            return true;
        }

        if (_p3VoidDashHandledUpdate == Main.GameUpdateCount)
            return true;
        _p3VoidDashHandledUpdate = Main.GameUpdateCount;

        // АТАКА 3 (Акт 1: 2 фантома / Акт 2: Напёрстки):
        if (_p3VoidMode == Phase3VoidMode.Attack3_MirageEclipse)
        {
            if (IsPhase3MirageAct2ShellActive)
                OnPhase3MirageShellDashInput(player);
            else
                HandlePhase3MirageAct1Dash(player);
            return true;
        }

        // АТАКА 1 (Хаотичные 2×-рывки + наказание за ложный дэш + счётчик 10 парирований):
        bool validAttackWindow =
            _p3VoidAction is Phase3VoidAction.MovingCrossTelegraph or Phase3VoidAction.HyperLungeStrike
            || (_p3VoidAction == Phase3VoidAction.LungeSlideThrough && _p3VoidActionTick <= 2);

        if (validAttackWindow)
        {
            RegisterPhase3Attack1Parry(player);
            return true;
        }

        if (_p3VoidAction == Phase3VoidAction.PunishDashIntercept || _p3VoidPunishCooldown > 0)
            return true;

        TriggerPhase3DashPunish(player);
        return true;
    }

    private void TriggerPhase3DashPunish(Player player)
    {
        _p3VoidPunishCooldown = 22;
        _p3VoidTookHitInAttack1 = true;
        _p3VoidHasLungedOnce = true;
        _p3VoidFeintsSinceLastLunge = 0; // После наказания тоже выдерживаем минимум 2 рывка до следующей атаки!

        _p3VoidAction = Phase3VoidAction.PunishDashIntercept;
        _p3VoidActionTick = 0;
        _p3VoidActionDuration = Phase3VoidPunishInterceptTicks;
        _p3VoidLungeHitDealt = true;

        Vector2 start = ClampMinaToPhase3Screen(NPC.Center);
        NPC.Center = start;
        Vector2 dir = (player.Center - start).SafeNormalize(new Vector2(player.direction >= 0 ? -1f : 1f, 0f));
        _p3VoidLungeDir = dir;

        float distToPlayer = Vector2.Distance(start, player.Center);
        Vector2 end = ClipRayToPhase3Screen(start, dir, Math.Clamp(distToPlayer + 240f, 240f, 1360f));
        if (Vector2.DistanceSquared(start, end) < 80f * 80f)
            end = ClampMinaToPhase3Screen(player.Center);

        _p3VoidDashStart = start;
        _p3VoidDashEnd = end;
        _p3VoidLastLungeStart = start;
        _p3VoidLastLungeEnd = end;
        _p3VoidLungeFlash = 1.0f;
        _p3VoidDashAngle = dir.ToRotation();

        NPC.spriteDirection = dir.X >= 0f ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.PalmStrike, 2);

        TriggerPhase3GlyphDashPulse(isAttackingLunge: true);
        AddPhase3DashConstellation(start, end, isLunge: true);
        AddPhase3VoidRing(player.Center, 195f, kind: 2, maxAge: 20);

        // Удар сквозь уворот и сквозь айфреймы!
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
            CaptureEcho(start);
            SoundEngine.PlaySound(SoundID.Shatter with
            {
                Volume = 1.05f,
                Pitch = 0.25f,
                PitchVariance = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, player.Center);
            MinaAudio.PlayOneShot(MinaCue.SuddenStrikeLaunch, start);

            PulseCamera(player.Center, dir, strength: 20f, vibrationCps: 20f, frames: 15);
            ScreenPostProcessSystem.TriggerImpactFrame(player.Center, ticks: 2, withDesaturate: false);
            ScreenPostProcessSystem.TriggerDuotoneFlicker(
                bgColor: Color.Black,
                fgColor: new Color(248, 16, 48),
                durationTicks: 6,
                pulsePeriod: 2,
                threshold: 0.14f
            );
            ScreenPostProcessSystem.MinaImpact(false);
            ScreenPostProcessSystem.TriggerFisheye(player.Center, strength: -0.36f, radius: 0.98f, decay: 0.20f);
            ScreenPostProcessSystem.TriggerPixelSort(player.Center, strength: 0.72f, angle: _p3VoidDashAngle, threshold: 0.14f, streakLength: 0.22f, decay: 0.22f);

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: player.Center,
                count: 42,
                minSpeed: 14f,
                maxSpeed: 46f,
                glowColor: new Color(255, 18, 52),
                coreColor: Color.White,
                drag: 0.87f,
                minLife: 12,
                maxLife: 24,
                lengthScale: 1.50f
            );
        }

        NPC.netUpdate = true;
    }

    private void TickPhase3PunishDashIntercept(Player target)
    {
        float u = Math.Clamp(_p3VoidActionTick / (float)Math.Max(1, _p3VoidActionDuration), 0f, 1f);
        Vector2 prevPos = NPC.Center;
        Vector2 nextPos = ClampMinaToPhase3Screen(Vector2.Lerp(_p3VoidDashStart, _p3VoidDashEnd, MathF.Pow(u, 0.72f)));

        NPC.Center = nextPos;
        NPC.velocity = nextPos - prevPos;
        NPC.spriteDirection = _p3VoidLungeDir.X >= 0f ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.PalmStrike, 2);

        float tilt = NPC.spriteDirection == 1 ? _p3VoidDashAngle : MathHelper.WrapAngle(_p3VoidDashAngle - MathHelper.Pi);
        NPC.rotation = MathHelper.Clamp(tilt * 0.45f, -0.52f, 0.52f);

        MovingNeedles(prevPos, NPC.Center, true);
        if (!Main.dedServ)
            MinaRupture.Trace(_p3VoidDashStart, NPC.Center, true);

        if (_p3VoidActionTick >= _p3VoidActionDuration)
        {
            ResonantNeedlePath(_p3VoidDashStart, NPC.Center, true);
            _p3VoidAction = Phase3VoidAction.LungeSlideThrough;
            _p3VoidActionTick = 0;
            _p3VoidActionDuration = Phase3VoidLungeSlideTicks;
            NPC.velocity = _p3VoidLungeDir * 24f;
            SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);
        }
    }

    private void EmitPhase3FastFeintVfx(Vector2 originWorld, float dashAngle)
    {
        if (!Main.dedServ)
        {
            CaptureEcho(originWorld);
            SoundEngine.PlaySound(SoundID.Item71 with
            {
                Volume = 0.56f,
                Pitch = Main.rand.NextFloat(0.45f, 0.82f),
                PitchVariance = 0f,
                MaxInstances = 2,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, originWorld);

            float backAngle = dashAngle + MathHelper.Pi;
            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: originWorld,
                count: 18,
                minSpeed: 10f,
                maxSpeed: 32f,
                glowColor: Visuals.Palette.ArcaneViolet,
                coreColor: Visuals.Palette.HotCore,
                drag: 0.88f,
                minLife: 10,
                maxLife: 22,
                lengthScale: 1.18f,
                coneAngle: backAngle,
                coneSpread: 0.90f
            );
        }
    }

    private void EmitPhase3LungeVfx(Vector2 originWorld, float dashAngle)
    {
        if (!Main.dedServ)
        {
            CaptureEcho(originWorld);
            float backAngle = dashAngle + MathHelper.Pi;

            MinaAudio.PlayOneShot(MinaCue.SuddenStrikeLaunch, originWorld);
            PulseCamera(originWorld, -dashAngle.ToRotationVector2(), strength: 16f, vibrationCps: 20f, frames: 13);

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenterWorld: originWorld,
                count: 40,
                minSpeed: 14f,
                maxSpeed: 46f,
                glowColor: Visuals.Palette.AmuletRuby,
                coreColor: Visuals.Palette.AmuletGold,
                drag: 0.88f,
                minLife: 14,
                maxLife: 26,
                lengthScale: 1.48f,
                coneAngle: backAngle,
                coneSpread: 1.05f
            );

            ScreenPostProcessSystem.TriggerBlackFlash(originWorld, angle: dashAngle, intensity: 0.72f, durationTicks: 10);
            ScreenPostProcessSystem.TriggerFisheye(originWorld, strength: -0.32f, radius: 0.96f, decay: 0.20f);
            ScreenPostProcessSystem.TriggerPixelSort(originWorld, strength: 0.64f, angle: backAngle, threshold: 0.15f, streakLength: 0.20f, decay: 0.22f);
        }
    }

    // =========================================================================
    // RENDER HOOKS FOR MinaScenePass
    // =========================================================================
    private EffectDrawing.Phase3VoidBoundsSnapshot BuildPhase3VoidBoundsSnapshot()
    {
        GetPhase3ScreenHalfExtents(out float halfW, out float halfH);
        Player? lp = !Main.dedServ && Main.LocalPlayer is { active: true } p ? p : null;
        bool whiteIaijutsu = _p3VoidMode == Phase3VoidMode.Attack2_WhiteFlashIaijutsu &&
            (_p3IaijutsuStage == Phase3IaijutsuStage.WhiteFlash || (_p3IaijutsuStage == Phase3IaijutsuStage.ParryClash && _p3IaijutsuStageTick <= 8));

        return new EffectDrawing.Phase3VoidBoundsSnapshot(
            ArenaCenterWorld: _p3VoidArenaCenter,
            HalfWidthWorld: halfW,
            HalfHeightWorld: halfH,
            PlayerWorld: lp?.Center ?? _p3VoidArenaCenter,
            MinaWorld: NPC.Center,
            GlyphCharOffset: _p3VoidGlyphCharOffset,
            GlyphShiftFlash: _p3VoidGlyphShiftFlash,
            GlyphRedFlash: _p3VoidGlyphRedFlash,
            WhiteIaijutsuMode: whiteIaijutsu,
            IsStunned: IsPhase3VoidStunned,
            StunProgress01: _p3VulnDurationTicks > 0 ? Math.Clamp(_p3VulnTicksLeft / (float)_p3VulnDurationTicks, 0f, 1f) : 0f,
            GlyphWhiteFakeout: _p3IaijutsuFakeoutFlash,
            ShellRevealAlpha: IsPhase3MirageActive && _p3MirageActStage == MirageActStage.Act2_ShellIntro ? _p3ShellRevealAlpha : 0f,
            ShellMinaOverheadText: IsPhase3MirageActive && _p3MirageActStage == MirageActStage.Act2_ShellIntro ? _p3ShellOverheadPhrase : null
        );
    }

    internal void DrawPhase3VoidBackgroundLayer(SpriteBatch sb, int viewportWidth, int viewportHeight)
    {
        if (!IsPhase3VoidReady || _p3VoidBgFade <= 0.01f)
            return;

        // Запускаем секундомер 190 мс ровно в момент 1-й РЕАЛЬНОЙ отрисовки белого экрана!
        if (_p3VoidMode == Phase3VoidMode.Attack2_WhiteFlashIaijutsu &&
            _p3IaijutsuStage == Phase3IaijutsuStage.WhiteFlash &&
            !_p3IaijutsuVisualShown)
        {
            _p3IaijutsuVisualShown = true;
            _p3IaijutsuVisualFlashStamp = Stopwatch.GetTimestamp();
        }

        var bounds = BuildPhase3VoidBoundsSnapshot();
        EffectDrawing.DrawPhase3VoidBackground(sb, _p3VoidBgFade, in bounds, viewportWidth, viewportHeight);
    }

    internal void DrawPhase3VoidForegroundLayer(SpriteBatch sb, int canvasWidth, int canvasHeight)
    {
        if (!IsPhase3VoidReady || _p3VoidBgFade <= 0.01f)
            return;

        var bounds = BuildPhase3VoidBoundsSnapshot();
        Span<EffectDrawing.Phase3VoidCrossSnapshot> crossBuf = stackalloc EffectDrawing.Phase3VoidCrossSnapshot[4];
        int crossCount;
        if (_p3VoidMode == Phase3VoidMode.Attack3_MirageEclipse)
        {
            crossCount = FillPhase3MirageCrossSnapshots(crossBuf);
        }
        else
        {
            crossBuf[0] = new EffectDrawing.Phase3VoidCrossSnapshot(
                Active: _p3VoidMode == Phase3VoidMode.Attack1_HyperBlitz && _p3VoidAction == Phase3VoidAction.MovingCrossTelegraph,
                MinaWorld: NPC.Center,
                AimDir: _p3VoidLungeDir,
                Progress01: _p3VoidAction == Phase3VoidAction.MovingCrossTelegraph
                    ? Math.Clamp(_p3VoidActionTick / (float)Math.Max(1, _p3VoidActionDuration), 0f, 1f)
                    : 0f,
                IsDoubleFollowup: false,
                IsLungingNow: IsPhase3VoidLunging,
                LungeStartWorld: _p3VoidLastLungeStart,
                LungeEndWorld: _p3VoidLastLungeEnd,
                LungeFlash01: _p3VoidLungeFlash
            );
            crossCount = 1;
        }

        bool showCounter = _p3VoidMode is Phase3VoidMode.Attack1_HyperBlitz or Phase3VoidMode.Attack2_WhiteFlashIaijutsu or Phase3VoidMode.Attack3_MirageEclipse;
        int pCount = _p3VoidMode switch
        {
            Phase3VoidMode.Attack2_WhiteFlashIaijutsu => _p3IaijutsuParryCount,
            Phase3VoidMode.Attack3_MirageEclipse => IsPhase3MirageAct2ShellActive ? _p3ShellWinsCount : _p3MirageParryCount,
            _ => _p3VoidParryCount
        };
        int pTarget = _p3VoidMode switch
        {
            Phase3VoidMode.Attack2_WhiteFlashIaijutsu => Phase3IaijutsuParryTarget,
            Phase3VoidMode.Attack3_MirageEclipse => IsPhase3MirageAct2ShellActive ? Phase3ShellWinsTarget : Phase3MirageAct1ParryTarget,
            _ => Phase3Attack1ParryTarget
        };
        bool showHint = _p3VoidMode == Phase3VoidMode.Attack2_WhiteFlashIaijutsu && _p3IaijutsuStage == Phase3IaijutsuStage.Waiting;
        float tension = _p3IaijutsuWaitDurationTicks > 0
            ? Math.Clamp(_p3IaijutsuStageTick / (float)_p3IaijutsuWaitDurationTicks, 0f, 1f)
            : 0f;

        var hud = new EffectDrawing.Phase3VoidHudSnapshot(
            ShowParryCounter: showCounter,
            ParryCount: pCount,
            ParryTarget: pTarget,
            FlawlessSoFar: _p3VoidMode == Phase3VoidMode.Attack1_HyperBlitz ? !_p3VoidTookHitInAttack1 : true,
            ParryPop01: _p3VoidParryPop01,
            ShowIaijutsuHint: showHint,
            IaijutsuTension01: tension,
            LastReactionMs: _p3IaijutsuLastReactionMs,
            ReactionPopAlpha: _p3IaijutsuReactionPop,
            ReactionKind: _p3IaijutsuReactionKind,
            ShowShellPlayerHint: IsPhase3MirageAct2ShellActive
        );

        int cCount = _p3DashConstellCount;
        for (int i = 0; i < cCount; i++)
        {
            ref readonly Phase3DashConstellation c = ref _p3DashConstells[i];
            _p3DashConstellSnapBuf[i] = new EffectDrawing.Phase3DashConstellationSnapshot(
                StartWorld: c.StartWorld,
                EndWorld: c.EndWorld,
                Life01: Math.Clamp(c.Age / (float)Math.Max(1, c.MaxAge), 0f, 1f),
                Seed: c.Seed,
                IsLunge: c.IsLunge
            );
        }

        int rCount = _p3VoidRingCount;
        for (int i = 0; i < rCount; i++)
        {
            ref readonly Phase3VoidRing r = ref _p3VoidRings[i];
            _p3VoidRingSnapBuf[i] = new EffectDrawing.Phase3VoidRingSnapshot(
                WorldPos: r.WorldPos,
                Life01: Math.Clamp(r.Age / (float)Math.Max(1, r.MaxAge), 0f, 1f),
                MaxRadiusPx: r.MaxRadiusPx,
                Kind: r.Kind,
                Seed: r.Seed
            );
        }

        EffectDrawing.DrawPhase3VoidForeground(
            sb,
            _p3VoidBgFade,
            in bounds,
            crossBuf[..crossCount],
            in hud,
            _p3DashConstellSnapBuf.AsSpan(0, cCount),
            _p3VoidRingSnapBuf.AsSpan(0, rCount),
            canvasWidth,
            canvasHeight
        );
    }
}
