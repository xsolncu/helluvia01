#nullable enable
using System;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// ЛКМ Shadow Step (5-шаговая серия: 4 горизонтальных 2.5D удара + 5-й резкий 360°):
/// - В базе: небольшой подшаг вперёд (~34px), плотные 2.5D чернильно-дымовые разрезы (255–310px);
/// - В Awakening: каждый ЛКМ толкает игрока на 100px (полная неуязвимость, абсолютно чёрный силуэт,
///   мощная клубящаяся аура тьмы), увеличенный радиус (375–465px) и шлейф тьмы,
///   который НЕ исчезает сразу, а медленно разлетается клубами дыма!
/// </summary>
public sealed class ShadowStepComboHoldout : ModProjectile
{
    public override string Texture => ShadowStep.AssetPath;

    private static readonly Color VoidBlack = new(4, 5, 10);
    private static readonly Color SlateAsh = new(136, 152, 176);
    private static readonly Color ColdSilver = new(235, 244, 255);

    private int ComboStep => (int)Projectile.ai[0]; // 0,1,2,3 = 2.5D Horizontal, 4 = Sharp 360°!
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(9, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private bool _awakenedStrike;
    private int _lmbClonesSpawned;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _offhandStartAng;
    private float _bladeAng;
    private float _offhandAng;

    private Vector2 GetSlashPivot(Player owner) =>
        IsWhirlwind360 ? (owner.MountedCenter + _aimDir * (CurrentReachPx * 0.16f)) : owner.MountedCenter;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.38f;
    private int _dashTicks;
    private float _dashDistTotal;

    private bool IsWhirlwind360 => ComboStep == 4;

    private float CurrentReachPx => _awakenedStrike
        ? (IsWhirlwind360 ? 465f : 375f + ComboStep * 14f)
        : (IsWhirlwind360 ? 315f : 255f + ComboStep * 10f);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1350;

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 24;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.08f && t <= 0.86f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        float r = CurrentReachPx;
        Vector2 pivot = GetSlashPivot(owner);
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;

        if (IsWhirlwind360)
            return d.LengthSquared() <= r * r;

        Vector2 local = d.RotatedBy(-_planeRot);
        float ry = r * MathF.Max(0.46f, _scaleY + 0.14f);
        return (local.X * local.X) / (r * r) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // ЛКМ ослаблен на 30% (* 0.70f), компенсируется 2 теневыми клонами в Awakening!
        float mult = (IsWhirlwind360 ? 1.48f : (1.00f + ComboStep * 0.06f)) * 0.70f;
        if (_awakenedStrike)
            mult *= 1.38f;

        modifiers.SourceDamage *= mult;
        modifiers.ArmorPenetration += _awakenedStrike ? 32 : 18;
        if (_awakenedStrike && IsWhirlwind360)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<ShadowStepPlayer>().RegisterHitForAwakening();

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        // В Awakening каждый ЛКМ-удар дополнительно спавнит 2 теневых клона вокруг цели!
        if (_awakenedStrike && _lmbClonesSpawned < 2 && Projectile.owner == Main.myPlayer)
        {
            int cloneType = ModContent.ProjectileType<ShadowStepShadowClone>();
            float baseAng = _aimAngle + Main.rand.NextFloat(-0.35f, 0.35f);
            for (int c = 0; c < 2 && _lmbClonesSpawned < 2; c++)
            {
                _lmbClonesSpawned++;
                float ang = baseAng + c * MathHelper.Pi + Main.rand.NextFloat(-0.22f, 0.22f);
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    target.Center + ang.ToRotationVector2() * 185f,
                    Vector2.Zero,
                    cloneType,
                    Projectile.damage,
                    4.2f,
                    Projectile.owner,
                    ai0: target.whoAmI,
                    ai1: ang
                );
            }
        }

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnShadowBlackNeedleWave(
                target.Center, _awakenedStrike ? 16 : 10, 9f, _awakenedStrike ? 38f : 28f,
                _awakenedStrike ? 1.32f : 1.12f, coneAngle: _aimAngle, coneSpread: 1.45f
            );
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, _awakenedStrike ? 8 : 5, 9f, _awakenedStrike ? 34f : 24f,
                SlateAsh, ColdSilver, 0.89f, 7, 14, _awakenedStrike ? 1.20f : 1.00f
            );
            if (_awakenedStrike)
            {
                ShadowStepAfterglowSystem.EmitSmokePlume(
                    target.Center,
                    _aimDir * 2.4f + new Vector2(0f, -0.9f),
                    startDiam: 62f, endDiam: 145f,
                    flowDir: _aimDir, startOpacity: 0.90f, intensity: 0.95f, maxAge: 34
                );
            }
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 3)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        // В Awakening шлейф тьмы держится долго (~38-44 тика) и МЕДЛЕННО разлетается клубами дыма!
        float arc = IsWhirlwind360 ? 5.40f : 4.25f;
        int lingerTicks = _awakenedStrike ? (IsWhirlwind360 ? 44 : 38) : 16;
        Vector2 drift = _aimDir * (_awakenedStrike ? 1.15f : 0.45f) + new Vector2(0f, -0.45f);
        Vector2 pivot = GetSlashPivot(owner);

        ShadowStepAfterglowSystem.EmitSlash(
            pivotWorld: pivot,
            driftVel: drift,
            radiusPx: CurrentReachPx,
            angle: _bladeAng,
            angularDrift: _swingDir * (_awakenedStrike ? 0.055f : 0.09f),
            swingDir: _swingDir,
            arcLength: arc,
            ellipseRot: _planeRot,
            scaleY: _scaleY,
            startOpacity: _awakenedStrike ? 0.94f : 0.78f,
            awakened01: _awakenedStrike ? 1.0f : 0.25f,
            seed: Projectile.identity * 5.3f + ComboStep * 7.1f,
            maxAge: lingerTicks
        );

        if (IsWhirlwind360)
        {
            ShadowStepAfterglowSystem.EmitSlash(
                pivotWorld: pivot,
                driftVel: drift * 0.65f + new Vector2(0f, -0.55f),
                radiusPx: CurrentReachPx * 0.92f,
                angle: _offhandAng,
                angularDrift: -_swingDir * 0.05f,
                swingDir: -_swingDir,
                arcLength: 5.20f,
                ellipseRot: _planeRot - 0.28f * _facing,
                scaleY: _scaleY + 0.06f,
                startOpacity: _awakenedStrike ? 0.88f : 0.70f,
                awakened01: _awakenedStrike ? 1.0f : 0.25f,
                seed: Projectile.identity * 11.7f,
                maxAge: lingerTicks
            );
        }
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -8.8f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        var sp = owner.GetModPlayer<ShadowStepPlayer>();

        if (_age == 0)
        {
            _awakenedStrike = sp.IsAwakened;
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;
            Projectile.localNPCHitCooldown = IsWhirlwind360 ? Math.Max(5, DurationTicks / 2) : -1;

            // В Awakening каждый ЛКМ толкает игрока на 100px! В базе — короткий подшаг 34px.
            _dashDistTotal = _awakenedStrike ? 100f : 34f;
            _dashTicks = _awakenedStrike ? 6 : 4;

            if (IsWhirlwind360)
            {
                // Обе дуги 360° сходятся и бьют СТРОГО ВПЕРЁД по курсору (_aimAngle), не уходя за спину!
                float whirlSpan = MathHelper.TwoPi * 0.96f;
                _swingDir = _facing;
                _planeRot = _aimAngle + 0.14f * _facing;
                _scaleY = 0.42f;
                _startAng = _aimAngle - (whirlSpan - 0.35f) * _facing;
                _offhandStartAng = _aimAngle + (whirlSpan - 0.35f) * _facing;
            }
            else
            {
                // 4 быстрых 2.5D горизонтальных удара с чередованием сторон и лёгким наклоном плоскости!
                bool even = (ComboStep % 2) == 0;
                _swingDir = even ? _facing : -_facing;
                float tilt = ComboStep switch { 0 => -0.16f, 1 => 0.18f, 2 => -0.22f, _ => 0.20f };
                _planeRot = _aimAngle + tilt * _facing;
                _scaleY = 0.36f + (ComboStep % 2) * 0.04f;
                _startAng = _aimAngle + (even ? -2.25f : 2.25f) * _facing;
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = (_awakenedStrike ? -0.12f : 0.24f) + ComboStep * 0.06f, Volume = _awakenedStrike ? 0.96f : 0.82f }, owner.MountedCenter);

                // Чёрные ParallaxNeedle веером при каждом ударе (и мощный 360° выброс на финишере!)
                EffectDrawing.SpawnShadowBlackNeedleWave(
                    owner.MountedCenter + _aimDir * 38f,
                    count: IsWhirlwind360 ? (_awakenedStrike ? 26 : 16) : (_awakenedStrike ? 14 : 8),
                    minSpeed: 11f,
                    maxSpeed: IsWhirlwind360 ? 44f : 34f,
                    lengthScale: _awakenedStrike ? 1.38f : 1.16f,
                    coneAngle: IsWhirlwind360 ? null : _aimAngle,
                    coneSpread: IsWhirlwind360 ? MathHelper.TwoPi : 1.35f
                );

                if (_awakenedStrike)
                {
                    SoundEngine.PlaySound(SoundID.Item103 with { Pitch = 0.15f, Volume = 0.45f }, owner.MountedCenter);
                    if (Projectile.owner == Main.myPlayer && IsWhirlwind360)
                    {
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                            owner.MountedCenter, _aimDir, 4.8f, 10f, 8, 950f
                        ));
                    }
                }
            }
        }

        // Мгновенная отмена ЛКМ-взмаха по ПКМ: в базе -> активация Awakening (если есть стаки); в Awakening -> Блинк!
        if (_age >= 2 && Projectile.owner == Main.myPlayer && Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface)
        {
            bool canActivateNow = sp.CanActivateAwakening;
            bool canBlinkNow = sp.IsAwakened && sp.AwakenedBlinkCooldown <= 0
                && owner.ownedProjectileCounts[ModContent.ProjectileType<ShadowStepBlinkHoldout>()] == 0;

            if (canActivateNow)
            {
                sp.TryActivateAwakeningFromStoredStacks();
                owner.GetModPlayer<MeleeComboPlayer>().ResetCombo();
                Projectile.Kill();
                return;
            }

            if (canBlinkNow)
            {
                Vector2 aimNow = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
                owner.GetModPlayer<MeleeComboPlayer>().ResetCombo();
                sp.StartAwakenedBlinkCooldown();
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    owner.MountedCenter,
                    aimNow,
                    ModContent.ProjectileType<ShadowStepBlinkHoldout>(),
                    Projectile.damage,
                    Projectile.knockBack * 1.4f,
                    Projectile.owner,
                    ai0: ItemType
                );
                Projectile.Kill();
                return;
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // Анти-клип рывок вперёд: в Awakening 100px с полной неуязвимостью и формой чистой чёрной тени!
        if (_age <= _dashTicks)
        {
            float stepPx = _dashDistTotal / _dashTicks;
            var res = MeleeMotionHelper.SafeStepMove(owner, _aimDir * stepPx, fallThroughPlatforms: _awakenedStrike, stopOnFirstCollision: false, zeroBlockedVelocity: false);

            if (_awakenedStrike)
            {
                sp.KeepShadowDashForm(shadowTicks: 6, fullImmuneTicks: 6, pureShadowFade: false);
                owner.velocity = new Vector2(res.HitWallX ? 0f : _aimDir.X * 6.0f, res.HitWallY ? 0f : _aimDir.Y * 4.5f);
                owner.fallStart = (int)(owner.position.Y / 16f);

                // Мощный след тьмы Дементора позади 100px рывка!
                if (!Main.dedServ)
                {
                    ShadowStepAfterglowSystem.EmitSmokePlume(
                        owner.MountedCenter + Main.rand.NextVector2Circular(12f, 14f),
                        -_aimDir * Main.rand.NextFloat(1.8f, 4.2f) + new Vector2(0f, Main.rand.NextFloat(-1.2f, 0.4f)),
                        startDiam: 86f,
                        endDiam: 175f,
                        flowDir: _aimDir,
                        startOpacity: 0.94f,
                        intensity: 1.0f,
                        maxAge: 36
                    );
                }
            }
        }

        float ease = EaseOutExpo(t);
        float span = IsWhirlwind360 ? MathHelper.TwoPi * 0.96f : 4.50f;
        _bladeAng = _startAng + _swingDir * span * ease;
        _offhandAng = IsWhirlwind360
            ? (_offhandStartAng - _swingDir * span * ease)
            : (_aimAngle + (_swingDir > 0 ? 2.25f : -2.25f));

        float visMain = MathF.Atan2(MathF.Sin(_bladeAng - _planeRot) * _scaleY, MathF.Cos(_bladeAng - _planeRot)) + _planeRot;
        float visOff  = MathF.Atan2(MathF.Sin(_offhandAng - _planeRot) * _scaleY, MathF.Cos(_offhandAng - _planeRot)) + _planeRot;

        bool frontIsMain = IsWhirlwind360 || (ComboStep % 2 == 0);
        float frontVis = frontIsMain ? visMain : visOff;
        float backVis  = frontIsMain ? visOff : visMain;

        float fArm = frontVis - MathHelper.PiOver2;
        float bArm = backVis - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, fArm);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, bArm);

        Vector2 fHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, fArm);
        Vector2 bHand = owner.GetBackHandPosition(Player.CompositeArmStretchAmount.Full, bArm);
        Projectile.Center = owner.MountedCenter;

        bool flipF = (frontIsMain ? _swingDir < 0 : _facing < 0);
        bool flipB = (!frontIsMain ? _swingDir < 0 : _facing > 0);
        const float tipAng = -0.7441f;
        sp.ReportDualPose(
            fHand, frontVis + (flipF ? tipAng : -tipAng), flipF,
            bHand, backVis + (flipB ? tipAng : -tipAng), flipB,
            scale: _awakenedStrike ? 0.272f : 0.248f,
            glow: _awakenedStrike ? 2.35f : 1.70f
        );

        // В Awakening: густые клубы тьмы срываются прямо с дуги удара!
        if (!Main.dedServ)
        {
            float la = _bladeAng - _planeRot;
            Vector2 tip = GetSlashPivot(owner) + new Vector2(MathF.Cos(la) * (CurrentReachPx * 0.90f), MathF.Sin(la) * (CurrentReachPx * 0.90f) * _scaleY).RotatedBy(_planeRot);

            if (_awakenedStrike && _age % 2 == 0)
            {
                Vector2 tangent = (_bladeAng + MathHelper.PiOver2 * _swingDir).ToRotationVector2();
                ShadowStepAfterglowSystem.EmitSmokePlume(
                    tip,
                    tangent * 2.2f + new Vector2(0f, -0.8f),
                    startDiam: 62f,
                    endDiam: 158f,
                    flowDir: tangent,
                    startOpacity: 0.90f,
                    intensity: 0.96f,
                    maxAge: 38
                );
            }

            ParticleSystem.Spawn(
                _age % 2 == 0 ? EffectDrawing.ShadowStepDarkFlakeParticle : EffectDrawing.ShadowStepSilverNeedleParticle,
                tip + Main.rand.NextVector2Circular(14f, 14f),
                Main.rand.NextVector2Circular(5f, 5f),
                scaleMult: _awakenedStrike ? Main.rand.NextFloat(0.85f, 1.45f) : Main.rand.NextFloat(0.60f, 1.10f),
                lifetimeOverride: _awakenedStrike ? 22 : 15
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float reach = CurrentReachPx;
        float arcLen = IsWhirlwind360 ? 5.40f : 4.35f;
        float awk = _awakenedStrike ? 1.0f : 0.25f;
        Vector2 pivot = GetSlashPivot(owner);

        // 1. Основной объёмный шлейф тьмы ShadowStepSlash.fx!
        EffectDrawing.DrawShadowStepSlash(
            Main.spriteBatch,
            pivotWorld: pivot,
            radiusPx: reach,
            currentAngle: _bladeAng,
            swingDirection: _swingDir,
            arcLengthRadians: arcLen,
            ellipseRotation: _planeRot,
            scaleY: _scaleY,
            opacity: env * (_awakenedStrike ? 0.98f : 0.88f),
            disperse01: t * 0.22f,
            awakened01: awk,
            seed: Projectile.identity * 5.3f + ComboStep * 7.1f
        );

        // 2. В Awakening (и на 360°-вихре): второй контр-слой дымящихся локонов!
        if (IsWhirlwind360)
        {
            EffectDrawing.DrawShadowStepSlash(
                Main.spriteBatch,
                pivotWorld: pivot,
                radiusPx: reach * 0.92f,
                currentAngle: _offhandAng,
                swingDirection: -_swingDir,
                arcLengthRadians: 5.20f,
                ellipseRotation: _planeRot - 0.28f * _facing,
                scaleY: _scaleY + 0.06f,
                opacity: env * (_awakenedStrike ? 0.92f : 0.78f),
                disperse01: t * 0.20f,
                awakened01: awk,
                seed: Projectile.identity * 11.7f
            );
        }
        else if (_awakenedStrike)
        {
            EffectDrawing.DrawShadowStepSlash(
                Main.spriteBatch,
                pivotWorld: pivot,
                radiusPx: reach * 0.84f,
                currentAngle: _bladeAng - _swingDir * 0.24f,
                swingDirection: _swingDir,
                arcLengthRadians: arcLen * 0.84f,
                ellipseRotation: _planeRot,
                scaleY: _scaleY,
                opacity: env * 0.72f,
                disperse01: 0.14f + t * 0.28f,
                awakened01: 1.0f,
                seed: Projectile.identity * 13.1f + ComboStep * 3.7f
            );
        }

        // 3. Острый серебряный блик на ведущей кромке кинжала
        float la = _bladeAng - _planeRot;
        Vector2 tip = pivot + new Vector2(MathF.Cos(la) * (reach * 0.92f), MathF.Sin(la) * (reach * 0.92f) * _scaleY).RotatedBy(_planeRot);
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: tip - Main.screenPosition,
            forwardRotation: _bladeAng,
            progress: 0.20f,
            maxLengthPx: (_awakenedStrike ? 190f : 125f) * env,
            maxThicknessPx: _awakenedStrike ? 12f : 8.5f,
            darkColor: VoidBlack,
            glowColor: SlateAsh,
            coreColor: ColdSilver,
            opacity: 0.92f * env,
            crossRatio: 0.65f
        );

        return false;
    }
}

