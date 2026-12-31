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
/// Управляет двусторонней призрачной глефой Poltergeist Severance (Post-Polterghast · Тир 8 #4 · Melee):
/// - Две переключаемые фазы: Ectoplasm Cyan (+20% дальность, +12 DEF, 10% DR) <-> Bloodrage Crimson (+22% скорость, +20% урон);
/// - Заряды душ (`SoulCharges` 0..10), усиливающие подрыв Призрачного Двойника и Wraith Cyclone;
/// - Общее колесо навыков (удержание ПКМ -> отпускание) + глобальные бинды `Weapon Skill 1–4`:
///   1. Phantom Twin (11с • 110 MP): призывает призрачного двойника на 5с на противоположной стороне босса,
///      зеркально повторяющего все удары глефой; повторное нажатие подрывает двойника с отхилом +35 HP!
///   2. Spectral Chain-Reap (12с • 120 MP): неуязвимый `Arc-Weave` вращающийся рывок на 600px, опутывающий врагов
///      призрачными цепями душ и выпускающий 4 самонаводящихся духа;
///   3. Phase Shift (7с • 80 MP): мгновенная смена фазы с 420px спектральной волной, уничтожением снарядов (260px),
///      0.35с неуязвимости и +3 заряда душ;
///   4. Wraith Cyclone (20с • 180 MP): неуязвимый `Arc-Weave` к боссу -> 1.15с вихрь двусторонней глефы (540px)
///      со шквалом духов -> финальный взрыв -> безопасный анти-клип телепорт >=550px (+0.25с неуязвимости)!
/// </summary>
public sealed class PoltergeistSeverancePlayer : ModPlayer
{
    public const int SkillPhantomTwin = 0;       // КД 11с, 110 маны (повторное нажатие при активном двойнике — бесплатный подрыв!)
    public const int SkillSpectralChainReap = 1; // КД 12с, 120 маны
    public const int SkillPhaseShift = 2;        // КД 7с, 80 маны
    public const int SkillWraithCyclone = 3;     // КД 20с, 180 маны

    public static readonly int[] SkillCooldownTicks = new int[] { 11 * 60, 12 * 60, 7 * 60, 20 * 60 };
    public static readonly int[] SkillManaCosts = new int[] { 110, 120, 80, 180 };

    public const int MaxSoulCharges = 10;

    public readonly WeaponSkillWheelController SkillWheel = new();
    private readonly int[] _skillCds = new int[4];

    // Фазы и заряды душ
    public bool IsBloodragePhase { get; private set; }
    public float Phase01 => IsBloodragePhase ? 1.0f : 0.0f;
    public int SoulCharges { get; private set; }
    public int PhaseEmpowerTicks { get; private set; }

    // Привязанный призрачный двойник (Phantom Twin)
    public int ActiveTwinProjIdx { get; private set; } = -1;

    // Живая поза двусторонней глефы (центр вращения ровно в кисти!)
    private int _activePoseTicks;
    private float _activeArmRot;
    private float _activeBladeAngle;
    private bool _activeFlip;
    private float _activeExtendPx;
    public float GlaiveScale { get; private set; } = 0.56f;

    // Форма Живого Призрака в неуязвимых рывках
    private int _wraithFormTicks;
    private Vector2 _wraithFormDir = Vector2.UnitX;

    // Защитные окна
    private int _fullImmuneTicks;
    private int _contactImmuneTicks;

    // Плавное перетекание круговых вращений комбо
    public float LastComboExitAngle { get; private set; }
    public int LastComboExitTicks { get; private set; }

    // Afterimages глефы
    public struct GlaiveAfterimage
    {
        public bool Active;
        public Vector2 HandWorld;
        public float Rot;
        public bool Flip;
        public float Scale;
        public float Phase01;
        public int Age;
        public int MaxAge;
    }

    public const int AfterimageCap = 14;
    public readonly GlaiveAfterimage[] Afterimages = new GlaiveAfterimage[AfterimageCap];
    private int _afterimageCur;
    private int _shadowTicks;

    public int BladeHitFlashTicks { get; private set; }
    public float BladeHitFlashPower { get; private set; }
    private int _bladeRaysTicks;
    private float _bladeRaysPower;

    public bool HasActivePose => _activePoseTicks > 0;
    public bool IsWraithDashForm => _wraithFormTicks > 0;
    public float BladeHitFlash01 => Math.Clamp(BladeHitFlashTicks / 12f, 0f, 1f) * BladeHitFlashPower;
    public float BladeRaysBoost01 => Math.Clamp(_bladeRaysTicks / 12f, 0f, 1f) * _bladeRaysPower;

