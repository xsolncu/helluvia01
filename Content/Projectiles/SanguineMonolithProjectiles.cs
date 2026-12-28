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
/// Длинная самонаводящаяся кровавая игла (25% урона ЛКМ) со шлейфом жидкой крови:
/// спавнится на Criss-Cross (12 игл), Конусе (8 игл вокруг цели) и 3D Kill Aura (20 игл вокруг игрока)!
/// </summary>
public sealed class SanguineBloodNeedle : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;

    private static readonly Color ClotDark = new(6, 0, 2);
    private static readonly Color ArterialRed = new(134, 6, 14);
    private static readonly Color WetSpec = new(224, 48, 56);

    private int PreferredNpcIdx => (int)Projectile.ai[0];

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 750;

    public override void SetDefaults()
    {
        Projectile.width = 18;
        Projectile.height = 18;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.timeLeft = 170;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 24;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<SanguineMonolithPlayer>().RegisterBloodFromHit(target, target.Center, gainMultiplier: 0.22f);

        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<SanguineMonolith>());
    }

    private NPC? FindTarget()
    {
        if (PreferredNpcIdx >= 0 && PreferredNpcIdx < Main.maxNPCs)
        {
            NPC pref = Main.npc[PreferredNpcIdx];
            if (pref.active && !pref.friendly && !pref.dontTakeDamage && pref.life > 0)
                return pref;
        }

        NPC? best = null;
        float bestSq = 1050f * 1050f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || !n.CanBeChasedBy(Projectile))
                continue;
            float dSq = Vector2.DistanceSquared(Projectile.Center, n.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = n;
            }
        }
        return best;
    }

    public override void AI()
    {
        _age++;

        if (_age >= 10)
        {
            NPC? target = FindTarget();
            if (target != null)
            {
                Vector2 want = (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 19.5f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, want, 0.095f);
            }
            else
            {
                Projectile.velocity *= 0.99f;
            }
        }
        else
        {
            Projectile.velocity *= 0.94f;
        }

        if (Projectile.velocity.LengthSquared() > 0.2f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.85f, 0.10f, 0.14f));
            if (_age % 5 == 0)
            {
                ParticleSystem.Spawn(
                    EffectDrawing.SanguineMonolithOrbParticle,
                    Projectile.Center,
                    -Projectile.velocity * 0.15f,
                    scaleMult: 0.52f,
                    lifetimeOverride: 11
                );
            }
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 7, 7f, 22f, ArterialRed, WetSpec, 0.89f, 5, 11, 0.95f);
            ParticleSystem.SpawnBurst(EffectDrawing.SanguineMonolithOrbParticle, Projectile.Center, 5, 2.5f, 9f, 0.62f, 1.15f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fade = Math.Clamp(Projectile.timeLeft / 12f, 0f, 1f);
        if (_trailCount >= 3)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                13f * fade, ClotDark, ArterialRed, WetSpec, 0.92f * fade, 0.68f
            );
        }

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Surface(ClotDark, 0.90f * fade), Projectile.rotation, diamond.Size() * 0.5f, new Vector2(58f / diamond.Width, 11f / diamond.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Emission(ArterialRed, 1.15f * fade), Projectile.rotation, diamond.Size() * 0.5f, new Vector2(54f / diamond.Width, 8f / diamond.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Emission(WetSpec, 1.05f * fade), Projectile.rotation, diamond.Size() * 0.5f, new Vector2(36f / diamond.Width, 3.6f / diamond.Height), SpriteEffects.None, 0f);
        return false;
    }
}

/// <summary>
/// Базовые 3 удара ЛКМ Sanguine Monolith (0–20%+ крови):
/// Шаг 0 = Вертикальный -> Шаг 1 = Горизонтальный -> Шаг 2 = Диагональный!
/// Гораздо компактнее по радиусу (~215–225px), строго закреплённый pivot и ZERO дрейфа шлейфа!
/// </summary>
public sealed class SanguineComboHoldout : ModProjectile
{
    public override string Texture => SanguineMonolith.AssetPath;

    private static readonly Color ClotDark = new(6, 0, 2);
    private static readonly Color ArterialRed = new(134, 6, 14);
    private static readonly Color WetSpec = new(224, 48, 56);

    private int ComboStep => (int)Projectile.ai[0]; // 0=Vertical, 1=Horizontal, 2=Diagonal
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(11, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _bladeAng;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.96f;

    private float ReachPx => ComboStep switch { 0 => 215f, 1 => 228f, _ => 222f };

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 700;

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
        return (t >= 0.12f && t <= 0.84f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 pivot = owner.MountedCenter;
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;
        Vector2 local = d.RotatedBy(-_planeRot);
        float r = ReachPx;
        float ry = r * MathF.Max(0.46f, _scaleY + 0.12f);
        return (local.X * local.X) / (r * r) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.00f + ComboStep * 0.08f;
        modifiers.ArmorPenetration += 24;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<SanguineMonolithPlayer>().RegisterBloodFromHit(target, target.Center, 1.0f);

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 10, 9f, 32f, ArterialRed, WetSpec, 0.89f, 6, 14, 1.15f);
            ParticleSystem.SpawnBurst(EffectDrawing.SanguineMonolithOrbParticle, target.Center, 6, 3.5f, 12f, 0.72f, 1.25f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 3)
            return;
        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        SanguineMonolithAfterglowSystem.EmitSlash(
            owner.MountedCenter, ReachPx, _bladeAng, _swingDir,
            3.95f, _planeRot, _scaleY, opacity: 0.84f, heat: 0.82f, detailScale: 1.05f, maxAge: 14
        );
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

        var sp = owner.GetModPlayer<SanguineMonolithPlayer>();

        // Мгновенный срыв базового удара в Кровавый Щит по ПКМ!
        if (_age >= 2 && Projectile.owner == Main.myPlayer && Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface && sp.BloodPercent > 0.1f)
        {
            owner.GetModPlayer<MeleeComboPlayer>().ResetCombo();
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                owner.MountedCenter,
                (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction),
                ModContent.ProjectileType<SanguineBloodShieldHoldout>(),
                Projectile.damage,
                Projectile.knockBack,
                Projectile.owner,
                ai0: ItemType
            );
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            if (ComboStep == 0)
            {
                // 1) Вертикальный сверху вниз
                _swingDir = _facing;
                _planeRot = _aimAngle;
                _scaleY = 0.96f;
                _startAng = _aimAngle - 2.15f * _swingDir;
            }
            else if (ComboStep == 1)
            {
                // 2) Горизонтальный 2.5D
                _swingDir = -_facing;
                _planeRot = _aimAngle + 0.08f * _facing;
                _scaleY = 0.40f;
                _startAng = _aimAngle - 2.25f * _swingDir;
            }
            else
            {
                // 3) Диагональный 2.5D (+38°)
                _swingDir = _facing;
                _planeRot = _aimAngle + 0.66f * _facing;
                _scaleY = 0.48f;
                _startAng = _aimAngle - 2.25f * _swingDir;
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.28f + ComboStep * 0.08f, Volume = 0.90f }, owner.MountedCenter);
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float ease = EaseOutExpo(t);
        _bladeAng = _startAng + _swingDir * 4.30f * ease;

