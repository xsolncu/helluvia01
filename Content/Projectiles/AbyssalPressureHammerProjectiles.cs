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
/// Красно-тёмно-синяя глубинная душа, вылетающая из ударов и взрывов Abyssal Pressure Hammer
/// и агрессивно самонаводящаяся на ближайших врагов!
/// </summary>
public sealed class AbyssalPressureSoul : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;

    private static readonly Color AbyssVoid = new(6, 6, 22);
    private static readonly Color AbyssCrimson = new(228, 28, 54);
    private static readonly Color AbyssNavy = new(24, 96, 238);
    private static readonly Color SoulCore = new(255, 222, 232);

    private bool IsCrimson => Projectile.ai[0] > 0.5f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 650;

    public override void SetDefaults()
    {
        Projectile.width = 22;
        Projectile.height = 22;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.timeLeft = 180;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 22;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<AbyssalPressureHammer>());
    }

    public override void AI()
    {
        _age++;

        if (_age >= 12)
        {
            NPC? best = null;
            float bestSq = 920f * 920f;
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

            if (best != null)
            {
                Vector2 want = (best.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 14.5f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, want, 0.085f);
            }
            else
            {
                Projectile.velocity *= 0.985f;
            }
        }
        else
        {
            Projectile.velocity *= 0.96f;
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
            Lighting.AddLight(Projectile.Center, IsCrimson ? new Vector3(0.95f, 0.16f, 0.26f) : new Vector3(0.16f, 0.36f, 1.05f));
            if (_age % 4 == 0)
            {
                ParticleSystem.Spawn(
                    IsCrimson ? EffectDrawing.AbyssalCrimsonSoulOrbParticle : EffectDrawing.AbyssalNavySoulOrbParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(5f, 5f),
                    -Projectile.velocity * 0.18f,
                    scaleMult: 0.65f,
                    lifetimeOverride: 13
                );
            }
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
        {
            ParticleSystem.SpawnBurst(
                IsCrimson ? EffectDrawing.AbyssalCrimsonSoulOrbParticle : EffectDrawing.AbyssalNavySoulOrbParticle,
                Projectile.Center, 6, 2.5f, 10f, 0.65f, 1.25f
            );
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 8, 7f, 22f, IsCrimson ? AbyssCrimson : AbyssNavy, SoulCore, 0.89f, 6, 13, 0.95f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fade = MathHelper.Clamp(Projectile.timeLeft / 12f, 0f, 1f);
        Color primary = IsCrimson ? AbyssCrimson : AbyssNavy;
        Color secondary = IsCrimson ? AbyssNavy : AbyssCrimson;

        if (_trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, Projectile.Center, _trail.AsSpan(0, _trailCount),
                18f * fade, AbyssVoid, primary, secondary, 0.92f * fade, 0.64f
            );
        }

        Texture2D orb = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        Main.spriteBatch.Draw(orb, pos, null, EffectDrawing.Emission(secondary, 0.72f * fade), 0f, orb.Size() * 0.5f, 34f / orb.Width, SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Emission(primary, 0.96f * fade), Projectile.rotation, diamond.Size() * 0.5f, new Vector2(36f / diamond.Width, 16f / diamond.Height), SpriteEffects.None, 0f);
        Main.spriteBatch.Draw(diamond, pos, null, EffectDrawing.Emission(SoulCore, 0.96f * fade), Projectile.rotation, diamond.Size() * 0.5f, new Vector2(22f / diamond.Width, 7.5f / diamond.Height), SpriteEffects.None, 0f);

        return false;
    }
}