/// <summary>
/// Базовый ПКМ Shadow Step — стильная анимация парирования (0.20 сек = 12 тиков окна + 6 тиков выхода):
/// скрещивает парные кинжалы в защитный крест с серебряной вспышкой и кольцом тьмы!
/// </summary>
public sealed class ShadowStepParryHoldout : ModProjectile
{
    public override string Texture => ShadowStep.AssetPath;

    private const int TotalAnimTicks = 18; // 12 тиков (0.20с) активного окна парирования + 6 тиков плавного выхода

    private static readonly Color VoidBlack = new(4, 5, 10);
    private static readonly Color SlateAsh = new(142, 160, 186);
    private static readonly Color ColdSilver = new(238, 246, 255);

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private int _facing = 1;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 550;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = TotalAnimTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            _facing = (Projectile.velocity.X >= 0f ? 1 : -1);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.52f, Volume = 0.85f }, owner.MountedCenter);
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.65f, Volume = 0.80f }, owner.MountedCenter);
                ShadowStepAfterglowSystem.EmitSmokePlume(
                    owner.MountedCenter + new Vector2(_facing * 18f, 0f),
                    new Vector2(_facing * 1.4f, -0.8f),
                    startDiam: 64f, endDiam: 128f,
                    flowDir: new Vector2(_facing, -0.5f),
                    startOpacity: 0.80f, intensity: 0.85f, maxAge: 22
                );
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, TotalAnimTicks - _age + 1);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float t = MathHelper.Clamp(_age / (float)TotalAnimTicks, 0f, 1f);
        float snap = _age <= 5 ? (1f - MathF.Pow(1f - _age / 5f, 3f)) : (1f - MathF.Max(0f, (_age - ShadowStepPlayer.ParryWindowTicks) / 6f));

        // Эффектная стойка парирования: клинки резко взлетают и скрещиваются перед лицом в X-блок!
        float fwd = _facing > 0 ? 0f : MathHelper.Pi;
        float frontAng = fwd + MathHelper.Lerp(0.75f, -1.08f, snap) * _facing;
        float backAng  = fwd + MathHelper.Lerp(-0.75f, 1.08f, snap) * _facing;

        float fArm = (fwd - 0.55f * _facing) - MathHelper.PiOver2;
        float bArm = (fwd + 0.35f * _facing) - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, fArm);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, bArm);

        Vector2 fHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, fArm) + new Vector2(_facing * 4f * snap, -2f * snap);
        Vector2 bHand = owner.GetBackHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, bArm) + new Vector2(_facing * 6f * snap, 2f * snap);
        Projectile.Center = owner.MountedCenter + new Vector2(_facing * 18f, -2f);

        var spParry = owner.GetModPlayer<ShadowStepPlayer>();
        spParry.PollDirectHostileProjectileParry();

        bool flipF = _facing < 0;
        bool flipB = _facing > 0;
        const float tipAng = -0.7441f;
        spParry.ReportDualPose(
            fHand, frontAng + (flipF ? tipAng : -tipAng), flipF,
            bHand, backAng + (flipB ? tipAng : -tipAng), flipB,
            scale: 0.264f,
            glow: 1.65f + 1.25f * snap
        );

        if (_age >= TotalAnimTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        bool activeWindow = _age <= ShadowStepPlayer.ParryWindowTicks;
        float p = MathHelper.Clamp(_age / (float)TotalAnimTicks, 0f, 1f);
        float fade = activeWindow ? 1f : (1f - (_age - ShadowStepPlayer.ParryWindowTicks) / 6f);
        Vector2 center = Projectile.Center;

        // Чёткая холодно-серебряная вспышка X-парирования и вращающееся кольцо тьмы на 0.20с!
        EffectDrawing.DrawShadowStepDementorAura(
            Main.spriteBatch, center, diameterPx: MathHelper.Lerp(54f, 118f, p),
            rotation: _age * 0.14f * _facing, opacity: 0.78f * fade,
            disperse01: p * 0.45f, flowDir: new Vector2(_facing, -0.4f), intensity01: 0.90f, seed: Projectile.identity * 4.1f
        );

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: center - Main.screenPosition,
            forwardRotation: 0.785f,
            progress: activeWindow ? 0.16f : 0.45f,
            maxLengthPx: activeWindow ? 148f : 110f,
            maxThicknessPx: activeWindow ? 11f : 7f,
            darkColor: VoidBlack,
            glowColor: SlateAsh,
            coreColor: ColdSilver,
            opacity: fade,
            crossRatio: 0.95f
        );

        return false;
    }
}

