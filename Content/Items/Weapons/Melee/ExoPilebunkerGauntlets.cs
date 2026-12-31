#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Управляет гидравлическими экзо-кастетами Exo Pilebunker Gauntlets (Post-Exo Mechs / Draedon · Тир 9 #4/5 · Melee · v94):
/// - Эффекты на КАЖДОЕ движение (шаги, прыжки, приземления, дэши, зависание, холостой заряд — кольца, искры, иглы и послеобразы!);
/// - ЛКМ: 5-шаговое комбо (Левый хук -> Правый хук -> Прямой левый джеб -> Прямой правый кросс -> 0.3с задержка и сокрушительный апперкот);
///   каждый удар выбрасывает сверхзвуковой конус энергии + ДВОЙНОЙ ОБРАТНЫЙ SHOCKWAVE в персонажа + parallaxNeedle + партиклы!
/// - Навыки (удержание ПКМ -> отпускание или глобальные бинды Weapon Skill 1–4):
///   1. Hydraulic Weave Rush (5с КД • 45 MP): сверхбыстрый рывок в курсор с огибанием снарядов (игрок уязвим!),
///      остаточный shockwave + parallaxNeedle назад из точки старта -> сокрушительный удар вперёд по курсору;
///   2. Parabolic Apex Dive (6с КД • 55 MP): резкий нырок по параболе к курсору -> зависание в вершине на 1.0с в ожидании ЛКМ
///      -> при подтверждении ЛКМ взрывной рывок и пробивной выпад в точку курсора;
///   3. Skybreaker Warp-Uppercut (18с КД • 110 MP): 0.3с замах -> взлёт вверх с кучей партиклов -> резкий телепорт ПОД босса ->
///      0.2с полёта вверх -> сокрушительный апперкот (фонтан партиклов и энергии вверх из босса И из точки удара) ->
///      безопасный телепорт с огибанием снарядов минимум на 700px от босса!
///   4. Twin Pilebunker Lasers (40с КД • 140 MP): 1-е нажатие кидает левую перчатку в курсор, 2-е — правую -> через 0.7с обе
///      включают 2 мощнейших лазера, ведущихся по курсору до 5.0с, а игрок получает +50% movement (отзывчивость) и +25% MS!
/// </summary>
public sealed class ExoPilebunkerGauntletsPlayer : ModPlayer
{
    public const int SkillWeaveRush = 0;        // 5с КД • 45 MP
    public const int SkillParabolicDive = 1;    // 6с КД • 55 MP
    public const int SkillSkybreaker = 2;       // 18с КД • 110 MP
    public const int SkillTwinLasers = 3;       // 40с КД • 140 MP (2 броска -> 0.7с заряд -> до 5.0с 2 лазера!)

    public static readonly int[] SkillCooldownTicks = new int[] { 5 * 60, 6 * 60, 18 * 60, 40 * 60 };
    public static readonly int[] SkillManaCosts = new int[] { 45, 55, 110, 140 };

    public const int SecondThrowWindowTicks = 6 * 60; // 6с окно для броска второй перчатки

    private static readonly Color ExoDark = new(4, 22, 24);
    private static readonly Color ExoMint = new(28, 255, 178);
    private static readonly Color ExoCyan = new(36, 232, 255);
    private static readonly Color ExoGold = new(255, 198, 56);
    private static readonly Color ExoCore = new(234, 255, 250);

    public readonly WeaponSkillWheelController SkillWheel = new();

    private WeaponSwapCooldownTracker _swapCdTracker;
    private readonly int[] _skillCds = new int[4];

    // Активные состояния перчаток (оверрайд поз во время ударов / скрытие при броске в Навыке 4)
    private int _leftPoseTicks;
    private Vector2 _leftPoseWorld;
    private float _leftPoseRot;
    private float _leftPoseScale = 0.36f;

    private int _rightPoseTicks;
    private Vector2 _rightPoseWorld;
    private float _rightPoseRot;
    private float _rightPoseScale = 0.36f;

    // Статус Навыка 4 (брошенные перчатки и бафф +50% movement / +25% MS)
    private int _awaitingSecondGauntletTicks;
    private int _twinLaserBuffTicks;
    private int _twinLaserTimeLeftTicks;

    // Защитное окно ТОЛЬКО для финала/безопасного ухода Skybreaker (в Навыке 1 игрок остаётся УЯЗВИМ!)
    private int _safeEscapeImmuneTicks;
    private int _shadowTicks;

    // 4-шаговый счётчик комбо + сохранённый Апперкот на 2.0с (120 тиков, сохраняется после Weave Rush!)
    private int _comboStep;
    private int _comboDecayTicks;
    private int _savedUppercutTicks;

    // Окно безопасного телепорта, если Апперкот применяется после Apex Dive (3.0с = 180 тиков)
    private int _apexDiveEscapeWindowTicks;
    private Vector2 _apexDiveThreatPos;
    private int _apexDiveThreatNpcIdx = -1;

    // Подсветка и энергетические эффекты перчаток при ударах и навыках
    private int _leftAuraTicks;
    private int _rightAuraTicks;
    private int _skillAuraTicks;
    private float _leftAuraPower;
    private float _rightAuraPower;
    private float _skillAuraPower;
    private bool _skillAuraGold;

    // Детектор движений и ЛЮБЫХ дэшей (ванильных, Calamity, Vector of Perdition и др.!)
    private bool _wasOnGround;
    private int _prevDashDelay;
    private int _prevDashTime;
    private Vector2 _prevVelocity;
    private Vector2 _prevCenter;
    private float _prevSpeed;
    private int _stepFxCounter;
    private int _dashPunchCdTicks;
    private int _justHurtTicks;
    private int _ownWarpGraceTicks;

    public int HitFlashTicks { get; private set; }
    public float HitFlashPower { get; private set; }

    public bool IsTwinLaserBuffActive => _twinLaserBuffTicks > 0;
    public int TwinLaserTimeLeftTicks => _twinLaserTimeLeftTicks;
    public bool IsAwaitingSecondGauntlet => _awaitingSecondGauntletTicks > 0 && HasThrownGauntlet(0) && !HasThrownGauntlet(1);
    public bool HasSavedUppercut => _savedUppercutTicks > 0;
    public int SavedUppercutTicksLeft => _savedUppercutTicks;

