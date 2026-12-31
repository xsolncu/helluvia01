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
/// Управляет драконьим феникс-копьём Auric Phoenix Lance (Post-Yharon · Тир 9 #1 · Melee · v91_1):
/// - Благородные двуручные стойки копейщика в idle (каждая стойка со своей позой, ZERO проваливания в пол!);
/// - 3 боевые стойки (быстрый ПКМ крутит 1->2->3, удержание ПКМ — 3-секторное колесо, Weapon Skill 1–3 — прямой выбор, Skill 4 — Феникс-Дэш):
///   * Стойка 1 — Phoenix Rebirth: полноценный 360° ураган из шлейфов вокруг персонажа + направленный акцент в курсор;
///     дэш возле снаряда заряжает 1.0с окно ЛКМ-подтверждения огромного Солнечного Копья (0 замедления и 0 влияния на движение!);
///   * Стойка 2 — Dragonfire Cleave: размашистые удары на 50% экрана; дэш раз в 8с пролетает сквозь вражеские снаряды;
///   * Стойка 3 — Solar Flare Thrust: очень быстрые колющие удары с огненным лазером; дэш быстрее, короче КД и бьёт автонаводящимся выпадом;
/// - **6 УНИКАЛЬНЫХ КОМБИНАЦИЙ СМЕН СТОЕК** (`2 удара -> свап -> 2 удара -> свап`):
///   0) `1×2 -> 3×2 -> 2`: **SOLAR CATACLYSM 360° TORNADO** — сумасшедшее 360° торнадо на ВЕСЬ ЭКРАН (4 орбитальных Флейрнадо + 3 гигантских 360° кольца пламени)!
///   1) `1×2 -> 2×2 -> 3`: **PHOENIX ORBITAL LASER STORM** — 360° звёздная сетка из 8 огненных лазеров в босса + Гипер-Лазер!
///   2) `2×2 -> 1×2 -> 3`: **SUPERNOVA LANCE RAIN** — небесный ливень из 9 пикирующих Солнечных Копий!
///   3) `2×2 -> 3×2 -> 1`: **CRIMSON PHOENIX REBIRTH NOVA** — крылья феникса стирают пули (480px), хилят +45 HP и бьют веером 3 Солнечных Копий!
///   4) `3×2 -> 1×2 -> 2`: **DRACONIC ECLIPSE GUILLOTINE** — 4 колоссальных X-разреза на весь экран (860px) + 2 Флейрнадо!
///   5) `3×2 -> 2×2 -> 1`: **YHARON SOLAR RING DETONATION** — фирменное кольцо Ярона из 12 солнечных сфер/копий, схлопывающихся в босса!
/// </summary>
public sealed class AuricPhoenixLancePlayer : ModPlayer
{
    public const int StancePhoenixRebirth = 0;   // Стойка 1: Рождение Феникса
    public const int StanceDragonfireCleave = 1; // Стойка 2: Размах Дракона
    public const int StanceSolarFlareThrust = 2; // Стойка 3: Огненный Выпад

    // 6 уникальных упорядоченных 3-шаговых комбинаций (A ×2 -> B ×2 -> C)!
    public const int Combo132_FullScreen360Tornado = 0; // 1 -> 3 -> 2 (Rebirth×2 -> Flare×2 -> Cleave!)
    public const int Combo123_OrbitalLaserStorm = 1;    // 1 -> 2 -> 3
    public const int Combo213_SupernovaLanceRain = 2;   // 2 -> 1 -> 3
    public const int Combo231_PhoenixRebirthNova = 3;   // 2 -> 3 -> 1
    public const int Combo312_DraconicGuillotine = 4;   // 3 -> 1 -> 2
    public const int Combo321_YharonSolarRing = 5;      // 3 -> 2 -> 1

    public const int SwapCooldownTicks = 12;
    public const int RequiredAttacksPerStance = 2;     // 2 удара для зарядки стойки в комбинацию!
    public const int SolarCounterWindowTicks = 60;     // Ровно 1.0 сек на ЛКМ-подтверждение!
    public const int PhaseDashCooldownTicks = 8 * 60;  // 8 сек КД пролёта сквозь снаряды в Стойке 2
    public const int PhaseDashDurationTicks = 18;
    public const int ComboChainWindowTicks = 8 * 60;   // 8 сек окно удержания цепочки комбинации
    public const int SuperStrikeCooldownTicks = 4 * 60;
    public const int MasteryDurationTicks = 8 * 60;

    private static readonly Color AuricGold = new(255, 206, 26);
    private static readonly Color DragonFlame = new(255, 96, 12);
    private static readonly Color SolarCore = new(255, 242, 118);

    public readonly WeaponSkillWheelController SkillWheel = new();

    public int CurrentStance { get; private set; }
    private int _swapCdTicks;

    // Система 6 комбинаций (`2 удара в стойке A -> свап в B + 2 удара -> свап в C = Сверх-Удар!`)
    private int _currentStanceHits; // 0..2 удара в текущей стойке
    private int _chargedSlot0 = -1; // Первая заряженная стойка (после >=2 ударов и свапа)
    private int _chargedSlot1 = -1; // Вторая заряженная стойка (после >=2 ударов и свапа)
    private int _comboChainTimer;
    private int _superStrikeCdTicks;
    private int _masteryTicks;
    private int _masteryStance = -1;

    // Стойка 1: окно 1.0с на ЛКМ-подтверждение Солнечного Копья после дэша возле снаряда
    private int _solarCounterTicks;
    private int _nearMissDetectTicks;
    private int _counterCooldownTicks;

    // Стойка 2: фазовый дэш сквозь снаряды раз в 8 сек
    private int _phaseDashCdTicks;
    private int _phaseDashActiveTicks;
    private int _phaseFlashCdTicks;

    // Стойка 3: автонаводящийся выпад на дэше
    private int _stance3LungeGuardTicks;
    private int _builtInDashCdTicks;

    // Детектор любого дэша (ванилла / Calamity / встроенный Skill 4)
    private int _prevDashDelay;
    private float _prevSpeed;
    private int _dashActiveWindowTicks;

    // Отслеживание быстрого клика ПКМ vs удержания колеса
    private int _rmbHeldTicks;
    private bool _rmbWasDown;
    private bool _wheelConfirmedThisHold;

    // Живая поза копья
    private int _activePoseTicks;
    private float _activeArmRot;
    private float _activeBladeAngle;
    private bool _activeFlip;
    private float _activeExtendPx;
    public float LanceScale { get; private set; } = 0.45f;

