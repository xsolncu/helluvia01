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
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Управляет проклятым теневым одати Eclipse of the Envoy (Post-Signus · Тир 8 #5/5 · Melee · v90_2):
/// - 5-шаговое теневое флоу-комбо: Obsidian Draw -> Umbral Corkscrew -> Phantom Needle -> Crimson Cross -> Eclipse Horizon;
/// - 4 навыка (удержание ПКМ -> отпускание или глобальные бинды Weapon Skill 1–4):
///   1. Shadow Blink-Cut (7с • 90 MP): неуязвимый анти-клип рывок-разрез сквозь цель + теневой эхо-срез (+0.20с неуязвимости);
///   2. Signus Phantom Barrage (13с • 130 MP): 3 фланговые теневые копии Signus атакуют босса;
///   3. Nocturne of the Envoy (10с длит. • КД тикает ВО ВРЕМЯ длительности -> 0с после окончания! • 1с каст • 100 MP • отмена повторным нажатием):
///      готические фонари Signus с медленным спадом баффа (+50% MS, +25% AS, +50% Movement, +8 HP/s, +30% Crit; во тьме -30% MS, -15% AS, -12% DR);
///   4. Eclipse Gaze (переключаемый раз в 5с • 100 MP на вкл.): полная тьма + фиолетовый конус взгляда + фиолетовые контуры врагов/снарядов,
///      +20% MS, +70% Movement, и Shadow Dodge (1 раз за активацию, общий КД 45с: авто-уворот >=300px от удара!);
/// - КОМБО (`Eclipse Gaze` + `Nocturne of the Envoy` -> `Violet Solstice`):
///   Nocturne уходит на КД 30с, ВСЕ баффы Nocturne действуют ПОСТОЯННО (100%, без штрафов тьмы!), слева сверху восходит
///   Фиолетовое Солнце с длинными мягкими лучами сквозь тьму, а на фоне бушует 3D Град Белых Душ!
/// </summary>
public sealed class EclipseOfTheEnvoyPlayer : ModPlayer
{
    public const int SkillShadowBlinkCut = 0;    // КД 7с, 90 маны
    public const int SkillPhantomBarrage = 1;    // КД 13с, 130 маны
    public const int SkillNocturneDomain = 2;    // КД 10с (тикает во время 10с действия!) / 30с в комбо Violet Solstice
    public const int SkillEclipseGaze = 3;       // Переключаемый раз в 5с, 100 маны на вкл.

    public static readonly int[] SkillCooldownTicks = new int[] { 7 * 60, 13 * 60, 10 * 60, 5 * 60 };
    public static readonly int[] SkillManaCosts = new int[] { 90, 130, 100, 100 };

    public const int NocturneCastDuration = 60;         // 1.0с каст
    public const int NocturneDomainDuration = 10 * 60;  // 10.0с действие
    public const int SolsticeComboCooldownTicks = 30 * 60; // 30с КД при комбо с Eclipse Gaze!
    public const int ShadowDodgeCooldownTicks = 45 * 60;   // 45с КД на Shadow Dodge!
    public const int LanternShatterBlinkCooldownTicks = 12 * 60; // 12с КД Shadow Blink-Cut при рывке в фонарь!
    public const int BarrageMarkDurationTicks = 12 * 60; // 12с длительность фонарей-меток Phantom Barrage в Eclipse!
    public const int BarrageMarkPostCooldownTicks = 20 * 60; // 20с КД ПОСЛЕ окончания 12с метки!

    public readonly WeaponSkillWheelController SkillWheel = new();
    private readonly int[] _skillCds = new int[4];

    // Состояние `Nocturne of the Envoy` (и комбо `Violet Solstice`)
    private int _nocturneCastTicksLeft;
    private int _nocturneActiveTicksLeft;
    private bool _isSolsticeMode;
    private float _smoothedLightBuff01; // Плавно набирается у фонаря и МЕДЛЕННО спадает при уходе во тьму!

    // Состояние `Eclipse Gaze` (переключаемая способность раз в 5с + 1× Shadow Dodge с КД 45с!)
    public bool IsEclipseGazeActive { get; private set; }
    private bool _shadowDodgeArmedThisGaze;
    private int _shadowDodgeCooldownTicks;

    // Состояние Phantom Barrage (12с фонари-метки в Eclipse / Eclipse+Domain -> 20с КД ПОСЛЕ окончания!)
    private int _barrageMarkTicksLeft;
    private bool _barrageArenaConesActive;
    private int _barrageFlourishTicks;
    public bool IsBarrageMarkActive => _barrageMarkTicksLeft > 0;
    public int BarrageMarkTicksLeft => _barrageMarkTicksLeft;
    public bool IsBarrageSpotlightConesActive => _barrageMarkTicksLeft > 0 && _barrageArenaConesActive;

    public bool IsNocturneCasting => _nocturneCastTicksLeft > 0;
    public bool IsNocturneDomainActive => _nocturneActiveTicksLeft > 0 && !_isSolsticeMode;
    public bool IsVioletSolsticeActive => _nocturneActiveTicksLeft > 0 && _isSolsticeMode;
    public bool IsVioletSolsticeAnyActive => _isSolsticeMode && (_nocturneCastTicksLeft > 0 || _nocturneActiveTicksLeft > 0);
    public bool IsNocturneAnyActive => _nocturneCastTicksLeft > 0 || _nocturneActiveTicksLeft > 0;

    public float NocturneCastProgress01 => IsNocturneCasting ? Math.Clamp(1f - _nocturneCastTicksLeft / (float)NocturneCastDuration, 0f, 1f) : 0f;
    public float NocturneTimeRemaining01 => _nocturneActiveTicksLeft > 0 ? Math.Clamp(_nocturneActiveTicksLeft / (float)NocturneDomainDuration, 0f, 1f) : 0f;
    public int NocturneTicksLeft => _nocturneActiveTicksLeft;

    // Раздельные визуальные цели для шейдера SignusNocturneDomain.fx:
    public float NocturneLanternVisualTarget01 => _isSolsticeMode ? 0f : (IsNocturneDomainActive ? 1.0f : (IsNocturneCasting ? NocturneCastProgress01 : 0f));
    public float VioletSolsticeVisualTarget01 => !_isSolsticeMode ? 0f : (IsVioletSolsticeActive ? 1.0f : (IsNocturneCasting ? NocturneCastProgress01 : 0f));

    // Баффы света / дебаффы тьмы
    public float NocturneLightBuff01 => IsVioletSolsticeActive ? 1.0f : (IsNocturneDomainActive ? _smoothedLightBuff01 : 0f);
    public float NocturneDarkDebuff01 => IsNocturneDomainActive ? Math.Clamp((0.36f - _smoothedLightBuff01) / 0.36f, 0f, 1f) : 0f;

    // Статус Shadow Dodge для HUD
    public bool IsShadowDodgeReady => IsEclipseGazeActive && _shadowDodgeArmedThisGaze && _shadowDodgeCooldownTicks <= 0;
    public int ShadowDodgeCooldownLeft => _shadowDodgeCooldownTicks;

    // Живая поза одати
    private int _activePoseTicks;
    private float _activeArmRot;
    private float _activeBladeAngle;
    private bool _activeFlip;
    private float _activeExtendPx;
    public float OdachiScale { get; private set; } = 0.45f;

    // Форма Тени Signus в неуязвимых рывках
    private int _shadowFormTicks;
    private Vector2 _shadowFormDir = Vector2.UnitX;

    // Защитные окна
    private int _fullImmuneTicks;
    private int _contactImmuneTicks;

    // Плавные переходы углов комбо
    public float LastComboExitAngle { get; private set; }
    public int LastComboExitTicks { get; private set; }

    public struct OdachiAfterimage
    {
        public bool Active;
        public Vector2 HandWorld;
        public float Rot;
        public bool Flip;
        public float Scale;
        public int Age;
        public int MaxAge;
    }

    public const int AfterimageCap = 16;
    public readonly OdachiAfterimage[] Afterimages = new OdachiAfterimage[AfterimageCap];
    private int _afterimageCur;
    private int _shadowTicks;

    public int BladeHitFlashTicks { get; private set; }
    public float BladeHitFlashPower { get; private set; }
    private int _bladeRaysTicks;
    private float _bladeRaysPower;

    public bool HasActivePose => _activePoseTicks > 0;
    public bool IsShadowDashForm => _shadowFormTicks > 0;
    public float BladeHitFlash01 => Math.Clamp(BladeHitFlashTicks / 12f, 0f, 1f) * BladeHitFlashPower;
    public float BladeRaysBoost01 => Math.Clamp(_bladeRaysTicks / 12f, 0f, 1f) * _bladeRaysPower;

    public int GetSkillCooldown(int slot) => (slot >= 0 && slot < 4) ? _skillCds[slot] : 0;

    public void RecordComboExitAngle(float worldAngle)
    {
        LastComboExitAngle = worldAngle;
        LastComboExitTicks = 34;
    }

    public void KeepCombatProtection(int fullImmuneTicks = 0, int contactImmuneTicks = 0)
    {
        _contactImmuneTicks = Math.Max(_contactImmuneTicks, contactImmuneTicks);
        if (fullImmuneTicks > 0)
        {
            _fullImmuneTicks = Math.Max(_fullImmuneTicks, fullImmuneTicks);
            Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, fullImmuneTicks));
        }
    }

    public void KeepShadowAfterimages(int ticks = 6) =>
        _shadowTicks = Math.Max(_shadowTicks, ticks);

    public void KeepShadowDashForm(Vector2 moveDir, int ticks = 3)
    {
        _shadowFormTicks = Math.Max(_shadowFormTicks, ticks);
        if (moveDir.LengthSquared() > 0.04f)
            _shadowFormDir = Vector2.Normalize(moveDir);
        SignusAfterglowSystem.RecordShadowFormNode(Player.MountedCenter, _shadowFormDir);
    }

    public void CancelNocturneDomain()
    {
        bool wasAny = IsNocturneAnyActive;
        bool wasSol = _isSolsticeMode;
        _nocturneCastTicksLeft = 0;
        _nocturneActiveTicksLeft = 0;
        _isSolsticeMode = false;
        _smoothedLightBuff01 = 0f;

        if (wasAny && !Main.dedServ)
        {
            SignusAfterglowSystem.EmitUmbralWave(Player.MountedCenter, Vector2.UnitY, 0f, 20f, 155f, isAmethyst: true, maxAge: 18);
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.25f, Volume = 0.85f }, Player.MountedCenter);
            if (Player.whoAmI == Main.myPlayer)
                CombatText.NewText(Player.Hitbox, new Color(186, 118, 255), wasSol ? "✦ VIOLET SOLSTICE DISPELLED ✦" : "✦ NOCTURNE DISPELLED ✦", dramatic: false);
        }
    }

    public void RefreshLanternBuffFromShatter()
    {
        _smoothedLightBuff01 = 1.0f;
    }

    public void ReportBladeRaysBoost(float power01 = 0.85f, int ticks = 10)
    {
        _bladeRaysTicks = Math.Max(_bladeRaysTicks, ticks);
        _bladeRaysPower = MathF.Max(_bladeRaysPower, Math.Clamp(power01, 0.25f, 1.15f));
    }

    public void TriggerBladeHitFlash(float power01 = 0.72f)
    {
        BladeHitFlashTicks = Math.Max(BladeHitFlashTicks, power01 >= 0.85f ? 14 : 10);
        BladeHitFlashPower = MathF.Max(BladeHitFlashPower, Math.Clamp(power01, 0.35f, 1.15f));
    }

    public void ReportActivePose(float armRot, float bladeWorldAngle, bool flipVertically, float scale = 0.46f, float extendPx = 0f)
    {
        _activePoseTicks = 2;
        _activeArmRot = armRot;
        _activeBladeAngle = bladeWorldAngle;
        _activeFlip = flipVertically;
        OdachiScale = scale;
        _activeExtendPx = extendPx;
    }

    public void GetCurrentOdachiPose(out Vector2 handWorld, out float drawRot, out bool flipVertically, out float scale)
    {
        if (HasActivePose)
        {
            flipVertically = _activeFlip;
            scale = OdachiScale;
            drawRot = EclipseOfTheEnvoy.ComputeOdachiDrawRot(_activeBladeAngle, flipVertically);
            handWorld = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, _activeArmRot)
                + _activeBladeAngle.ToRotationVector2() * _activeExtendPx;
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.4f) * 0.020f;
        int dir = Player.direction;
        flipVertically = dir < 0;
        scale = 0.45f;
        float armRot = (0.34f + breath) * dir;
        float bladeAng = (dir > 0 ? 0.26f : (MathHelper.Pi - 0.26f)) + breath * dir;
        drawRot = EclipseOfTheEnvoy.ComputeOdachiDrawRot(bladeAng, flipVertically);
        handWorld = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, armRot);
    }

    private Vector2 OdachiLocalToWorld(float localDx, float localDy)
    {
        GetCurrentOdachiPose(out Vector2 hand, out float drawRot, out bool flip, out float scale);
        float dx = localDx * scale;
        float dy = localDy * scale * (flip ? -1f : 1f);
        float c = MathF.Cos(drawRot);
        float s = MathF.Sin(drawRot);
        return hand + new Vector2(dx * c - dy * s, dx * s + dy * c);
    }

    public Vector2 GetStarCoreWorld() => OdachiLocalToWorld(24.5f, -23.6f);
    public Vector2 GetBladeMidWorld() => OdachiLocalToWorld(83.5f, -80.5f);

    public void RecordOdachiAfterimage(Vector2 handWorld, float drawRot, bool flip, float scale, int maxAge = 10)
    {
        Afterimages[_afterimageCur] = new OdachiAfterimage
        {
            Active = true,
            HandWorld = handWorld,
            Rot = drawRot,
            Flip = flip,
            Scale = scale,
            Age = 0,
            MaxAge = Math.Max(5, maxAge)
        };
        _afterimageCur = (_afterimageCur + 1) % AfterimageCap;
    }

    /// <summary>
    /// Shadow Dodge (Eclipse Gaze · 1 раз за активацию · общий КД 45с):
    /// полностью обнуляет входящий удар и безопасно (анти-клип!) переносит игрока минимум в 300px от места удара!
    /// </summary>
    private bool TryTriggerShadowDodge(Vector2 threatWorld)
    {
        if (!IsShadowDodgeReady)
            return false;

        _shadowDodgeArmedThisGaze = false;
        _shadowDodgeCooldownTicks = ShadowDodgeCooldownTicks;

        Vector2 hitOrigin = Player.MountedCenter;
        Vector2 away = (hitOrigin - threatWorld).SafeNormalize(new Vector2(-Player.direction, -0.35f));

        // Ищем ближайшее безопасное место МИНИМУМ В 300px от точки получения урона (СТРОГО анти-клип сквозь стены!)
        Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
            Player, hitOrigin,
            minDist: 300f, maxDist: 520f,
            preferredDir: away,
            avoidCenter: hitOrigin, minDistFromAvoid: 300f,
            requireClearPath: true
        );
        ProjectileWeavePathfinder.TrySafeBlinkTo(Player, safeSpot, out Vector2 landed);

        KeepCombatProtection(fullImmuneTicks: 24, contactImmuneTicks: 24);
        KeepShadowAfterimages(16);
        Vector2 dodgeDir = (landed - hitOrigin).SafeNormalize(away);
        SignusAfterglowSystem.EmitShadowSeam(hitOrigin, landed, 13f, 26);
        SignusAfterglowSystem.EmitUmbralWave(hitOrigin, dodgeDir, -3.6f, 20f, 155f, isAmethyst: true, maxAge: 20);
        SignusAfterglowSystem.EmitUmbralWave(landed, dodgeDir, 3.6f, 22f, 175f, isAmethyst: false, maxAge: 22);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.36f, Volume = 0.98f }, landed);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.24f, Volume = 0.85f }, hitOrigin);
            EffectDrawing.SpawnSignusBurst(hitOrigin, 18, 5f, 18f);
            EffectDrawing.SpawnSignusBurst(landed, 20, 5.5f, 19f);
            if (Player.whoAmI == Main.myPlayer)
                CombatText.NewText(Player.Hitbox, new Color(238, 214, 255), "✦ SHADOW DODGE! (300px) ✦", dramatic: true);
        }

        return true;
    }

    public bool TryCastSkill(int slot)
    {
        if (slot < 0 || slot >= 4 || Player.whoAmI != Main.myPlayer)
            return false;

        // Повторное нажатие Навыка 3 (Nocturne / Violet Solstice) ОТМЕНЯЕТ активный домен в любой момент (0 маны)!
        if (slot == SkillNocturneDomain && IsNocturneAnyActive)
        {
            CancelNocturneDomain();
            return true;
        }

        // Выключение переключаемого Навыка 4 (Eclipse Gaze) — бесплатно, КД переключения 5с!
        if (slot == SkillEclipseGaze && IsEclipseGazeActive)
        {
            if (_skillCds[SkillEclipseGaze] > 0)
                return false;
            IsEclipseGazeActive = false;
            _shadowDodgeArmedThisGaze = false;
            _skillCds[SkillEclipseGaze] = SkillCooldownTicks[SkillEclipseGaze];
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.30f, Volume = 0.85f }, Player.MountedCenter);
                CombatText.NewText(Player.Hitbox, new Color(186, 118, 255), "✦ ECLIPSE GAZE OFF ✦", dramatic: false);
            }
            return true;
        }

        if (_skillCds[slot] > 0)
            return false;
        if (slot == SkillPhantomBarrage && IsBarrageMarkActive)
            return false;
        if (slot != SkillNocturneDomain && slot != SkillEclipseGaze
            && Player.ownedProjectileCounts[ModContent.ProjectileType<EclipseSkillHoldout>()] > 0)
            return false;

        int manaCost = SkillManaCosts[slot];
        if (!Player.CheckMana(manaCost, pay: true))
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.45f, Volume = 0.8f }, Player.MountedCenter);
                CombatText.NewText(Player.Hitbox, new Color(186, 118, 255), $"Need {manaCost} Mana!");
            }
            return false;
        }

        if (slot != SkillNocturneDomain && slot != SkillEclipseGaze)
        {
            int comboT = ModContent.ProjectileType<EclipseOdachiComboHoldout>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == Player.whoAmI && p.type == comboT)
                    p.Kill();
            }
        }

        Player.manaRegenDelay = (int)Player.maxRegenDelay;

        Item held = Player.HeldItem;
        int dmg = Player.GetWeaponDamage(held);
        float kb = Player.GetWeaponKnockback(held);
        IEntitySource src = Player.GetSource_ItemUse(held);
        Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);

        switch (slot)
        {
            case SkillShadowBlinkCut:
                // Во время Domain или Eclipse+Domain при нажатии возле фонаря: рывок В ФОНАРЬ (разбивает его!),
                // ПОЛНАЯ НЕУЯЗВИМОСТЬ на весь полёт и КД 12с! Если нажат НЕ в фонарь — игрок уязвим (КД 7с)!
                {
                    bool domainUp = IsNocturneDomainActive || IsVioletSolsticeActive;
                    int lanIdx = -1;
                    if (domainUp && SignusNocturneDomainSystem.TryFindLanternNear(Main.MouseWorld, out int foundIdx, out Vector2 foundWorld))
                    {
                        lanIdx = foundIdx;
                        _skillCds[SkillShadowBlinkCut] = LanternShatterBlinkCooldownTicks; // 12с КД!
                        aim = (foundWorld - Player.MountedCenter).SafeNormalize(aim);
                    }
                    else
                    {
                        _skillCds[SkillShadowBlinkCut] = SkillCooldownTicks[SkillShadowBlinkCut]; // 7с КД (уязвимый рывок)
                    }

                    Projectile.NewProjectile(
                        src, Player.MountedCenter, aim,
                        ModContent.ProjectileType<EclipseSkillHoldout>(),
                        dmg, kb * 1.4f, Player.whoAmI,
                        ai0: EclipseSkillHoldout.ModeShadowBlinkCut,
                        ai1: held.type,
                        ai2: lanIdx
                    );
                }
                break;

            case SkillPhantomBarrage:
                // 3 режима Phantom Barrage:
                // 1) Без Eclipse -> 3 100%-хоминговые теневые копии Signus + эффектный выпуск от игрока (КД 13с);
                // 2) В Eclipse -> над всеми врагами (кроме сегментов червей) появляется освещающий фонарь на 12с (+20% крит шанс, +20% крит сила, +1% урон/удар до 40 стаков, КД 20с ПОСЛЕ окончания!);
                // 3) В Eclipse + Domain -> то же самое + ВСЕ фонари арены светят конусом в босса (+25% силы дебаффа за каждый фонарь)!
                if (IsEclipseGazeActive || IsVioletSolsticeActive)
                {
                    bool withArenaCones = IsVioletSolsticeActive;
                    _barrageMarkTicksLeft = BarrageMarkDurationTicks; // 12с
                    _barrageArenaConesActive = withArenaCones;
                    _barrageFlourishTicks = 16;

                    int markedCount = 0;
                    const float markRadSq = 2400f * 2400f;
                    for (int i = 0; i < Main.maxNPCs; i++)
                    {
                        NPC n = Main.npc[i];
                        if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter || !n.CanBeChasedBy())
                            continue;
                        if (SignusLanternMarkGlobalNPC.IsWormBodyOrTail(n))
                            continue;
                        if (Vector2.DistanceSquared(Player.MountedCenter, n.Center) > markRadSq)
                            continue;

                        if (n.TryGetGlobalNPC<SignusLanternMarkGlobalNPC>(out var mark))
                        {
                            mark.ApplyMark(BarrageMarkDurationTicks, Player.whoAmI);
                            markedCount++;
                            if (!Main.dedServ)
                                SignusAfterglowSystem.EmitUmbralWave(n.Top + new Vector2(0f, -64f), Vector2.UnitY, 0f, 16f, 115f, isAmethyst: true, maxAge: 18);
                        }
                    }

                    ReportBladeRaysBoost(1.18f, 22);
                    SignusAfterglowSystem.EmitUmbralWave(Player.MountedCenter, Vector2.UnitY, 0f, 24f, 220f, isAmethyst: true, maxAge: 22);
                    SignusNocturneDomainSystem.TriggerPixelSortBurst(withArenaCones ? 0.85f : 0.45f);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = withArenaCones ? -0.18f : 0.16f, Volume = 1.0f }, Player.MountedCenter);
                        EffectDrawing.SpawnSignusBurst(Player.MountedCenter, 26, 6f, 22f);
                        EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter, 24, 13f, 52f, new Color(186, 118, 255), new Color(246, 224, 255), 0.88f, 7, 18, 1.38f);
                        string mTxt = withArenaCones
                            ? $"✦ LANTERN CONVERGENCE ({markedCount} MARKED • CONE AMPS +25%/EACH!) ✦"
                            : $"✦ ECLIPSE LANTERN MARK ({markedCount} FOES • 12s • +20% CRIT) ✦";
                        CombatText.NewText(Player.Hitbox, new Color(238, 214, 255), mTxt, dramatic: true);
                    }
                }
                else
                {
                    _skillCds[SkillPhantomBarrage] = SkillCooldownTicks[SkillPhantomBarrage]; // 13с КД
                    _barrageFlourishTicks = 16;

                    NPC? boss = CombatTargetingHelper.FindBossOrHighestHpTarget(Player.MountedCenter, 2200f);
                    Vector2 targetPos = boss != null ? boss.Center : Main.MouseWorld;
                    int cloneDmg = Math.Max(1, (int)MathF.Round(dmg * 1.90f));
                    float baseAng = aim.ToRotation();
                    for (int k = 0; k < 3; k++)
                    {
                        float spread = (k - 1) * 0.58f;
                        Vector2 spawnPt = Player.MountedCenter + (baseAng + spread).ToRotationVector2() * 48f;
                        Vector2 initDir = (baseAng + spread * 1.15f).ToRotationVector2();
                        Projectile.NewProjectile(
                            src, spawnPt, initDir,
                            ModContent.ProjectileType<SignusAssassinClone>(),
                            cloneDmg, kb, Player.whoAmI,
                            ai0: k * 6,
                            ai1: boss != null ? boss.whoAmI : -1
                        );
                    }

                    // Эффектный выпуск 100%-хоминговых снарядов от самого игрока!
                    ReportBladeRaysBoost(1.15f, 18);
                    SignusAfterglowSystem.EmitSlash(Player.MountedCenter + aim * 24f, 340f, baseAng + Player.direction * 1.2f, Player.direction, 3.85f, baseAng, 0.42f, 0.90f, 26);
                    SignusAfterglowSystem.EmitUmbralWave(Player.MountedCenter + aim * 18f, aim, 3.2f, 20f, 165f, isAmethyst: true, maxAge: 20);
                    SignusAfterglowSystem.EmitUmbralWave(Player.MountedCenter, aim, -2.5f, 16f, 118f, isAmethyst: false, maxAge: 16);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.22f, Volume = 0.96f }, Player.MountedCenter);
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.28f, Volume = 0.96f }, Player.MountedCenter);
                        EffectDrawing.SpawnSignusBurst(Player.MountedCenter + aim * 22f, 24, 6f, 22f);
                        EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter + aim * 18f, 22, 13f, 52f, new Color(186, 86, 255), new Color(246, 224, 255), 0.87f, 7, 18, 1.38f, coneAngle: baseAng, coneSpread: 1.25f);
                        CombatText.NewText(Player.Hitbox, new Color(186, 86, 255), "✦ SIGNUS PHANTOM BARRAGE (3× HOMING) ✦", dramatic: true);
                    }
                }
                break;

            case SkillNocturneDomain:
                // КОМБО: если активировать Domain во время Eclipse Gaze -> VIOLET SOLSTICE:
                // КД 30с, постоянные 100% баффы, вечная подсветка врагов/пуль, Фиолетовое Солнце и
                // резко появляющиеся с вспышкой + PixelSort Z-depth фонари (которые плавно исчезают и возвращаются через Z + Opacity)!
                if (IsEclipseGazeActive)
                {
                    _isSolsticeMode = true;
                    _nocturneCastTicksLeft = NocturneCastDuration;
                    _nocturneActiveTicksLeft = 0;
                    _smoothedLightBuff01 = 1.0f;
                    _skillCds[SkillNocturneDomain] = SolsticeComboCooldownTicks; // 30с КД!
                    ReportBladeRaysBoost(1.20f, NocturneCastDuration);
                    SignusAfterglowSystem.EmitUmbralWave(Player.MountedCenter, Vector2.UnitY, 0f, 28f, 280f, isAmethyst: true, maxAge: 30);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.34f, Volume = 1.0f }, Player.MountedCenter);
                        EffectDrawing.SpawnSignusBurst(Player.MountedCenter, 28, 6f, 22f);
                        CombatText.NewText(Player.Hitbox, new Color(238, 214, 255), "✦ INVOKING VIOLET SOLSTICE... (30s CD) ✦", dramatic: true);
                    }
                }
                else
                {
                    _isSolsticeMode = false;
                    _nocturneCastTicksLeft = NocturneCastDuration;
                    _nocturneActiveTicksLeft = 0;
                    _smoothedLightBuff01 = 0.65f;
                    SignusNocturneDomainSystem.SeedDomainAround(Player.MountedCenter, abruptFlashWithPixelSort: false);
                    ReportBladeRaysBoost(1.15f, NocturneCastDuration);
                    SignusAfterglowSystem.EmitUmbralWave(Player.MountedCenter, Vector2.UnitY, 0f, 24f, 240f, isAmethyst: true, maxAge: 28);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.30f, Volume = 0.96f }, Player.MountedCenter);
                        EffectDrawing.SpawnSignusBurst(Player.MountedCenter, 22, 5f, 18f);
                        CombatText.NewText(Player.Hitbox, new Color(186, 118, 255), "✦ INVOKING NOCTURNE OF THE ENVOY... ✦", dramatic: true);
                    }
                }
                break;

            case SkillEclipseGaze:
                // Переключаемая способность раз в 5 сек! Взводит 1 заряд Shadow Dodge (если 45с КД Shadow Dodge готов!)
                IsEclipseGazeActive = true;
                _skillCds[SkillEclipseGaze] = SkillCooldownTicks[SkillEclipseGaze]; // 5с КД переключения
                _shadowDodgeArmedThisGaze = _shadowDodgeCooldownTicks <= 0;
                ReportBladeRaysBoost(1.05f, 18);
                SignusAfterglowSystem.EmitUmbralWave(Player.MountedCenter, aim, 2.6f, 22f, 195f, isAmethyst: true, maxAge: 22);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.16f, Volume = 0.96f }, Player.MountedCenter);
                    EffectDrawing.SpawnSignusBurst(Player.MountedCenter, 22, 5f, 18f);
                    string dodgeHint = _shadowDodgeArmedThisGaze ? " • SHADOW DODGE ARMED!" : $" • DODGE CD {_shadowDodgeCooldownTicks / 60f:0.0}s";
                    CombatText.NewText(Player.Hitbox, new Color(198, 92, 255), $"✦ ECLIPSE GAZE ON{dodgeHint} ✦", dramatic: true);
                }
                break;
        }

        return true;
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_fullImmuneTicks > 0 || _contactImmuneTicks > 0)
            return false;
        if (TryTriggerShadowDodge(npc.Center))
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (_fullImmuneTicks > 0)
            return false;
        if (TryTriggerShadowDodge(proj.Center))
            return false;
        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (_fullImmuneTicks > 0)
            return true;
        if (TryTriggerShadowDodge(Player.MountedCenter + new Vector2(info.HitDirection * 100f, 0f)))
            return true;
        return base.FreeDodge(info);
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (IsShadowDashForm)
        {
            foreach (PlayerDrawLayer layer in PlayerDrawLayerLoader.Layers)
                layer.Hide();
        }
    }

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (IsShadowDashForm)
        {
            r = 0f; g = 0f; b = 0f; a = 0f;
        }
    }

    public override void ResetEffects()
    {
        for (int i = 0; i < 4; i++)
            if (_skillCds[i] > 0) _skillCds[i]--;

        if (_shadowDodgeCooldownTicks > 0)
            _shadowDodgeCooldownTicks--;
        if (_barrageFlourishTicks > 0)
            _barrageFlourishTicks--;
        if (_barrageMarkTicksLeft > 0)
        {
            _barrageMarkTicksLeft--;
            if (_barrageMarkTicksLeft == 0)
            {
                _barrageArenaConesActive = false;
                // КД 20с запускается СТРОГО ПОСЛЕ окончания 12с действия фонарей-меток!
                _skillCds[SkillPhantomBarrage] = BarrageMarkPostCooldownTicks;
            }
        }

        // Тикаем 1.0с каст -> 10.0с действие (КД 10с тикает ВО ВРЕМЯ 10с длительности, поэтому по окончании сразу 0с!)
        if (_nocturneCastTicksLeft > 0)
        {
            _nocturneCastTicksLeft--;
            if (_nocturneCastTicksLeft == 0)
            {
                _nocturneActiveTicksLeft = NocturneDomainDuration;
                if (_isSolsticeMode)
                {
                    // Резкое появление Z-depth фонарей с вспышкой и коротким PixelSort!
                    SignusNocturneDomainSystem.SeedDomainAround(Player.MountedCenter, abruptFlashWithPixelSort: true);
                }
                else
                {
                    _skillCds[SkillNocturneDomain] = NocturneDomainDuration; // 10с КД тикает параллельно 10с действию!
                }

                SignusAfterglowSystem.EmitUmbralWave(Player.MountedCenter, Vector2.UnitY, 0f, 30f, 320f, isAmethyst: true, maxAge: 28);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.14f, Volume = 1.0f }, Player.MountedCenter);
                    if (Player.whoAmI == Main.myPlayer)
                    {
                        string msg = _isSolsticeMode
                            ? "✦ VIOLET SOLSTICE RISEN (10s • FULL BUFFS + ETERNAL SIGHT!) ✦"
                            : "✦ NOCTURNE OF THE ENVOY (10s • Recast to Cancel) ✦";
                        CombatText.NewText(Player.Hitbox, new Color(238, 214, 255), msg, dramatic: true);
                    }
                }
            }
        }
        else if (_nocturneActiveTicksLeft > 0)
        {
            _nocturneActiveTicksLeft--;
            if (_nocturneActiveTicksLeft == 0)
            {
                _isSolsticeMode = false;
                _smoothedLightBuff01 = 0f;
            }
        }

        if (_fullImmuneTicks > 0) _fullImmuneTicks--;
        if (_contactImmuneTicks > 0) _contactImmuneTicks--;
        if (_activePoseTicks > 0) _activePoseTicks--;
        if (_shadowFormTicks > 0) _shadowFormTicks--;
        if (_shadowTicks > 0) _shadowTicks--;
        if (LastComboExitTicks > 0) LastComboExitTicks--;
        if (BladeHitFlashTicks > 0)
        {
            BladeHitFlashTicks--;
            if (BladeHitFlashTicks == 0) BladeHitFlashPower = 0f;
        }
        if (_bladeRaysTicks > 0)
        {
            _bladeRaysTicks--;
            if (_bladeRaysTicks == 0) _bladeRaysPower = 0f;
        }

        for (int i = 0; i < AfterimageCap; i++)
        {
            if (!Afterimages[i].Active) continue;
            Afterimages[i].Age++;
            if (Afterimages[i].Age >= Afterimages[i].MaxAge)
                Afterimages[i].Active = false;
        }
    }

    public override void PostUpdateEquips()
    {
        if (Player.HeldItem.type != ModContent.ItemType<EclipseOfTheEnvoy>())
            return;

        // 1. Обновляем плавный бафф от фонаря (в Violet Solstice фиксирован на 100%, в Nocturne — медленно спадает!)
        if (IsVioletSolsticeActive)
        {
            _smoothedLightBuff01 = 1.0f;
        }
        else if (IsNocturneDomainActive)
        {
            float rawLight = SignusNocturneDomainSystem.EvaluatePlayerLanternLight(Player.MountedCenter, out _, out _);
            float targetBuff = Math.Clamp((rawLight - 0.22f) / 0.78f, 0f, 1f);
            // Быстрый набор при приближении к фонарю (+0.09/t), ОЩУТИМО МЕДЛЕННЫЙ спад при выходе во тьму (-0.0085/t ~ 2с)!
            if (targetBuff > _smoothedLightBuff01)
                _smoothedLightBuff01 = MathF.Min(targetBuff, _smoothedLightBuff01 + 0.09f);
            else
                _smoothedLightBuff01 = MathF.Max(targetBuff, _smoothedLightBuff01 - 0.0085f);
        }
        else
        {
            _smoothedLightBuff01 = MathF.Max(0f, _smoothedLightBuff01 - 0.04f);
        }

        // 2. Баффы/дебаффы Nocturne of the Envoy (и постоянные 100% баффы в Violet Solstice!)
        float buff = NocturneLightBuff01;
        float debuff = NocturneDarkDebuff01;

        if (buff > 0.01f)
        {
            Player.moveSpeed += 0.50f * buff;
            Player.GetAttackSpeed(DamageClass.Melee) += 0.25f * buff;
            Player.GetCritChance(DamageClass.Melee) += 30f * buff; // +30% шанс крита от фонаря!
        }

        if (debuff > 0.01f)
        {
            Player.moveSpeed -= 0.30f * debuff;
            Player.GetAttackSpeed(DamageClass.Melee) -= 0.15f * debuff;
            Player.endurance -= 0.12f * debuff;
        }

        // 3. Бафф скорости Eclipse Gaze (+20% MS)
        if (IsEclipseGazeActive)
            Player.moveSpeed += 0.20f;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (Player.HeldItem.type != ModContent.ItemType<EclipseOfTheEnvoy>())
            return;

        float buff = NocturneLightBuff01;
        float debuff = NocturneDarkDebuff01;

        float maxSpdMult = 1f;
        float accelAdd = 0f;
        float slowAdd = 0f;

        // В свете фонаря (или постоянно в Violet Solstice): +50% MS & +50% Movement (friction & acceleration)!
        if (buff > 0.01f)
        {
            maxSpdMult += 0.36f * buff;
            accelAdd += 0.50f * buff;
            slowAdd += 0.50f * buff;
        }

        // В Eclipse Gaze: +20% скорости и +70% Movement (отзывчивость, ускорение и трение)!
        if (IsEclipseGazeActive)
        {
            maxSpdMult += 0.16f;
            accelAdd += 0.70f;
            slowAdd += 0.70f;
        }

        if (debuff > 0.01f)
            maxSpdMult -= 0.24f * debuff;

        Player.maxRunSpeed *= MathF.Max(0.55f, maxSpdMult);
        Player.runAcceleration *= (1f + accelAdd);
        Player.runSlowdown *= (1f + slowAdd);

        // Чёткое гашение инерции при смене направления, когда активен бонус Movement!
        if ((accelAdd > 0.25f) && ((Player.controlLeft && Player.velocity.X > 1.0f) || (Player.controlRight && Player.velocity.X < -1.0f)))
            Player.velocity.X *= 0.80f;
    }

    public override void UpdateLifeRegen()
    {
        if (Player.HeldItem.type != ModContent.ItemType<EclipseOfTheEnvoy>())
            return;

        float buff = NocturneLightBuff01;
        if (buff > 0.05f)
            Player.lifeRegen += (int)MathF.Round(16f * buff); // До +8 HP/s!
    }

    public override void PostUpdate()
    {
        if ((_shadowTicks > 0 || IsNocturneCasting || IsEclipseGazeActive) && !IsShadowDashForm)
        {
            Player.armorEffectDrawShadow = true;
            Player.armorEffectDrawShadowEOCShield = true;
        }

        int itemType = ModContent.ItemType<EclipseOfTheEnvoy>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;
        if (!holding)
        {
            SkillWheel.Close();
            if (IsNocturneAnyActive)
                CancelNocturneDomain();
            if (IsEclipseGazeActive)
            {
                IsEclipseGazeActive = false;
                _shadowDodgeArmedThisGaze = false;
            }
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

            bool wheelAllowed = Player.ownedProjectileCounts[ModContent.ProjectileType<EclipseSkillHoldout>()] == 0;
            if (SkillWheel.Update(Player, wheelAllowed, slotCount: 4, out int confirmedSlot))
                TryCastSkill(confirmedSlot);
        }

        if (!Main.dedServ)
        {
            if (IsShadowDashForm)
            {
                SignusAfterglowSystem.RecordShadowFormNode(Player.MountedCenter, Player.velocity);
            }
            else
            {
                Vector2 starW = GetStarCoreWorld();
                Vector2 midW = GetBladeMidWorld();
                Lighting.AddLight(starW, new Vector3(0.82f, 0.16f, 0.48f) * 0.68f);

                if (IsNocturneCasting && Main.GameUpdateCount % 3 == 0)
                {
                    Vector2 rOff = Main.rand.NextVector2CircularEdge(90f, 90f);
                    ParticleSystem.Spawn(EffectDrawing.SignusAmethystShardParticle, Player.MountedCenter + rOff, -rOff * 0.08f, 0.95f, 18);
                }
                else if (Main.GameUpdateCount % (HasActivePose ? 3 : 7) == 0)
                {
                    ParticleSystem.Spawn(
                        (Main.GameUpdateCount % 6 == 0) ? EffectDrawing.SignusAmethystShardParticle : EffectDrawing.SignusCrimsonEmberParticle,
                        Vector2.Lerp(starW, midW, Main.rand.NextFloat(0.1f, 1.15f)) + Main.rand.NextVector2Circular(10f, 10f),
                        new Vector2(Main.rand.NextFloat(-1.1f, 1.1f), Main.rand.NextFloat(-2.2f, -0.4f)) + Player.velocity * 0.22f,
                        Main.rand.NextFloat(0.45f, 0.86f), Main.rand.Next(14, 24)
                    );
                }
            }
        }

        bool busy = Player.ownedProjectileCounts[ModContent.ProjectileType<EclipseOdachiComboHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<EclipseSkillHoldout>()] > 0;
        if (!busy)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.4f) * 0.020f;
            if (IsNocturneCasting)
            {
                float raiseAng = -MathHelper.PiOver2 + 0.22f * Player.direction;
                float armC = raiseAng - MathHelper.PiOver2;
                Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armC);
                ReportActivePose(armC, raiseAng, Player.direction < 0, scale: 0.46f);
            }
            else if (_barrageFlourishTicks > 0)
            {
                float f01 = 1f - _barrageFlourishTicks / 16f;
                float flAng = MathHelper.Lerp(-1.8f, 0.65f, f01) * Player.direction + (Player.direction < 0 ? MathHelper.Pi : 0f);
                float armF = flAng - MathHelper.PiOver2;
                Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armF);
                ReportActivePose(armF, flAng, Player.direction < 0, scale: 0.47f, extendPx: MathF.Sin(f01 * MathHelper.Pi) * 10f);
            }
            else
            {
                Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (0.34f + breath) * Player.direction);
            }
        }
    }

    public override void UpdateDead()
    {
        Array.Clear(_skillCds, 0, _skillCds.Length);
        _nocturneCastTicksLeft = 0;
        _nocturneActiveTicksLeft = 0;
        _isSolsticeMode = false;
        _smoothedLightBuff01 = 0f;
        IsEclipseGazeActive = false;
        _shadowDodgeArmedThisGaze = false;
        _shadowDodgeCooldownTicks = 0;
        _barrageMarkTicksLeft = 0;
        _barrageArenaConesActive = false;
        _barrageFlourishTicks = 0;
        _fullImmuneTicks = 0;
        _contactImmuneTicks = 0;
        _activePoseTicks = 0;
        _shadowFormTicks = 0;
        _shadowTicks = 0;
        LastComboExitTicks = 0;
        BladeHitFlashTicks = 0;
        BladeHitFlashPower = 0f;
        _bladeRaysTicks = 0;
        _bladeRaysPower = 0f;
        SkillWheel.Close();
        Array.Clear(Afterimages, 0, Afterimages.Length);
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Рисует чистый металлический одати Eclipse of the Envoy в слое Between(Torso, ArmOverItem)
/// с тёмными, полупрозрачными теневыми afterimages!
/// </summary>
public sealed class EclipseOfTheEnvoyDrawLayer : PlayerDrawLayer
{
    private static readonly Color ShadowSilhouette = new(18, 5, 32);
    private static readonly Color DarkVioletEdge = new(126, 36, 198);
    private static readonly Color SignusCrimson = new(210, 24, 78);
    private static readonly Color PurpleBolt = new(186, 86, 255);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<EclipseOfTheEnvoy>())
            return false;
        return !p.GetModPlayer<EclipseOfTheEnvoyPlayer>().IsShadowDashForm;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var ep = p.GetModPlayer<EclipseOfTheEnvoyPlayer>();
        int itemType = ModContent.ItemType<EclipseOfTheEnvoy>();

        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(EclipseOfTheEnvoy.GlowAssetPath).Value;
        Vector2 grip = EclipseOfTheEnvoy.OdachiGrip;

        for (int i = 0; i < EclipseOfTheEnvoyPlayer.AfterimageCap; i++)
        {
            ref readonly var ai = ref ep.Afterimages[i];
            if (!ai.Active) continue;
            float fade = 1f - Math.Clamp(ai.Age / (float)ai.MaxAge, 0f, 1f);
            float f2 = fade * fade;
            Vector2 aiOrig = new Vector2(grip.X, ai.Flip ? (tex.Height - grip.Y) : grip.Y);
            SpriteEffects aiFx = ai.Flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 aiPos = ai.HandWorld - Main.screenPosition;

            drawInfo.DrawDataCache.Add(new DrawData(tex, aiPos, null, ShadowSilhouette * (0.34f * f2), ai.Rot, aiOrig, ai.Scale, aiFx, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, aiPos, null, EffectDrawing.Emission(DarkVioletEdge, 0.56f * f2), ai.Rot, aiOrig, ai.Scale, aiFx, 0));
        }

        ep.GetCurrentOdachiPose(out Vector2 handWorld, out float drawRot, out bool flip, out float scale);
        Vector2 orig = new Vector2(grip.X, flip ? (tex.Height - grip.Y) : grip.Y);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = handWorld - Main.screenPosition;

        float boost = ep.BladeHitFlash01 * 1.35f + ep.BladeRaysBoost01 * 0.68f + (ep.IsNocturneAnyActive || ep.IsEclipseGazeActive ? 0.55f : 0f);
        float pulse = 0.88f + 0.14f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.5f);

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, drawRot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(SignusCrimson, (1.65f + boost) * pulse), drawRot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(PurpleBolt, (0.58f + boost * 0.42f) * pulse), drawRot, orig, scale, fx, 0));
    }
}