        float visAng = MathF.Atan2(MathF.Sin(_bladeAng - _planeRot) * _scaleY, MathF.Cos(_bladeAng - _planeRot)) + _planeRot;
        float armRot = visAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * _facing);

        Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
        Projectile.Center = owner.MountedCenter;

        bool flip = _swingDir < 0;
        const float tipAng = -0.7886f;
        sp.ReportActivePose(hand, visAng + (flip ? tipAng : -tipAng), flip, scale: 0.60f, glow: 2.05f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);

        EffectDrawing.DrawSanguineSlash25D(
            Main.spriteBatch,
            pivotWorld: owner.MountedCenter,
            radiusPx: ReachPx,
            currentAngle: _bladeAng,
            swingDirection: _swingDir,
            arcLengthRadians: 4.05f,
            ellipseRotation: _planeRot,
            scaleY: _scaleY,
            opacity: env * 0.95f,
            heat01: 0.80f,
            seed: Projectile.identity * 5.3f + ComboStep * 7.1f,
            detailScale: 1.05f
        );

        float la = _bladeAng - _planeRot;
        Vector2 tip = owner.MountedCenter + new Vector2(MathF.Cos(la) * (ReachPx * 0.93f), MathF.Sin(la) * (ReachPx * 0.93f) * _scaleY).RotatedBy(_planeRot);
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: tip - Main.screenPosition,
            forwardRotation: _bladeAng,
            progress: 0.22f,
            maxLengthPx: 125f * env,
            maxThicknessPx: 10f,
            darkColor: ClotDark,
            glowColor: ArterialRed,
            coreColor: WetSpec,
            opacity: 0.90f * env,
            crossRatio: 0.60f
        );

        return false;
    }
}

/// <summary>
/// Шаг 4 комбо (20–40%+ крови):
/// Двойной удар: 360° разрез (255px) -> мгновенный горизонтальный 360° с +20% радиуса (306px)!
/// Оба удара накладывают Primordial Flame!
/// </summary>
public sealed class SanguineDouble360Holdout : ModProjectile
{
    public override string Texture => SanguineMonolith.AssetPath;

    private static readonly Color ClotDark = new(6, 0, 2);
    private static readonly Color ArterialRed = new(156, 12, 16);
    private static readonly Color WetSpec = new(235, 86, 56);

    private const float FirstRadiusPx = 255f;
    private const float SecondHorizontalRadiusPx = 306f; // Ровно +20% к радиусу поражения!

    private int ItemType => (int)Projectile.ai[0];
    private int PhaseDur => Math.Max(9, (int)Projectile.ai[1] - 3);

    private int _phase; // 0 = первый 360°, 1 = мгновенный горизонтальный 360° (+20% радиуса)!
    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _bladeAng;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.72f;