/// <summary>
/// Глубинный взрыв давления, срабатывающий на каждом враге, задетом брошенным молотом (ПКМ)!
/// </summary>
public sealed class AbyssalPressureExplosion : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int BlastTicks = 20;

    private static readonly Color AbyssVoid = new(6, 6, 22);
    private static readonly Color AbyssCrimson = new(228, 28, 54);
    private static readonly Color AbyssNavy = new(24, 96, 238);
    private static readonly Color SoulCore = new(255, 222, 232);

    private static readonly EffectDrawing.BurningShockwaveProfile AbyssWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = SoulCore,
            MidColor = AbyssCrimson,
            TrailColor = AbyssNavy,
            StartRadiusPx = 18f,
            MaxRadiusPx = 225f,
            EdgeThicknessPx = 24f,
            TrailLengthPx = 104f,
            EdgeJaggednessPx = 18f,
            NoiseFrequency = 8.8f,
            TrailTurbulence = 0.78f,
            FlowSpeed = 6.2f,
            ExpandEasePower = 2.15f
        };

    private int _age;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 900;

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
        Projectile.timeLeft = BlastTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => _age <= 5 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, Projectile.Center) <= 175f * 175f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 28;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<AbyssalPressureHammer>());
    }

    public override void AI()
    {
        if (_age == 0 && !Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.35f, Volume = 0.85f }, Projectile.Center);
            EffectDrawing.SpawnParallaxNeedleWave(Projectile.Center, 22, 11f, 42f, AbyssCrimson, AbyssNavy, 0.89f, 8, 17, 1.38f);
            ParticleSystem.SpawnBurst(EffectDrawing.AbyssalCrimsonSoulOrbParticle, Projectile.Center, 12, 4f, 15f, 0.80f, 1.50f);
            ParticleSystem.SpawnBurst(EffectDrawing.AbyssalNavySoulOrbParticle, Projectile.Center, 12, 4f, 15f, 0.80f, 1.50f);
        }

        _age++;
        if (!Main.dedServ)
            Lighting.AddLight(Projectile.Center, new Vector3(1.15f, 0.28f, 1.05f) * (1f - _age / (float)BlastTicks));
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float p = MathHelper.Clamp(_age / (float)BlastTicks, 0f, 1f);
        float fade = 1f - p * p;

        EffectDrawing.DrawSapphireRays(
            Main.spriteBatch,
            Projectile.Center - Main.screenPosition,
            diameterPx: MathHelper.Lerp(95f, 300f, p),
            rotation: Main.GlobalTimeWrappedHourly * 2.8f + Projectile.identity,
            outerColor: AbyssNavy,
            innerColor: AbyssCrimson,
            coreColor: SoulCore,
            intensity: 1.05f * fade,
            rayDensity: 1.50f,
            coreRadius: 0.16f
        );

        EffectDrawing.DrawBurningShockwave(Main.spriteBatch, Projectile.Center, p, in AbyssWave, opacity: 1.15f);

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: Projectile.Center - Main.screenPosition,
            forwardRotation: Projectile.identity * 0.6f,
            progress: p,
            maxLengthPx: 295f,
            maxThicknessPx: 24f,
            darkColor: AbyssVoid,
            glowColor: AbyssCrimson,
            coreColor: SoulCore,
            opacity: fade,
            crossRatio: 0.88f
        );

        return false;
    }
}

/// <summary>
/// ЛКМ Abyssal Pressure Hammer:
/// - ai[0] == 0: зарядка ТОЛЬКО при удержании ЛКМ (2с = 120 тиков) с мощнейшими эффектами глубинного давления;
///   отпускание ЛКМ до завершения зарядки плавно отменяет замах без удара!
/// - ai[0] == 1: мгновенный полноэкранный удар (после телепорта на летящий молот)!
/// - После удара (и при отмене) молот плавно и быстро возвращается ровно в угол IdleStance (-0.92f) без телепорта спрайта!
/// </summary>
public sealed class AbyssalHammerSlamHoldout : ModProjectile
{
    public override string Texture => AbyssalPressureHammer.AssetPath;

    private const int WindupTicksFull = 2 * 60; // Ровно 2 секунды удержания ЛКМ!
    private const int WindupTicksInstant = 5;   // Мгновенный удар после телепорта на молот!
    private const int CancelReturnTicks = 9;    // Плавная быстрая отмена обратно в стойку покоя!
    private const int SlamStrikeTicks = 7;      // Молниеносный сокрушительный удар вниз
    private const int SlamHoldTicks = 9;        // Тяжёлая фиксация удара на земле
    private const int SlamReturnTicks = 13;     // Плавный быстрый возврат в точный угол IdleStance!
    private const int SlamTotalTicks = SlamStrikeTicks + SlamHoldTicks + SlamReturnTicks;
    private const float FullScreenSmashRadiusPx = 720f;
    private const float IdleBladeAngleOffset = -0.92f;
    private const float IdleArmAngleOffset = -0.85f;

    private static readonly Color AbyssVoid = new(6, 6, 22);
    private static readonly Color AbyssCrimson = new(228, 28, 54);
    private static readonly Color AbyssNavy = new(24, 96, 238);
    private static readonly Color SoulCore = new(255, 222, 232);