/// <summary>
/// Теневой клон игрока, появляющийся вокруг врага после попадания двойного вертикального удара Awakening ПКМ:
/// - Материализуется в плотной клубящейся ауре тьмы (ShadowStepAura.fx) как тёмный силуэт с парными кинжалами;
/// - Ровно через 0.4 сек (24 тика) совершает молниеносный мощный теневой выпад сквозь цель,
///   разрезая врага коридором тьмы (ShadowStepBlinkRift.fx) и оставляя медленно тающие клубы дыма!
/// ai[0] = targetNPC whoAmI, ai[1] = начальный угол спавна вокруг врага (рад).
/// </summary>
public sealed class ShadowStepShadowClone : ModProjectile
{
    public override string Texture => ShadowStep.AssetPath;

    private const int ChargeTicks = 24;   // Ровно 0.4 секунды до выпада!
    private const int LungeTicks = 7;     // Молниеносный мощный выпад сквозь врага!
    private const int FadeTicks = 12;     // Плавное растворение клона в клубах тьмы!
    private const float OrbitRadiusPx = 185f;
    private const float LungeDistPx = 400f;

    private static readonly Color VoidBlack = new(3, 4, 8);
    private static readonly Color SlateAsh = new(142, 160, 186);
    private static readonly Color ColdSilver = new(238, 246, 255);

