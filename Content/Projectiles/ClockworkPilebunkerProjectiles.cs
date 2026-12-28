#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// ЛКМ Clockwork Pilebunker:
/// - Набирает полный заряд ровно за 10 попаданий;
/// - При полном заряде (Overdrive) луч удлиняется ровно на +50% (278 -> 417px, на 3-м ударе до 467px!)
///   и оружие бьёт на +25% быстрее, расходуя заряд!
/// </summary>
public sealed class ClockworkPilebunkerThrustHoldout : ModProjectile
{
    public override string Texture => ClockworkPilebunker.AssetPath;

    private static readonly Color BronzeDark = new(24, 14, 10);
    private static readonly Color SteamAmber = new(255, 158, 38);
    private static readonly Color FurnaceOrange = new(255, 84, 22);
    private static readonly Color BrassGold = new(255, 244, 206);

    private static readonly EffectDrawing.BurningShockwaveProfile SteamPopWave =
        EffectDrawing.BurningShockwaveProfile.SeraphicGold with
        {
            CoreColor = BrassGold,
            MidColor = SteamAmber,
            TrailColor = BronzeDark,
            StartRadiusPx = 14f,
            MaxRadiusPx = 165f,
            EdgeThicknessPx = 18f,
            TrailLengthPx = 76f,
            EdgeJaggednessPx = 14f,
            NoiseFrequency = 8.4f,
            TrailTurbulence = 0.65f,
            FlowSpeed = 5.4f,
            ExpandEasePower = 2.25f
        };

