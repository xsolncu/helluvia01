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
/// Управляет парными космилитовыми мечами Aetherial Godsplitter (Post-Devourer of Gods · Тир 8 #3 · Melee):
/// - Правый клинок (Маджента) + Левый оффхэнд клинок (Циан) с живыми позами обеих рук и размыканием в сегменты (Twin Segment Whip);
/// - Единое колесо навыков (открытие удержанием ПКМ -> активация отпусканием ПКМ) + глобальные бинды Weapon Skill 1–4;
/// - 1. Dimensional Rift-Walk (9с • 110 MP): разрез-портал -> выход за спиной босса с сеткой разломов -> безопасный отлёт >=500px;
/// - 2. Cosmilite Laser Grid (12с • 130 MP): X-удар -> 6-лучевая лазерная решётка DoG вокруг босса (0.45с телеграф -> подрыв);
/// - 3. Twin Segment Whip (16с • 150 MP): размыкает оба меча на 5 сегментов на 6с (+45% дальность, +25% скорость, доп. сегмент-разрывы);
/// - 4. Godsplitter Sever (20с • 180 MP): неуязвимый Arc-Weave пробой двумя клинками -> мощный выброс позади цели -> безопасный отлёт >=520px;
/// - Пассивка Reality Sever: каждое 5-е попадание ЛКМ (или 4-й финишер) вешает на врага Лазерный Крест DoG (+30 маны при подрыве!).
/// </summary>
public sealed class AetherialGodsplitterPlayer : ModPlayer
{
    public const int SkillRiftWalk = 0;      // КД 9с, 110 маны
    public const int SkillLaserGrid = 1;     // КД 12с, 130 маны
    public const int SkillCosmiliteOverdrive = 2; // КД 16с, 150 маны (мощное свечение и выброс партиклов!)
    public const int SkillGodsplitterSever = 3;   // КД 20с, 180 маны

    public static readonly int[] SkillCooldownTicks = new int[] { 9 * 60, 50 * 60, 16 * 60, 20 * 60 };
    public static readonly int[] SkillManaCosts = new int[] { 110, 200, 150, 180 };

    public const int OverdriveDurationTicks = 6 * 60; // 6 секунд Cosmilite Overdrive

    public readonly WeaponSkillWheelController SkillWheel = new();
    private readonly int[] _skillCds = new int[4];

    // Cosmilite Overdrive (мощнейшее свечение клинков, лучи rays и шквал космилитовых партиклов + статы баффа!)
    public int OverdriveTicksLeft { get; private set; }
    public bool IsOverdriveActive => OverdriveTicksLeft > 0;
    public float OverdriveFraction => OverdriveTicksLeft / (float)OverdriveDurationTicks;

    // Усиление направленных лучей DrawWeaponGlowRays на клинках при сильных атаках!
    private int _bladeRaysTicks;
    private float _bladeRaysPower;
    public float BladeRaysBoost01 => Math.Clamp(_bladeRaysTicks / 12f, 0f, 1f) * _bladeRaysPower;

    // Пассивка Reality Sever (счётчик попаданий ЛКМ до 5 -> лазерный крест DoG + 30 маны)
    public int RealitySeverHits { get; private set; }
    private int _laserCrossCooldown;

    // Живая поза двух клинков (вычисляется синхронно по рукам в Draw -> 0 тряски!)
    private int _activePoseTicks;
    private float _frontArmRot;
    private float _backArmRot;
    private float _mainBladeAngle;
    private float _offBladeAngle;
    private bool _mainFlip;
    private bool _offFlip;
    private float _mainExtendPx;
    private float _offExtendPx;
    public float BladeScale { get; private set; } = 0.41f;

    // Форма Живого Разлома во время неуязвимых рывков
    private int _riftFormTicks;
    private Vector2 _riftFormDir = Vector2.UnitX;

    // Защитные окна
    private int _fullImmuneTicks;
    private int _contactImmuneTicks;

    // Память угла выхода комбо для плавных переходов
    public float LastComboExitAngle { get; private set; }
    public int LastComboExitTicks { get; private set; }

    // Afterimages для обоих клинков
    public struct DualAfterimage
    {
        public bool Active;
        public bool IsOffhand;
        public Vector2 HandWorld;
        public float Rot;
        public bool Flip;
        public float Scale;
        public int Age;
        public int MaxAge;
    }

    public const int AfterimageCap = 18;
    public readonly DualAfterimage[] Afterimages = new DualAfterimage[AfterimageCap];
    private int _afterimageCur;
    private int _shadowTicks;

    public int BladeHitFlashTicks { get; private set; }
    public float BladeHitFlashPower { get; private set; }

    public bool HasActivePose => _activePoseTicks > 0;
    public bool IsRiftDashForm => _riftFormTicks > 0;
    public float BladeHitFlash01 => Math.Clamp(BladeHitFlashTicks / 12f, 0f, 1f) * BladeHitFlashPower;

    public int GetSkillCooldown(int slot) => (slot >= 0 && slot < 4) ? _skillCds[slot] : 0;