    public bool IsTwinLaserFiring
    {
        get
        {
            if (_twinLaserBuffTicks > 0)
                return true;
            int t = ModContent.ProjectileType<ExoThrownLaserGauntlet>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == Player.whoAmI && p.type == t
                    && p.ModProjectile is ExoThrownLaserGauntlet g && g.IsFiringLaser)
                    return true;
            }
            return false;
        }
    }

    public void SaveUppercutWindow(int ticks = 120) =>
        _savedUppercutTicks = Math.Max(_savedUppercutTicks, ticks);

    public int AdvanceGauntletComboStep()
    {
        if (_savedUppercutTicks > 0)
        {
            _comboStep = 0;
        _comboDecayTicks = 0;
        _savedUppercutTicks = 0;
            _comboStep = 0;
            _comboDecayTicks = 0;
            return 4; // 500% Апперкот!
        }

        if (_comboDecayTicks <= 0)
            _comboStep = 0;

        int cur = _comboStep;
        _comboDecayTicks = 74;
        if (cur >= 3)
        {
            _comboStep = 0;
            _savedUppercutTicks = 120; // Сохраняем 500% Апперкот в комбо ровно на 2.0 сек!
        }
        else
        {
            _comboStep = cur + 1;
        }
        return cur;
    }

    public void NotifyOwnWarp(int graceTicks = 5) =>
        _ownWarpGraceTicks = Math.Max(_ownWarpGraceTicks, graceTicks);

    public bool HasApexDiveEscapeWindow => _apexDiveEscapeWindowTicks > 0;
    public int ApexDiveEscapeTicksLeft => _apexDiveEscapeWindowTicks;

    public void NotifyApexDiveCompleted(Vector2 threatPos, int threatNpcIdx = -1, int windowTicks = 42)
    {
        // Строго 0.70с (42 тика) на применение Апперкота после Apex Dive, иначе телепорт не сработает!
        _apexDiveEscapeWindowTicks = Math.Max(_apexDiveEscapeWindowTicks, windowTicks);
        _apexDiveThreatPos = threatPos;
        _apexDiveThreatNpcIdx = threatNpcIdx;
    }

    public bool TryConsumeApexDiveEscape(out Vector2 threatPos, out int threatNpcIdx)
    {
        if (_apexDiveEscapeWindowTicks <= 0)
        {
            threatPos = Vector2.Zero;
            threatNpcIdx = -1;
            return false;
        }
        _apexDiveEscapeWindowTicks = 0;
        threatPos = _apexDiveThreatPos;
        threatNpcIdx = _apexDiveThreatNpcIdx;
        _apexDiveThreatNpcIdx = -1;
        return true;
    }

    /// <summary>
    /// Включает яркую подсветку и энергетическую ауру на одной или обеих перчатках при ударе или навыке!
    /// </summary>
    public void TriggerGauntletAura(bool left, bool right, float power01 = 1.0f, int ticks = 16, bool isSkillOverdrive = false)
    {
        float p = Math.Clamp(power01, 0.35f, 1.45f);
        if (left)
        {
            _leftAuraTicks = Math.Max(_leftAuraTicks, ticks);
            _leftAuraPower = MathF.Max(_leftAuraPower, p);
        }
        if (right)
        {
            _rightAuraTicks = Math.Max(_rightAuraTicks, ticks);
            _rightAuraPower = MathF.Max(_rightAuraPower, p);
        }
        if (isSkillOverdrive)
        {
            _skillAuraTicks = Math.Max(_skillAuraTicks, ticks);
            _skillAuraPower = MathF.Max(_skillAuraPower, p);
            _skillAuraGold = true;
        }
    }

    public float GetHandAura01(bool isRightHand, out bool isGold)
    {
        int hTicks = isRightHand ? _rightAuraTicks : _leftAuraTicks;
        float hPwr = isRightHand ? _rightAuraPower : _leftAuraPower;
        float handVal = Math.Clamp(hTicks / 16f, 0f, 1f) * Math.Clamp(hPwr, 0.5f, 1.35f);
        float skillVal = Math.Clamp(_skillAuraTicks / 18f, 0f, 1f) * Math.Clamp(_skillAuraPower, 0.5f, 1.35f);
        float flashVal = Math.Clamp(HitFlashTicks / 12f, 0f, 1f) * HitFlashPower;

        isGold = (_skillAuraTicks > 0 && _skillAuraGold) || HitFlashPower >= 1.05f;
        return Math.Clamp(MathF.Max(handVal, MathF.Max(skillVal, flashVal)), 0f, 1.35f);
    }

    public bool HasActiveSkillHoldout =>
        Player.ownedProjectileCounts[ModContent.ProjectileType<ExoGauntletWeaveRushHoldout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<ExoGauntletParabolicDiveHoldout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<ExoGauntletSkybreakerHoldout>()] > 0;

    public bool IsParabolicApexWaiting
    {
        get
        {
            int t = ModContent.ProjectileType<ExoGauntletParabolicDiveHoldout>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == Player.whoAmI && p.type == t
                    && p.ModProjectile is ExoGauntletParabolicDiveHoldout dive && dive.IsHoveringAtApex)
                    return true;
            }
            return false;
        }
    }

    public bool HasThrownGauntlet(int handIndex)
    {
        int t = ModContent.ProjectileType<ExoThrownLaserGauntlet>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == t && (int)p.ai[0] == handIndex)
                return true;
        }
        return false;
    }

    public int GetSkillCooldown(int slot)
    {
        if (slot == SkillTwinLasers && IsAwaitingSecondGauntlet)
            return 0; // 2-я перчатка кидается сразу!
        return (slot >= 0 && slot < 4) ? _skillCds[slot] : 0;
    }

    public void GrantSafeEscapeImmunity(int ticks)
    {
        _safeEscapeImmuneTicks = Math.Max(_safeEscapeImmuneTicks, ticks);
        if (ticks > 0)
            Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, ticks));
    }

    public void KeepKineticAfterimages(int ticks = 8) =>
        _shadowTicks = Math.Max(_shadowTicks, ticks);

    public void ReportTwinLaserBuff(int timeLeftTicks, int buffTicks = 5)
    {
        _twinLaserBuffTicks = Math.Max(_twinLaserBuffTicks, buffTicks);
        _twinLaserTimeLeftTicks = Math.Max(_twinLaserTimeLeftTicks, timeLeftTicks);
        KillActiveComboHoldouts();
    }

    public void TriggerHitFlash(float power01 = 0.85f)
    {
        HitFlashTicks = Math.Max(HitFlashTicks, power01 >= 1.0f ? 14 : 10);
        HitFlashPower = MathF.Max(HitFlashPower, Math.Clamp(power01, 0.4f, 1.3f));
    }

    public void ReportGauntletPose(bool isRightHand, Vector2 worldCenter, float rot, float scale = 0.38f, int ticks = 2)
    {
        if (isRightHand)
        {
            _rightPoseTicks = Math.Max(_rightPoseTicks, ticks);
            _rightPoseWorld = worldCenter;
            _rightPoseRot = rot;
            _rightPoseScale = scale;
        }
        else
        {
            _leftPoseTicks = Math.Max(_leftPoseTicks, ticks);
            _leftPoseWorld = worldCenter;
            _leftPoseRot = rot;
            _leftPoseScale = scale;
        }
    }

    public void GetGauntletDrawPose(bool isRightHand, out Vector2 worldCenter, out float rot, out float scale)
    {
        if (isRightHand && _rightPoseTicks > 0)
        {
            worldCenter = _rightPoseWorld;
            rot = _rightPoseRot;
            scale = _rightPoseScale;
            return;
        }
        if (!isRightHand && _leftPoseTicks > 0)
        {
            worldCenter = _leftPoseWorld;
            rot = _leftPoseRot;
            scale = _leftPoseScale;
            return;
        }

        // Точная экзо-стойка: обе руки компактно подтянуты под массивные манжеты, перчатки полностью закрывают предплечья!
        float time = Main.GlobalTimeWrappedHourly;
        int dir = Player.direction;
        float bob = MathF.Sin(time * 5.0f + (isRightHand ? 0f : 1.9f)) * 1.8f;
        float velTilt = Math.Clamp(Player.velocity.X * 0.020f, -0.26f, 0.26f);

        if (isRightHand)
        {
            // Дальняя (ведущая) рука — чуть выдвинута вперёд, чтобы перчатка полностью вышла из-за силуэта персонажа!
            float backArmRot = (-0.54f + MathF.Sin(time * 4.2f) * 0.04f) * dir;
            Vector2 handPos = Player.GetBackHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, backArmRot);
            worldCenter = handPos + new Vector2(4.5f * dir, -0.5f + bob);
            rot = dir >= 0 ? (0.18f + velTilt) : (-0.18f + velTilt);
            scale = 0.31f;
        }
        else
        {
            // Ближняя рука (рисуется ПОВЕРХ ArmOverItem!) — чуть повернута внутрь, манжета полностью скрывает руку персонажа!
            float frontArmRot = (0.04f + MathF.Sin(time * 4.2f + 1.8f) * 0.04f) * dir;
            Vector2 handPos = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Quarter, frontArmRot);
            worldCenter = handPos + new Vector2(1.5f * dir, -0.5f + bob);
            rot = dir >= 0 ? (-0.10f + velTilt) : (0.10f + velTilt);
            scale = 0.30f;
        }
    }

    public bool TryCastSkill(int slot)
    {
        if (slot < 0 || slot >= 4 || Player.whoAmI != Main.myPlayer)
            return false;

        Item held = Player.HeldItem;
        int dmg = Player.GetWeaponDamage(held);
        float kb = Player.GetWeaponKnockback(held);
        IEntitySource src = Player.GetSource_ItemUse(held);
        Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);

        // НАВЫК 4: Двухступенчатый бросок перчаток (1-я -> 2-я -> через 0.7с оба лазера на 5.0с, КД 40с!)
        if (slot == SkillTwinLasers)
        {
            // Бросок 2-й перчатки (без затрат доп. маны, мгновенно запускает 0.7с синхронизацию и КД 40с!)
            if (IsAwaitingSecondGauntlet)
            {
                _awaitingSecondGauntletTicks = 0;
                _skillCds[SkillTwinLasers] = SkillCooldownTicks[SkillTwinLasers]; // 40с КД!

                Vector2 drop2 = Main.MouseWorld;
                Vector2 d2 = drop2 - Player.MountedCenter;
                if (d2.Length() > 950f)
                    drop2 = Player.MountedCenter + Vector2.Normalize(d2) * 950f;

                int p2Idx = Projectile.NewProjectile(
                    src,
                    Player.MountedCenter + aim * 24f,
                    (drop2 - Player.MountedCenter).SafeNormalize(aim) * 44f,
                    ModContent.ProjectileType<ExoThrownLaserGauntlet>(),
                    dmg, kb * 1.4f, Player.whoAmI,
                    ai0: 1f, // Правая перчатка (#2)
                    ai1: drop2.X,
                    ai2: drop2.Y
                );

                // Сигнализируем первой перчатке начать синхронный 0.7с заряд -> 5.0с двойной лазер!
                int tThrown = ModContent.ProjectileType<ExoThrownLaserGauntlet>();
                for (int i = 0; i < Main.maxProjectiles; i++)
                {
                    Projectile p = Main.projectile[i];
                    if (p.active && p.owner == Player.whoAmI && p.type == tThrown && p.ModProjectile is ExoThrownLaserGauntlet g)
                        g.BeginSynchronizedLaserSequence(partnerIdx: i == p2Idx ? FindThrownGauntletIdx(0) : p2Idx);
                }

                TriggerGauntletAura(true, true, 1.25f, 22, isSkillOverdrive: true);
                ExoGauntletsFxSystem.EmitShockRing(Player.MountedCenter, 220f, isReverse: false, isOverdrive: true, maxAge: 18);
                if (!Main.dedServ)
                {
                    EffectDrawing.PlayHydraulicPunchSound(Player.MountedCenter, pitchShift: 0.25f, volume: 0.96f, isHeavy: true);
                    CombatText.NewText(Player.Hitbox, ExoGold, "✦ GAUNTLET #2 DEPLOYED — TWIN LASERS IN 0.7s! ✦", dramatic: true);
                }
                return true;
            }

            if (_skillCds[SkillTwinLasers] > 0 || HasThrownGauntlet(0) || HasThrownGauntlet(1))
                return false;

            int mana4 = SkillManaCosts[SkillTwinLasers];
            if (!Player.CheckMana(mana4, pay: true))
            {
                if (!Main.dedServ)
                    CombatText.NewText(Player.Hitbox, ExoCyan, $"Need {mana4} Mana!");
                return false;
            }

            Player.manaRegenDelay = (int)Player.maxRegenDelay;
            _awaitingSecondGauntletTicks = SecondThrowWindowTicks;

            Vector2 drop1 = Main.MouseWorld;
            Vector2 d1 = drop1 - Player.MountedCenter;
            if (d1.Length() > 950f)
                drop1 = Player.MountedCenter + Vector2.Normalize(d1) * 950f;

            Projectile.NewProjectile(
                src,
                Player.MountedCenter + aim * 24f,
                (drop1 - Player.MountedCenter).SafeNormalize(aim) * 44f,
                ModContent.ProjectileType<ExoThrownLaserGauntlet>(),
                dmg, kb * 1.4f, Player.whoAmI,
                ai0: 0f, // Левая перчатка (#1)
                ai1: drop1.X,
                ai2: drop1.Y
            );

            TriggerGauntletAura(true, false, 1.15f, 18, isSkillOverdrive: true);
            ExoGauntletsFxSystem.EmitShockRing(Player.MountedCenter, 190f, isReverse: false, isOverdrive: false, maxAge: 16);
            if (!Main.dedServ)
            {
                EffectDrawing.PlayHydraulicPunchSound(Player.MountedCenter, pitchShift: 0.16f, volume: 0.92f, isHeavy: false);
                CombatText.NewText(Player.Hitbox, ExoMint, "✦ GAUNTLET #1 LOCKED — RECAST FOR #2 & TWIN LASERS! ✦", dramatic: true);
            }
            return true;
        }

        // Во время активных лазеров игрок не может атаковать!
        if (IsTwinLaserFiring)
            return false;

        // Остальные навыки (1–3)
        if (_skillCds[slot] > 0 || HasActiveSkillHoldout)
            return false;

        int manaCost = SkillManaCosts[slot];
        if (!Player.CheckMana(manaCost, pay: true))
        {
            if (!Main.dedServ)
                CombatText.NewText(Player.Hitbox, ExoCyan, $"Need {manaCost} Mana!");
            return false;
        }

        _skillCds[slot] = SkillCooldownTicks[slot];
        Player.manaRegenDelay = (int)Player.maxRegenDelay;
        KillActiveComboHoldouts();

        TriggerGauntletAura(true, true, 1.25f, 24, isSkillOverdrive: true);
        switch (slot)
        {
            case SkillWeaveRush:
                Projectile.NewProjectile(
                    src, Player.MountedCenter, aim,
                    ModContent.ProjectileType<ExoGauntletWeaveRushHoldout>(),
                    dmg, kb * 1.7f, Player.whoAmI,
                    ai0: Main.MouseWorld.X, ai1: Main.MouseWorld.Y, ai2: held.type
                );
                break;

            case SkillParabolicDive:
                Projectile.NewProjectile(
                    src, Player.MountedCenter, aim,
                    ModContent.ProjectileType<ExoGauntletParabolicDiveHoldout>(),
                    dmg, kb * 1.8f, Player.whoAmI,
                    ai0: Main.MouseWorld.X, ai1: Main.MouseWorld.Y, ai2: held.type
                );
                break;

            case SkillSkybreaker:
                Projectile.NewProjectile(
                    src, Player.MountedCenter, aim,
                    ModContent.ProjectileType<ExoGauntletSkybreakerHoldout>(),
                    dmg, kb * 2.2f, Player.whoAmI,
                    ai0: held.type
                );
                break;
        }

        return true;
    }

    private int FindThrownGauntletIdx(int handIndex)
    {
        int t = ModContent.ProjectileType<ExoThrownLaserGauntlet>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == t && (int)p.ai[0] == handIndex)
                return i;
        }
        return -1;
    }

    private void KillActiveComboHoldouts()
    {
        int comboT = ModContent.ProjectileType<ExoGauntletComboHoldout>();
        int dashT = ModContent.ProjectileType<ExoGauntletDashPunchHoldout>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && (p.type == comboT || p.type == dashT))
                p.Kill();
        }
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_safeEscapeImmuneTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (_safeEscapeImmuneTicks > 0)
            return false;
        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (_safeEscapeImmuneTicks > 0)
            return true;
        return base.FreeDodge(info);
    }

    public override void OnHurt(Player.HurtInfo info) =>
        _justHurtTicks = Math.Max(_justHurtTicks, 8);

    public override void ResetEffects()
    {
        // КД тикает только пока оружие в руках (WeaponSwapCooldownTracker в PostUpdate!)

        if (_leftPoseTicks > 0) _leftPoseTicks--;
        if (_rightPoseTicks > 0) _rightPoseTicks--;
        if (_safeEscapeImmuneTicks > 0) _safeEscapeImmuneTicks--;
        if (_shadowTicks > 0) _shadowTicks--;
        if (_dashPunchCdTicks > 0) _dashPunchCdTicks--;
        if (_savedUppercutTicks > 0) _savedUppercutTicks--;
        if (_comboDecayTicks > 0)
        {
            _comboDecayTicks--;
            if (_comboDecayTicks == 0) _comboStep = 0;
        }
        if (_justHurtTicks > 0) _justHurtTicks--;
        if (_ownWarpGraceTicks > 0) _ownWarpGraceTicks--;
        if (_apexDiveEscapeWindowTicks > 0) _apexDiveEscapeWindowTicks--;
        if (_leftAuraTicks > 0) { _leftAuraTicks--; if (_leftAuraTicks == 0) _leftAuraPower = 0f; }
        if (_rightAuraTicks > 0) { _rightAuraTicks--; if (_rightAuraTicks == 0) _rightAuraPower = 0f; }
        if (_skillAuraTicks > 0) { _skillAuraTicks--; if (_skillAuraTicks == 0) { _skillAuraPower = 0f; _skillAuraGold = false; } }
        if (_twinLaserBuffTicks > 0)
        {
            _twinLaserBuffTicks--;
            if (_twinLaserBuffTicks == 0) _twinLaserTimeLeftTicks = 0;
        }
        if (_awaitingSecondGauntletTicks > 0)
        {
            _awaitingSecondGauntletTicks--;
            if (_awaitingSecondGauntletTicks == 0 && _skillCds[SkillTwinLasers] <= 0)
                _skillCds[SkillTwinLasers] = 10 * 60; // Если не кинул вторую перчатку за 6с -> мягкий возврат с 10с КД
        }
        if (HitFlashTicks > 0)
        {
            HitFlashTicks--;
            if (HitFlashTicks == 0) HitFlashPower = 0f;
        }
    }

    public override void PostUpdateEquips()
    {
        if (IsTwinLaserBuffActive)
        {
            // Навык 4: +25% MS и +50% movement (отзывчивость управления)!
            Player.moveSpeed += 0.25f;
            Player.maxRunSpeed *= 1.25f;
            Player.accRunSpeed *= 1.25f;
            Player.wingAccRunSpeed *= 1.25f;
            Player.runAcceleration *= 2.55f;
            Player.runSlowdown *= 2.75f;
        }
    }

    public override void PostUpdate()
    {
        if (_shadowTicks > 0 || IsTwinLaserBuffActive)
        {
            Player.armorEffectDrawShadow = true;
            Player.armorEffectDrawShadowEOCShield = true;
        }

        // +50% movement (резкая отзывчивость разворота и торможения) пока работают двойные лазеры Навыка 4!
        if (IsTwinLaserBuffActive && Player.active && !Player.dead && !Player.mount.Active && Player.dashDelay <= 0 && !HasActiveSkillHoldout)
        {
            float targetMaxX = MathF.Max(Player.accRunSpeed, Player.maxRunSpeed);
            if (Player.controlLeft && !Player.controlRight)
            {
                if (Player.velocity.X > 0f) Player.velocity.X *= 0.26f;
                Player.velocity.X = MathHelper.Lerp(Player.velocity.X, -targetMaxX, 0.34f);
            }
            else if (Player.controlRight && !Player.controlLeft)
            {
                if (Player.velocity.X < 0f) Player.velocity.X *= 0.26f;
                Player.velocity.X = MathHelper.Lerp(Player.velocity.X, targetMaxX, 0.34f);
            }
            else if (MathF.Abs(Player.velocity.X) <= targetMaxX * 1.15f)
            {
                Player.velocity.X *= 0.44f;
                if (MathF.Abs(Player.velocity.X) < 0.15f) Player.velocity.X = 0f;
            }
        }

        int itemType = ModContent.ItemType<ExoPilebunkerGauntlets>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;
        _swapCdTracker.Update(holding, _skillCds, SkillCooldownTicks);
        if (!holding)
        {
            SkillWheel.Close();
            _wasOnGround = Player.velocity.Y == 0f;
            _prevDashDelay = Player.dashDelay;
            _prevDashTime = Player.dashTime;
            _prevVelocity = Player.velocity;
            _prevCenter = Player.MountedCenter;
            _prevSpeed = Player.velocity.Length();
            return;
        }

        if (Player.whoAmI == Main.myPlayer && !Player.CCed)
        {
            int pressedHotkey = WeaponSkillKeybindSystem.GetJustPressedSlot(maxSlots: 4);
            if (pressedHotkey >= 0)
            {
                SkillWheel.Close();
                TryCastSkill(pressedHotkey);
            }

            bool wheelAllowed = !HasActiveSkillHoldout;
            if (SkillWheel.Update(Player, wheelAllowed, slotCount: 4, out int confirmedSlot))
                TryCastSkill(confirmedSlot);
        }

        // В покое выравниваем обе руки под перчатки, чтобы они сидели точно на кистях!
        bool hasAnyPunch = HasActiveSkillHoldout
            || Player.ownedProjectileCounts[ModContent.ProjectileType<ExoGauntletComboHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<ExoGauntletDashPunchHoldout>()] > 0;
        if (!hasAnyPunch)
        {
            float tIdle = Main.GlobalTimeWrappedHourly;
            int d = Player.direction;
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.54f + MathF.Sin(tIdle * 4.2f) * 0.04f) * d);
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Quarter, (0.04f + MathF.Sin(tIdle * 4.2f + 1.8f) * 0.04f) * d);
        }

        // УНИВЕРСАЛЬНЫЙ ДЕТЕКТОР ЛЮБОГО ДЭША (ванильный, Calamity dashDelay<0, Vector of Perdition / кастомные импульсы и блинк-дэши!)
        bool onGround = MathF.Abs(Player.velocity.Y) < 0.05f;
        float curSpeed = Player.velocity.Length();
        float velJump = (Player.velocity - _prevVelocity).Length();
        float posJump = _prevCenter != Vector2.Zero ? Vector2.Distance(Player.MountedCenter, _prevCenter) : 0f;

        bool vanillaOrModDash =
            Player.timeSinceLastDashStarted == 1
            || (Player.dashDelay != 0 && _prevDashDelay == 0)
            || (Player.dashDelay < 0 && _prevDashDelay >= 0)
            || (Player.dashTime != 0 && _prevDashTime == 0 && curSpeed > 8.5f);
        bool velocityImpulseDash =
            !HasActiveSkillHoldout && !Player.mount.Active && !Player.pulley && _justHurtTicks <= 0 && _ownWarpGraceTicks <= 0
            && velJump >= 8.5f && curSpeed >= 13.0f && MathF.Abs(Player.velocity.X) >= 8.5f;
        bool blinkAccessoryDash =
            !HasActiveSkillHoldout && !Player.mount.Active && _justHurtTicks <= 0 && _ownWarpGraceTicks <= 0
            && posJump >= 70f && posJump <= 1400f;

        bool startedDash = vanillaOrModDash || velocityImpulseDash || blinkAccessoryDash;
        if (startedDash)
        {
            Vector2 dDir = blinkAccessoryDash
                ? (Player.MountedCenter - _prevCenter).SafeNormalize(Vector2.UnitX * Player.direction)
                : (Player.velocity.LengthSquared() > 4f
                    ? Vector2.Normalize(Player.velocity)
                    : Vector2.UnitX * Player.direction);

            if (!Main.dedServ)
            {
                ExoGauntletsFxSystem.EmitShockRing(Player.MountedCenter, 165f, isReverse: false, isOverdrive: true, maxAge: 16, velocityWorld: -dDir * 9.5f, startScale: 0.44f);
                ExoGauntletsFxSystem.EmitMach3DWave(Player.MountedCenter, -dDir, 10.5f, 22f, 128f, isGold: true, maxAge: 15);
                EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter, 14, 14f, 46f, ExoCyan, ExoCore, 0.87f, 6, 14, 1.18f, coneAngle: (-dDir).ToRotation(), coneSpread: 0.72f);
                KeepKineticAfterimages(12);
            }

            // Совершаем мощный удар вперёд (если не активны Twin Lasers и нет другого скилла!)
            if (Player.whoAmI == Main.myPlayer && _dashPunchCdTicks <= 0 && !HasActiveSkillHoldout && !IsTwinLaserFiring && !Player.CCed)
            {
                _dashPunchCdTicks = 20;
                KillActiveComboHoldouts();
                Item held = Player.HeldItem;
                int dmg = Player.GetWeaponDamage(held);
                float kb = Player.GetWeaponKnockback(held);
                Projectile.NewProjectile(
                    Player.GetSource_ItemUse(held),
                    Player.MountedCenter,
                    dDir,
                    ModContent.ProjectileType<ExoGauntletDashPunchHoldout>(),
                    dmg,
                    kb * 1.45f,
                    Player.whoAmI,
                    ai0: held.type
                );
            }
        }

        // ЭФФЕКТЫ НА КАЖДЫЙ ЧИХ И КАЖДОЕ ДВИЖЕНИЕ (бег, прыжок, приземление, заряд рук)!
        if (!Main.dedServ)
        {
            Lighting.AddLight(Player.MountedCenter, new Vector3(0.24f, 1.0f, 0.78f));

            // Втягивание острых частиц parallaxNeedle вокруг активных перчаток при ударах и навыках (вместо засвета!)
            if (Main.GameUpdateCount % 2 == 0)
            {
                for (int h = 0; h < 2; h++)
                {
                    bool isRight = (h == 1);
                    if (HasThrownGauntlet(h))
                        continue;
                    float a01 = GetHandAura01(isRight, out bool isGold);
                    if (a01 <= 0.10f)
                        continue;
                    GetGauntletDrawPose(isRight, out Vector2 gPos, out _, out _);
                    int nCnt = a01 > 0.75f ? 3 : 2;
                    EffectDrawing.SpawnInwardParallaxNeedles(gPos, nCnt, 46f, 118f + a01 * 28f, isGold: isGold, scaleMult: 0.92f + a01 * 0.25f);
                }
            }

            // 1. Взрывной гидравлический импульс при ПРЫЖКЕ!
            if (_wasOnGround && !onGround && Player.velocity.Y < -3.5f)
            {
                ExoGauntletsFxSystem.EmitMach3DWave(Player.Bottom, Vector2.UnitY, 2.5f, 16f, 84f, isGold: false, maxAge: 14);
                EffectDrawing.SpawnExoGauntletBurst(Player.Bottom, 8, 3.5f, 11f);
                EffectDrawing.SpawnParallaxNeedleWave(Player.Bottom, 8, 10f, 32f, ExoMint, ExoCore, 0.87f, 6, 13, 1.05f, coneAngle: MathHelper.PiOver2, coneSpread: 1.0f);
            }
            // 2. Ударная микро-волна при ПРИЗЕМЛЕНИИ!
            else if (!_wasOnGround && onGround && _prevSpeed > 5.5f)
            {
                ExoGauntletsFxSystem.EmitShockRing(Player.Bottom, 118f, isReverse: false, isOverdrive: false, maxAge: 14);
                ExoGauntletsFxSystem.EmitMach3DWave(Player.Bottom, -Vector2.UnitY, 1.5f, 20f, 96f, isGold: true, maxAge: 14);
                EffectDrawing.SpawnExoGauntletBurst(Player.Bottom, 10, 4f, 13f);
            }

            // 3. Бег / полёт: ритмичные искры дюз с запястий и ног!
            if (curSpeed > 3.2f)
            {
                _stepFxCounter++;
                Vector2 back = -Vector2.Normalize(Player.velocity);
                if (_stepFxCounter % 3 == 0)
                {
                    ParticleSystem.Spawn(
                        _stepFxCounter % 6 == 0 ? EffectDrawing.ExoGauntletGoldSpark : EffectDrawing.ExoGauntletPlasmaOrb,
                        Player.MountedCenter + Main.rand.NextVector2Circular(14f, 16f),
                        back * Main.rand.NextFloat(3.5f, 9.5f),
                        Main.rand.NextFloat(0.45f, 0.92f), 14
                    );
                }
                if (onGround && _stepFxCounter % 11 == 0)
                {
                    ExoGauntletsFxSystem.EmitMach3DWave(Player.Bottom, back, 3.0f, 10f, 46f, isGold: false, maxAge: 11);
                }
            }
            else if (Main.GameUpdateCount % 5 == 0)
            {
                GetGauntletDrawPose(Main.GameUpdateCount % 10 == 0, out Vector2 gPos, out _, out _);
                ParticleSystem.Spawn(
                    Main.rand.NextBool(3) ? EffectDrawing.ExoGauntletGoldSpark : EffectDrawing.ExoGauntletHexShard,
                    gPos + Main.rand.NextVector2Circular(8f, 8f),
                    new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-2.8f, -0.8f)),
                    Main.rand.NextFloat(0.40f, 0.78f), 14
                );
            }
        }

        _wasOnGround = onGround;
        _prevDashDelay = Player.dashDelay;
        _prevDashTime = Player.dashTime;
        _prevVelocity = Player.velocity;
        _prevCenter = Player.MountedCenter;
        _prevSpeed = curSpeed;
    }

    public override void UpdateDead()
    {
        _swapCdTracker.ResetToFullCooldowns(_skillCds, SkillCooldownTicks);
        _leftPoseTicks = 0;
        _rightPoseTicks = 0;
        _awaitingSecondGauntletTicks = 0;
        _twinLaserBuffTicks = 0;
        _twinLaserTimeLeftTicks = 0;
        _safeEscapeImmuneTicks = 0;
        _shadowTicks = 0;
        _dashPunchCdTicks = 0;
        _savedUppercutTicks = 0;
        _justHurtTicks = 0;
        _ownWarpGraceTicks = 0;
        _apexDiveEscapeWindowTicks = 0;
        _apexDiveThreatNpcIdx = -1;
        _leftAuraTicks = 0; _rightAuraTicks = 0; _skillAuraTicks = 0;
        _leftAuraPower = 0f; _rightAuraPower = 0f; _skillAuraPower = 0f; _skillAuraGold = false;
        HitFlashTicks = 0;
        HitFlashPower = 0f;
        SkillWheel.Close();
    }

    public override void OnEnterWorld() => UpdateDead();
}