    private float CurrentRadius => _phase == 0 ? FirstRadiusPx : SecondHorizontalRadiusPx;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 950;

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
        Projectile.timeLeft = 40;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= 1 && _age <= PhaseDur - 1) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 near = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 local = (near - owner.MountedCenter).RotatedBy(-_planeRot);
        float r = CurrentRadius;
        float ry = r * MathF.Max(0.46f, _scaleY + 0.14f);
        return (local.X * local.X) / (r * r) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= _phase == 1 ? 1.38f : 1.18f;
        modifiers.ArmorPenetration += 28;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            owner.GetModPlayer<SanguineMonolithPlayer>().RegisterBloodFromHit(target, target.Center, 1.0f);
            // Накладывает Primordial Flame!
            PrimordialFlameSystem.ApplyPrimordialFlame(
                target,
                owner,
                stacks: _phase == 1 ? 4 : 3,
                durationTicks: 5 * 60,
                weaponPotency: 1.25f,
                sourceClass: ModContent.GetInstance<OccultDamageClass>()
            );
        }

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 14, 10f, 36f, ArterialRed, WetSpec, 0.89f, 7, 15, 1.25f);
            ParticleSystem.SpawnBurst(EffectDrawing.SanguineMonolithOrbParticle, target.Center, 8, 4f, 14f, 0.80f, 1.40f);
        }
    }

    private void SetupPhase(Player owner, int phase)
    {
        _phase = phase;
        _age = 0;
        Projectile.ResetLocalNPCHitImmunity();

        _swingDir = phase == 0 ? _facing : -_facing;
        _planeRot = phase == 0 ? (_aimAngle - 0.32f * _facing) : (_aimAngle + 0.06f * _facing);
        _scaleY = phase == 0 ? 0.72f : 0.42f;
        float span = MathHelper.TwoPi * 0.98f;
        _startAng = _aimAngle - _swingDir * (span - 0.30f);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = phase == 0 ? -0.22f : -0.10f, Volume = 0.96f }, owner.MountedCenter);
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = phase == 0 ? 0.15f : 0.0f, Volume = 0.58f }, owner.MountedCenter);
            EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, phase == 1 ? 20 : 12, 10f, 38f, ArterialRed, WetSpec, 0.89f, 7, 15, 1.28f);
        }
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -8.5f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        if (_phase == 0 && _age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            SetupPhase(owner, 0);
        }

        _age++;
        Projectile.timeLeft = 10;
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float t = MathHelper.Clamp(_age / (float)PhaseDur, 0f, 1f);
        _bladeAng = _startAng + _swingDir * (MathHelper.TwoPi * 0.98f) * EaseOutExpo(t);

        float visAng = MathF.Atan2(MathF.Sin(_bladeAng - _planeRot) * _scaleY, MathF.Cos(_bladeAng - _planeRot)) + _planeRot;
        float armRot = visAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * _facing);

        Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
        Projectile.Center = owner.MountedCenter;
        bool flip = _swingDir < 0;
        owner.GetModPlayer<SanguineMonolithPlayer>().ReportActivePose(hand, visAng + (flip ? -0.7886f : 0.7886f), flip, scale: 0.62f, glow: 2.40f);

        if (_age >= PhaseDur)
        {
            if (!Main.dedServ)
            {
                SanguineMonolithAfterglowSystem.EmitSlash(
                    owner.MountedCenter, CurrentRadius, _bladeAng, _swingDir,
                    5.70f, _planeRot, _scaleY, opacity: 0.88f, heat: 0.95f, detailScale: 1.15f, maxAge: 16
                );
            }

            if (_phase == 0)
                SetupPhase(owner, 1);
            else
                Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        float t = MathHelper.Clamp(_age / (float)PhaseDur, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);

        EffectDrawing.DrawSanguineSlash25D(
            Main.spriteBatch, owner.MountedCenter, CurrentRadius, _bladeAng, _swingDir,
            5.75f, _planeRot, _scaleY, env * 0.98f, 0.95f, Projectile.identity * 4.7f + _phase * 11.3f, detailScale: 1.15f
        );

        return false;
    }
}

/// <summary>
/// Шаг 5 комбо (40–60%+ крови):
/// Двойной X-разрез Criss-Cross + 12 длинных самонаводящихся игл крови (25% урона ЛКМ каждая)!
/// </summary>
public sealed class SanguineCrissCrossHoldout : ModProjectile
{
    public override string Texture => SanguineMonolith.AssetPath;

    private static readonly Color ClotDark = new(6, 0, 2);
    private static readonly Color ArterialRed = new(136, 6, 14);
    private static readonly Color WetSpec = new(224, 48, 56);

    private const float RadiusPx = 275f;

    private int ItemType => (int)Projectile.ai[0];
    private int DurationTicks => Math.Max(12, (int)Projectile.ai[1]);

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _planeA;
    private float _planeB;
    private float _angA;
    private float _angB;
    private bool _needlesFired;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 950;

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
        Projectile.localNPCHitCooldown = 5; // 2 хита X-среза!
        Projectile.timeLeft = 24;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= 2 && _age <= DurationTicks - 2) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 near = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, owner.MountedCenter) <= RadiusPx * RadiusPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 0.92f; // 2 хита Criss-Cross + 12 игл крови!
        modifiers.ArmorPenetration += 30;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<SanguineMonolithPlayer>().RegisterBloodFromHit(target, target.Center, 0.85f);

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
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

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            _planeA = _aimAngle + 0.66f * _facing;
            _planeB = _aimAngle - 0.66f * _facing;
            Projectile.timeLeft = DurationTicks;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.05f, Volume = 0.96f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + _aimDir * 44f, 20, 11f, 40f, ArterialRed, WetSpec, 0.89f, 7, 16, 1.32f);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // Запускаем ровно 12 длинных самонаводящихся игл крови (25% урона ЛКМ каждая)!
        if (!_needlesFired && t >= 0.25f)
        {
            _needlesFired = true;
            if (Projectile.owner == Main.myPlayer)
            {
                int needleType = ModContent.ProjectileType<SanguineBloodNeedle>();
                int needleDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.25f));
                const int needleCount = 12;

                for (int i = 0; i < needleCount; i++)
                {
                    float spread = MathHelper.Lerp(-1.15f, 1.15f, i / (float)(needleCount - 1));
                    Vector2 vel = (_aimAngle + spread).ToRotationVector2() * Main.rand.NextFloat(14f, 20f);
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        owner.MountedCenter + _aimDir * 24f,
                        vel,
                        needleType,
                        needleDmg,
                        2.5f,
                        Projectile.owner,
                        ai0: -1
                    );
                }
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item17 with { Pitch = -0.25f, Volume = 0.85f }, owner.MountedCenter);
        }

        float ease = EaseOutExpo(t);
        _angA = _aimAngle + MathHelper.Lerp(-2.15f, 2.15f, ease) * _facing;
        _angB = _aimAngle + MathHelper.Lerp(2.15f, -2.15f, ease) * _facing;

        float visA = MathF.Atan2(MathF.Sin(_angA - _planeA) * 0.48f, MathF.Cos(_angA - _planeA)) + _planeA;
        float armRot = visA - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * _facing);

        Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
        Projectile.Center = owner.MountedCenter;
        bool flip = _facing < 0;
        owner.GetModPlayer<SanguineMonolithPlayer>().ReportActivePose(hand, visA + (flip ? -0.7886f : 0.7886f), flip, scale: 0.62f, glow: 2.45f);

        if (_age >= DurationTicks && !Main.dedServ)
        {
            SanguineMonolithAfterglowSystem.EmitSlash(owner.MountedCenter, RadiusPx, _angA, _facing, 4.05f, _planeA, 0.48f, 0.86f, 0.90f, 1.10f, 15);
            SanguineMonolithAfterglowSystem.EmitSlash(owner.MountedCenter, RadiusPx, _angB, -_facing, 4.05f, _planeB, 0.48f, 0.86f, 0.90f, 1.10f, 15);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);

        EffectDrawing.DrawSanguineSlash25D(Main.spriteBatch, owner.MountedCenter, RadiusPx, _angA, _facing, 4.10f, _planeA, 0.48f, env * 0.96f, 0.92f, Projectile.identity * 4.3f, 1.10f);
        EffectDrawing.DrawSanguineSlash25D(Main.spriteBatch, owner.MountedCenter, RadiusPx, _angB, -_facing, 4.10f, _planeB, 0.48f, env * 0.96f, 0.92f, Projectile.identity * 9.7f, 1.10f);

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: (owner.MountedCenter + _aimDir * 72f) - Main.screenPosition,
            forwardRotation: _aimAngle + 0.785f,
            progress: t,
            maxLengthPx: 265f,
            maxThicknessPx: 16f,
            darkColor: ClotDark,
            glowColor: ArterialRed,
            coreColor: WetSpec,
            opacity: env,
            crossRatio: 0.94f
        );

        return false;
    }
}