    public float LastComboExitAngle { get; private set; }
    public int LastComboExitTicks { get; private set; }
    public int SpinStepCounter { get; private set; }

    public struct LanceAfterimage
    {
        public bool Active;
        public Vector2 HandWorld;
        public Vector2 Grip;
        public float Rot;
        public bool Flip;
        public float Scale;
        public float CrimsonBias;
        public int Age;
        public int MaxAge;
    }

    public const int AfterimageCap = 16;
    public readonly LanceAfterimage[] Afterimages = new LanceAfterimage[AfterimageCap];
    private int _afterimageCur;
    private int _shadowTicks;

    public int BladeHitFlashTicks { get; private set; }
    public float BladeHitFlashPower { get; private set; }
    private int _bladeRaysTicks;
    private float _bladeRaysPower;

    public bool HasActivePose => _activePoseTicks > 0;
    public bool IsSolarCounterReady => _solarCounterTicks > 0;
    public float SolarCounterFrac01 => Math.Clamp(_solarCounterTicks / (float)SolarCounterWindowTicks, 0f, 1f);
    public bool IsPhaseDashActive => _phaseDashActiveTicks > 0;
    public int PhaseDashCooldownLeft => _phaseDashCdTicks;
    public bool IsMasteryActive => _masteryTicks > 0;
    public int MasteryStance => _masteryStance;
    public int MasteryTicksLeft => _masteryTicks;
    public int CurrentStanceHits => _currentStanceHits;
    public int ChargedSlot0 => _chargedSlot0;
    public int ChargedSlot1 => _chargedSlot1;
    public float BladeHitFlash01 => Math.Clamp(BladeHitFlashTicks / 12f, 0f, 1f) * BladeHitFlashPower;
    public float BladeRaysBoost01 => Math.Clamp(_bladeRaysTicks / 12f, 0f, 1f) * _bladeRaysPower;

    public float CurrentStanceCrimsonBias => CurrentStance switch
    {
        StancePhoenixRebirth => 0.12f,
        StanceDragonfireCleave => 0.92f,
        _ => 0.42f
    };

    public Color CurrentStanceAccentColor => CurrentStance switch
    {
        StancePhoenixRebirth => AuricGold,
        StanceDragonfireCleave => DragonFlame,
        _ => SolarCore
    };

    public static string GetStanceName(int stance) => stance switch
    {
        StancePhoenixRebirth => "PHOENIX REBIRTH",
        StanceDragonfireCleave => "DRAGONFIRE CLEAVE",
        _ => "SOLAR FLARE THRUST"
    };

    public static string GetStanceShortTag(int stance) => stance switch
    {
        StancePhoenixRebirth => "REBIRTH",
        StanceDragonfireCleave => "CLEAVE",
        _ => "THRUST"
    };

    public static int ResolveComboId(int s0, int s1, int s2)
    {
        if (s0 == 0 && s1 == 2 && s2 == 1) return Combo132_FullScreen360Tornado;
        if (s0 == 0 && s1 == 1 && s2 == 2) return Combo123_OrbitalLaserStorm;
        if (s0 == 1 && s1 == 0 && s2 == 2) return Combo213_SupernovaLanceRain;
        if (s0 == 1 && s1 == 2 && s2 == 0) return Combo231_PhoenixRebirthNova;
        if (s0 == 2 && s1 == 0 && s2 == 1) return Combo312_DraconicGuillotine;
        return Combo321_YharonSolarRing;
    }

    public static string GetComboName(int comboId) => comboId switch
    {
        Combo132_FullScreen360Tornado => "360° SOLAR CATACLYSM TORNADO",
        Combo123_OrbitalLaserStorm => "ORBITAL LASER STORM",
        Combo213_SupernovaLanceRain => "SUPERNOVA LANCE RAIN",
        Combo231_PhoenixRebirthNova => "PHOENIX REBIRTH NOVA",
        Combo312_DraconicGuillotine => "DRACONIC ECLIPSE GUILLOTINE",
        _ => "YHARON SOLAR RING"
    };

    /// <summary>
    /// Засчитывает атаку ЛКМ в текущей стойке (2 атаки заряжают стойку для комбинации переключений!).
    /// </summary>
    public void ReportStanceAttack()
    {
        _currentStanceHits = Math.Min(RequiredAttacksPerStance, _currentStanceHits + 1);
        _comboChainTimer = ComboChainWindowTicks;
    }

    public void RecordComboExitAngle(float worldAngle)
    {
        LastComboExitAngle = worldAngle;
        LastComboExitTicks = 28;
        SpinStepCounter++;
    }

    public void KeepShadowAfterimages(int ticks = 6) =>
        _shadowTicks = Math.Max(_shadowTicks, ticks);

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

    public void ReportActivePose(float armRot, float bladeWorldAngle, bool flipVertically, float scale = 0.48f, float extendPx = 0f)
    {
        _activePoseTicks = 2;
        _activeArmRot = armRot;
        _activeBladeAngle = bladeWorldAngle;
        _activeFlip = flipVertically;
        LanceScale = scale;
        _activeExtendPx = extendPx;
    }

    /// <summary>
    /// Возвращает выверенную героическую двуручную позу копейщика в idle (ZERO касания пола!) и живую позу во время атак!
    /// </summary>
    public void GetCurrentLancePose(out Vector2 handWorld, out float drawRot, out bool flipVertically, out float scale, out Vector2 activeGrip)
    {
        if (HasActivePose)
        {
            flipVertically = _activeFlip;
            scale = LanceScale;
            activeGrip = AuricPhoenixLance.LanceGrip;
            drawRot = AuricPhoenixLance.ComputeLanceDrawRot(_activeBladeAngle, flipVertically);
            handWorld = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, _activeArmRot)
                + _activeBladeAngle.ToRotationVector2() * _activeExtendPx;
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.5f) * 0.018f;
        int dir = Player.direction;
        flipVertically = dir < 0;
        scale = 0.44f;

        float bladeAngRight;
        Vector2 localHandOff;