    private int TargetNpcIdx => (int)Projectile.ai[0];
    private float SpawnAngle => Projectile.ai[1];

    private int _age;
    private Vector2 _lungeStart;
    private Vector2 _lungeEnd;
    private Vector2 _lungeDir = Vector2.UnitX;
    private float _lungeAngle;
    private bool _lunged;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = ChargeTicks + LungeTicks + FadeTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_lunged && _age <= ChargeTicks + LungeTicks + 1) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!_lunged)
            return false;

        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            _lungeStart,
            Projectile.Center,
            78f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.85f;
        modifiers.ArmorPenetration += 36;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<ShadowStep>());
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnShadowBlackNeedleWave(target.Center, 16, 11f, 42f, 1.38f, coneAngle: _lungeAngle, coneSpread: 0.76f);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 8, 10f, 34f, SlateAsh, ColdSilver, 0.89f, 7, 14, 1.22f, coneAngle: _lungeAngle, coneSpread: 0.72f);
            ShadowStepAfterglowSystem.EmitSmokePlume(
                target.Center, _lungeDir * 3.0f + new Vector2(0f, -0.8f),
                startDiam: 74f, endDiam: 175f, flowDir: _lungeDir, startOpacity: 0.94f, intensity: 1.0f, maxAge: 36
            );
        }
    }

    private Vector2 GetTargetCenterFallback()
    {
        if (TargetNpcIdx >= 0 && TargetNpcIdx < Main.maxNPCs && Main.npc[TargetNpcIdx].active)
            return Main.npc[TargetNpcIdx].Center;
        return Projectile.Center + _lungeDir * OrbitRadiusPx;
    }

    public override void AI()
    {
        _age++;
        Projectile.timeLeft = Math.Max(1, (ChargeTicks + LungeTicks + FadeTicks) - _age + 1);

        if (_age <= ChargeTicks)
        {
            // Держим клона на орбите вокруг цели (если враг движется — клон тенью скользит за ним!)
            Vector2 targetCenter = GetTargetCenterFallback();
            if (_age == 1)
            {
                Projectile.Center = targetCenter + SpawnAngle.ToRotationVector2() * OrbitRadiusPx;
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item103 with { Pitch = 0.25f, Volume = 0.42f }, Projectile.Center);
                    ShadowStepAfterglowSystem.EmitSmokePlume(
                        Projectile.Center, new Vector2(0f, -1.2f),
                        startDiam: 82f, endDiam: 168f, flowDir: new Vector2(0f, -1f),
                        startOpacity: 0.94f, intensity: 1.0f, maxAge: 32
                    );
                }
            }
            else if (TargetNpcIdx >= 0 && TargetNpcIdx < Main.maxNPCs && Main.npc[TargetNpcIdx].active)
            {
                Vector2 desired = targetCenter + SpawnAngle.ToRotationVector2() * OrbitRadiusPx;
                Projectile.Center = Vector2.Lerp(Projectile.Center, desired, 0.26f);
            }

            _lungeDir = (targetCenter - Projectile.Center).SafeNormalize(Vector2.UnitX);
            _lungeAngle = _lungeDir.ToRotation();
            Projectile.rotation = _lungeAngle;

            // Плотные клубы тьмы Дементора окутывают клона пока он готовит выпад!
            if (!Main.dedServ && _age % 4 == 0)
            {
                ShadowStepAfterglowSystem.EmitSmokePlume(
                    Projectile.Center + Main.rand.NextVector2Circular(16f, 18f),
                    -_lungeDir * 1.4f + new Vector2(0f, -1.1f),
                    startDiam: 62f, endDiam: 138f, flowDir: new Vector2(0f, -1f),
                    startOpacity: 0.88f, intensity: 0.95f, maxAge: 28
                );
            }

            if (_age == ChargeTicks)
            {
                _lunged = true;
                _lungeStart = Projectile.Center;
                _lungeEnd = _lungeStart + _lungeDir * LungeDistPx;

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.18f, Volume = 0.92f }, _lungeStart);
                    ShadowStepAfterglowSystem.EmitBlinkRift(_lungeStart, _lungeEnd, baseWidth: 118f, startOpacity: 0.94f, maxAge: 30);
                }
            }
            return;
        }

        if (_age <= ChargeTicks + LungeTicks)
        {
            float lt = (_age - ChargeTicks) / (float)LungeTicks;
            float ease = 1f - MathF.Pow(1f - lt, 2.5f);
            Projectile.Center = Vector2.Lerp(_lungeStart, _lungeEnd, ease);

            if (!Main.dedServ && _age % 2 == 0)
            {
                ShadowStepAfterglowSystem.EmitSmokePlume(
                    Projectile.Center, -_lungeDir * 3.0f + new Vector2(0f, -0.8f),
                    startDiam: 78f, endDiam: 165f, flowDir: _lungeDir,
                    startOpacity: 0.92f, intensity: 1.0f, maxAge: 32
                );
            }
            return;
        }

        // Растворение клона в клубах дыма
        Projectile.Center += _lungeDir * 1.8f;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fade = _age <= ChargeTicks
            ? Math.Clamp(_age / 6f, 0f, 1f)
            : (_age <= ChargeTicks + LungeTicks ? 1f : 1f - (_age - (ChargeTicks + LungeTicks)) / (float)FadeTicks);

        Vector2 pos = Projectile.Center;
        Vector2 screenPos = pos - Main.screenPosition;
        int facing = _lungeDir.X >= 0f ? 1 : -1;

        // 1. Плотная мантия тьмы Дементора (ShadowStepAura.fx) вокруг клона!
        EffectDrawing.DrawShadowStepDementorAura(
            Main.spriteBatch,
            pos + new Vector2(0f, 4f),
            diameterPx: _lunged ? 155f : 128f,
            rotation: 0f,
            opacity: 0.96f * fade,
            disperse01: _age > ChargeTicks + LungeTicks ? (1f - fade) : 0.08f,
            flowDir: _lunged ? _lungeDir : new Vector2(0f, -1f),
            intensity01: 1.0f,
            seed: Projectile.identity * 9.3f
        );

        // 2. Тонкая прицельная нить перед выпадом (в фазе 0.4с зарядки)
        if (!_lunged)
        {
            Texture2D rib = EffectDrawing.SoftBeamRibbon;
            Vector2 ribOrig = new(0f, rib.Height * 0.5f);
            float prep = _age / (float)ChargeTicks;
            Main.spriteBatch.Draw(rib, screenPos, null, EffectDrawing.Emission(SlateAsh, 0.45f * prep),
                _lungeAngle, ribOrig, new Vector2(LungeDistPx / rib.Width, 2.2f / rib.Height), SpriteEffects.None, 0f);
        }

        // 3. Чёрный теневой силуэт клона с холодными светящимися глазами + парные кинжалы Shadow Step!
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        // Тело-силуэт тени
        Main.spriteBatch.Draw(diamond, screenPos + new Vector2(0f, 4f), null, EffectDrawing.Surface(VoidBlack, 0.95f * fade),
            MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(54f / diamond.Width, 26f / diamond.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(bloom, screenPos + new Vector2(0f, -12f), null, EffectDrawing.Surface(VoidBlack, 0.96f * fade),
            0f, bloom.Size() * 0.5f, 24f / bloom.Width, SpriteEffects.None, 0f);
        // Холодный блеск глаз тени
        Vector2 eyePos = screenPos + new Vector2(facing * 4.5f, -13f);
        Main.spriteBatch.Draw(diamond, eyePos, null, EffectDrawing.Emission(ColdSilver, 0.98f * fade),
            0f, diamond.Size() * 0.5f, new Vector2(10f / diamond.Width, 3.2f / diamond.Height), SpriteEffects.None, 0f);

        // Парные кинжалы в руках клона
        Texture2D tex = EffectDrawing.Texture(ShadowStep.AssetPath).Value;
        Texture2D glow = EffectDrawing.Texture(ShadowStep.GlowAssetPath).Value;
        const float tipAng = -0.7441f;
        const float sc = 0.232f;
        bool flip = facing < 0;
        Vector2 orig = new(73f, flip ? (tex.Height - 187f) : 187f);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        float bladeA = _lungeAngle + (_lunged ? -0.18f : -0.52f) * facing;
        float bladeB = _lungeAngle + (_lunged ? 0.18f : 0.52f) * facing;
        float rotA = bladeA + (flip ? tipAng : -tipAng);
        float rotB = bladeB + (flip ? tipAng : -tipAng);

        Main.EntitySpriteDraw(tex, screenPos + new Vector2(facing * 6f, 2f), null, new Color(18, 22, 32) * fade, rotA, orig, sc, fx);
        Main.EntitySpriteDraw(glow, screenPos + new Vector2(facing * 6f, 2f), null, EffectDrawing.Emission(ColdSilver, 2.15f * fade), rotA, orig, sc, fx);
        Main.EntitySpriteDraw(tex, screenPos + new Vector2(-facing * 6f, 4f), null, new Color(14, 18, 26) * fade, rotB, orig, sc, fx);
        Main.EntitySpriteDraw(glow, screenPos + new Vector2(-facing * 6f, 4f), null, EffectDrawing.Emission(SlateAsh, 1.85f * fade), rotB, orig, sc, fx);

        return false;
    }
}

