#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Accessories;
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
/// Управляет флагманским готическим двуручным клинком `Helluvia Sovereign Blade` (Post-SCal · Тир 10 · Melee · v100_3):
/// - ГЛОБАЛЬНОЕ ПРАВИЛО КД (`WeaponSwapCooldownTracker`): все навыки стартуют на полном КД при взятии/свапе;
/// - В покое: сжатые ненавязчивые языки дыма, исходящие из-под персонажа (`HelluviaFlagshipContourMist.fx`) + плотный дым вдоль клинка;
/// - ЛКМ: 6-шаговое комбо (5-й удар = Sovereign Eclipse 360°, 6-й финишер = Dual-Guard Cross-Cleave),
///   на каждом ударе вылетают снаряды-трейлы с ограниченным углом доводки (НЕ 100% homing!) и рубиновым крестом в центре,
///   а при любом попадании все остальные цели на экране получают **20% урона основной цели**!
/// - Навыки (`RMB Hold -> Release` колесо или глобальные хоткеи `[Weapon Skill 1–2]`):
///   1. Sovereign Guillotine Pursuit (4с КД • 75 MP): сверхбыстрый и далёкий выпад (1120px) в неуязвимости со сверхгустым трейлом ->
///      при попадании повторное нажатие: ТП спереди и НАД целью -> 0.3с пауза -> удар сверху-вниз с движением вниз -> 0.2с -> дым + ТП 600px!
///   2. Sovereign Eclipse Judgement (14с КД • 95 MP): полностью горизонтальный 360° разрез огромного радиуса (`740px`) + разрыв горизонта ->
///      телепорт спереди-сверху к боссу -> двойной нисходящий удар под углом -> с разворота второй двойной нисходящий удар ->
///      `0.30с` неуязвимости -> анти-снарядный `weave`-уход минимум на `700px` от босса!
/// </summary>
public sealed class HelluviaSovereignBladePlayer : ModPlayer
{
    public const int SkillGuillotinePursuit = 0; // 4с КД • 75 MP (быстрый дальний выпад -> рекаст казнь -> наклонный удар!)
    public const int SkillEclipseJudgement = 1;  // 14с КД • 95 MP (горизонтальный 360° -> ТП к боссу -> 2× двойных -> weave >=700px -> 360° прокрут!)
    public const int SkillAbyssalDepthSever = 2; // 5с КД • 125 MP (ТП над боссом -> пламенный удар вниз -> исчезновение в глубине Z -> парабола -> колющий V-выпад -> 2×360° -> 360° уход!)
    public const int SkillShadowAssault = 3;     // 5с КД • 135 MP (Mist Shift в край экрана -> вылет в босса -> 8 ударов по кругу -> 3D-разрез -> вырыв снизу + белая звёздная сцена + 2 BW!)
    public const int SkillDimensionSever = 4;    // 8с КД • 150 MP (Ульта DMC Judgment Cut End: уход за край экрана -> белый экран + ускоряющаяся сеть алых разрезов на Z и переднем плане -> меч в центре + зум-ин -> вспышка -> зум 90% -> взрыв всех разрезов и теней!)

    public static readonly int[] SkillCooldownTicks = new int[] { 4 * 60, 14 * 60, 5 * 60, 5 * 60, 8 * 60 };
    public static readonly int[] SkillManaCosts = new int[] { 75, 95, 125, 135, 150 };

    public const int Skill1RecastWindowTicks = 150; // 2.5с окно на повторное нажатие Навыка 1!
    public const int Skill2RecastWindowTicks = 180; // 3.0с окно на повторное нажатие Judgement (Вертикальные -> Горизонтальные разрезы)!
    public const int Skill3RecastWindowTicks = 210; // 3.5с окно на повторное нажатие Depth (Алхимические круги + 5с чёрно-багровый лазер)!

    private static readonly Color VoidBlack = new(3, 0, 2);
    private static readonly Color PureScarlet = new(216, 8, 24);
    private static readonly Color RubyFlash = new(255, 22, 44);
    private static readonly Color RubyGlint = new(255, 168, 174);

    public readonly WeaponSkillWheelController SkillWheel = new();

    private WeaponSwapCooldownTracker _swapCdTracker;
    private readonly int[] _skillCds = new int[5];

    private int _invulnTicks;
    private int _depthHideTicks;
    private int _assaultCamLockTicks;
    private Vector2 _assaultCamFocusWorld;
    private float _assaultCamBlend;
    private int _skill1RecastTicks;
    private int _skill1MarkedNpcIdx = -1;
    private Vector2 _skill1MarkedPos;
    private int _skill2RecastTicks;
    private Vector2 _skill2RecastFocusPos;
    private int _skill3RecastTicks;
    private int _prevDashDelay;
    private bool _prevVectorDashing;
    private int _dashSpinCd;
    private int _dashTapDir;
    private int _dashTapTimer;
    private bool _prevLeftDown;
    private bool _prevRightDown;

    public int HitFlashTicks { get; private set; }
    public bool IsInvulnerable => _invulnTicks > 0;
    public bool IsHiddenInDepth => _depthHideTicks > 0;

    public void HidePlayerInDepth(int ticks) =>
        _depthHideTicks = Math.Max(_depthHideTicks, ticks);

    public void RevealPlayerFromDepth() =>
        _depthHideTicks = 0;

    /// <summary>
    /// Фиксирует камеру строго на цели во время `Shadow Assault` (с плавным входом и выходом в `ModifyScreenPosition`)!
    /// </summary>
    public void LockCameraOnAssaultTarget(Vector2 worldCenter, int ticks = 6)
    {
        _assaultCamLockTicks = Math.Max(_assaultCamLockTicks, ticks);
        _assaultCamFocusWorld = worldCenter;
    }

