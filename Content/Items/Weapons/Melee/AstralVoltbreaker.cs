#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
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
/// Управляет всеми системами Astral Voltbreaker (Post-Storm Weaver · Тир 8 #2 · DamageClass.Melee):
/// - Общие хоткеи Weapon Skill 1..4 + радиальное колесо навыков (открытие ТОЛЬКО удержанием ПКМ, активация отпусканием ПКМ!);
/// - Штормовые туманы в безопасных местах экрана (если кинжал >10с в руках);
/// - Пассивка Static Reflex (если >12с в руках — раз в 30с спасает от снаряда коротким рывком в безопасное место);
/// - Счётчик 3000 маны (СТРОГО с 4 навыков) -> 10-секундный COSMIC OVERCHARGE со сжигаемой полосой времени,
///   50%-экранными крест-накрест ЛКМ-рывками (~70% неуязвимости), ПКМ-блицем (3с КД) и Shift-выпадом!
/// </summary>
public sealed class AstralVoltbreakerPlayer : ModPlayer
{
    public const int SkillArcWeave = 0;      // КД 9с, 100 маны
    public const int SkillVoltPierce = 1;    // КД 10с, 100 маны
    public const int SkillOvervoltSurge = 2; // КД 16с, 150 маны
    public const int SkillAstralAnchor = 3;  // КД 20с, 200 маны

    public static readonly int[] SkillCooldownTicks = new int[] { 9 * 60, 10 * 60, 16 * 60, 20 * 60 };
    public static readonly int[] SkillManaCosts = new int[] { 100, 100, 150, 200 };

    public const int MistUnlockHeldTicks = 10 * 60;        // >10с в руках -> спавн штормовых туманов
    public const int PassiveUnlockHeldTicks = 12 * 60;     // >12с в руках -> пассивка Static Reflex
    public const int PassiveCooldownMaxTicks = 30 * 60;    // 30с КД пассивки
    public const int OverchargeManaRequired = 3000;        // 3000 маны строго с 4 навыков!
    public const int OverchargeDurationTicks = 10 * 60;    // Ровно 10 секунд Cosmic Overcharge!
    public const int OverchargeRmbCdTicks = 3 * 60;        // 3с КД ПКМ в ульте
    public const int OvervoltDurationTicks = 4 * 60;       // 4с заряда Skill 3 (3 рывка по 600px)
    public const int PostDashSaveWindowTicks = 21;         // 0.35с окно спасения-телепорта после рывка Skill 3!

    public readonly WeaponSkillWheelController SkillWheel = new();
    private readonly int[] _skillCds = new int[4];

    // Таймеры удержания, штормовых туманов и пассивки
    public int HeldTicks { get; private set; }
    public int PassiveReflexCd { get; private set; }
    private int _mistSpawnTimer;

    // 3000 маны (только с 4 навыков!) и 10-секундный Cosmic Overcharge
    public int ManaSpentOnSkills { get; private set; }
    public int OverchargeTicksLeft { get; private set; }
    public int OverchargeRmbCd { get; set; }
    private int _overchargeShiftCd;
    private bool _prevShiftDown;

    // Skill 3 (Overvolt Surge): 3 заряда на 4с + 0.35с пост-рывковое окно спасения!
    public int OvervoltCharges { get; private set; }
    public int OvervoltTicksLeft { get; private set; }
    private int _postDashSaveTicks;

    // Skill 4 (Astral Anchor): индекс воткнувшегося во врага кинжала
    public int EmbeddedAnchorProjIdx { get; private set; } = -1;

    // Защитные окна (полная неуязвимость / контакт-иммун)
    private int _fullImmuneTicks;
    private int _contactImmuneTicks;

    // Живая поза кинжала и afterimage
    public struct DaggerAfterimage
    {
        public bool Active;
        public Vector2 HandWorld;
        public float Rot;
        public bool Flip;
        public float Scale;
        public int Age;
        public int MaxAge;
    }

    public const int AfterimageCap = 12;
    public readonly DaggerAfterimage[] Afterimages = new DaggerAfterimage[AfterimageCap];
    private int _afterimageCur;
    private int _shadowTicks;

    // Форма ЖИВОЙ МОЛНИИ во время неуязвимых рывков (скрывает спрайт персонажа и превращает его в молнию с длинным трейлом!)
    private int _lightningFormTicks;
    private Vector2 _lightningFormDir = Vector2.UnitX;

    // Дефолтная сильная цепная бело-синяя молния (700px) и ambient-разряды с кинжала!
    private int _chainLightningCd;
    private int _ambientBoltCd;

    // Память угла выхода предыдущего удара комбо для плавных переходов без тряски
    public float LastComboExitAngle { get; private set; }
    public int LastComboExitTicks { get; private set; }

    // Живая поза кинжала (вычисляется по актуальной руке Player.GetFrontHandPosition В МОМЕНТ ОТРИСОВКИ -> 0 тряски и 0 лага!)
    private int _activePoseTicks;
    private float _activeArmRot;
    private Player.CompositeArmStretchAmount _activeArmStretch = Player.CompositeArmStretchAmount.Full;
    private float _activeHandExtendPx;
    public float ActiveBladeAngle { get; private set; }
    public bool DaggerFlip { get; private set; }
    public float DaggerScale { get; private set; } = 0.22f;
    public float DaggerGlow { get; private set; } = 2.15f;

    public int BladeHitFlashTicks { get; private set; }
    public float BladeHitFlashPower { get; private set; }
    private int _bladeMistHoldTicks;
    public float ActiveBladeMistStrength { get; private set; }

    public bool HasActivePose => _activePoseTicks > 0;
    public bool IsLightningForm => _lightningFormTicks > 0;
    public bool IsOvercharged => OverchargeTicksLeft > 0;
    public float OverchargeFraction => OverchargeTicksLeft / (float)OverchargeDurationTicks;
    public float ManaChargeFraction => Math.Clamp(ManaSpentOnSkills / (float)OverchargeManaRequired, 0f, 1f);
    public bool IsStormMistUnlocked => HeldTicks >= MistUnlockHeldTicks;
    public bool IsPassiveReflexReady => HeldTicks >= PassiveUnlockHeldTicks && PassiveReflexCd <= 0;
    public float BladeHitFlash01 => Math.Clamp(BladeHitFlashTicks / 12f, 0f, 1f) * BladeHitFlashPower;
    public float EffectiveBladeMistStrength => _bladeMistHoldTicks > 0 ? ActiveBladeMistStrength : (IsOvercharged ? 0.94f : 0.46f);

    public bool HasEmbeddedAnchor
    {
        get
        {
            if (EmbeddedAnchorProjIdx < 0 || EmbeddedAnchorProjIdx >= Main.maxProjectiles)
                return false;
            Projectile p = Main.projectile[EmbeddedAnchorProjIdx];
            return p.active && p.owner == Player.whoAmI && p.type == ModContent.ProjectileType<AstralThrownAnchorDagger>() && p.ai[0] > 0.5f;
        }
    }

    public int GetSkillCooldown(int slot) => (slot >= 0 && slot < 4) ? _skillCds[slot] : 0;

    public void RegisterEmbeddedAnchor(int projWhoAmI) => EmbeddedAnchorProjIdx = projWhoAmI;

    public bool TryConsumeEmbeddedAnchor(out Vector2 anchorPos, out int targetNpcIdx)
    {
        anchorPos = Player.MountedCenter;
        targetNpcIdx = -1;
        if (!HasEmbeddedAnchor)
            return false;

        Projectile p = Main.projectile[EmbeddedAnchorProjIdx];
        anchorPos = p.Center;
        targetNpcIdx = (int)p.ai[1];
        p.Kill();
        EmbeddedAnchorProjIdx = -1;
        return true;
    }

    public void ArmPostDashDamageSave(int ticks = PostDashSaveWindowTicks) =>
        _postDashSaveTicks = Math.Max(_postDashSaveTicks, ticks);