/// <summary>
/// Awakening ПКМ Shadow Step — «Теневой Блинк + Двойной Вертикальный Разрез + Теневые Клоны»:
/// 1) Мощный анти-клип блинк вперёд (470px): игрок полностью становится тенью (полная неуязвимость),
///    разрезая огромный бурлящий коридор тьмы (ShadowStepBlinkRift.fx); проход через вражеские прожектайлы
///    даёт Shadow Parry (+5с Awakening до 15с)!
/// 2) На выходе — мощнейший ДВОЙНОЙ ВЕРТИКАЛЬНЫЙ УДАР (2 противоположные вертикальные дуги 445px);
/// 3) За КАЖДЫЙ попавший удар двойной вертикали вокруг врага появляются теневые клоны (ShadowStepShadowClone),
///    которые через 0.4 сек наносят мощные быстрые теневые выпады!
/// </summary>
public sealed class ShadowStepBlinkHoldout : ModProjectile
{
    public override string Texture => ShadowStep.AssetPath;

    private const int BlinkTicks = 7;
    private const int FirstVerticalTicks = 8;
    private const int SecondVerticalTicks = 10;
    private const float BlinkDistPx = 470f;
    private const float VerticalReachPx = 445f;

    private static readonly Color VoidBlack = new(3, 4, 8);
    private static readonly Color SlateAsh = new(142, 160, 186);
    private static readonly Color ColdSilver = new(238, 246, 255);

    private enum Phase { Blink = 0, VerticalSlash1 = 1, VerticalSlash2 = 2 }