    public override void ModifyScreenPosition()
    {
        if (Player.whoAmI != Main.myPlayer)
            return;

        if (_assaultCamLockTicks > 0)
            _assaultCamBlend = MathHelper.Lerp(_assaultCamBlend, 1f, 0.32f);
        else if (_assaultCamBlend > 0.005f)
            _assaultCamBlend = MathHelper.Lerp(_assaultCamBlend, 0f, 0.16f);
        else
            _assaultCamBlend = 0f;

        if (_assaultCamBlend <= 0.005f)
            return;

        Vector2 desiredScreenPos = _assaultCamFocusWorld - new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        float maxX = MathF.Max(0f, Main.maxTilesX * 16f - Main.screenWidth);
        float maxY = MathF.Max(0f, Main.maxTilesY * 16f - Main.screenHeight);
        desiredScreenPos.X = Math.Clamp(desiredScreenPos.X, 0f, maxX);
        desiredScreenPos.Y = Math.Clamp(desiredScreenPos.Y, 0f, maxY);

        Main.screenPosition = Vector2.Lerp(Main.screenPosition, desiredScreenPos, _assaultCamBlend);
    }
    public bool HasSkill1RecastReady => _skill1RecastTicks > 0;
    public int Skill1RecastTicksLeft => _skill1RecastTicks;
    public int Skill1MarkedNpcIdx => _skill1MarkedNpcIdx;
    public Vector2 Skill1MarkedPos => _skill1MarkedPos;

    public bool HasSkill2RecastReady => _skill2RecastTicks > 0;
    public int Skill2RecastTicksLeft => _skill2RecastTicks;
    public Vector2 Skill2RecastFocusPos => _skill2RecastFocusPos;

    public bool HasSkill3RecastReady => _skill3RecastTicks > 0;
    public int Skill3RecastTicksLeft => _skill3RecastTicks;

    public bool HasActiveDepthBeam =>
        Player.ownedProjectileCounts[ModContent.ProjectileType<HelluviaFlagshipSkill3BeamHoldout>()] > 0;

    public bool HasActiveSkillHoldout =>
        Player.ownedProjectileCounts[ModContent.ProjectileType<HelluviaFlagshipSkill1Holdout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<HelluviaFlagshipSkill2Holdout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<HelluviaFlagshipSkill2RecastHoldout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<HelluviaFlagshipSkill3Holdout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<HelluviaFlagshipSkill3BeamHoldout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<HelluviaFlagshipSkill4Holdout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<HelluviaFlagshipSkill5Holdout>()] > 0;

    public bool HasActiveDashSpin =>
        Player.ownedProjectileCounts[ModContent.ProjectileType<HelluviaFlagshipDashSpinHoldout>()] > 0;

    public bool HasActiveHoldout =>
        Player.ownedProjectileCounts[ModContent.ProjectileType<HelluviaFlagshipComboHoldout>()] > 0
        || HasActiveDashSpin
        || HasActiveSkillHoldout;

    public int GetSkillCooldown(int slot)
    {
        if (slot == SkillGuillotinePursuit && HasSkill1RecastReady)
            return 0;
        if (slot == SkillEclipseJudgement && HasSkill2RecastReady)
            return 0;
        if (slot == SkillAbyssalDepthSever && HasSkill3RecastReady)
            return 0;
        return (slot >= 0 && slot < _skillCds.Length) ? _skillCds[slot] : 0;
    }

