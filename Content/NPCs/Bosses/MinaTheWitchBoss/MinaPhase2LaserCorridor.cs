#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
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
    // === НОВАЯ АТАКА: СКОРОСТНОЙ ЛАЗЕРНЫЙ КОРИДОР (сразу после 3D-паутины, 14.0 с!) ===
    private const int Phase2CorridorDurationTicks = 840;       // 14.0 с падения сквозь сотни лазеров
    private const int Phase2CorridorStopSpawnTicks = 776;      // 12.93 с — последний слой лазеров
    private const int Phase2CorridorSpawnIntervalTicks = 2;    // Каждые 2 тика = 30 слоёв/сек (60 лазеров/сек!)
    private const int Phase2CorridorMinSteadyHoldTicks = 40;   // Минимум 0.67 с (> 0.6 с!) на одном угле!

    private const float CorridorSpawnZ = 4.85f;
    private const float CorridorLockZ = 1.92f;                 // До z=1.92 слои не дают убежать на крыльях; затем честно фиксируются!
    private const float CorridorDespawnZ = 0.22f;
    private const float CorridorBaseSpeedZ = 0.094f;           // Очень быстрый полёт по Z (~41 тик до плоскости игрока!)
    private const float CorridorHalfGapPx = 152f;              // Расширенный коридор = 304 px (больше места для точных дэшей!)
    private const float CorridorBeamHitHalfWidthPx = 14f;
    private const float CorridorActiveZMin = 0.90f;
    private const float CorridorActiveZMax = 1.10f;

    private const int MaxPhase2CorridorLayers = 72;

    private struct AbyssCorridorLayer
    {
        public Vector2 CenterWorld;
        public float AngleRad;
        public float HalfGapPx;
        public float DepthZ;
        public float SpawnDepthZ;
        public float SpeedZPerTick;
        public float PlaneFlash;
        public float Seed;
        public byte ColorKind; // 0 = Crimson-Red, 1 = Ruby-Gold angle-change lead, 2 = White-Hot 90° flip lead
        public bool PlaneCuePlayed;
        public bool LocalHitConsumed;
    }

    private readonly AbyssCorridorLayer[] _p2CorridorLayers = new AbyssCorridorLayer[MaxPhase2CorridorLayers];
    private int _p2CorridorLayerCount;
    private readonly EffectDrawing.AbyssCorridorLayerSnapshot[] _p2CorridorSnapBuf = new EffectDrawing.AbyssCorridorLayerSnapshot[MaxPhase2CorridorLayers];

    private bool _p2CorridorAttackActive;
    private int _p2CorridorTimer;
    private Vector2 _p2CorridorCenter;
    private float _p2CorridorAngle;
    private float _p2CorridorAngleVel;
    // Режим хореографии углов: 0 = SteadyHold (>= 0.67 с!), 1 = SmoothTurn, 2 = BreathGap перед скачком/90°
    private byte _p2CorridorTurnMode;
    private int _p2CorridorModeTicksLeft;
    private float _p2CorridorPendingAngle;
    private byte _p2CorridorLeadHighlightLeft;
    private byte _p2CorridorLeadColorKind;
    private int _p2CorridorLastManeuver = -1;
    private int _p2CorridorCueCooldown;

    internal bool IsPhase2CorridorActive =>
        _state == BossPhaseState.Phase2_UnboundArcana && _p2CorridorAttackActive;

    private void ResetPhase2CorridorState()
    {
        _p2CorridorLayerCount = 0;
        _p2CorridorAttackActive = false;
        _p2CorridorTimer = 0;
        _p2CorridorCenter = Vector2.Zero;
        _p2CorridorAngle = MathHelper.PiOver2;
        _p2CorridorAngleVel = 0f;
        _p2CorridorTurnMode = 0;
        _p2CorridorModeTicksLeft = 52;
        _p2CorridorPendingAngle = MathHelper.PiOver2;
        _p2CorridorLeadHighlightLeft = 0;
        _p2CorridorLeadColorKind = 1;
        _p2CorridorLastManeuver = -1;
        _p2CorridorCueCooldown = 0;
    }

    private void WritePhase2CorridorSync(BinaryWriter writer)
    {
        writer.Write(_p2CorridorAttackActive);
        writer.Write(_p2CorridorTimer);
        writer.WriteVector2(_p2CorridorCenter);
        writer.Write(_p2CorridorAngle);
        writer.Write(_p2CorridorAngleVel);
        writer.Write(_p2CorridorTurnMode);
        writer.Write(_p2CorridorModeTicksLeft);

        writer.Write((byte)_p2CorridorLayerCount);
        for (int i = 0; i < _p2CorridorLayerCount; i++)
        {
            ref readonly AbyssCorridorLayer cl = ref _p2CorridorLayers[i];
            writer.WriteVector2(cl.CenterWorld);
            writer.Write(cl.AngleRad);
            writer.Write(cl.HalfGapPx);
            writer.Write(cl.DepthZ);
            writer.Write(cl.SpeedZPerTick);
            writer.Write(cl.Seed);
            writer.Write(cl.ColorKind);
        }
    }

    private void ReadPhase2CorridorSync(BinaryReader reader)
    {
        _p2CorridorAttackActive = reader.ReadBoolean();
        _p2CorridorTimer = reader.ReadInt32();
        _p2CorridorCenter = reader.ReadVector2();
        _p2CorridorAngle = reader.ReadSingle();
        _p2CorridorAngleVel = reader.ReadSingle();
        _p2CorridorTurnMode = reader.ReadByte();
        _p2CorridorModeTicksLeft = reader.ReadInt32();

        int cCount = Math.Min(MaxPhase2CorridorLayers, (int)reader.ReadByte());
        _p2CorridorLayerCount = cCount;
        for (int i = 0; i < cCount; i++)
        {
            _p2CorridorLayers[i] = new AbyssCorridorLayer
            {
                CenterWorld = reader.ReadVector2(),
                AngleRad = reader.ReadSingle(),
                HalfGapPx = reader.ReadSingle(),
                DepthZ = reader.ReadSingle(),
                SpawnDepthZ = CorridorSpawnZ,
                SpeedZPerTick = reader.ReadSingle(),
                Seed = reader.ReadSingle(),
                ColorKind = reader.ReadByte(),
                PlaneFlash = 0f,
                PlaneCuePlayed = false,
                LocalHitConsumed = false
            };
        }
    }

    internal void DebugStartPhase2Corridor(Player target)
    {
        ResetPhase2AbyssState(enteringPhase2: true);
        _p2AbyssFade = 1f;
        BeginPhase2LaserCorridorAttack(target);
        NPC.netUpdate = true;
    }

    private void BeginPhase2LaserCorridorAttack(Player target)
    {
        SetMinaStarForm(false, target.Center);
        CancelActivePhase2DuelMovesForMeditation();
        ResetAttackTransientState();

        _p2FallAttackActive = false;
        _p2StarfallAttackActive = false;
        _p2LaserCount = 0;
        _p2ConstellStarCount = 0;
        _p2ConstellEdgeCount = 0;
        _p2ShootingStarCount = 0;
        ClearPrevWebRings();

        _p2CorridorLayerCount = 0;
        _p2CorridorAttackActive = true;
        _p2CorridorTimer = 0;
        _p2CorridorCenter = target.Center;
        _p2CorridorAngle = MathHelper.PiOver2; // Старт — ровный вертикальный прямоугольный коридор (как на схеме!)
        _p2CorridorAngleVel = 0f;
        _p2CorridorTurnMode = 0; // SteadyHold: первые 0.90 с строго под одним углом!
        _p2CorridorModeTicksLeft = 54;
        _p2CorridorPendingAngle = MathHelper.PiOver2;
        _p2CorridorLeadHighlightLeft = 4;
        _p2CorridorLeadColorKind = 1;
        _p2CorridorLastManeuver = -1;
        _p2CorridorCueCooldown = 0;

        // Мина в этой атаке бьёт ИСКЛЮЧИТЕЛЬНО баллистической звездой (первый запуск через ~0.45 с!)
        _p2AggressiveHoverCooldown = 28;
        NPC.damage = Balance.BaseContactDamage;
        SetAnimState(MinaAnimState.Hover, forceRestart: true);

        // Предзаполняем 6 дальних слоёв в глубине, чтобы коридор мгновенно устремился на игрока с 1-го кадра!
        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            for (int k = 0; k < 6; k++)
            {
                float zInit = CorridorSpawnZ - k * 0.24f;
                AddCorridorLaserLayer(_p2CorridorCenter, _p2CorridorAngle, CorridorHalfGapPx, zInit, CorridorBaseSpeedZ,
                    colorKind: k == 5 ? (byte)1 : (byte)0);
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.0f, Pitch = 0.20f }, target.Center);
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 0.95f, Pitch = 0.35f }, target.Center);
            PulseCamera(target.Center, Vector2.UnitY, 18f, 18f, 18);
            ScreenPostProcessSystem.TriggerEdgeDepth(target.Center, strength: 2.30f, radius: 0.72f, decay: 0.14f);
            ScreenPostProcessSystem.TriggerFisheye(target.Center, strength: -0.44f, radius: 1.02f, decay: 0.14f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(Color.White, 0.24f, 1, 14, target.Center);
        }

        NPC.netUpdate = true;
    }

    private void AddCorridorLaserLayer(Vector2 centerWorld, float angleRad, float halfGapPx, float startZ, float speedZ, byte colorKind)
    {
        if (_p2CorridorLayerCount >= MaxPhase2CorridorLayers)
            return;

        _p2CorridorLayers[_p2CorridorLayerCount++] = new AbyssCorridorLayer
        {
            CenterWorld = centerWorld,
            AngleRad = angleRad,
            HalfGapPx = halfGapPx,
            DepthZ = startZ,
            SpawnDepthZ = CorridorSpawnZ,
            SpeedZPerTick = speedZ,
            PlaneFlash = 0f,
            Seed = Main.rand.NextFloat(100f),
            ColorKind = colorKind,
            PlaneCuePlayed = false,
            LocalHitConsumed = false
        };
    }

    private void StepPhase2CorridorChoreography(Player target)
    {
        _p2CorridorTimer++;

        // Новые слои всегда зарождаются строго по текущей позиции игрока — на быстрых крыльях/падении от них не убежать!
        _p2CorridorCenter = target.Center;

        // Обновляем стейт-машину углов (СТРОГО >= 0.67 с удержания на каждом новом угле!)
        if (_p2CorridorModeTicksLeft > 0)
            _p2CorridorModeTicksLeft--;

        if (_p2CorridorTurnMode == 1)
        {
            // Плавный поворот коридора (не более ~50–70° за 42–52 тика, НИКАКИХ 360° за секунду!)
            _p2CorridorAngle = MathHelper.WrapAngle(_p2CorridorAngle + _p2CorridorAngleVel);
        }

        if (_p2CorridorModeTicksLeft <= 0 && _p2CorridorTimer < Phase2CorridorStopSpawnTicks)
        {
            if (_p2CorridorTurnMode == 0)
            {
                // Завершили SteadyHold (>= 0.67 с) -> выбираем следующий манёвр угла:
                //   0 = Мгновенный разворот на 90°!
                //   1 = Резкий диагональный угол (±35°..55°)!
                //   2 = Плавный поворот коридора (~48°..68° за ~0.75 с) -> затем обязательный SteadyHold >= 0.70 с!
                int maneuver = Main.rand.Next(3);
                if (maneuver == _p2CorridorLastManeuver)
                    maneuver = (maneuver + 1) % 3;
                _p2CorridorLastManeuver = maneuver;

                float sign = Main.rand.NextBool() ? 1f : -1f;

                if (maneuver == 0)
                {
                    // 90° ФЛИП: короткое 8-тиковое дыхание -> резкий поворот на 90° + бело-золотой ведущий слой!
                    _p2CorridorTurnMode = 2;
                    _p2CorridorModeTicksLeft = 8;
                    _p2CorridorAngleVel = 0f;
                    _p2CorridorPendingAngle = MathHelper.WrapAngle(_p2CorridorAngle + sign * MathHelper.PiOver2);
                    _p2CorridorLeadColorKind = 2;
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Tink with { Volume = 0.85f, Pitch = 0.72f }, target.Center);
                        SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.65f, Pitch = 0.45f }, target.Center);
                    }
                }
                else if (maneuver == 1)
                {
                    // ДИАГОНАЛЬНЫЙ СНАП (±36°..54°): 5-тиковое дыхание -> диагональный туннель!
                    _p2CorridorTurnMode = 2;
                    _p2CorridorModeTicksLeft = 5;
                    _p2CorridorAngleVel = 0f;
                    _p2CorridorPendingAngle = MathHelper.WrapAngle(_p2CorridorAngle + sign * Main.rand.NextFloat(0.62f, 0.94f));
                    _p2CorridorLeadColorKind = 1;
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.55f, Pitch = 0.25f }, target.Center);
                }
                else
                {
                    // ПЛАВНЫЙ ПОВОРОТ: аккуратное закручивание (~50°..68° за 42..50 тиков), затем >= 0.72 с SteadyHold!
                    int turnTicks = Main.rand.Next(42, 50);
                    float totalTurn = sign * Main.rand.NextFloat(0.86f, 1.18f);
                    _p2CorridorTurnMode = 1;
                    _p2CorridorModeTicksLeft = turnTicks;
                    _p2CorridorAngleVel = totalTurn / turnTicks;
                    _p2CorridorLeadHighlightLeft = 3;
                    _p2CorridorLeadColorKind = 1;
                }
            }
            else if (_p2CorridorTurnMode == 2)
            {
                // Выход из короткой паузы перед 90° / диагональю -> жёсткий SteadyHold (46–58 тиков = 0.77–0.97 с)!
                _p2CorridorAngle = _p2CorridorPendingAngle;
                _p2CorridorAngleVel = 0f;
                _p2CorridorTurnMode = 0;
                _p2CorridorModeTicksLeft = _p2CorridorLeadColorKind == 2
                    ? Main.rand.Next(48, 58)  // 0.80–0.97 с после 90°-переворота!
                    : Main.rand.Next(42, 54); // 0.70–0.90 с после диагонали!
                _p2CorridorLeadHighlightLeft = 4;
            }
            else
            {
                // Выход из плавного поворота -> обязательный SteadyHold (44–56 тиков = 0.73–0.93 с, строго > 0.6 с!)
                _p2CorridorAngleVel = 0f;
                _p2CorridorTurnMode = 0;
                _p2CorridorModeTicksLeft = Main.rand.Next(Phase2CorridorMinSteadyHoldTicks + 4, 56);
                _p2CorridorLeadHighlightLeft = 2;
                _p2CorridorLeadColorKind = 1;
            }
        }

        // Высокочастотный спавн слоёв (каждые 2 тика — кроме короткого BreathGap в Mode 2!)
        if (Main.netMode != NetmodeID.MultiplayerClient &&
            _p2CorridorTurnMode != 2 &&
            _p2CorridorTimer <= Phase2CorridorStopSpawnTicks &&
            _p2CorridorTimer % Phase2CorridorSpawnIntervalTicks == 0)
        {
            float progress = Math.Clamp(_p2CorridorTimer / (float)Phase2CorridorStopSpawnTicks, 0f, 1f);
            float speedZ = MathHelper.Lerp(CorridorBaseSpeedZ, CorridorBaseSpeedZ * 1.18f, progress);
            byte colKind = 0;
            if (_p2CorridorLeadHighlightLeft > 0)
            {
                colKind = _p2CorridorLeadColorKind;
                _p2CorridorLeadHighlightLeft--;
            }

            AddCorridorLaserLayer(_p2CorridorCenter, _p2CorridorAngle, CorridorHalfGapPx, CorridorSpawnZ, speedZ, colKind);

            // Раз в 8 тиков синхронизируем, не забивая канал
            if (_p2CorridorTimer % 8 == 0)
                NPC.netUpdate = true;
        }

        if (_p2CorridorTimer >= Phase2CorridorDurationTicks)
        {
            _p2CorridorAttackActive = false;
            _p2CorridorTimer = 0;
            _p2NextSpecialIndex = 1; // После Лазерного коридора переходим к окну дуэли -> Звездопад + Торнадо!
            _p2FallCooldownTicks = Phase2BetweenSpecialsTicks;
            NPC.damage = Balance.BaseContactDamage;
            _p2AggressiveHoverCooldown = 30;
            SetAnimState(MinaAnimState.Hover, forceRestart: true);
            NPC.netUpdate = true;
        }
    }

    private void TickPhase2CorridorLayersRuntime(Player target)
    {
        if (_p2CorridorCueCooldown > 0)
            _p2CorridorCueCooldown--;

        if (_p2CorridorLayerCount == 0)
            return;

        Player? localPlayer = !Main.dedServ && Main.LocalPlayer is { active: true, dead: false } lp ? lp : null;
        Player? trackAnchor = localPlayer ?? (target.active && !target.dead ? target : null);

        for (int i = _p2CorridorLayerCount - 1; i >= 0; i--)
        {
            ref AbyssCorridorLayer layer = ref _p2CorridorLayers[i];
            float prevZ = layer.DepthZ;
            layer.DepthZ -= layer.SpeedZPerTick;

            // НЕВОЗМОЖНО УБЕЖАТЬ НА КРЫЛЬЯХ / ПАДЕНИИ / ВЗЛЁТЕ:
            // Пока слой летит в глубине (z > 1.92), он на 100% держит продольную ось `dir` на игроке и
            // подтягивает поперечную ось `perp` (быстрее, если игрок пытается улететь за стену).
            // В последние ~9 тиков (z <= 1.92 -> 1.0) позиция слоя ЧЕСТНО фиксируется в мире:
            // спокойный игрок остаётся ровно в центре (0 урона), а быстрый полёт/дэш в стену гарантированно натыкается на лазер!
            if (layer.DepthZ > CorridorLockZ && trackAnchor != null)
            {
                Vector2 dir = layer.AngleRad.ToRotationVector2();
                Vector2 perp = new(-dir.Y, dir.X);
                Vector2 delta = trackAnchor.Center - layer.CenterWorld;
                float parOff = Vector2.Dot(delta, dir);
                float perpOff = Vector2.Dot(delta, perp);
                float perpRate = MathF.Abs(perpOff) > layer.HalfGapPx * 0.85f ? 0.42f : 0.16f;
                layer.CenterWorld += dir * parOff + perp * (perpOff * perpRate);
            }

            if (layer.PlaneFlash > 0f)
                layer.PlaneFlash = Math.Max(0f, layer.PlaneFlash - 0.14f);

            if (!layer.PlaneCuePlayed && prevZ > 1.0f && layer.DepthZ <= 1.0f)
            {
                layer.PlaneCuePlayed = true;
                layer.PlaneFlash = 1.0f;

                if (localPlayer != null && _p2CorridorCueCooldown <= 0 && !Main.dedServ)
                {
                    _p2CorridorCueCooldown = layer.ColorKind >= 1 ? 3 : 7;
                    SoundEngine.PlaySound(SoundID.Item122 with
                    {
                        Volume = layer.ColorKind >= 1 ? 0.34f : 0.20f,
                        Pitch = layer.ColorKind == 2 ? 0.52f : 0.26f
                    }, localPlayer.Center);
                }
            }

            if (localPlayer != null && !layer.LocalHitConsumed &&
                layer.DepthZ >= CorridorActiveZMin && layer.DepthZ <= CorridorActiveZMax)
            {
                CheckLocalCorridorLayerHit(localPlayer, ref layer);
            }

            if (layer.DepthZ <= CorridorDespawnZ)
            {
                for (int j = i + 1; j < _p2CorridorLayerCount; j++)
                    _p2CorridorLayers[j - 1] = _p2CorridorLayers[j];
                _p2CorridorLayerCount--;
            }
        }
    }

    private void CheckLocalCorridorLayerHit(Player player, ref AbyssCorridorLayer layer)
    {
        if (player.creativeGodMode)
            return;

        Vector2 dir = layer.AngleRad.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);

        Vector2 prevCenter = player.oldPosition + player.Size * 0.5f;
        Vector2 curCenter = player.Center;
        float prevPerp = Vector2.Dot(prevCenter - layer.CenterWorld, perp);
        float curPerp = Vector2.Dot(curCenter - layer.CenterWorld, perp);

        // Чистая безопасная зона внутри коридора: ±128 px (256 px между белыми стенами!).
        // Сквозь белые лазеры НЕЛЬЗЯ давать дэш — они служат наказанием за неточный дэш и попытку убежать!
        float safeLimit = layer.HalfGapPx - CorridorBeamHitHalfWidthPx - 10f;
        bool outsideOrTouching = MathF.Abs(curPerp) >= safeLimit;
        bool sweptAcrossWall =
            (prevPerp < safeLimit && curPerp >= safeLimit) ||
            (prevPerp > -safeLimit && curPerp <= -safeLimit) ||
            (MathF.Abs(prevPerp) >= safeLimit) ||
            (prevPerp * curPerp < 0f && MathF.Abs(curPerp - prevPerp) > safeLimit * 2f);

        if (!outsideOrTouching && !sweptAcrossWall)
            return;

        if (_p2LocalLaserHitCooldown > 0)
            return;

        layer.LocalHitConsumed = true;
        int hitDir = curPerp >= 0f ? -1 : 1;

        bool isDashing = player.GetModPlayer<VectorOfPerditionPlayer>().IsDashing || player.dashDelay < 0;
        if (isDashing)
        {
            // Жёсткое наказание за неточный дэш в белый лазер: гасим рывок + резкий стеклянный удар!
            player.velocity *= 0.45f;
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Shatter with { Volume = 0.95f, Pitch = 0.32f }, player.Center);
                ScreenPostProcessSystem.TriggerDuotoneFlicker(Color.Black, Color.White, durationTicks: 4, pulsePeriod: 4, threshold: 0.16f);
                PulseCamera(player.Center, perp * hitDir, 15f, 18f, 12);
            }
        }

        ApplyPositionalAbyssDamage(player, hitDir, colorKind: 2);
    }

    private void BuildPhase2CorridorSnapshots(out int corrCount)
    {
        corrCount = _p2CorridorLayerCount;
        for (int i = 0; i < corrCount; i++)
        {
            ref readonly AbyssCorridorLayer cl = ref _p2CorridorLayers[i];
            _p2CorridorSnapBuf[i] = new EffectDrawing.AbyssCorridorLayerSnapshot(
                cl.CenterWorld, cl.AngleRad, cl.HalfGapPx, cl.DepthZ, cl.SpawnDepthZ, cl.PlaneFlash, cl.Seed, cl.ColorKind
            );
        }
    }
}