        if (CurrentStance == StancePhoenixRebirth)
        {
            // Стойка 1 (Рождение Феникса): благородная высокая стойка драгуна — древко в двух руках у груди, остриё гордо вперёд-вверх (+9px над полом!)
            activeGrip = new Vector2(58.0f, 191.0f);
            bladeAngRight = -0.36f + breath;
            localHandOff = new Vector2(5f * dir, -4f);
        }
        else if (CurrentStance == StanceDragonfireCleave)
        {
            // Стойка 2 (Размах Дракона): королевское ношение через плечо — крылатый наконечник за спиной-сверху, пятка у пояса (+9px над полом!)
            activeGrip = new Vector2(112.0f, 137.0f);
            bladeAngRight = -2.88f + breath * 0.8f;
            localHandOff = new Vector2(2f * dir, -6f);
        }
        else
        {
            // Стойка 3 (Огненный Выпад): собранная двуручная копейная стойка нацеливания на уровне груди (+6px над полом!)
            activeGrip = new Vector2(112.0f, 137.0f);
            bladeAngRight = -0.06f + breath * 0.7f;
            localHandOff = new Vector2(4f * dir, -5f);
        }

        float worldBladeAng = dir > 0 ? bladeAngRight : (MathHelper.Pi - bladeAngRight);
        drawRot = AuricPhoenixLance.ComputeLanceDrawRot(worldBladeAng, flipVertically);
        handWorld = Player.MountedCenter + localHandOff;
    }

    private Vector2 LanceLocalToWorld(float targetTexX, float targetTexY)
    {
        GetCurrentLancePose(out Vector2 hand, out float drawRot, out bool flip, out float scale, out Vector2 grip);
        float dx = (targetTexX - grip.X) * scale;
        float dy = (targetTexY - grip.Y) * scale * (flip ? -1f : 1f);
        float c = MathF.Cos(drawRot);
        float s = MathF.Sin(drawRot);
        return hand + new Vector2(dx * c - dy * s, dx * s + dy * c);
    }

    public Vector2 GetSolarCoreWorld() => LanceLocalToWorld(150.5f, 99.9f);
    public Vector2 GetBladeBaseWorld() => LanceLocalToWorld(166.0f, 84.5f);
    public Vector2 GetBladeMidWorld() => LanceLocalToWorld(195.1f, 56.8f);
    public Vector2 GetBladeTipWorld() => LanceLocalToWorld(244.0f, 11.0f);

    public void RecordLanceAfterimage(Vector2 handWorld, Vector2 grip, float drawRot, bool flip, float scale, int maxAge = 9)
    {
        Afterimages[_afterimageCur] = new LanceAfterimage
        {
            Active = true,
            HandWorld = handWorld,
            Grip = grip,
            Rot = drawRot,
            Flip = flip,
            Scale = scale,
            CrimsonBias = CurrentStanceCrimsonBias,
            Age = 0,
            MaxAge = Math.Max(5, maxAge)
        };
        _afterimageCur = (_afterimageCur + 1) % AfterimageCap;
    }

    /// <summary>
    /// Переключает стойку (1..3) и проверяет 6 упорядоченных 3-шаговых комбинаций (`2 удара -> свап -> 2 удара -> свап`)!
    /// </summary>
    public bool TrySwitchStance(int targetStance)
    {
        if (Player.whoAmI != Main.myPlayer)
            return false;
        targetStance = ((targetStance % 3) + 3) % 3;
        if (targetStance == CurrentStance || _swapCdTicks > 0)
            return false;

        int prevStance = CurrentStance;
        bool prevWasCharged = _currentStanceHits >= RequiredAttacksPerStance;
        CurrentStance = targetStance;
        _currentStanceHits = 0;
        _swapCdTicks = SwapCooldownTicks;
        ReportBladeRaysBoost(1.05f, 16);

        int triggeredComboId = -1;

        if (prevWasCharged)
        {
            if (_chargedSlot0 < 0 || _comboChainTimer <= 0)
            {
                // Первая заряженная стойка (после >=2 ударов)!
                _chargedSlot0 = prevStance;
                _chargedSlot1 = -1;
            }
            else if (_chargedSlot1 < 0)
            {
                if (prevStance != _chargedSlot0)
                {
                    if (targetStance != _chargedSlot0 && targetStance != prevStance)
                    {
                        // 2 ЗАРЯЖЕННЫЕ СТОЙКИ + СВАП В 3-Ю УНИКАЛЬНУЮ СТОЙКУ -> СВЕРХ-УДАР!
                        triggeredComboId = ResolveComboId(_chargedSlot0, prevStance, targetStance);
                        _chargedSlot0 = -1;
                        _chargedSlot1 = -1;
                    }
                    else
                    {
                        _chargedSlot0 = prevStance;
                        _chargedSlot1 = -1;
                    }
                }
                else
                {
                    _chargedSlot0 = prevStance;
                    _chargedSlot1 = -1;
                }
            }
            else
            {
                _chargedSlot0 = prevStance;
                _chargedSlot1 = -1;
            }
            _comboChainTimer = ComboChainWindowTicks;

            // Бодрая огненная вспышка при любом заряженном свапе (даже на 1-м шаге цепочки!)
            YharonAfterglowSystem.EmitSolarWave(Player.MountedCenter, Vector2.UnitY, 0f, 22f, 175f, CurrentStanceCrimsonBias, 20);
        }
        else
        {
            // Обычная смена без 2 ударов в предыдущей стойке — не сбрасывает первую заряженную стойку, если таймер ещё жив
            YharonAfterglowSystem.EmitSolarWave(Player.MountedCenter, Vector2.UnitY, 0f, 18f, 135f, CurrentStanceCrimsonBias, 16);
        }

        if (!Main.dedServ)
        {
            float pitch = targetStance switch { 0 => 0.24f, 1 => -0.14f, _ => 0.42f };
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.88f }, Player.MountedCenter);
            EffectDrawing.SpawnYharonBurst(Player.MountedCenter, CurrentStanceCrimsonBias, prevWasCharged ? 18 : 12, 4.5f, 16f);
            if (triggeredComboId < 0)
            {
                string cTag = prevWasCharged ? " [CHAIN CHARGED!]" : "";
                CombatText.NewText(Player.Hitbox, CurrentStanceAccentColor, $"✦ STANCE {targetStance + 1}: {GetStanceName(targetStance)}{cTag} ✦", dramatic: false);
            }
        }

        if (triggeredComboId >= 0 && _superStrikeCdTicks <= 0)
            TriggerStanceComboSuperStrike(triggeredComboId, targetStance);

        return true;
    }

    private void TriggerStanceComboSuperStrike(int comboId, int finalStance)
    {
        _superStrikeCdTicks = SuperStrikeCooldownTicks;
        _masteryTicks = MasteryDurationTicks;
        _masteryStance = finalStance;
        ReportBladeRaysBoost(1.20f, 30);

        Item held = Player.HeldItem;
        int dmg = Player.GetWeaponDamage(held);
        float kb = Player.GetWeaponKnockback(held);
        IEntitySource src = Player.GetSource_ItemUse(held);
        Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);

        Projectile.NewProjectile(
            src,
            Player.MountedCenter,
            aim,
            ModContent.ProjectileType<YharonSuperStrikeDirector>(),
            dmg,
            kb * 1.6f,
            Player.whoAmI,
            ai0: comboId,
            ai1: held.type
        );

        if (!Main.dedServ)
            CombatText.NewText(Player.Hitbox, SolarCore, $"✦ COMBO SUPER: {GetComboName(comboId)}! ✦", dramatic: true);
    }

    /// <summary>
    /// Выпускает огромную колющую контратаку Солнечным Копьём по подтверждению ЛКМ (окно 1.0с Стойки 1).
    /// СТРОГО НЕ замедляет и НИКАК не влияет на движение игрока!
    /// </summary>
    public bool TryFireSolarCounterOnLmb()
    {
        if (!IsSolarCounterReady || Player.whoAmI != Main.myPlayer)
            return false;

        _solarCounterTicks = 0;
        _counterCooldownTicks = 28;
        ReportBladeRaysBoost(1.20f, 20);
        TriggerBladeHitFlash(1.15f);

        Item held = Player.HeldItem;
        int dmg = Player.GetWeaponDamage(held);
        float kb = Player.GetWeaponKnockback(held);
        IEntitySource src = Player.GetSource_ItemUse(held);
        Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);

        Projectile.NewProjectile(
            src,
            Player.MountedCenter,
            aim,
            ModContent.ProjectileType<YharonSolarCounterSpear>(),
            dmg,
            kb * 1.8f,
            Player.whoAmI,
            ai0: held.type,
            ai1: 0f
        );

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.08f, Volume = 1.0f }, Player.MountedCenter);
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.26f, Volume = 1.0f }, Player.MountedCenter);
            CombatText.NewText(Player.Hitbox, SolarCore, "✦ SOLAR PHOENIX COUNTER! ✦", dramatic: true);
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(Player.MountedCenter, aim, 9.0f, 12f, 10, 1800f));
        }
        return true;
    }

    private void TriggerBuiltInPhoenixDash()
    {
        if (_builtInDashCdTicks > 0 || Player.whoAmI != Main.myPlayer)
            return;

        bool isStance3 = CurrentStance == StanceSolarFlareThrust;
        _builtInDashCdTicks = isStance3 ? 24 : 40;

        Vector2 dashDir = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);
        float dashSpeed = isStance3 ? 22.5f : 18.0f;
        Player.velocity = dashDir * dashSpeed;
        Player.ChangeDir(dashDir.X >= 0f ? 1 : -1);

        OnDashStarted(dashDir);
    }

    private void OnDashStarted(Vector2 dashDir)
    {
        _dashActiveWindowTicks = 16;
        KeepShadowAfterimages(14);
        YharonAfterglowSystem.EmitSolarWave(Player.MountedCenter, dashDir, -3.5f, 18f, 130f, CurrentStanceCrimsonBias, 18);

        if (CurrentStance == StancePhoenixRebirth)
        {
            _nearMissDetectTicks = 16;
            CheckNearMissProjectile();
        }
        else if (CurrentStance == StanceDragonfireCleave)
        {
            if (_phaseDashCdTicks <= 0)
            {
                _phaseDashCdTicks = PhaseDashCooldownTicks;
                _phaseDashActiveTicks = PhaseDashDurationTicks;
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.28f, Volume = 0.90f }, Player.MountedCenter);
                    EffectDrawing.SpawnYharonBurst(Player.MountedCenter, 0.90f, 16, 5f, 18f);
                    if (Player.whoAmI == Main.myPlayer)
                        CombatText.NewText(Player.Hitbox, DragonFlame, "✦ DRAGONFIRE PHASE DASH! ✦", dramatic: false);
                }
            }
        }
        else
        {
            float curSpd = Player.velocity.Length();
            if (curSpd > 4f && curSpd < 26f)
                Player.velocity = Vector2.Normalize(Player.velocity) * MathF.Min(26f, curSpd * 1.22f);

            if (_stance3LungeGuardTicks <= 0 && Player.whoAmI == Main.myPlayer)
            {
                _stance3LungeGuardTicks = 18;
                Item held = Player.HeldItem;
                int dmg = Player.GetWeaponDamage(held);
                float kb = Player.GetWeaponKnockback(held);
                IEntitySource src = Player.GetSource_ItemUse(held);

                NPC? autoTgt = CombatTargetingHelper.FindBossOrHighestHpTarget(Player.MountedCenter, 1200f);
                Vector2 lungeDir = autoTgt != null
                    ? (autoTgt.Center - Player.MountedCenter).SafeNormalize(dashDir)
                    : dashDir;

                Projectile.NewProjectile(
                    src,
                    Player.MountedCenter,
                    lungeDir,
                    ModContent.ProjectileType<YharonAutoAimLunge>(),
                    dmg,
                    kb * 1.5f,
                    Player.whoAmI,
                    ai0: autoTgt != null ? autoTgt.whoAmI : -1,
                    ai1: held.type
                );
            }
        }
    }

    private void CheckNearMissProjectile()
    {
        if (IsSolarCounterReady || _counterCooldownTicks > 0)
            return;

        const float nearRadSq = 155f * 155f;
        Vector2 pCenter = Player.MountedCenter;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile pr = Main.projectile[i];
            if (!pr.active || !pr.hostile || pr.damage <= 0)
                continue;
            Vector2 near = Vector2.Clamp(pCenter, pr.Hitbox.TopLeft(), pr.Hitbox.BottomRight());
            if (Vector2.DistanceSquared(near, pCenter) <= nearRadSq)
            {
                _solarCounterTicks = SolarCounterWindowTicks;
                _nearMissDetectTicks = 0;
                ReportBladeRaysBoost(1.18f, 24);
                YharonAfterglowSystem.EmitSolarWave(pCenter, (pr.Center - pCenter).SafeNormalize(Vector2.UnitX), 0f, 18f, 155f, 0.0f, 18);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.45f, Volume = 0.96f }, pCenter);
                    EffectDrawing.SpawnYharonBurst(pCenter, 0.10f, 18, 5f, 18f);
                    if (Player.whoAmI == Main.myPlayer)
                        CombatText.NewText(Player.Hitbox, SolarCore, "✦ COUNTER ARMED (1.0s — PRESS LMB!) ✦", dramatic: true);
                }
                return;
            }
        }
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (IsPhaseDashActive)
        {
            if (_phaseFlashCdTicks <= 0 && !Main.dedServ)
            {
                _phaseFlashCdTicks = 6;
                YharonAfterglowSystem.EmitSolarWave(proj.Center, Player.velocity.SafeNormalize(Vector2.UnitX), 2.5f, 14f, 105f, 0.85f, 14);
                EffectDrawing.SpawnYharonBurst(proj.Center, 0.85f, 10, 4f, 14f);
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.42f, Volume = 0.82f }, proj.Center);
            }
            return false;
        }
        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (IsPhaseDashActive && info.DamageSource.SourceProjectileLocalIndex >= 0)
            return true;
        return base.FreeDodge(info);
    }

    public override void ResetEffects()
    {
        if (_swapCdTicks > 0) _swapCdTicks--;
        if (_solarCounterTicks > 0) _solarCounterTicks--;
        if (_nearMissDetectTicks > 0) _nearMissDetectTicks--;
        if (_counterCooldownTicks > 0) _counterCooldownTicks--;
        if (_phaseDashCdTicks > 0) _phaseDashCdTicks--;
        if (_phaseDashActiveTicks > 0) _phaseDashActiveTicks--;
        if (_phaseFlashCdTicks > 0) _phaseFlashCdTicks--;
        if (_stance3LungeGuardTicks > 0) _stance3LungeGuardTicks--;
        if (_builtInDashCdTicks > 0) _builtInDashCdTicks--;
        if (_dashActiveWindowTicks > 0) _dashActiveWindowTicks--;
        if (_superStrikeCdTicks > 0) _superStrikeCdTicks--;

        if (_comboChainTimer > 0)
        {
            _comboChainTimer--;
            if (_comboChainTimer == 0)
            {
                _chargedSlot0 = -1;
                _chargedSlot1 = -1;
                _currentStanceHits = 0;
            }
        }

        if (_masteryTicks > 0)
        {
            _masteryTicks--;
            if (_masteryTicks == 0) _masteryStance = -1;
        }

        if (_activePoseTicks > 0) _activePoseTicks--;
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
        if (Player.HeldItem.type != ModContent.ItemType<AuricPhoenixLance>())
            return;

        if (IsMasteryActive)
        {
            Player.GetDamage(DamageClass.Melee) += 0.18f;
            Player.GetCritChance(DamageClass.Melee) += 10f;
        }

        // Стойка 1 (Phoenix Rebirth): повышенный атак спид (+24% Melee Attack Speed)!
        if (CurrentStance == StancePhoenixRebirth)
            Player.GetAttackSpeed(DamageClass.Melee) += 0.24f;

        if (CurrentStance == StanceSolarFlareThrust)
        {
            Player.moveSpeed += 0.16f;
            if (Player.dashDelay > 1 && Main.GameUpdateCount % 2 == 0)
                Player.dashDelay--;
        }
    }

    public override void PostUpdate()
    {
        if (_shadowTicks > 0 || IsPhaseDashActive || IsMasteryActive)
        {
            Player.armorEffectDrawShadow = true;
            Player.armorEffectDrawShadowEOCShield = true;
        }

        int itemType = ModContent.ItemType<AuricPhoenixLance>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;
        if (!holding)
        {
            SkillWheel.Close();
            _rmbHeldTicks = 0;
            _rmbWasDown = false;
            _prevDashDelay = Player.dashDelay;
            _prevSpeed = Player.velocity.Length();
            return;
        }

        float curSpeed = Player.velocity.Length();
        bool startedVanillaDash = Player.timeSinceLastDashStarted == 1 || (Player.dashDelay > 0 && _prevDashDelay <= 0);
        bool startedCustomDash = !startedVanillaDash && curSpeed >= 15.5f && _prevSpeed < 12.2f && (curSpeed - _prevSpeed) >= 7.2f && _dashActiveWindowTicks <= 0;
        if (startedVanillaDash || startedCustomDash)
            OnDashStarted(Player.velocity.SafeNormalize(Vector2.UnitX * Player.direction));

        _prevDashDelay = Player.dashDelay;
        _prevSpeed = curSpeed;

        if (_nearMissDetectTicks > 0 && CurrentStance == StancePhoenixRebirth)
            CheckNearMissProjectile();

        if (Player.whoAmI == Main.myPlayer && IsSolarCounterReady && Main.mouseLeft && !Main.mapFullscreen && !Player.mouseInterface && !SkillWheel.IsOpen)
            TryFireSolarCounterOnLmb();

        if (Player.whoAmI == Main.myPlayer && !Player.CCed)
        {
            int pressedHotkey = WeaponSkillKeybindSystem.GetJustPressedSlot(maxSlots: 4);
            if (pressedHotkey >= 0)
            {
                SkillWheel.Close();
                if (pressedHotkey < 3)
                    TrySwitchStance(pressedHotkey);
                else
                    TriggerBuiltInPhoenixDash();
            }

            bool rmbNow = Main.mouseRight && !Main.mapFullscreen && !Player.mouseInterface;
            if (rmbNow)
            {
                if (!_rmbWasDown)
                {
                    _rmbHeldTicks = 0;
                    _wheelConfirmedThisHold = false;
                }
                _rmbHeldTicks++;
            }

            if (SkillWheel.Update(Player, true, slotCount: 3, out int confirmedSlot))
            {
                _wheelConfirmedThisHold = true;
                TrySwitchStance(confirmedSlot);
            }

            if (!rmbNow && _rmbWasDown)
            {
                if (!_wheelConfirmedThisHold && _rmbHeldTicks > 0 && _rmbHeldTicks <= 13)
                    TrySwitchStance((CurrentStance + 1) % 3);
                _rmbHeldTicks = 0;
                _wheelConfirmedThisHold = false;
            }
            _rmbWasDown = rmbNow;
        }

        if (!Main.dedServ)
        {
            if (_dashActiveWindowTicks > 0 || IsPhaseDashActive)
                YharonAfterglowSystem.RecordPhoenixDashNode(Player.MountedCenter, CurrentStanceCrimsonBias);

            Vector2 coreW = GetSolarCoreWorld();
            Vector2 midW = GetBladeMidWorld();
            Lighting.AddLight(coreW, new Vector3(1.0f, 0.68f, 0.18f) * (IsSolarCounterReady ? 1.35f : 0.78f));

            if (Main.GameUpdateCount % (HasActivePose ? 2 : 5) == 0)
            {
                if (CurrentStance == StanceSolarFlareThrust)
                {
                    Vector2 bStart = GetBladeBaseWorld();
                    Vector2 bTip = GetBladeTipWorld();
                    Vector2 bDir = (bTip - bStart).SafeNormalize(Vector2.UnitX * Player.direction);
                    ParticleSystem.Spawn(
                        Main.GameUpdateCount % 4 == 0 ? EffectDrawing.YharonSolarNeedleParticle : EffectDrawing.YharonSolarEmberParticle,
                        Vector2.Lerp(bStart, bTip, Main.rand.NextFloat(0.05f, 0.85f)) + Main.rand.NextVector2Circular(7f, 7f),
                        bDir * Main.rand.NextFloat(5.5f, 11.5f) + Player.velocity * 0.35f,
                        Main.rand.NextFloat(0.52f, 0.95f), Main.rand.Next(10, 16)
                    );
                }
                else
                {
                    ParticleSystem.Spawn(
                        CurrentStance == StanceDragonfireCleave ? EffectDrawing.YharonCrimsonFeatherParticle : EffectDrawing.YharonSolarEmberParticle,
                        Vector2.Lerp(coreW, midW, Main.rand.NextFloat(0.1f, 1.15f)) + Main.rand.NextVector2Circular(12f, 12f),
                        new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-2.6f, -0.5f)) + Player.velocity * 0.22f,
                        Main.rand.NextFloat(0.50f, 0.94f), Main.rand.Next(14, 24)
                    );
                }
            }
        }

        // Выставляем ДВУРУЧНЫЙ благородный хват копейщика в idle!
        bool busy = Player.ownedProjectileCounts[ModContent.ProjectileType<YharonLanceComboHoldout>()] > 0;
        if (!busy)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.5f) * 0.020f;
            int dir = Player.direction;
            if (CurrentStance == StancePhoenixRebirth)
            {
                // Обе руки аккуратно держат древко спереди на уровне груди
                Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.75f + breath) * dir);
                Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, (-1.18f + breath) * dir);
            }
            else if (CurrentStance == StanceDragonfireCleave)
            {
                // Королевское ношение через плечо: передняя рука поднята к плечу, задняя поддерживает древко
                Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-2.35f + breath) * dir);
                Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.52f - breath) * dir);
            }
            else
            {
                // Собранная двуручная копейная стойка перед собой
                Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.42f + breath) * dir);
                Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, (-1.35f + breath) * dir);
            }
        }
    }

    public override void UpdateDead()
    {
        _swapCdTicks = 0;
        _currentStanceHits = 0;
        _chargedSlot0 = -1;
        _chargedSlot1 = -1;
        _comboChainTimer = 0;
        _solarCounterTicks = 0;
        _nearMissDetectTicks = 0;
        _counterCooldownTicks = 0;
        _phaseDashCdTicks = 0;
        _phaseDashActiveTicks = 0;
        _phaseFlashCdTicks = 0;
        _stance3LungeGuardTicks = 0;
        _builtInDashCdTicks = 0;
        _dashActiveWindowTicks = 0;
        _superStrikeCdTicks = 0;
        _masteryTicks = 0;
        _masteryStance = -1;
        _activePoseTicks = 0;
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
/// Рисует драконье феникс-копьё Auric Phoenix Lance строго в слое Between(Torso, ArmOverItem) + золотисто-алые afterimages!
/// </summary>
public sealed class AuricPhoenixLanceDrawLayer : PlayerDrawLayer
{
    private static readonly Color AuricGold = new(255, 206, 26);
    private static readonly Color DragonFlame = new(255, 96, 12);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        return p.active && !p.dead && !p.invis && p.HeldItem.type == ModContent.ItemType<AuricPhoenixLance>();
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var yp = p.GetModPlayer<AuricPhoenixLancePlayer>();
        int itemType = ModContent.ItemType<AuricPhoenixLance>();

        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(AuricPhoenixLance.GlowAssetPath).Value;

        for (int i = 0; i < AuricPhoenixLancePlayer.AfterimageCap; i++)
        {
            ref readonly var ai = ref yp.Afterimages[i];
            if (!ai.Active) continue;
            float fade = 1f - Math.Clamp(ai.Age / (float)ai.MaxAge, 0f, 1f);
            float f2 = fade * fade;
            Vector2 aiOrig = new Vector2(ai.Grip.X, ai.Flip ? (tex.Height - ai.Grip.Y) : ai.Grip.Y);
            SpriteEffects aiFx = ai.Flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 aiPos = ai.HandWorld - Main.screenPosition;
            Color tint = Color.Lerp(AuricGold, DragonFlame, ai.CrimsonBias);
            drawInfo.DrawDataCache.Add(new DrawData(tex, aiPos, null, tint * (0.36f * f2), ai.Rot, aiOrig, ai.Scale, aiFx, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, aiPos, null, EffectDrawing.Emission(tint, 1.30f * f2), ai.Rot, aiOrig, ai.Scale, aiFx, 0));
        }

        yp.GetCurrentLancePose(out Vector2 handWorld, out float drawRot, out bool flip, out float scale, out Vector2 activeGrip);
        Vector2 orig = new Vector2(activeGrip.X, flip ? (tex.Height - activeGrip.Y) : activeGrip.Y);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = handWorld - Main.screenPosition;

        float boost = yp.BladeHitFlash01 * 1.40f + yp.BladeRaysBoost01 * 0.72f + (yp.IsSolarCounterReady ? 1.15f : 0f) + (yp.IsMasteryActive ? 0.55f : 0f);
        float pulse = 0.88f + 0.16f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.8f);
        Color pri = yp.CurrentStanceAccentColor;
        Color sec = yp.CurrentStance == AuricPhoenixLancePlayer.StanceDragonfireCleave ? AuricGold : DragonFlame;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, drawRot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(pri, (1.68f + boost) * pulse), drawRot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(sec, (0.62f + boost * 0.44f) * pulse), drawRot, orig, scale, fx, 0));
    }
}