    public void GrantInvulnerability(int ticks)
    {
        _invulnTicks = Math.Max(_invulnTicks, ticks);
        if (ticks > 0)
            Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, ticks));
    }

    public void ArmSkill1Recast(NPC target)
    {
        _skill1RecastTicks = Skill1RecastWindowTicks;
        _skill1MarkedNpcIdx = target.whoAmI;
        _skill1MarkedPos = target.Center;
        _skillCds[SkillGuillotinePursuit] = 0;
    }

    public void ClearSkill1RecastAndStartCooldown()
    {
        _skill1RecastTicks = 0;
        _skill1MarkedNpcIdx = -1;
        _skill2RecastTicks = 0;
        _skill3RecastTicks = 0;
        _dashSpinCd = 0;
        _dashTapTimer = 0;
        _prevDashDelay = 0;
        _prevVectorDashing = false;
        _skillCds[SkillGuillotinePursuit] = SkillCooldownTicks[SkillGuillotinePursuit]; // 4с КД!
    }

    public void ArmSkill2Recast(Vector2 focusPos)
    {
        _skill2RecastTicks = Skill2RecastWindowTicks;
        _skill2RecastFocusPos = focusPos;
        _skillCds[SkillEclipseJudgement] = 0;
    }

    public void ClearSkill2RecastAndStartCooldown()
    {
        _skill2RecastTicks = 0;
        _skillCds[SkillEclipseJudgement] = SkillCooldownTicks[SkillEclipseJudgement];
    }

    public void ArmSkill3Recast()
    {
        _skill3RecastTicks = Skill3RecastWindowTicks;
        _skillCds[SkillAbyssalDepthSever] = 0;
    }

    public void ClearSkill3RecastAndStartCooldown()
    {
        _skill3RecastTicks = 0;
        _skillCds[SkillAbyssalDepthSever] = SkillCooldownTicks[SkillAbyssalDepthSever];
    }

    /// <summary>
    /// Мгновенно и резко отменяет активный 5с лазер (`Depth Recast`) с остаточными пучками и полосками!
    /// Возвращает `true`, если лазер был активен и отменён.
    /// </summary>
    public bool CancelActiveDepthBeam()
    {
        bool cancelled = false;
        int beamT = ModContent.ProjectileType<HelluviaFlagshipSkill3BeamHoldout>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == beamT
                && p.ModProjectile is HelluviaFlagshipSkill3BeamHoldout beam)
            {
                beam.RequestImmediateCutoff();
                cancelled = true;
            }
        }
        return cancelled;
    }

    public void TriggerHitFlash(int ticks = 12) =>
        HitFlashTicks = Math.Max(HitFlashTicks, ticks);

    public void GetIdleBladePose(out Vector2 handWorld, out float bladeWorldAngle, out float scale)
    {
        float time = Main.GlobalTimeWrappedHourly;
        int dir = Player.direction;
        float breath = MathF.Sin(time * 2.5f) * 0.035f;
        float velTilt = Math.Clamp(Player.velocity.X * 0.018f, -0.22f, 0.22f);

        float armRot = (-0.52f + breath) * dir;
        handWorld = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Quarter, armRot) + new Vector2(2f * dir, 1f);

        bladeWorldAngle = dir >= 0
            ? (-2.02f + breath * 0.8f + velTilt)
            : (-1.12f - breath * 0.8f + velTilt);
        scale = 0.56f;
    }

    private void KillActiveComboHoldouts()
    {
        int comboT = ModContent.ProjectileType<HelluviaFlagshipComboHoldout>();
        int dashT = ModContent.ProjectileType<HelluviaFlagshipDashSpinHoldout>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && (p.type == comboT || p.type == dashT))
                p.Kill();
        }
    }

    /// <summary>
    /// Запускает фирменный дэш-рывок с густым дымом и 360° прокрут-атакой при любом дэше (включая `VectorOfPerdition`)!
    /// При `applyOwnLungeImpulse == false` не трогает вектор скорости игрока, полностью сохраняя 360° физику `VectorOfPerdition`.
    /// </summary>
    private void TriggerFlagshipDashSpin(int dashDir, bool applyOwnLungeImpulse, Vector2? dashVector = null)
    {
        if (Player.whoAmI != Main.myPlayer || _dashSpinCd > 0 || HasActiveSkillHoldout || HasActiveDashSpin)
            return;

        Item held = Player.HeldItem;
        int dmg = Player.GetWeaponDamage(held);
        float kb = Player.GetWeaponKnockback(held);
        IEntitySource src = Player.GetSource_ItemUse(held);
        Vector2 moveVec = (dashVector ?? new Vector2(dashDir, 0f)).SafeNormalize(new Vector2(dashDir, 0f));

        _dashSpinCd = 24; // ~0.40с защита от повторного срабатывания на одном рывке (синхронно с КД VectorOfPerdition)
        KillActiveComboHoldouts();
        Player.ChangeDir(dashDir);

        if (applyOwnLungeImpulse)
        {
            if (MathF.Abs(Player.velocity.X) < 17.5f)
                Player.velocity.X = dashDir * 20.5f;
            if (Player.velocity.Y > 2f)
                Player.velocity.Y *= 0.35f;
        }

        GrantInvulnerability(11);
        Projectile.NewProjectile(
            src, Player.MountedCenter, moveVec,
            ModContent.ProjectileType<HelluviaFlagshipDashSpinHoldout>(),
            dmg, kb * 1.15f, Player.whoAmI,
            ai0: dashDir, ai1: held.type
        );
    }

    public bool TryCastSkill(int slot)
    {
        if (slot < 0 || slot >= 5 || Player.whoAmI != Main.myPlayer || Player.CCed)
            return false;

        // Любой скилл мгновенно отменяет активный 5с лазер (`Depth Recast`): если нажат тот же слот — просто резкая отмена;
        // если нажат другой слот — резкая отмена лазера и сразу запуск нового скилла!
        if (HasActiveDepthBeam)
        {
            CancelActiveDepthBeam();
            if (slot == SkillAbyssalDepthSever)
                return true;
        }

        // Если игрок нажал хоткей Depth повторно прямо в самом конце 360° ухода — сразу переходим в алхимический лазер!
        if (slot == SkillAbyssalDepthSever && HasSkill3RecastReady)
        {
            int s3T = ModContent.ProjectileType<HelluviaFlagshipSkill3Holdout>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == Player.whoAmI && p.type == s3T
                    && p.ModProjectile is HelluviaFlagshipSkill3Holdout s3 && s3.IsInRetreatSpin)
                {
                    p.Kill();
                }
            }
        }

        if (HasActiveSkillHoldout && !HasActiveDepthBeam)
            return false;

        Item held = Player.HeldItem;
        int dmg = Player.GetWeaponDamage(held);
        float kb = Player.GetWeaponKnockback(held);
        IEntitySource src = Player.GetSource_ItemUse(held);
        Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);

        if (slot == SkillGuillotinePursuit)
        {
            // Повторное нажатие Навыка 1 -> Казнь сверху-вниз (без доп. маны!)
            if (HasSkill1RecastReady)
            {
                int targetIdx = _skill1MarkedNpcIdx;
                if (targetIdx < 0 || targetIdx >= Main.maxNPCs || !Main.npc[targetIdx].active || Main.npc[targetIdx].life <= 0)
                {
                    NPC? fallback = CombatTargetingHelper.FindBossOrHighestHpTarget(Player.MountedCenter, 2600f);
                    if (fallback != null)
                        targetIdx = fallback.whoAmI;
                }

                ClearSkill1RecastAndStartCooldown();
                KillActiveComboHoldouts();

                Projectile.NewProjectile(
                    src, Player.MountedCenter, aim,
                    ModContent.ProjectileType<HelluviaFlagshipSkill1Holdout>(),
                    dmg, kb * 2.0f, Player.whoAmI,
                    ai0: 1f, ai1: targetIdx, ai2: held.type
                );
                return true;
            }

            if (_skillCds[SkillGuillotinePursuit] > 0)
                return false;

            int mana1 = SkillManaCosts[SkillGuillotinePursuit];
            if (!Player.CheckMana(mana1, pay: true))
            {
                if (!Main.dedServ)
                    CombatText.NewText(Player.Hitbox, PureScarlet, $"Need {mana1} Mana!");
                return false;
            }

            _skillCds[SkillGuillotinePursuit] = SkillCooldownTicks[SkillGuillotinePursuit]; // 4с КД!
            Player.manaRegenDelay = (int)Player.maxRegenDelay;
            KillActiveComboHoldouts();

            Projectile.NewProjectile(
                src, Player.MountedCenter, aim,
                ModContent.ProjectileType<HelluviaFlagshipSkill1Holdout>(),
                dmg, kb * 1.6f, Player.whoAmI,
                ai0: 0f, ai1: Main.MouseWorld.X, ai2: Main.MouseWorld.Y
            );
            return true;
        }

        if (slot == SkillEclipseJudgement)
        {
            // ПОВТОРНОЕ НАЖАТИЕ JUDGEMENT -> Вертикальные разрезы с дымом по краям экрана -> Горизонтальные разрезы!
            if (HasSkill2RecastReady)
            {
                Vector2 focusPos = _skill2RecastFocusPos != Vector2.Zero ? _skill2RecastFocusPos : Main.MouseWorld;
                ClearSkill2RecastAndStartCooldown();
                KillActiveComboHoldouts();

                Projectile.NewProjectile(
                    src, Player.MountedCenter, aim,
                    ModContent.ProjectileType<HelluviaFlagshipSkill2RecastHoldout>(),
                    dmg, kb * 2.2f, Player.whoAmI,
                    ai0: held.type, ai1: focusPos.X, ai2: focusPos.Y
                );
                return true;
            }

            // НАВЫК 2: Sovereign Eclipse Judgement (14с КД • 95 MP)
            if (_skillCds[SkillEclipseJudgement] > 0)
                return false;

            int mana2 = SkillManaCosts[SkillEclipseJudgement];
            if (!Player.CheckMana(mana2, pay: true))
            {
                if (!Main.dedServ)
                    CombatText.NewText(Player.Hitbox, PureScarlet, $"Need {mana2} Mana!");
                return false;
            }

            _skillCds[SkillEclipseJudgement] = SkillCooldownTicks[SkillEclipseJudgement];
            Player.manaRegenDelay = (int)Player.maxRegenDelay;
            KillActiveComboHoldouts();

            Projectile.NewProjectile(
                src, Player.MountedCenter, aim,
                ModContent.ProjectileType<HelluviaFlagshipSkill2Holdout>(),
                dmg, kb * 2.1f, Player.whoAmI,
                ai0: held.type
            );
            return true;
        }

        if (slot == SkillAbyssalDepthSever)
        {
            // ПОВТОРНОЕ НАЖАТИЕ DEPTH -> Персонаж выдвигает меч вперёд, алхимические круги + огромный чёрно-багровый лазер на 5с!
            if (HasSkill3RecastReady)
            {
                ClearSkill3RecastAndStartCooldown();
                KillActiveComboHoldouts();

                Projectile.NewProjectile(
                    src, Player.MountedCenter, aim,
                    ModContent.ProjectileType<HelluviaFlagshipSkill3BeamHoldout>(),
                    dmg, kb * 1.6f, Player.whoAmI,
                    ai0: held.type
                );
                return true;
            }

            // НАВЫК 3: Abyssal Depth-Sever (5с КД • 125 MP)
            if (_skillCds[SkillAbyssalDepthSever] > 0)
                return false;

            int mana3 = SkillManaCosts[SkillAbyssalDepthSever];
            if (!Player.CheckMana(mana3, pay: true))
            {
                if (!Main.dedServ)
                    CombatText.NewText(Player.Hitbox, PureScarlet, $"Need {mana3} Mana!");
                return false;
            }

            _skillCds[SkillAbyssalDepthSever] = SkillCooldownTicks[SkillAbyssalDepthSever];
            Player.manaRegenDelay = (int)Player.maxRegenDelay;
            KillActiveComboHoldouts();

            Projectile.NewProjectile(
                src, Player.MountedCenter, aim,
                ModContent.ProjectileType<HelluviaFlagshipSkill3Holdout>(),
                dmg, kb * 2.2f, Player.whoAmI,
                ai0: held.type
            );
            return true;
        }

        if (slot == SkillShadowAssault)
        {
            // НАВЫК 4: Shadow Assault (5с КД • 135 MP)
            if (_skillCds[SkillShadowAssault] > 0)
                return false;

            int mana4 = SkillManaCosts[SkillShadowAssault];
            if (!Player.CheckMana(mana4, pay: true))
            {
                if (!Main.dedServ)
                    CombatText.NewText(Player.Hitbox, PureScarlet, $"Need {mana4} Mana!");
                return false;
            }

            _skillCds[SkillShadowAssault] = SkillCooldownTicks[SkillShadowAssault];
            Player.manaRegenDelay = (int)Player.maxRegenDelay;
            KillActiveComboHoldouts();

            Projectile.NewProjectile(
                src, Player.MountedCenter, aim,
                ModContent.ProjectileType<HelluviaFlagshipSkill4Holdout>(),
                dmg, kb * 2.4f, Player.whoAmI,
                ai0: held.type
            );
            return true;
        }

        // НАВЫК 5: Dimension Sever — Ульта в стиле DMC Judgment Cut End (8с КД • 150 MP)
        if (_skillCds[SkillDimensionSever] > 0)
            return false;

        int mana5 = SkillManaCosts[SkillDimensionSever];
        if (!Player.CheckMana(mana5, pay: true))
        {
            if (!Main.dedServ)
                CombatText.NewText(Player.Hitbox, PureScarlet, $"Need {mana5} Mana!");
            return false;
        }

        _skillCds[SkillDimensionSever] = SkillCooldownTicks[SkillDimensionSever];
        Player.manaRegenDelay = (int)Player.maxRegenDelay;
        KillActiveComboHoldouts();

        Projectile.NewProjectile(
            src, Player.MountedCenter, aim,
            ModContent.ProjectileType<HelluviaFlagshipSkill5Holdout>(),
            dmg, kb * 2.6f, Player.whoAmI,
            ai0: held.type
        );
        return true;
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_invulnTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (_invulnTicks > 0)
            return false;
        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (_invulnTicks > 0)
            return true;
        return base.FreeDodge(info);
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (!IsHiddenInDepth)
            return;

        foreach (PlayerDrawLayer layer in PlayerDrawLayerLoader.Layers)
            layer.Hide();
    }

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (IsHiddenInDepth)
        {
            r = 0f; g = 0f; b = 0f; a = 0f;
        }
    }

    public override void ResetEffects()
    {
        if (_invulnTicks > 0) _invulnTicks--;
        if (_dashSpinCd > 0) _dashSpinCd--;
        if (_dashTapTimer > 0) _dashTapTimer--;
        if (_depthHideTicks > 0) _depthHideTicks--;
        if (_assaultCamLockTicks > 0) _assaultCamLockTicks--;
        if (HitFlashTicks > 0) HitFlashTicks--;

        if (_skill1RecastTicks > 0)
        {
            _skill1RecastTicks--;
            if (_skill1MarkedNpcIdx >= 0 && _skill1MarkedNpcIdx < Main.maxNPCs && Main.npc[_skill1MarkedNpcIdx].active)
                _skill1MarkedPos = Main.npc[_skill1MarkedNpcIdx].Center;

            if (_skill1RecastTicks == 0)
            {
                _skill1MarkedNpcIdx = -1;
                _skillCds[SkillGuillotinePursuit] = Math.Max(_skillCds[SkillGuillotinePursuit], SkillCooldownTicks[SkillGuillotinePursuit]);
            }
        }

        if (_skill2RecastTicks > 0)
        {
            _skill2RecastTicks--;
            if (_skill2RecastTicks == 0)
                _skillCds[SkillEclipseJudgement] = Math.Max(_skillCds[SkillEclipseJudgement], SkillCooldownTicks[SkillEclipseJudgement]);
        }

        if (_skill3RecastTicks > 0)
        {
            _skill3RecastTicks--;
            if (_skill3RecastTicks == 0)
                _skillCds[SkillAbyssalDepthSever] = Math.Max(_skillCds[SkillAbyssalDepthSever], SkillCooldownTicks[SkillAbyssalDepthSever]);
        }
    }

    public override void PostUpdate()
    {
        int itemType = ModContent.ItemType<HelluviaSovereignBlade>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;

        // ГЛОБАЛЬНОЕ ПРАВИЛО КД ПРИ СВАПЕ: все навыки изначально стартуют на КД, при свапе КД возобновляется!
        if (_swapCdTracker.Update(holding, _skillCds, SkillCooldownTicks))
        {
            _skill1RecastTicks = 0;
            _skill1MarkedNpcIdx = -1;
            _skill2RecastTicks = 0;
            _skill3RecastTicks = 0;
        }

        bool vectorDashingNow = Player.TryGetModPlayer(out VectorOfPerditionPlayer vectorDash) && vectorDash.IsDashing;

        if (!holding)
        {
            SkillWheel.Close();
            _prevDashDelay = Player.dashDelay;
            _prevVectorDashing = vectorDashingNow;
            _prevLeftDown = Player.controlLeft;
            _prevRightDown = Player.controlRight;
            return;
        }

        if (Player.whoAmI == Main.myPlayer && !Player.CCed)
        {
            int pressedHotkey = WeaponSkillKeybindSystem.GetJustPressedSlot(maxSlots: 5);
            if (pressedHotkey >= 0)
            {
                SkillWheel.Close();
                TryCastSkill(pressedHotkey);
            }

            bool wheelAllowed = !HasActiveSkillHoldout || HasActiveDepthBeam;
            if (SkillWheel.Update(Player, wheelAllowed, slotCount: 5, out int confirmedSlot))
                TryCastSkill(confirmedSlot);

            // ДЭШ С КЛИНКОМ: подключён `VectorOfPerdition` (все 8 направлений!), ваниль/Calamity аксессуары и двойной тап A/D!
            if (!HasActiveSkillHoldout && _dashSpinCd <= 0)
            {
                if (vectorDashingNow && !_prevVectorDashing)
                {
                    Vector2 vDir = vectorDash.DashDirection.SafeNormalize(new Vector2(Player.direction, 0f));
                    int spinDir = MathF.Abs(vDir.X) > 0.1f ? Math.Sign(vDir.X) : Player.direction;
                    TriggerFlagshipDashSpin(spinDir == 0 ? 1 : spinDir, applyOwnLungeImpulse: false, dashVector: vDir);
                }
                else if (!vectorDashingNow)
                {
                    bool accessoryDashStarted = (Player.dashDelay == -1 && _prevDashDelay != -1)
                        || (Player.dashDelay > 10 && _prevDashDelay <= 0 && MathF.Abs(Player.velocity.X) >= 8.5f);
                    if (accessoryDashStarted)
                    {
                        int dir = MathF.Abs(Player.velocity.X) > 1f ? Math.Sign(Player.velocity.X) : Player.direction;
                        TriggerFlagshipDashSpin(dir == 0 ? 1 : dir, applyOwnLungeImpulse: false);
                    }
                    else if (Player.dashType == 0 && Player.dashDelay == 0)
                    {
                        bool leftJust = Player.controlLeft && !_prevLeftDown;
                        bool rightJust = Player.controlRight && !_prevRightDown;
                        int tappedDir = rightJust ? 1 : (leftJust ? -1 : 0);
                        if (tappedDir != 0)
                        {
                            if (_dashTapTimer > 0 && _dashTapDir == tappedDir)
                            {
                                _dashTapTimer = 0;
                                TriggerFlagshipDashSpin(tappedDir, applyOwnLungeImpulse: true);
                            }
                            else
                            {
                                _dashTapDir = tappedDir;
                                _dashTapTimer = 15;
                            }
                        }
                    }
                }
            }
        }
        _prevDashDelay = Player.dashDelay;
        _prevVectorDashing = vectorDashingNow;
        _prevLeftDown = Player.controlLeft;
        _prevRightDown = Player.controlRight;

        if (!HasActiveHoldout)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.5f) * 0.035f;
            int d = Player.direction;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Quarter, (-0.52f + breath) * d);
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Quarter, (-0.28f + breath * 0.5f) * d);
        }

        if (!Main.dedServ)
        {
            GetIdleBladePose(out Vector2 handWorld, out float bladeAngle, out float scale);
            Vector2 bladeDir = bladeAngle.ToRotationVector2();
            Vector2 rubyWorld = handWorld + bladeDir * (48f * scale);
            Vector2 tipWorld = handWorld + bladeDir * (297f * scale);

            Lighting.AddLight(rubyWorld, new Vector3(1.15f, 0.10f, 0.18f));
            Lighting.AddLight(tipWorld, new Vector3(0.75f, 0.06f, 0.12f));

            if (!HasActiveHoldout)
            {
                if (Main.GameUpdateCount % 3 == 0)
                {
                    float along = Main.rand.NextFloat(0.18f, 0.98f);
                    Vector2 spawnPt = handWorld + bladeDir * (297f * scale * along);
                    Vector2 drift = -Player.velocity * 0.16f + new Vector2(Main.rand.NextFloat(-1.1f, 1.1f), Main.rand.NextFloat(-2.6f, -1.0f));
                    HelluviaFlagshipFxSystem.EmitDenseSmokeBurst(
                        spawnPt, 1, 1.4f, 3.6f, 44f, 108f, 0.92f, 28,
                        coneAngle: drift.ToRotation(), coneSpread: 0.45f
                    );
                }

                if (Main.GameUpdateCount % 4 == 0)
                {
                    float along = Main.rand.NextFloat(0.14f, 0.96f);
                    Vector2 pt = handWorld + bladeDir * (297f * scale * along);
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(3) ? EffectDrawing.HelluviaRubyEmber : EffectDrawing.HelluviaAbyssSmokeOrb,
                        pt + Main.rand.NextVector2Circular(10f, 10f),
                        new Vector2(Main.rand.NextFloat(-1.4f, 1.4f), Main.rand.NextFloat(-3.2f, -1.0f)),
                        Main.rand.NextFloat(0.55f, 1.12f), 20
                    );
                }
            }
        }
    }

    public override void UpdateDead()
    {
        _swapCdTracker.ResetToFullCooldowns(_skillCds, SkillCooldownTicks);
        _invulnTicks = 0;
        _depthHideTicks = 0;
        _assaultCamLockTicks = 0;
        _assaultCamBlend = 0f;
        _skill1RecastTicks = 0;
        _skill1MarkedNpcIdx = -1;
        HitFlashTicks = 0;
        SkillWheel.Close();
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Отрисовка флагманского двуручного меча на плече персонажа в покое.
/// </summary>
public sealed class HelluviaSovereignBladeDrawLayer : PlayerDrawLayer
{
    private static readonly Color VoidBlack = new(3, 0, 2);
    private static readonly Color PureScarlet = new(216, 8, 24);
    private static readonly Color RubyFlash = new(255, 22, 44);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f) return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<HelluviaSovereignBlade>())
            return false;
        return !p.GetModPlayer<HelluviaSovereignBladePlayer>().HasActiveHoldout;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var bp = p.GetModPlayer<HelluviaSovereignBladePlayer>();
        bp.GetIdleBladePose(out Vector2 handWorld, out float bladeAngle, out float scale);

        Texture2D tex = EffectDrawing.Texture(HelluviaSovereignBlade.AssetPath).Value;
        Texture2D glow = EffectDrawing.Texture(HelluviaSovereignBlade.GlowAssetPath).Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;

        bool flip = p.direction < 0;
        Vector2 origin = new(flip ? (tex.Width - 41f) : 41f, 214f);
        float drawRot = flip
            ? (bladeAngle + 3f * MathHelper.PiOver4)
            : (bladeAngle + MathHelper.PiOver4);
        SpriteEffects fx = flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        Vector2 scr = handWorld - Main.screenPosition;

        float pulse = 0.88f + 0.16f * MathF.Sin(Main.GlobalTimeWrappedHourly * 5.2f);
        float flash = Math.Clamp(bp.HitFlashTicks / 12f, 0f, 1f);

        Vector2 bladeDir = bladeAngle.ToRotationVector2();
        Vector2 rubyScr = (handWorld + bladeDir * (48f * scale)) - Main.screenPosition;
        Vector2 midScr = (handWorld + bladeDir * (165f * scale)) - Main.screenPosition;

        drawInfo.DrawDataCache.Add(new DrawData(bloom, midScr, null, EffectDrawing.Surface(VoidBlack, 0.70f), 0f, bloom.Size() * 0.5f, 108f / bloom.Width, SpriteEffects.None, 0));
        drawInfo.DrawDataCache.Add(new DrawData(bloom, rubyScr, null, EffectDrawing.Emission(PureScarlet, (0.48f + flash * 0.35f) * pulse), 0f, bloom.Size() * 0.5f, 56f / bloom.Width, SpriteEffects.None, 0));

        Color sh = EffectDrawing.Surface(VoidBlack, 0.90f);
        drawInfo.DrawDataCache.Add(new DrawData(tex, scr + new Vector2(2.2f, 0f), null, sh, drawRot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(tex, scr + new Vector2(-2.2f, 0f), null, sh, drawRot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(tex, scr + new Vector2(0f, 2.2f), null, sh, drawRot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(tex, scr + new Vector2(0f, -2.2f), null, sh, drawRot, origin, scale, fx, 0));

        drawInfo.DrawDataCache.Add(new DrawData(tex, scr, null, drawInfo.colorArmorBody, drawRot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glow, scr, null, EffectDrawing.Emission(PureScarlet, (1.95f + flash * 1.15f) * pulse), drawRot, origin, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glow, scr, null, EffectDrawing.Emission(RubyFlash, (1.05f + flash * 0.85f) * pulse), drawRot, origin, scale, fx, 0));
    }
}

/// <summary>
/// HUD, колесо навыков и рубиновая метка казни на цели!
/// </summary>
public sealed class HelluviaSovereignBladeHudOverlay : ModSystem
{
    private static readonly Color VoidBlack = new(3, 0, 2);
    private static readonly Color PureScarlet = new(216, 8, 24);
    private static readonly Color RubyFlash = new(255, 22, 44);
    private static readonly Color RubyGlint = new(255, 168, 174);
    private static readonly Color MutedCrimson = new(196, 134, 142);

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
            "helluvia01: Helluvia Sovereign Blade HUD, Mark & Skill Wheel",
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
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<HelluviaSovereignBlade>())
            return;

        var bp = p.GetModPlayer<HelluviaSovereignBladePlayer>();
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float time = Main.GlobalTimeWrappedHourly;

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

        if (bp.HasSkill1RecastReady)
        {
            Vector2 markPos = bp.Skill1MarkedPos;
            if (bp.Skill1MarkedNpcIdx >= 0 && bp.Skill1MarkedNpcIdx < Main.maxNPCs && Main.npc[bp.Skill1MarkedNpcIdx].active)
                markPos = Main.npc[bp.Skill1MarkedNpcIdx].Center;

            Vector2 mScr = markPos - Main.screenPosition;
            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            float pulse = 0.90f + 0.14f * MathF.Sin(time * 10f);
            sb.Draw(ring, mScr, null, EffectDrawing.Emission(PureScarlet, 0.85f), time * 3.5f, ring.Size() * 0.5f, (92f * pulse) / ring.Width, SpriteEffects.None, 0f);
            EffectDrawing.DrawSharpCrossFlare(mScr, 0f, 0.16f, 118f * pulse, 8f, VoidBlack, PureScarlet, RubyGlint, 0.92f, 0.96f);

            float rem01 = Math.Clamp(bp.Skill1RecastTicksLeft / (float)HelluviaSovereignBladePlayer.Skill1RecastWindowTicks, 0f, 1f);
            string kLbl = WeaponSkillKeybindSystem.GetSlotKeyLabel(0);
            string rTxt = $"✦ RECAST [{kLbl}]: SOVEREIGN GUILLOTINE ({bp.Skill1RecastTicksLeft / 60f:0.0}s) ✦";
            Vector2 rOrig = font.MeasureString(rTxt) * 0.5f;
            Vector2 rPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, rTxt, rPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, rOrig, 0.54f, SpriteEffects.None, 0f);
            sb.DrawString(font, rTxt, rPos, RubyFlash, 0f, rOrig, 0.54f, SpriteEffects.None, 0f);
            EffectDrawing.DrawMeleeChargeBar(sb, p.Bottom + new Vector2(0f, nextY + 12f), rem01, widthPx: 112f, darkColor: VoidBlack, fillColor: PureScarlet, coreColor: RubyGlint);
            nextY += 24f;
        }

        if (bp.HasSkill2RecastReady)
        {
            float rem01 = Math.Clamp(bp.Skill2RecastTicksLeft / (float)HelluviaSovereignBladePlayer.Skill2RecastWindowTicks, 0f, 1f);
            string kLbl = WeaponSkillKeybindSystem.GetSlotKeyLabel(1);
            string rTxt = $"✦ RECAST [{kLbl}]: ECLIPSE LATTICE ({bp.Skill2RecastTicksLeft / 60f:0.0}s) ✦";
            Vector2 rOrig = font.MeasureString(rTxt) * 0.5f;
            Vector2 rPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, rTxt, rPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, rOrig, 0.54f, SpriteEffects.None, 0f);
            sb.DrawString(font, rTxt, rPos, RubyFlash, 0f, rOrig, 0.54f, SpriteEffects.None, 0f);
            EffectDrawing.DrawMeleeChargeBar(sb, p.Bottom + new Vector2(0f, nextY + 12f), rem01, widthPx: 112f, darkColor: VoidBlack, fillColor: PureScarlet, coreColor: RubyGlint);
            nextY += 24f;
        }

        if (bp.HasSkill3RecastReady)
        {
            float rem01 = Math.Clamp(bp.Skill3RecastTicksLeft / (float)HelluviaSovereignBladePlayer.Skill3RecastWindowTicks, 0f, 1f);
            string kLbl = WeaponSkillKeybindSystem.GetSlotKeyLabel(2);
            string rTxt = $"✦ RECAST [{kLbl}]: ABYSSAL ALCHEMY BEAM ({bp.Skill3RecastTicksLeft / 60f:0.0}s) ✦";
            Vector2 rOrig = font.MeasureString(rTxt) * 0.5f;
            Vector2 rPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, rTxt, rPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, rOrig, 0.54f, SpriteEffects.None, 0f);
            sb.DrawString(font, rTxt, rPos, RubyGlint, 0f, rOrig, 0.54f, SpriteEffects.None, 0f);
            EffectDrawing.DrawMeleeChargeBar(sb, p.Bottom + new Vector2(0f, nextY + 12f), rem01, widthPx: 112f, darkColor: VoidBlack, fillColor: PureScarlet, coreColor: RubyGlint);
            nextY += 24f;
        }

        string[] tags = new string[] { "PURSUIT", "JUDGEMENT", "DEPTH", "ASSAULT", "SEVER" };
        string cdLine = "";
        for (int i = 0; i < 5; i++)
        {
            int cd = bp.GetSkillCooldown(i);
            string kLbl = WeaponSkillKeybindSystem.GetSlotKeyLabel(i);
            if (i > 0) cdLine += "   ";
            bool isRecast = (i == 0 && bp.HasSkill1RecastReady) || (i == 1 && bp.HasSkill2RecastReady) || (i == 2 && bp.HasSkill3RecastReady);
            if (isRecast)
                cdLine += $"{kLbl}:RECAST!";
            else
                cdLine += cd > 0 ? $"{kLbl}:{tags[i]} {cd / 60f:0.0}s" : $"{kLbl}:{tags[i]} RDY";
        }
        Vector2 cOrig = font.MeasureString(cdLine) * 0.5f;
        Vector2 cPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
        sb.DrawString(font, cdLine, cPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, cOrig, 0.49f, SpriteEffects.None, 0f);
        sb.DrawString(font, cdLine, cPos, MutedCrimson, 0f, cOrig, 0.49f, SpriteEffects.None, 0f);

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

        if (bp.SkillWheel.IsOpen)
        {
            bool recast1 = bp.HasSkill1RecastReady;
            bool recast2 = bp.HasSkill2RecastReady;
            bool recast3 = bp.HasSkill3RecastReady;
            WeaponSkillSlotDescriptor[] descriptors = new WeaponSkillSlotDescriptor[]
            {
                new(recast1 ? "Guillotine Now!" : "Sovereign Pursuit", recast1 ? "Slam -> 600px + Slash" : "4s • Fast Invuln Lunge", recast1 ? 0 : 75, bp.GetSkillCooldown(0), HelluviaSovereignBladePlayer.SkillCooldownTicks[0], recast1 || p.statMana >= 75, PureScarlet),
                new(recast2 ? "Eclipse Lattice!" : "Eclipse Judgement", recast2 ? "Vertical -> Horizontal Cuts" : "14s • 360° -> 2× Dual -> Recast", recast2 ? 0 : 95, bp.GetSkillCooldown(1), HelluviaSovereignBladePlayer.SkillCooldownTicks[1], recast2 || p.statMana >= 95, RubyFlash),
                new(recast3 ? "Alchemy Beam!" : "Abyssal Depth-Sever", recast3 ? "2s Wide Laser • Free WASD" : "5s • Z-Hook -> V-Thrust -> Recast", recast3 ? 0 : 125, bp.GetSkillCooldown(2), HelluviaSovereignBladePlayer.SkillCooldownTicks[2], recast3 || p.statMana >= 125, RubyGlint),
                new("Shadow Assault", "5s • Edge -> 8× Ring -> Star Eclipse", 135, bp.GetSkillCooldown(3), HelluviaSovereignBladePlayer.SkillCooldownTicks[3], p.statMana >= 135, PureScarlet),
                new("Dimension Sever", "8s • DMC Cut Web -> Zoom -> Shatter", 150, bp.GetSkillCooldown(4), HelluviaSovereignBladePlayer.SkillCooldownTicks[4], p.statMana >= 150, RubyFlash)
            };
            bp.SkillWheel.Draw(sb, descriptors, VoidBlack, PureScarlet, RubyGlint);
        }
    }
}