    public void KeepCombatProtection(int fullImmuneTicks = 0, int contactImmuneTicks = 0)
    {
        _contactImmuneTicks = Math.Max(_contactImmuneTicks, contactImmuneTicks);
        if (fullImmuneTicks > 0)
        {
            _fullImmuneTicks = Math.Max(_fullImmuneTicks, fullImmuneTicks);
            Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, fullImmuneTicks));
        }
    }

    public void KeepStormAfterimages(int ticks = 6) =>
        _shadowTicks = Math.Max(_shadowTicks, ticks);

    public void ReportBladeMistStrength(float strength01)
    {
        _bladeMistHoldTicks = 2;
        ActiveBladeMistStrength = MathF.Max(ActiveBladeMistStrength, Math.Clamp(strength01, 0.46f, 1.15f));
    }

    public void RecordDaggerAfterimage(Vector2 handWorld, float drawRot, bool flipVertically, float scale, int maxAge = 12)
    {
        Afterimages[_afterimageCur] = new DaggerAfterimage
        {
            Active = true,
            HandWorld = handWorld,
            Rot = drawRot,
            Flip = flipVertically,
            Scale = scale,
            Age = 0,
            MaxAge = Math.Max(5, maxAge)
        };
        _afterimageCur = (_afterimageCur + 1) % AfterimageCap;
    }

    public void RecordComboExitAngle(float worldAngle)
    {
        LastComboExitAngle = worldAngle;
        LastComboExitTicks = 32;
    }

    /// <summary>
    /// Превращает персонажа в живую мощную бело-синюю молнию с длинным трейлом и вырывающимися в стороны молниями!
    /// </summary>
    public void KeepLightningForm(Vector2 moveDir, int ticks = 4)
    {
        _lightningFormTicks = Math.Max(_lightningFormTicks, ticks);
        if (moveDir.LengthSquared() > 0.04f)
            _lightningFormDir = Vector2.Normalize(moveDir);
        StormAfterglowSystem.RecordLightningFormNode(Player.MountedCenter, _lightningFormDir);
    }

    /// <summary>
    /// Регистрирует живую позу кинжала через параметры руки (позиция руки вычисляется СИНХРОННО при отрисовке -> ZERO тряски!).
    /// </summary>
    public void ReportActivePose(
        float armRot,
        float bladeWorldAngle,
        bool flipVertically,
        float scale = 0.23f,
        float glow = 2.35f,
        float handExtendPx = 0f,
        Player.CompositeArmStretchAmount armStretch = Player.CompositeArmStretchAmount.Full)
    {
        _activePoseTicks = 2;
        _activeArmRot = armRot;
        _activeArmStretch = armStretch;
        _activeHandExtendPx = handExtendPx;
        ActiveBladeAngle = bladeWorldAngle;
        DaggerFlip = flipVertically;
        DaggerScale = scale;
        DaggerGlow = glow;
    }

    public void GetCurrentDaggerPose(out Vector2 handWorld, out float drawRot, out bool flipVertically, out float scale)
    {
        if (HasActivePose)
        {
            flipVertically = DaggerFlip;
            scale = DaggerScale;
            drawRot = AstralVoltbreaker.ComputeDaggerDrawRot(ActiveBladeAngle, flipVertically);
            handWorld = Player.GetFrontHandPosition(_activeArmStretch, _activeArmRot)
                + ActiveBladeAngle.ToRotationVector2() * _activeHandExtendPx;
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.4f) * 0.020f;
        flipVertically = Player.direction < 0;
        float armRot = (0.34f + breath) * Player.direction;
        float bladeAng = (Player.direction > 0 ? 0.56f : (MathHelper.Pi - 0.56f)) + breath * Player.direction;
        drawRot = AstralVoltbreaker.ComputeDaggerDrawRot(bladeAng, flipVertically);
        handWorld = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, armRot);
        scale = 0.21f; // -50% от прежнего 0.42f -> аккуратный острый кинжал!
    }

    /// <summary>
    /// Дефолтная способность кинжала: рождает сильную цепную бело-синюю молнию, бьющую врагов в радиусе 700px!
    /// </summary>
    public bool TriggerDefaultChainLightning(float radiusPx = 700f, float damageMult = 1.18f, int maxTargets = 5)
    {
        if (Player.whoAmI != Main.myPlayer)
            return false;

        Vector2 origin = IsLightningForm ? Player.MountedCenter : GetBladeCoreWorld();
        NPC? first = CombatTargetingHelper.FindBossOrHighestHpTarget(Player.MountedCenter, radiusPx);
        if (first == null)
            return false;

        Item held = Player.HeldItem;
        int baseDmg = held.type == ModContent.ItemType<AstralVoltbreaker>() ? Player.GetWeaponDamage(held) : 355;
        float kb = held.type == ModContent.ItemType<AstralVoltbreaker>() ? Player.GetWeaponKnockback(held) : 6.0f;

        bool[] visited = new bool[Main.maxNPCs];
        Vector2 prevPos = origin;
        NPC? cur = first;
        int hitCount = 0;

        while (cur != null && hitCount < maxTargets)
        {
            visited[cur.whoAmI] = true;
            float falloff = hitCount == 0 ? 1.0f : MathF.Max(0.68f, 1.0f - hitCount * 0.10f);
            int strikeDmg = Math.Max(1, (int)MathF.Round(baseDmg * damageMult * falloff));
            int hitDir = cur.Center.X >= prevPos.X ? 1 : -1;
            bool isCrit = Main.rand.Next(100) < (Player.GetWeaponCrit(held) + 12);

            cur.SimpleStrikeNPC(strikeDmg, hitDir, crit: isCrit, knockBack: kb * 0.35f, damageType: DamageClass.Melee);
            StormAfterglowSystem.EmitChainLightningArc(prevPos, cur.Center, isPrimary: hitCount == 0);
            StormAfterglowSystem.EmitStormHitImpact(cur.Center, (cur.Center - prevPos).SafeNormalize(Vector2.UnitX), power01: hitCount == 0 ? 0.86f : 0.68f, isCrit: isCrit);

            if (hitCount == 0 && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.28f, Volume = 0.78f }, cur.Center);

            prevPos = cur.Center;
            hitCount++;

            // Ищем следующую ближайшую цель в пределах 440px от текущей (и в радиусе 700px от игрока)
            NPC? next = null;
            float bestSq = 440f * 440f;
            float radPlayerSq = radiusPx * radiusPx;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (visited[i] || !n.active || !n.CanBeChasedBy())
                    continue;
                if (Vector2.DistanceSquared(Player.MountedCenter, n.Center) > radPlayerSq)
                    continue;
                float dSq = Vector2.DistanceSquared(prevPos, n.Center);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    next = n;
                }
            }
            cur = next;
        }

        if (hitCount > 0)
        {
            TriggerBladeHitFlash(0.72f);
            if (!Main.dedServ)
            {
                Vector2 aimToFirst = (first.Center - origin).SafeNormalize(Vector2.UnitX);
                EffectDrawing.SpawnParallaxNeedleWave(origin, 10, 10f, 36f, new Color(62, 186, 255), new Color(244, 251, 255), 0.88f, 6, 15, 1.18f, coneAngle: aimToFirst.ToRotation(), coneSpread: 1.1f);
                StormAfterglowSystem.EmitDashShockwave(origin, aimToFirst, driftSpeed: 1.4f, startRad: 12f, endRad: 58f, isHeavy: false, maxAge: 12);
            }
        }

        return hitCount > 0;
    }

    private Vector2 DaggerOffsetToWorld(float localDx, float localDy)
    {
        GetCurrentDaggerPose(out Vector2 hand, out float drawRot, out bool flip, out float scale);
        float dx = localDx * scale;
        float dy = localDy * scale * (flip ? -1f : 1f);
        float c = MathF.Cos(drawRot);
        float s = MathF.Sin(drawRot);
        return hand + new Vector2(dx * c - dy * s, dx * s + dy * c);
    }

    public Vector2 GetBladeCoreWorld() => DaggerOffsetToWorld(79.6f, -83.6f);
    public Vector2 GetBladeGuardWorld() => DaggerOffsetToWorld(28.0f, -30.0f);
    public Vector2 GetBladeTipWorld() => DaggerOffsetToWorld(152.0f, -156.0f);

    public void TriggerBladeHitFlash(float power01 = 0.70f)
    {
        BladeHitFlashTicks = Math.Max(BladeHitFlashTicks, power01 >= 0.85f ? 14 : 10);
        BladeHitFlashPower = MathF.Max(BladeHitFlashPower, Math.Clamp(power01, 0.35f, 1.15f));
        if (Main.dedServ)
            return;

        Vector2 core = GetBladeCoreWorld();
        EffectDrawing.SpawnStormBurst(core, power01 >= 0.85f ? 8 : 4, 4f, 13f);
    }

    public bool TryFindHoveredStormMist(Vector2 cursorWorld, out int projWhoAmI, out Vector2 mistCenter)
    {
        projWhoAmI = -1;
        mistCenter = Vector2.Zero;
        int mistType = ModContent.ProjectileType<StormMistCloudProjectile>();
        float bestSq = 152f * 152f;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Player.whoAmI || p.type != mistType)
                continue;
            float dSq = Vector2.DistanceSquared(cursorWorld, p.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                projWhoAmI = i;
                mistCenter = p.Center;
            }
        }
        return projWhoAmI >= 0;
    }

    /// <summary>
    /// Запускает один из 4 основных навыков кинжала (списывает ману, начисляет её в счётчик 3000 маны Cosmic Overcharge!).
    /// </summary>
    public bool TryCastSkill(int slot)
    {
        if (slot < 0 || slot >= 4 || Player.whoAmI != Main.myPlayer)
            return false;
        if (IsOvercharged)
            return false; // В Cosmic Overcharge активен спец-набор ульты!
        if (_skillCds[slot] > 0)
            return false;
        if (Player.ownedProjectileCounts[ModContent.ProjectileType<AstralVoltbreakerSkillHoldout>()] > 0)
            return false;

        int manaCost = SkillManaCosts[slot];
        if (!Player.CheckMana(manaCost, pay: true))
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.45f, Volume = 0.8f }, Player.MountedCenter);
                CombatText.NewText(Player.Hitbox, new Color(138, 178, 255), $"Need {manaCost} Mana!");
            }
            return false;
        }

        // Отменяем текущее ЛКМ-комбо, чтобы навык срабатывал мгновенно!
        int comboT = ModContent.ProjectileType<AstralVoltbreakerComboHoldout>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == comboT)
                p.Kill();
        }

        _skillCds[slot] = SkillCooldownTicks[slot];
        Player.manaRegenDelay = (int)Player.maxRegenDelay;

        // Засчитываем потраченную ману СТРОГО с 4 навыков в счётчик 3000 маны!
        ManaSpentOnSkills += manaCost;
        if (ManaSpentOnSkills >= OverchargeManaRequired)
        {
            ManaSpentOnSkills = 0;
            ActivateCosmicOvercharge();
        }

        Item held = Player.HeldItem;
        int dmg = Player.GetWeaponDamage(held);
        float kb = Player.GetWeaponKnockback(held);
        IEntitySource src = Player.GetSource_ItemUse(held);
        Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);

        switch (slot)
        {
            case SkillArcWeave:
                Projectile.NewProjectile(src, Player.MountedCenter, aim, ModContent.ProjectileType<AstralVoltbreakerSkillHoldout>(), dmg, kb, Player.whoAmI, ai0: AstralVoltbreakerSkillHoldout.ModeSkill1ArcWeave, ai1: held.type);
                break;
            case SkillVoltPierce:
                Projectile.NewProjectile(src, Player.MountedCenter, aim, ModContent.ProjectileType<AstralVoltbreakerSkillHoldout>(), dmg, kb * 1.4f, Player.whoAmI, ai0: AstralVoltbreakerSkillHoldout.ModeSkill2VoltPierce, ai1: held.type);
                break;
            case SkillOvervoltSurge:
                OvervoltCharges = 3;
                OvervoltTicksLeft = OvervoltDurationTicks;
                KeepStormAfterimages(14);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f, Volume = 0.98f }, Player.MountedCenter);
                    EffectDrawing.SpawnStormBurst(Player.MountedCenter, 28, 6f, 22f);
                    EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter, 26, 12f, 48f, new Color(62, 186, 255), new Color(244, 251, 255), 0.88f, 7, 18, 1.38f);
                    StormAfterglowSystem.EmitDashShockwave(Player.MountedCenter, Vector2.UnitY, driftSpeed: 0f, startRad: 20f, endRad: 145f, isHeavy: true, maxAge: 20);
                    StormAfterglowSystem.EmitDashScatterBolts(Player.MountedCenter, Vector2.UnitX, count: 4, minLen: 100f, maxLen: 220f);
                    CombatText.NewText(Player.Hitbox, new Color(108, 232, 255), "⚡ OVERVOLT SURGE (3× 600px DASH) ⚡", dramatic: true);
                }
                break;
            case SkillAstralAnchor:
                // Убираем старый воткнутый якорь, если был
                int anchorT = ModContent.ProjectileType<AstralThrownAnchorDagger>();
                for (int i = 0; i < Main.maxProjectiles; i++)
                {
                    Projectile p = Main.projectile[i];
                    if (p.active && p.owner == Player.whoAmI && p.type == anchorT)
                        p.Kill();
                }
                EmbeddedAnchorProjIdx = -1;
                Projectile.NewProjectile(src, Player.MountedCenter + aim * 22f, aim * 20f, anchorT, dmg, kb, Player.whoAmI);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.32f, Volume = 0.96f }, Player.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter + aim * 16f, 16, 12f, 44f, new Color(62, 186, 255), new Color(244, 251, 255), 0.88f, 7, 16, 1.28f, coneAngle: aim.ToRotation(), coneSpread: 1.0f);
                    StormAfterglowSystem.EmitDashShockwave(Player.MountedCenter + aim * 12f, aim, driftSpeed: 2.2f, startRad: 14f, endRad: 88f, isHeavy: false, maxAge: 14);
                    EffectDrawing.SpawnStormBurst(Player.MountedCenter + aim * 16f, 12, 4.5f, 16f);
                }
                break;
        }

        return true;
    }

    private void ActivateCosmicOvercharge()
    {
        OverchargeTicksLeft = OverchargeDurationTicks;
        OverchargeRmbCd = 0;
        _overchargeShiftCd = 0;
        SkillWheel.Close();
        KeepCombatProtection(fullImmuneTicks: 24, contactImmuneTicks: 24);
        KeepStormAfterimages(24);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.15f, Volume = 1.0f }, Player.MountedCenter);
            SoundEngine.PlaySound(SoundID.Item104 with { Pitch = 0.20f, Volume = 1.0f }, Player.MountedCenter);
            EffectDrawing.SpawnStormBurst(Player.MountedCenter, 36, 6f, 26f);
            EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter, 42, 14f, 62f, new Color(56, 214, 255), new Color(245, 252, 255), 0.89f, 9, 20, 1.65f);
            if (Player.whoAmI == Main.myPlayer)
            {
                CombatText.NewText(Player.Hitbox, new Color(245, 252, 255), "⚡ COSMIC OVERCHARGE (10s) ⚡", dramatic: true);
                WeaponScreenEffectSystem.TriggerFisheye(Player, Player.MountedCenter, -0.34f, 0.86f, 0.16f, Player.HeldItem, 0.95f);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(Player.MountedCenter, Vector2.UnitY, 9.5f, 12f, 14, 1600f));
            }
        }
    }

    public bool TryConsumeOvervoltCharge()
    {
        if (OvervoltCharges <= 0 || OvervoltTicksLeft <= 0)
            return false;
        OvervoltCharges--;
        if (OvervoltCharges <= 0)
            OvervoltTicksLeft = 0;
        return true;
    }

    /// <summary>
    /// Спасение при получении урона в течение 0.35с после рывка Skill 3 (телепорт в безопасное место!).
    /// </summary>
    private void TriggerPostDashSafeTeleport(Vector2 threatPos)
    {
        _postDashSaveTicks = 0;
        Vector2 oldPos = Player.MountedCenter;
        Vector2 away = (oldPos - threatPos).SafeNormalize(new Vector2(-Player.direction, -0.35f));
        Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(Player, oldPos, minDist: 240f, maxDist: 420f, preferredDir: away, requireClearPath: true);
        ProjectileWeavePathfinder.TrySafeBlinkTo(Player, safeSpot, out Vector2 landedSpot);
        KeepCombatProtection(fullImmuneTicks: 18, contactImmuneTicks: 18);
        KeepStormAfterimages(14);
        Vector2 saveDir = (landedSpot - oldPos).SafeNormalize(away);
        StormAfterglowSystem.EmitLightningSeam(oldPos, landedSpot, 4.6f, 24);
        StormAfterglowSystem.EmitDashLaunchBurst(oldPos, saveDir, 0.85f);
        StormAfterglowSystem.EmitDashStopBurst(landedSpot, saveDir, 0.90f);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.38f, Volume = 0.96f }, landedSpot);
            if (Player.whoAmI == Main.myPlayer)
                CombatText.NewText(Player.Hitbox, new Color(108, 232, 255), "⚡ VOLT PHASE-SAVE! ⚡", dramatic: true);
        }
    }

    /// <summary>
    /// Пассивка Static Reflex (>12с в руках, 30с КД): отменяет попадание 1 снаряда и делает короткий рывок-уворот в сторону!
    /// </summary>
    private void TriggerPassiveStaticReflex(Vector2 projPos, Vector2 projVel)
    {
        PassiveReflexCd = PassiveCooldownMaxTicks;
        Vector2 oldPos = Player.MountedCenter;
        // Смещаемся немного в сторону (перпендикулярно полёту снаряда!) в безопасную точку
        Vector2 pDir = projVel.SafeNormalize((oldPos - projPos).SafeNormalize(Vector2.UnitX));
        Vector2 sidePerp = new(-pDir.Y, pDir.X);
        if (Vector2.Dot(oldPos - projPos, sidePerp) < 0f)
            sidePerp = -sidePerp;

        Vector2 safeSide = SafeCombatPositionFinder.FindNearestSafeEscapePoint(Player, oldPos, minDist: 115f, maxDist: 215f, preferredDir: sidePerp, requireClearPath: true);
        ProjectileWeavePathfinder.TrySafeBlinkTo(Player, safeSide, out Vector2 landedSide);
        KeepCombatProtection(fullImmuneTicks: 16, contactImmuneTicks: 16);
        KeepStormAfterimages(12);
        Vector2 reflexDir = (landedSide - oldPos).SafeNormalize(sidePerp);
        StormAfterglowSystem.EmitLightningSeam(oldPos, landedSide, 4.0f, 20);
        StormAfterglowSystem.EmitDashLaunchBurst(oldPos, reflexDir, 0.78f);
        StormAfterglowSystem.EmitDashStopBurst(landedSide, reflexDir, 0.80f);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.40f, Volume = 0.90f }, landedSide);
            if (Player.whoAmI == Main.myPlayer)
                CombatText.NewText(Player.Hitbox, new Color(245, 252, 255), "⚡ STATIC REFLEX DODGE! ⚡", dramatic: true);
        }
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_fullImmuneTicks > 0 || _contactImmuneTicks > 0)
            return false;

        if (npc.damage > 0 && Player.Hitbox.Intersects(npc.Hitbox))
        {
            if (_postDashSaveTicks > 0)
            {
                TriggerPostDashSafeTeleport(npc.Center);
                return false;
            }
            if (IsPassiveReflexReady && ShadowStepPlayer.IsProjectileLikeNPC(npc))
            {
                TriggerPassiveStaticReflex(npc.Center, npc.velocity);
                return false;
            }
        }
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (_fullImmuneTicks > 0)
            return false;

        if (proj.hostile && proj.damage > 0 && Player.Hitbox.Intersects(proj.Hitbox))
        {
            if (_postDashSaveTicks > 0)
            {
                TriggerPostDashSafeTeleport(proj.Center);
                return false;
            }
            if (IsPassiveReflexReady)
            {
                TriggerPassiveStaticReflex(proj.Center, proj.velocity);
                return false;
            }
        }
        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (_fullImmuneTicks > 0)
            return true;

        if (_postDashSaveTicks > 0)
        {
            Vector2 threat = info.DamageSource.TryGetCausingEntity(out Entity? c) ? c.Center : Player.MountedCenter;
            TriggerPostDashSafeTeleport(threat);
            return true;
        }

        if (IsPassiveReflexReady)
        {
            bool isProj = info.DamageSource.SourceProjectileType > 0
                || (info.DamageSource.SourceProjectileLocalIndex >= 0 && info.DamageSource.SourceProjectileLocalIndex < Main.maxProjectiles);
            Vector2 pPos = Player.MountedCenter;
            Vector2 pVel = Vector2.UnitX;
            if (info.DamageSource.TryGetCausingEntity(out Entity? c))
            {
                pPos = c.Center;
                pVel = c.velocity;
                if (c is Projectile || (c is NPC cn && ShadowStepPlayer.IsProjectileLikeNPC(cn)))
                    isProj = true;
            }
            if (isProj)
            {
                TriggerPassiveStaticReflex(pPos, pVel);
                return true;
            }
        }

        return base.FreeDodge(info);
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (IsLightningForm)
        {
            foreach (PlayerDrawLayer layer in PlayerDrawLayerLoader.Layers)
                layer.Hide();
        }
    }

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (IsLightningForm)
        {
            r = 0f; g = 0f; b = 0f; a = 0f;
        }
    }

    public override void ResetEffects()
    {
        for (int i = 0; i < 4; i++)
            if (_skillCds[i] > 0) _skillCds[i]--;

        if (PassiveReflexCd > 0) PassiveReflexCd--;
        if (OverchargeTicksLeft > 0) OverchargeTicksLeft--;
        if (OverchargeRmbCd > 0) OverchargeRmbCd--;
        if (_overchargeShiftCd > 0) _overchargeShiftCd--;
        if (_postDashSaveTicks > 0) _postDashSaveTicks--;
        if (OvervoltTicksLeft > 0)
        {
            OvervoltTicksLeft--;
            if (OvervoltTicksLeft == 0) OvervoltCharges = 0;
        }

        if (_fullImmuneTicks > 0) _fullImmuneTicks--;
        if (_contactImmuneTicks > 0) _contactImmuneTicks--;
        if (_activePoseTicks > 0) _activePoseTicks--;
        if (_lightningFormTicks > 0) _lightningFormTicks--;
        if (_chainLightningCd > 0) _chainLightningCd--;
        if (_ambientBoltCd > 0) _ambientBoltCd--;
        if (LastComboExitTicks > 0) LastComboExitTicks--;
        if (_shadowTicks > 0) _shadowTicks--;
        if (BladeHitFlashTicks > 0)
        {
            BladeHitFlashTicks--;
            if (BladeHitFlashTicks == 0) BladeHitFlashPower = 0f;
        }
        if (_bladeMistHoldTicks > 0)
        {
            _bladeMistHoldTicks--;
            if (_bladeMistHoldTicks == 0) ActiveBladeMistStrength = 0f;
        }

        for (int i = 0; i < AfterimageCap; i++)
        {
            if (!Afterimages[i].Active) continue;
            Afterimages[i].Age++;
            if (Afterimages[i].Age >= Afterimages[i].MaxAge)
                Afterimages[i].Active = false;
        }
    }

    public override void PostUpdate()
    {
        if ((_shadowTicks > 0 || IsOvercharged) && !IsLightningForm)
        {
            Player.armorEffectDrawShadow = true;
            Player.armorEffectDrawShadowEOCShield = true;
        }

        int itemType = ModContent.ItemType<AstralVoltbreaker>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;
        if (!holding)
        {
            HeldTicks = 0;
            _mistSpawnTimer = 0;
            SkillWheel.Close();
            _prevShiftDown = false;
            return;
        }

        HeldTicks++;

        // 1. Общие хоткеи Weapon Skill 1..4 + Колесо навыков (ТОЛЬКО при удержании ПКМ, активация при отпускании!)
        if (Player.whoAmI == Main.myPlayer && !Player.CCed)
        {
            if (!IsOvercharged)
            {
                int pressedHotkey = WeaponSkillKeybindSystem.GetJustPressedSlot(maxSlots: 4);
                if (pressedHotkey >= 0)
                {
                    SkillWheel.Close();
                    TryCastSkill(pressedHotkey);
                }

                bool wheelAllowed = Player.ownedProjectileCounts[ModContent.ProjectileType<AstralVoltbreakerSkillHoldout>()] == 0;
                if (SkillWheel.Update(Player, wheelAllowed, slotCount: 4, out int confirmedSlot))
                    TryCastSkill(confirmedSlot);
            }
            else
            {
                SkillWheel.Close();

                // В Cosmic Overcharge: LeftShift -> неуязвимый рывок к врагу с колющим выпадом космической молнии!
                bool shiftNow = Main.keyState.IsKeyDown(Keys.LeftShift) && !Main.drawingPlayerChat && !Main.editSign;
                if (shiftNow && !_prevShiftDown && _overchargeShiftCd <= 0
                    && Player.ownedProjectileCounts[ModContent.ProjectileType<AstralVoltbreakerSkillHoldout>()] == 0)
                {
                    _overchargeShiftCd = 26;
                    Item held = Player.HeldItem;
                    Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);
                    Projectile.NewProjectile(
                        Player.GetSource_ItemUse(held),
                        Player.MountedCenter,
                        aim,
                        ModContent.ProjectileType<AstralVoltbreakerSkillHoldout>(),
                        Player.GetWeaponDamage(held),
                        Player.GetWeaponKnockback(held) * 1.4f,
                        Player.whoAmI,
                        ai0: AstralVoltbreakerSkillHoldout.ModeOverchargeShiftPierce,
                        ai1: itemType
                    );
                }
                _prevShiftDown = shiftNow;
            }
        }

        // 2. Штормовые туманы в случайном БЕЗОПАСНОМ месте на экране (если держим кинжал >10с!)
        if (IsStormMistUnlocked && Player.whoAmI == Main.myPlayer)
        {
            _mistSpawnTimer++;
            int mistType = ModContent.ProjectileType<StormMistCloudProjectile>();
            int activeMists = Player.ownedProjectileCounts[mistType];
            if (_mistSpawnTimer >= 112 && activeMists < 4)
            {
                _mistSpawnTimer = 0;
                if (TryFindSafeOnScreenMistSpot(out Vector2 safeMistSpot))
                {
                    Item held = Player.HeldItem;
                    Projectile.NewProjectile(
                        Player.GetSource_ItemUse(held),
                        safeMistSpot,
                        Vector2.Zero,
                        mistType,
                        Player.GetWeaponDamage(held),
                        held.knockBack,
                        Player.whoAmI
                    );
                }
            }
        }

        // 2.5. Дефолтная способность кинжала: рождает бело-синие молнии и бьёт врагов в радиусе 700px сильной цепной молнией!
        if (Player.whoAmI == Main.myPlayer && !Player.CCed && _chainLightningCd <= 0)
        {
            int interval = IsOvercharged ? 22 : (HasActivePose || IsLightningForm ? 34 : 46);
            if (TriggerDefaultChainLightning(radiusPx: 700f, damageMult: IsOvercharged ? 1.45f : 1.18f, maxTargets: IsOvercharged ? 6 : 5))
                _chainLightningCd = interval;
            else
                _chainLightningCd = 12; // Быстрая повторная проверка, как только враг войдёт в 700px
        }

        // Живые ambient-молнии, постоянно срывающиеся с кинжала (и мощные вспышки в стороны в форме молнии!)
        if (!Main.dedServ)
        {
            if (IsLightningForm)
            {
                StormAfterglowSystem.RecordLightningFormNode(Player.MountedCenter, Player.velocity);
                if (Main.GameUpdateCount % 3 == 0)
                    EffectDrawing.SpawnStormBurst(Player.MountedCenter, 3, 4f, 11f);
            }
            else if (_ambientBoltCd <= 0)
            {
                _ambientBoltCd = IsOvercharged ? 7 : (HasActivePose ? 10 : 15);
                Vector2 guardW = GetBladeGuardWorld();
                Vector2 tipW = GetBladeTipWorld();
                if (IsOvercharged)
                {
                    // В Overcharge молния бежит по лезвию и слегка потрескивает рядом (26–38px)
                    StormAfterglowSystem.EmitBladeAmbientArc(guardW, tipW, isOvercharged: true);
                    Vector2 coreW = GetBladeCoreWorld();
                    StormAfterglowSystem.EmitBladeAmbientArc(coreW, coreW + Main.rand.NextVector2CircularEdge(34f, 34f), isOvercharged: true);
                }
                else
                {
                    // В idle и обычной стойке молния компактно пробегает строго вдоль лезвия кинжала
                    StormAfterglowSystem.EmitBladeAmbientArc(guardW, tipW, isOvercharged: false);
                }
            }
        }

        // 3. Постоянный свет и живые искры-партиклы вокруг лезвия кинжала (и усиленные во время Overcharge!)
        if (!Main.dedServ)
        {
            Vector2 core = GetBladeCoreWorld();
            Lighting.AddLight(core, new Vector3(0.32f, 0.72f, 1.10f) * (IsOvercharged ? 1.18f : (HasActivePose ? 0.88f : 0.56f)));
            if (IsOvercharged && Main.GameUpdateCount % 2 == 0)
            {
                ParticleSystem.Spawn(
                    Main.GameUpdateCount % 4 == 0 ? EffectDrawing.VoltbreakerSparkParticle : EffectDrawing.VoltbreakerOrbParticle,
                    Player.MountedCenter + Main.rand.NextVector2Circular(26f, 34f),
                    new Vector2(Main.rand.NextFloat(-2.5f, 2.5f), Main.rand.NextFloat(-6f, -1.5f)) + Player.velocity * 0.25f,
                    Main.rand.NextFloat(0.75f, 1.38f), Main.rand.Next(12, 20)
                );
                if (Main.GameUpdateCount % 10 == 0)
                    EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter, 6, 8f, 28f, new Color(62, 186, 255), new Color(244, 251, 255), 0.88f, 6, 14, 1.05f);
            }
            else if (!HasActivePose && Main.GameUpdateCount % 6 == 0)
            {
                ParticleSystem.Spawn(
                    (Main.GameUpdateCount / 6) % 2 == 0 ? EffectDrawing.VoltbreakerSparkParticle : EffectDrawing.VoltbreakerMistParticle,
                    core + Main.rand.NextVector2Circular(16f, 16f),
                    new Vector2(Main.rand.NextFloat(-0.9f, 0.9f), Main.rand.NextFloat(-1.6f, -0.4f)) + Player.velocity * 0.2f,
                    Main.rand.NextFloat(0.45f, 0.80f), Main.rand.Next(14, 24)
                );
            }
        }

        bool busy = Player.ownedProjectileCounts[ModContent.ProjectileType<AstralVoltbreakerComboHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<AstralVoltbreakerSkillHoldout>()] > 0;
        if (!busy)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.4f) * 0.025f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (0.34f + breath) * Player.direction);
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Quarter, (-0.30f - breath) * Player.direction);
        }
    }

    private bool TryFindSafeOnScreenMistSpot(out Vector2 spot)
    {
        spot = Vector2.Zero;
        float halfW = Math.Clamp(Main.screenWidth * 0.38f, 240f, 520f);
        float halfH = Math.Clamp(Main.screenHeight * 0.34f, 180f, 340f);
        Vector2 best = Vector2.Zero;
        float bestScore = float.MaxValue;
        bool found = false;

        for (int attempt = 0; attempt < 28; attempt++)
        {
            Vector2 cand = Player.MountedCenter + new Vector2(Main.rand.NextFloat(-halfW, halfW), Main.rand.NextFloat(-halfH, halfH));
            if (Vector2.DistanceSquared(cand, Player.MountedCenter) < 165f * 165f)
                continue;

            Vector2 tl = cand - new Vector2(Player.width * 0.5f, Player.height * 0.5f);
            if (ProjectileWeavePathfinder.IsBoxBlocked(tl, Player.width, Player.height))
                continue;

            // Туман НИКОГДА не спавнится за стеной/полом — к нему обязан существовать свободный маршрут!
            if (!ProjectileWeavePathfinder.HasUnobstructedRoute(Player, Player.MountedCenter, cand))
                continue;

            float danger = SafeCombatPositionFinder.EvaluateDangerScore(cand, Player.width, Player.height);
            if (danger < bestScore)
            {
                bestScore = danger;
                best = cand;
                found = true;
                if (danger <= 1f)
                    break;
            }
        }

        spot = best;
        return found;
    }

    public override void UpdateDead()
    {
        Array.Clear(_skillCds, 0, _skillCds.Length);
        HeldTicks = 0;
        PassiveReflexCd = 0;
        _mistSpawnTimer = 0;
        ManaSpentOnSkills = 0;
        OverchargeTicksLeft = 0;
        OverchargeRmbCd = 0;
        _overchargeShiftCd = 0;
        OvervoltCharges = 0;
        OvervoltTicksLeft = 0;
        _postDashSaveTicks = 0;
        EmbeddedAnchorProjIdx = -1;
        _fullImmuneTicks = 0;
        _contactImmuneTicks = 0;
        _activePoseTicks = 0;
        _lightningFormTicks = 0;
        _chainLightningCd = 0;
        _ambientBoltCd = 0;
        LastComboExitTicks = 0;
        _shadowTicks = 0;
        BladeHitFlashTicks = 0;
        BladeHitFlashPower = 0f;
        _bladeMistHoldTicks = 0;
        ActiveBladeMistStrength = 0f;
        SkillWheel.Close();
        Array.Clear(Afterimages, 0, Afterimages.Length);
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Рисует кинжал Astral Voltbreaker строго в слое Between(Torso, ArmOverItem) + грозовые afterimage!
/// </summary>
public sealed class AstralVoltbreakerDrawLayer : PlayerDrawLayer
{
    private static readonly Color ElectricCyan = new(56, 214, 255);
    private static readonly Color StormViolet = new(138, 66, 245);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<AstralVoltbreaker>())
            return false;
        return !p.GetModPlayer<AstralVoltbreakerPlayer>().IsLightningForm;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var vp = p.GetModPlayer<AstralVoltbreakerPlayer>();
        int itemType = ModContent.ItemType<AstralVoltbreaker>();
        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(AstralVoltbreaker.GlowAssetPath).Value;

        // 1. Afterimage кинжала
        for (int i = 0; i < AstralVoltbreakerPlayer.AfterimageCap; i++)
        {
            ref readonly var ai = ref vp.Afterimages[i];
            if (!ai.Active) continue;
            float fade = 1f - Math.Clamp(ai.Age / (float)ai.MaxAge, 0f, 1f);
            float f2 = fade * fade;
            Vector2 aiOrig = new(AstralVoltbreaker.DaggerGripX, ai.Flip ? (tex.Height - AstralVoltbreaker.DaggerGripY) : AstralVoltbreaker.DaggerGripY);
            SpriteEffects aiFx = ai.Flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 aiPos = ai.HandWorld - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(tex, aiPos, null, new Color(46, 152, 245) * (0.56f * f2), ai.Rot, aiOrig, ai.Scale, aiFx, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, aiPos, null, EffectDrawing.Emission(ElectricCyan, 1.55f * f2), ai.Rot, aiOrig, ai.Scale, aiFx, 0));
        }

        vp.GetCurrentDaggerPose(out Vector2 handWorld, out float drawRot, out bool flip, out float scale);
        Vector2 orig = new(AstralVoltbreaker.DaggerGripX, flip ? (tex.Height - AstralVoltbreaker.DaggerGripY) : AstralVoltbreaker.DaggerGripY);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = handWorld - Main.screenPosition;
        float hitBoost = vp.BladeHitFlash01 + (vp.IsOvercharged ? 0.75f : 0f);
        float pulse = 0.88f + 0.16f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.0f);

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, drawRot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(ElectricCyan, (vp.HasActivePose ? vp.DaggerGlow : 1.55f * pulse) + hitBoost * 1.35f), drawRot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(StormViolet, (0.62f * pulse + hitBoost * 0.75f)), drawRot, orig, scale, fx, 0));
    }
}