    private static readonly EffectDrawing.BurningShockwaveProfile FullScreenAbyssWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = SoulCore,
            MidColor = AbyssCrimson,
            TrailColor = AbyssNavy,
            StartRadiusPx = 28f,
            MaxRadiusPx = 710f,
            EdgeThicknessPx = 38f,
            TrailLengthPx = 195f,
            EdgeJaggednessPx = 28f,
            NoiseFrequency = 9.4f,
            TrailTurbulence = 0.82f,
            FlowSpeed = 6.5f,
            ExpandEasePower = 2.05f
        };

    private static readonly EffectDrawing.BurningShockwaveProfile InnerNavyWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = AbyssNavy,
            MidColor = AbyssCrimson,
            TrailColor = AbyssVoid,
            StartRadiusPx = 18f,
            MaxRadiusPx = 540f,
            EdgeThicknessPx = 28f,
            TrailLengthPx = 140f,
            EdgeJaggednessPx = 22f,
            NoiseFrequency = 8.6f,
            TrailTurbulence = 0.76f,
            FlowSpeed = 5.8f,
            ExpandEasePower = 2.20f
        };

    private enum SlamState { Windup = 0, CancelReturn = 1, ImpactAndReturn = 2 }

    private bool IsInstantTeleportSlam => Projectile.ai[0] > 0.5f;
    private int ItemType => (int)Projectile.ai[1];
    private int WindupDuration => IsInstantTeleportSlam ? WindupTicksInstant : WindupTicksFull;

    private SlamState _state = SlamState.Windup;
    private int _age;
    private int _stateAge;
    private int _facing = 1;
    private float _hammerAngle;
    private float _cancelStartAngle;
    private Vector2 _impactWorld;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1950;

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
        Projectile.timeLeft = 220;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_state == SlamState.ImpactAndReturn && _stateAge <= 7) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_state != SlamState.ImpactAndReturn)
            return false;

        Vector2 near = Vector2.Clamp(_impactWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, _impactWorld) <= FullScreenSmashRadiusPx * FullScreenSmashRadiusPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 2.35f;
        modifiers.ArmorPenetration += 32;
        if (IsInstantTeleportSlam || Vector2.DistanceSquared(target.Center, _impactWorld) <= 280f * 280f)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
    }

    private static float SmoothStep01(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return x * x * (3f - 2f * x);
    }

    private void ExecuteFullScreenSmash(Player owner)
    {
        _state = SlamState.ImpactAndReturn;
        _stateAge = 0;
        _impactWorld = owner.MountedCenter + new Vector2(_facing * 72f, 18f);

        if (Projectile.owner == Main.myPlayer)
        {
            int soulType = ModContent.ProjectileType<AbyssalPressureSoul>();
            int soulDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.72f));
            const int soulCount = 10;

            for (int i = 0; i < soulCount; i++)
            {
                float ang = (MathHelper.TwoPi * i / soulCount) + Main.rand.NextFloat(-0.16f, 0.16f);
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    _impactWorld,
                    ang.ToRotationVector2() * Main.rand.NextFloat(11f, 17f),
                    soulType,
                    soulDmg,
                    3.0f,
                    Projectile.owner,
                    ai0: (i % 2 == 0) ? 1f : 0f
                );
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.48f, Volume = 1.0f }, _impactWorld);
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.35f, Volume = 0.96f }, _impactWorld);
            SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.30f, Volume = 0.85f }, _impactWorld);

            EffectDrawing.SpawnParallaxNeedleWave(_impactWorld, 48, 14f, 62f, AbyssCrimson, AbyssNavy, 0.89f, 11, 22, 1.72f);
            ParticleSystem.SpawnBurst(EffectDrawing.AbyssalCrimsonSoulOrbParticle, _impactWorld, 26, 5f, 22f, 0.90f, 1.80f);
            ParticleSystem.SpawnBurst(EffectDrawing.AbyssalNavySoulOrbParticle, _impactWorld, 26, 5f, 22f, 0.90f, 1.80f);
            ParticleSystem.SpawnBurst(EffectDrawing.AbyssalPressureShardParticle, _impactWorld, 22, 6f, 24f, 0.85f, 1.65f);

            if (Projectile.owner == Main.myPlayer)
            {
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    _impactWorld, Vector2.UnitY, 11.5f, 11f, 16, 1500f
                ));
            }
        }
    }

    internal static void DrawAbyssalChargeSpectacle(
        SpriteBatch sb,
        Vector2 headPos,
        Vector2 playerBottom,
        float c01,
        float time,
        int seedId,
        bool showBar)
    {
        float pulse = 0.5f + 0.5f * MathF.Sin(time * (7.5f + 10f * c01));
        Color blendCol = Color.Lerp(AbyssNavy, AbyssCrimson, c01);

        // 1. Внешняя сжимающаяся 3D-печать SeraphicPentagram + встречная CelestialOccult!
        EffectDrawing.Draw3DGyroscopeQuad(
            sb,
            EffectDrawing.GetMagicSeal(MagicSealStyle.SeraphicPentagram),
            headPos,
            radiusPx: MathHelper.Lerp(148f, 44f, c01) + 6f * pulse,
            spinZ: time * (2.6f + 6.5f * c01),
            pitchX: 0f,
            yawY: 0f,
            rollAfterZ: 0f,
            tint: AbyssNavy * (0.65f + 0.30f * c01),
            additive: true
        );
        EffectDrawing.Draw3DGyroscopeQuad(
            sb,
            EffectDrawing.GetMagicSeal(MagicSealStyle.CelestialOccult),
            headPos,
            radiusPx: MathHelper.Lerp(42f, 88f, c01),
            spinZ: -time * (3.8f + 5.8f * c01),
            pitchX: 0.42f * MathF.Sin(time * 2.5f),
            yawY: 0.42f * MathF.Cos(time * 2.1f),
            rollAfterZ: 0f,
            tint: AbyssCrimson * (0.52f + 0.45f * c01),
            additive: true
        );

        // 2. Повторяющиеся схлопывающиеся кольца глубинного давления к головке молота!
        for (int k = 0; k < 2; k++)
        {
            float cyc = ((time * (1.45f + 1.1f * c01) + k * 0.5f) % 1f);
            float ringR = MathHelper.Lerp(165f + 35f * c01, 14f, cyc);
            float ringA = MathF.Sin(cyc * MathHelper.Pi) * (0.55f + 0.42f * c01);
            EffectDrawing.Draw3DGyroscopeQuad(
                sb,
                EffectDrawing.SoftShockwaveRing,
                headPos,
                radiusPx: ringR,
                spinZ: time * 4f * (k == 0 ? 1f : -1f),
                pitchX: 0f,
                yawY: 0f,
                rollAfterZ: 0f,
                tint: (k == 0 ? AbyssCrimson : AbyssNavy) * ringA,
                additive: true
            );
        }

        // 3. Растущая корона лучей DrawSapphireRays внутри клетки головки молота!
        EffectDrawing.DrawSapphireRays(
            sb,
            headPos - Main.screenPosition,
            diameterPx: MathHelper.Lerp(62f, 235f, c01) + 18f * pulse,
            rotation: time * (2.2f + 3.4f * c01),
            outerColor: AbyssNavy,
            innerColor: AbyssCrimson,
            coreColor: SoulCore,
            intensity: 0.48f + 0.72f * c01,
            rayDensity: 1.48f,
            coreRadius: 0.14f + 0.05f * c01
        );

        // 4. Потрескивающие глубинные молнии, стягивающиеся прямо в ядро молота!
        int boltCount = c01 >= 0.65f ? 3 : (c01 >= 0.25f ? 2 : 1);
        float boltStep = MathF.Floor(time * (14f + 12f * c01));
        for (int b = 0; b < boltCount; b++)
        {
            float ang = (boltStep * 2.13f + b * 2.094f + seedId * 0.7f);
            float dist = MathHelper.Lerp(155f, 82f, c01);
            Vector2 outerPt = headPos + ang.ToRotationVector2() * dist;
            Color primaryBolt = b % 2 == 0 ? AbyssCrimson : AbyssNavy;
            EffectDrawing.DrawUltraHDLightning(
                sb,
                outerPt - Main.screenPosition,
                headPos - Main.screenPosition,
                seed: boltStep * 7.1f + b * 19.3f + seedId,
                thicknessPx: MathHelper.Lerp(2.0f, 3.8f, c01),
                maxDisplacementPx: MathHelper.Lerp(16f, 26f, c01),
                opacity: 0.65f + 0.32f * c01,
                darkShadowColor: AbyssVoid,
                primaryGlowColor: primaryBolt,
                coreColor: SoulCore,
                spawnBranches: c01 > 0.55f
            );
        }

        // 5. Острый звёздный блик-перекрестие при нарастании критического давления!
        if (c01 > 0.18f)
        {
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: headPos - Main.screenPosition,
                forwardRotation: time * 1.4f,
                progress: 0.18f,
                maxLengthPx: MathHelper.Lerp(70f, 225f, c01) * (0.85f + 0.22f * pulse),
                maxThicknessPx: MathHelper.Lerp(8f, 18f, c01),
                darkColor: AbyssVoid,
                glowColor: blendCol,
                coreColor: SoulCore,
                opacity: 0.75f + 0.25f * c01,
                crossRatio: 0.85f
            );
        }

        // 6. Полоска зарядки 2с под персонажем
        if (showBar)
        {
            EffectDrawing.DrawMeleeChargeBar(
                sb,
                playerBottom + new Vector2(0f, 18f),
                c01,
                widthPx: 68f,
                darkColor: AbyssVoid,
                fillColor: blendCol,
                coreColor: SoulCore
            );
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
            Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _facing = aim.X >= 0f ? 1 : -1;
            if (!Main.dedServ && !IsInstantTeleportSlam)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.45f, Volume = 0.84f }, owner.MountedCenter);
        }

        _age++;
        Projectile.timeLeft = 12;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float fwd = _facing > 0 ? 0f : MathHelper.Pi;
        float idleAngle = fwd + IdleBladeAngleOffset * _facing;

        // =====================================================================
        // СОСТОЯНИЕ 1: ЗАРЯДКА ПРИ УДЕРЖАНИИ ЛКМ (можно отменить, отпустив ЛКМ!)
        // =====================================================================
        if (_state == SlamState.Windup)
        {
            if (!IsInstantTeleportSlam && Projectile.owner == Main.myPlayer)
            {
                _facing = Main.MouseWorld.X >= owner.MountedCenter.X ? 1 : -1;
                fwd = _facing > 0 ? 0f : MathHelper.Pi;
                idleAngle = fwd + IdleBladeAngleOffset * _facing;

                bool holdingLmb = Main.mouseLeft && !Main.mapFullscreen && !owner.mouseInterface;
                if (!holdingLmb && _age >= 2)
                {
                    _state = SlamState.CancelReturn;
                    _stateAge = 0;
                    _cancelStartAngle = _hammerAngle;
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.55f, Volume = 0.45f }, owner.MountedCenter);
                        ParticleSystem.SpawnBurst(EffectDrawing.AbyssalNavySoulOrbParticle, Projectile.Center + _hammerAngle.ToRotationVector2() * 90f, 8, 2.5f, 8f, 0.65f, 1.15f);
                    }
                    return;
                }
            }

            owner.ChangeDir(_facing);
            float c01 = MathHelper.Clamp(_age / (float)WindupDuration, 0f, 1f);
            float easeCharge = SmoothStep01(c01);
            _hammerAngle = MathHelper.Lerp(idleAngle, fwd - 2.55f * _facing, easeCharge);

            float frontArmRot = _hammerAngle - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, frontArmRot);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, frontArmRot - 0.16f * _facing);
            Projectile.Center = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, frontArmRot);

            if (!Main.dedServ && !IsInstantTeleportSlam)
            {
                Vector2 headPos = Projectile.Center + _hammerAngle.ToRotationVector2() * 96f;
                Lighting.AddLight(headPos, new Vector3(1.18f, 0.26f, 1.12f) * (0.55f + 1.05f * c01));

                // Звуковые импульсы нарастающего давления на 35%, 70% и 92% зарядки!
                if (_age == (int)(WindupDuration * 0.35f) || _age == (int)(WindupDuration * 0.70f) || _age == (int)(WindupDuration * 0.92f))
                {
                    SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.35f + 0.55f * c01, Volume = 0.85f }, headPos);
                    EffectDrawing.SpawnParallaxNeedleWave(headPos, 10 + (int)(10 * c01), 7f, 24f, AbyssCrimson, AbyssNavy, 0.89f, 6, 13, 1.05f);
                }

                // Спиральный вихрь частиц давления, втягиваемых в головку молота!
                int spawnCount = c01 > 0.65f ? 3 : 2;
                if (_age % 2 == 0)
                {
                    for (int k = 0; k < spawnCount; k++)
                    {
                        float rOff = Main.rand.NextFloat(64f, 165f) * (1.15f - 0.35f * c01);
                        Vector2 dir = Main.rand.NextVector2Unit();
                        Vector2 tang = new(-dir.Y, dir.X);
                        Vector2 pPos = headPos + dir * rOff;
                        Vector2 pVel = -dir * (rOff * 0.105f) + tang * (3.2f * _facing);
                        ParticleSystemStyle st = (k % 3) switch
                        {
                            0 => EffectDrawing.AbyssalCrimsonSoulOrbParticle,
                            1 => EffectDrawing.AbyssalNavySoulOrbParticle,
                            _ => EffectDrawing.AbyssalPressureNeedleParticle
                        };
                        ParticleSystem.Spawn(st, pPos, pVel, 0.80f + 0.55f * c01, 15);
                    }
                }

                // Лёгкая дрожь камеры на пике критического давления (80%..100%)
                if (c01 > 0.80f && _age % 8 == 0 && Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        headPos, Main.rand.NextVector2Unit(), 1.8f, 9f, 5, 800f
                    ));
                }
            }

            if (_age >= WindupDuration)
                ExecuteFullScreenSmash(owner);

            return;
        }

        // =====================================================================
        // СОСТОЯНИЕ 2: ПЛАВНАЯ БЫСТРАЯ ОТМЕНА ЗАРЯДКИ ОБРАТНО В IDLESTANCE!
        // =====================================================================
        if (_state == SlamState.CancelReturn)
        {
            _stateAge++;
            owner.ChangeDir(_facing);
            float ct = SmoothStep01(_stateAge / (float)CancelReturnTicks);
            _hammerAngle = MathHelper.Lerp(_cancelStartAngle, idleAngle, ct);

            float targetIdleArm = IdleArmAngleOffset * _facing;
            float curArm = MathHelper.Lerp(_hammerAngle - MathHelper.PiOver2, targetIdleArm, ct);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, curArm);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, curArm - 0.14f * _facing);
            Projectile.Center = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, curArm)
                + Vector2.Lerp(Vector2.Zero, new Vector2(2f * _facing, 3f), ct);

            if (_stateAge >= CancelReturnTicks)
                Projectile.Kill();
            return;
        }

        // =====================================================================
        // СОСТОЯНИЕ 3: УДАР + ТЯЖЁЛАЯ ФИКСАЦИЯ + ПЛАВНЫЙ БЫСТРЫЙ ВОЗВРАТ В IDLESTANCE!
        // =====================================================================
        _stateAge++;
        owner.ChangeDir(_facing);

        float impactDownAngle = fwd + 0.58f * _facing;
        float impactHoldAngle = fwd + 0.50f * _facing;
        float armRot;
        Vector2 idleHandNudge = Vector2.Zero;

        if (_stateAge <= SlamStrikeTicks)
        {
            float st = MathHelper.Clamp(_stateAge / (float)SlamStrikeTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - st, 3.0f);
            _hammerAngle = MathHelper.Lerp(fwd - 2.55f * _facing, impactDownAngle, ease);
            armRot = _hammerAngle - MathHelper.PiOver2;
        }
        else if (_stateAge <= SlamStrikeTicks + SlamHoldTicks)
        {
            float ht = (_stateAge - SlamStrikeTicks) / (float)SlamHoldTicks;
            _hammerAngle = MathHelper.Lerp(impactDownAngle, impactHoldAngle, SmoothStep01(ht));
            armRot = _hammerAngle - MathHelper.PiOver2;
        }
        else
        {
            // Плавный быстрый возврат прямо в угол и руку IdleStance — 0 телепортации спрайта!
            float rt = SmoothStep01((_stateAge - (SlamStrikeTicks + SlamHoldTicks)) / (float)SlamReturnTicks);
            _hammerAngle = MathHelper.Lerp(impactHoldAngle, idleAngle, rt);
            float slamEndArm = impactHoldAngle - MathHelper.PiOver2;
            float idleArm = IdleArmAngleOffset * _facing;
            armRot = MathHelper.Lerp(slamEndArm, idleArm, rt);
            idleHandNudge = Vector2.Lerp(Vector2.Zero, new Vector2(2f * _facing, 3f), rt);
        }

        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * _facing);
        Projectile.Center = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot) + idleHandNudge;

        if (_stateAge >= SlamTotalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = EffectDrawing.Texture(AbyssalPressureHammer.AssetPath).Value;
        Texture2D glowTex = EffectDrawing.Texture(AbyssalPressureHammer.GlowAssetPath).Value;
        float time = Main.GlobalTimeWrappedHourly;

        if (_state == SlamState.Windup)
        {
            float c01 = MathHelper.Clamp(_age / (float)WindupDuration, 0f, 1f);
            Vector2 headPos = Projectile.Center + _hammerAngle.ToRotationVector2() * 96f;
            DrawAbyssalChargeSpectacle(Main.spriteBatch, headPos, owner.Bottom, c01, time, Projectile.identity, showBar: !IsInstantTeleportSlam);
        }
        else if (_state == SlamState.ImpactAndReturn)
        {
            float p = MathHelper.Clamp(_stateAge / (float)Math.Max(1, SlamTotalTicks - 4), 0f, 1f);
            float fade = 1f - p * p;

            if (fade > 0.01f)
            {
                EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _impactWorld, p, in FullScreenAbyssWave, opacity: 1.18f);
                EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _impactWorld, p, in InnerNavyWave, opacity: 1.05f);

                EffectDrawing.Draw3DGyroscopeQuad(
                    Main.spriteBatch,
                    EffectDrawing.GetMagicSeal(MagicSealStyle.SeraphicPentagram),
                    _impactWorld,
                    radiusPx: MathHelper.Lerp(140f, 520f, p),
                    spinZ: time * 2.5f,
                    pitchX: 1.08f,
                    yawY: 0f,
                    rollAfterZ: 0f,
                    tint: AbyssNavy * (0.72f * fade),
                    additive: true
                );

                EffectDrawing.DrawSapphireRays(
                    Main.spriteBatch,
                    _impactWorld - Main.screenPosition,
                    diameterPx: MathHelper.Lerp(180f, 640f, p),
                    rotation: time * 2.4f,
                    outerColor: AbyssNavy,
                    innerColor: AbyssCrimson,
                    coreColor: SoulCore,
                    intensity: 1.18f * fade,
                    rayDensity: 1.60f,
                    coreRadius: 0.16f
                );

                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: _impactWorld - Main.screenPosition,
                    forwardRotation: 0f,
                    progress: p,
                    maxLengthPx: 620f,
                    maxThicknessPx: 36f,
                    darkColor: AbyssVoid,
                    glowColor: AbyssCrimson,
                    coreColor: SoulCore,
                    opacity: fade,
                    crossRatio: 0.72f
                );
            }
        }

        // Сам молот рисуется напрямую с плавным переходом масштаба к IdleStance (0.62f)!
        bool flip = _facing < 0;
        const float tipAngle = -0.7999f;
        float hScale = 0.62f;
        Vector2 origin = new(68f, flip ? (tex.Height - 189f) : 189f);
        float drawRot = _hammerAngle + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

        float chargeVib = (_state == SlamState.Windup && !IsInstantTeleportSlam)
            ? MathF.Max(0f, (_age / (float)WindupDuration) - 0.35f) * 3.8f
            : 0f;
        Vector2 jitter = chargeVib > 0.05f ? Main.rand.NextVector2Circular(chargeVib, chargeVib) : Vector2.Zero;
        Vector2 screenPos = Projectile.Center - Main.screenPosition + jitter;

        float glowBoost = _state == SlamState.Windup ? (1.65f + 1.15f * MathHelper.Clamp(_age / (float)WindupDuration, 0f, 1f)) : 1.95f;
        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, drawRot, origin, hScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(AbyssCrimson, glowBoost), drawRot, origin, hScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(AbyssNavy, glowBoost * 0.74f), drawRot, origin, hScale, fx);

        return false;
    }
}