/// <summary>
/// Helluvia Sovereign Blade — Флагманский готический двуручный клинок мода `helluvia01` (Post-Supreme Calamitas · Тир 10 · Melee · v100_3).
/// </summary>
public sealed class HelluviaSovereignBlade : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/HelluviaSovereignBlade/HelluviaSovereignBlade";
    public const string GlowAssetPath = "helluvia01/Content/Assets/HelluviaSovereignBlade/HelluviaSovereignBlade_Glow";

    private static readonly Color PureScarlet = new(216, 8, 24);
    private static readonly Color RubyFlash = new(255, 22, 44);
    private static readonly Color RubyGlint = new(255, 168, 174);

    protected override DamageClass DefaultDamageType => DamageClass.Melee;
    protected override int SwingType => ModContent.ProjectileType<HelluviaFlagshipComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: PureScarlet,
            SecondaryColor: RubyFlash,
            Intensity: 2.95f,
            Spread: 0.44f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.32f,
            CoreOpacity: 1.55f,
            PulseSpeed: 5.2f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(1.15f, 0.10f, 0.18f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(platinum: 2, gold: 50),
        Damage = 1150,
        Crit = 35,
        Knockback = 12.0f,
        UseTicks = 13,
        AutoReuse = true,

        Grip = new Vector2(41f, 214f),
        TipAngle = -MathHelper.PiOver4,
        Length = 297f,
        Scale = 0.56f,
        HitBox = 64f,

        BladeLight = new Vector3(1.15f, 0.10f, 0.18f),
        SheenColor = PureScarlet,
        SwingSound = SoundID.Item71 with { Pitch = -0.28f, PitchVariance = 0.10f, Volume = 0.96f },

        IdleStance = null,

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: PureScarlet,
            DarkColor: new Color(4, 0, 2),
            HighlightColor: RubyGlint,
            AuraColor: RubyFlash,
            OutlineColor: new Color(2, 0, 2),
            WaveSpeed: 5.0f,
            BobAmplitude: 0.65f,
            EmberCount: 28,
            ShowDivider: true,
            DividerWidth: 660f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Supreme Calamitas • Melee", PureScarlet),

                TooltipEntry.Ability("Passive — Sovereign Resonance", RubyGlint),
                TooltipEntry.Text("All hits echo [c/FF162C:20% damage] to every other enemy on screen and inflict [c/D80818:Primordial Flame].\nStrikes launch guided projectiles. Dashing triggers an invulnerable [c/FFA8AE:360° spin slash]."),

                TooltipEntry.Ability("Skills — RMB Hold or [Weapon Skill 1–5]", PureScarlet),
                TooltipEntry.Bullet("[c/D80818:1. Pursuit (4s • 75 MP):] Invulnerable lunge. [c/FF162C:Recast] on hit for an aerial execution and disengage."),
                TooltipEntry.Bullet("[c/FF162C:2. Judgement (14s • 95 MP):] Invulnerable boss-chase combo. [c/FFA8AE:Recast] for a full-screen lattice cleave."),
                TooltipEntry.Bullet("[c/FFA8AE:3. Depth (5s • 125 MP):] Invulnerable plunge-and-pierce assault. [c/FF162C:Recast] for a 2s beam with free WASD flight (Space / LMB / Skill to cancel)."),
                TooltipEntry.Bullet("[c/D80818:4. Shadow Assault (5s • 135 MP):] Invulnerable blitz ending in a heavy burst and disengage."),
                TooltipEntry.Bullet("[c/FF162C:5. Dimension Sever (8s • 150 MP):] Invulnerable arena-wide multi-slash detonation."),

                TooltipEntry.Quote(
                    "«Black iron forged in the quiet between worlds; its ruby heart still remembers the first sin.»"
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
        if (player.altFunctionUse == 2)
            return false;

        var bp = player.GetModPlayer<HelluviaSovereignBladePlayer>();
        if (bp.SkillWheel.IsOpen)
            return false;

        // ЛКМ-атака мгновенно отменяет 5с алхимический лазер и сразу запускает удар мечом!
        if (bp.HasActiveDepthBeam)
            bp.CancelActiveDepthBeam();
        else if (bp.HasActiveSkillHoldout)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<HelluviaFlagshipComboHoldout>()] > 0)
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

        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);
        var comboPlayer = player.GetModPlayer<MeleeComboPlayer>();
        int baseDur = Math.Max(11, player.itemAnimationMax);

        // 6-шаговое комбо (5-й шаг = 360° Sovereign Eclipse, 6-й шаг = Final Edict: Dual-Guard Cross-Cleave!)
        int step = comboPlayer.AdvanceCustomCombo(Type, comboCount: 6, durationTicks: baseDur, comboWindowTicks: 64);
        int dur = step switch
        {
            0 => Math.Max(12, baseDur),
            1 => Math.Max(11, baseDur - 1),
            2 => Math.Max(14, baseDur + 1),
            3 => Math.Max(16, baseDur + 3), // 4-й удар: Cathedral Guillotine Slam
            4 => Math.Max(15, baseDur + 2), // 5-й удар: Sovereign Eclipse 360°
            _ => Math.Max(16, baseDur + 4)  // 6-й удар (Финишер): Final Edict: Dual-Guard Cross-Cleave!
        };

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<HelluviaFlagshipComboHoldout>(),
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
            .AddIngredient(ItemID.LunarBar, 30)
            .AddIngredient(ItemID.Ruby, 12)
            .AddIngredient(ItemID.Obsidian, 40);

        int shadowspec = MeleeCrossMod.CalamityItem("ShadowspecBar");
        int ashes = MeleeCrossMod.CalamityItem("AshesofAnnihilation", "BrimstoneSlag");
        if (shadowspec > 0)
            r.AddIngredient(shadowspec, 8);
        if (ashes > 0)
            r.AddIngredient(ashes, 12);
        else
            r.AddIngredient(ItemID.FragmentSolar, 20);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}