/// <summary>
/// HUD Astral Voltbreaker поверх мира (ModifyInterfaceLayers):
/// 1) Счётчик 3000 маны, который красиво СЖИГАЕТСЯ во время 10с COSMIC OVERCHARGE, показывая оставшееся время!
/// 2) Статусы Overvolt Surge / Astral Anchor / Static Reflex / Storm Mists + 4 таймера КД;
/// 3) Радиальное колесо 4 навыков при удержании ПКМ (активация при отпускании ПКМ!).
/// </summary>
public sealed class AstralVoltbreakerHudOverlay : ModSystem
{
    private static readonly Color AbyssNavy = new(6, 10, 30);
    private static readonly Color ElectricCyan = new(56, 214, 255);
    private static readonly Color StormViolet = new(138, 72, 245);
    private static readonly Color WhiteBolt = new(245, 252, 255);
    private static readonly Color BurnPlasma = new(168, 244, 255);
    private static readonly Color MutedGray = new(142, 148, 168);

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
            "helluvia01: Astral Voltbreaker HUD & Skill Wheel",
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
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<AstralVoltbreaker>())
            return;

        var vp = p.GetModPlayer<AstralVoltbreakerPlayer>();
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float time = Main.GlobalTimeWrappedHourly;

        // --- 1. Мировой HUD под персонажем (полоса 3000 маны / сжигаемая полоса 10с Overcharge!) ---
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
        if (vp.IsOvercharged)
        {
            // Красиво СЖИГАЮЩАЯСЯ полоса 10-секундного COSMIC OVERCHARGE с бегущей огненно-молниевой искрой на кромке сгорания!
            float rem01 = vp.OverchargeFraction;
            const float barW = 108f;
            Vector2 barWorld = p.Bottom + new Vector2(0f, nextY);
            EffectDrawing.DrawMeleeChargeBar(
                sb, barWorld, rem01, widthPx: barW,
                darkColor: AbyssNavy,
                fillColor: Color.Lerp(StormViolet, ElectricCyan, 0.5f + 0.5f * MathF.Sin(time * 16f)),
                coreColor: WhiteBolt
            );

            // Яркая горящая точка сгорания на правом краю оставшегося времени!
            Vector2 burnEdgeScr = (barWorld + new Vector2(-barW * 0.5f + barW * rem01, 0f)) - Main.screenPosition;
            EffectDrawing.DrawSharpCrossFlare(burnEdgeScr, time * 5f, 0.18f, 34f, 5.5f, AbyssNavy, ElectricCyan, WhiteBolt, 0.96f, 0.85f);

            string ultTxt = $"⚡ OVERCHARGE {vp.OverchargeTicksLeft / 60f:0.0}s • [RMB BLITZ {(vp.OverchargeRmbCd > 0 ? $"{vp.OverchargeRmbCd / 60f:0.0}s" : "RDY")}] [SHIFT PIERCE] ⚡";
            Vector2 uOrig = font.MeasureString(ultTxt) * 0.5f;
            Vector2 uPos = p.Bottom + new Vector2(0f, nextY + 14f) - Main.screenPosition;
            sb.DrawString(font, ultTxt, uPos + new Vector2(1.3f, 1.3f), Color.Black, 0f, uOrig, 0.56f, SpriteEffects.None, 0f);
            sb.DrawString(font, ultTxt, uPos, BurnPlasma, 0f, uOrig, 0.56f, SpriteEffects.None, 0f);
            nextY += 28f;
        }
        else
        {
            // Полоса накопления 3000 маны (только с 4 навыков!)
            EffectDrawing.DrawMeleeChargeBar(
                sb, p.Bottom + new Vector2(0f, nextY), vp.ManaChargeFraction,
                widthPx: 96f, darkColor: AbyssNavy, fillColor: ElectricCyan, coreColor: WhiteBolt
            );

            string extra = "";
            if (vp.HasEmbeddedAnchor)
                extra = " • [LMB ANCHOR BLAST!]";
            else if (vp.OvervoltCharges > 0)
                extra = $" • OVERVOLT ×{vp.OvervoltCharges} ({vp.OvervoltTicksLeft / 60f:0.0}s)";
            else if (vp.IsPassiveReflexReady)
                extra = " • REFLEX RDY";
            else if (vp.HeldTicks >= AstralVoltbreakerPlayer.PassiveUnlockHeldTicks && vp.PassiveReflexCd > 0)
                extra = $" • REFLEX {vp.PassiveReflexCd / 60f:0.0}s";
            else if (vp.IsStormMistUnlocked)
                extra = " • MISTS ON";

            string mTxt = $"STORM MANA {vp.ManaSpentOnSkills}/{AstralVoltbreakerPlayer.OverchargeManaRequired}{extra}";
            Vector2 mOrig = font.MeasureString(mTxt) * 0.5f;
            Vector2 mPos = p.Bottom + new Vector2(0f, nextY + 14f) - Main.screenPosition;
            sb.DrawString(font, mTxt, mPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, mOrig, 0.54f, SpriteEffects.None, 0f);
            sb.DrawString(font, mTxt, mPos, vp.HasEmbeddedAnchor || vp.OvervoltCharges > 0 ? WhiteBolt : ElectricCyan, 0f, mOrig, 0.54f, SpriteEffects.None, 0f);

            // Компактная строка перезарядок 4 навыков, если хоть один на КД
            bool anyCd = false;
            for (int i = 0; i < 4 && !anyCd; i++)
                if (vp.GetSkillCooldown(i) > 0) anyCd = true;

            if (anyCd)
            {
                string[] tags = new string[] { "WEAVE", "PIERCE", "SURGE", "ANCHOR" };
                string cdLine = "";
                for (int i = 0; i < 4; i++)
                {
                    int cd = vp.GetSkillCooldown(i);
                    string kLbl = WeaponSkillKeybindSystem.GetSlotKeyLabel(i);
                    if (i > 0) cdLine += "  ";
                    cdLine += cd > 0 ? $"{kLbl}:{tags[i]} {cd / 60f:0.0}s" : $"{kLbl}:{tags[i]} RDY";
                }
                Vector2 cOrig = font.MeasureString(cdLine) * 0.5f;
                Vector2 cPos = p.Bottom + new Vector2(0f, nextY + 28f) - Main.screenPosition;
                sb.DrawString(font, cdLine, cPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, cOrig, 0.49f, SpriteEffects.None, 0f);
                sb.DrawString(font, cdLine, cPos, MutedGray, 0f, cOrig, 0.49f, SpriteEffects.None, 0f);
            }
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

        // --- 2. Радиальное окно навыков в экранных координатах (ТОЛЬКО при удержании ПКМ!) ---
        if (vp.SkillWheel.IsOpen)
        {
            WeaponSkillSlotDescriptor[] descriptors = new WeaponSkillSlotDescriptor[]
            {
                new("Arc-Weave", "600px Safe Weave", 100, vp.GetSkillCooldown(0), AstralVoltbreakerPlayer.SkillCooldownTicks[0], p.statMana >= 100, ElectricCyan),
                new("Volt Pierce", "Boss Lunge -> 500px", 100, vp.GetSkillCooldown(1), AstralVoltbreakerPlayer.SkillCooldownTicks[1], p.statMana >= 100, new Color(118, 224, 255)),
                new("Overvolt Surge", "3× 600px Dash (4s)", 150, vp.GetSkillCooldown(2), AstralVoltbreakerPlayer.SkillCooldownTicks[2], p.statMana >= 150, StormViolet),
                new("Astral Anchor", "Throw -> LMB Blast", 200, vp.GetSkillCooldown(3), AstralVoltbreakerPlayer.SkillCooldownTicks[3], p.statMana >= 200, new Color(172, 132, 255))
            };
            vp.SkillWheel.Draw(sb, descriptors, AbyssNavy, ElectricCyan, WhiteBolt);
        }
    }
}