/// <summary>
/// Шаг 6 комбо (60–80%+ крови):
/// Мощный огромный конусообразный выпад вперёд на всю длину экрана (1120px) и большой ширины (±0.54 рад):
/// при попадании снижает броню цели на 15% на 12 сек и спавнит вокруг цели 8 самонаводящихся игл крови!
/// </summary>
public sealed class SanguineBloodConeHoldout : ModProjectile
{
    public override string Texture => SanguineMonolith.AssetPath;

    private const float FullScreenConeLenPx = 1120f;
    private const float ConeHalfAngleRad = 0.54f; // Широкий конус (~62° полный угол!)

    private static readonly Color ClotDark = new(6, 0, 2);
    private static readonly Color ArterialRed = new(136, 6, 14);
    private static readonly Color WetSpec = new(224, 48, 56);

    private int ItemType => (int)Projectile.ai[0];
    private int DurationTicks => Math.Max(16, (int)Projectile.ai[1] + 2);

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private Vector2 _originWorld;
    private int _spawnedTargetRings;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;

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
        Projectile.timeLeft = 26;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= 2 && _age <= DurationTicks - 4) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 near = Vector2.Clamp(_originWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 toTarget = near - _originWorld;
        float dist = toTarget.Length();
        if (dist > FullScreenConeLenPx)
            return false;
        if (dist < 64f)
            return true;

        float angDiff = MathF.Abs(MathHelper.WrapAngle(toTarget.ToRotation() - _aimAngle));
        return angDiff <= ConeHalfAngleRad + 0.08f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 2.15f;
        modifiers.ArmorPenetration += 36;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<SanguineMonolithPlayer>().RegisterBloodFromHit(target, target.Center, 1.15f);

        // Снижает броню цели на 15% на 12 секунд!
        if (target.TryGetGlobalNPC(out SanguineArmorShredGlobalNPC shred))
            shred.ApplyArmorShred(12 * 60);

        // Спавнит вокруг цели 8 самонаводящихся игл крови (до 3 колец = 24 иглы на залп)!
        if (Projectile.owner == Main.myPlayer && _spawnedTargetRings < 3)
        {
            _spawnedTargetRings++;
            int needleType = ModContent.ProjectileType<SanguineBloodNeedle>();
            int needleDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.25f));
            for (int i = 0; i < 8; i++)
            {
                float ang = (i / 8f) * MathHelper.TwoPi + Main.rand.NextFloat(-0.12f, 0.12f);
                Vector2 ringPos = target.Center + ang.ToRotationVector2() * 115f;
                Vector2 inwardVel = (target.Center - ringPos).SafeNormalize(Vector2.UnitX) * 16f;
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    ringPos,
                    inwardVel,
                    needleType,
                    needleDmg,
                    2.5f,
                    Projectile.owner,
                    ai0: target.whoAmI
                );
            }
        }

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 16, 11f, 40f, ArterialRed, WetSpec, 0.89f, 7, 16, 1.35f, coneAngle: _aimAngle, coneSpread: 1.4f);
            ParticleSystem.SpawnBurst(EffectDrawing.SanguineMonolithOrbParticle, target.Center, 10, 4f, 16f, 0.82f, 1.50f);
        }
    }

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
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.35f, Volume = 1.0f }, owner.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.20f, Volume = 0.90f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + _aimDir * 48f, 34, 14f, 56f, ArterialRed, WetSpec, 0.89f, 9, 19, 1.55f, coneAngle: _aimAngle, coneSpread: ConeHalfAngleRad * 1.8f);
                if (Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        owner.MountedCenter, _aimDir, 7.2f, 11f, 11, 1300f
                    ));
                }
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float thrust = t < 0.35f ? (1f - MathF.Pow(1f - t / 0.35f, 3f)) : (1f - (t - 0.35f) / 0.65f);
        float armRot = _aimAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * _facing);

        Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot) + _aimDir * MathHelper.Lerp(-12f, 28f, thrust);
        _originWorld = owner.MountedCenter + _aimDir * 24f;
        Projectile.Center = owner.MountedCenter;

        bool flip = _facing < 0;
        owner.GetModPlayer<SanguineMonolithPlayer>().ReportActivePose(hand, _aimAngle + (flip ? -0.7886f : 0.7886f), flip, scale: 0.66f, glow: 2.85f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(MathF.Min(1f, t * 1.08f) * MathHelper.Pi);

        // Гигантский полноэкранный кровавый конус SanguineBloodCone.fx (1120px длины, широкий угол!)
        EffectDrawing.DrawSanguineBloodCone(
            Main.spriteBatch,
            originWorld: _originWorld,
            rotation: _aimAngle,
            lengthPx: FullScreenConeLenPx,
            coneHalfAngleRad: ConeHalfAngleRad,
            progress01: t,
            opacity: 0.98f * MathF.Max(0.20f, env),
            seed: Projectile.identity * 5.7f
        );

        if (t < 0.75f)
        {
            float boltOp = (1f - t / 0.75f) * 0.92f;
            Vector2 p1 = _originWorld + _aimDir * (FullScreenConeLenPx * MathHelper.Lerp(0.45f, 0.98f, t));
            EffectDrawing.DrawUltraHDLightning(
                Main.spriteBatch, _originWorld - Main.screenPosition, p1 - Main.screenPosition,
                seed: Projectile.identity * 11.3f + MathF.Floor(Main.GlobalTimeWrappedHourly * 24f),
                thicknessPx: 4.2f * boltOp, maxDisplacementPx: 28f, opacity: boltOp,
                darkShadowColor: ClotDark, primaryGlowColor: ArterialRed, coreColor: WetSpec, spawnBranches: true
            );
        }

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: (_originWorld + _aimDir * 95f) - Main.screenPosition,
            forwardRotation: _aimAngle,
            progress: t,
            maxLengthPx: 360f,
            maxThicknessPx: 22f,
            darkColor: ClotDark,
            glowColor: ArterialRed,
            coreColor: WetSpec,
            opacity: env,
            crossRatio: 0.56f
        );

        return false;
    }
}

