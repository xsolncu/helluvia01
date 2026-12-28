#nullable enable
using System;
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
/// Летящий 2.5D базальтово-магмовый полукруг, срывающийся с каждого удара 6-шагового комбо Tectonic Monolith
/// строго в 2.5D-плоскости этого удара (горизонтальный / диагональный / вертикальный)!
/// ai[0] = planeRot (рад), ai[1] = scaleY (0.38 / 0.48 / 0.96), ai[2] = swingDir (+1 / -1).
/// </summary>
public sealed class TectonicCrescentWave : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private static readonly Color BasaltDark = new(24, 18, 14);
    private static readonly Color MagmaAmber = new(255, 142, 24);
    private static readonly Color SolarCore = new(255, 240, 174);

    private float PlaneRot => Projectile.ai[0];
    private float ScaleY => Math.Clamp(Projectile.ai[1], 0.30f, 1.0f);
    private int SwingDir => Projectile.ai[2] >= 0f ? 1 : -1;

    private int _age;
    private float _travelAngle;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 750;

    public override void SetDefaults()
    {
        Projectile.width = 96;
        Projectile.height = 96;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 5;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
        Projectile.timeLeft = 42;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - Projectile.Center;
        Vector2 local = d.RotatedBy(-PlaneRot);
        float rx = 148f;
        float ry = rx * MathF.Max(0.45f, ScaleY + 0.10f);
        return (local.X * local.X) / (rx * rx) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 0.85f;
        modifiers.ArmorPenetration += 24;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<TectonicMonolith>());
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 10, 8f, 28f, MagmaAmber, SolarCore, 0.89f, 6, 13, 1.15f);
            ParticleSystem.SpawnBurst(EffectDrawing.TectonicRockChunkParticle, target.Center, 6, 3.5f, 12f, 0.72f, 1.32f);
        }
    }

    public override void AI()
    {
        if (_age == 0)
            _travelAngle = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation();

        _age++;
        Projectile.velocity *= 0.968f;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(1.05f, 0.58f, 0.16f) * Math.Clamp(Projectile.timeLeft / 18f, 0f, 1f));
            if (_age % 2 == 0)
            {
                ParticleSystem.Spawn(
                    _age % 4 == 0 ? EffectDrawing.TectonicRockChunkParticle : EffectDrawing.TectonicAmberEmberParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(42f, 28f),
                    -Projectile.velocity * 0.18f + Main.rand.NextVector2Circular(2.5f, 2.5f),
                    scaleMult: Main.rand.NextFloat(0.70f, 1.25f),
                    lifetimeOverride: 16
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fade = Math.Clamp(_age / 5f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 12f, 0f, 1f);
        float radius = MathHelper.Lerp(118f, 165f, Math.Clamp(_age / 24f, 0f, 1f));
        float leadAngle = _travelAngle + SwingDir * 0.95f;

        EffectDrawing.DrawTectonicSlash25D(
            Main.spriteBatch,
            pivotWorld: Projectile.Center - _travelAngle.ToRotationVector2() * (radius * 0.52f),
            radiusPx: radius,
            currentAngle: leadAngle,
            swingDirection: SwingDir,
            arcLengthRadians: 2.35f,
            ellipseRotation: PlaneRot,
            scaleY: ScaleY,
            opacity: 0.94f * fade,
            heat01: 0.86f,
            seed: Projectile.identity * 4.7f
        );

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: Projectile.Center - Main.screenPosition,
            forwardRotation: _travelAngle,
            progress: 0.25f,
            maxLengthPx: 145f * fade,
            maxThicknessPx: 11f,
            darkColor: BasaltDark,
            glowColor: MagmaAmber,
            coreColor: SolarCore,
            opacity: 0.85f * fade,
            crossRatio: 0.52f
        );

        return false;
    }
}