    public bool HasActiveTwin
    {
        get
        {
            if (ActiveTwinProjIdx < 0 || ActiveTwinProjIdx >= Main.maxProjectiles)
                return false;
            Projectile p = Main.projectile[ActiveTwinProjIdx];
            return p.active && p.owner == Player.whoAmI && p.type == ModContent.ProjectileType<PoltergeistPhantomTwin>();
        }
    }

    public bool CanRelocateActiveTwin
    {
        get
        {
            if (!HasActiveTwin)
                return false;
            Projectile p = Main.projectile[ActiveTwinProjIdx];
            return p.ModProjectile is PoltergeistPhantomTwin twin && twin.CanRelocate;
        }
    }

    public int GetSkillCooldown(int slot) => (slot >= 0 && slot < 4) ? _skillCds[slot] : 0;

    public void AddSoulCharges(int amount) =>
        SoulCharges = Math.Clamp(SoulCharges + amount, 0, MaxSoulCharges);

    public int ConsumeAllSoulCharges()
    {
        int c = SoulCharges;
        SoulCharges = 0;
        return c;
    }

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

    public void KeepWraithAfterimages(int ticks = 6) =>
        _shadowTicks = Math.Max(_shadowTicks, ticks);

    public void KeepWraithDashForm(Vector2 moveDir, int ticks = 3)
    {
        _wraithFormTicks = Math.Max(_wraithFormTicks, ticks);
        if (moveDir.LengthSquared() > 0.04f)
            _wraithFormDir = Vector2.Normalize(moveDir);
        PoltergeistAfterglowSystem.RecordWraithFormNode(Player.MountedCenter, _wraithFormDir, Phase01);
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

    public void ReportActivePose(float armRot, float bladeWorldAngle, bool flipVertically, float scale = 0.58f, float extendPx = 0f)
    {
        _activePoseTicks = 2;
        _activeArmRot = armRot;
        _activeBladeAngle = bladeWorldAngle;
        _activeFlip = flipVertically;
        GlaiveScale = scale;
        _activeExtendPx = extendPx;
    }

    public void GetCurrentGlaivePose(out Vector2 handWorld, out float drawRot, out bool flipVertically, out float scale)
    {
        if (HasActivePose)
        {
            flipVertically = _activeFlip;
            scale = GlaiveScale;
            drawRot = PoltergeistSeverance.ComputeGlaiveDrawRot(_activeBladeAngle, flipVertically);
            handWorld = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, _activeArmRot)
                + _activeBladeAngle.ToRotationVector2() * _activeExtendPx;
            return;
        }

        float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.2f) * 0.024f;
        int dir = Player.direction;
        flipVertically = dir < 0;
        scale = 0.56f;
        float armRot = (-0.52f + breath) * dir;
        float bladeAng = (dir > 0 ? -0.48f : (MathHelper.Pi + 0.48f)) + breath * dir;
        drawRot = PoltergeistSeverance.ComputeGlaiveDrawRot(bladeAng, flipVertically);
        handWorld = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, armRot);
    }

    private Vector2 GlaiveLocalToWorld(float localDx, float localDy)
    {
        GetCurrentGlaivePose(out Vector2 hand, out float drawRot, out bool flip, out float scale);
        float dx = localDx * scale;
        float dy = localDy * scale * (flip ? -1f : 1f);
        float c = MathF.Cos(drawRot);
        float s = MathF.Sin(drawRot);
        return hand + new Vector2(dx * c - dy * s, dx * s + dy * c);
    }

    public Vector2 GetTopBladeMidWorld() => GlaiveLocalToWorld(70.6f, -65.7f);
    public Vector2 GetBottomBladeMidWorld() => GlaiveLocalToWorld(-71.7f, 64.6f);

    public void RecordGlaiveAfterimage(Vector2 handWorld, float drawRot, bool flip, float scale, int maxAge = 10)
    {
        Afterimages[_afterimageCur] = new GlaiveAfterimage
        {
            Active = true,
            HandWorld = handWorld,
            Rot = drawRot,
            Flip = flip,
            Scale = scale,
            Phase01 = Phase01,
            Age = 0,
            MaxAge = Math.Max(5, maxAge)
        };
        _afterimageCur = (_afterimageCur + 1) % AfterimageCap;
    }

    /// <summary>
    /// Уведомляет активного Призрачного Двойника о взмахе ЛКМ, чтобы он мгновенно отзеркалил атаку!
    /// </summary>
    public void NotifyTwinMirrorSwing(int comboStep, float reachPx, float phase01, int durationTicks)
    {
        if (!HasActiveTwin)
            return;
        Projectile p = Main.projectile[ActiveTwinProjIdx];
        if (p.ModProjectile is PoltergeistPhantomTwin twin)
            twin.TriggerMirrorSlash(comboStep, reachPx, phase01, durationTicks);
    }

    public bool TryCastSkill(int slot)
    {
        if (slot < 0 || slot >= 4 || Player.whoAmI != Main.myPlayer)
            return false;

        // Повторное нажатие Skill 1 (Phantom Twin) при активном фантоме:
        // 1-е повторное нажатие -> 1 раз БЕСПЛАТНО переносит точку привязки фантома к курсору БЕЗ продления времени!
        // 2-е повторное нажатие -> взрывает фантома с отхилом +35 HP!
        if (slot == SkillPhantomTwin && HasActiveTwin)
        {
            Projectile tp = Main.projectile[ActiveTwinProjIdx];
            if (tp.ModProjectile is PoltergeistPhantomTwin twin)
            {
                if (twin.CanRelocate)
                {
                    Vector2 newAnchor = Main.MouseWorld;
                    twin.RelocateTo(newAnchor);
                    return true;
                }
                twin.DetonateNow();
            }
            ActiveTwinProjIdx = -1;
            return true;
        }

        if (_skillCds[slot] > 0)
            return false;
        if (Player.ownedProjectileCounts[ModContent.ProjectileType<PoltergeistSkillHoldout>()] > 0)
            return false;

        int manaCost = SkillManaCosts[slot];
        if (!Player.CheckMana(manaCost, pay: true))
        {
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.45f, Volume = 0.8f }, Player.MountedCenter);
                CombatText.NewText(Player.Hitbox, new Color(36, 240, 255), $"Need {manaCost} Mana!");
            }
            return false;
        }

        // Сбрасываем текущее ЛКМ-комбо ради мгновенного каста
        int comboT = ModContent.ProjectileType<PoltergeistComboHoldout>();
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
            case SkillPhantomTwin:
                {
                    // Привязываем фантома СТРОГО к точке курсора!
                    Vector2 cursorAnchor = Main.MouseWorld;
                    int idx = Projectile.NewProjectile(src, cursorAnchor, Vector2.Zero, ModContent.ProjectileType<PoltergeistPhantomTwin>(), dmg, kb, Player.whoAmI, ai0: Phase01);
                    ActiveTwinProjIdx = idx;
                    ReportBladeRaysBoost(0.95f, 16);
                    PoltergeistAfterglowSystem.EmitSoulChain(Player.MountedCenter, cursorAnchor, Phase01, 24);
                    PoltergeistAfterglowSystem.EmitSpectralWave(cursorAnchor, Vector2.UnitY, 0f, 22f, 155f, Phase01, 20);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.30f, Volume = 0.96f }, cursorAnchor);
                        EffectDrawing.SpawnPoltergeistBurst(cursorAnchor, Phase01, 24, 5f, 19f);
                        CombatText.NewText(Player.Hitbox, IsBloodragePhase ? new Color(255, 42, 86) : new Color(36, 240, 255), "✦ PHANTOM TWIN (5s • Recast: 1× Move -> Detonate!) ✦", dramatic: true);
                    }
                }
                break;

            case SkillSpectralChainReap:
                Projectile.NewProjectile(src, Player.MountedCenter, aim, ModContent.ProjectileType<PoltergeistSkillHoldout>(), dmg, kb * 1.4f, Player.whoAmI, ai0: PoltergeistSkillHoldout.ModeSpectralChainReap, ai1: held.type);
                break;

            case SkillPhaseShift:
                ExecutePhaseShiftNova(src, dmg, kb);
                break;

            case SkillWraithCyclone:
                Projectile.NewProjectile(src, Player.MountedCenter, aim, ModContent.ProjectileType<PoltergeistSkillHoldout>(), dmg, kb * 1.6f, Player.whoAmI, ai0: PoltergeistSkillHoldout.ModeWraithCyclone, ai1: held.type);
                break;
        }

        return true;
    }

    private void ExecutePhaseShiftNova(IEntitySource src, int baseDmg, float kb)
    {
        IsBloodragePhase = !IsBloodragePhase;
        PhaseEmpowerTicks = 4 * 60;
        AddSoulCharges(3);
        KeepCombatProtection(fullImmuneTicks: 21, contactImmuneTicks: 21); // 0.35с неуязвимости!
        ReportBladeRaysBoost(1.15f, 22);

        float p01 = Phase01;
        Vector2 c = Player.MountedCenter;

        // 1. Спектральная волна уничтожает вражеские снаряды в радиусе 260px!
        const float clearSq = 260f * 260f;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || !p.hostile || p.damage <= 0)
                continue;
            if (Vector2.DistanceSquared(c, p.Center) <= clearSq)
            {
                Vector2 pp = p.Center;
                p.active = false;
                p.Kill();
                if (!Main.dedServ)
                    EffectDrawing.SpawnPoltergeistBurst(pp, p01, 5, 3f, 10f);
            }
        }

        // 2. Урон спектрального взрыва в радиусе 420px вокруг игрока!
        const float dmgSq = 420f * 420f;
        int novaDmg = Math.Max(1, (int)MathF.Round(baseDmg * 2.85f));
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter || !n.CanBeChasedBy())
                continue;
            Vector2 near = Vector2.Clamp(c, n.Hitbox.TopLeft(), n.Hitbox.BottomRight());
            if (Vector2.DistanceSquared(near, c) <= dmgSq)
            {
                n.SimpleStrikeNPC(novaDmg, n.Center.X >= c.X ? 1 : -1, crit: true, knockBack: kb, damageType: DamageClass.Melee);
                PoltergeistAfterglowSystem.EmitHitImpact(n.Center, (n.Center - c).SafeNormalize(Vector2.UnitX), 0.96f, p01, isCrit: true);
            }
        }

        PoltergeistAfterglowSystem.EmitSlash(c, 420f, 0.2f, 1, 5.95f, 0.1f, 0.45f, p01, 0.94f, 32);
        PoltergeistAfterglowSystem.EmitSpectralWave(c, Vector2.UnitY, 0f, 24f, 240f, p01, 24);
        PoltergeistAfterglowSystem.EmitSpectralWave(c, Vector2.UnitX, 0f, 18f, 185f, 1f - p01, 20);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = IsBloodragePhase ? -0.18f : 0.28f, Volume = 1.0f }, c);
            EffectDrawing.SpawnPoltergeistBurst(c, p01, 30, 6f, 24f);
            Color col = IsBloodragePhase ? new Color(255, 42, 86) : new Color(36, 240, 255);
            EffectDrawing.SpawnParallaxNeedleWave(c, 28, 12f, 52f, col, new Color(242, 252, 255), 0.88f, 7, 18, 1.42f);
            CombatText.NewText(Player.Hitbox, col, IsBloodragePhase ? "✦ BLOODRAGE (+15% DMG • +50% SPD • +30% CTRL • -15% DR • -10% REACH) ✦" : "✦ ECTOPLASM (+18% REACH • +12 DEF • +10% DR) ✦", dramatic: true);
            if (Player.whoAmI == Main.myPlayer)
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(c, Vector2.UnitY, 6.5f, 12f, 9, 1500f));
        }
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
        if (IsWraithDashForm)
        {
            foreach (PlayerDrawLayer layer in PlayerDrawLayerLoader.Layers)
                layer.Hide();
        }
    }

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (IsWraithDashForm)
        {
            r = 0f; g = 0f; b = 0f; a = 0f;
        }
    }

    public override void ResetEffects()
    {
        for (int i = 0; i < 4; i++)
            if (_skillCds[i] > 0) _skillCds[i]--;

        if (PhaseEmpowerTicks > 0) PhaseEmpowerTicks--;
        if (_fullImmuneTicks > 0) _fullImmuneTicks--;
        if (_contactImmuneTicks > 0) _contactImmuneTicks--;
        if (_activePoseTicks > 0) _activePoseTicks--;
        if (_wraithFormTicks > 0) _wraithFormTicks--;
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
        if (Player.HeldItem.type != ModContent.ItemType<PoltergeistSeverance>())
            return;

        if (IsBloodragePhase)
        {
            // Фаза BLOODRAGE (100% красный шлейф): +15% урон, -15% DR, +50% скорость!
            Player.GetDamage(DamageClass.Melee) += 0.15f;
            Player.endurance -= 0.15f;
            Player.moveSpeed += 0.50f;
        }
        else
        {
            // Фаза ECTOPLASM (Циан + Алый): +18% дальность, +12 DEF, +10% DR!
            Player.statDefense += 12;
            Player.endurance += 0.10f;
        }
    }

    public override void PostUpdateRunSpeeds()
    {
        if (Player.HeldItem.type != ModContent.ItemType<PoltergeistSeverance>() || !IsBloodragePhase)
            return;

        // +50% к максимальному темпу бега и +30% к отзывчивости управления (меньше скольжения, быстрее разгон и торможение!)
        Player.maxRunSpeed *= 1.32f;
        Player.runAcceleration *= 1.35f;
        Player.runSlowdown *= 1.50f;

        // Мгновенная смена направления без инерционного «льда» при нажатии противоположной клавиши!
        if ((Player.controlLeft && Player.velocity.X > 1.2f) || (Player.controlRight && Player.velocity.X < -1.2f))
            Player.velocity.X *= 0.84f;
    }

    public override void PostUpdate()
    {
        if ((_shadowTicks > 0 || PhaseEmpowerTicks > 0) && !IsWraithDashForm)
        {
            Player.armorEffectDrawShadow = true;
            Player.armorEffectDrawShadowEOCShield = true;
        }

        int itemType = ModContent.ItemType<PoltergeistSeverance>();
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

            bool wheelAllowed = Player.ownedProjectileCounts[ModContent.ProjectileType<PoltergeistSkillHoldout>()] == 0;
            if (SkillWheel.Update(Player, wheelAllowed, slotCount: 4, out int confirmedSlot))
                TryCastSkill(confirmedSlot);
        }

        if (!Main.dedServ)
        {
            if (IsWraithDashForm)
            {
                PoltergeistAfterglowSystem.RecordWraithFormNode(Player.MountedCenter, Player.velocity, Phase01);
            }
            else
            {
                Vector2 topW = GetTopBladeMidWorld();
                Vector2 botW = GetBottomBladeMidWorld();
                Vector3 lightCol = IsBloodragePhase ? new Vector3(1.0f, 0.24f, 0.36f) : new Vector3(0.20f, 0.90f, 1.0f);
                Lighting.AddLight(topW, lightCol * 0.72f);
                Lighting.AddLight(botW, lightCol * 0.72f);

                if (Main.GameUpdateCount % (HasActivePose ? 2 : 5) == 0)
                {
                    bool topEnd = (Main.GameUpdateCount / 2) % 2 == 0;
                    ParticleSystemStyle st = IsBloodragePhase
                        ? (topEnd ? EffectDrawing.PoltergeistCrimsonEmberParticle : EffectDrawing.PoltergeistSoulNeedleParticle)
                        : (topEnd ? EffectDrawing.PoltergeistCyanEmberParticle : EffectDrawing.PoltergeistCrimsonEmberParticle);
                    ParticleSystem.Spawn(
                        st,
                        (topEnd ? topW : botW) + Main.rand.NextVector2Circular(16f, 16f),
                        new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-2.6f, -0.5f)) + Player.velocity * 0.22f,
                        Main.rand.NextFloat(0.50f, 0.96f), Main.rand.Next(14, 24)
                    );
                }
            }
        }

        bool busy = Player.ownedProjectileCounts[ModContent.ProjectileType<PoltergeistComboHoldout>()] > 0
            || Player.ownedProjectileCounts[ModContent.ProjectileType<PoltergeistSkillHoldout>()] > 0;
        if (!busy)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.2f) * 0.024f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.52f + breath) * Player.direction);
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Quarter, (0.36f - breath) * Player.direction);
        }
    }

    public override void UpdateDead()
    {
        Array.Clear(_skillCds, 0, _skillCds.Length);
        SoulCharges = 0;
        PhaseEmpowerTicks = 0;
        ActiveTwinProjIdx = -1;
        _fullImmuneTicks = 0;
        _contactImmuneTicks = 0;
        _activePoseTicks = 0;
        _wraithFormTicks = 0;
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
/// Рисует двустороннюю призрачную глефу Poltergeist Severance строго в слое Between(Torso, ArmOverItem) + afterimages!
/// </summary>
public sealed class PoltergeistSeveranceDrawLayer : PlayerDrawLayer
{
    private static readonly Color SpectralCyan = new(36, 240, 255);
    private static readonly Color BloodCrimson = new(255, 42, 86);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<PoltergeistSeverance>())
            return false;
        return !p.GetModPlayer<PoltergeistSeverancePlayer>().IsWraithDashForm;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var pp = p.GetModPlayer<PoltergeistSeverancePlayer>();
        int itemType = ModContent.ItemType<PoltergeistSeverance>();

        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(PoltergeistSeverance.GlowAssetPath).Value;
        Vector2 grip = PoltergeistSeverance.CenterGrip;

        // 1. Afterimage вращающейся глефы
        for (int i = 0; i < PoltergeistSeverancePlayer.AfterimageCap; i++)
        {
            ref readonly var ai = ref pp.Afterimages[i];
            if (!ai.Active) continue;
            float fade = 1f - Math.Clamp(ai.Age / (float)ai.MaxAge, 0f, 1f);
            float f2 = fade * fade;
            Vector2 aiOrig = new Vector2(grip.X, ai.Flip ? (tex.Height - grip.Y) : grip.Y);
            SpriteEffects aiFx = ai.Flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            Vector2 aiPos = ai.HandWorld - Main.screenPosition;
            Color tint = Color.Lerp(SpectralCyan, BloodCrimson, ai.Phase01);
            drawInfo.DrawDataCache.Add(new DrawData(tex, aiPos, null, tint * (0.48f * f2), ai.Rot, aiOrig, ai.Scale, aiFx, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, aiPos, null, EffectDrawing.Emission(tint, 1.55f * f2), ai.Rot, aiOrig, ai.Scale, aiFx, 0));
        }

        pp.GetCurrentGlaivePose(out Vector2 handWorld, out float drawRot, out bool flip, out float scale);
        Vector2 orig = new Vector2(grip.X, flip ? (tex.Height - grip.Y) : grip.Y);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 pos = handWorld - Main.screenPosition;

        float boost = pp.BladeHitFlash01 * 1.45f + pp.BladeRaysBoost01 * 0.70f + (pp.PhaseEmpowerTicks > 0 ? 0.55f : 0f);
        float pulse = 0.88f + 0.16f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.2f);
        Color pri = pp.IsBloodragePhase ? BloodCrimson : SpectralCyan;
        Color sec = pp.IsBloodragePhase ? new Color(255, 86, 56) : BloodCrimson;

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, drawRot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(pri, (1.75f + boost) * pulse), drawRot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(sec, (0.65f + boost * 0.45f) * pulse), drawRot, orig, scale, fx, 0));
    }
}