    public void RecordComboExitAngle(float worldAngle)
    {
        LastComboExitAngle = worldAngle;
        LastComboExitTicks = 32;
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

    public void KeepRiftAfterimages(int ticks = 6) =>
        _shadowTicks = Math.Max(_shadowTicks, ticks);

    public void KeepRiftDashForm(Vector2 moveDir, int ticks = 3)
    {
        _riftFormTicks = Math.Max(_riftFormTicks, ticks);
        if (moveDir.LengthSquared() > 0.04f)
            _riftFormDir = Vector2.Normalize(moveDir);
        GodsplitterAfterglowSystem.RecordRiftFormNode(Player.MountedCenter, _riftFormDir);
    }

    public void ReportDualPose(
        float frontArmRot,
        float mainBladeWorldAng,
        bool mainFlip,
        float backArmRot,
        float offBladeWorldAng,
        bool offFlip,
        float scale = 0.42f,
        float mainExtendPx = 0f,
        float offExtendPx = 0f)
    {
        _activePoseTicks = 2;
        _frontArmRot = frontArmRot;
        _backArmRot = backArmRot;
        _mainBladeAngle = mainBladeWorldAng;
        _offBladeAngle = offBladeWorldAng;
        _mainFlip = mainFlip;
        _offFlip = offFlip;
        _mainExtendPx = mainExtendPx;
        _offExtendPx = offExtendPx;
        BladeScale = scale;
    }

    public void GetCurrentDualPoses(
        out Vector2 mainHand, out float mainDrawRot, out bool mainFlip,
        out Vector2 offHand, out float offDrawRot, out bool offFlip,
        out float scale)
    {
        if (HasActivePose)
        {
            mainFlip = _mainFlip;
            offFlip = _offFlip;
            scale = BladeScale;
            mainDrawRot = AetherialGodsplitter.ComputeBladeDrawRot(_mainBladeAngle, mainFlip, isOffhand: false);
            offDrawRot = AetherialGodsplitter.ComputeBladeDrawRot(_offBladeAngle, offFlip, isOffhand: true);
            mainHand = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, _frontArmRot)
                + _mainBladeAngle.ToRotationVector2() * _mainExtendPx;
            offHand = Player.GetBackHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, _backArmRot)
                + _offBladeAngle.ToRotationVector2() * _offExtendPx;
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.5f) * 0.022f;
        int dir = Player.direction;
        mainFlip = dir < 0;
        offFlip = dir < 0;
        scale = 0.40f;

        // Стильная парная боевая стойка в idle: правый маджентовый чуть вперёд-вниз, левый циановый наготове за спиной-вверх!
        float fArm = (0.42f + breath) * dir;
        float bArm = (-0.68f - breath) * dir;
        float mainAng = (dir > 0 ? 0.42f : (MathHelper.Pi - 0.42f)) + breath * dir;
        float offAng = (dir > 0 ? -2.35f : -0.79f) - breath * dir;