    private int RawAi0 => (int)Projectile.ai[0];
    private int ComboStep => RawAi0 % 10;          // 0, 1, 2
    private bool IsOverdriveShot => RawAi0 >= 10;  // +50% длины луча!
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(8, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private Vector2 _aimDir = Vector2.UnitX;
    private bool _pistonFired;
    private bool _chargeCounted;
    private Vector2 _blastWorld;

    private const float BunkerScale = 0.44f;
    private const float BaseBeamReachPx = 278f;

    private float EffectiveReachPx =>
        BaseBeamReachPx * (IsOverdriveShot ? 1.65f : 1.00f) * (ComboStep == 2 ? 1.12f : 1.00f);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 950;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 20;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.14f && t <= 0.78f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            owner.MountedCenter - _aimDir * 10f,
            owner.MountedCenter + _aimDir * EffectiveReachPx,
            IsOverdriveShot ? 84f : (ComboStep == 2 ? 76f : 62f),
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float mult = (ComboStep == 2 ? 1.42f : 1.00f) * (IsOverdriveShot ? 1.25f : 1.00f);
        modifiers.SourceDamage *= mult;
        modifiers.ArmorPenetration += IsOverdriveShot ? 28 : 20;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (!_chargeCounted && !IsOverdriveShot && owner.active)
        {
            _chargeCounted = true;
            owner.GetModPlayer<ClockworkPilebunkerPlayer>().OnLmbHitBuildCharge();
        }

        if (IsOverdriveShot)
            target.AddBuff(BuffID.OnFire3, 5 * 60);

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, IsOverdriveShot ? 15 : 10, 9f, 30f,
                IsOverdriveShot ? FurnaceOrange : SteamAmber, BrassGold,
                0.89f, 7, 14, IsOverdriveShot ? 1.25f : 1.08f,
                coneAngle: _aimAngle, coneSpread: 1.0f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.PilebunkerGearSparkParticle, target.Center, 6, 4f, 13f, 0.65f, 1.25f);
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
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = IsOverdriveShot ? 0.05f : (ComboStep == 2 ? 0.14f : 0.45f), Volume = IsOverdriveShot ? 0.78f : 0.50f }, owner.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item34 with { Pitch = IsOverdriveShot ? 0.35f : 0.22f, Volume = 0.46f }, owner.MountedCenter);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float pistonCurve = t < 0.28f
            ? 1f - MathF.Pow(1f - (t / 0.28f), 3.0f)
            : 1f - MathF.Pow((t - 0.28f) / 0.72f, 1.45f);

        float extend = MathHelper.Lerp(-8f, ComboStep == 2 ? 36f : 28f, pistonCurve);
        Projectile.Center = owner.MountedCenter + _aimDir * extend;
        Projectile.rotation = _aimAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _aimAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Quarter, (_aimAngle + 0.45f * _facing) - MathHelper.PiOver2);

        if (!_pistonFired && _age == 3)
        {
            _pistonFired = true;
            _blastWorld = owner.MountedCenter + _aimDir * (EffectiveReachPx * 0.45f);

            if (!Main.dedServ)
            {
                Vector2 perp = new(-_aimDir.Y, _aimDir.X);
                for (int s = -1; s <= 1; s += 2)
                    ParticleSystem.SpawnBurst(EffectDrawing.PilebunkerSteamOrbParticle, owner.MountedCenter + _aimDir * 32f + perp * (s * 10f), 4, 3f, 9f, 0.70f, 1.30f);

                EffectDrawing.SpawnParallaxNeedleWave(
                    owner.MountedCenter + _aimDir * 44f, IsOverdriveShot ? 16 : 9, 10f, 36f,
                    IsOverdriveShot ? FurnaceOrange : SteamAmber, BrassGold,
                    0.89f, 7, 14, IsOverdriveShot ? 1.28f : 1.12f,
                    coneAngle: _aimAngle, coneSpread: 0.58f
                );

                if ((ComboStep == 2 || IsOverdriveShot) && Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        _blastWorld, -_aimDir, IsOverdriveShot ? 4.2f : 3.2f, 9f, 8, 800f
                    ));
                }
            }
        }

        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center + _aimDir * 56f, new Vector3(1.18f, 0.56f, 0.16f) * (IsOverdriveShot ? 1.25f : 1.0f));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(ClockworkPilebunker.GlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float time = Main.GlobalTimeWrappedHourly;

        bool flip = _facing < 0;
        Vector2 origin = new(72f, flip ? (tex.Height - 183f) : 183f);
        const float tipAngle = -0.7932f;
        float drawRot = _aimAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, lightColor, drawRot, origin, BunkerScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(IsOverdriveShot ? FurnaceOrange : SteamAmber, IsOverdriveShot ? 2.25f : 1.55f), drawRot, origin, BunkerScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(BrassGold, 0.72f * env), drawRot, origin, BunkerScale, fx);

        if (_age >= 2)
        {
            float bt = MathHelper.Clamp((_age - 2) / (float)Math.Max(1, DurationTicks - 2), 0f, 1f);
            float bFade = 1f - bt * bt;
            float reach = EffectiveReachPx * (0.68f + 0.32f * MathF.Min(1f, bt * 2.4f));
            Vector2 muzzle = owner.MountedCenter + _aimDir * 64f;
            Vector2 tip = owner.MountedCenter + _aimDir * reach;
            Vector2 mid = Vector2.Lerp(muzzle, tip, 0.50f);
            float pikeLen = MathF.Max(60f, reach - 64f);

            EffectDrawing.DrawLiquidElementArc(
                Main.spriteBatch,
                worldCenter: mid,
                rotation: _aimAngle,
                lengthPx: pikeLen * 1.08f,
                widthPx: (IsOverdriveShot ? 88f : (ComboStep == 2 ? 74f : 56f)) * bFade,
                opacity: 0.92f * bFade,
                seed: Projectile.identity * 4.3f,
                darkColor: BronzeDark,
                midColor: IsOverdriveShot ? FurnaceOrange : SteamAmber,
                coreColor: BrassGold,
                flowSpeed: IsOverdriveShot ? 15.5f : 13.5f,
                turbulence: 1.28f,
                heat: IsOverdriveShot ? 0.88f : 0.56f
            );

            Texture2D diamond = EffectDrawing.SoftSharpDiamond;
            Texture2D star = EffectDrawing.PointedStarRay;
            Vector2 dOrig = diamond.Size() * 0.5f;
            Vector2 sOrig = star.Size() * 0.5f;
            Main.spriteBatch.Draw(diamond, mid - Main.screenPosition, null, EffectDrawing.Emission(IsOverdriveShot ? FurnaceOrange : SteamAmber, 0.90f * bFade),
                _aimAngle, dOrig, new Vector2((pikeLen * 1.02f) / diamond.Width, ((IsOverdriveShot ? 32f : 22f) * bFade) / diamond.Height), SpriteEffects.None, 0f);
            Main.spriteBatch.Draw(star, mid - Main.screenPosition, null, EffectDrawing.Emission(BrassGold, 0.98f * bFade),
                _aimAngle, sOrig, new Vector2((pikeLen * 0.98f) / star.Width, ((IsOverdriveShot ? 11f : 7.5f) * bFade) / star.Height), SpriteEffects.None, 0f);

            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.SoftShockwaveRing,
                muzzle + _aimDir * (32f * bt),
                radiusPx: 26f + (IsOverdriveShot ? 56f : 42f) * bt,
                spinZ: time * 4.8f,
                pitchX: 0f,
                yawY: 1.18f,
                rollAfterZ: _aimAngle,
                tint: BrassGold * (0.85f * bFade),
                additive: true
            );

            if (IsOverdriveShot)
            {
                EffectDrawing.DrawUltraHDLightning(
                    Main.spriteBatch,
                    muzzle - Main.screenPosition,
                    tip - Main.screenPosition,
                    seed: MathF.Floor(time * 24f) * 6.3f + Projectile.identity,
                    thicknessPx: 2.8f * bFade,
                    maxDisplacementPx: 14f,
                    opacity: 0.86f * bFade,
                    darkShadowColor: BronzeDark,
                    primaryGlowColor: FurnaceOrange,
                    coreColor: BrassGold,
                    spawnBranches: false
                );
            }

            if (ComboStep == 2)
                EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _blastWorld, bt, in SteamPopWave, opacity: 1.05f);
        }

        return false;
    }
}