/// <summary>
/// Шаг 7 комбо (80–100% крови) — «3D KILL AURA 360°» (в духе Deicide!):
/// Полноэкранный 360°-удар (840px) с 5 одновременными 3D-наклонёнными вращающимися шлейфами крови,
/// 3D-гироскопами печатей, ударной волной, SapphireRays, багрово-чёрными молниями и 20 иглами вокруг игрока!
/// </summary>
public sealed class SanguineKillAura3DHoldout : ModProjectile
{
    public override string Texture => SanguineMonolith.AssetPath;

    private const float KillAuraRadiusPx = 840f;

    private static readonly Color ClotDark = new(5, 0, 2);
    private static readonly Color ArterialRed = new(142, 6, 14);
    private static readonly Color WetSpec = new(226, 50, 58);

    private static readonly EffectDrawing.BurningShockwaveProfile KillAuraWave =
        EffectDrawing.BurningShockwaveProfile.RubyConstellation with
        {
            CoreColor = WetSpec,
            MidColor = ArterialRed,
            TrailColor = ClotDark,
            StartRadiusPx = 32f,
            MaxRadiusPx = 820f,
            EdgeThicknessPx = 38f,
            TrailLengthPx = 195f,
            EdgeJaggednessPx = 28f,
            NoiseFrequency = 9.4f,
            TrailTurbulence = 0.80f,
            FlowSpeed = 6.8f,
            ExpandEasePower = 2.05f
        };

    private int ItemType => (int)Projectile.ai[0];
    private int DurationTicks => Math.Max(22, (int)Projectile.ai[1] + 7);