        mainDrawRot = AetherialGodsplitter.ComputeBladeDrawRot(mainAng, mainFlip, isOffhand: false);
        offDrawRot = AetherialGodsplitter.ComputeBladeDrawRot(offAng, offFlip, isOffhand: true);
        mainHand = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, fArm);
        offHand = Player.GetBackHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, bArm);
    }

    private static Vector2 BladeLocalToWorld(Vector2 hand, float drawRot, bool flip, float scale, float localDx, float localDy)
    {
        float dx = localDx * scale;
        float dy = localDy * scale * (flip ? -1f : 1f);
        float c = MathF.Cos(drawRot);
        float s = MathF.Sin(drawRot);
        return hand + new Vector2(dx * c - dy * s, dx * s + dy * c);
    }

    public Vector2 GetMainGuardGemWorld()
    {
        GetCurrentDualPoses(out Vector2 mH, out float mR, out bool mF, out _, out _, out _, out float sc);
        return BladeLocalToWorld(mH, mR, mF, sc, 38.2f, -37.4f);
    }

    public Vector2 GetOffhandGuardGemWorld()
    {
        GetCurrentDualPoses(out _, out _, out _, out Vector2 oH, out float oR, out bool oF, out float sc);
        return BladeLocalToWorld(oH, oR, oF, sc, 37.8f, -37.3f);
    }

    public void RecordDualAfterimage(bool isOffhand, Vector2 handWorld, float drawRot, bool flip, float scale, int maxAge = 10)
    {
        Afterimages[_afterimageCur] = new DualAfterimage
        {
            Active = true,
            IsOffhand = isOffhand,
            HandWorld = handWorld,
            Rot = drawRot,
            Flip = flip,
            Scale = scale,
            Age = 0,
            MaxAge = Math.Max(5, maxAge)
        };
        _afterimageCur = (_afterimageCur + 1) % AfterimageCap;
    }

    public void ReportBladeRaysBoost(float power01 = 0.85f, int ticks = 10)
    {
        _bladeRaysTicks = Math.Max(_bladeRaysTicks, ticks);
        _bladeRaysPower = MathF.Max(_bladeRaysPower, Math.Clamp(power01, 0.25f, 1.15f));
    }

    public Vector2 GetMainBladeMidWorld()
    {
        GetCurrentDualPoses(out Vector2 mH, out float mR, out bool mF, out _, out _, out _, out float sc);
        return BladeLocalToWorld(mH, mR, mF, sc, 108f, -104f);
    }

    public Vector2 GetOffhandBladeMidWorld()
    {
        GetCurrentDualPoses(out _, out _, out _, out Vector2 oH, out float oR, out bool oF, out float sc);
        return BladeLocalToWorld(oH, oR, oF, sc, 108f, -104f);
    }

    public void TriggerBladeHitFlash(float power01 = 0.72f)
    {
        BladeHitFlashTicks = Math.Max(BladeHitFlashTicks, power01 >= 0.85f ? 14 : 10);
        BladeHitFlashPower = MathF.Max(BladeHitFlashPower, Math.Clamp(power01, 0.38f, 1.15f));
    }

    /// <summary>
    /// Пассивка Reality Sever: засчитывает попадание ЛКМ; на 5-м ударе (или на 4-м финишере) ставит на врага
    /// детонирующий Лазерный Крест DoG и возвращает игроку +30 маны!
    /// </summary>
    public void RegisterLmbHitForRealitySever(NPC target, int baseWeaponDamage, bool forceTrigger = false)
    {
        if (Player.whoAmI != Main.myPlayer || target == null || !target.active || target.CountsAsACritter)
            return;

        if (!forceTrigger)
        {
            RealitySeverHits++;
            if (RealitySeverHits < 5)
                return;
            RealitySeverHits = 0;
        }

        if (_laserCrossCooldown > 0)
            return;
        _laserCrossCooldown = 18;

        Item held = Player.HeldItem;
        IEntitySource src = held.type == ModContent.ItemType<AetherialGodsplitter>()
            ? Player.GetSource_ItemUse(held)
            : Player.GetSource_FromThis();

        int dmg = Math.Max(1, (int)MathF.Round(baseWeaponDamage * 2.45f));
        float baseAng = Main.rand.NextFloat(0f, MathHelper.PiOver2);
        // 2 перекрёстных лазера DoG прямо через цель (Маджента + Циан!)
        for (int k = 0; k < 2; k++)
        {
            float ang = baseAng + k * MathHelper.PiOver2;
            Projectile.NewProjectile(
                src,
                target.Center,
                ang.ToRotationVector2(),
                ModContent.ProjectileType<GodsplitterLaserBeam>(),
                dmg,
                4f,
                Player.whoAmI,
                ai0: 21f,          // 0.35с телеграф -> резкий подрыв!
                ai1: 420f,         // Полудлина луча
                ai2: k == 0 ? 0f : 1f // 0 = Маджента, 1 = Циан
            );
        }

        // Возвращаем +30 маны за срабатывание Reality Sever!
        int manaGain = Math.Min(30, Math.Max(0, Player.statManaMax2 - Player.statMana));
        if (manaGain > 0)
        {
            Player.statMana += manaGain;
            Player.ManaEffect(manaGain);
        }
    }

    public bool TryCastSkill(int slot)
    {
        if (slot < 0 || slot >= 4 || Player.whoAmI != Main.myPlayer)
            return false;
        if (_skillCds[slot] > 0)
            return false;
        if (Player.ownedProjectileCounts[ModContent.ProjectileType<GodsplitterSkillHoldout>()] > 0)
            return false;

        int manaCost = SkillManaCosts[slot];
        if (!Player.CheckMana(manaCost, pay: true))
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.45f, Volume = 0.8f }, Player.MountedCenter);
                CombatText.NewText(Player.Hitbox, new Color(255, 118, 224), $"Need {manaCost} Mana!");
            }
            return false;
        }

        // Прерываем ЛКМ-комбо ради мгновенного отклика навыка
        int comboT = ModContent.ProjectileType<GodsplitterComboHoldout>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == comboT)
                p.Kill();
        }

        _skillCds[slot] = SkillCooldownTicks[slot];
        Player.manaRegenDelay = (int)Player.maxRegenDelay;

        Item held = Player.HeldItem;
        int dmg = Player.GetWeaponDamage(held);
        float kb = Player.GetWeaponKnockback(held);
        IEntitySource src = Player.GetSource_ItemUse(held);
        Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);

        switch (slot)
        {
            case SkillRiftWalk:
                Projectile.NewProjectile(src, Player.MountedCenter, aim, ModContent.ProjectileType<GodsplitterSkillHoldout>(), dmg, kb * 1.4f, Player.whoAmI, ai0: GodsplitterSkillHoldout.ModeRiftWalk, ai1: held.type);
                break;

            case SkillLaserGrid:
                {
                    NPC? bossTgt = CombatTargetingHelper.FindBossOrHighestHpTarget(Player.MountedCenter, 2400f);
                    Vector2 gridCenter = bossTgt != null ? bossTgt.Center : Main.MouseWorld;

                    // Запускаем оркестратор 10-секундной DSP-атаки DoG (4 чистых цикла: Квадратная -> сразу Наклонная в центры + прямой скоростной пролёт DoG из портала в портал через цель!)
                    Projectile.NewProjectile(
                        src,
                        gridCenter,
                        aim,
                        ModContent.ProjectileType<GodsplitterDevourerSerpent>(),
                        dmg,
                        kb * 1.8f,
                        Player.whoAmI,
                        ai0: bossTgt != null ? bossTgt.whoAmI : -1
                    );

                    ReportBladeRaysBoost(1.10f, 18);
                    KeepCombatProtection(fullImmuneTicks: 18, contactImmuneTicks: 18);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.25f, Volume = 1.0f }, gridCenter);
                        CombatText.NewText(Player.Hitbox, new Color(255, 58, 224), "✦ DEVOURER OF GODS — DSP ASSAULT ✦", dramatic: true);
                        WeaponScreenEffectSystem.TriggerFisheye(Player, gridCenter, -0.36f, 0.88f, 0.16f, held, 0.95f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(gridCenter, Vector2.UnitY, 11f, 12f, 14, 2000f));
                    }
                }
                break;

            case SkillCosmiliteOverdrive:
                OverdriveTicksLeft = OverdriveDurationTicks;
                ReportBladeRaysBoost(1.10f, 20);
                KeepRiftAfterimages(16);
                KeepCombatProtection(fullImmuneTicks: 14, contactImmuneTicks: 14);
                GodsplitterAfterglowSystem.EmitDimensionalShockwave(Player.MountedCenter, Vector2.UnitY, 0f, 20f, 165f, isCyan: false, maxAge: 20);
                GodsplitterAfterglowSystem.EmitDimensionalShockwave(Player.MountedCenter, Vector2.UnitX, 0f, 16f, 138f, isCyan: true, maxAge: 18);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.22f, Volume = 0.98f }, Player.MountedCenter);
                    EffectDrawing.SpawnGodsplitterBurst(Player.MountedCenter, 30, 6f, 24f);
                    EffectDrawing.SpawnParallaxNeedleWave(Player.MountedCenter, 28, 12f, 52f, new Color(255, 38, 214), new Color(250, 244, 255), 0.88f, 7, 18, 1.42f);
                    CombatText.NewText(Player.Hitbox, new Color(42, 236, 255), "✦ COSMILITE OVERDRIVE (6s) ✦", dramatic: true);
                }
                break;

            case SkillGodsplitterSever:
                {
                    Vector2 cursorW = Main.MouseWorld;
                    NPC? nearCursor = CombatTargetingHelper.FindBossOrHighestHpTarget(cursorW, 300f);
                    Vector2 severCenter = nearCursor != null ? nearCursor.Center : cursorW;
                    Vector2 dirToTgt = (severCenter - Player.MountedCenter).SafeNormalize(aim);
                    Projectile.NewProjectile(
                        src,
                        severCenter,
                        dirToTgt,
                        ModContent.ProjectileType<GodsplitterSkillHoldout>(),
                        dmg,
                        kb * 1.6f,
                        Player.whoAmI,
                        ai0: GodsplitterSkillHoldout.ModeGodsplitterSever,
                        ai1: held.type,
                        ai2: nearCursor != null ? nearCursor.whoAmI : -1
                    );
                }
                break;
        }

        return true;
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_fullImmuneTicks > 0 || _contactImmuneTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (_fullImmuneTicks > 0)
            return false;
        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (_fullImmuneTicks > 0)
            return true;
        return base.FreeDodge(info);
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (IsRiftDashForm)
        {
            foreach (PlayerDrawLayer layer in PlayerDrawLayerLoader.Layers)
                layer.Hide();
        }
    }

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (IsRiftDashForm)
        {
            r = 0f; g = 0f; b = 0f; a = 0f;
        }
    }

    public override void ResetEffects()
    {
        for (int i = 0; i < 4; i++)
            if (_skillCds[i] > 0) _skillCds[i]--;

        if (OverdriveTicksLeft > 0) OverdriveTicksLeft--;
        if (_bladeRaysTicks > 0)
        {
            _bladeRaysTicks--;
            if (_bladeRaysTicks == 0) _bladeRaysPower = 0f;
        }
        if (_laserCrossCooldown > 0) _laserCrossCooldown--;
        if (_fullImmuneTicks > 0) _fullImmuneTicks--;
        if (_contactImmuneTicks > 0) _contactImmuneTicks--;
        if (_activePoseTicks > 0) _activePoseTicks--;
        if (_riftFormTicks > 0) _riftFormTicks--;
        if (_shadowTicks > 0) _shadowTicks--;
        if (LastComboExitTicks > 0) LastComboExitTicks--;
        if (BladeHitFlashTicks > 0)
        {
            BladeHitFlashTicks--;
            if (BladeHitFlashTicks == 0) BladeHitFlashPower = 0f;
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
        if ((_shadowTicks > 0 || IsOverdriveActive) && !IsRiftDashForm)
        {
            Player.armorEffectDrawShadow = true;
            Player.armorEffectDrawShadowEOCShield = true;
        }

        int itemType = ModContent.ItemType<AetherialGodsplitter>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;
        if (!holding)
        {
            SkillWheel.Close();
            return;
        }

        // Общие хоткеи Weapon Skill 1..4 + радиальное колесо при удержании ПКМ!
        if (Player.whoAmI == Main.myPlayer && !Player.CCed)
        {
            int pressedHotkey = WeaponSkillKeybindSystem.GetJustPressedSlot(maxSlots: 4);
            if (pressedHotkey >= 0)
            {
                SkillWheel.Close();
                TryCastSkill(pressedHotkey);
            }

            bool wheelAllowed = Player.ownedProjectileCounts[ModContent.ProjectileType<GodsplitterSkillHoldout>()] == 0;
            if (SkillWheel.Update(Player, wheelAllowed, slotCount: 4, out int confirmedSlot))
                TryCastSkill(confirmedSlot);
        }

        // Живой свет и деликатные космилитовые частицы с обоих клинков (и усиленные в режиме Twin Segment Whip!)
        if (!Main.dedServ)
        {
            if (IsRiftDashForm)
            {
                GodsplitterAfterglowSystem.RecordRiftFormNode(Player.MountedCenter, Player.velocity);
            }
            else
            {
                Vector2 mGem = GetMainGuardGemWorld();
                Vector2 oGem = GetOffhandGuardGemWorld();
                Vector2 mMid = GetMainBladeMidWorld();
                Vector2 oMid = GetOffhandBladeMidWorld();
                Lighting.AddLight(mMid, new Vector3(0.95f, 0.22f, 0.86f) * (IsOverdriveActive ? 1.28f : 0.66f));
                Lighting.AddLight(oMid, new Vector3(0.22f, 0.86f, 1.02f) * (IsOverdriveActive ? 1.28f : 0.66f));

                if (IsOverdriveActive)
                {
                    for (int k = 0; k < 2; k++)
                    {
                        bool isCyan = k == 1;
                        Vector2 spawnPt = Vector2.Lerp(isCyan ? oGem : mGem, isCyan ? oMid : mMid, Main.rand.NextFloat(0.1f, 1.35f)) + Main.rand.NextVector2Circular(12f, 12f);
                        Vector2 vel = Main.rand.NextVector2Circular(3.8f, 3.8f) + new Vector2(0f, -1.6f) + Player.velocity * 0.30f;
                        ParticleSystemStyle st = ((Main.GameUpdateCount + k) % 3 == 0)
                            ? EffectDrawing.GodsplitterRiftNeedleParticle
                            : (isCyan ? EffectDrawing.GodsplitterCyanShardParticle : EffectDrawing.GodsplitterMagentaShardParticle);
                        ParticleSystem.Spawn(st, spawnPt, vel, Main.rand.NextFloat(0.70f, 1.38f), Main.rand.Next(14, 24));
                    }
                }
                else if (Main.GameUpdateCount % (HasActivePose ? 3 : 6) == 0)
                {
                    bool cyan = (Main.GameUpdateCount / 3) % 2 == 0;
                    Vector2 basePt = cyan ? oMid : mMid;
                    ParticleSystem.Spawn(
                        cyan ? EffectDrawing.GodsplitterCyanShardParticle : EffectDrawing.GodsplitterMagentaShardParticle,
                        basePt + Main.rand.NextVector2Circular(14f, 14f),
                        new Vector2(Main.rand.NextFloat(-1.1f, 1.1f), Main.rand.NextFloat(-2.0f, -0.35f)) + Player.velocity * 0.22f,
                        Main.rand.NextFloat(0.45f, 0.88f), Main.rand.Next(14, 24)
                    );
                }
            }
        }

        bool busy = Player.ownedProjectileCounts[ModContent.ProjectileType<GodsplitterComboHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<GodsplitterSkillHoldout>()] > 0;
        if (!busy)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.5f) * 0.022f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (0.42f + breath) * Player.direction);
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.68f - breath) * Player.direction);
        }
    }

    public override void UpdateDead()
    {
        Array.Clear(_skillCds, 0, _skillCds.Length);
        OverdriveTicksLeft = 0;
        _bladeRaysTicks = 0;
        _bladeRaysPower = 0f;
        RealitySeverHits = 0;
        _laserCrossCooldown = 0;
        _fullImmuneTicks = 0;
        _contactImmuneTicks = 0;
        _activePoseTicks = 0;
        _riftFormTicks = 0;
        _shadowTicks = 0;
        LastComboExitTicks = 0;
        BladeHitFlashTicks = 0;
        BladeHitFlashPower = 0f;
        SkillWheel.Close();
        Array.Clear(Afterimages, 0, Afterimages.Length);
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// Рисует ОБА парных космилитовых меча Aetherial Godsplitter (левый циановый + правый маджентовый)
/// строго в слое Between(Torso, ArmOverItem). В режиме Twin Segment Whip оба клинка визуально
/// размыкаются на 5 парящих сегментов, связанных неоновой космилитовой дугой!
/// </summary>
public sealed class AetherialGodsplitterDrawLayer : PlayerDrawLayer
{
    private static readonly Color DogMagenta = new(255, 38, 214);
    private static readonly Color DogCyan = new(42, 236, 255);
    private static readonly Color HotCore = new(250, 244, 255);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<AetherialGodsplitter>())
            return false;
        return !p.GetModPlayer<AetherialGodsplitterPlayer>().IsRiftDashForm;
    }

    private static void AddBladeToCache(
        ref PlayerDrawSet drawInfo,
        Texture2D tex,
        Texture2D glowTex,
        Vector2 handWorld,
        float drawRot,
        bool flip,
        float scale,
        Vector2 grip,
        Color primaryGlow,
        Color secondaryGlow,
        float glowBoost,
        bool isOverdrive,
        float timeSeed)
    {
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 orig = new Vector2(grip.X, flip ? (tex.Height - grip.Y) : grip.Y);
        Vector2 scrPos = handWorld - Main.screenPosition;
        float t = Main.GlobalTimeWrappedHourly;
        float pulse = 0.90f + 0.14f * MathF.Sin(t * (isOverdrive ? 12f : 4.2f) + timeSeed);

        if (isOverdrive)
        {
            for (int r = 0; r < 2; r++)
            {
                float offA = t * 7.5f + r * MathHelper.Pi + timeSeed;
                Vector2 haloOff = offA.ToRotationVector2() * 2.8f;
                drawInfo.DrawDataCache.Add(new DrawData(glowTex, scrPos + haloOff, null, EffectDrawing.Emission(r == 0 ? primaryGlow : secondaryGlow, 1.65f * pulse), drawRot, orig, scale * 1.07f, fx, 0));
            }
            drawInfo.DrawDataCache.Add(new DrawData(tex, scrPos, null, Color.Lerp(drawInfo.colorArmorBody, Color.White, 0.35f), drawRot, orig, scale, fx, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, scrPos, null, EffectDrawing.Emission(primaryGlow, (2.85f + glowBoost) * pulse), drawRot, orig, scale, fx, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, scrPos, null, EffectDrawing.Emission(HotCore, (1.45f + glowBoost * 0.55f) * pulse), drawRot, orig, scale, fx, 0));
            return;
        }

        drawInfo.DrawDataCache.Add(new DrawData(tex, scrPos, null, drawInfo.colorArmorBody, drawRot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, scrPos, null, EffectDrawing.Emission(primaryGlow, (1.78f + glowBoost) * pulse), drawRot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, scrPos, null, EffectDrawing.Emission(secondaryGlow, (0.58f + glowBoost * 0.45f) * pulse), drawRot, orig, scale, fx, 0));
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var gp = p.GetModPlayer<AetherialGodsplitterPlayer>();
        int itemType = ModContent.ItemType<AetherialGodsplitter>();

        Texture2D mainTex = TextureAssets.Item[itemType].Value;
        Texture2D mainGlow = EffectDrawing.Texture(AetherialGodsplitter.MainGlowPath).Value;
        Texture2D offTex = EffectDrawing.Texture(AetherialGodsplitter.OffhandAssetPath).Value;
        Texture2D offGlow = EffectDrawing.Texture(AetherialGodsplitter.OffhandGlowPath).Value;

        // 1. Afterimage обоих клинков
        for (int i = 0; i < AetherialGodsplitterPlayer.AfterimageCap; i++)
        {
            ref readonly var ai = ref gp.Afterimages[i];
            if (!ai.Active) continue;
            float fade = 1f - Math.Clamp(ai.Age / (float)ai.MaxAge, 0f, 1f);
            float f2 = fade * fade;
            Texture2D tAi = ai.IsOffhand ? offTex : mainTex;
            Texture2D gAi = ai.IsOffhand ? offGlow : mainGlow;
            Vector2 gPt = ai.IsOffhand ? AetherialGodsplitter.OffhandGrip : AetherialGodsplitter.MainGrip;
            Vector2 aiOrig = new Vector2(gPt.X, ai.Flip ? (tAi.Height - gPt.Y) : gPt.Y);
            SpriteEffects aiFx = ai.Flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 aiPos = ai.HandWorld - Main.screenPosition;
            Color tint = ai.IsOffhand ? DogCyan : DogMagenta;

            drawInfo.DrawDataCache.Add(new DrawData(tAi, aiPos, null, tint * (0.50f * f2), ai.Rot, aiOrig, ai.Scale, aiFx, 0));
            drawInfo.DrawDataCache.Add(new DrawData(gAi, aiPos, null, EffectDrawing.Emission(tint, 1.55f * f2), ai.Rot, aiOrig, ai.Scale, aiFx, 0));
        }

        gp.GetCurrentDualPoses(
            out Vector2 mainHand, out float mainRot, out bool mainFlip,
            out Vector2 offHand, out float offRot, out bool offFlip,
            out float scale
        );

        float boost = gp.BladeHitFlash01 * 1.45f + gp.BladeRaysBoost01 * 0.75f + (gp.IsOverdriveActive ? 0.85f : 0f);
        bool whip = gp.IsOverdriveActive;

        // 2. Сначала левый (оффхэнд) Циановый клинок (чуть позади)
        AddBladeToCache(ref drawInfo, offTex, offGlow, offHand, offRot, offFlip, scale, AetherialGodsplitter.OffhandGrip, DogCyan, DogMagenta, boost, whip, 2.7f);

        // 3. Поверх него правый (основной) Маджентовый клинок
        AddBladeToCache(ref drawInfo, mainTex, mainGlow, mainHand, mainRot, mainFlip, scale, AetherialGodsplitter.MainGrip, DogMagenta, DogCyan, boost, whip, 0.0f);
    }
}