/// <summary>
/// HUD Poltergeist Severance: фаза (Ectoplasm / Bloodrage), полоса зарядов душ (0–10), статус Phantom Twin + общее колесо навыков!
/// </summary>
public sealed class PoltergeistSeveranceHudOverlay : ModSystem
{
    private static readonly Color AbyssDark = new(8, 12, 22);
    private static readonly Color SpectralCyan = new(36, 240, 255);
    private static readonly Color BloodCrimson = new(255, 42, 86);
    private static readonly Color GhostWhite = new(242, 252, 255);
    private static readonly Color MutedGray = new(148, 156, 174);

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
            "helluvia01: Poltergeist Severance HUD & Skill Wheel",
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
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<PoltergeistSeverance>())
            return;

        var pp = p.GetModPlayer<PoltergeistSeverancePlayer>();
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Color phaseCol = pp.IsBloodragePhase ? BloodCrimson : SpectralCyan;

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
        float soulFrac = pp.SoulCharges / (float)PoltergeistSeverancePlayer.MaxSoulCharges;
        EffectDrawing.DrawMeleeChargeBar(sb, p.Bottom + new Vector2(0f, nextY), soulFrac, widthPx: 96f, darkColor: AbyssDark, fillColor: phaseCol, coreColor: GhostWhite);

        string twinTag = pp.HasActiveTwin ? (pp.CanRelocateActiveTwin ? " • [S1 MOVE TWIN (1×)]" : " • [S1 DETONATE TWIN!]") : "";
        string pTxt = $"{(pp.IsBloodragePhase ? "BLOODRAGE" : "ECTOPLASM")} • SOULS {pp.SoulCharges}/{PoltergeistSeverancePlayer.MaxSoulCharges}{twinTag}";
        Vector2 pOrig = font.MeasureString(pTxt) * 0.5f;
        Vector2 pPos = p.Bottom + new Vector2(0f, nextY + 14f) - Main.screenPosition;
        sb.DrawString(font, pTxt, pPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, pOrig, 0.54f, SpriteEffects.None, 0f);
        sb.DrawString(font, pTxt, pPos, pp.HasActiveTwin ? GhostWhite : phaseCol, 0f, pOrig, 0.54f, SpriteEffects.None, 0f);

        bool anyCd = false;
        for (int i = 0; i < 4 && !anyCd; i++)
            if (pp.GetSkillCooldown(i) > 0) anyCd = true;

        if (anyCd)
        {
            string[] tags = new string[] { "TWIN", "CHAIN", "SHIFT", "CYCLONE" };
            string cdLine = "";
            for (int i = 0; i < 4; i++)
            {
                int cd = pp.GetSkillCooldown(i);
                string kLbl = WeaponSkillKeybindSystem.GetSlotKeyLabel(i);
                if (i > 0) cdLine += "  ";
                cdLine += (i == 0 && pp.HasActiveTwin)
                    ? (pp.CanRelocateActiveTwin ? $"{kLbl}:MOVE 1×" : $"{kLbl}:DETONATE!")
                    : (cd > 0 ? $"{kLbl}:{tags[i]} {cd / 60f:0.0}s" : $"{kLbl}:{tags[i]} RDY");
            }
            Vector2 cOrig = font.MeasureString(cdLine) * 0.5f;
            Vector2 cPos = p.Bottom + new Vector2(0f, nextY + 28f) - Main.screenPosition;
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

        if (pp.SkillWheel.IsOpen)
        {
            WeaponSkillSlotDescriptor[] descriptors = new WeaponSkillSlotDescriptor[]
            {
                new(pp.HasActiveTwin ? (pp.CanRelocateActiveTwin ? "Move Twin" : "Detonate Twin") : "Phantom Twin", pp.HasActiveTwin ? (pp.CanRelocateActiveTwin ? "Relocate to Cursor" : "Explode +35 HP!") : "5s Cursor Anchor", pp.HasActiveTwin ? 0 : 110, pp.HasActiveTwin ? 0 : pp.GetSkillCooldown(0), PoltergeistSeverancePlayer.SkillCooldownTicks[0], pp.HasActiveTwin || p.statMana >= 110, SpectralCyan),
                new("Chain-Reap", "600px Arc-Weave", 120, pp.GetSkillCooldown(1), PoltergeistSeverancePlayer.SkillCooldownTicks[1], p.statMana >= 120, new Color(96, 226, 245)),
                new("Phase Shift", pp.IsBloodragePhase ? "-> Ectoplasm Nova" : "-> Bloodrage Nova", 80, pp.GetSkillCooldown(2), PoltergeistSeverancePlayer.SkillCooldownTicks[2], p.statMana >= 80, BloodCrimson),
                new("Wraith Cyclone", "Boss Vortex -> 550px", 180, pp.GetSkillCooldown(3), PoltergeistSeverancePlayer.SkillCooldownTicks[3], p.statMana >= 180, new Color(255, 108, 138))
            };
            pp.SkillWheel.Draw(sb, descriptors, AbyssDark, phaseCol, GhostWhite);
        }
    }
}