internal static class ExoPilebunkerGauntletsDrawHelper
{
    private static readonly Color ExoMint = new(28, 255, 178);
    private static readonly Color ExoCyan = new(36, 232, 255);
    private static readonly Color ExoGold = new(255, 198, 56);

    public static void DrawHandGauntlet(ref PlayerDrawSet drawInfo, bool isRightHand)
    {
        Player p = drawInfo.drawPlayer;
        var gp = p.GetModPlayer<ExoPilebunkerGauntletsPlayer>();

        // Если перчатка брошена в Навыке 4 -> на руке рисуем только трещащий голографический сокет!
        int handIdx = isRightHand ? 1 : 0;
        if (gp.HasThrownGauntlet(handIdx))
            return;

        gp.GetGauntletDrawPose(isRightHand, out Vector2 worldCenter, out float rot, out float scale);
        string basePath = isRightHand ? ExoPilebunkerGauntlets.RightAssetPath : ExoPilebunkerGauntlets.LeftAssetPath;
        string glowPath = isRightHand ? ExoPilebunkerGauntlets.RightGlowAssetPath : ExoPilebunkerGauntlets.LeftGlowAssetPath;

        Texture2D tex = EffectDrawing.Texture(basePath).Value;
        Texture2D glow = EffectDrawing.Texture(glowPath).Value;
        Vector2 orig = tex.Size() * 0.5f;
        Vector2 scr = worldCenter - Main.screenPosition;
        SpriteEffects fx = p.direction < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        float pulse = 0.88f + 0.14f * MathF.Sin(Main.GlobalTimeWrappedHourly * 6.2f + (isRightHand ? 0f : 2.1f));
        float aura01 = gp.GetHandAura01(isRightHand, out bool isGold);
        Color auraPri = isGold ? ExoGold : ExoMint;
        Color auraSec = isGold ? ExoMint : ExoCyan;

        // 1. Аккуратный чёткий контур при ударах и навыках (БЕЗ слепящего засвета и белого bloom!)
        float softA = Math.Clamp(aura01, 0f, 1.0f);
        if (softA > 0.05f)
        {
            float rimOff = 1.6f;
            Color rimCol = EffectDrawing.Emission(auraPri, 0.42f * softA);
            drawInfo.DrawDataCache.Add(new DrawData(tex, scr + new Vector2(rimOff, 0f), null, rimCol, rot, orig, scale, fx, 0));
            drawInfo.DrawDataCache.Add(new DrawData(tex, scr + new Vector2(-rimOff, 0f), null, rimCol, rot, orig, scale, fx, 0));
            drawInfo.DrawDataCache.Add(new DrawData(tex, scr + new Vector2(0f, rimOff), null, rimCol, rot, orig, scale, fx, 0));
            drawInfo.DrawDataCache.Add(new DrawData(tex, scr + new Vector2(0f, -rimOff), null, rimCol, rot, orig, scale, fx, 0));
        }

        // 2. Основной спрайт перчатки + чистый контрастный _Glow без пересвета!
        Color bodyTint = softA > 0.05f ? Color.Lerp(drawInfo.colorArmorBody, Color.White, softA * 0.25f) : drawInfo.colorArmorBody;
        drawInfo.DrawDataCache.Add(new DrawData(tex, scr, null, bodyTint, rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glow, scr, null, EffectDrawing.Emission(ExoMint, (1.65f + softA * 0.65f) * pulse), rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glow, scr, null, EffectDrawing.Emission(auraSec, (0.68f + softA * 0.45f) * pulse), rot, orig, scale, fx, 0));
    }
}