/// <summary>
/// HUD Eclipse of the Envoy: статус Eclipse Gaze + Shadow Dodge, статус Nocturne / Violet Solstice + колесо навыков!
/// </summary>
public sealed class EclipseOfTheEnvoyHudOverlay : ModSystem
{
    private static readonly Color ObsidianVoid = new(10, 4, 20);
    private static readonly Color SignusCrimson = new(214, 26, 82);
    private static readonly Color PurpleBolt = new(186, 86, 255);
    private static readonly Color TenderLavender = new(238, 214, 255);
    private static readonly Color DarkWarn = new(156, 78, 168);
    private static readonly Color MutedGray = new(156, 144, 174);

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
            "helluvia01: Eclipse of the Envoy HUD & Skill Wheel",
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
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<EclipseOfTheEnvoy>())
            return;

        var ep = p.GetModPlayer<EclipseOfTheEnvoyPlayer>();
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
        if (ep.IsNocturneCasting)
        {
            EffectDrawing.DrawMeleeChargeBar(sb, p.Bottom + new Vector2(0f, nextY), ep.NocturneCastProgress01, widthPx: 110f, darkColor: ObsidianVoid, fillColor: PurpleBolt, coreColor: TenderLavender);
            string cTxt = ep.IsVioletSolsticeAnyActive ? "✦ RISING VIOLET SOLSTICE (1.0s) ✦" : "✦ CASTING NOCTURNE (1.0s • S3 CANCEL) ✦";
            Vector2 cOrig = font.MeasureString(cTxt) * 0.5f;
            Vector2 cPos = p.Bottom + new Vector2(0f, nextY + 14f) - Main.screenPosition;
            sb.DrawString(font, cTxt, cPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, cOrig, 0.52f, SpriteEffects.None, 0f);
            sb.DrawString(font, cTxt, cPos, TenderLavender, 0f, cOrig, 0.52f, SpriteEffects.None, 0f);
            nextY += 28f;
        }
        else if (ep.IsVioletSolsticeActive)
        {
            EffectDrawing.DrawMeleeChargeBar(sb, p.Bottom + new Vector2(0f, nextY), ep.NocturneTimeRemaining01, widthPx: 116f, darkColor: ObsidianVoid, fillColor: TenderLavender, coreColor: Color.White);
            string solTxt = $"✦ VIOLET SOLSTICE {ep.NocturneTicksLeft / 60f:0.0}s (FULL BUFFS • ETERNAL SIGHT • +30% CRIT) ✦";
            Vector2 sOrig = font.MeasureString(solTxt) * 0.5f;
            Vector2 sPos = p.Bottom + new Vector2(0f, nextY + 14f) - Main.screenPosition;
            sb.DrawString(font, solTxt, sPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, sOrig, 0.52f, SpriteEffects.None, 0f);
            sb.DrawString(font, solTxt, sPos, TenderLavender, 0f, sOrig, 0.52f, SpriteEffects.None, 0f);
            nextY += 28f;
        }
        else if (ep.IsNocturneDomainActive)
        {
            float rem = ep.NocturneTimeRemaining01;
            float b = ep.NocturneLightBuff01;
            float d = ep.NocturneDarkDebuff01;
            Color barCol = b >= d ? PurpleBolt : SignusCrimson;
            EffectDrawing.DrawMeleeChargeBar(sb, p.Bottom + new Vector2(0f, nextY), rem, widthPx: 112f, darkColor: ObsidianVoid, fillColor: barCol, coreColor: TenderLavender);

            string statusTxt = b > 0.12f
                ? $"✦ LANTERN LIGHT {ep.NocturneTicksLeft / 60f:0.0}s (+{(int)(50 * b)}% MS • +{(int)(25 * b)}% AS • +{(int)(30 * b)}% CRIT • +{8 * b:0.0} HP/s) ✦"
                : (d > 0.12f
                    ? $"✦ UMBRAL DARKNESS {ep.NocturneTicksLeft / 60f:0.0}s (-{(int)(30 * d)}% MS • -{(int)(15 * d)}% AS • -{(int)(12 * d)}% DR) ✦"
                    : $"✦ NOCTURNE {ep.NocturneTicksLeft / 60f:0.0}s • [S3 CANCEL] ✦");
            Vector2 sOrig = font.MeasureString(statusTxt) * 0.5f;
            Vector2 sPos = p.Bottom + new Vector2(0f, nextY + 14f) - Main.screenPosition;
            sb.DrawString(font, statusTxt, sPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, sOrig, 0.51f, SpriteEffects.None, 0f);
            sb.DrawString(font, statusTxt, sPos, b > 0.12f ? TenderLavender : (d > 0.12f ? SignusCrimson : DarkWarn), 0f, sOrig, 0.51f, SpriteEffects.None, 0f);
            nextY += 28f;
        }

        if (ep.IsEclipseGazeActive)
        {
            string dodgeTxt = ep.IsShadowDodgeReady
                ? "SHADOW DODGE READY"
                : (ep.ShadowDodgeCooldownLeft > 0 ? $"DODGE CD {ep.ShadowDodgeCooldownLeft / 60f:0.0}s" : "DODGE USED");
            string gTxt = $"✦ ECLIPSE GAZE (+20% MS • +70% MOVE • {dodgeTxt}) ✦";
            Vector2 gOrig = font.MeasureString(gTxt) * 0.5f;
            Vector2 gPos = p.Bottom + new Vector2(0f, nextY + 6f) - Main.screenPosition;
            sb.DrawString(font, gTxt, gPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, gOrig, 0.50f, SpriteEffects.None, 0f);
            sb.DrawString(font, gTxt, gPos, ep.IsShadowDodgeReady ? PurpleBolt : MutedGray, 0f, gOrig, 0.50f, SpriteEffects.None, 0f);
            nextY += 18f;
        }

        bool anyCd = ep.ShadowDodgeCooldownLeft > 0 || ep.IsBarrageMarkActive;
        for (int i = 0; i < 4 && !anyCd; i++)
            if (ep.GetSkillCooldown(i) > 0) anyCd = true;

        if (anyCd)
        {
            string[] tags = new string[] { "BLINK", "CLONES", "NOCTURNE", "GAZE" };
            string cdLine = "";
            for (int i = 0; i < 4; i++)
            {
                int cd = ep.GetSkillCooldown(i);
                string kLbl = WeaponSkillKeybindSystem.GetSlotKeyLabel(i);
                if (i > 0) cdLine += "  ";
                if (i == 1 && ep.IsBarrageMarkActive)
                    cdLine += $"{kLbl}:MARK {ep.BarrageMarkTicksLeft / 60f:0.0}s";
                else if (i == 2 && ep.IsNocturneAnyActive)
                    cdLine += $"{kLbl}:CANCEL";
                else if (i == 3 && ep.IsEclipseGazeActive)
                    cdLine += cd > 0 ? $"{kLbl}:GAZE ON ({cd / 60f:0.0}s)" : $"{kLbl}:GAZE OFF";
                else
                    cdLine += cd > 0 ? $"{kLbl}:{tags[i]} {cd / 60f:0.0}s" : $"{kLbl}:{tags[i]} RDY";
            }
            Vector2 cOrig = font.MeasureString(cdLine) * 0.5f;
            Vector2 cPos = p.Bottom + new Vector2(0f, nextY + 8f) - Main.screenPosition;
            sb.DrawString(font, cdLine, cPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, cOrig, 0.49f, SpriteEffects.None, 0f);
            sb.DrawString(font, cdLine, cPos, MutedGray, 0f, cOrig, 0.49f, SpriteEffects.None, 0f);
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

        if (ep.SkillWheel.IsOpen)
        {
            bool nocActive = ep.IsNocturneAnyActive;
            bool gazeOn = ep.IsEclipseGazeActive;
            string nocTitle = nocActive ? "Cancel Nocturne" : (gazeOn ? "Violet Solstice" : "Nocturne Domain");
            string nocSub = nocActive ? "Dispel Darkness" : (gazeOn ? "COMBO! 30s CD" : "10s Lantern Realm");
            int nocMaxCd = gazeOn ? EclipseOfTheEnvoyPlayer.SolsticeComboCooldownTicks : EclipseOfTheEnvoyPlayer.SkillCooldownTicks[2];

            bool domainActiveNow = ep.IsNocturneDomainActive || ep.IsVioletSolsticeActive;
            string s1Sub = domainActiveNow ? "Lantern=Invuln 12s" : "Dash Cut + Echo";
            string s2Title = ep.IsVioletSolsticeActive ? "Lantern Cones" : (gazeOn ? "Lantern Mark" : "Phantom Barrage");
            string s2Sub = ep.IsBarrageMarkActive ? $"Active {ep.BarrageMarkTicksLeft / 60f:0.0}s" : (ep.IsVioletSolsticeActive ? "+25%/Lantern Cone" : (gazeOn ? "12s +20% Crit/Mark" : "3× 100% Homing"));
            int s2Cd = ep.IsBarrageMarkActive ? ep.BarrageMarkTicksLeft : ep.GetSkillCooldown(1);
            int s2MaxCd = ep.IsBarrageMarkActive ? EclipseOfTheEnvoyPlayer.BarrageMarkDurationTicks : (gazeOn ? EclipseOfTheEnvoyPlayer.BarrageMarkPostCooldownTicks : EclipseOfTheEnvoyPlayer.SkillCooldownTicks[1]);

            WeaponSkillSlotDescriptor[] descriptors = new WeaponSkillSlotDescriptor[]
            {
                new("Shadow Blink-Cut", s1Sub, 90, ep.GetSkillCooldown(0), domainActiveNow ? EclipseOfTheEnvoyPlayer.LanternShatterBlinkCooldownTicks : EclipseOfTheEnvoyPlayer.SkillCooldownTicks[0], p.statMana >= 90, SignusCrimson),
                new(s2Title, s2Sub, 130, s2Cd, s2MaxCd, !ep.IsBarrageMarkActive && p.statMana >= 130, PurpleBolt),
                new(nocTitle, nocSub, nocActive ? 0 : 100, nocActive ? 0 : ep.GetSkillCooldown(2), nocMaxCd, nocActive || p.statMana >= 100, TenderLavender),
                new(gazeOn ? "Eclipse Gaze OFF" : "Eclipse Gaze", gazeOn ? "Toggle Off (5s)" : "Cone + Shadow Dodge", gazeOn ? 0 : 100, ep.GetSkillCooldown(3), EclipseOfTheEnvoyPlayer.SkillCooldownTicks[3], gazeOn || p.statMana >= 100, new Color(214, 102, 255))
            };
            ep.SkillWheel.Draw(sb, descriptors, ObsidianVoid, PurpleBolt, TenderLavender);
        }
    }
}