/// <summary>
/// Физическая вращающаяся каменная глыба-обломок с раскалёнными трещинами магмы (3 варианта спрайта),
/// разлетающаяся от сейсмического удара ПКМ+ЛКМ Tectonic Monolith с гравитацией и отскоками от тайлов!
/// </summary>
public sealed class TectonicBoulderDebris : ModProjectile
{
    public override string Texture => TectonicMonolith.BoulderAssetPath;

    private static readonly Color MagmaAmber = new(255, 142, 24);
    private static readonly Color SolarCore = new(255, 240, 174);

    private int _bouncesLeft = 2;
    private int _variantFrame;
    private float _rotSpeed;
    private bool _init;

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 3;
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 650;
    }

    public override void SetDefaults()
    {
        Projectile.width = 34;
        Projectile.height = 34;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 3;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
        Projectile.timeLeft = 110;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (_bouncesLeft > 0)
        {
            _bouncesLeft--;
            if (MathF.Abs(Projectile.velocity.X - oldVelocity.X) > 0.1f)
                Projectile.velocity.X = -oldVelocity.X * 0.62f;
            if (MathF.Abs(Projectile.velocity.Y - oldVelocity.Y) > 0.1f)
                Projectile.velocity.Y = -oldVelocity.Y * 0.56f;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Dig with { Pitch = -0.35f, Volume = 0.65f }, Projectile.Center);
                ParticleSystem.SpawnBurst(EffectDrawing.TectonicRockChunkParticle, Projectile.Center, 6, 3f, 10f, 0.70f, 1.25f);
                ParticleSystem.SpawnBurst(EffectDrawing.TectonicAmberEmberParticle, Projectile.Center, 5, 2.5f, 9f, 0.68f, 1.15f);
            }
            return false;
        }
        return true;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 24;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<TectonicMonolith>());
        if (!Main.dedServ)
        {
            ParticleSystem.SpawnBurst(EffectDrawing.TectonicRockChunkParticle, target.Center, 8, 3.5f, 13f, 0.78f, 1.38f);
            ParticleSystem.SpawnBurst(EffectDrawing.TectonicAmberEmberParticle, target.Center, 6, 3f, 11f, 0.75f, 1.25f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Dig with { Pitch = -0.45f, Volume = 0.72f }, Projectile.Center);
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 8, 7f, 22f, MagmaAmber, SolarCore, 0.89f, 6, 12, 1.0f);
            ParticleSystem.SpawnBurst(EffectDrawing.TectonicRockChunkParticle, Projectile.Center, 10, 4f, 14f, 0.80f, 1.45f);
            ParticleSystem.SpawnBurst(EffectDrawing.TectonicAmberEmberParticle, Projectile.Center, 7, 3f, 12f, 0.72f, 1.30f);
        }
    }

    public override void AI()
    {
        if (!_init)
        {
            _init = true;
            _variantFrame = Main.rand.Next(3);
            Projectile.scale = Math.Clamp(Projectile.ai[0], 0.75f, 1.65f);
            _rotSpeed = (Projectile.velocity.X >= 0f ? 1f : -1f) * Main.rand.NextFloat(0.14f, 0.28f);
        }

        Projectile.velocity.Y += 0.44f;
        Projectile.velocity.X *= 0.992f;
        Projectile.rotation += _rotSpeed;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.72f, 0.38f, 0.10f));
            if (Main.GameUpdateCount % 3 == 0)
            {
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.TectonicRockChunkParticle : EffectDrawing.TectonicAmberEmberParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(10f, 10f),
                    -Projectile.velocity * 0.14f,
                    scaleMult: Main.rand.NextFloat(0.55f, 1.05f),
                    lifetimeOverride: 14
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Texture2D tex = EffectDrawing.Texture(TectonicMonolith.BoulderAssetPath).Value;
        Texture2D glowTex = EffectDrawing.Texture(TectonicMonolith.BoulderGlowPath).Value;
        int fh = tex.Height / 3;
        Rectangle src = new(0, _variantFrame * fh, tex.Width, fh);
        Vector2 orig = src.Size() * 0.5f;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        float fade = Math.Clamp(Projectile.timeLeft / 12f, 0f, 1f);

        Main.EntitySpriteDraw(tex, pos, src, lightColor * fade, Projectile.rotation, orig, Projectile.scale, SpriteEffects.None);
        Main.EntitySpriteDraw(glowTex, pos, src, EffectDrawing.Emission(MagmaAmber, 2.05f * fade), Projectile.rotation, orig, Projectile.scale, SpriteEffects.None);
        return false;
    }
}