public sealed class ExoPilebunkerGauntletsBackDrawLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Torso);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f) return false;
        Player p = drawInfo.drawPlayer;
        return p.active && !p.dead && !p.invis && p.HeldItem.type == ModContent.ItemType<ExoPilebunkerGauntlets>();
    }

    // Дальняя/ведущая рука вынесена вперёд перед корпусом!
    protected override void Draw(ref PlayerDrawSet drawInfo) =>
        ExoPilebunkerGauntletsDrawHelper.DrawHandGauntlet(ref drawInfo, isRightHand: true);
}

public sealed class ExoPilebunkerGauntletsFrontDrawLayer : PlayerDrawLayer
{
    // Ближняя рука рисуется ПОВЕРХ ArmOverItem — больше никогда не проваливается в торс персонажа!
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f) return false;
        Player p = drawInfo.drawPlayer;
        return p.active && !p.dead && !p.invis && p.HeldItem.type == ModContent.ItemType<ExoPilebunkerGauntlets>();
    }

    protected override void Draw(ref PlayerDrawSet drawInfo) =>
        ExoPilebunkerGauntletsDrawHelper.DrawHandGauntlet(ref drawInfo, isRightHand: false);
}

public sealed class ExoPilebunkerGauntletsHudOverlay : ModSystem
{
    private static readonly Color ExoDark = new(4, 22, 24);
    private static readonly Color ExoMint = new(28, 255, 178);
    private static readonly Color ExoCyan = new(36, 232, 255);
    private static readonly Color ExoGold = new(255, 198, 56);
    private static readonly Color ExoCore = new(234, 255, 250);
    private static readonly Color MutedTech = new(148, 186, 192);

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Entity Health Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Resource Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.Count;