/// <summary>
/// Poltergeist Severance — Тир 8 #4 (Post-Polterghast, DamageClass.Melee).
/// Двусторонняя призрачная глефа с длинными изогнутыми клинками (без черепа и клетки),
/// плавным перетекающим 4-шаговым круговым комбо, переключением фаз Ectoplasm <-> Bloodrage,
/// Призрачным Двойником, цепями душ и вихрем Wraith Cyclone!
/// </summary>
public sealed class PoltergeistSeverance : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/PoltergeistSeverance/PoltergeistSeverance";
    public const string GlowAssetPath = "helluvia01/Content/Assets/PoltergeistSeverance/PoltergeistSeverance_Glow";

    public static readonly Vector2 CenterGrip = new(127.0f, 126.5f);
    public static readonly Vector2 CenterCoreUv = new(0.496f, 0.494f);
    public const float GlaiveTipAngle = -0.7142f;

    public static float ComputeGlaiveDrawRot(float bladeWorldAngle, bool flipVertically) =>
        bladeWorldAngle + (flipVertically ? GlaiveTipAngle : -GlaiveTipAngle);

    private static readonly Color SpectralCyan = new(36, 240, 255);
    private static readonly Color BloodCrimson = new(255, 42, 86);
    private static readonly Color GhostWhite = new(242, 252, 255);

    protected override DamageClass DefaultDamageType => DamageClass.Melee;
    protected override int SwingType => ModContent.ProjectileType<PoltergeistComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: SpectralCyan,
            SecondaryColor: BloodCrimson,
            Intensity: 2.85f,
            Spread: 0.42f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.50f,
            CoreOpacity: 1.55f,
            PulseSpeed: 5.8f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(0.24f, 0.88f, 1.0f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Purple,
        Value = Item.sellPrice(gold: 44),
        Damage = 445,
        Crit = 22,
        Knockback = 7.2f,
        UseTicks = 14,
        AutoReuse = true,

        Grip = new Vector2(127.0f, 126.5f),
        TipAngle = GlaiveTipAngle,
        Length = 160f,
        Scale = 0.56f,
        HitBox = 44f,

        BladeLight = new Vector3(0.24f, 0.88f, 1.0f),
        SheenColor = SpectralCyan,
        SwingSound = SoundID.Item71 with { Pitch = 0.12f, PitchVariance = 0.14f, Volume = 0.92f },

        IdleStance = null, // Рисуется в PoltergeistSeveranceDrawLayer!

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: SpectralCyan,
            DarkColor: new Color(8, 12, 22),
            HighlightColor: GhostWhite,
            AuraColor: BloodCrimson,
            OutlineColor: new Color(4, 6, 12),
            WaveSpeed: 5.4f,
            BobAmplitude: 0.68f,
            EmberCount: 20,
            ShowDivider: true,
            DividerWidth: 620f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Polterghast Double-Ended Spectral Glaive — Melee • Tier 8", SpectralCyan),

                TooltipEntry.Ability("LMB — Seamless 4-Step Double-Ended Glaive Dance & Dual Phases", GhostWhite),
                TooltipEntry.Text("Flowing twin-blade spins: 270° orbital sweep -> 300° reverse flourish -> 360° dual-plane Figure-8 (2 hits) ->\n[c/F2FCFF:540° Soul-Sever] (Crit + rips 3 homing Lost Souls & +20 MP). Builds [c/24F0FF:Soul Charges (0–10)]!"),

                TooltipEntry.Ability("RMB (Hold -> Release) or Global [Weapon Skill 1–4] Hotkeys", BloodCrimson),
                TooltipEntry.Bullet("[c/24F0FF:1. Phantom Twin (11s • 110 MP):] Anchors a 5s ghost at cursor (drifts <=50px) targeting boss/nearest foe for 50% dmg, -40% reach & full procs! Recast 1× to move (no timer reset), then detonate (+35 HP)!"),
                TooltipEntry.Bullet("[c/60E2F5:2. Spectral Chain-Reap (12s • 120 MP):] Invulnerable 600px Arc-Weave spin-dash that chains all foes in path & unleashes 4 Lost Souls!"),
                TooltipEntry.Bullet("[c/FF2A56:3. Phase Shift (7s • 80 MP):] Shifts Ectoplasm <-> Pure Red Bloodrage (+15% dmg, -15% DR, -10% reach, +50% speed, +30% control snap) with a 420px nova that clears projectiles!"),
                TooltipEntry.Bullet("[c/FF6C8A:4. Wraith Cyclone (20s • 180 MP):] Invulnerable Arc-Weave to boss -> 1.15s 540px dual-color cyclone + Soul Storm -> safe warp >=550px (+0.25s i-frames)!"),

                TooltipEntry.Quote(
                    "«Two cursed edges bound by sorrow and fury—neither living nor dead escapes the spin.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<PoltergeistSkillHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
            return false;

        var pp = player.GetModPlayer<PoltergeistSeverancePlayer>();
        if (pp.SkillWheel.IsOpen)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<PoltergeistComboHoldout>()] > 0)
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

        var pp = player.GetModPlayer<PoltergeistSeverancePlayer>();
        var comboPlayer = player.GetModPlayer<MeleeComboPlayer>();
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        int baseDur = Math.Max(10, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(Type, comboCount: 4, durationTicks: baseDur, comboWindowTicks: 54);
        float phaseSpeed = pp.IsBloodragePhase ? 0.80f : 1.0f; // +22% темп в Bloodrage!
        float tempo = step switch
        {
            0 => 0.88f,
            1 => 0.90f,
            2 => 1.02f, // 360° Figure-8 (2 тика)
            _ => 1.28f  // 540° Soul-Sever (2 тика + крит + 3 духа)
        };
        int dur = Math.Max(8, (int)MathF.Round(baseDur * tempo * phaseSpeed));

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<PoltergeistComboHoldout>(),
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
            .AddIngredient(ItemID.Ectoplasm, 24)
            .AddIngredient(ItemID.FragmentStardust, 10);

        int calSoul = MeleeCrossMod.CalamityItem("RuinousSoul", "BloodstoneCore");
        int thorMat = MeleeCrossMod.ThoriumItem("CelestialFragment", "ShootingStarFragment");
        int crossMat = calSoul > 0 ? calSoul : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 12, ItemID.FragmentNebula, 10);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}