/// <summary>
/// HUD Auric Phoenix Lance:
/// - Полоса 1.0с Solar Counter;
/// - Текущая стойка + статус дэша + Мастерство;
/// - Живая подсказка 6-комбинационной цепочки (`[1✔] -> [3:2/2✔] -> SWAP [2]: 360° SOLAR CATACLYSM TORNADO!`);
/// - 3-секторное радиальное колесо стоек при удержании ПКМ!
/// </summary>
public sealed class AuricPhoenixLanceHudOverlay : ModSystem
{
    private static readonly Color CharVoid = new(18, 5, 4);
    private static readonly Color AuricGold = new(255, 206, 26);
    private static readonly Color DragonFlame = new(255, 96, 12);
    private static readonly Color SolarCore = new(255, 242, 118);
    private static readonly Color MutedWarm = new(196, 166, 134);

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
            "helluvia01: Auric Phoenix Lance HUD & Stance Wheel",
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
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<AuricPhoenixLance>())
            return;

        var yp = p.GetModPlayer<AuricPhoenixLancePlayer>();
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

        if (yp.IsSolarCounterReady)
        {
            EffectDrawing.DrawMeleeChargeBar(
                sb, p.Bottom + new Vector2(0f, nextY), yp.SolarCounterFrac01, widthPx: 112f,
                darkColor: CharVoid,
                fillColor: Color.Lerp(AuricGold, SolarCore, 0.5f + 0.5f * MathF.Sin(time * 24f)),
                coreColor: SolarCore
            );
            const string cTxt = "✦ PRESS LMB — SOLAR SPEAR COUNTER! ✦";
            Vector2 cOrig = font.MeasureString(cTxt) * 0.5f;
            Vector2 cPos = p.Bottom + new Vector2(0f, nextY + 14f) - Main.screenPosition;
            sb.DrawString(font, cTxt, cPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, cOrig, 0.54f, SpriteEffects.None, 0f);
            sb.DrawString(font, cTxt, cPos, SolarCore, 0f, cOrig, 0.54f, SpriteEffects.None, 0f);
            nextY += 28f;
        }

        string dashStatus = yp.CurrentStance switch
        {
            AuricPhoenixLancePlayer.StancePhoenixRebirth => yp.IsSolarCounterReady ? "COUNTER ARMED" : "NEAR-MISS COUNTER",
            AuricPhoenixLancePlayer.StanceDragonfireCleave => yp.PhaseDashCooldownLeft > 0 ? $"PHASE {yp.PhaseDashCooldownLeft / 60f:0.0}s" : "PHASE RDY",
            _ => "FAST AUTO-LUNGE"
        };
        string mastTag = yp.IsMasteryActive ? $" • MASTERY {yp.MasteryTicksLeft / 60f:0.0}s" : "";
        string stLine = $"STANCE {yp.CurrentStance + 1}: {AuricPhoenixLancePlayer.GetStanceShortTag(yp.CurrentStance)} ({yp.CurrentStanceHits}/2) • {dashStatus}{mastTag}";
        Vector2 sOrig = font.MeasureString(stLine) * 0.5f;
        Vector2 sPos = p.Bottom + new Vector2(0f, nextY + 6f) - Main.screenPosition;
        sb.DrawString(font, stLine, sPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, sOrig, 0.52f, SpriteEffects.None, 0f);
        sb.DrawString(font, stLine, sPos, yp.CurrentStanceAccentColor, 0f, sOrig, 0.52f, SpriteEffects.None, 0f);
        nextY += 16f;

        // Живая строка прогресса 6 комбинаций с предпросмотром грядущего Сверх-Удара!
        int s0 = yp.ChargedSlot0;
        int cur = yp.CurrentStance;
        int curH = yp.CurrentStanceHits;
        string? chainHint = null;
        bool readyToSwapSuper = false;

        if (s0 >= 0 && cur != s0)
        {
            int third = 3 - s0 - cur;
            int previewId = AuricPhoenixLancePlayer.ResolveComboId(s0, cur, third);
            if (curH >= AuricPhoenixLancePlayer.RequiredAttacksPerStance)
            {
                readyToSwapSuper = true;
                chainHint = $"✦ [{s0 + 1}✔]->[{cur + 1}✔] SWAP [{third + 1}] = {AuricPhoenixLancePlayer.GetComboName(previewId)}! ✦";
            }
            else
            {
                chainHint = $"COMBO: [{s0 + 1}✔] -> [{cur + 1}: {curH}/2] -> [{third + 1}: {AuricPhoenixLancePlayer.GetComboName(previewId)}]";
            }
        }
        else if (curH >= AuricPhoenixLancePlayer.RequiredAttacksPerStance)
        {
            chainHint = $"COMBO: [{cur + 1}✔] -> SWAP STANCE FOR 2-STEP CHAIN";
        }

        if (chainHint != null)
        {
            Vector2 chOrig = font.MeasureString(chainHint) * 0.5f;
            Vector2 chPos = p.Bottom + new Vector2(0f, nextY + 4f) - Main.screenPosition;
            sb.DrawString(font, chainHint, chPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, chOrig, 0.50f, SpriteEffects.None, 0f);
            sb.DrawString(font, chainHint, chPos, readyToSwapSuper ? SolarCore : MutedWarm, 0f, chOrig, 0.50f, SpriteEffects.None, 0f);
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

        if (yp.SkillWheel.IsOpen)
        {
            WeaponSkillSlotDescriptor[] descriptors = new WeaponSkillSlotDescriptor[]
            {
                new("1. Phoenix Rebirth", "3-Axis 360° • +24% AS", 0, 0, 1, true, AuricGold),
                new("2. Dragonfire Cleave", "50% Screen • 8s Phase", 0, yp.PhaseDashCooldownLeft, AuricPhoenixLancePlayer.PhaseDashCooldownTicks, true, DragonFlame),
                new("3. Solar Flare Thrust", "Fire Lasers • Auto-Lunge", 0, 0, 1, true, SolarCore)
            };
            yp.SkillWheel.Draw(sb, descriptors, CharVoid, AuricGold, SolarCore);
        }
    }
}