/// <summary>
/// ЛКМ Tectonic Monolith — 6-шаговое 360°-комбо в трёх разных 2.5D-плоскостях:
/// - Шаги 0, 1: 2 горизонтальных 360° удара;
/// - Шаги 2, 3: 2 диагональных 360° удара (+39° и -39°);
/// - Шаги 4, 5: 2 вертикальных 360° удара (колесо сверху-вниз и снизу-вверх).
/// Бьёт ощутимо дальше спрайта (325–360px) и на каждом ударе выпускает летящий 2.5D-полукруг строго в своей плоскости!
/// </summary>
public sealed class TectonicComboHoldout : ModProjectile
{
    public override string Texture => TectonicMonolith.AssetPath;

    private static readonly Color BasaltDark = new(24, 18, 14);
    private static readonly Color MagmaAmber = new(255, 142, 24);
    private static readonly Color SolarCore = new(255, 240, 174);

    private int ComboStep => (int)Projectile.ai[0]; // 0,1=Horiz 360; 2,3=Diag 360; 4,5=Vert 360
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(14, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _bladeAng;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.38f;
    private bool _crescentFired;

    private float ReachPx => 325f + (ComboStep / 2) * 18f; // 325px -> 343px -> 361px (бьёт дальше, чем кажется!)

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1150;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 26;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.10f && t <= 0.86f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 pivot = owner.MountedCenter + _aimDir * (ReachPx * 0.14f);
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;
        Vector2 local = d.RotatedBy(-_planeRot);
        float r = ReachPx;
        float ry = r * MathF.Max(0.48f, _scaleY + 0.14f);
        return (local.X * local.X) / (r * r) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float mult = ComboStep switch
        {
            0 or 1 => 1.05f,
            2 or 3 => 1.18f,
            _ => 1.32f
        };
        modifiers.SourceDamage *= mult;
        modifiers.ArmorPenetration += 26;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 12, 9f, 34f, MagmaAmber, SolarCore, 0.89f, 7, 15, 1.24f);
            ParticleSystem.SpawnBurst(EffectDrawing.TectonicRockChunkParticle, target.Center, 8, 4f, 14f, 0.78f, 1.40f);
            ParticleSystem.SpawnBurst(EffectDrawing.TectonicAmberEmberParticle, target.Center, 6, 3f, 11f, 0.72f, 1.25f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 4)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        Vector2 pivot = owner.MountedCenter + _aimDir * (ReachPx * 0.14f);
        TectonicAfterglowSystem.EmitSlash(
            pivot, ReachPx, _bladeAng, _swingDir * 0.08f, _swingDir,
            5.65f, _planeRot, _scaleY, opacity: 0.86f, heat: 0.72f + (ComboStep / 5f) * 0.25f, maxAge: 16
        );
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -8.2f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        var tp = owner.GetModPlayer<TectonicMonolithPlayer>();
        if (tp.IsDisarmed)
        {
            Projectile.Kill();
            return;
        }