/// <summary>
/// Astral Voltbreaker — Тир 8 #2 (Post-Storm Weaver, DamageClass.Melee).
/// Кинжал космической молнии с общим колесом навыков (ПКМ-удержание -> отпускание) и глобальными хоткеями Weapon Skill 1..4,
/// штормовыми туманами, пассивным уворотом Static Reflex и 10-секундным Cosmic Overcharge после 3000 маны!
/// </summary>
public sealed class AstralVoltbreaker : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/AstralVoltbreaker/AstralVoltbreaker";
    public const string GlowAssetPath = "helluvia01/Content/Assets/AstralVoltbreaker/AstralVoltbreaker_Glow";
    public const float DaggerGripX = 84.5f;
    public const float DaggerGripY = 171.0f;
    public const float DaggerTipAngle = -0.7923f;

    /// <summary>
    /// Единственно верная формула угла поворота спрайта кинжала, чтобы острие (-45.4°) смотрело строго вдоль bladeWorldAngle!
    /// </summary>
    public static float ComputeDaggerDrawRot(float bladeWorldAngle, bool flipVertically) =>
        bladeWorldAngle + (flipVertically ? DaggerTipAngle : -DaggerTipAngle);

    private static readonly Color ElectricCyan = new(56, 214, 255);
    private static readonly Color StormViolet = new(138, 72, 245);
    private static readonly Color WhiteBolt = new(245, 252, 255);

    protected override DamageClass DefaultDamageType => DamageClass.Melee;
    protected override int SwingType => ModContent.ProjectileType<AstralVoltbreakerComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: ElectricCyan,
            SecondaryColor: StormViolet,
            Intensity: 2.85f,
            Spread: 0.42f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.52f,
            CoreOpacity: 1.55f,
            PulseSpeed: 6.4f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.32f, 0.72f, 1.10f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 39),
        Damage = 355,
        Crit = 22,
        Knockback = 6.2f,
        UseTicks = 13,
        AutoReuse = true,

        Grip = new Vector2(DaggerGripX, DaggerGripY),
        TipAngle = DaggerTipAngle,
        Length = 113f,
        Scale = 0.22f,
        HitBox = 38f,

        BladeLight = new Vector3(0.32f, 0.72f, 1.10f),
        SheenColor = ElectricCyan,
        SwingSound = SoundID.Item71 with { Pitch = 0.24f, PitchVariance = 0.14f, Volume = 0.90f },

        IdleStance = null, // Рисуется в AstralVoltbreakerDrawLayer!

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: ElectricCyan,
            DarkColor: new Color(6, 10, 30),
            HighlightColor: WhiteBolt,
            AuraColor: StormViolet,
            OutlineColor: new Color(3, 5, 16),
            WaveSpeed: 5.6f,
            BobAmplitude: 0.68f,
            EmberCount: 18,
            ShowDivider: true,
            DividerWidth: 610f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Storm Weaver Cosmic Lightning Dagger — Melee • Tier 8", ElectricCyan),

                TooltipEntry.Ability("LMB — 4-Step Lightning Lunge Combo & Storm Mist Dashes", WhiteBolt),
                TooltipEntry.Text("Rapid smooth lightning strikes & triple flurries. Passively arcs [c/AAE4FF:700px Chain White-Blue Lightning] at nearby foes.\nHolding >10s spawns [c/38D6FF:Storm Mist Clouds]; [c/F5FCFF:LMB a Mist] to transform into a Living Lightning Bolt & dash through foes!"),

                TooltipEntry.Ability("RMB (Hold -> Release) or Global [Weapon Skill 1–4] Hotkeys", StormViolet),
                TooltipEntry.Bullet("[c/38D6FF:1. Arc-Weave (9s • 100 MP):] Curved dash >=600px to safety—never clips tiles & weaves between projectiles!"),
                TooltipEntry.Bullet("[c/38D6FF:2. Volt Pierce (10s • 100 MP):] Invulnerable boss-homing Arc-Weave pierce & through-blowout -> safe teleport >=500px from boss."),
                TooltipEntry.Bullet("[c/38D6FF:3. Overvolt Surge (16s • 150 MP):] 4s charge: 3× invulnerable 600px LMB dashes; hit within 0.35s after a dash teleports to safety!"),
                TooltipEntry.Bullet("[c/38D6FF:4. Astral Anchor (20s • 200 MP):] Fast homing throw; LMB teleports into embedded dagger (invuln electric blast) -> Arc-Weave >=600px from boss!"),

                TooltipEntry.Ability("PASSIVE: Static Reflex (>12s Held • 30s CD) & 3000 MP COSMIC OVERCHARGE (10s)", WhiteBolt),
                TooltipEntry.Text("Every 30s dodges 1 projectile with a sideways lightning dash. Spending [c/38D6FF:3000 Mana] on the 4 skills ignites [c/F5FCFF:10s Cosmic Overcharge]:\nLMB = 50%-screen Criss-Cross dashes (~70% invuln uptime), RMB (3s CD) = invuln boss blitz + safe warp, [c/38D6FF:Shift] = invuln boss piercing lunge!"),

                TooltipEntry.Quote(
                    "«Weave between every bolt of the storm—until you become the lightning itself.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<AstralVoltbreakerSkillHoldout>()] > 0)
            return false;

        var vp = player.GetModPlayer<AstralVoltbreakerPlayer>();

        // Вне ульты ПКМ управляет только радиальным колесом навыков (открывается удержанием, кастует при отпускании!)
        if (player.altFunctionUse == 2)
        {
            if (!vp.IsOvercharged)
                return false;
            return vp.OverchargeRmbCd <= 0;
        }

        // Пока колесо навыков открыто, ЛКМ не перебивает выбор
        if (vp.SkillWheel.IsOpen)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<AstralVoltbreakerComboHoldout>()] > 0)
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

        var vp = player.GetModPlayer<AstralVoltbreakerPlayer>();
        var comboPlayer = player.GetModPlayer<MeleeComboPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        // 1. ПКМ во время 10-секундного COSMIC OVERCHARGE (КД 3с): мощный неуязвимый рывок-удар в ближайшего врага + телепорт в безопасное место!
        if (player.altFunctionUse == 2)
        {
            if (!vp.IsOvercharged || vp.OverchargeRmbCd > 0)
                return false;

            vp.OverchargeRmbCd = AstralVoltbreakerPlayer.OverchargeRmbCdTicks;
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<AstralVoltbreakerSkillHoldout>(),
                damage,
                knockback * 1.5f,
                player.whoAmI,
                ai0: AstralVoltbreakerSkillHoldout.ModeOverchargeRmbBlitz,
                ai1: Type
            );
            return false;
        }

        // 2. ЛКМ во время 10-секундного COSMIC OVERCHARGE: сверхмощные рывки с крест-накрест ударами по 50% экрана!
        if (vp.IsOvercharged)
        {
            // Длительность скейлится от attack speed, а неуязвимость держится ~70% цикла при зажатии ЛКМ!
            int cycleDur = Math.Max(10, (int)MathF.Round(player.itemAnimationMax * 1.08f));
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<AstralVoltbreakerSkillHoldout>(),
                damage,
                knockback * 1.35f,
                player.whoAmI,
                ai0: AstralVoltbreakerSkillHoldout.ModeOverchargeLmbCrossDash,
                ai1: Type,
                ai2: cycleDur
            );
            return false;
        }

        // 3. ЛКМ активация воткнутого кинжала от Skill 4 (Astral Anchor): телепорт + электровзрыв + Arc-Weave >=500px!
        if (vp.TryConsumeEmbeddedAnchor(out Vector2 anchorPos, out int anchorNpc))
        {
            Projectile.NewProjectile(
                source,
                anchorPos,
                (anchorPos - player.MountedCenter).SafeNormalize(aim),
                ModContent.ProjectileType<AstralVoltbreakerSkillHoldout>(),
                damage,
                knockback * 1.6f,
                player.whoAmI,
                ai0: AstralVoltbreakerSkillHoldout.ModeSkill4AnchorDetonate,
                ai1: Type,
                ai2: anchorNpc
            );
            return false;
        }

        // 4. ЛКМ по Штормовому Туману (>10с в руках):
        // Если в радиусе 200px вокруг тумана есть враг -> делаем мощное пронзание в стиле Volt Pierce (пронзание + выброс -> телепорт >=500px)!
        // Иначе -> быстрый лавирующий молниевый рывок к туману!
        if (vp.TryFindHoveredStormMist(Main.MouseWorld, out int mistIdx, out Vector2 mistCenter))
        {
            Main.projectile[mistIdx].Kill();
            NPC? mistEnemy = CombatTargetingHelper.FindBossOrHighestHpTarget(mistCenter, 200f);
            if (mistEnemy != null)
            {
                Projectile.NewProjectile(
                    source,
                    mistEnemy.Center,
                    (mistEnemy.Center - player.MountedCenter).SafeNormalize(aim),
                    ModContent.ProjectileType<AstralVoltbreakerSkillHoldout>(),
                    damage,
                    knockback * 1.45f,
                    player.whoAmI,
                    ai0: AstralVoltbreakerSkillHoldout.ModeMistVoltPierce,
                    ai1: Type,
                    ai2: mistEnemy.whoAmI
                );
            }
            else
            {
                Projectile.NewProjectile(
                    source,
                    mistCenter,
                    (mistCenter - player.MountedCenter).SafeNormalize(aim),
                    ModContent.ProjectileType<AstralVoltbreakerSkillHoldout>(),
                    damage,
                    knockback * 1.35f,
                    player.whoAmI,
                    ai0: AstralVoltbreakerSkillHoldout.ModeMistDash,
                    ai1: Type
                );
            }
            return false;
        }

        // 5. ЛКМ при активных зарядах Skill 3 (Overvolt Surge): 600px неуязвимый молниевый рывок!
        if (vp.TryConsumeOvervoltCharge())
        {
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                aim,
                ModContent.ProjectileType<AstralVoltbreakerSkillHoldout>(),
                damage,
                knockback * 1.45f,
                player.whoAmI,
                ai0: AstralVoltbreakerSkillHoldout.ModeSkill3OvervoltDash,
                ai1: Type
            );
            return false;
        }

        // 6. Обычное 4-шаговое комбо ЛКМ с молниевыми выпадами!
        int baseDur = Math.Max(10, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(Type, comboCount: 4, durationTicks: baseDur, comboWindowTicks: 54);
        float tempo = step switch
        {
            0 => 0.85f,
            1 => 0.88f,
            2 => 1.12f, // 3 сверхбыстрых колющих молниевых выпада!
            _ => 1.24f  // Круговой грозовой финишер!
        };
        int dur = Math.Max(9, (int)MathF.Round(baseDur * tempo));

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<AstralVoltbreakerComboHoldout>(),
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
            .AddIngredient(ItemID.FragmentVortex, 12)
            .AddIngredient(ItemID.FragmentStardust, 10);

        int calSilk = MeleeCrossMod.CalamityItem("TwistingNether", "ArmoredShell");
        int thorMat = MeleeCrossMod.ThoriumItem("CelestialFragment", "ShootingStarFragment");
        int crossMat = calSilk > 0 ? calSilk : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 10, ItemID.FragmentNebula, 8);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}