/// <summary>
/// ПКМ Abyssal Pressure Hammer — 2-секундная зрелищная зарядка (120 тиков) -> бросок молота к курсору!
/// </summary>
public sealed class AbyssalHammerThrowHoldout : ModProjectile
{
    public override string Texture => AbyssalPressureHammer.AssetPath;

    private const int ChargeTicks = 2 * 60;

    private static readonly Color AbyssVoid = new(6, 6, 22);
    private static readonly Color AbyssCrimson = new(228, 28, 54);
    private static readonly Color AbyssNavy = new(24, 96, 238);

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 950;

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = ChargeTicks + 4;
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

        if (_age == 0 && !Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.35f, Volume = 0.85f }, owner.MountedCenter);

        _age++;
        Projectile.timeLeft = Math.Max(1, ChargeTicks - _age + 2);

        if (Projectile.owner == Main.myPlayer)
        {
            _aimDir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
        }
        else if (_age == 1)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
        }

        _facing = _aimDir.X >= 0f ? 1 : -1;
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float c01 = MathHelper.Clamp(_age / (float)ChargeTicks, 0f, 1f);
        float windBackAngle = _aimAngle + MathHelper.Lerp(-1.15f, -2.35f, c01) * _facing;
        float frontArmRot = windBackAngle - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, frontArmRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, frontArmRot - 0.16f * _facing);
        Projectile.Center = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, frontArmRot);
        Projectile.rotation = windBackAngle;

        if (!Main.dedServ)
        {
            Vector2 headPos = Projectile.Center + windBackAngle.ToRotationVector2() * 94f;
            Lighting.AddLight(headPos, new Vector3(1.15f, 0.26f, 1.10f) * (0.55f + 1.0f * c01));
            if (_age % 2 == 0)
            {
                for (int k = 0; k < 2; k++)
                {
                    Vector2 off = Main.rand.NextVector2CircularEdge(72f + 62f * (1f - c01), 72f + 62f * (1f - c01));
                    ParticleSystem.Spawn(
                        k == 0 ? EffectDrawing.AbyssalCrimsonSoulOrbParticle : EffectDrawing.AbyssalNavySoulOrbParticle,
                        headPos + off, -off * 0.12f, 0.85f + 0.45f * c01, 14
                    );
                }
            }
            if (_age == (int)(ChargeTicks * 0.50f) || _age == (int)(ChargeTicks * 0.88f))
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.25f + 0.50f * c01, Volume = 0.85f }, headPos);
        }

        if (_age >= ChargeTicks)
        {
            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 dest = Main.MouseWorld;
                Vector2 delta = dest - owner.MountedCenter;
                const float maxDist = 860f;
                if (delta.LengthSquared() > maxDist * maxDist)
                    dest = owner.MountedCenter + Vector2.Normalize(delta) * maxDist;
                else if (delta.LengthSquared() < 160f * 160f)
                    dest = owner.MountedCenter + _aimDir * 320f;

                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    owner.MountedCenter,
                    _aimDir * 24f,
                    ModContent.ProjectileType<AbyssalHammerThrown>(),
                    Math.Max(1, (int)MathF.Round(Projectile.damage * 3.0f)),
                    Projectile.knockBack * 1.4f,
                    Projectile.owner,
                    ai0: dest.X,
                    ai1: dest.Y
                );
            }

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.30f, Volume = 1.0f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 22, 11f, 38f, AbyssCrimson, AbyssNavy, 0.89f, 8, 16, 1.35f, coneAngle: _aimAngle, coneSpread: 0.85f);
            }

            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = EffectDrawing.Texture(AbyssalPressureHammer.AssetPath).Value;
        Texture2D glowTex = EffectDrawing.Texture(AbyssalPressureHammer.GlowAssetPath).Value;
        float c01 = MathHelper.Clamp(_age / (float)ChargeTicks, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;

        Vector2 headPos = Projectile.Center + Projectile.rotation.ToRotationVector2() * 94f;
        AbyssalHammerSlamHoldout.DrawAbyssalChargeSpectacle(Main.spriteBatch, headPos, owner.Bottom, c01, time, Projectile.identity + 17, showBar: true);

        bool flip = _facing < 0;
        const float tipAngle = -0.7999f;
        const float hScale = 0.62f;
        Vector2 origin = new(68f, flip ? (tex.Height - 189f) : 189f);
        float drawRot = Projectile.rotation + (flip ? tipAngle : -tipAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = Projectile.Center - Main.screenPosition + Main.rand.NextVector2Circular(2.6f * c01, 2.6f * c01);

        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, drawRot, origin, hScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(AbyssCrimson, 1.85f + 1.05f * c01), drawRot, origin, hScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(AbyssNavy, 1.45f + 0.85f * c01), drawRot, origin, hScale, fx);

        return false;
    }
}