        layers.Insert(idx, new LegacyGameInterfaceLayer(
            "helluvia01: Exo Pilebunker Gauntlets HUD & Skill Wheel",
            delegate
            {
                DrawHudAndWheel(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawHudAndWheel(SpriteBatch sb)
    {
        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<ExoPilebunkerGauntlets>())
            return;

        var gp = p.GetModPlayer<ExoPilebunkerGauntletsPlayer>();
        DynamicSpriteFont font = FontAssets.MouseText.Value;

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        float nextY = 20f;

        if (gp.HasSavedUppercut && !gp.IsTwinLaserFiring)
        {
            string uTxt = gp.HasApexDiveEscapeWindow
                ? $"✦ 500% UPPERCUT + SAFE WARP ({gp.ApexDiveEscapeTicksLeft / 60f:0.0}s) ✦"
                : $"✦ 500% UPPERCUT PRIMED ({gp.SavedUppercutTicksLeft / 60f:0.0}s) ✦";
            Vector2 uOrig = font.MeasureString(uTxt) * 0.5f;
            Vector2 uPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, uTxt, uPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, uOrig, 0.52f, SpriteEffects.None, 0f);
            sb.DrawString(font, uTxt, uPos, ExoGold, 0f, uOrig, 0.52f, SpriteEffects.None, 0f);
            nextY += 16f;
        }

        if (gp.IsParabolicApexWaiting)
        {
            const string aTxt = "✦ APEX LOCKED — PRESS [LMB] TO PLUNGE STRIKE! ✦";
            Vector2 aOrig = font.MeasureString(aTxt) * 0.5f;
            Vector2 aPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, aTxt, aPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, aOrig, 0.54f, SpriteEffects.None, 0f);
            sb.DrawString(font, aTxt, aPos, ExoGold, 0f, aOrig, 0.54f, SpriteEffects.None, 0f);
            nextY += 16f;
        }

        if (gp.IsAwaitingSecondGauntlet)
        {
            const string s4Txt = "✦ GAUNTLET #1 LOCKED — RECAST SKILL 4 TO THROW #2! ✦";
            Vector2 s4Orig = font.MeasureString(s4Txt) * 0.5f;
            Vector2 s4Pos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, s4Txt, s4Pos + new Vector2(1.2f, 1.2f), Color.Black, 0f, s4Orig, 0.52f, SpriteEffects.None, 0f);
            sb.DrawString(font, s4Txt, s4Pos, ExoMint, 0f, s4Orig, 0.52f, SpriteEffects.None, 0f);
            nextY += 16f;
        }
        else if (gp.IsTwinLaserBuffActive)
        {
            string lTxt = $"✦ TWIN LASERS ONLINE ({gp.TwinLaserTimeLeftTicks / 60f:0.0}s) • +50% MOVE • +25% MS ✦";
            Vector2 lOrig = font.MeasureString(lTxt) * 0.5f;
            Vector2 lPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, lTxt, lPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, lOrig, 0.52f, SpriteEffects.None, 0f);
            sb.DrawString(font, lTxt, lPos, ExoGold, 0f, lOrig, 0.52f, SpriteEffects.None, 0f);
            nextY += 16f;
        }

