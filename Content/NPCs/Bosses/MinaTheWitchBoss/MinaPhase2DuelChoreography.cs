#nullable enable
using System;
using System.IO;
using Microsoft.Xna.Framework;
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
/// Глобальный модификатор урона для состояния «Сбой ритма» (Rhythm Break Stagger) во 2-й фазе Мины.
/// </summary>
public sealed class MinaPhase2RhythmGlobalNPC : GlobalNPC
{
    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        if (npc.ModNPC is MinaTheWitchBoss mina && mina.IsPhase2RhythmStaggered)
            modifiers.FinalDamage *= 1.50f;
    }
}

public sealed partial class MinaTheWitchBoss
{
    // === КОНСТАНТЫ ХОРЕОГРАФИИ 2-Й ФАЗЫ (ГЛУБОКИЙ БАЛЛИСТИЧЕСКИЙ Z-КРЕСТ + ШАНС НА CROSS!) ===
    private const int Phase2AmbushVanishTicks = 15;          // 0.25 с — исчезновение в пустоте
    private const int Phase2AmbushBallisticTicks = 48;       // 0.80 с — глубокий 3D баллистический полёт (z = 4.65 -> 1.0)
    private const int Phase2AmbushWhiteFlashTick = 35;       // последние 13 тиков: ОСЛЕПИТЕЛЬНАЯ БЕЛАЯ ВСПЫШКА!
    private const int Phase2AmbushTornadoBallisticTicks = 32;// В Торнадо: гипер-агрессивный ускоренный баллистический пролёт!
    private const int Phase2AmbushTornadoWhiteFlashTick = 22;
    private const int Phase2AmbushDashTicks = 9;             // 0.15 с — классический рывок Мины с места креста!
    private const int Phase2CrossFlashTicks = 48;            // 0.80 с (+10 тиков) — комфортная пауза + телеграф X-креста!
    private const int Phase2CrossTornadoFlashTicks = 42;     // 0.70 с (+10 тиков) — в Торнадо чуть бодрее, но дэш точно готов!
    private const int Phase2CrossWhiteLeadTicks = 13;        // Последние 13 тиков: X-крест вспыхивает БЕЛЫМ, затем 4x ультра-быстрый ЧБ-фликер!
    private const int Phase2CrossDashTicks = 9;              // 0.15 с — 2-й перекрёстный классический рывок!
    private const int Phase2AmbushRecoverTicks = 15;
    private const int Phase2AmbushParryStunTicks = 24;

    private const float Phase2AmbushStartZ = 4.65f;          // Ещё глубже! Вылетает из-за самых дальних слоёв звёзд!
    private const float Phase2ClassicDashHalfWidthPx = 34f;
    private const int Phase2BallisticTrailLen = 9;
    private const int Phase2MinaStarTrailLen = 14;

    private const int Phase2RhythmMaxCharges = 4;
    private const int Phase2RhythmStaggerDurationTicks = 210; // 3.5 с уязвимости (+50% входящего урона!)

    // === 1. Баллистический Z-Крест + Вероятностный Cross-выпад ===
    // Stage: 0 = Off, 1 = Vanish, 2 = BallisticCross, 3 = ClassicDash, 4 = CrossFlash (Black+Red), 5 = CrossDash, 6 = Recover
    private byte _p2AmbushStage;
    private int _p2AmbushTick;
    private float _p2AmbushDepthZ = 1.0f;
    private Vector2 _p2AmbushVanishWorld;
    private Vector2 _p2AmbushStartWorld;
    private Vector2 _p2AmbushArcApex;
    private Vector2 _p2AmbushExitWorld;
    private Vector2 _p2AmbushExitOffset;
    private Vector2 _p2AmbushCrossWorld;
    private float _p2AmbushVanishFlash;
    private float _p2AmbushSpawnFlash;
    private float _p2AmbushWhiteFlash;
    private float _p2AmbushCrossSpin;
    private bool _p2AmbushWhiteCuePlayed;
    private bool _p2NpcHiddenForAmbush;
    private int _p2AmbushActiveBallisticTicks = Phase2AmbushBallisticTicks;
    private int _p2AmbushActiveWhiteFlashTick = Phase2AmbushWhiteFlashTick;
    private int _p2CrossActiveFlashTicks = Phase2CrossFlashTicks;
    private float _p2CrossWhiteFlash;
    private bool _p2CrossWhiteSnapPlayed;
    private bool _p2CrossBwFlickerPlayed;
    private Vector2 _p2CrossLockedAimDir = Vector2.UnitX;

    // Форма летающей космической звезды Мины во время 3D-паутины!
    private bool _p2MinaStarFormActive;
    private float _p2MinaStarFormIntensity;
    private readonly Vector2[] _p2MinaStarTrail = new Vector2[Phase2MinaStarTrailLen];
    private int _p2MinaStarTrailCount;
    private float _p2MinaStarOrbitPhase;
    private float _p2MinaStarWhipVel;
    private int _p2MinaStarFlipArcTicks;
    private Vector2 _p2MinaStarFlipStart;
    private Vector2 _p2MinaStarFlipEnd;

    private Vector2 _p2DashStart;
    private Vector2 _p2DashEnd;
    private bool _p2Dash1Parried;
    private bool _p2Dash1HitDealt;
    private bool _p2AmbushCrossQueued;
    private bool _p2CrossParried;
    private bool _p2CrossHitDealt;

    private readonly Vector3[] _p2AmbushBallisticTrail = new Vector3[Phase2BallisticTrailLen];
    private int _p2AmbushTrailCount;

    // === 3. Сбой ритма (Rhythm Break) ===
    private int _p2RhythmBreakCharges;
    private int _p2RhythmStaggerTicks;
    private float _p2RhythmPulse;
    private int _p2LocalParryCooldown;
    private int _p2RegularStrikeParryLock;
    private int _p2DuelCycleCounter;

    internal bool IsPhase2RhythmStaggered =>
        _state == BossPhaseState.Phase2_UnboundArcana && _p2RhythmStaggerTicks > 0;

    internal bool IsPhase2ZAmbushActive =>
        _state == BossPhaseState.Phase2_UnboundArcana && _p2AmbushStage != 0;

    // Блокирует ложную контратаку MinaDashResponse во время баллистического креста, стаггера или Лазерного коридора
    // (в Лазерном коридоре игрок обязан свободно дэшить между вращающимися лазерами, а Мина бьёт ТОЛЬКО баллистикой!)
    internal bool IsPhase2DuelMoveBlockingCounter =>
        _state == BossPhaseState.Phase2_UnboundArcana || IsPhase2ZAmbushActive || IsPhase2RhythmStaggered || IsPhase2CorridorActive || IsPhase2BallisticIntroActive;

