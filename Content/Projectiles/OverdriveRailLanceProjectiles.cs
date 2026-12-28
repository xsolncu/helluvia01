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
/// Плазменная электромагнитная детонация в точке попадания Overdrive-рывка Overdrive Rail-Lance!
/// </summary>
public sealed class RailLancePlasmaDetonation : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int BlastTicks = 18;
    private static readonly Color NavyDark = new(10, 20, 44);
    private static readonly Color ElectricCyan = new(64, 232, 255);
    private static readonly Color ArcWhite = new(240, 252, 255);

    private static readonly EffectDrawing.BurningShockwaveProfile RailBlastWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = ArcWhite,
            MidColor = ElectricCyan,
            TrailColor = NavyDark,
            StartRadiusPx = 16f,
            MaxRadiusPx = 195f,
            EdgeThicknessPx = 20f,
            TrailLengthPx = 88f,
            EdgeJaggednessPx = 16f,
            NoiseFrequency = 9.0f,
            TrailTurbulence = 0.74f,
            FlowSpeed = 6.2f,
            ExpandEasePower = 2.20f
        };

    private int DelayTicks => Math.Max(0, (int)Projectile.ai[0]);
    private int _age;
    private int _blastAge;
    private bool _detonated;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 850;

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 40;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_detonated && _blastAge <= 5) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!_detonated)
            return false;

        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, Projectile.Center) <= 145f * 145f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 50;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<OverdriveRailLance>());
    }

    public override void AI()
    {
        _age++;
        if (!_detonated)
        {
            if (_age >= DelayTicks)
            {
                _detonated = true;
                _blastAge = 0;
                Projectile.timeLeft = BlastTicks;

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item94 with { Pitch = 0.15f, Volume = 0.62f }, Projectile.Center);
                    EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 18, 10f, 38f, ElectricCyan, ArcWhite, 0.89f, 7, 15, 1.28f);
                    ParticleSystem.SpawnBurst(EffectDrawing.RailgunSparkShardParticle, Projectile.Center, 12, 4.5f, 16f, 0.74f, 1.40f);
                }
            }
            return;
        }

        _blastAge++;
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(0.32f, 1.05f, 1.45f) * (1f - _blastAge / (float)BlastTicks));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || !_detonated)
            return false;

        float p = MathHelper.Clamp(_blastAge / (float)BlastTicks, 0f, 1f);
        float fade = 1f - p * p;

        EffectDrawing.DrawBurningShockwave(Main.spriteBatch, Projectile.Center, p, in RailBlastWave, opacity: 1.14f);
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: Projectile.Center - Main.screenPosition,
            forwardRotation: Projectile.identity * 0.5f,
            progress: p,
            maxLengthPx: 240f,
            maxThicknessPx: 20f,
            darkColor: NavyDark,
            glowColor: ElectricCyan,
            coreColor: ArcWhite,
            opacity: fade,
            crossRatio: 0.88f
        );

        return false;
    }
}

/// <summary>
/// ЛКМ Overdrive Rail-Lance:
/// - Базовая дальность +30% (430 / 475 / 645px);
/// - В Overdrive луч уходит ЗА ЭКРАН (1850px!) с кольцами Маха и молниями;
/// - Копьё рисуется НАПРЯМУЮ в PreDraw через Main.EntitySpriteDraw (100% всегда видимо!).
/// </summary>
public sealed class OverdriveRailLanceThrustHoldout : ModProjectile
{
    public override string Texture => OverdriveRailLance.AssetPath;

    private static readonly Color NavyDark = new(10, 20, 44);
    private static readonly Color ElectricCyan = new(64, 232, 255);
    private static readonly Color ArcWhite = new(240, 252, 255);