        // Мгновенный срыв комбо в блок при зажатии ПКМ!
        if (_age >= 2 && Projectile.owner == Main.myPlayer && Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface)
        {
            owner.GetModPlayer<MeleeComboPlayer>().ResetCombo();
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                owner.MountedCenter,
                (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction),
                ModContent.ProjectileType<TectonicBlockHoldout>(),
                Projectile.damage,
                Projectile.knockBack * 1.4f,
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

            // 6-шаговая схема 360°-плоскостей:
            // 0,1 = Горизонтальные 360°; 2,3 = Диагональные 360°; 4,5 = Вертикальные 360°!
            bool even = (ComboStep % 2) == 0;
            _swingDir = even ? _facing : -_facing;

            if (ComboStep <= 1)
            {
                // 2 горизонтальных 360°
                _planeRot = _aimAngle + (even ? -0.09f : 0.09f) * _facing;
                _scaleY = 0.38f;
            }
            else if (ComboStep <= 3)
            {
                // 2 диагональных 360° (+39° и -39°)
                _planeRot = _aimAngle + (even ? 0.68f : -0.68f) * _facing;
                _scaleY = 0.48f;
            }
            else
            {
                // 2 вертикальных 360° (почти полный круг в вертикальной плоскости!)
                _planeRot = _aimAngle;
                _scaleY = 0.96f;
            }

            // Стартовый угол так, чтобы 360°-дуга завершалась ВПЕРЕДИ в сторону курсора (_aimAngle)!
            float span360 = MathHelper.TwoPi * 0.98f;
            _startAng = _aimAngle - _swingDir * (span360 - 0.30f);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.36f + (ComboStep / 2) * 0.08f, Volume = 0.96f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + _aimDir * 44f, 12, 10f, 36f, MagmaAmber, SolarCore, 0.89f, 7, 14, 1.22f, coneAngle: _aimAngle, coneSpread: 1.4f);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // На 35% взмаха выпускаем летящий 2.5D-полукруг строго в 2.5D-плоскости текущего шага!
        if (!_crescentFired && t >= 0.32f)
        {
            _crescentFired = true;
            if (Projectile.owner == Main.myPlayer)
            {
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    owner.MountedCenter + _aimDir * 56f,
                    _aimDir * 21.5f,
                    ModContent.ProjectileType<TectonicCrescentWave>(),
                    Projectile.damage,
                    Projectile.knockBack * 0.7f,
                    Projectile.owner,
                    ai0: _planeRot,
                    ai1: _scaleY,
                    ai2: _swingDir
                );
            }

            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item70 with { Pitch = -0.25f + ComboStep * 0.05f, Volume = 0.72f }, owner.MountedCenter);
        }

        float ease = EaseOutExpo(t);
        float fullSpan = MathHelper.TwoPi * 0.98f;
        _bladeAng = _startAng + _swingDir * fullSpan * ease;

        float visAng = MathF.Atan2(MathF.Sin(_bladeAng - _planeRot) * _scaleY, MathF.Cos(_bladeAng - _planeRot)) + _planeRot;
        float armRot = visAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * _facing);

        Vector2 handWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
        Projectile.Center = owner.MountedCenter;

        bool flip = _swingDir < 0;
        const float tipAng = -0.7927f;
        tp.ReportActivePose(
            handWorld,
            visAng + (flip ? tipAng : -tipAng),
            flip,
            scale: 0.62f,
            glow: 2.10f + (ComboStep / 5f) * 0.45f
        );

        if (!Main.dedServ && _age % 2 == 0)
        {
            float la = _bladeAng - _planeRot;
            Vector2 pivot = owner.MountedCenter + _aimDir * (ReachPx * 0.14f);
            Vector2 tip = pivot + new Vector2(MathF.Cos(la) * (ReachPx * 0.90f), MathF.Sin(la) * (ReachPx * 0.90f) * _scaleY).RotatedBy(_planeRot);
            ParticleSystem.Spawn(
                _age % 4 == 0 ? EffectDrawing.TectonicRockChunkParticle : EffectDrawing.TectonicAmberEmberParticle,
                tip + Main.rand.NextVector2Circular(12f, 12f),
                Main.rand.NextVector2Circular(4.5f, 4.5f),
                scaleMult: Main.rand.NextFloat(0.75f, 1.32f),
                lifetimeOverride: 18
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
        float r = ReachPx;
        Vector2 pivot = owner.MountedCenter + _aimDir * (r * 0.14f);

        EffectDrawing.DrawTectonicSlash25D(
            Main.spriteBatch,
            pivotWorld: pivot,
            radiusPx: r,
            currentAngle: _bladeAng,
            swingDirection: _swingDir,
            arcLengthRadians: 5.70f,
            ellipseRotation: _planeRot,
            scaleY: _scaleY,
            opacity: env * 0.96f,
            heat01: 0.72f + (ComboStep / 5f) * 0.25f,
            seed: Projectile.identity * 5.7f + ComboStep * 9.3f
        );

        float la = _bladeAng - _planeRot;
        Vector2 tip = pivot + new Vector2(MathF.Cos(la) * (r * 0.92f), MathF.Sin(la) * (r * 0.92f) * _scaleY).RotatedBy(_planeRot);
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: tip - Main.screenPosition,
            forwardRotation: _bladeAng,
            progress: 0.20f,
            maxLengthPx: 175f * env,
            maxThicknessPx: 12f,
            darkColor: BasaltDark,
            glowColor: MagmaAmber,
            coreColor: SolarCore,
            opacity: 0.90f * env,
            crossRatio: 0.62f
        );

        return false;
    }
}