    private int _age;
    private int _facing = 1;
    private float _spinBase;
    private bool _needlesFired;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;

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
        Projectile.localNPCHitCooldown = 8; // 2–3 сокрушительных тика 3D Kill Aura!
        Projectile.timeLeft = 32;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= 2 && _age <= DurationTicks - 4) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 near = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, owner.MountedCenter) <= KillAuraRadiusPx * KillAuraRadiusPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.65f;
        modifiers.ArmorPenetration += 45;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<SanguineMonolithPlayer>().RegisterBloodFromHit(target, target.Center, 0.75f);

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
    }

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
            Projectile.timeLeft = DurationTicks;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.30f, Volume = 1.0f }, owner.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.28f, Volume = 0.96f }, owner.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.40f, Volume = 1.0f }, owner.MountedCenter);

                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 48, 14f, 64f, ArterialRed, WetSpec, 0.89f, 10, 22, 1.72f);
                ParticleSystem.SpawnBurst(EffectDrawing.SanguineMonolithOrbParticle, owner.MountedCenter, 28, 6f, 24f, 0.95f, 1.85f);
                ParticleSystem.SpawnBurst(EffectDrawing.SanguineMonolithShardParticle, owner.MountedCenter, 24, 6f, 24f, 0.90f, 1.75f);

                if (Projectile.owner == Main.myPlayer)
                {
                    CombatText.NewText(owner.Hitbox, WetSpec, "✦ SANGUINE KILL AURA ✦", dramatic: true);
                    WeaponScreenEffectSystem.TriggerFisheye(owner, owner.MountedCenter, -0.34f, 0.85f, 0.16f, owner.HeldItem, 0.95f);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        owner.MountedCenter, Vector2.UnitY, 10.5f, 12f, 15, 1600f
                    ));
                }
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // Спавним ровно 20 самонаводящихся игл крови кольцом вокруг игрока!
        if (!_needlesFired && _age >= 3)
        {
            _needlesFired = true;
            if (Projectile.owner == Main.myPlayer)
            {
                int needleType = ModContent.ProjectileType<SanguineBloodNeedle>();
                int needleDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.25f));
                const int needleCount = 20;

                for (int i = 0; i < needleCount; i++)
                {
                    float ang = (i / (float)needleCount) * MathHelper.TwoPi;
                    Vector2 spawnPos = owner.MountedCenter + ang.ToRotationVector2() * 64f;
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        spawnPos,
                        ang.ToRotationVector2() * Main.rand.NextFloat(16f, 22f),
                        needleType,
                        needleDmg,
                        3.0f,
                        Projectile.owner,
                        ai0: -1
                    );
                }
            }
        }

        _spinBase = _facing * MathHelper.TwoPi * 1.85f * (1f - MathF.Pow(1f - t, 2.2f));
        float armRot = _spinBase - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * _facing);

        Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
        Projectile.Center = owner.MountedCenter;
        bool flip = _facing < 0;
        owner.GetModPlayer<SanguineMonolithPlayer>().ReportActivePose(hand, _spinBase + (flip ? -0.7886f : 0.7886f), flip, scale: 0.68f, glow: 3.10f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Vector2 center = owner.MountedCenter;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float fade = 1f - t * t;
        float time = Main.GlobalTimeWrappedHourly;

        // 1. Полноэкранная ударная волна и лучи SapphireRays
        EffectDrawing.DrawBurningShockwave(Main.spriteBatch, center, t, in KillAuraWave, opacity: 1.15f);
        EffectDrawing.DrawSapphireRays(
            Main.spriteBatch, center - Main.screenPosition,
            diameterPx: MathHelper.Lerp(220f, 920f, t),
            rotation: time * 3.2f,
            outerColor: ClotDark, innerColor: ArterialRed, coreColor: WetSpec,
            intensity: 1.15f * fade, rayDensity: 1.65f, coreRadius: 0.16f
        );

        // 2. ПЯТЬ одновременных 3D-наклонённых орбитальных колец SanguineSlash25D (сфера 3D Kill Aura как у Deicide!)
        float rMain = KillAuraRadiusPx * MathHelper.Lerp(0.55f, 1.0f, 1f - MathF.Pow(1f - t, 2.8f));
        float[] rots = new float[] { 0.0f, 0.64f, -0.64f, 1.18f, -1.18f };
        float[] sys  = new float[] { 0.34f, 0.44f, 0.44f, 0.58f, 0.92f };
        float[] rMul = new float[] { 1.00f, 0.94f, 0.90f, 0.84f, 0.78f };

        for (int i = 0; i < 5; i++)
        {
            int dir = (i % 2 == 0) ? _facing : -_facing;
            float ang = _spinBase * (i % 2 == 0 ? 1.0f : -1.15f) + i * 1.25f;
            EffectDrawing.DrawSanguineSlash25D(
                Main.spriteBatch,
                pivotWorld: center,
                radiusPx: rMain * rMul[i],
                currentAngle: ang,
                swingDirection: dir,
                arcLengthRadians: 5.95f,
                ellipseRotation: rots[i] + time * 0.45f * dir,
                scaleY: sys[i],
                opacity: env * (i == 0 ? 0.96f : 0.82f),
                heat01: 0.96f,
                seed: Projectile.identity * 4.1f + i * 13.7f,
                detailScale: 1.55f
            );
        }

        // 3. Два встречных 3D-гироскопа оккультных печатей (Deicide-эстетика!)
        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch, EffectDrawing.GetMagicSeal(MagicSealStyle.SeraphicPentagram),
            center, radiusPx: rMain * 0.62f, spinZ: time * 3.8f, pitchX: 0.95f, yawY: 0.35f, rollAfterZ: 0f,
            tint: ArterialRed * (0.78f * fade), additive: true
        );
        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch, EffectDrawing.GetMagicSeal(MagicSealStyle.CelestialOccult),
            center, radiusPx: rMain * 0.50f, spinZ: -time * 4.6f, pitchX: -0.75f, yawY: 0.85f, rollAfterZ: 0.5f,
            tint: WetSpec * (0.62f * fade), additive: true
        );

        // 4. Чёрно-багровые молнии разрывающие сферу Kill Aura!
        float boltStep = MathF.Floor(time * 24f);
        for (int b = 0; b < 4; b++)
        {
            float a0 = boltStep * 1.9f + b * MathHelper.PiOver2;
            Vector2 edgePt = center + a0.ToRotationVector2() * (rMain * 0.88f);
            EffectDrawing.DrawUltraHDLightning(
                Main.spriteBatch, center - Main.screenPosition, edgePt - Main.screenPosition,
                seed: boltStep * 7.3f + b * 19.1f + Projectile.identity,
                thicknessPx: 3.8f * fade, maxDisplacementPx: 30f, opacity: 0.92f * fade,
                darkShadowColor: ClotDark, primaryGlowColor: ArterialRed, coreColor: ClotDark, spawnBranches: true
            );
        }

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: center - Main.screenPosition,
            forwardRotation: time * 1.2f,
            progress: t,
            maxLengthPx: 780f,
            maxThicknessPx: 34f,
            darkColor: ClotDark,
            glowColor: ArterialRed,
            coreColor: WetSpec,
            opacity: fade,
            crossRatio: 0.85f
        );

        return false;
    }
}

/// <summary>
/// ПКМ (удержание) Sanguine Monolith — Живой Кровавый Щит (SanguineBloodShield.fx):
/// - Рисуется в переднем слое поверх игрока и меча, ориентирован по направлению к курсору;
/// - Из алого ока в гарде меча в щит тянутся пульсирующие потоки живой крови;
/// - При блокировании снаряда тратит 1% крови за каждый 1% HP потенциального урона и вспыхивает ударной волной!
/// </summary>
public sealed class SanguineBloodShieldHoldout : ModProjectile
{
    public override string Texture => SanguineMonolith.AssetPath;

    private static readonly Color ClotDark = new(6, 0, 2);
    private static readonly Color ArterialRed = new(136, 6, 14);
    private static readonly Color WetSpec = new(226, 50, 58);

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private Vector2 _swordCoreWorld;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 650;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 10;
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

        var sp = owner.GetModPlayer<SanguineMonolithPlayer>();
        bool holdingRmb = Projectile.owner == Main.myPlayer
            ? Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface
            : false;

        if ((!holdingRmb && _age >= 4) || sp.BloodPercent <= 0.1f || sp.IsInBloodCocoon)
        {
            Projectile.Kill();
            return;
        }

        sp.KeepBloodShield(3);
        sp.PollDirectBloodShieldProjectiles();