/// <summary>
/// Летящий молот ПКМ Abyssal Pressure Hammer:
/// - Наносит 300% урона ЛКМ, вызывает глубинный взрыв + вылет душ на КАЖДОМ задетом враге;
/// - Плавно замедляется в пиковой точке (где был курсор) и затем возвращается к игроку;
/// - При нажатии ЛКМ в полёте игрок телепортируется прямо к молоту и делает мгновенный полноэкранный удар!
/// </summary>
public sealed class AbyssalHammerThrown : ModProjectile
{
    public override string Texture => AbyssalPressureHammer.AssetPath;

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private static readonly Color AbyssVoid = new(6, 6, 22);
    private static readonly Color AbyssCrimson = new(228, 28, 54);
    private static readonly Color AbyssNavy = new(24, 96, 238);
    private static readonly Color SoulCore = new(255, 222, 232);

    private enum FlightState { Outbound = 0, PeakSlow = 1, Returning = 2 }

    private Vector2 PeakDestWorld => new(Projectile.ai[0], Projectile.ai[1]);
    private FlightState _state = FlightState.Outbound;
    private int _stateTicks;
    private int _spinDir = 1;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;

    public override void SetDefaults()
    {
        Projectile.width = 92;
        Projectile.height = 92;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
        Projectile.timeLeft = 360;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 32;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<AbyssalPressureHammer>());