/// <summary>
/// ПКМ Clockwork Pilebunker — «Реактивный Полёт -> Повторный ПКМ: Длинный Огненный Луч и Взрыв»:
/// 1) Из задней части пайлбанкера бьёт мощное пламя, персонаж разгоняется и летит по направлению курсора
///    (при полном заряде / Overdrive — летит НАМНОГО быстрее, быстро расходуя заряд!);
/// 2) Повторное нажатие ПКМ (или окончание полёта) активирует длинный мощный луч огня (~480px база / ~760px Overdrive!)
///    и взрыв (~170px база / ~340px и 5.6x КРИТ при полном заряде)!
/// </summary>
public sealed class ClockworkPilebunkerJetHoldout : ModProjectile
{
    public override string Texture => ClockworkPilebunker.AssetPath;

    private const int MaxFlightTicks = 175;       // До ~2.9 сек реактивного полёта
    private const int MinFlightBeforeFire = 10;   // Анти-даблклик перед повторным ПКМ
    private const int BeamReleaseTicks = 24;
    private const float BaseBeamLenPx = 490f;
    private const float OverdriveBeamLenPx = 760f;

    private static readonly Color BronzeDark = new(24, 14, 10);
    private static readonly Color SteamAmber = new(255, 158, 38);
    private static readonly Color FurnaceOrange = new(255, 84, 22);
    private static readonly Color BrassGold = new(255, 244, 206);

    private static readonly EffectDrawing.BurningShockwaveProfile NormalJetBlastWave =
        EffectDrawing.BurningShockwaveProfile.SeraphicGold with
        {
            CoreColor = BrassGold,
            MidColor = SteamAmber,
            TrailColor = BronzeDark,
            StartRadiusPx = 18f,
            MaxRadiusPx = 175f,
            EdgeThicknessPx = 22f,
            TrailLengthPx = 88f,
            EdgeJaggednessPx = 16f,
            NoiseFrequency = 8.4f,
            TrailTurbulence = 0.68f,
            FlowSpeed = 5.4f,
            ExpandEasePower = 2.20f
        };

    private static readonly EffectDrawing.BurningShockwaveProfile OverdriveJetBlastWave =
        EffectDrawing.BurningShockwaveProfile.SeraphicGold with
        {
            CoreColor = BrassGold,
            MidColor = FurnaceOrange,
            TrailColor = BronzeDark,
            StartRadiusPx = 24f,
            MaxRadiusPx = 355f,
            EdgeThicknessPx = 32f,
            TrailLengthPx = 148f,
            EdgeJaggednessPx = 24f,
            NoiseFrequency = 9.0f,
            TrailTurbulence = 0.80f,
            FlowSpeed = 6.2f,
            ExpandEasePower = 2.15f
        };

    private int ItemType => (int)Projectile.ai[0];
    private bool StartedOverdrive => Projectile.ai[1] > 0.5f;