        bool anyCd = gp.IsAwaitingSecondGauntlet;
        for (int i = 0; i < 4 && !anyCd; i++)
            if (gp.GetSkillCooldown(i) > 0) anyCd = true;

        if (anyCd)
        {
            string[] tags = new string[] { "RUSH", "DIVE", "SKYBREAK", "LASERS" };
            string cdLine = "";
            for (int i = 0; i < 4; i++)
            {
                int cd = gp.GetSkillCooldown(i);
                string kLbl = WeaponSkillKeybindSystem.GetSlotKeyLabel(i);
                if (i > 0) cdLine += "  ";
                if (i == 3 && gp.IsAwaitingSecondGauntlet)
                    cdLine += $"{kLbl}:THROW #2!";
                else
                    cdLine += cd > 0 ? $"{kLbl}:{tags[i]} {cd / 60f:0.0}s" : $"{kLbl}:{tags[i]} RDY";
            }
            Vector2 cOrig = font.MeasureString(cdLine) * 0.5f;
            Vector2 cPos = p.Bottom + new Vector2(0f, nextY + 6f) - Main.screenPosition;
            sb.DrawString(font, cdLine, cPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, cOrig, 0.49f, SpriteEffects.None, 0f);
            sb.DrawString(font, cdLine, cPos, MutedTech, 0f, cOrig, 0.49f, SpriteEffects.None, 0f);
        }

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );

        if (gp.SkillWheel.IsOpen)
        {
            bool wait2 = gp.IsAwaitingSecondGauntlet;
            WeaponSkillSlotDescriptor[] descriptors = new WeaponSkillSlotDescriptor[]
            {
                new("Weave Rush", "5s CD • Bullet-Weave Punch", 45, gp.GetSkillCooldown(0), ExoPilebunkerGauntletsPlayer.SkillCooldownTicks[0], p.statMana >= 45, ExoMint),
                new("Apex Dive", "6s CD • 1s Hover + LMB Lunge", 55, gp.GetSkillCooldown(1), ExoPilebunkerGauntletsPlayer.SkillCooldownTicks[1], p.statMana >= 55, ExoCyan),
                new("Skybreaker", "18s CD • Under-Boss Uppercut", 110, gp.GetSkillCooldown(2), ExoPilebunkerGauntletsPlayer.SkillCooldownTicks[2], p.statMana >= 110, ExoGold),
                new(wait2 ? "Throw #2 Now!" : "Twin Lasers", wait2 ? "0.7s Sync -> 5s Dual Beams" : "40s • 2× Cursor Beams + Buff", wait2 ? 0 : 140, gp.GetSkillCooldown(3), ExoPilebunkerGauntletsPlayer.SkillCooldownTicks[3], wait2 || p.statMana >= 140, ExoCore)
            };
            gp.SkillWheel.Draw(sb, descriptors, ExoDark, ExoMint, ExoCore);
        }
    }
}