        // За КАЖДОГО задетого врага -> глубинный взрыв + вылет 4 красно-тёмно-синих душ!
        if (Projectile.owner == Main.myPlayer)
        {
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                target.Center,
                Vector2.Zero,
                ModContent.ProjectileType<AbyssalPressureExplosion>(),
                Math.Max(1, (int)MathF.Round(Projectile.damage * 0.45f)),
                5.0f,
                Projectile.owner
            );

            int soulType = ModContent.ProjectileType<AbyssalPressureSoul>();
            int soulDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.28f));
            for (int i = 0; i < 4; i++)
            {
                float ang = (MathHelper.TwoPi * i / 4f) + Main.rand.NextFloat(-0.25f, 0.25f);
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    target.Center,
                    ang.ToRotationVector2() * Main.rand.NextFloat(10f, 15f),
                    soulType,
                    soulDmg,
                    2.5f,
                    Projectile.owner,
                    ai0: (i % 2 == 0) ? 1f : 0f
                );
            }
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        if (_stateTicks == 0 && _state == FlightState.Outbound)
            _spinDir = Projectile.velocity.X >= 0f ? 1 : -1;

        _stateTicks++;
        Projectile.timeLeft = 180;
        Projectile.rotation += (_state == FlightState.PeakSlow ? 0.56f : 0.40f) * _spinDir;

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(1.10f, 0.26f, 1.00f));
            if (_stateTicks % 2 == 0)
            {
                ParticleSystem.Spawn(
                    _stateTicks % 4 == 0 ? EffectDrawing.AbyssalCrimsonSoulOrbParticle : EffectDrawing.AbyssalNavySoulOrbParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(24f, 24f),
                    -Projectile.velocity * 0.16f + Main.rand.NextVector2Circular(3f, 3f),
                    scaleMult: Main.rand.NextFloat(0.75f, 1.35f),
                    lifetimeOverride: 15
                );
            }
        }

        if (_state == FlightState.Outbound)
        {
            Vector2 toPeak = PeakDestWorld - Projectile.Center;
            float dist = toPeak.Length();
            if (dist <= 38f || _stateTicks >= 34)
            {
                _state = FlightState.PeakSlow;
                _stateTicks = 0;
                Projectile.velocity *= 0.22f;
                return;
            }

            // Плавное замедление по мере приближения к пиковой точке курсора!
            float targetSpd = Math.Clamp(dist * 0.12f, 5.5f, 26f);
            Vector2 desired = (toPeak / dist) * targetSpd;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, 0.26f);
            return;
        }

        if (_state == FlightState.PeakSlow)
        {
            // Замедляется и вращается на пике (идеальное окно для телепорта по ЛКМ!)
            Projectile.velocity *= 0.88f;
            if (_stateTicks >= 22)
            {
                _state = FlightState.Returning;
                _stateTicks = 0;
            }
            return;
        }

        // Возвращение к игроку с ускорением
        Vector2 toOwner = owner.MountedCenter - Projectile.Center;
        float distOwner = toOwner.Length();
        if (distOwner <= 44f || _stateTicks >= 160)
        {
            Projectile.Kill();
            return;
        }

        float retSpd = Math.Clamp(12f + _stateTicks * 0.75f, 12f, 32f);
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, (toOwner / distOwner) * retSpd, 0.22f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Texture2D tex = EffectDrawing.Texture(AbyssalPressureHammer.AssetPath).Value;
        Texture2D glowTex = EffectDrawing.Texture(AbyssalPressureHammer.GlowAssetPath).Value;
        float time = Main.GlobalTimeWrappedHourly;

        if (_trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, Projectile.Center, _trail.AsSpan(0, _trailCount),
                54f, AbyssVoid, AbyssCrimson, AbyssNavy, 0.90f, 0.65f
            );
        }

        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            EffectDrawing.GetMagicSeal(MagicSealStyle.SeraphicPentagram),
            Projectile.Center,
            radiusPx: _state == FlightState.PeakSlow ? 78f : 56f,
            spinZ: time * 5.2f * _spinDir,
            pitchX: 0f,
            yawY: 0f,
            rollAfterZ: 0f,
            tint: AbyssNavy * 0.78f,
            additive: true
        );

        Vector2 pos = Projectile.Center - Main.screenPosition;
        Vector2 orig = tex.Size() * 0.5f;
        const float sc = 0.62f;

        Main.EntitySpriteDraw(tex, pos, null, Color.White, Projectile.rotation, orig, sc, SpriteEffects.None);
        Main.EntitySpriteDraw(glowTex, pos, null, EffectDrawing.Emission(AbyssCrimson, 2.25f), Projectile.rotation, orig, sc, SpriteEffects.None);
        Main.EntitySpriteDraw(glowTex, pos, null, EffectDrawing.Emission(AbyssNavy, 1.65f), Projectile.rotation, orig, sc, SpriteEffects.None);

        return false;
    }
}