public sealed class Tier10FlagshipBossLootNPC : GlobalNPC
{
    public override void ModifyNPCLoot(NPC npc, NPCLoot npcLoot)
    {
        int flagship = ModContent.ItemType<HelluviaSovereignBlade>();
        int scalNpc = MeleeCrossMod.CalamityNpc("SupremeCalamitas");
        if (scalNpc <= 0)
            scalNpc = MeleeCrossMod.CalamityNpc("CalamitasClone");

        if (scalNpc > 0)
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, scalNpc, flagship, chanceDenominator: 3);
        else
            MeleeCrossMod.TryAddBossLoot(npc, npcLoot, NPCID.MoonLordCore, flagship, chanceDenominator: 6);
    }
}

public sealed class Tier10FlagshipBossBagLootItem : GlobalItem
{
    public override void ModifyItemLoot(Item item, ItemLoot itemLoot)
    {
        int flagship = ModContent.ItemType<HelluviaSovereignBlade>();
        int scalBag = MeleeCrossMod.CalamityItem("CalamitasCoffer", "SCalBag");
        if (scalBag > 0)
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, scalBag, flagship, chanceDenominator: 3);
        else
            MeleeCrossMod.TryAddBagLoot(item, itemLoot, ItemID.MoonLordBossBag, flagship, chanceDenominator: 6);
    }
}