    private void SyncPhase2NpcVisibility()
    {
        NPC.hide = _p2NpcHiddenForAmbush || _p2MinaStarFormActive || IsMinaHiddenForPhase3Transition;
        NPC.dontTakeDamage = _p2NpcHiddenForAmbush || IsInvulnerablePhase;
    }

    private void SetMinaStarForm(bool enabled, Vector2 burstWorld)
    {
        if (_p2MinaStarFormActive == enabled)
            return;

        _p2MinaStarFormActive = enabled;
        if (enabled)
        {
            _p2MinaStarFormIntensity = 1.0f;
            _p2MinaStarTrailCount = 1;
            _p2MinaStarTrail[0] = NPC.Center;
        }
        else
        {
            _p2MinaStarFormIntensity = 0f;
            _p2MinaStarTrailCount = 0;
        }

        SyncPhase2NpcVisibility();

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(burstWorld, 24, 9f, 34f,
                new Color(255, 214, 134), Color.White, lengthScale: 1.32f);
        }
    }

    private void TriggerMinaStarClockWhip()
    {
        if (!_p2MinaStarFormActive)
            return;
        _p2MinaStarWhipVel = 0.22f * _p2SpaceRollDir;
    }

    private void TriggerMinaStarInversionSweep(Player target)
    {
        if (!_p2MinaStarFormActive)
            SetMinaStarForm(true, NPC.Center);

        _p2MinaStarFlipArcTicks = 22;
        _p2MinaStarFlipStart = NPC.Center;
        float destSide = NPC.Center.X >= target.Center.X ? -1f : 1f;
        _p2MinaStarFlipEnd = target.Center + new Vector2(destSide * 470f, -210f);
    }

    private void TickMinaStarFormFlight(Player target)
    {
        if (!_p2MinaStarFormActive)
            return;

        _p2MinaStarFormIntensity = MathHelper.Lerp(_p2MinaStarFormIntensity, 1.0f, 0.16f);
        SyncPhase2NpcVisibility();

        if (_p2MinaStarFlipArcTicks > 0)
        {
            _p2MinaStarFlipArcTicks--;
            float u = 1f - (_p2MinaStarFlipArcTicks / 22f);
            float ease = MathHelper.SmoothStep(0f, 1f, u);
            Vector2 arcApex = new(0f, -240f * MathF.Sin(ease * MathHelper.Pi));
            Vector2 nextPos = Vector2.Lerp(_p2MinaStarFlipStart, _p2MinaStarFlipEnd, ease) + arcApex;
            NPC.velocity = nextPos - NPC.Center;
            NPC.Center = nextPos;
        }
        else
        {
            float baseRate = (_p2WebSurgeActive ? 0.056f : 0.042f) * (_p2SpaceRollDir >= 0f ? 1f : -1f);
            _p2MinaStarOrbitPhase += baseRate + _p2MinaStarWhipVel;
            _p2MinaStarWhipVel *= 0.84f;

            Vector2 desiredPos = target.Center + new Vector2(
                MathF.Sin(_p2MinaStarOrbitPhase) * 430f,
                -230f + MathF.Sin(_p2MinaStarOrbitPhase * 2f) * 118f
            );
            Vector2 toTarget = desiredPos - NPC.Center;
            float maxSpd = MathF.Abs(_p2MinaStarWhipVel) > 0.03f ? 42f : 28f;
            if (toTarget.Length() > maxSpd)
                toTarget = Vector2.Normalize(toTarget) * maxSpd;
            NPC.velocity = Vector2.Lerp(NPC.velocity, toTarget, 0.14f);
        }

        int newCount = Math.Min(Phase2MinaStarTrailLen, _p2MinaStarTrailCount + 1);
        for (int k = newCount - 1; k > 0; k--)
            _p2MinaStarTrail[k] = _p2MinaStarTrail[k - 1];
        _p2MinaStarTrail[0] = NPC.Center;
        _p2MinaStarTrailCount = newCount;
    }

    private void RestoreVisibilityAfterAmbush()
    {
        if (_p2NpcHiddenForAmbush)
        {
            _p2NpcHiddenForAmbush = false;
            SyncPhase2NpcVisibility();
        }
    }

    private void ResetPhase2DuelChoreography()
    {
        _p2MinaStarFormActive = false;
        _p2MinaStarFormIntensity = 0f;
        _p2MinaStarTrailCount = 0;
        _p2MinaStarWhipVel = 0f;
        _p2MinaStarFlipArcTicks = 0;
        _p2NpcHiddenForAmbush = false;
        SyncPhase2NpcVisibility();
        _p2AmbushStage = 0;
        _p2AmbushTick = 0;
        _p2AmbushDepthZ = 1.0f;
        _p2AmbushVanishFlash = 0f;
        _p2AmbushSpawnFlash = 0f;
        _p2AmbushWhiteFlash = 0f;
        _p2AmbushCrossSpin = 0f;
        _p2AmbushWhiteCuePlayed = false;
        _p2AmbushTrailCount = 0;
        _p2Dash1Parried = false;
        _p2Dash1HitDealt = false;
        _p2AmbushCrossQueued = false;
        _p2CrossWhiteFlash = 0f;
        _p2CrossWhiteSnapPlayed = false;
        _p2CrossBwFlickerPlayed = false;
        _p2CrossWhiteFlash = 0f;
        _p2CrossWhiteSnapPlayed = false;
        _p2CrossBwFlickerPlayed = false;
        _p2CrossParried = false;
        _p2CrossHitDealt = false;

        _p2RhythmBreakCharges = 0;
        _p2RhythmStaggerTicks = 0;
        _p2RhythmPulse = 0f;
        _p2LocalParryCooldown = 0;
        _p2RegularStrikeParryLock = 0;
        _p2DuelCycleCounter = 0;
    }

    private void CancelActivePhase2DuelMovesForMeditation()
    {
        RestoreVisibilityAfterAmbush();
        _p2AmbushStage = 0;
        _p2AmbushVanishFlash = 0f;
        _p2AmbushSpawnFlash = 0f;
        _p2AmbushWhiteFlash = 0f;
        _p2AmbushTrailCount = 0;
        _p2AmbushCrossQueued = false;
        _p2CrossWhiteFlash = 0f;
        _p2CrossWhiteSnapPlayed = false;
        _p2CrossBwFlickerPlayed = false;
        _p2RhythmStaggerTicks = 0;
    }

    private void WritePhase2DuelSync(BinaryWriter writer)
    {
        writer.Write(_p2AmbushStage);
        writer.Write(_p2AmbushTick);
        writer.Write(_p2AmbushDepthZ);
        writer.WriteVector2(_p2AmbushVanishWorld);
        writer.WriteVector2(_p2AmbushStartWorld);
        writer.WriteVector2(_p2AmbushArcApex);
        writer.WriteVector2(_p2AmbushExitWorld);
        writer.WriteVector2(_p2AmbushCrossWorld);
        writer.WriteVector2(_p2DashStart);
        writer.WriteVector2(_p2DashEnd);
        writer.Write(_p2AmbushCrossQueued);
        writer.Write(_p2Dash1Parried);
        writer.Write(_p2CrossParried);

        writer.Write((byte)_p2RhythmBreakCharges);
        writer.Write(_p2RhythmStaggerTicks);

    }

    private void ReadPhase2DuelSync(BinaryReader reader)
    {
        _p2AmbushStage = reader.ReadByte();
        _p2AmbushTick = reader.ReadInt32();
        _p2AmbushDepthZ = reader.ReadSingle();
        _p2AmbushVanishWorld = reader.ReadVector2();
        _p2AmbushStartWorld = reader.ReadVector2();
        _p2AmbushArcApex = reader.ReadVector2();
        _p2AmbushExitWorld = reader.ReadVector2();
        _p2AmbushCrossWorld = reader.ReadVector2();
        _p2DashStart = reader.ReadVector2();
        _p2DashEnd = reader.ReadVector2();
        _p2AmbushCrossQueued = reader.ReadBoolean();
        _p2Dash1Parried = reader.ReadBoolean();
        _p2CrossParried = reader.ReadBoolean();

        _p2RhythmBreakCharges = reader.ReadByte();
        _p2RhythmStaggerTicks = reader.ReadInt32();

        if (_p2AmbushStage is 0 or >= 3)
            RestoreVisibilityAfterAmbush();
    }

    // === DEBUG ENTRYPOINTS ===
    internal void DebugStartZAmbush(Player target)
    {
        CancelActivePhase2DuelMovesForMeditation();
        ResetAttackTransientState();
        _p2AbyssFade = 1f;
        StartPhase2BallisticCrossDash(target, forceCrossFollowup: false);
        NPC.netUpdate = true;
    }

    internal void DebugStartCrossPierce(Player target)
    {
        CancelActivePhase2DuelMovesForMeditation();
        ResetAttackTransientState();
        _p2AbyssFade = 1f;
        StartPhase2BallisticCrossDash(target, forceCrossFollowup: true);
        NPC.netUpdate = true;
    }

    internal void DebugTriggerRhythmBreak(Player target)
    {
        _p2AbyssFade = 1f;
        TriggerPhase2RhythmBreak(target);
        NPC.netUpdate = true;
    }

    // =========================================================================
    // RUNTIME TICK (внутри TickPhase2AbyssRuntime)
    // =========================================================================

    private void TickPhase2DuelRuntime(Player target)
    {
        if (_p2RhythmPulse > 0f)
            _p2RhythmPulse = Math.Max(0f, _p2RhythmPulse - 0.065f);
        if (_p2LocalParryCooldown > 0)
            _p2LocalParryCooldown--;
        if (_p2RegularStrikeParryLock > 0)
            _p2RegularStrikeParryLock--;
        if (_p2AmbushVanishFlash > 0f)
            _p2AmbushVanishFlash = Math.Max(0f, _p2AmbushVanishFlash - 0.085f);

        if (_state is not (BossPhaseState.Phase2_UnboundArcana or BossPhaseState.Phase3Transition_CosmicDescent))
        {
            _p2MinaStarFormActive = false;
            _p2NpcHiddenForAmbush = false;
            SyncPhase2NpcVisibility();
                return;
        }

    }

    // =========================================================================
    // 1. БАЛЛИСТИЧЕСКИЙ Z-КРЕСТ -> БЕЛАЯ ВСПЫШКА -> КЛАССИЧЕСКИЙ ДЭШ -> ШАНС НА CROSS!
    // =========================================================================

    private void StartPhase2BallisticCrossDash(Player target, bool? forceCrossFollowup = null)
    {
        ResetAttackTransientState();
        _p2SecondStrikeChainPending = false;
        _p2AmbushStage = 1;
        _p2AmbushTick = 0;
        _p2AmbushDepthZ = Phase2AmbushStartZ;
        _p2AmbushVanishWorld = NPC.Center;
        _p2AmbushVanishFlash = 1.0f;
        _p2AmbushSpawnFlash = 0f;
        _p2AmbushWhiteFlash = 0f;
        _p2AmbushWhiteCuePlayed = false;
        _p2AmbushCrossSpin = 0f;
        _p2AmbushTrailCount = 0;

        _p2Dash1Parried = false;
        _p2Dash1HitDealt = false;
        _p2CrossWhiteFlash = 0f;
        _p2CrossWhiteSnapPlayed = false;
        _p2CrossBwFlickerPlayed = false;
        _p2CrossParried = false;
        _p2CrossHitDealt = false;

        bool hyperTornado = IsPhase2TornadoOnlyActive;
        _p2AmbushActiveBallisticTicks = hyperTornado ? Phase2AmbushTornadoBallisticTicks : Phase2AmbushBallisticTicks;
        _p2AmbushActiveWhiteFlashTick = hyperTornado ? Phase2AmbushTornadoWhiteFlashTick : Phase2AmbushWhiteFlashTick;

        // В Торнадо: ОСОБЕННО АГРЕССИВНА (78% шанс на Cross!); в обычной 2-й фазе ~48%; в Коридоре ~42%!
        float crossChance = hyperTornado ? 0.78f : (IsPhase2CorridorActive ? 0.42f : (_p2FallAttackActive ? 0.36f : 0.48f));
        _p2AmbushCrossQueued = forceCrossFollowup ?? (Main.rand.NextFloat() < crossChance);

        // Широкие размашистые 3D баллистические траектории (как жёлтые дуги на схеме — с глубины z = 4.65!):
        int arcVariant = Main.rand.Next(4);
        float side = (arcVariant == 0 || (arcVariant >= 2 && Main.rand.NextBool())) ? -1f : 1f;

        switch (arcVariant)
        {
            case 0: // Широкая высокая баллистическая парабола слева -> заход по дуге в игрока!
            case 1: // Широкая высокая баллистическая парабола справа -> заход по дуге в игрока!
                _p2AmbushStartWorld = target.Center + new Vector2(side * Main.rand.NextFloat(940f, 1320f), Main.rand.NextFloat(-240f, 160f));
                _p2AmbushArcApex = new Vector2(-side * Main.rand.NextFloat(90f, 210f), -Main.rand.NextFloat(560f, 760f));
                _p2AmbushExitOffset = new Vector2(side * Main.rand.NextFloat(190f, 245f), Main.rand.NextFloat(-95f, 70f));
                break;

            case 2: // Размашистый верхний баллистический сброс из-за края экрана сбоку (как верхняя жёлтая дуга!)
                _p2AmbushStartWorld = target.Center + new Vector2(side * Main.rand.NextFloat(420f, 760f), -Main.rand.NextFloat(740f, 960f));
                _p2AmbushArcApex = new Vector2(side * Main.rand.NextFloat(480f, 680f), -Main.rand.NextFloat(160f, 320f));
                _p2AmbushExitOffset = new Vector2(side * Main.rand.NextFloat(170f, 230f), -Main.rand.NextFloat(115f, 175f));
                break;

            default: // Нижняя широкая баллистическая дуга из глубины (как нижняя левая жёлтая дуга!)
                _p2AmbushStartWorld = target.Center + new Vector2(side * Main.rand.NextFloat(860f, 1220f), Main.rand.NextFloat(320f, 520f));
                _p2AmbushArcApex = new Vector2(-side * Main.rand.NextFloat(120f, 240f), Main.rand.NextFloat(360f, 520f));
                _p2AmbushExitOffset = new Vector2(side * Main.rand.NextFloat(190f, 245f), Main.rand.NextFloat(75f, 150f));
                break;
        }

        _p2AmbushExitWorld = target.Center + _p2AmbushExitOffset;
        _p2AmbushCrossWorld = _p2AmbushStartWorld;

        // Мина мгновенно исчезает в пустоту
        _p2NpcHiddenForAmbush = true;
        SyncPhase2NpcVisibility();
        NPC.damage = 0;
        NPC.velocity = Vector2.Zero;

        if (!Main.dedServ)
        {
            // Явный, чистый и небагающийся сигнал перехода Мины в баллистическую атаку
            // (играется строго у игрока с MaxInstances = 1 + ReplaceOldest — никогда не наслаивается и не клиппит!)
            SoundEngine.PlaySound(SoundID.Item71 with
            {
                Volume = 0.96f,
                Pitch = -0.15f,
                PitchVariance = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, target.Center);
            SoundEngine.PlaySound(SoundID.Item119 with
            {
                Volume = 0.82f,
                Pitch = 0.14f,
                PitchVariance = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, target.Center);

            EffectDrawing.SpawnParallaxNeedleWave(_p2AmbushVanishWorld, 20, 7f, 26f,
                new Color(248, 22, 62), new Color(160, 62, 255), lengthScale: 1.20f);
        }

        NPC.netUpdate = true;
    }

    private void PushBallisticTrailPoint(Vector2 worldPos, float z)
    {
        int newCount = Math.Min(Phase2BallisticTrailLen, _p2AmbushTrailCount + 1);
        for (int k = newCount - 1; k > 0; k--)
            _p2AmbushBallisticTrail[k] = _p2AmbushBallisticTrail[k - 1];
        _p2AmbushBallisticTrail[0] = new Vector3(worldPos.X, worldPos.Y, z);
        _p2AmbushTrailCount = newCount;
    }

    private bool TickPhase2BallisticCrossDash(Player target)
    {
        if (_p2AmbushStage == 0)
            return false;

        _p2AmbushTick++;
        NPC.damage = 0;

        switch (_p2AmbushStage)
        {
            case 1: // Stage 1 — Vanish (короткая пауза в пустоте перед появлением креста на глубоком слое!)
            {
                NPC.velocity = Vector2.Zero;
                int vanishDur = IsPhase2TornadoOnlyActive ? 9 : Phase2AmbushVanishTicks;
                if (_p2AmbushTick >= vanishDur)
                {
                    _p2AmbushStage = 2;
                    _p2AmbushTick = 0;
                    _p2AmbushDepthZ = Phase2AmbushStartZ;
                    // Пересчитываем точку старта относительно актуальной позиции игрока, если он улетел за время Vanish
                    Vector2 vanishDelta = target.Center - _p2AmbushVanishWorld;
                    if (vanishDelta.LengthSquared() > 2500f)
                        _p2AmbushStartWorld += vanishDelta * 0.75f;
                    _p2AmbushExitWorld = target.Center + _p2AmbushExitOffset;
                    _p2AmbushCrossWorld = _p2AmbushStartWorld;
                    _p2AmbushSpawnFlash = 1.0f; // Огромная ярко-красная вспышка в месте спавна звезды!
                    _p2AmbushTrailCount = 0;
                    PushBallisticTrailPoint(_p2AmbushCrossWorld, _p2AmbushDepthZ);
                    NPC.netUpdate = true;
                }
                return true;
            }

            case 2: // Stage 2 — 3D Баллистический полёт красного креста из глубины -> Белая вспышка перед z = 1.0!
            {
                int totalTicks = Math.Max(16, _p2AmbushActiveBallisticTicks);
                int whiteTick = Math.Clamp(_p2AmbushActiveWhiteFlashTick, 8, totalTicks - 4);
                float u = Math.Clamp(_p2AmbushTick / (float)totalTicks, 0f, 1f);

                // Яркая крупная красная вспышка в месте спавна звезды (~8 тиков), далее летит алой со стробоскопом!
                _p2AmbushSpawnFlash = _p2AmbushTick <= 8
                    ? Math.Clamp(1.0f - (_p2AmbushTick - 1) / 8.0f, 0f, 1f)
                    : 0f;

                // Первые 65% полёта точка прилёта уверенно держит темп даже за быстрыми крыльями, потом жёстко фиксируется!
                if (u < 0.55f)
                    _p2AmbushStartWorld += target.velocity * 0.45f;
                if (u < 0.65f)
                {
                    Vector2 lead = Vector2.Clamp(target.velocity * 8f, new Vector2(-140f), new Vector2(140f));
                    Vector2 desiredExit = target.Center + _p2AmbushExitOffset + lead;
                    _p2AmbushExitWorld = Vector2.Lerp(_p2AmbushExitWorld, desiredExit, 0.24f);
                }

                // Широкая 3D баллистическая парабола по XY + крутое пикирование из z = 4.65 -> 1.0!
                float parabola = 4f * u * (1f - u);
                _p2AmbushCrossWorld = Vector2.Lerp(_p2AmbushStartWorld, _p2AmbushExitWorld, u) + _p2AmbushArcApex * parabola;
                float uz = 0.28f * u + 0.72f * (u * u);
                _p2AmbushDepthZ = MathHelper.Lerp(Phase2AmbushStartZ, 1.0f, uz);
                _p2AmbushCrossSpin = MathHelper.Lerp(0f, MathHelper.PiOver4 * 0.75f, u);

                PushBallisticTrailPoint(_p2AmbushCrossWorld, _p2AmbushDepthZ);

                NPC.Center = _p2AmbushExitWorld;
                NPC.velocity = Vector2.Zero;

                // ПОЧТИ НА ФИНАЛЬНОМ СЛОЕ: резкий 4-тиковый переход в ослепительно-БЕЛЫЙ (0 -> 1.0),
                // и только когда звезда уже почти полностью белая (_p2AmbushWhiteFlash >= 0.85), открывается окно дэша!
                if (_p2AmbushTick >= whiteTick)
                {
                    float rampTicks = IsPhase2TornadoOnlyActive ? 3f : 4f;
                    float wfU = Math.Clamp((_p2AmbushTick - whiteTick + 1) / rampTicks, 0f, 1f);
                    _p2AmbushWhiteFlash = MathHelper.SmoothStep(0f, 1.0f, wfU);

                    if (!_p2AmbushWhiteCuePlayed)
                        _p2AmbushWhiteCuePlayed = true;
                }
                else
                {
                    _p2AmbushWhiteFlash = 0f;
                }

                if (_p2AmbushTick >= totalTicks)
                {
                    // Крест долетел до z = 1.0: МИНА ПОЯВЛЯЕТСЯ НА МЕСТЕ КРЕСТА И ДАЁТ КЛАССИЧЕСКИЙ ДЭШ!
                    RestoreVisibilityAfterAmbush();
                    NPC.scale = 1.0f;
                    NPC.Center = _p2AmbushCrossWorld;
                    _p2AmbushDepthZ = 1.0f;
                    _p2AmbushWhiteFlash = 0f;
                    _p2AmbushSpawnFlash = 0f;
                    _p2AmbushTrailCount = 0;

                    Vector2 dashDir = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitX);
                    _p2DashStart = NPC.Center;
                    _p2DashEnd = target.Center + dashDir * 300f;
                    _p2AmbushStage = 3;
                    _p2AmbushTick = 0;

                    NPC.spriteDirection = dashDir.X >= 0f ? 1 : -1;
                    SetAnimFrameDirect(MinaAnimState.PalmStrike, 2);
                    EmitSignatureDashLaunchVfx(NPC.Center, dashDir.ToRotation(), true, suppressScreenDistort: IsPhase2FallActive || IsPhase3TransitionActive);

                    if (!Main.dedServ)
                    {
                        EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 18, 8f, 30f,
                            Color.White, new Color(255, 36, 76), lengthScale: 1.30f);
                    }

                    NPC.netUpdate = true;
                }
                return true;
            }

            case 3: // Stage 3 — Классический дэш Мины с места креста!
            {
                float u = Math.Clamp(_p2AmbushTick / (float)Phase2AmbushDashTicks, 0f, 1f);
                Vector2 prevPos = NPC.Center;
                Vector2 nextPos = Vector2.Lerp(_p2DashStart, _p2DashEnd, MathF.Pow(u, 0.85f));
                NPC.Center = nextPos;
                NPC.velocity = nextPos - prevPos;
                SetAnimFrameDirect(MinaAnimState.PalmStrike, _p2AmbushTick <= 6 ? 2 : 3);
                MovingNeedles(prevPos, NPC.Center, true);
                MinaRupture.Trace(_p2DashStart, NPC.Center, true);

                // Попадание классическим дэшем (если игрок НЕ нажал дэш на белую вспышку или в момент рывка!)
                if (!_p2Dash1Parried && !_p2Dash1HitDealt && _p2AmbushTick >= 1 && _p2AmbushTick <= 8 &&
                    !Main.dedServ && Main.LocalPlayer is { active: true, dead: false } lp)
                {
                    float cp = 0f;
                    if (Collision.CheckAABBvLineCollision(lp.position, lp.Size, prevPos, NPC.Center, Phase2ClassicDashHalfWidthPx * 2f, ref cp) ||
                        Vector2.DistanceSquared(lp.Center, NPC.Center) <= 52f * 52f)
                    {
                        _p2Dash1HitDealt = true;
                        Vector2 dir1 = (_p2DashEnd - _p2DashStart).SafeNormalize(Vector2.UnitX);
                        ApplyAbyssSpecialHit(lp, dir1, 1.25f, shatter: false);
                    }
                }

                if (_p2AmbushTick >= Phase2AmbushDashTicks)
                {
                    ResonantNeedlePath(_p2DashStart, _p2DashEnd, true);

                    // Если прокнул шанс на CROSS-выпад (и Мина не ушла в стаггер «Сбоя ритма»):
                    // МГНОВЕННЫЙ ЧЁРНО-КРАСНЫЙ БЛИК ЭКРАНА -> ВТОРОЙ РЫВОК БЕЗ ТРЕЙЛА!
                    if (_p2AmbushCrossQueued && _p2RhythmStaggerTicks <= 0)
                    {
                        _p2AmbushCrossQueued = false;
                        BeginInstantCrossFollowup(target);
                    }
                    else
                    {
                        _p2AmbushStage = 6;
                        _p2AmbushTick = 0;
                        NPC.velocity *= 0.35f;
                        SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);
                        NPC.netUpdate = true;
                    }
                }
                return true;
            }

            case 4: // Stage 4 — Чёткая пауза и телеграф Cross-выпада (дэш успевает откдшиться!)
            {
                int totalCrossTicks = Math.Max(24, _p2CrossActiveFlashTicks);
                int whiteStartTick = Math.Max(12, totalCrossTicks - Phase2CrossWhiteLeadTicks);

                // Первые ~65% паузы Мина мягко наводится на игрока, затем ЖЁСТКО фиксирует вектор удара (честный уворот!)
                if (_p2AmbushTick < whiteStartTick)
                {
                    _p2CrossLockedAimDir = (target.Center - NPC.Center).SafeNormalize(_p2CrossLockedAimDir);
                    _p2CrossWhiteFlash = 0f;
                }
                else
                {
                    float wfU = Math.Clamp((_p2AmbushTick - whiteStartTick + 1) / 4f, 0f, 1f);
                    _p2CrossWhiteFlash = MathHelper.SmoothStep(0f, 1.0f, wfU);

                    // Фиксация направления + звон готовности при белой вспышке X-креста
                    if (!_p2CrossWhiteSnapPlayed)
                    {
                        _p2CrossWhiteSnapPlayed = true;
                        if (!Main.dedServ)
                        {
                            SoundEngine.PlaySound(SoundID.Tink with
                            {
                                Volume = 0.96f,
                                Pitch = 0.82f,
                                PitchVariance = 0f,
                                MaxInstances = 1,
                                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
                            }, target.Center);
                        }
                    }

                    // Прямо перед 2-м выпадом (последние 8 тиков): 4x ультра-быстрый ЧБ-фликер (ЧБ -> ОБЫЧНЫЙ x4)!
                    if (!_p2CrossBwFlickerPlayed && _p2AmbushTick >= totalCrossTicks - 8)
                    {
                        _p2CrossBwFlickerPlayed = true;
                        if (!Main.dedServ)
                        {
                            ScreenPostProcessSystem.TriggerDuotoneFlicker(
                                bgColor: Color.Black,
                                fgColor: Color.White,
                                durationTicks: 8,
                                pulsePeriod: 2,
                                threshold: 0.14f
                            );
                        }
                    }
                }

                NPC.spriteDirection = _p2CrossLockedAimDir.X >= 0f ? 1 : -1;
                NPC.velocity = Vector2.Zero;
                SetAnimFrameDirect(MinaAnimState.PalmStrike, _p2AmbushTick < whiteStartTick ? 0 : 1);

                if (_p2AmbushTick >= totalCrossTicks)
                {
                    _p2CrossWhiteFlash = 0f;
                    _p2DashStart = NPC.Center;
                    float distToTarget = Vector2.Distance(NPC.Center, target.Center);
                    _p2DashEnd = NPC.Center + _p2CrossLockedAimDir * (Math.Clamp(distToTarget, 240f, 520f) + 290f);
                    _p2AmbushStage = 5;
                    _p2AmbushTick = 0;

                    SetAnimFrameDirect(MinaAnimState.PalmStrike, 2);
                    EmitSignatureDashLaunchVfx(NPC.Center, _p2CrossLockedAimDir.ToRotation(), true, suppressScreenDistort: IsPhase2FallActive || IsPhase3TransitionActive);
                    NPC.netUpdate = true;
                }
                return true;
            }

            case 5: // Stage 5 — Мгновенный 2-й Cross-рывок (чистый классический дэш, БЕЗ доп. трейла!)
            {
                float u = Math.Clamp(_p2AmbushTick / (float)Phase2CrossDashTicks, 0f, 1f);
                Vector2 prevPos = NPC.Center;
                Vector2 nextPos = Vector2.Lerp(_p2DashStart, _p2DashEnd, MathF.Pow(u, 0.82f));
                NPC.Center = nextPos;
                NPC.velocity = nextPos - prevPos;
                SetAnimFrameDirect(MinaAnimState.PalmStrike, _p2AmbushTick <= 6 ? 2 : 3);
                MovingNeedles(prevPos, NPC.Center, true);
                MinaRupture.Trace(_p2DashStart, NPC.Center, true);

                if (!_p2CrossParried && !_p2CrossHitDealt && _p2AmbushTick >= 1 && _p2AmbushTick <= 8 &&
                    !Main.dedServ && Main.LocalPlayer is { active: true, dead: false } lp)
                {
                    float cp = 0f;
                    if (Collision.CheckAABBvLineCollision(lp.position, lp.Size, prevPos, NPC.Center, Phase2ClassicDashHalfWidthPx * 2f, ref cp) ||
                        Vector2.DistanceSquared(lp.Center, NPC.Center) <= 52f * 52f)
                    {
                        _p2CrossHitDealt = true;
                        Vector2 dir2 = (_p2DashEnd - _p2DashStart).SafeNormalize(Vector2.UnitX);
                        ApplyAbyssSpecialHit(lp, dir2, 1.32f, shatter: true);
                    }
                }

                if (_p2AmbushTick >= Phase2CrossDashTicks)
                {
                    ResonantNeedlePath(_p2DashStart, _p2DashEnd, true);
                    _p2AmbushStage = 6;
                    _p2AmbushTick = 0;
                    NPC.velocity *= 0.30f;
                    SetAnimFrameDirect(MinaAnimState.PalmStrike, 3);
                    NPC.netUpdate = true;
                }
                return true;
            }

            default: // Stage 6 — Recover
            {
                NPC.velocity *= 0.85f;
                int dur = (_p2Dash1Parried || _p2CrossParried) ? Phase2AmbushParryStunTicks : Phase2AmbushRecoverTicks;
                if (_p2AmbushTick >= dur)
                {
                    _p2AmbushStage = 0;
                    _p2AmbushTick = 0;
                    _p2AmbushDepthZ = 1.0f;
                    NPC.damage = Balance.BaseContactDamage;
                    SetAnimState(MinaAnimState.Hover, forceRestart: true);
                    NPC.netUpdate = true;
                }
                return true;
            }
        }
    }

    /// <summary>
    /// Старт 2-го Cross-выпада с честной задержкой (48 тиков = 0.80 с, 42 тика в Торнадо — дэш гарантированно успевает откдшиться!)
    /// и отчётливым обозначением: яркий ЧЁРНО-КРАСНЫЙ фликер экрана + X-крест на Мине + направленный маркер у игрока (БЕЗ трейла!).
    /// </summary>
    private void BeginInstantCrossFollowup(Player target)
    {
        float ang1 = (_p2DashEnd - _p2DashStart).ToRotation();
        float crossTurn = (Main.rand.NextBool() ? 1f : -1f) * Main.rand.NextFloat(1.66f, 2.32f); // 95°..133°!
        Vector2 crossDir = (ang1 + crossTurn).ToRotationVector2();

        NPC.Center = target.Center - crossDir * 350f;
        NPC.velocity = Vector2.Zero;
        NPC.spriteDirection = crossDir.X >= 0f ? 1 : -1;
        SetAnimFrameDirect(MinaAnimState.PalmStrike, 0);

        _p2AmbushStage = 4;
        _p2AmbushTick = 0;
        _p2CrossActiveFlashTicks = IsPhase2TornadoOnlyActive ? Phase2CrossTornadoFlashTicks : Phase2CrossFlashTicks;
        _p2CrossLockedAimDir = (target.Center - NPC.Center).SafeNormalize(crossDir);
        _p2CrossWhiteFlash = 0f;
        _p2CrossWhiteSnapPlayed = false;
        _p2CrossBwFlickerPlayed = false;
        _p2CrossParried = false;
        _p2CrossHitDealt = false;

        if (!Main.dedServ)
        {
            // Отчётливый 6-тиковый ЧЁРНО-КРАСНЫЙ фликер-объявление Cross-атаки + алый акцент!
            ScreenPostProcessSystem.TriggerDuotoneFlicker(
                bgColor: Color.Black,
                fgColor: new Color(244, 16, 46),
                durationTicks: 6,
                pulsePeriod: 5,
                threshold: 0.14f
            );
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 20, 52), 0.24f, 1, 10, target.Center);

            SoundEngine.PlaySound(SoundID.Item71 with
            {
                Volume = 0.94f,
                Pitch = 0.24f,
                PitchVariance = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, target.Center);
            SoundEngine.PlaySound(SoundID.Tink with
            {
                Volume = 0.92f,
                Pitch = 0.62f,
                PitchVariance = 0f,
                MaxInstances = 1,
                SoundLimitBehavior = SoundLimitBehavior.ReplaceOldest
            }, target.Center);

            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 22, 8f, 32f,
                new Color(248, 18, 52), Color.White, lengthScale: 1.30f);
        }

        NPC.netUpdate = true;
    }

    // =========================================================================
    // 3. ПАРИРОВАНИЕ ПО БЕЛОЙ / ЧЁРНО-КРАСНОЙ ВСПЫШКЕ + «СБОЙ РИТМА» (4 ЗАРЯДА -> 3.5 с СТАГГЕР!)
    // =========================================================================

    /// <summary>
    /// Перехватывает дэш игрока прямо из MinaDashPlayer.PostUpdate во время 2-й фазы:
    /// 1) СТРОГО когда баллистическая звезда уже почти полностью БЕЛАЯ (_p2AmbushWhiteFlash >= 0.85f) и до последнего тика 1-го рывка (Stage 3)!
    ///    Ранний дэш по красной звезде ИГНОРИРУЕТСЯ и НЕ отменяет атаку!
    /// 2) Во время ЧЁРНО-КРАСНОГО блика перед Cross-выпадом (Stage 4) и до последнего тика 2-го Cross-рывка (Stage 5)!
    /// 3) На любом обычном выпаде Мины во 2-й фазе!
    /// </summary>
    internal bool TryParryPhase2Dash(Player player)
    {
        if (_state != BossPhaseState.Phase2_UnboundArcana || IsPhase2ChannelingAttack || IsPhase2RhythmStaggered)
            return false;
        if (_p2LocalParryCooldown > 0)
            return false;

        // 1. Дэш работает ТОЛЬКО когда звезда уже почти полностью БЕЛАЯ (>= 0.85) и до последнего момента рывка!
        if (!_p2Dash1Parried &&
            ((_p2AmbushStage == 2 && _p2AmbushWhiteFlash >= 0.85f) ||
             (_p2AmbushStage == 3 && _p2AmbushTick <= Phase2AmbushDashTicks)))
        {
            _p2Dash1Parried = true;
            RegisterPhase2RhythmParry(player, player.Center, strongZRecoil: true);
            return true;
        }

        // 2. Дэш на БЕЛУЮ вспышку X-креста перед Cross-выпадом (Stage 4, _p2CrossWhiteFlash >= 0.85) и до конца 2-го рывка (Stage 5)!
        if (!_p2CrossParried &&
            ((_p2AmbushStage == 4 && _p2CrossWhiteFlash >= 0.85f) ||
             (_p2AmbushStage == 5 && _p2AmbushTick <= Phase2CrossDashTicks)))
        {
            _p2CrossParried = true;
            RegisterPhase2RhythmParry(player, player.Center, strongZRecoil: false);
            return true;
        }

        // 3. Парирование обычного внезапного выпада ладонью во 2-й фазе
        if (_p2RegularStrikeParryLock <= 0 && _isSuddenStrikeActive && _strikeTicks <= PalmPursuitTicks &&
            Vector2.DistanceSquared(player.Center, NPC.Center) <= 290f * 290f)
        {
            _p2RegularStrikeParryLock = 22;
            RegisterPhase2RhythmParry(player, player.Center, strongZRecoil: false);
            return true;
        }

        return false;
    }

    private void RegisterPhase2RhythmParry(Player player, Vector2 parryPos, bool strongZRecoil)
    {
        _p2LocalParryCooldown = 10;
        _p2RhythmBreakCharges = Math.Min(Phase2RhythmMaxCharges, _p2RhythmBreakCharges + 1);
        _p2RhythmPulse = 1.0f;

        // Мгновенный откат дэша — критично, если сразу после 1-го выпада прокнет внезапный Cross!
        player.dashDelay = 0;

        AddAbyssZRecoilImpulse(strongZRecoil ? 0.115f : 0.065f);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item37 with { Volume = 1.0f, Pitch = 0.25f + 0.14f * _p2RhythmBreakCharges }, parryPos);
            SoundEngine.PlaySound(SoundID.Tink with { Volume = 0.95f, Pitch = 0.65f + 0.10f * _p2RhythmBreakCharges }, parryPos);
            PulseCamera(parryPos, (parryPos - NPC.Center).SafeNormalize(Vector2.UnitX), strongZRecoil ? 18f : 14f, 20f, 13);
            ScreenPostProcessSystem.TriggerDuotoneFlicker(Color.Black, Color.White, durationTicks: strongZRecoil ? 5 : 4, pulsePeriod: 4, threshold: 0.16f);
            ScreenPostProcessSystem.TriggerFisheye(parryPos, strongZRecoil ? -0.40f : -0.26f, 0.96f, 0.16f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(112, 234, 255), strongZRecoil ? 0.26f : 0.18f, 1, 9, parryPos);
            EffectDrawing.SpawnParallaxNeedleWave(parryPos, strongZRecoil ? 32 : 22, 10f, strongZRecoil ? 38f : 28f,
                new Color(88, 228, 255), new Color(255, 224, 138), lengthScale: 1.30f);
        }

        if (_p2RhythmBreakCharges >= Phase2RhythmMaxCharges)
            TriggerPhase2RhythmBreak(player);
        else
            NPC.netUpdate = true;
    }

    private void TriggerPhase2RhythmBreak(Player target)
    {
        CancelActivePhase2DuelMovesForMeditation();
        ResetAttackTransientState();
        _p2SecondStrikeChainPending = false;
        _p2RhythmBreakCharges = 0;
        _p2RhythmStaggerTicks = Phase2RhythmStaggerDurationTicks;
        _p2RhythmPulse = 1.0f;
        NPC.damage = 0;

        Vector2 knock = (NPC.Center - target.Center).SafeNormalize(-Vector2.UnitY);
        NPC.velocity = knock * 18f;
        SetAnimState(MinaAnimState.Meditation, forceRestart: true);

        AddAbyssZRecoilImpulse(0.24f);
        target.dashDelay = 0;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Shatter with { Volume = 1.15f, Pitch = -0.22f }, NPC.Center);
            SoundEngine.PlaySound(SoundID.Item119 with { Volume = 1.08f, Pitch = 0.08f }, NPC.Center);
            SoundEngine.PlaySound(SoundID.Item122 with { Volume = 1.0f, Pitch = -0.30f }, NPC.Center);
            PulseCamera(NPC.Center, knock, 22f, 22f, 24);

            ScreenPostProcessSystem.TriggerImpactFrame(NPC.Center, ticks: 5, withDesaturate: true);
            ScreenPostProcessSystem.TriggerBlackFlash(NPC.Center, angle: -0.35f, intensity: 0.92f, durationTicks: 16);
            ScreenPostProcessSystem.TriggerDuotoneFlicker(Color.Black, new Color(255, 214, 118), durationTicks: 11, pulsePeriod: 4, threshold: 0.14f);
            ScreenPostProcessSystem.TriggerFisheye(NPC.Center, -0.54f, 1.08f, 0.14f);
            ScreenPostProcessSystem.TriggerPixelSort(NPC.Center, 1.05f, 0f, 0.14f, 0.28f, 0.18f);
            ScreenPostProcessSystem.RequestSoftScreenFlash(new Color(255, 222, 132), 0.44f, 1, 18, NPC.Center);

            EffectDrawing.SpawnParallaxNeedleWave(NPC.Center, 52, 14f, 50f,
                new Color(255, 214, 118), new Color(102, 232, 255), lengthScale: 1.55f);
        }

        NPC.netUpdate = true;
    }

    private void ApplyAbyssSpecialHit(Player player, Vector2 direction, float damageScale, bool shatter)
    {
        if (_p2LocalLaserHitCooldown > 0 || player.creativeGodMode)
            return;

        _p2LocalLaserHitCooldown = 28;
        int damage = GetScaledProjectileDamage(damageScale);
        int hitDir = direction.X >= 0f ? 1 : -1;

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
            player.GetModPlayer<FlawlessAdvancePlayer>().BreakOnPalmHit();
            ScreenPostProcessSystem.MinaImpact(shatter: shatter);
            TriggerThroughPierceEruption(player, direction, confirmedDashHit: true);
        }
    }

    // =========================================================================
    // 4. РЕЖИССЁР ХОРЕОГРАФИИ 2-Й ФАЗЫ (СПОКОЙНЫЙ, ХИЩНЫЙ И НЕПРЕДСКАЗУЕМЫЙ ТЕМП!)
    // =========================================================================

    private void RunPhase2DuelChoreography(Player target)
    {
        // A. Сбой ритма (3.5 с стаггера — уязвима, +50% урона!)
        if (_p2RhythmStaggerTicks > 0)
        {
            _p2RhythmStaggerTicks--;
            NPC.damage = 0;
            NPC.velocity *= 0.90f;
            NPC.velocity.Y += MathF.Sin(_stateTimer * 0.22f) * 0.35f;
            SetAnimState(MinaAnimState.Meditation);

            if (_p2RhythmStaggerTicks == 0)
            {
                NPC.damage = Balance.BaseContactDamage;
                _p2AggressiveHoverCooldown = 24;
                SetAnimState(MinaAnimState.Hover, forceRestart: true);
                NPC.netUpdate = true;
            }
            return;
        }

        // B. Основная сигнатурная атака 2-й фазы: Баллистический Z-крест -> Классический дэш -> Шанс на Cross!
        if (TickPhase2BallisticCrossDash(target))
            return;

        // C. Если активен базовый движок рывков (от отладочной команды) — доигрываем его
        if (TickSharpDashEngine(target))
            return;

        // Парение между баллистическими заходами (в 8с интро и Торнадо — быстрый безостановочный ритм!)
        bool fastHover = IsPhase2TornadoOnlyActive || IsPhase2BallisticIntroActive;
        HoverWithPeriodicReposition(target, 340f, 160f, fastHover ? 0.22f : 0.15f, fastHover ? 28f : 22f, allowChain: false);

        if (--_p2AggressiveHoverCooldown <= 0)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            _p2DuelCycleCounter++;

            if (IsPhase2BallisticIntroActive)
            {
                // СТАРТ 2-Й ФАЗЫ (8 секунд): беспрерывные баллистические атаки и НИЧЕГО больше!
                _p2AggressiveHoverCooldown = Main.rand.Next(10, 16);
            }
            else if (IsPhase2TornadoOnlyActive)
            {
                // ТОРНАДО: ОСОБЕННО АГРЕССИВНА — ключевая опасность фазы, минимальные паузы и частый Cross!
                _p2AggressiveHoverCooldown = Main.rand.Next(12, 21);
            }
            else if (IsPhase2CorridorActive)
            {
                // ЛАЗЕРНЫЙ КОРИДОР: исключительно баллистика из-за стен лазеров!
                _p2AggressiveHoverCooldown = Main.rand.Next(24, 36);
            }
            else if (_p2FallAttackActive)
            {
                _p2AggressiveHoverCooldown = Main.rand.Next(46, 62);
            }
            else
            {
                _p2AggressiveHoverCooldown = Main.rand.Next(38, 54);
            }

            StartPhase2BallisticCrossDash(target);
        }
    }

    // === СНАПШОТЫ ДЛЯ EffectDrawing.MinaAbyssDepth ===
    private void BuildPhase2DuelSnapshots(
        out EffectDrawing.AbyssZAmbushSnapshot ambushSnap,
        out int trailCount,
        out EffectDrawing.AbyssRhythmBreakSnapshot rhythmSnap,
        out EffectDrawing.AbyssMinaStarFormSnapshot starFormSnap)
    {
        bool isCrossStage4 = _p2AmbushStage == 4;
        float crossCharge01 = isCrossStage4
            ? Math.Clamp(_p2AmbushTick / (float)Math.Max(1, _p2CrossActiveFlashTicks), 0f, 1f)
            : 0f;

        ambushSnap = new EffectDrawing.AbyssZAmbushSnapshot(
            Active: IsPhase2ZAmbushActive,
            Stage: _p2AmbushStage,
            DepthZ: isCrossStage4 ? 1.0f : _p2AmbushDepthZ,
            CrossWorld: isCrossStage4 ? NPC.Center : _p2AmbushCrossWorld,
            VanishWorld: _p2AmbushVanishWorld,
            VanishFlash01: _p2AmbushVanishFlash,
            WhiteFlash01: isCrossStage4 ? _p2CrossWhiteFlash : _p2AmbushWhiteFlash,
            CrossSpinAngle: isCrossStage4 ? (crossCharge01 * 0.55f) : _p2AmbushCrossSpin,
            WasParried: _p2Dash1Parried || _p2CrossParried,
            SpawnFlash01: isCrossStage4 ? 0f : _p2AmbushSpawnFlash,
            CrossCharge01: crossCharge01,
            CrossAimAngle: _p2CrossLockedAimDir.ToRotation()
        );

        trailCount = (_p2AmbushStage == 2) ? _p2AmbushTrailCount : 0;

        bool rhythmActive = _p2RhythmBreakCharges > 0 || _p2RhythmStaggerTicks > 0 || _p2RhythmPulse > 0.02f;
        rhythmSnap = new EffectDrawing.AbyssRhythmBreakSnapshot(
            BossWorld: NPC.Center,
            Charges: _p2RhythmBreakCharges,
            MaxCharges: Phase2RhythmMaxCharges,
            Stagger01: _p2RhythmStaggerTicks / (float)Phase2RhythmStaggerDurationTicks,
            Pulse01: _p2RhythmPulse,
            Active: rhythmActive
        );

        starFormSnap = new EffectDrawing.AbyssMinaStarFormSnapshot(
            Active: _p2MinaStarFormActive && _p2MinaStarFormIntensity > 0.02f,
            PositionWorld: NPC.Center,
            Velocity: NPC.velocity,
            Intensity: _p2MinaStarFormIntensity,
            TrailCount: _p2MinaStarTrailCount
        );
    }
}