    private int ComboStep => (int)Projectile.ai[0]; // 0, 1, 2
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(9, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private Vector2 _aimDir = Vector2.UnitX;
    private bool _chargeAdded;
    private bool _overdriveActive;
    private Vector2 _handWorld;

    // +30% к базовой дальности; в Overdrive луч уходит далеко за пределы экрана (1850px)!
    private float ThrustReachPx => _overdriveActive
        ? 1850f
        : (ComboStep switch
        {
            0 => 430f,
            1 => 475f,
            _ => 645f
        });

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2600;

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
        return (t >= 0.12f && t <= 0.82f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        float contact = 0f;
        float hitWidth = _overdriveActive ? 92f : (ComboStep == 2 ? 78f : 58f);
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            owner.MountedCenter - _aimDir * 12f,
            owner.MountedCenter + _aimDir * ThrustReachPx,
            hitWidth,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float mult = (ComboStep == 2 ? 1.50f : 1.00f) * (_overdriveActive ? 1.20f : 1.00f);
        modifiers.SourceDamage *= mult;
        modifiers.ArmorPenetration += _overdriveActive ? 40 : (ComboStep == 2 ? 35 : 25);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (!_chargeAdded && owner.active)
        {
            _chargeAdded = true;
            owner.GetModPlayer<OverdriveRailLancePlayer>().AddCapacitorCharge(ComboStep == 2 ? 0.16f : OverdriveRailLancePlayer.ChargePerHit);
        }

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, _overdriveActive ? 18 : 11, 10f, 34f, ElectricCyan, ArcWhite, 0.89f, 7, 14, 1.20f, coneAngle: _aimAngle, coneSpread: 0.90f);
            ParticleSystem.SpawnBurst(EffectDrawing.RailgunSparkShardParticle, target.Center, 6, 4f, 14f, 0.65f, 1.25f);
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

        var lp = owner.GetModPlayer<OverdriveRailLancePlayer>();

        if (_age == 0)
        {
            _overdriveActive = lp.IsOverdriveActive;
            Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            float jitterAng = ComboStep == 0 ? -0.04f : (ComboStep == 1 ? 0.04f : 0f);
            _aimAngle = aim.ToRotation() + jitterAng;
            _aimDir = _aimAngle.ToRotationVector2();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item94 with { Pitch = _overdriveActive ? -0.20f : (ComboStep == 2 ? -0.10f : 0.28f), Volume = _overdriveActive ? 0.92f : 0.70f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(
                    owner.MountedCenter + _aimDir * 48f, _overdriveActive ? 22 : (ComboStep == 2 ? 15 : 9), 11f, _overdriveActive ? 44f : 36f,
                    ElectricCyan, ArcWhite, 0.89f, 7, 14, _overdriveActive ? 1.35f : 1.12f,
                    coneAngle: _aimAngle, coneSpread: 0.42f
                );
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float thrustCurve = t < 0.28f
            ? 1f - MathF.Pow(1f - (t / 0.28f), 3.0f)
            : 1f - MathF.Pow((t - 0.28f) / 0.72f, 1.45f);

        float frontArmRot = _aimAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, frontArmRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, frontArmRot - 0.20f * _facing);

        _handWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, frontArmRot)
            + _aimDir * MathHelper.Lerp(-10f, ComboStep == 2 ? 28f : 20f, thrustCurve);

        Projectile.Center = _handWorld;
        Projectile.rotation = _aimAngle;

        if (!Main.dedServ)
        {
            Lighting.AddLight(_handWorld + _aimDir * 95f, new Vector3(0.32f, 1.00f, 1.38f));
            if (_age % 2 == 0)
            {
                float maxParticleDist = MathF.Min(ThrustReachPx * 0.90f, 920f);
                Vector2 pt = owner.MountedCenter + _aimDir * Main.rand.NextFloat(90f, maxParticleDist);
                ParticleSystem.Spawn(
                    _age % 4 == 0 ? EffectDrawing.RailgunArcNeedleParticle : EffectDrawing.RailgunSparkShardParticle,
                    pt + Main.rand.NextVector2Circular(12f, 12f),
                    _aimDir * Main.rand.NextFloat(6f, 16f),
                    scaleMult: Main.rand.NextFloat(0.68f, 1.30f),
                    lifetimeOverride: 14
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = EffectDrawing.Texture(OverdriveRailLance.AssetPath).Value;
        Texture2D glowTex = EffectDrawing.Texture(OverdriveRailLance.GlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float time = Main.GlobalTimeWrappedHourly;

        // 1. Сначала рисуем плазменный луч, вылетающий из дульного среза копья (+108px)!
        if (_age >= 2)
        {
            float bt = MathHelper.Clamp((_age - 2) / (float)Math.Max(1, DurationTicks - 2), 0f, 1f);
            float fade = 1f - bt * bt;
            float reach = ThrustReachPx * (0.76f + 0.24f * MathF.Min(1f, bt * 2.8f));
            Vector2 startWorld = _handWorld + _aimDir * 102f;
            Vector2 endWorld = owner.MountedCenter + _aimDir * reach;

            EffectDrawing.DrawRailgunPlasmaBeam(
                Main.spriteBatch,
                startWorld: startWorld,
                endWorld: endWorld,
                widthPx: (_overdriveActive ? 116f : (ComboStep == 2 ? 96f : 68f)) * fade,
                opacity: 0.96f * fade,
                overdrive01: (_overdriveActive || ComboStep == 2) ? 1.0f : 0.30f,
                seed: Projectile.identity * 4.7f + ComboStep * 3.1f,
                darkColor: NavyDark,
                cyanColor: ElectricCyan,
                coreColor: ArcWhite
            );

            // Кольца Маха (в Overdrive сразу 3 кольца вдоль уходящего за экран луча!)
            int ringCount = _overdriveActive ? 3 : 1;
            for (int r = 0; r < ringCount; r++)
            {
                float rDist = (32f + r * 145f) + (42f * bt);
                EffectDrawing.Draw3DGyroscopeQuad(
                    Main.spriteBatch,
                    EffectDrawing.SoftShockwaveRing,
                    startWorld + _aimDir * rDist,
                    radiusPx: (24f + r * 14f) + ((_overdriveActive ? 68f : 44f) * bt),
                    spinZ: time * 5.6f * (r % 2 == 0 ? 1f : -1f),
                    pitchX: 0f,
                    yawY: 1.18f,
                    rollAfterZ: _aimAngle,
                    tint: ElectricCyan * (0.88f * fade),
                    additive: true
                );
            }

            if (_overdriveActive || ComboStep == 2)
            {
                EffectDrawing.DrawUltraHDLightning(
                    Main.spriteBatch,
                    startWorld - Main.screenPosition,
                    endWorld - Main.screenPosition,
                    seed: MathF.Floor(time * 24f) * 6.1f + Projectile.identity,
                    thicknessPx: (_overdriveActive ? 3.8f : 3.0f) * fade,
                    maxDisplacementPx: _overdriveActive ? 20f : 14f,
                    opacity: 0.90f * fade,
                    darkShadowColor: NavyDark,
                    primaryGlowColor: ElectricCyan,
                    coreColor: ArcWhite,
                    spawnBranches: _overdriveActive || ComboStep == 2
                );
            }

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: startWorld - Main.screenPosition,
                forwardRotation: _aimAngle,
                progress: bt,
                maxLengthPx: _overdriveActive ? 215f : 145f,
                maxThicknessPx: _overdriveActive ? 18f : 12f,
                darkColor: NavyDark,
                glowColor: ElectricCyan,
                coreColor: ArcWhite,
                opacity: fade,
                crossRatio: 0.65f
            );
        }

        // 2. Прямая гарантированная отрисовка самого спрайта копья Overdrive Rail-Lance!
        bool flip = _facing < 0;
        const float tipAngle = -0.7910f;
        const float lanceScale = 0.60f;
        Vector2 origin = new(51f, flip ? (tex.Height - 204f) : 204f);
        float drawRot = _aimAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = _handWorld - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, drawRot, origin, lanceScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(ElectricCyan, _overdriveActive ? 2.35f : 1.85f), drawRot, origin, lanceScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(ArcWhite, 0.90f * env), drawRot, origin, lanceScale, fx);

        return false;
    }
}

/// <summary>
/// ПКМ Overdrive Rail-Lance (КД 1с • расход 55 маны • анти-клип MeleeMotionHelper) — «Сверхзвуковой Рельсовый Рывок»:
/// - Стремительный электромагнитный рывок к курсору (460px база / 580px Overdrive), копьё выставлено остриём вперёд;
/// - В Overdrive: полная неуязвимость к контактному урону + 1000% урона ЛКМ (10.0x КРИТ, +50 ArmorPen)
///   + плазменные детонации при попадании по врагам!
/// </summary>
public sealed class OverdriveRailLanceDashHoldout : ModProjectile
{
    public override string Texture => OverdriveRailLance.AssetPath;

    private const int DashTicks = 9;
    private const int RecoveryTicks = 5;
    private const float NormalDashDistPx = 460f;
    private const float OverdriveDashDistPx = 580f;
    private const int TrailCap = 14;

    private static readonly Color NavyDark = new(10, 20, 44);
    private static readonly Color ElectricCyan = new(64, 232, 255);
    private static readonly Color ArcWhite = new(240, 252, 255);

    private readonly Vector2[] _dashTrail = new Vector2[TrailCap];
    private int _dashTrailCount;

    private int ItemType => (int)Projectile.ai[0];
    private bool IsOverdriveDash => Projectile.ai[1] > 0.5f;

    private int _age;
    private int _facing = 1;
    private Vector2 _dashDir = Vector2.UnitX;
    private float _dashAngle;
    private Vector2 _startWorld;
    private Vector2 _handWorld;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;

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
        Projectile.timeLeft = DashTicks + RecoveryTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => _age <= DashTicks + 1 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 start = owner.MountedCenter - _dashDir * 30f;
        Vector2 end = owner.MountedCenter + _dashDir * (IsOverdriveDash ? 210f : 168f);
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            start,
            end,
            IsOverdriveDash ? 96f : 68f,
            ref contact
        );
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        // В Overdrive: 1000% урона ЛКМ (10.0x) + гарантированный КРИТ + 50 ArmorPen!
        modifiers.SourceDamage *= IsOverdriveDash ? 10.00f : 2.20f;
        modifiers.ArmorPenetration += IsOverdriveDash ? 50 : 25;
        modifiers.Knockback *= IsOverdriveDash ? 2.0f : 1.25f;
        if (IsOverdriveDash)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (IsOverdriveDash && Projectile.owner == Main.myPlayer)
        {
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                target.Center,
                Vector2.Zero,
                ModContent.ProjectileType<RailLancePlasmaDetonation>(),
                Math.Max(1, (int)MathF.Round(Projectile.damage * 1.65f)),
                4.5f,
                Projectile.owner,
                ai0: 1
            );
        }

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, IsOverdriveDash ? 28 : 14, 12f, IsOverdriveDash ? 48f : 34f,
                ElectricCyan, ArcWhite, 0.89f, 8, 17, IsOverdriveDash ? 1.52f : 1.20f,
                coneAngle: _dashAngle, coneSpread: 1.0f
            );
            ParticleSystem.SpawnBurst(EffectDrawing.RailgunSparkShardParticle, target.Center, IsOverdriveDash ? 14 : 7, 5f, 18f, 0.78f, 1.45f);
            if (IsOverdriveDash && Projectile.owner == Main.myPlayer)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    target.Center, _dashDir, 8.8f, 11f, 12, 1200f
                ));
            }
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var lp = owner.GetModPlayer<OverdriveRailLancePlayer>();

        if (_age == 0)
        {
            _dashDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _dashAngle = _dashDir.ToRotation();
            _facing = _dashDir.X >= 0f ? 1 : -1;
            _startWorld = owner.MountedCenter;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item94 with { Pitch = IsOverdriveDash ? -0.35f : 0.15f, Volume = 1.0f }, _startWorld);
                if (IsOverdriveDash)
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f, Volume = 0.85f }, _startWorld);

                EffectDrawing.SpawnParallaxNeedleWave(
                    _startWorld, IsOverdriveDash ? 28 : 16, 12f, 42f,
                    ElectricCyan, ArcWhite, 0.89f, 8, 17, IsOverdriveDash ? 1.45f : 1.20f,
                    coneAngle: _dashAngle + MathHelper.Pi, coneSpread: 0.90f
                );

                if (IsOverdriveDash && Projectile.owner == Main.myPlayer)
                    CombatText.NewText(owner.Hitbox, ArcWhite, "OVERDRIVE IMPACT!", dramatic: true);
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, (DashTicks + RecoveryTicks) - _age + 1);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // В Overdrive: полная неуязвимость к контактному урону на всём рывке!
        if (IsOverdriveDash)
            lp.GrantNoContact(6);

        if (_age <= DashTicks)
        {
            float distTotal = IsOverdriveDash ? OverdriveDashDistPx : NormalDashDistPx;
            float stepPx = distTotal / DashTicks;
            var res = MeleeMotionHelper.SafeStepMove(owner, _dashDir * stepPx, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = new Vector2(res.HitWallX ? 0f : _dashDir.X * 8.5f, res.HitWallY ? 0f : _dashDir.Y * 8.5f);
            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);

            int keep = Math.Min(_dashTrailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _dashTrail[i] = _dashTrail[i - 1];
            _dashTrail[0] = owner.MountedCenter;
            _dashTrailCount = keep + 1;

            if (!Main.dedServ)
            {
                Lighting.AddLight(owner.MountedCenter, new Vector3(0.35f, 1.10f, 1.50f) * (IsOverdriveDash ? 1.35f : 0.95f));
                EffectDrawing.SpawnParallaxNeedleWave(
                    owner.MountedCenter, IsOverdriveDash ? 5 : 3, 12f, 34f,
                    ElectricCyan, ArcWhite, 0.89f, 6, 12, IsOverdriveDash ? 1.28f : 1.05f,
                    coneAngle: _dashAngle + MathHelper.Pi, coneSpread: 0.36f
                );
                for (int k = 0; k < (IsOverdriveDash ? 3 : 2); k++)
                {
                    ParticleSystem.Spawn(
                        k == 0 ? EffectDrawing.RailgunArcNeedleParticle : EffectDrawing.RailgunSparkShardParticle,
                        owner.MountedCenter + Main.rand.NextVector2Circular(18f, 18f),
                        -_dashDir * Main.rand.NextFloat(7f, 16f),
                        scaleMult: Main.rand.NextFloat(0.75f, 1.40f),
                        lifetimeOverride: 14
                    );
                }
            }
        }
        else
        {
            owner.velocity *= 0.80f;
        }

        float frontArmRot = _dashAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, frontArmRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, frontArmRot - 0.16f * _facing);

        float ext = _age <= DashTicks ? 18f : MathHelper.Lerp(18f, 2f, (_age - DashTicks) / (float)RecoveryTicks);
        _handWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, frontArmRot) + _dashDir * ext;
        Projectile.Center = _handWorld;
        Projectile.rotation = _dashAngle;

        if (_age >= DashTicks + RecoveryTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = EffectDrawing.Texture(OverdriveRailLance.AssetPath).Value;
        Texture2D glowTex = EffectDrawing.Texture(OverdriveRailLance.GlowAssetPath).Value;

        float fade = _age <= DashTicks ? 1f : 1f - ((_age - DashTicks) / (float)RecoveryTicks);
        float time = Main.GlobalTimeWrappedHourly;

        // 1. Электромагнитный плазменный канал вдоль всего рывка (RailgunPlasmaBeam.fx)!
        Vector2 tipWorld = _handWorld + _dashDir * 140f;
        EffectDrawing.DrawRailgunPlasmaBeam(
            Main.spriteBatch,
            startWorld: _startWorld,
            endWorld: tipWorld,
            widthPx: (IsOverdriveDash ? 132f : 78f) * fade,
            opacity: 0.92f * fade,
            overdrive01: IsOverdriveDash ? 1.0f : 0.35f,
            seed: Projectile.identity * 5.7f,
            darkColor: NavyDark,
            cyanColor: ElectricCyan,
            coreColor: ArcWhite
        );

        if (_dashTrailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _dashTrail[0], _dashTrail.AsSpan(0, _dashTrailCount),
                (IsOverdriveDash ? 58f : 36f) * fade, NavyDark, ElectricCyan, ArcWhite, 0.90f * fade, 0.52f
            );
        }

        // Кольцо Маха вокруг острия копья
        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            IsOverdriveDash ? EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation) : EffectDrawing.SoftShockwaveRing,
            _handWorld + _dashDir * 68f,
            radiusPx: (IsOverdriveDash ? 64f : 42f) + 22f * (1f - fade),
            spinZ: time * 7.0f,
            pitchX: 0f,
            yawY: 1.18f,
            rollAfterZ: _dashAngle,
            tint: ElectricCyan * (0.92f * fade),
            additive: true
        );

        EffectDrawing.DrawUltraHDLightning(
            Main.spriteBatch,
            _startWorld - Main.screenPosition,
            tipWorld - Main.screenPosition,
            seed: MathF.Floor(time * 24f) * 6.3f + Projectile.identity,
            thicknessPx: (IsOverdriveDash ? 4.2f : 2.6f) * fade,
            maxDisplacementPx: IsOverdriveDash ? 24f : 14f,
            opacity: 0.92f * fade,
            darkShadowColor: NavyDark,
            primaryGlowColor: ElectricCyan,
            coreColor: ArcWhite,
            spawnBranches: IsOverdriveDash
        );

        // 2. Прямая гарантированная отрисовка самого копья Overdrive Rail-Lance!
        bool flip = _facing < 0;
        const float tipAngle = -0.7910f;
        const float lanceScale = 0.62f;
        Vector2 origin = new(51f, flip ? (tex.Height - 204f) : 204f);
        float drawRot = _dashAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = _handWorld - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, drawRot, origin, lanceScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(ElectricCyan, IsOverdriveDash ? 2.55f : 1.95f), drawRot, origin, lanceScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(ArcWhite, 1.05f * fade), drawRot, origin, lanceScale, fx);

        // 3. Звезда пробития на острие копья
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: tipWorld - Main.screenPosition,
            forwardRotation: _dashAngle,
            progress: MathHelper.Clamp(_age / (float)(DashTicks + RecoveryTicks), 0f, 1f),
            maxLengthPx: IsOverdriveDash ? 320f : 200f,
            maxThicknessPx: IsOverdriveDash ? 24f : 15f,
            darkColor: NavyDark,
            glowColor: ElectricCyan,
            coreColor: ArcWhite,
            opacity: fade,
            crossRatio: 0.55f
        );

        return false;
    }
}