    private int ItemType => (int)Projectile.ai[0];
    private Phase _phase = Phase.Blink;
    private int _phaseTicks;
    private int _facing = 1;
    private Vector2 _blinkStart;
    private Vector2 _blinkDir = Vector2.UnitX;
    private float _blinkAngle;
    private float _bladeAngA;
    private float _bladeAngB;
    private bool _grazeParried;
    private int _clonesSpawnedTotal;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1550;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 60;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (_phase == Phase.Blink)
            return null;
        if (_phase == Phase.VerticalSlash1)
            return (_phaseTicks >= 1 && _phaseTicks <= 6) ? null : false;
        return (_phaseTicks >= 1 && _phaseTicks <= 7) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (_phase == Phase.Blink)
        {
            Vector2 nearB = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearB, owner.MountedCenter) <= 88f * 88f;
        }

        // Колоссальный вертикальный двойной разрез (445px!)
        Vector2 nearV = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(nearV, owner.MountedCenter) <= VerticalReachPx * VerticalReachPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (_phase == Phase.Blink)
        {
            modifiers.SourceDamage *= 1.40f;
            modifiers.ArmorPenetration += 28;
        }
        else
        {
            // Мощный двойной вертикальный удар!
            modifiers.SourceDamage *= _phase == Phase.VerticalSlash2 ? 2.65f : 2.35f;
            modifiers.ArmorPenetration += 38;
            modifiers.SetCrit();
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<ShadowStepPlayer>().RegisterHitForAwakening();

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        // За КАЖДЫЙ попавший удар двойного вертикального разреза спавним теневых клонов вокруг врага!
        if (_phase != Phase.Blink && Projectile.owner == Main.myPlayer && _clonesSpawnedTotal < 12)
        {
            int cloneType = ModContent.ProjectileType<ShadowStepShadowClone>();
            float baseAng = (_phase == Phase.VerticalSlash1 ? 0.45f : 1.95f) + Main.rand.NextFloat(-0.25f, 0.25f);
            for (int c = 0; c < 2; c++)
            {
                if (_clonesSpawnedTotal >= 12) break;
                _clonesSpawnedTotal++;
                float ang = baseAng + c * MathHelper.Pi + Main.rand.NextFloat(-0.22f, 0.22f);
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    target.Center + ang.ToRotationVector2() * 185f,
                    Vector2.Zero,
                    cloneType,
                    Projectile.damage,
                    4.5f,
                    Projectile.owner,
                    ai0: target.whoAmI,
                    ai1: ang
                );
            }
        }

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnShadowBlackNeedleWave(target.Center, 18, 11f, 44f, 1.40f);
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 9, 10f, 36f, SlateAsh, ColdSilver, 0.89f, 8, 15, 1.25f);
            ShadowStepAfterglowSystem.EmitSmokePlume(
                target.Center, new Vector2(0f, -1.5f),
                startDiam: 78f, endDiam: 185f, flowDir: new Vector2(0f, -1f),
                startOpacity: 0.94f, intensity: 1.0f, maxAge: 38
            );
        }
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -9.0f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        var sp = owner.GetModPlayer<ShadowStepPlayer>();
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // =====================================================================
        // ФАЗА 1: МОЩНЫЙ ТЕНЕВОЙ БЛИНК ВПЕРЁД (ИГРОК — ПОЛНАЯ ТЕНЬ!)
        // =====================================================================
        if (_phase == Phase.Blink)
        {
            if (_phaseTicks == 0)
            {
                _blinkStart = owner.MountedCenter;
                _blinkDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
                _blinkAngle = _blinkDir.ToRotation();
                _facing = _blinkDir.X >= 0f ? 1 : -1;

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.35f, Volume = 0.96f }, _blinkStart);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.25f, Volume = 1.0f }, _blinkStart);
                    EffectDrawing.SpawnShadowBlackNeedleWave(_blinkStart, 22, 12f, 46f, 1.42f, coneAngle: _blinkAngle + MathHelper.Pi, coneSpread: 0.95f);
                    for (int k = 0; k < 4; k++)
                    {
                        ShadowStepAfterglowSystem.EmitSmokePlume(
                            _blinkStart + Main.rand.NextVector2Circular(18f, 18f),
                            -_blinkDir * Main.rand.NextFloat(2f, 5f) + new Vector2(0f, -1.0f),
                            startDiam: 95f, endDiam: 215f, flowDir: -_blinkDir,
                            startOpacity: 0.96f, intensity: 1.0f, maxAge: 40
                        );
                    }
                }
            }

            _phaseTicks++;
            owner.ChangeDir(_facing);
            sp.KeepShadowDashForm(shadowTicks: 6, fullImmuneTicks: 8, pureShadowFade: true);

            float stepPx = BlinkDistPx / BlinkTicks;
            var res = MeleeMotionHelper.SafeStepMove(owner, _blinkDir * stepPx, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = new Vector2(res.HitWallX ? 0f : _blinkDir.X * 6.5f, res.HitWallY ? 0f : _blinkDir.Y * 4.5f);
            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);
            Projectile.Center = owner.MountedCenter;

            // Shadow Graze Parry: блинк сквозь вражеский прожектайл продлевает Awakening на +5с (до 15с)!
            if (!_grazeParried && Projectile.owner == Main.myPlayer)
            {
                Rectangle grazeBox = owner.Hitbox;
                grazeBox.Inflate(34, 34);
                for (int i = 0; i < Main.maxProjectiles; i++)
                {
                    Projectile hostile = Main.projectile[i];
                    if (hostile.active && hostile.hostile && hostile.damage > 0 && grazeBox.Intersects(hostile.Hitbox))
                    {
                        _grazeParried = true;
                        int nextSt = Math.Clamp((int)MathF.Ceiling(Math.Min(ShadowStepPlayer.MaxAwakeningTicks, sp.AwakeningTicksLeft + ShadowStepPlayer.TicksPerAwakeningStack) / (float)ShadowStepPlayer.TicksPerAwakeningStack), 1, ShadowStepPlayer.MaxAwakeningStacks);
                        sp.ExtendAwakeningDuration(owner.MountedCenter, $"SHADOW PARRY! +4s ({nextSt}/{ShadowStepPlayer.MaxAwakeningStacks})");
                        break;
                    }
                }
                if (!_grazeParried)
                {
                    for (int i = 0; i < Main.maxNPCs; i++)
                    {
                        NPC npc = Main.npc[i];
                        if (ShadowStepPlayer.IsProjectileLikeNPC(npc) && grazeBox.Intersects(npc.Hitbox))
                        {
                            _grazeParried = true;
                            int nextSt = Math.Clamp((int)MathF.Ceiling(Math.Min(ShadowStepPlayer.MaxAwakeningTicks, sp.AwakeningTicksLeft + ShadowStepPlayer.TicksPerAwakeningStack) / (float)ShadowStepPlayer.TicksPerAwakeningStack), 1, ShadowStepPlayer.MaxAwakeningStacks);
                            sp.ExtendAwakeningDuration(owner.MountedCenter, $"SHADOW PARRY! +4s ({nextSt}/{ShadowStepPlayer.MaxAwakeningStacks})");
                            break;
                        }
                    }
                }
            }

            if (!Main.dedServ)
            {
                ShadowStepAfterglowSystem.EmitSmokePlume(
                    owner.MountedCenter + Main.rand.NextVector2Circular(16f, 16f),
                    -_blinkDir * Main.rand.NextFloat(2.5f, 6.0f) + new Vector2(0f, Main.rand.NextFloat(-1.4f, 0.5f)),
                    startDiam: 98f, endDiam: 210f, flowDir: _blinkDir,
                    startOpacity: 0.96f, intensity: 1.0f, maxAge: 40
                );
            }

            if (_phaseTicks >= BlinkTicks || res.ActualDelta.LengthSquared() < 2f)
            {
                // Оставляем на месте блинка гигантский разрезанный коридор тьмы ShadowStepBlinkRift.fx!
                if (!Main.dedServ)
                    ShadowStepAfterglowSystem.EmitBlinkRift(_blinkStart, owner.MountedCenter, baseWidth: 168f, startOpacity: 0.98f, maxAge: 38);

                _phase = Phase.VerticalSlash1;
                _phaseTicks = 0;
                Projectile.ResetLocalNPCHitImmunity();

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.32f, Volume = 1.0f }, owner.MountedCenter);
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.18f, Volume = 0.85f }, owner.MountedCenter);
                    EffectDrawing.SpawnShadowBlackNeedleWave(owner.MountedCenter, 24, 12f, 48f, 1.48f);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                            owner.MountedCenter, Vector2.UnitY, 6.5f, 10f, 10, 1100f
                        ));
                    }
                }
            }
            return;
        }

        // =====================================================================
        // ФАЗА 2 & 3: МОЩНЕЙШИЙ ДВОЙНОЙ ВЕРТИКАЛЬНЫЙ УДАР (СВЕРХУ-ВНИЗ + СНИЗУ-ВВЕРХ!)
        // =====================================================================
        _phaseTicks++;
        owner.ChangeDir(_facing);
        owner.velocity *= 0.80f;
        sp.KeepShadowDashForm(shadowTicks: 4, fullImmuneTicks: 4, pureShadowFade: false);

        float fwd = _facing > 0 ? 0f : MathHelper.Pi;
        bool isFirst = _phase == Phase.VerticalSlash1;
        int dur = isFirst ? FirstVerticalTicks : SecondVerticalTicks;
        float st = MathHelper.Clamp(_phaseTicks / (float)dur, 0f, 1f);
        float ease = EaseOutExpo(st);

        if (isFirst)
        {
            // 1-й вертикальный удар: сверху вниз правой рукой!
            _bladeAngA = fwd + MathHelper.Lerp(-2.45f, 2.35f, ease) * _facing;
            _bladeAngB = fwd + 2.15f * _facing;
        }
        else
        {
            // 2-й вертикальный удар: сокрушительный обратный разрез снизу вверх обеими руками!
            _bladeAngA = fwd + MathHelper.Lerp(2.35f, -2.55f, ease) * _facing;
            _bladeAngB = fwd + MathHelper.Lerp(2.55f, -2.35f, ease) * _facing;
        }

        float fArm = _bladeAngA - MathHelper.PiOver2;
        float bArm = _bladeAngB - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, fArm);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, bArm);

        Vector2 fHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, fArm);
        Vector2 bHand = owner.GetBackHandPosition(Player.CompositeArmStretchAmount.Full, bArm);
        Projectile.Center = owner.MountedCenter;

        bool flipF = isFirst ? (_facing < 0) : (_facing > 0);
        bool flipB = !flipF;
        const float tipAng = -0.7441f;
        sp.ReportDualPose(
            fHand, _bladeAngA + (flipF ? tipAng : -tipAng), flipF,
            bHand, _bladeAngB + (flipB ? tipAng : -tipAng), flipB,
            scale: 0.288f, glow: 2.55f
        );

        if (!Main.dedServ && _phaseTicks % 2 == 0)
        {
            Vector2 tip = owner.MountedCenter + _bladeAngA.ToRotationVector2() * (VerticalReachPx * 0.90f);
            ShadowStepAfterglowSystem.EmitSmokePlume(
                tip, new Vector2(0f, -1.6f),
                startDiam: 74f, endDiam: 175f, flowDir: new Vector2(0f, -1f),
                startOpacity: 0.92f, intensity: 1.0f, maxAge: 38
            );
        }

        if (_phaseTicks >= dur)
        {
            int sDir = isFirst ? _facing : -_facing;
            if (!Main.dedServ)
            {
                ShadowStepAfterglowSystem.EmitSlash(
                    pivotWorld: owner.MountedCenter,
                    driftVel: new Vector2(_facing * 0.8f, -0.6f),
                    radiusPx: VerticalReachPx,
                    angle: _bladeAngA,
                    angularDrift: sDir * 0.055f,
                    swingDir: sDir,
                    arcLength: 4.85f,
                    ellipseRot: 0f,
                    scaleY: 1.0f,
                    startOpacity: 0.96f,
                    awakened01: 1.0f,
                    seed: Projectile.identity * (isFirst ? 5.1f : 11.9f),
                    maxAge: 42
                );
            }

            if (isFirst)
            {
                _phase = Phase.VerticalSlash2;
                _phaseTicks = 0;
                Projectile.ResetLocalNPCHitImmunity(); // 2-й вертикальный удар снова бьёт и снова спавнит клонов!
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.18f, Volume = 1.0f }, owner.MountedCenter);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                            owner.MountedCenter, -Vector2.UnitY, 7.6f, 10f, 11, 1150f
                        ));
                    }
                }
            }
            else
            {
                Projectile.Kill();
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        if (_phase == Phase.Blink)
        {
            // Живой разрезаемый коридор тьмы прямо во время блинка!
            EffectDrawing.DrawShadowStepBlinkRift(
                Main.spriteBatch,
                _blinkStart,
                owner.MountedCenter + _blinkDir * 24f,
                widthPx: 162f,
                opacity: 0.98f,
                age01: 0.05f,
                seed: Projectile.identity * 4.7f
            );
            return false;
        }

        bool isFirst = _phase == Phase.VerticalSlash1;
        int dur = isFirst ? FirstVerticalTicks : SecondVerticalTicks;
        float st = MathHelper.Clamp(_phaseTicks / (float)dur, 0f, 1f);
        float fade = 1f - st * st * 0.65f;
        int sDir = isFirst ? _facing : -_facing;

        // Колоссальный вертикальный разрез ShadowStepSlash.fx (scaleY = 1.0f)!
        EffectDrawing.DrawShadowStepSlash(
            Main.spriteBatch,
            pivotWorld: owner.MountedCenter,
            radiusPx: VerticalReachPx,
            currentAngle: _bladeAngA,
            swingDirection: sDir,
            arcLengthRadians: 4.90f,
            ellipseRotation: 0f,
            scaleY: 1.0f,
            opacity: fade,
            disperse01: st * 0.18f,
            awakened01: 1.0f,
            seed: Projectile.identity * (isFirst ? 5.1f : 11.9f)
        );

        EffectDrawing.DrawShadowStepSlash(
            Main.spriteBatch,
            pivotWorld: owner.MountedCenter,
            radiusPx: VerticalReachPx * 0.85f,
            currentAngle: _bladeAngA - sDir * 0.28f,
            swingDirection: sDir,
            arcLengthRadians: 3.95f,
            ellipseRotation: 0f,
            scaleY: 1.0f,
            opacity: fade * 0.78f,
            disperse01: 0.14f + st * 0.26f,
            awakened01: 1.0f,
            seed: Projectile.identity * 17.3f
        );

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: (owner.MountedCenter + new Vector2(_facing * 95f, 0f)) - Main.screenPosition,
            forwardRotation: MathHelper.PiOver2,
            progress: st,
            maxLengthPx: 410f,
            maxThicknessPx: 22f,
            darkColor: VoidBlack,
            glowColor: SlateAsh,
            coreColor: ColdSilver,
            opacity: fade,
            crossRatio: 0.58f
        );

        return false;
    }
}