/// <summary>
/// ПКМ (удержание) Tectonic Monolith — защитная каменная стойка блокирования:
/// - Пока зажат ПКМ: снижает урон снарядов на 40%..90% (набирая до 5 стаков комбо блока);
/// - Если во время удержания нажать ЛКМ -> мгновенно срывается в каменно-земляной сейсмический удар на пол-экрана
///   (TectonicQuakeSlamHoldout), размер и урон которого напрямую усилены накопленными стаками блока!
/// </summary>
public sealed class TectonicBlockHoldout : ModProjectile
{
    public override string Texture => TectonicMonolith.AssetPath;

    private static readonly Color BasaltDark = new(24, 18, 14);
    private static readonly Color MagmaAmber = new(255, 142, 24);
    private static readonly Color SolarCore = new(255, 240, 174);

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private int _facing = 1;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 650;

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = false;
        Projectile.DamageType = DamageClass.Melee;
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

        bool holdingRmb = Projectile.owner == Main.myPlayer
            ? Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface
            : false;

        if (!holdingRmb && _age >= 4)
        {
            Projectile.Kill();
            return;
        }

        var tp = owner.GetModPlayer<TectonicMonolithPlayer>();
        if (tp.IsDisarmed)
        {
            Projectile.Kill();
            return;
        }

        tp.KeepBlocking(3);
        tp.PollDirectBlockProjectiles();