/// <summary>
/// Auric Phoenix Lance — Тир 9 #1 (Post-Yharon, Dragon of Rebirth · DamageClass.Melee · v91_1).
/// </summary>
public sealed class AuricPhoenixLance : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/AuricPhoenixLance/AuricPhoenixLance";
    public const string GlowAssetPath = "helluvia01/Content/Assets/AuricPhoenixLance/AuricPhoenixLance_Glow";

    public static readonly Vector2 LanceGrip = new(117.4f, 131.8f);
    public static readonly Vector2 SolarCoreUv = new(0.588f, 0.390f);
    public const float LanceTipAngle = -0.7678f;

    public static float ComputeLanceDrawRot(float bladeWorldAngle, bool flipVertically) =>
        bladeWorldAngle + (flipVertically ? LanceTipAngle : -LanceTipAngle);

    private static readonly Color AuricGold = new(255, 206, 26);
    private static readonly Color DragonFlame = new(255, 96, 12);
    private static readonly Color SolarCore = new(255, 242, 118);

    protected override DamageClass DefaultDamageType => DamageClass.Melee;
    protected override int SwingType => ModContent.ProjectileType<YharonLanceComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: AuricGold,
            SecondaryColor: DragonFlame,
            Intensity: 2.95f,
            Spread: 0.44f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.50f,
            CoreOpacity: 1.55f,
            PulseSpeed: 6.4f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(1.0f, 0.68f, 0.18f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Red,
        Value = Item.sellPrice(gold: 68),
        Damage = 640,
        Crit = 28,
        Knockback = 7.4f,
        UseTicks = 10,
        AutoReuse = true,

        Grip = new Vector2(117.4f, 131.8f),
        TipAngle = LanceTipAngle,
        Length = 184f,
        Scale = 0.45f,
        HitBox = 44f,

        BladeLight = new Vector3(1.0f, 0.68f, 0.18f),
        SheenColor = AuricGold,
        SwingSound = SoundID.Item71 with { Pitch = 0.24f, PitchVariance = 0.14f, Volume = 0.90f },

        IdleStance = null,

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: AuricGold,
            DarkColor: new Color(20, 6, 4),
            HighlightColor: SolarCore,
            AuraColor: DragonFlame,
            OutlineColor: new Color(10, 3, 2),
            WaveSpeed: 6.2f,
            BobAmplitude: 0.70f,
            EmberCount: 22,
            ShowDivider: true,
            DividerWidth: 640f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Yharon Ultra-Fast Dragon-Phoenix Spear — Melee • Tier 9 (1/5)", AuricGold),

                TooltipEntry.Ability("RMB (Tap Cycle / Hold Wheel) or [Weapon Skill 1–3] — 3 Combat Stances", SolarCore),
                TooltipEntry.Bullet("[c/FFCE1A:1. Phoenix Rebirth (+24% AS):] Blistering 3-axis 360° spear spins (Vertical 360° -> Horizontal 360° -> Diagonal 360° Finale + 3 Homing Feathers)! Near-miss dash arms [c/FFF276:1.0s LMB Counter] firing a colossal Solar Spear with ZERO slowdown!"),
                TooltipEntry.Bullet("[c/FF600C:2. Dragonfire Cleave:] Colossal sweeping slashes (+35% radius, +10% dmg)! Once every 8s, dashing phases straight through hostile projectiles!"),
                TooltipEntry.Bullet("[c/FFF276:3. Solar Flare Thrust:] Blistering rapid spear thrusts firing piercing Fire Lasers! Shorter dash CD, faster dash & automatic homing lunge strike!"),

                TooltipEntry.Ability("6 Unique Attack-Weave Combinations (2 Attacks -> Swap -> 2 Attacks -> Swap!)", DragonFlame),
                TooltipEntry.Bullet("[c/FFCE1A:1×2 -> 3×2 -> 2:] [c/FFF276:360° Solar Cataclysm Tornado] — insane full-screen 360° fire vortex + 4 orbiting Flarenados!"),
                TooltipEntry.Bullet("[c/FF600C:1×2 -> 2×2 -> 3:] [c/FFF276:Orbital Laser Storm] (8× star-grid lasers) • [c/FF600C:2×2 -> 1×2 -> 3:] [c/FFF276:Supernova Lance Rain] (9 falling spears)!"),
                TooltipEntry.Bullet("[c/FFCE1A:2×2 -> 3×2 -> 1:] [c/FFF276:Phoenix Rebirth Nova] (clears bullets +45 HP + 3 spears) • [c/FFCE1A:3×2 -> 1×2 -> 2:] [c/FFF276:Draconic Guillotine] • [c/FFCE1A:3×2 -> 2×2 -> 1:] [c/FFF276:Yharon 12-Orb Solar Ring]!"),

                TooltipEntry.Quote(
                    "«Spin the flame, weave the three stances, and drown the battlefield in the sun-dragon's wrath.»"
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

        var yp = player.GetModPlayer<AuricPhoenixLancePlayer>();
        if (yp.SkillWheel.IsOpen)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<YharonLanceComboHoldout>()] > 0)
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

        var yp = player.GetModPlayer<AuricPhoenixLancePlayer>();

        if (yp.IsSolarCounterReady)
            yp.TryFireSolarCounterOnLmb();

        // Засчитываем атаку в текущей стойке для 6-комбинационной цепочки (0/2 -> 1/2 -> 2/2✔)!
        yp.ReportStanceAttack();

        var comboPlayer = player.GetModPlayer<MeleeComboPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        int stance = yp.CurrentStance;
        int baseDur = Math.Max(6, player.itemAnimationMax);
        int comboLen = stance == AuricPhoenixLancePlayer.StancePhoenixRebirth ? 3 : 4;
        int step = comboPlayer.AdvanceCustomCombo(Type, comboCount: comboLen, durationTicks: baseDur, comboWindowTicks: 54);

        int dur = stance switch
        {
            AuricPhoenixLancePlayer.StancePhoenixRebirth => step switch
            {
                0 => Math.Max(6, (int)MathF.Round(baseDur * 0.68f)), // 1. Вертикальный 360° прокрут!
                1 => Math.Max(6, (int)MathF.Round(baseDur * 0.68f)), // 2. Горизонтальный 360° прокрут!
                _ => Math.Max(7, (int)MathF.Round(baseDur * 0.78f))  // 3. Диагональный 360° финишер (+3 пера)!
            },
            AuricPhoenixLancePlayer.StanceDragonfireCleave => Math.Max(15, (int)MathF.Round(baseDur * 1.78f)),
            _ => Math.Max(7, (int)MathF.Round(baseDur * 0.72f))
        };

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<YharonLanceComboHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: stance * 10 + step,
            ai1: Type,
            ai2: dur
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.LunarBar, 20)
            .AddIngredient(ItemID.FragmentSolar, 18);

        int calSoul = MeleeCrossMod.CalamityItem("YharonSoulFragment", "AuricBar");
        int thorMat = MeleeCrossMod.ThoriumItem("CelestialFragment", "SolarFragment");
        int crossMat = calSoul > 0 ? calSoul : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 12, ItemID.FragmentStardust, 12);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}