/// <summary>
/// HUD Aetherial Godsplitter (ModifyInterfaceLayers):
/// - Индикатор пассивки Reality Sever (X/5 до Лазерного Креста DoG +30 маны);
/// - Сжигающаяся полоса Twin Segment Whip (6.0с);
/// - Компактная строка КД 4 навыков + общее радиальное колесо навыков при удержании ПКМ!
/// </summary>
public sealed class AetherialGodsplitterHudOverlay : ModSystem
{
    private static readonly Color VoidIndigo = new(8, 5, 28);
    private static readonly Color DogMagenta = new(255, 42, 214);
    private static readonly Color DogCyan = new(42, 236, 255);
    private static readonly Color CosmiliteViol = new(136, 74, 255);
    private static readonly Color HotCore = new(250, 244, 255);
    private static readonly Color MutedGray = new(148, 146, 174);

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
            "helluvia01: Aetherial Godsplitter HUD & Skill Wheel",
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
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<AetherialGodsplitter>())
            return;

        var gp = p.GetModPlayer<AetherialGodsplitterPlayer>();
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
        if (gp.IsOverdriveActive)
        {
            float rem = gp.OverdriveFraction;
            const float barW = 108f;
            Vector2 barWorld = p.Bottom + new Vector2(0f, nextY);
            EffectDrawing.DrawMeleeChargeBar(
                sb, barWorld, rem, widthPx: barW,
                darkColor: VoidIndigo,
                fillColor: Color.Lerp(DogMagenta, DogCyan, 0.5f + 0.5f * MathF.Sin(time * 14f)),
                coreColor: HotCore
            );
            Vector2 edgeScr = (barWorld + new Vector2(-barW * 0.5f + barW * rem, 0f)) - Main.screenPosition;
            EffectDrawing.DrawSharpCrossFlare(edgeScr, time * 5f, 0.18f, 30f, 5f, VoidIndigo, DogCyan, HotCore, 0.94f, 0.85f);

            string wTxt = $"✦ COSMILITE OVERDRIVE {gp.OverdriveTicksLeft / 60f:0.0}s • SEVER {gp.RealitySeverHits}/5 ✦";
            Vector2 wOrig = font.MeasureString(wTxt) * 0.5f;
            Vector2 wPos = p.Bottom + new Vector2(0f, nextY + 14f) - Main.screenPosition;
            sb.DrawString(font, wTxt, wPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, wOrig, 0.55f, SpriteEffects.None, 0f);
            sb.DrawString(font, wTxt, wPos, DogCyan, 0f, wOrig, 0.55f, SpriteEffects.None, 0f);
            nextY += 28f;
        }
        else if (gp.RealitySeverHits > 0)
        {
            string sTxt = $"REALITY SEVER {gp.RealitySeverHits}/5";
            Vector2 sOrig = font.MeasureString(sTxt) * 0.5f;
            Vector2 sPos = p.Bottom + new Vector2(0f, nextY + 6f) - Main.screenPosition;
            sb.DrawString(font, sTxt, sPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, sOrig, 0.52f, SpriteEffects.None, 0f);
            sb.DrawString(font, sTxt, sPos, gp.RealitySeverHits >= 4 ? DogCyan : DogMagenta, 0f, sOrig, 0.52f, SpriteEffects.None, 0f);
            nextY += 18f;
        }

        bool anyCd = false;
        for (int i = 0; i < 4 && !anyCd; i++)
            if (gp.GetSkillCooldown(i) > 0) anyCd = true;

        if (anyCd)
        {
            string[] tags = new string[] { "RIFT", "DSP", "OVER", "SEVER" };
            string cdLine = "";
            for (int i = 0; i < 4; i++)
            {
                int cd = gp.GetSkillCooldown(i);
                string kLbl = WeaponSkillKeybindSystem.GetSlotKeyLabel(i);
                if (i > 0) cdLine += "  ";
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

        // Радиальное колесо 4 навыков (открывается ТОЛЬКО удержанием ПКМ -> каст при отпускании!)
        if (gp.SkillWheel.IsOpen)
        {
            WeaponSkillSlotDescriptor[] descriptors = new WeaponSkillSlotDescriptor[]
            {
                new("Rift-Walk", "Hover 1.5s -> LMB -> 650px", 110, gp.GetSkillCooldown(0), AetherialGodsplitterPlayer.SkillCooldownTicks[0], p.statMana >= 110, DogMagenta),
                new("DSP Devourer", "10s DoG + Laser Grid", 200, gp.GetSkillCooldown(1), AetherialGodsplitterPlayer.SkillCooldownTicks[1], p.statMana >= 200, DogCyan),
                new("Cosmilite Overdrive", "6s Glow Surge +45%", 150, gp.GetSkillCooldown(2), AetherialGodsplitterPlayer.SkillCooldownTicks[2], p.statMana >= 150, CosmiliteViol),
                new("Godsplitter Sever", "Portal Slash + DSP", 180, gp.GetSkillCooldown(3), AetherialGodsplitterPlayer.SkillCooldownTicks[3], p.statMana >= 180, new Color(255, 118, 245))
            };
            gp.SkillWheel.Draw(sb, descriptors, VoidIndigo, DogMagenta, HotCore);
        }
    }
}