        // Нажатие ЛКМ во время удержания ПКМ -> МОЩНЫЙ КАМЕННО-ЗЕМЛЯНОЙ СЕЙСМИЧЕСКИЙ УДАР (КД 20 сек)!
        if (_age >= 3 && Projectile.owner == Main.myPlayer && Main.mouseLeft && !Main.mapFullscreen && !owner.mouseInterface && tp.CanUseQuakeSlam)
        {
            int consumedStacks = tp.ConsumeBlockComboStacks();
            tp.StartQuakeSlamCooldown();
            Vector2 slamAim = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                owner.MountedCenter,
                slamAim,
                ModContent.ProjectileType<TectonicQuakeSlamHoldout>(),
                Projectile.damage,
                Projectile.knockBack * 1.6f,
                Projectile.owner,
                ai0: ItemType,
                ai1: consumedStacks
            );
            Projectile.Kill();
            return;
        }

        if (_age == 0 && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.45f, Volume = 0.72f }, owner.MountedCenter);

        _age++;
        Projectile.timeLeft = 6;

        if (Projectile.owner == Main.myPlayer)
            _facing = Main.MouseWorld.X >= owner.MountedCenter.X ? 1 : -1;

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // Тяжёлая защитная стойка: выставляем массивный каменный клинок щитом вертикально перед собой!
        float settle = Math.Clamp(_age / 5f, 0f, 1f);
        float shieldBladeAng = (_facing > 0 ? -1.32f : -1.82f) + MathF.Sin(Main.GlobalTimeWrappedHourly * 4f) * 0.025f;
        float fArm = (_facing > 0 ? -0.55f : 0.55f) - MathHelper.PiOver2 * 0f;
        float armRot = (-0.52f * settle) * _facing;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot * 0.65f);

        Vector2 handWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, armRot)
            + new Vector2(_facing * (12f * settle), 14f * settle);
        Projectile.Center = owner.MountedCenter + new Vector2(_facing * 26f, -2f);

        bool flip = _facing < 0;
        const float tipAng = -0.7927f;
        tp.ReportActivePose(
            handWorld,
            shieldBladeAng + (flip ? tipAng : -tipAng),
            flip,
            scale: 0.64f,
            glow: 1.75f + tp.BlockComboStacks * 0.38f
        );

        if (!Main.dedServ && _age % 5 == 0)
        {
            ParticleSystem.Spawn(
                _age % 10 == 0 ? EffectDrawing.TectonicRockChunkParticle : EffectDrawing.TectonicAmberEmberParticle,
                Projectile.Center + Main.rand.NextVector2Circular(18f, 36f),
                new Vector2(0f, Main.rand.NextFloat(-2.2f, -0.5f)),
                scaleMult: 0.65f + tp.BlockComboStacks * 0.12f,
                lifetimeOverride: 16
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        var tp = owner.GetModPlayer<TectonicMonolithPlayer>();
        float pwr = tp.BlockComboStacks / (float)TectonicMonolithPlayer.MaxBlockComboStacks;
        float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 7.5f);

        // Защитная храмовая печать перед щитом-мечом (разгорается с каждым стаком блока 0..5!)
        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
            Projectile.Center,
            radiusPx: 42f + pwr * 26f + pulse * 4f,
            spinZ: Main.GlobalTimeWrappedHourly * (2.2f + pwr * 3.5f) * _facing,
            pitchX: 0f,
            yawY: 0.92f * _facing,
            rollAfterZ: 0f,
            tint: Color.Lerp(MagmaAmber, SolarCore, pwr) * (0.48f + 0.40f * pwr),
            additive: true
        );

        if (tp.BlockComboStacks > 0)
        {
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: Projectile.Center - Main.screenPosition,
                forwardRotation: MathHelper.PiOver2,
                progress: 0.22f,
                maxLengthPx: 95f + pwr * 85f,
                maxThicknessPx: 8f + pwr * 6f,
                darkColor: BasaltDark,
                glowColor: MagmaAmber,
                coreColor: SolarCore,
                opacity: 0.75f + 0.22f * pulse,
                crossRatio: 0.45f
            );
        }

        return false;
    }
}

/// <summary>
/// Контратака ПКМ (удержание) + ЛКМ Tectonic Monolith — «Сейсмический Каменно-Земляной Удар»:
/// - Размер (380px -> 740px, пол-экрана+) и урон (2.20x -> 5.95x) НАПРЯМУЮ зависят от накопленных стаков блока (0..5)!
/// - Рисует TectonicQuakeSlam.fx + ударную волну + SapphireRays + разлёт физических каменных глыб TectonicBoulderDebris!
/// ai[0] = ItemType, ai[1] = ConsumedBlockStacks (0..5).
/// </summary>
public sealed class TectonicQuakeSlamHoldout : ModProjectile
{
    public override string Texture => TectonicMonolith.AssetPath;

    private const int WindupTicks = 7;
    private const int SlamImpactTicks = 22;

    private static readonly Color BasaltDark = new(24, 18, 14);
    private static readonly Color MagmaAmber = new(255, 142, 24);
    private static readonly Color SolarCore = new(255, 240, 174);

    private static readonly EffectDrawing.BurningShockwaveProfile BaseQuakeWave =
        EffectDrawing.BurningShockwaveProfile.RubyConstellation with
        {
            CoreColor = SolarCore,
            MidColor = MagmaAmber,
            TrailColor = BasaltDark,
            StartRadiusPx = 28f,
            MaxRadiusPx = 420f,
            EdgeThicknessPx = 36f,
            TrailLengthPx = 155f,
            EdgeJaggednessPx = 26f,
            NoiseFrequency = 9.0f,
            TrailTurbulence = 0.78f,
            FlowSpeed = 6.2f,
            ExpandEasePower = 2.08f
        };