        if (_age == 0 && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.25f, Volume = 0.78f }, owner.MountedCenter);

        _age++;
        Projectile.timeLeft = 6;

        if (Projectile.owner == Main.myPlayer)
        {
            Vector2 aim = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = aim.ToRotation();
            _facing = aim.X >= 0f ? 1 : -1;
        }

        owner.ChangeDir(_facing);
        // НЕ ставим owner.heldProj — чтобы сам Кровавый Щит рисовался в переднем слое ПОВЕРХ игрока и меча!
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float settle = Math.Clamp(_age / 5f, 0f, 1f);
        Vector2 aimDir = _aimAngle.ToRotationVector2();

        // Боевая оккультная стойка: задняя рука проецирует щит вперёд, передняя держит меч в мощном наклонном хвате сбоку!
        float frontArmRot = (-0.76f * settle) * _facing + MathF.Sin(Main.GlobalTimeWrappedHourly * 4.2f) * 0.025f;
        float backArmRot = _aimAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, frontArmRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, backArmRot);

        Vector2 handWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, frontArmRot)
            + new Vector2(-_facing * (4f * settle), 8f * settle);
        float guardBladeAng = (_facing > 0 ? -1.96f : -1.18f) + MathF.Sin(Main.GlobalTimeWrappedHourly * 3.8f) * 0.03f;
        _swordCoreWorld = handWorld + guardBladeAng.ToRotationVector2() * 34f;
        Projectile.Center = owner.MountedCenter + aimDir * (14f * settle);

        bool flip = _facing < 0;
        sp.ReportActivePose(handWorld, guardBladeAng + (flip ? -0.7886f : 0.7886f), flip, scale: 0.62f, glow: 2.55f);

        if (!Main.dedServ && _age % 3 == 0)
        {
            Vector2 shieldRimPos = owner.MountedCenter + aimDir * 52f + aimDir.RotatedBy(MathHelper.PiOver2) * Main.rand.NextFloat(-68f, 68f);
            ParticleSystem.Spawn(
                _age % 6 == 0 ? EffectDrawing.SanguineMonolithOrbParticle : EffectDrawing.SanguineMonolithShardParticle,
                shieldRimPos,
                aimDir * Main.rand.NextFloat(-1.2f, 0.8f) + new Vector2(0f, Main.rand.NextFloat(-2.6f, -0.6f)),
                scaleMult: Main.rand.NextFloat(0.75f, 1.30f),
                lifetimeOverride: 16
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        var sp = owner.GetModPlayer<SanguineMonolithPlayer>();
        float settle = Math.Clamp(_age / 6f, 0f, 1f);
        float pulse = sp.ShieldImpactPulse01;
        float fill01 = Math.Clamp(sp.BloodPercent / 100f, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;

        Vector2 aimDir = _aimAngle.ToRotationVector2();
        Vector2 shieldQuadCenter = owner.MountedCenter + aimDir * (16f * settle);
        Vector2 shieldFrontEdge = owner.MountedCenter + aimDir * (54f * settle);

        // 1. Поток живой крови, питающий щит напрямую от алого ока меча!
        EffectDrawing.DrawUltraHDLightning(
            Main.spriteBatch,
            _swordCoreWorld - Main.screenPosition,
            shieldFrontEdge - Main.screenPosition,
            seed: MathF.Floor(time * 18f) * 5.3f + Projectile.identity,
            thicknessPx: (2.6f + pulse * 1.8f) * settle,
            maxDisplacementPx: 14f,
            opacity: 0.88f * settle,
            darkShadowColor: ClotDark,
            primaryGlowColor: ArterialRed,
            coreColor: WetSpec,
            spawnBranches: false
        );

        // 2. Вращающаяся 3D-печать крови в центре барьера
        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            EffectDrawing.GetMagicSeal(MagicSealStyle.CelestialOccult),
            shieldFrontEdge,
            radiusPx: (48f + pulse * 18f) * settle,
            spinZ: time * 3.4f * _facing,
            pitchX: 0f,
            yawY: 1.05f * _facing,
            rollAfterZ: _aimAngle * 0.25f,
            tint: ArterialRed * (0.55f + 0.35f * pulse) * settle,
            additive: true
        );

        // 3. ГЛАВНЫЙ ВЫСОКИЙ ИЗОГНУТЫЙ ЖИВОЙ КРОВАВЫЙ ЩИТ (SanguineBloodShield.fx — 165x205px!)
        EffectDrawing.DrawSanguineBloodShield(
            Main.spriteBatch,
            worldCenter: shieldQuadCenter,
            widthPx: (165f + pulse * 26f) * settle,
            heightPx: (205f + pulse * 30f) * settle,
            rotation: _aimAngle,
            fill01: fill01,
            impact01: pulse,
            opacity: 0.98f * settle,
            seed: Projectile.identity * 3.7f
        );

        // 4. Яркий влажный рубиновый блик на вершине дуги щита (вспыхивает при блоке снаряда!)
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: shieldFrontEdge - Main.screenPosition,
            forwardRotation: _aimAngle + MathHelper.PiOver2,
            progress: 0.18f,
            maxLengthPx: (110f + pulse * 115f) * settle,
            maxThicknessPx: 8f + pulse * 9f,
            darkColor: ClotDark,
            glowColor: ArterialRed,
            coreColor: WetSpec,
            opacity: (0.62f + 0.38f * pulse) * settle,
            crossRatio: 0.38f
        );

        return false;
    }
}