/// <summary>
/// Aetherial Godsplitter — Тир 8 #3 (Post-Devourer of Gods, DamageClass.Melee).
/// Парные космилитовые мечи Пожирателя Богов (Маджента + Циан) с пространственными глитч-шлейфами,
/// размыканием сегментов, лазерными решётками DoG и общим колесом навыков (ПКМ-удержание -> отпускание).
/// </summary>
public sealed class AetherialGodsplitter : CustomMeleeWeapon
{
    public const string MainAssetPath = "helluvia01/Content/Assets/AetherialGodsplitter/AetherialGodsplitter";
    public const string MainGlowPath = "helluvia01/Content/Assets/AetherialGodsplitter/AetherialGodsplitter_Glow";
    public const string OffhandAssetPath = "helluvia01/Content/Assets/AetherialGodsplitter/AetherialGodsplitterOffhand";
    public const string OffhandGlowPath = "helluvia01/Content/Assets/AetherialGodsplitter/AetherialGodsplitterOffhand_Glow";

    public static readonly Vector2 MainGrip = new(69.0f, 191.0f);
    public static readonly Vector2 OffhandGrip = new(70.0f, 191.0f);
    public static readonly Vector2 MainCoreUv = new(0.419f, 0.600f);
    public static readonly Vector2 OffhandCoreUv = new(0.421f, 0.600f);
    public const float MainTipAngle = -0.7361f;
    public const float OffhandTipAngle = -0.7371f;