/// <summary>
/// Eclipse of the Envoy — Тир 8 #5/5 (Post-Signus, Envoy of the Devourer · DamageClass.Melee · v90_2).
/// </summary>
public sealed class EclipseOfTheEnvoy : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/EclipseOfTheEnvoy/EclipseOfTheEnvoy";
    public const string GlowAssetPath = "helluvia01/Content/Assets/EclipseOfTheEnvoy/EclipseOfTheEnvoy_Glow";

    public static readonly Vector2 OdachiGrip = new(73.5f, 189.6f);
    public static readonly Vector2 StarCoreUv = new(0.383f, 0.648f);
    public const float OdachiTipAngle = -0.7672f;

    public static float ComputeOdachiDrawRot(float bladeWorldAngle, bool flipVertically) =>
        bladeWorldAngle + (flipVertically ? OdachiTipAngle : -OdachiTipAngle);

    private static readonly Color SignusCrimson = new(214, 26, 82);
    private static readonly Color PurpleBolt = new(186, 86, 255);
    private static readonly Color RoseCore = new(246, 224, 255);

    protected override DamageClass DefaultDamageType => DamageClass.Melee;
    protected override int SwingType => ModContent.ProjectileType<EclipseOdachiComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: SignusCrimson,
            SecondaryColor: PurpleBolt,
            Intensity: 2.75f,
            Spread: 0.40f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.44f,
            CoreOpacity: 1.48f,
            PulseSpeed: 5.8f,
            PulseAmplitude: 0.20f,
            WorldLight: new Vector3(0.86f, 0.18f, 0.52f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 45),
        Damage = 435,
        Crit = 25,
        Knockback = 7.0f,
        UseTicks = 12,
        AutoReuse = true,

        Grip = new Vector2(73.5f, 189.6f),
        TipAngle = OdachiTipAngle,
        Length = 250f,
        Scale = 0.45f,
        HitBox = 42f,

        BladeLight = new Vector3(0.86f, 0.18f, 0.52f),
        SheenColor = PurpleBolt,
        SwingSound = SoundID.Item71 with { Pitch = 0.18f, PitchVariance = 0.14f, Volume = 0.92f },

        IdleStance = null,

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: SignusCrimson,
            DarkColor: new Color(10, 4, 20),
            HighlightColor: RoseCore,
            AuraColor: PurpleBolt,
            OutlineColor: new Color(5, 2, 12),
            WaveSpeed: 5.6f,
            BobAmplitude: 0.68f,
            EmberCount: 20,
            ShowDivider: true,
            DividerWidth: 620f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Signus Cursed Cosmic Assassin Odachi — Melee • Tier 8 (5/5)", SignusCrimson),

                TooltipEntry.Ability("LMB — 5-Step Shadow Flow Combo & Delayed Shadow Echo", RoseCore),
                TooltipEntry.Text("Obsidian Draw -> Umbral Corkscrew (290°) -> [c/BA56FF:Umbral Scissor-Snap] (565px remote shadow shears, 2 hits!) -> Crimson Cross (2 hits) ->\n[c/F6E0FF:Eclipse Horizon] (400° Crit) leaves a Signus Shadow Clone duplicating the slash 0.25s later (+25 MP)!"),

                TooltipEntry.Ability("RMB (Hold -> Release) or Global [Weapon Skill 1–4] Hotkeys", PurpleBolt),
                TooltipEntry.Bullet("[c/D61A52:1. Shadow Blink-Cut (7s / 12s • 90 MP):] Dash-cut + delayed echo. During Domain / Eclipse+Domain, clicking near a Lantern shatters it with FULL invulnerability (12s CD; vulnerable otherwise)!"),
                TooltipEntry.Bullet("[c/BA56FF:2. Signus Phantom Barrage (13s / 20s • 130 MP):] Base: 3× 100%-homing Signus clones! In Eclipse: 12s overhead Lantern Mark on foes (+20% Crit Chance/Dmg, +1% dmg/hit up to 40 stacks, 20s CD after).\n   In Eclipse + Domain: ALL Arena Lanterns shine spotlight cones at the boss (+25% debuff power per hitting lantern)!"),
                TooltipEntry.Bullet("[c/ECD2FF:3. Nocturne of the Envoy (10s • CD ticks while active • 100 MP):] Z-depth darkness lit by ornate Signus Lanterns (recast to cancel).\n   Near Lantern (slow decay): +50% MS, +25% AS, +50% control, +30% Crit & +8 HP/s • In Darkness: -30% MS, -15% AS, -12% DR!"),
                TooltipEntry.Bullet("[c/D666FF:4. Eclipse Gaze (Toggle 5s CD • 100 MP):] Total darkness + violet gaze cone (reveals foes/bullets for 1.0s after leaving beam!), +20% MS, +70% control & 1× Shadow Dodge (45s CD, >=300px)!"),
                TooltipEntry.Bullet("[c/FFFFFF:COMBO — Eclipse + Domain (30s CD):] Locks ALL Lantern buffs at 100%, restores eternal highlight, rises the Violet Sun & pops Z-depth Lanterns with PixelSort flash + Z/Opacity phasing!"),

                TooltipEntry.Quote(
                    "«Beneath the violet sun, every shadow has eyes and every soul falls like snow.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<EclipseSkillHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
            return false;

        var ep = player.GetModPlayer<EclipseOfTheEnvoyPlayer>();
        if (ep.SkillWheel.IsOpen || ep.IsNocturneCasting)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<EclipseOdachiComboHoldout>()] > 0)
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

        var comboPlayer = player.GetModPlayer<MeleeComboPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        int baseDur = Math.Max(9, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(Type, comboCount: 5, durationTicks: baseDur, comboWindowTicks: 58);
        float tempo = step switch
        {
            0 => 0.82f,
            1 => 0.90f,
            2 => 0.90f, // 3. Umbral Scissor-Snap (схлопывающиеся теневые ножницы на месте, 0 сдвига игрока!)
            3 => 0.96f,
            _ => 1.32f
        };
        int dur = Math.Max(8, (int)MathF.Round(baseDur * tempo));

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<EclipseOdachiComboHoldout>(),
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
            .AddIngredient(ItemID.LunarBar, 18)
            .AddIngredient(ItemID.FragmentNebula, 12)
            .AddIngredient(ItemID.FragmentVortex, 10);

        int calPlasma = MeleeCrossMod.CalamityItem("DarkPlasma", "TwistingNether");
        int thorMat = MeleeCrossMod.ThoriumItem("CelestialFragment", "WhiteDwarfFragment");
        int crossMat = calPlasma > 0 ? calPlasma : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.FragmentStardust, 10);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}