/// <summary>
/// Специальный теневой дэш Awakening (двойной A/D или кнопка дэша • КД 12 тиков / 0.20с — на 60% быстрее обычного!):
/// - Резкий, но компактный теневой рывок (220px за 6 тиков, анти-клип SafeStepMove, неуязвимая форма тени);
/// - Прямо во время дэша наносится компактная Criss-Cross (X-образная) атака двумя скрещёнными диагоналями
///   ShadowStepSlash.fx (компактный радиус 190px, 2 быстрых среза по 1.15x) + чёрные ParallaxNeedle и шлейф тьмы!
/// </summary>
public sealed class ShadowStepAwakenedDashHoldout : ModProjectile
{
    public override string Texture => ShadowStep.AssetPath;

    private const int DashTicks = 6;
    private const int TotalTicks = 8;
    private const float DashDistPx = 220f;
    private const float CrissCrossRadiusPx = 190f;

    private static readonly Color VoidBlack = new(3, 4, 8);
    private static readonly Color SlateAsh = new(142, 160, 186);
    private static readonly Color ColdSilver = new(238, 246, 255);

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private int _facing = 1;
    private Vector2 _startWorld;
    private Vector2 _dashDir = Vector2.UnitX;
    private float _dashAngle;
    private float _slashAngA;
    private float _slashAngB;
    private float _planeA;
    private float _planeB;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 900;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 4; // Двойной Criss-Cross X-удар!
        Projectile.timeLeft = TotalTicks + 2;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= 1 && _age <= DashTicks + 1) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        // Компактная зона Criss-Cross атаки (заметно уже основных 375–465px ЛКМ/ПКМ разрезов!)
        Vector2 focus = owner.MountedCenter + _dashDir * 24f;
        Vector2 near = Vector2.Clamp(focus, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, focus) <= CrissCrossRadiusPx * CrissCrossRadiusPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.15f; // 2 хита X-среза = 2.30x суммарно!
        modifiers.ArmorPenetration += 28;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<ShadowStepPlayer>().RegisterHitForAwakening();

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnShadowBlackNeedleWave(target.Center, 12, 10f, 34f, 1.22f, coneAngle: _dashAngle, coneSpread: 1.15f);
            ShadowStepAfterglowSystem.EmitSmokePlume(
                target.Center, _dashDir * 2.2f + new Vector2(0f, -0.7f),
                startDiam: 54f, endDiam: 126f, flowDir: _dashDir,
                startOpacity: 0.88f, intensity: 0.94f, maxAge: 26
            );
        }
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -9.2f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var sp = owner.GetModPlayer<ShadowStepPlayer>();

        if (_age == 0)
        {
            _startWorld = owner.MountedCenter;
            _dashDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _dashAngle = _dashDir.ToRotation();
            _facing = _dashDir.X >= 0f ? 1 : -1;
            _planeA = _dashAngle + 0.66f * _facing; // +38° диагональ X-креста
            _planeB = _dashAngle - 0.66f * _facing; // -38° диагональ X-креста

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.28f, Volume = 0.92f }, _startWorld);
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.15f, Volume = 0.62f }, _startWorld);
                EffectDrawing.SpawnShadowBlackNeedleWave(_startWorld, 16, 11f, 38f, 1.25f, coneAngle: _dashAngle + MathHelper.Pi, coneSpread: 0.85f);
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, TotalTicks - _age + 1);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (_age <= DashTicks)
        {
            sp.KeepShadowDashForm(shadowTicks: 5, fullImmuneTicks: 7, pureShadowFade: false);

            float stepPx = DashDistPx / DashTicks;
            var res = MeleeMotionHelper.SafeStepMove(owner, _dashDir * stepPx, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = new Vector2(res.HitWallX ? 0f : _dashDir.X * 7.5f, res.HitWallY ? 0f : _dashDir.Y * 3.8f);
            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);

            if (!Main.dedServ)
            {
                ShadowStepAfterglowSystem.EmitSmokePlume(
                    owner.MountedCenter + Main.rand.NextVector2Circular(10f, 12f),
                    -_dashDir * Main.rand.NextFloat(2.0f, 4.5f) + new Vector2(0f, -0.8f),
                    startDiam: 66f, endDiam: 142f, flowDir: _dashDir,
                    startOpacity: 0.92f, intensity: 0.98f, maxAge: 28
                );
            }
        }
        else
        {
            owner.velocity *= 0.78f;
        }

        // Одновременный скрещённый Criss-Cross X-удар двумя кинжалами прямо во время рывка!
        float t = MathHelper.Clamp(_age / (float)TotalTicks, 0f, 1f);
        float ease = EaseOutExpo(t);
        _slashAngA = _dashAngle + MathHelper.Lerp(-1.95f, 1.95f, ease) * _facing;
        _slashAngB = _dashAngle + MathHelper.Lerp(1.95f, -1.95f, ease) * _facing;

        float visA = MathF.Atan2(MathF.Sin(_slashAngA - _planeA) * 0.50f, MathF.Cos(_slashAngA - _planeA)) + _planeA;
        float visB = MathF.Atan2(MathF.Sin(_slashAngB - _planeB) * 0.50f, MathF.Cos(_slashAngB - _planeB)) + _planeB;

        float fArm = visA - MathHelper.PiOver2;
        float bArm = visB - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, fArm);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, bArm);

        Vector2 fHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, fArm);
        Vector2 bHand = owner.GetBackHandPosition(Player.CompositeArmStretchAmount.Full, bArm);
        Projectile.Center = owner.MountedCenter;

        bool flipF = _facing < 0;
        bool flipB = _facing > 0;
        const float tipAng = -0.7441f;
        sp.ReportDualPose(
            fHand, visA + (flipF ? tipAng : -tipAng), flipF,
            bHand, visB + (flipB ? tipAng : -tipAng), flipB,
            scale: 0.272f, glow: 2.35f
        );

        if (_age >= TotalTicks)
        {
            if (!Main.dedServ)
            {
                Vector2 focus = owner.MountedCenter + _dashDir * 16f;
                ShadowStepAfterglowSystem.EmitBlinkRift(_startWorld, owner.MountedCenter, baseWidth: 82f, startOpacity: 0.90f, maxAge: 22);
                ShadowStepAfterglowSystem.EmitSlash(
                    focus, _dashDir * 0.9f + new Vector2(0f, -0.4f), CrissCrossRadiusPx, _slashAngA,
                    _facing * 0.06f, _facing, 3.65f, _planeA, 0.50f,
                    0.90f, 1.0f, Projectile.identity * 4.3f, maxAge: 24
                );
                ShadowStepAfterglowSystem.EmitSlash(
                    focus, _dashDir * 0.9f + new Vector2(0f, -0.4f), CrissCrossRadiusPx, _slashAngB,
                    -_facing * 0.06f, -_facing, 3.65f, _planeB, 0.50f,
                    0.90f, 1.0f, Projectile.identity * 9.7f, maxAge: 24
                );
            }
            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        float t = MathHelper.Clamp(_age / (float)TotalTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        Vector2 focus = owner.MountedCenter + _dashDir * 18f;

        // 1. Тонкий резкий коридор тьмы на дистанции 220px рывка
        EffectDrawing.DrawShadowStepBlinkRift(
            Main.spriteBatch,
            _startWorld,
            owner.MountedCenter + _dashDir * 16f,
            widthPx: 84f,
            opacity: 0.92f * (1f - t * 0.35f),
            age01: t * 0.25f,
            seed: Projectile.identity * 5.3f
        );

        // 2. Компактный скрещённый Criss-Cross (X-удар) двумя дугами ShadowStepSlash.fx!
        EffectDrawing.DrawShadowStepSlash(
            Main.spriteBatch, focus, CrissCrossRadiusPx, _slashAngA, _facing, 3.70f,
            _planeA, 0.50f, env * 0.95f, t * 0.18f, 1.0f, Projectile.identity * 4.3f
        );
        EffectDrawing.DrawShadowStepSlash(
            Main.spriteBatch, focus, CrissCrossRadiusPx, _slashAngB, -_facing, 3.70f,
            _planeB, 0.50f, env * 0.95f, t * 0.18f, 1.0f, Projectile.identity * 9.7f
        );

        // 3. Чёткая X-вспышка в точке скрещивания клинков
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: (focus + _dashDir * 52f) - Main.screenPosition,
            forwardRotation: _dashAngle + 0.785f,
            progress: t,
            maxLengthPx: 215f,
            maxThicknessPx: 14f,
            darkColor: VoidBlack,
            glowColor: SlateAsh,
            coreColor: ColdSilver,
            opacity: env,
            crossRatio: 0.94f
        );

        return false;
    }
}