    private int _flightTicks;
    private int _beamTicks;
    private bool _beamFired;
    private bool _beamWasOverdrive;
    private bool _hadOverdriveFlight;
    private int _facing = 1;
    private float _aimAngle;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _currentSpeed = 7.5f;
    private Vector2 _fireOriginWorld;

    private float ActiveBeamLen => _beamWasOverdrive ? OverdriveBeamLenPx : BaseBeamLenPx;
    private float ActiveBlastRadius => _beamWasOverdrive ? 225f : 125f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 6; // Луч наносит сочный многократный урон при полном заряде!
        Projectile.timeLeft = 220;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (!_beamFired)
            return false;
        return (_beamTicks >= 1 && _beamTicks <= (_beamWasOverdrive ? 12 : 8)) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!_beamFired)
            return false;

        // 1. Длинный мощный огненный луч!
        float contact = 0f;
        float beamW = _beamWasOverdrive ? 128f : 76f;
        if (Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(), targetHitbox.Size(),
            _fireOriginWorld, _fireOriginWorld + _aimDir * ActiveBeamLen, beamW, ref contact))
            return true;

        // 2. Взрыв в передней точке выстрела!
        Vector2 epicenter = _fireOriginWorld + _aimDir * (_beamWasOverdrive ? 165f : 115f);
        Vector2 near = Vector2.Clamp(epicenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, epicenter) <= ActiveBlastRadius * ActiveBlastRadius;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // При полном заряде луч + взрыв намного мощнее!
        modifiers.SourceDamage *= _beamWasOverdrive ? 3.25f : 1.95f;
        modifiers.ArmorPenetration += _beamWasOverdrive ? 40 : 22;
        modifiers.Knockback *= _beamWasOverdrive ? 1.8f : 1.25f;
        if (_beamWasOverdrive)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        target.AddBuff(BuffID.OnFire3, _beamWasOverdrive ? 7 * 60 : 4 * 60);
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
    }

    private void TriggerFireBeamAndExplosion(Player owner, ClockworkPilebunkerPlayer pb)
    {
        _beamFired = true;
        _beamTicks = 0;
        _beamWasOverdrive = StartedOverdrive || _hadOverdriveFlight || pb.IsFullChargeOverdrive;
        if (pb.IsFullChargeOverdrive)
            pb.DrainAllOverdrive(); // Выплескиваем весь оставшийся заряд в мега-луч и взрыв!

        if (Projectile.owner == Main.myPlayer)
        {
            _aimDir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(_aimDir);
            _aimAngle = _aimDir.ToRotation();
        }
        _facing = _aimDir.X >= 0f ? 1 : -1;
        _fireOriginWorld = owner.MountedCenter + _aimDir * 36f;

        // Ощутимая отдача назад с короткими i-frames
        Vector2 recoil = -_aimDir * (_beamWasOverdrive ? 15.5f : 10.5f);
        recoil.Y = MathF.Min(recoil.Y, -3.5f);
        owner.velocity = recoil;
        owner.immune = true;
        owner.immuneTime = Math.Max(owner.immuneTime, 18);
        owner.fallStart = (int)(owner.position.Y / 16f);

        if (!Main.dedServ)
        {
            Vector2 epicenter = _fireOriginWorld + _aimDir * (_beamWasOverdrive ? 165f : 115f);
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = _beamWasOverdrive ? -0.35f : -0.10f, Volume = 1.0f }, epicenter);
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = _beamWasOverdrive ? -0.22f : 0.05f, Volume = 0.95f }, epicenter);

            EffectDrawing.SpawnParallaxNeedleWave(
                epicenter, _beamWasOverdrive ? 38 : 22, 12f, _beamWasOverdrive ? 54f : 38f,
                FurnaceOrange, BrassGold, 0.89f, 9, 20, _beamWasOverdrive ? 1.62f : 1.28f,
                coneAngle: _aimAngle, coneSpread: 0.95f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.PilebunkerSteamOrbParticle, epicenter, _beamWasOverdrive ? 26 : 14, 5f, 18f, 0.85f, 1.75f);
            ParticleSystem.SpawnBurst(EffectDrawing.PilebunkerGearSparkParticle, epicenter, _beamWasOverdrive ? 24 : 12, 6f, 20f, 0.78f, 1.55f);

            if (Projectile.owner == Main.myPlayer)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    epicenter, _aimDir, _beamWasOverdrive ? 9.0f : 5.5f, 11f, 13, 1150f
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

        var pb = owner.GetModPlayer<ClockworkPilebunkerPlayer>();
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // =====================================================================
        // ФАЗА 1: РЕАКТИВНЫЙ ПОЛЁТ К КУРСОРУ С МОЩНЫМ ПЛАМЕНЕМ ИЗ ЗАДНЕЙ ЧАСТИ!
        // =====================================================================
        if (!_beamFired)
        {
            _flightTicks++;
            bool turbo = pb.IsFullChargeOverdrive;

            if (turbo)
                _hadOverdriveFlight = true;

            // ПКМ быстро сжигает накопленный заряд в полёте!
            if (pb.Pressure01 > 0f)
                pb.BurnJetCharge(turbo ? 0.022f : 0.016f);

            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 toCursor = Main.MouseWorld - owner.MountedCenter;
                if (toCursor.LengthSquared() > 36f)
                {
                    Vector2 targetDir = Vector2.Normalize(toCursor);
                    _aimDir = Vector2.Lerp(_aimDir, targetDir, 0.22f).SafeNormalize(targetDir);
                    _aimAngle = _aimDir.ToRotation();
                }

                // Отпускание ПКМ (после удержания) мгновенно активирует длинный луч огня и взрыв!
                bool holdingRmb = Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface;
                if ((!holdingRmb && _flightTicks >= MinFlightBeforeFire) || _flightTicks >= MaxFlightTicks)
                {
                    TriggerFireBeamAndExplosion(owner, pb);
                    return;
                }
            }
            else if (_flightTicks >= MaxFlightTicks)
            {
                TriggerFireBeamAndExplosion(owner, pb);
                return;
            }

            _facing = _aimDir.X >= 0f ? 1 : -1;
            owner.ChangeDir(_facing);

            // Плавный, мощный разгон к курсору (намного быстрее в Full Charge Overdrive!)
            float maxSpd = turbo ? 26.5f : 18.2f;
            float accel = turbo ? 1.05f : 0.62f;
            _currentSpeed = MathF.Min(maxSpd, _currentSpeed + accel);

            var moveRes = MeleeMotionHelper.SafeStepMove(owner, _aimDir * _currentSpeed, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = new Vector2(
                moveRes.HitWallX ? 0f : _aimDir.X * (_currentSpeed * 0.45f),
                moveRes.HitWallY ? 0f : _aimDir.Y * (_currentSpeed * 0.45f)
            );
            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);

            Projectile.Center = owner.MountedCenter + _aimDir * 14f;
            Projectile.rotation = _aimAngle;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _aimAngle - MathHelper.PiOver2);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (_aimAngle + MathHelper.Pi) - MathHelper.PiOver2);

            if (!Main.dedServ)
            {
                Vector2 rearNozzle = owner.MountedCenter - _aimDir * 24f;
                Lighting.AddLight(rearNozzle, new Vector3(1.30f, 0.52f, 0.14f) * (turbo ? 1.35f : 1.0f));

                if (_flightTicks == 1 || _flightTicks % 12 == 0)
                    SoundEngine.PlaySound(SoundID.Item34 with { Pitch = turbo ? 0.35f : -0.05f, Volume = 0.72f }, rearNozzle);

                int pCount = turbo ? 4 : 2;
                for (int k = 0; k < pCount; k++)
                {
                    Vector2 jetVel = (-_aimDir).RotatedByRandom(0.32f) * Main.rand.NextFloat(turbo ? 12f : 8f, turbo ? 24f : 16f);
                    ParticleSystem.Spawn(
                        k == 0 ? EffectDrawing.PilebunkerEmberNeedleParticle : (k == 1 ? EffectDrawing.PilebunkerSteamOrbParticle : EffectDrawing.PilebunkerGearSparkParticle),
                        rearNozzle + Main.rand.NextVector2Circular(8f, 8f),
                        jetVel,
                        scaleMult: Main.rand.NextFloat(0.75f, turbo ? 1.48f : 1.22f),
                        lifetimeOverride: 15
                    );
                }

                if (turbo && _flightTicks % 3 == 0)
                {
                    EffectDrawing.SpawnParallaxNeedleWave(
                        rearNozzle, 3, 12f, 30f, FurnaceOrange, BrassGold,
                        0.89f, 6, 12, 1.15f, coneAngle: _aimAngle + MathHelper.Pi, coneSpread: 0.42f
                    );
                }
            }
            return;
        }

        // =====================================================================
        // ФАЗА 2: ДЛИННЫЙ ОГНЕННЫЙ ЛУЧ И ВЗРЫВ!
        // =====================================================================
        _beamTicks++;
        owner.ChangeDir(_facing);
        Projectile.Center = owner.MountedCenter + _aimDir * 20f;
        Projectile.rotation = _aimAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _aimAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _aimAngle - MathHelper.PiOver2 - 0.14f * _facing);

        if (!Main.dedServ && _beamTicks <= 14)
        {
            Vector2 samplePt = _fireOriginWorld + _aimDir * Main.rand.NextFloat(40f, ActiveBeamLen);
            ParticleSystem.Spawn(
                _beamTicks % 2 == 0 ? EffectDrawing.PilebunkerEmberNeedleParticle : EffectDrawing.PilebunkerGearSparkParticle,
                samplePt + Main.rand.NextVector2Circular(22f, 22f),
                _aimDir * Main.rand.NextFloat(6f, 16f) + Main.rand.NextVector2Circular(3.5f, 3.5f),
                scaleMult: Main.rand.NextFloat(0.80f, 1.45f),
                lifetimeOverride: 14
            );
        }

        if (_beamTicks >= BeamReleaseTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(ClockworkPilebunker.GlowAssetPath).Value;
        float time = Main.GlobalTimeWrappedHourly;
        bool turbo = owner.GetModPlayer<ClockworkPilebunkerPlayer>().IsFullChargeOverdrive || _beamWasOverdrive;

        // 1. В фазе полёта: МОЩНЫЙ РЕАКТИВНЫЙ ФАКЕЛ ИЗ ЗАДНЕЙ ЧАСТИ PILEBUNKER!
        if (!_beamFired)
        {
            float jetLen = turbo ? 225f : 155f;
            float jetW = turbo ? 78f : 54f;
            Vector2 rearCenter = owner.MountedCenter - _aimDir * (jetLen * 0.52f + 16f);

            EffectDrawing.DrawLiquidElementArc(
                Main.spriteBatch,
                worldCenter: rearCenter,
                rotation: _aimAngle + MathHelper.Pi,
                lengthPx: jetLen,
                widthPx: jetW,
                opacity: 0.96f,
                seed: Projectile.identity * 4.3f,
                darkColor: BronzeDark,
                midColor: turbo ? FurnaceOrange : SteamAmber,
                coreColor: BrassGold,
                flowSpeed: turbo ? 16.5f : 12.5f,
                turbulence: 1.38f,
                heat: turbo ? 0.92f : 0.68f
            );

            // Раскалённое сопло-эмиттер прямо за задней частью пайлбанкера
            Vector2 nozzlePos = owner.MountedCenter - _aimDir * 24f;
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.SoftShockwaveRing,
                nozzlePos,
                radiusPx: turbo ? 46f : 32f,
                spinZ: time * 7.5f,
                pitchX: 0f,
                yawY: 1.18f,
                rollAfterZ: _aimAngle,
                tint: (turbo ? FurnaceOrange : SteamAmber) * 0.92f,
                additive: true
            );

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: nozzlePos - Main.screenPosition,
                forwardRotation: _aimAngle + MathHelper.Pi,
                progress: 0.22f,
                maxLengthPx: turbo ? 165f : 115f,
                maxThicknessPx: turbo ? 16f : 12f,
                darkColor: BronzeDark,
                glowColor: FurnaceOrange,
                coreColor: BrassGold,
                opacity: 0.92f,
                crossRatio: 0.55f
            );
        }

        // 2. Сам пайлбанкер в руках
        bool flip = _facing < 0;
        Vector2 origin = new(72f, flip ? (tex.Height - 183f) : 183f);
        const float tipAngle = -0.7932f;
        float drawRot = _aimAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, drawRot, origin, 0.46f, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(turbo ? FurnaceOrange : SteamAmber, turbo ? 2.35f : 1.80f), drawRot, origin, 0.46f, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(BrassGold, 0.95f), drawRot, origin, 0.46f, fx);

        // 3. В фазе повторного ПКМ: МОЩНЫЙ ДЛИННЫЙ ЛУЧ ОГНЯ + ВЗРЫВ!
        if (_beamFired)
        {
            float bt = MathHelper.Clamp(_beamTicks / (float)BeamReleaseTicks, 0f, 1f);
            float bFade = 1f - bt * bt;
            float len = ActiveBeamLen;
            Vector2 tipWorld = _fireOriginWorld + _aimDir * len;
            Vector2 midWorld = Vector2.Lerp(_fireOriginWorld, tipWorld, 0.50f);
            Vector2 epicenter = _fireOriginWorld + _aimDir * (_beamWasOverdrive ? 165f : 115f);

            // Внешняя объёмная труба ревущего пламени (LiquidFlameArc.fx!)
            EffectDrawing.DrawLiquidElementArc(
                Main.spriteBatch,
                worldCenter: midWorld,
                rotation: _aimAngle,
                lengthPx: len * 1.08f,
                widthPx: (_beamWasOverdrive ? 158f : 94f) * bFade,
                opacity: 0.98f * bFade,
                seed: Projectile.identity * 6.3f,
                darkColor: BronzeDark,
                midColor: _beamWasOverdrive ? FurnaceOrange : SteamAmber,
                coreColor: BrassGold,
                flowSpeed: 15.5f,
                turbulence: 1.42f,
                heat: _beamWasOverdrive ? 0.94f : 0.72f
            );

            // Плотный стержень-ядро луча
            Texture2D diamond = EffectDrawing.SoftSharpDiamond;
            Texture2D star = EffectDrawing.PointedStarRay;
            Vector2 dOrig = diamond.Size() * 0.5f;
            Vector2 sOrig = star.Size() * 0.5f;
            Main.spriteBatch.Draw(diamond, midWorld - Main.screenPosition, null, EffectDrawing.Emission(FurnaceOrange, 0.94f * bFade),
                _aimAngle, dOrig, new Vector2((len * 1.04f) / diamond.Width, ((_beamWasOverdrive ? 62f : 36f) * bFade) / diamond.Height), SpriteEffects.None, 0f);
            Main.spriteBatch.Draw(star, midWorld - Main.screenPosition, null, EffectDrawing.Emission(BrassGold, 0.98f * bFade),
                _aimAngle, sOrig, new Vector2((len * 1.02f) / star.Width, ((_beamWasOverdrive ? 22f : 12f) * bFade) / star.Height), SpriteEffects.None, 0f);

            // Взрыв + эмиттер-лучи в основании луча
            if (_beamWasOverdrive)
            {
                EffectDrawing.DrawBurningShockwave(Main.spriteBatch, epicenter, bt, in OverdriveJetBlastWave, opacity: 1.24f);
                EffectDrawing.DrawUltraHDLightning(
                    Main.spriteBatch, _fireOriginWorld - Main.screenPosition, tipWorld - Main.screenPosition,
                    seed: MathF.Floor(time * 24f) * 6.7f + Projectile.identity,
                    thicknessPx: 4.2f * bFade, maxDisplacementPx: 22f, opacity: 0.92f * bFade,
                    darkShadowColor: BronzeDark, primaryGlowColor: FurnaceOrange, coreColor: BrassGold, spawnBranches: true
                );
            }
            else
            {
                EffectDrawing.DrawBurningShockwave(Main.spriteBatch, epicenter, bt, in NormalJetBlastWave, opacity: 1.08f);
            }

            EffectDrawing.DrawSapphireRays(
                Main.spriteBatch,
                _fireOriginWorld - Main.screenPosition,
                diameterPx: MathHelper.Lerp(_beamWasOverdrive ? 150f : 95f, _beamWasOverdrive ? 360f : 210f, bt),
                rotation: time * 3.0f,
                outerColor: BronzeDark,
                innerColor: FurnaceOrange,
                coreColor: BrassGold,
                intensity: (_beamWasOverdrive ? 1.18f : 0.92f) * bFade,
                rayDensity: 1.55f,
                coreRadius: 0.18f
            );

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: epicenter - Main.screenPosition,
                forwardRotation: _aimAngle,
                progress: bt,
                maxLengthPx: _beamWasOverdrive ? 380f : 230f,
                maxThicknessPx: _beamWasOverdrive ? 30f : 18f,
                darkColor: BronzeDark,
                glowColor: FurnaceOrange,
                coreColor: BrassGold,
                opacity: bFade,
                crossRatio: 0.62f
            );
        }

        return false;
    }
}