/// <summary>
/// Exo Pilebunker Gauntlets — Тир 9 #4/5 (Post-Exo Mechs / Draedon · DamageClass.Melee · v94).
/// </summary>
public sealed class ExoPilebunkerGauntlets : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/ExoPilebunkerGauntlets/ExoPilebunkerGauntlets";
    public const string GlowAssetPath = "helluvia01/Content/Assets/ExoPilebunkerGauntlets/ExoPilebunkerGauntlets_Glow";
    public const string LeftAssetPath = "helluvia01/Content/Assets/ExoPilebunkerGauntlets/ExoPilebunkerGauntlets_Left";
    public const string LeftGlowAssetPath = "helluvia01/Content/Assets/ExoPilebunkerGauntlets/ExoPilebunkerGauntlets_Left_Glow";
    public const string RightAssetPath = "helluvia01/Content/Assets/ExoPilebunkerGauntlets/ExoPilebunkerGauntlets_Right";
    public const string RightGlowAssetPath = "helluvia01/Content/Assets/ExoPilebunkerGauntlets/ExoPilebunkerGauntlets_Right_Glow";

    private static readonly Color ExoMint = new(28, 255, 178);
    private static readonly Color ExoCyan = new(36, 232, 255);
    private static readonly Color ExoGold = new(255, 198, 56);
    private static readonly Color ExoCore = new(234, 255, 250);

    protected override DamageClass DefaultDamageType => DamageClass.Melee;
    protected override int SwingType => ModContent.ProjectileType<ExoGauntletComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: ExoMint,
            SecondaryColor: ExoCyan,
            Intensity: 2.85f,
            Spread: 0.44f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.50f,
            CoreOpacity: 1.55f,
            PulseSpeed: 6.4f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.24f, 1.0f, 0.78f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Red,
        Value = Item.sellPrice(gold: 80),
        Damage = 846, // +20% базового урона перчаток (705 -> 846)
        Crit = 30,
        Knockback = 10.5f,
        UseTicks = 15, // -15% скорости атаки
        AutoReuse = true,

        Grip = new Vector2(128f, 128f),
        TipAngle = 0f,
        Length = 128f,
        Scale = 0.24f,
        HitBox = 44f,

        BladeLight = new Vector3(0.24f, 1.0f, 0.78f),
        SheenColor = ExoMint,
        SwingSound = SoundID.Item71 with { Pitch = 0.16f, PitchVariance = 0.14f, Volume = 0.92f },

        IdleStance = null,

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: ExoMint,
            DarkColor: new Color(4, 22, 24),
            HighlightColor: ExoCore,
            AuraColor: ExoCyan,
            OutlineColor: new Color(2, 12, 14),
            WaveSpeed: 6.4f,
            BobAmplitude: 0.65f,
            EmberCount: 24,
            ShowDivider: true,
            DividerWidth: 650f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Exo Mechs Draedon High-Tech Exo-Engineer Gauntlets — Melee • Tier 9 (4/5)", ExoMint),

                TooltipEntry.Ability("LMB & Dash — 5-Step Exo-Engineer Combo, Kinetic Funnel Blast & Dash Punch", ExoCore),
                TooltipEntry.Text("Left Hook -> Right Hook -> Left Kinetic Surge -> Right Kinetic Surge -> [c/FFC638:0.3s Overcharge] -> Cataclysmic Uppercut!\nForward strikes & [c/24E8FF:any Dash] gather energy from behind into a focal blast, shooting [c/1CFFB2:double shockwaves] through you\nand redirecting the surge forward as a concentrated plasma stream!"),

                TooltipEntry.Ability("RMB (Hold -> Release) or Global [Weapon Skill 1–4] Hotkeys", ExoCyan),
                TooltipEntry.Bullet("[c/1CFFB2:1. Hydraulic Weave Rush (5s • 45 MP):] Bullet-weaving rush punch. On hit: [c/FFC638:0.5s invulnerable recoil & dive] -> automatic [c/EAFFFA:500% Uppercut] -> safe warp!"),
                TooltipEntry.Bullet("[c/24E8FF:2. Parabolic Apex Dive (6s • 55 MP):] Leaps along a steep parabola, hovering 1.0s for [c/FFC638:LMB] plunge. Following up with an [c/EAFFFA:Uppercut] within 0.7s immediately warps you to safety!"),
                TooltipEntry.Bullet("[c/FFC638:3. Skybreaker Warp-Uppercut (18s • 110 MP):] 0.3s charge -> launches upward -> warps [c/EAFFFA:UNDER the boss] -> 0.2s ascent -> cataclysmic uppercut erupting energy upward, then bullet-weaves safely >=700px away!"),
                TooltipEntry.Bullet("[c/EAFFFA:4. Twin Kinetic Lasers (40s • 140 MP):] Throws Gauntlet #1 then #2; 0.7s later both fire [c/1CFFB2:2 cursor-tracking superlasers] for 5.0s (+50% movement & +25% MS; disables attacks)!"),

                TooltipEntry.Quote(
                    "«Impact velocity exceeds structural tolerance. Reinforce the user.»"
                )
            }
        )
    };

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.DamageType = DamageClass.Melee;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        var gp = player.GetModPlayer<ExoPilebunkerGauntletsPlayer>();
        if (gp.HasActiveSkillHoldout || gp.IsTwinLaserFiring)
            return false;

        if (player.altFunctionUse == 2)
            return false;

        if (gp.SkillWheel.IsOpen)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<ExoGauntletComboHoldout>()] > 0)
            return false;

        return true;
    }

    public override bool Shoot(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback)
    {
        if (player.whoAmI != Main.myPlayer)
            return false;

        var gp = player.GetModPlayer<ExoPilebunkerGauntletsPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);
        int baseDur = Math.Max(14, player.itemAnimationMax);
        // 0 = Hook L, 1 = Hook R, 2 = Jab L, 3 = Cross R (сохраняет 500% Апперкот на 2.0с!), 4 = Апперкот!
        int step = gp.AdvanceGauntletComboStep();

        // Скорость атаки на ~15% медленнее прежней
        int dur = step switch
        {
            0 => Math.Max(13, (int)MathF.Round(baseDur * 0.92f)),
            1 => Math.Max(13, (int)MathF.Round(baseDur * 0.92f)),
            2 => Math.Max(12, (int)MathF.Round(baseDur * 0.88f)),
            3 => Math.Max(14, (int)MathF.Round(baseDur * 0.98f)),
            _ => 36 // 18 тиков (0.30с) задержка перегрузки + 18 тиков сокрушительного 500% апперкота!
        };

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<ExoGauntletComboHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type,
            ai2: dur
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.LunarBar, 22)
            .AddIngredient(ItemID.FragmentSolar, 14)
            .AddIngredient(ItemID.FragmentVortex, 14);

        int calExo = MeleeCrossMod.CalamityItem("MiracleMatter", "ExoPrism");
        int thorMat = MeleeCrossMod.ThoriumItem("CelestialFragment", "WhiteDwarfFragment");
        int crossMat = calExo > 0 ? calExo : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 6, ItemID.FragmentStardust, 12);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}