    private int ItemType => (int)Projectile.ai[0];
    private int Stacks => Math.Clamp((int)Projectile.ai[1], 0, TectonicMonolithPlayer.MaxBlockComboStacks);
    private float StackPower01 => Stacks / (float)TectonicMonolithPlayer.MaxBlockComboStacks;

    // Стаки НАПРЯМУЮ масштабируют и радиус (380px -> 740px!), и множитель урона (2.20x -> 5.95x!)
    private float SlamRadiusPx => 380f + Stacks * 72f;
    private float SlamDamageMult => 2.20f + Stacks * 0.75f;

    private int _age;
    private int _slamAge;
    private bool _slammed;
    private int _facing = 1;
    private float _swordAngle;
    private Vector2 _impactWorld;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1900;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = WindupTicks + SlamImpactTicks + 4;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_slammed && _slamAge <= 7) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!_slammed)
            return false;

        Vector2 near = Vector2.Clamp(_impactWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, _impactWorld) <= SlamRadiusPx * SlamRadiusPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= SlamDamageMult;
        modifiers.ArmorPenetration += 25 + Stacks * 6;
        if (Stacks >= 3)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
    }

    private void ExecuteSeismicSlam(Player owner)
    {
        _slammed = true;
        _slamAge = 0;
        _impactWorld = owner.MountedCenter + new Vector2(_facing * 88f, 18f);

        // Выбрасываем физические каменные глыбы TectonicBoulderDebris во все стороны (6..16 глыб по стакам!)
        if (Projectile.owner == Main.myPlayer)
        {
            int boulderType = ModContent.ProjectileType<TectonicBoulderDebris>();
            int boulderCount = 6 + Stacks * 2;
            int boulderDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * (0.72f + Stacks * 0.14f)));

            for (int i = 0; i < boulderCount; i++)
            {
                float frac = boulderCount > 1 ? (i / (float)(boulderCount - 1)) : 0.5f;
                // Веер от -155° до -25° (мощный фонтан камней вверх и в обе стороны!)
                float launchAng = MathHelper.Lerp(-2.72f, -0.42f, frac) + Main.rand.NextFloat(-0.10f, 0.10f);
                float spd = Main.rand.NextFloat(10.5f, 18.5f) * (0.85f + 0.35f * StackPower01);
                float scale = Main.rand.NextFloat(0.85f, 1.25f) + StackPower01 * 0.35f;

                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    _impactWorld + new Vector2(Main.rand.NextFloat(-28f, 28f), -6f),
                    launchAng.ToRotationVector2() * spd,
                    boulderType,
                    boulderDmg,
                    6.5f,
                    Projectile.owner,
                    ai0: scale
                );
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.45f, Volume = 1.0f }, _impactWorld);
            SoundEngine.PlaySound(SoundID.Item70 with { Pitch = -0.35f, Volume = 0.98f }, _impactWorld);
            SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact with { Pitch = -0.20f, Volume = 0.96f }, _impactWorld);

            TectonicAfterglowSystem.EmitQuakeRing(_impactWorld, SlamRadiusPx * 2.08f, StackPower01, opacity: 1.0f, maxAge: 34);
            EffectDrawing.SpawnParallaxNeedleWave(_impactWorld, 24 + Stacks * 6, 12f, 44f + Stacks * 5f, MagmaAmber, SolarCore, 0.89f, 9, 20, 1.35f + StackPower01 * 0.45f);
            ParticleSystem.SpawnBurst(EffectDrawing.TectonicRockChunkParticle, _impactWorld, 22 + Stacks * 5, 5f, 22f, 0.90f, 1.75f);
            ParticleSystem.SpawnBurst(EffectDrawing.TectonicAmberEmberParticle, _impactWorld, 18 + Stacks * 4, 4.5f, 19f, 0.85f, 1.60f);

            if (Projectile.owner == Main.myPlayer)
            {
                string tag = Stacks > 0 ? $"TECTONIC QUAKE x{Stacks}!" : "TECTONIC QUAKE!";
                CombatText.NewText(owner.Hitbox, Stacks >= 4 ? SolarCore : MagmaAmber, tag, dramatic: true);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    _impactWorld, Vector2.UnitY, 7.5f + Stacks * 1.4f, 11f, 13 + Stacks, 1500f
                ));
            }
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

        var tp = owner.GetModPlayer<TectonicMonolithPlayer>();
        tp.GrantSlamNoContact(6);

        if (_age == 0)
            _facing = (Projectile.velocity.X >= 0f ? 1 : -1);

        _age++;
        Projectile.timeLeft = 10;
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float fwd = _facing > 0 ? 0f : MathHelper.Pi;
        if (!_slammed)
        {
            float wt = MathHelper.Clamp(_age / (float)WindupTicks, 0f, 1f);
            _swordAngle = fwd + MathHelper.Lerp(-1.35f, -2.55f, wt) * _facing;
            if (_age >= WindupTicks)
                ExecuteSeismicSlam(owner);
        }
        else
        {
            _slamAge++;
            float st = MathHelper.Clamp(_slamAge / (float)SlamImpactTicks, 0f, 1f);
            if (st < 0.30f)
            {
                float d = 1f - MathF.Pow(1f - st / 0.30f, 3f);
                _swordAngle = fwd + MathHelper.Lerp(-2.55f, 0.56f, d) * _facing;
            }
            else if (st < 0.62f)
            {
                _swordAngle = fwd + 0.56f * _facing;
            }
            else
            {
                // Плавный быстрый возврат на плечо (без телепорта спрайта!)
                float rt = (st - 0.62f) / 0.38f;
                float smooth = rt * rt * (3f - 2f * rt);
                float idleAng = _facing > 0 ? -2.28f : -0.86f;
                _swordAngle = MathHelper.Lerp(fwd + 0.56f * _facing, idleAng, smooth);
            }

            if (_slamAge >= SlamImpactTicks)
                Projectile.Kill();
        }

        float armRot = _swordAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * _facing);
        Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
        Projectile.Center = hand;

        bool flip = _facing < 0;
        const float tipAng = -0.7927f;
        tp.ReportActivePose(
            hand,
            _swordAngle + (flip ? tipAng : -tipAng),
            flip,
            scale: 0.66f + StackPower01 * 0.10f,
            glow: 2.25f + StackPower01 * 1.15f
        );
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || !_slammed)
            return false;

        float p = MathHelper.Clamp(_slamAge / (float)SlamImpactTicks, 0f, 1f);
        float fade = 1f - p * p;

        EffectDrawing.BurningShockwaveProfile scaledWave = BaseQuakeWave with
        {
            MaxRadiusPx = SlamRadiusPx * 0.96f,
            EdgeThicknessPx = 28f + Stacks * 4f,
            TrailLengthPx = 115f + Stacks * 18f
        };
        EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _impactWorld, p, in scaledWave, opacity: 1.15f);

        EffectDrawing.DrawSapphireRays(
            Main.spriteBatch,
            _impactWorld - Main.screenPosition,
            diameterPx: MathHelper.Lerp(140f, SlamRadiusPx * 1.45f, p),
            rotation: Main.GlobalTimeWrappedHourly * 2.6f,
            outerColor: BasaltDark,
            innerColor: MagmaAmber,
            coreColor: SolarCore,
            intensity: (0.95f + 0.35f * StackPower01) * fade,
            rayDensity: 1.56f,
            coreRadius: 0.16f
        );

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: _impactWorld - Main.screenPosition,
            forwardRotation: 0f,
            progress: p,
            maxLengthPx: SlamRadiusPx * 1.55f,
            maxThicknessPx: 26f + Stacks * 4f,
            darkColor: BasaltDark,
            glowColor: MagmaAmber,
            coreColor: SolarCore,
            opacity: fade,
            crossRatio: 0.62f
        );

        return false;
    }
}