/// <summary>
/// Смертельное спасение (>50% крови, КД 120с):
/// 1) 1.0 сек (60 тиков): вся висящая сверху кровь окутывает игрока в живой Кровавый Кокон (полная неуязвимость);
/// 2) На 60-м тике: вся кровь с взрывом разлетается во все стороны (нанося AoE-урон врагам вокруг)
///    и восстанавливает ровно 1% Max HP за каждый 1% запаса крови!
/// ai[0] = захваченный BloodPercent (50..100).
/// </summary>
public sealed class SanguineBloodCocoonHoldout : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int CocoonDurationTicks = 60; // Ровно 1.0 секунда!
    private const int BurstDurationTicks = 22;
    private const float BurstRadiusPx = 560f;

    private static readonly Color ClotDark = new(5, 0, 2);
    private static readonly Color ArterialRed = new(142, 6, 14);
    private static readonly Color WetSpec = new(226, 50, 58);

    private static readonly EffectDrawing.BurningShockwaveProfile ReviveBurstWave =
        EffectDrawing.BurningShockwaveProfile.RubyConstellation with
        {
            CoreColor = WetSpec,
            MidColor = ArterialRed,
            TrailColor = ClotDark,
            StartRadiusPx = 28f,
            MaxRadiusPx = 580f,
            EdgeThicknessPx = 36f,
            TrailLengthPx = 175f,
            EdgeJaggednessPx = 26f,
            NoiseFrequency = 9.2f,
            TrailTurbulence = 0.78f,
            FlowSpeed = 6.8f,
            ExpandEasePower = 2.08f
        };

    private float CapturedBloodPct => Math.Clamp(Projectile.ai[0], 50f, 100f);

    private int _age;
    private bool _erupted;
    private int _burstAge;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1900;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = CocoonDurationTicks + BurstDurationTicks + 4;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_erupted && _burstAge <= 7) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!_erupted)
            return false;

        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, Projectile.Center) <= BurstRadiusPx * BurstRadiusPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 3.80f;
        modifiers.ArmorPenetration += 45;
        modifiers.SetCrit();
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        var sp = owner.GetModPlayer<SanguineMonolithPlayer>();
        Projectile.Center = owner.MountedCenter;
        Projectile.timeLeft = 10;

        if (!_erupted)
        {
            _age++;
            sp.KeepCocoonState(6);
            owner.velocity *= 0.84f;
            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);

            if (!Main.dedServ && _age % 3 == 0)
            {
                Vector2 off = Main.rand.NextVector2CircularEdge(96f, 96f);
                ParticleSystem.Spawn(
                    _age % 6 == 0 ? EffectDrawing.SanguineMonolithOrbParticle : EffectDrawing.SanguineMonolithShardParticle,
                    owner.MountedCenter + off, -off * 0.14f, 0.95f, 14
                );
            }

            if (_age >= CocoonDurationTicks)
            {
                _erupted = true;
                _burstAge = 0;

                // Восстанавливаем ровно 1% Max HP за каждый 1% запаса крови и сбрасываем запас крови!
                int healAmt = Math.Max(1, (int)MathF.Round((CapturedBloodPct / 100f) * owner.statLifeMax2));
                owner.statLife = Math.Min(owner.statLifeMax2, Math.Max(owner.statLife, 1) + healAmt);
                owner.HealEffect(healAmt, broadcast: true);
                sp.DrainAllBlood();
                sp.GrantPostCocoonImmunity(50);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.35f, Volume = 1.0f }, owner.MountedCenter);
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.22f, Volume = 0.96f }, owner.MountedCenter);

                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 46, 14f, 62f, ArterialRed, WetSpec, 0.89f, 10, 22, 1.68f);
                    ParticleSystem.SpawnBurst(EffectDrawing.SanguineMonolithOrbParticle, owner.MountedCenter, 32, 6f, 24f, 0.95f, 1.85f);
                    ParticleSystem.SpawnBurst(EffectDrawing.SanguineMonolithShardParticle, owner.MountedCenter, 28, 6f, 24f, 0.90f, 1.75f);

                    if (Projectile.owner == Main.myPlayer)
                    {
                        Vector2 pScr = Vector2.Transform(owner.MountedCenter - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
                        SanguineBloodOverheadSystem.TriggerCocoonBloodExplosion(pScr);
                        CombatText.NewText(owner.Hitbox, WetSpec, $"BLOOD REBIRTH! +{healAmt} HP", dramatic: true);
                        WeaponScreenEffectSystem.TriggerFisheye(owner, owner.MountedCenter, -0.40f, 0.90f, 0.18f, owner.HeldItem, 1.0f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                            owner.MountedCenter, Vector2.UnitY, 10.5f, 12f, 16, 1500f
                        ));
                    }
                }
            }
            return;
        }

        _burstAge++;
        if (_burstAge >= BurstDurationTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Vector2 center = Projectile.Center;
        float time = Main.GlobalTimeWrappedHourly;

        if (!_erupted)
        {
            float c01 = MathHelper.Clamp(_age / (float)CocoonDurationTicks, 0f, 1f);
            float pulse = 0.5f + 0.5f * MathF.Sin(time * (10f + 12f * c01));

            // Окутывающий игрока живой Кровавый Кокон (SanguineBloodCocoon.fx)!
            EffectDrawing.DrawSanguineBloodCocoon(
                Main.spriteBatch, center,
                diameterPx: MathHelper.Lerp(105f, 168f, c01) + pulse * 14f,
                rotation: time * 2.2f,
                progress01: c01 * 0.45f,
                burst01: 0f,
                opacity: 0.98f,
                seed: Projectile.identity * 4.3f
            );

            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch, EffectDrawing.GetMagicSeal(MagicSealStyle.SeraphicPentagram),
                center, radiusPx: MathHelper.Lerp(150f, 52f, c01),
                spinZ: time * 5.2f, pitchX: 0.72f, yawY: 0.45f, rollAfterZ: 0f,
                tint: ArterialRed * 0.85f, additive: true
            );
            return false;
        }

        float p = MathHelper.Clamp(_burstAge / (float)BurstDurationTicks, 0f, 1f);
        float fade = 1f - p * p;

        EffectDrawing.DrawSanguineBloodCocoon(
            Main.spriteBatch, center,
            diameterPx: MathHelper.Lerp(180f, 680f, p),
            rotation: time * 3.0f,
            progress01: p,
            burst01: 1.0f,
            opacity: fade * 0.96f,
            seed: Projectile.identity * 7.1f
        );

        EffectDrawing.DrawBurningShockwave(Main.spriteBatch, center, p, in ReviveBurstWave, opacity: 1.18f);
        EffectDrawing.DrawSapphireRays(
            Main.spriteBatch, center - Main.screenPosition,
            diameterPx: MathHelper.Lerp(160f, 640f, p),
            rotation: time * 3.4f,
            outerColor: ClotDark, innerColor: ArterialRed, coreColor: WetSpec,
            intensity: 1.15f * fade, rayDensity: 1.62f, coreRadius: 0.16f
        );

        return false;
    }
}