    public static float ComputeBladeDrawRot(float bladeWorldAngle, bool flipVertically, bool isOffhand)
    {
        float tip = isOffhand ? OffhandTipAngle : MainTipAngle;
        return bladeWorldAngle + (flipVertically ? tip : -tip);
    }

    private static readonly Color DogMagenta = new(255, 38, 214);
    private static readonly Color DogCyan = new(42, 236, 255);
    private static readonly Color HotCore = new(250, 244, 255);

    protected override DamageClass DefaultDamageType => DamageClass.Melee;
    protected override int SwingType => ModContent.ProjectileType<GodsplitterComboHoldout>();

    public override string Texture => MainAssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = MainAssetPath,
        BladeGlowTexture = MainGlowPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: DogMagenta,
            SecondaryColor: DogCyan,
            Intensity: 2.90f,
            Spread: 0.42f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.50f,
            CoreOpacity: 1.55f,
            PulseSpeed: 6.2f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.95f, 0.28f, 0.92f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 46),
        Damage = 427,
        Crit = 24,
        Knockback = 7.4f,
        UseTicks = 13,
        AutoReuse = true,

        Grip = new Vector2(69.0f, 191.0f),
        TipAngle = MainTipAngle,
        Length = 253f,
        Scale = 0.41f,
        HitBox = 42f,

        BladeLight = new Vector3(0.95f, 0.28f, 0.92f),
        SheenColor = DogMagenta,
        SwingSound = SoundID.Item71 with { Pitch = 0.16f, PitchVariance = 0.14f, Volume = 0.92f },

        IdleStance = null, // Рисуется в AetherialGodsplitterDrawLayer (оба меча одновременно!)

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: DogMagenta,
            DarkColor: new Color(8, 5, 28),
            HighlightColor: HotCore,
            AuraColor: DogCyan,
            OutlineColor: new Color(4, 2, 16),
            WaveSpeed: 5.8f,
            BobAmplitude: 0.68f,
            EmberCount: 20,
            ShowDivider: true,
            DividerWidth: 620f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Devourer of Gods Dual Cosmilite Blades — Melee • Tier 8", DogMagenta),

                TooltipEntry.Ability("LMB — 4-Step Dual-Blade Dimensional Combo & Reality Sever", HotCore),
                TooltipEntry.Text("Alternating [c/FF26D6:Magenta] & [c/2AECFF:Cyan] chromatic glitch slashes -> simultaneous Twin X-Rend -> 360° Cosmilite Finisher.\nEvery 5th LMB hit (and the 4th Finisher) carves a detonating [c/2AECFF:DoG Laser Cross] on the foe & restores [c/FAF4FF:+30 Mana]!"),

                TooltipEntry.Ability("RMB (Hold -> Release) or Global [Weapon Skill 1–4] Hotkeys", DogCyan),
                TooltipEntry.Bullet("[c/FF26D6:1. Dimensional Rift-Walk (9s • 110 MP):] Portals behind the boss & hovers blades-back for 1.5s; [c/FAF4FF:LMB] launches a massive cleaving dash toward cursor -> end portal warps >=650px from boss (+0.25s i-frames)!"),
                TooltipEntry.Bullet("[c/2AECFF:2. DSP Devourer (50s • 200 MP):] Unleashes the iconic 10s DoG DSP assault: full-screen laser grids & a summoned Devourer of Gods whose jaws devour enemy projectiles!"),
                TooltipEntry.Bullet("[c/884AFF:3. Cosmilite Overdrive (16s • 150 MP):] Ignites both blades with blazing cosmic rays & particle streams for 6s (+45% reach, +25% speed & extra rift seams!)."),
                TooltipEntry.Bullet("[c/FF76F5:4. Godsplitter Sever (20s • 180 MP):] Opens a DoG Portal behind cursor/boss (300px boss priority), unleashes a giant razor cleave + full-screen DSP Laser Grid -> returns to start/safety (+0.25s i-frames)!"),

                TooltipEntry.Quote(
                    "«Two edges of the same devoured cosmos—one splits space, the other erases what remains.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<GodsplitterSkillHoldout>()] > 0)
            return false;

        // ПКМ открывает только общее радиальное колесо навыков (удержание -> отпускание!)
        if (player.altFunctionUse == 2)
            return false;

        var gp = player.GetModPlayer<AetherialGodsplitterPlayer>();
        if (gp.SkillWheel.IsOpen)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<GodsplitterComboHoldout>()] > 0)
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

        var gp = player.GetModPlayer<AetherialGodsplitterPlayer>();
        var comboPlayer = player.GetModPlayer<MeleeComboPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        int baseDur = Math.Max(9, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(Type, comboCount: 4, durationTicks: baseDur, comboWindowTicks: 54);
        float whipSpeed = gp.IsOverdriveActive ? 0.78f : 1.0f; // +25% темп в Twin Segment Whip!
        float tempo = step switch
        {
            0 => 0.84f,
            1 => 0.84f,
            2 => 0.96f, // Twin Criss-Cross X-Rend (2 тика)
            _ => 1.18f  // Cosmilite Dual-360° Finisher (2 тика + DoG Laser Cross!)
        };
        int dur = Math.Max(8, (int)MathF.Round(baseDur * tempo * whipSpeed));

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<GodsplitterComboHoldout>(),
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
            .AddIngredient(ItemID.LunarBar, 20)
            .AddIngredient(ItemID.FragmentNebula, 12)
            .AddIngredient(ItemID.FragmentStardust, 12);

        int calBar = MeleeCrossMod.CalamityItem("CosmiliteBar", "NightmareFuel");
        int thorMat = MeleeCrossMod.ThoriumItem("CelestialFragment", "WhiteDwarfFragment");
        int crossMat = calBar > 0 ? calBar : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 12, ItemID.FragmentVortex, 10);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}
