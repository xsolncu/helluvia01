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
/// Огненный лазер-копьё (Стойка 3 `Solar Flare Thrust` + Super-Strike `Apex Draconic Barrage`):
/// Остроконечный 3-слойный плазменный луч (`DrawSeamlessTaperedTrailMesh`, ZERO прямоугольников!) с золотисто-алым ядром и искрами!
/// ai[0] = lengthPx, ai[1] = widthPx, ai[2] = isSuperFlag (1 = усиленный крит-лазер Сверх-Удара).
/// </summary>
public sealed class YharonSolarLaserBeam : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int LifeTicks = 13;

    private static readonly Color CharVoid = new(18, 5, 4);
    private static readonly Color MoltenCrimson = new(196, 26, 14);
    private static readonly Color DragonFlame = new(255, 86, 18);
    private static readonly Color AuricGold = new(255, 208, 62);
    private static readonly Color SolarCore = new(255, 250, 224);

    private float BeamLength => Math.Clamp(Projectile.ai[0], 340f, 1250f);
    private float BeamWidth => Math.Clamp(Projectile.ai[1], 16f, 64f);
    private bool IsSuperBeam => Projectile.ai[2] > 0.5f;

    private int _age;
    private Vector2 _dir = Vector2.UnitX;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2400;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = LifeTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => (_age >= 1 && _age <= 5) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 p0 = Projectile.Center;
        Vector2 p1 = Projectile.Center + _dir * BeamLength;
        float c = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), p0, p1, BeamWidth * 1.45f, ref c);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += IsSuperBeam ? 95 : 68;
        if (IsSuperBeam)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<AuricPhoenixLance>());
        if (!Main.dedServ)
            YharonAfterglowSystem.EmitHitImpact(target.Center, _dir, IsSuperBeam ? 1.02f : 0.72f, 0.45f, hit.Crit || IsSuperBeam);
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Projectile.timeLeft = LifeTicks;
            if (!Main.dedServ)
            {
                Vector2 end = Projectile.Center + _dir * BeamLength;
                for (int k = 0; k < (IsSuperBeam ? 8 : 5); k++)
                {
                    Vector2 pt = Vector2.Lerp(Projectile.Center + _dir * 32f, end, Main.rand.NextFloat(0.05f, 0.95f));
                    Vector2 perp = new Vector2(-_dir.Y, _dir.X);
                    ParticleSystem.Spawn(
                        k % 2 == 0 ? EffectDrawing.YharonSolarEmberParticle : EffectDrawing.YharonSolarNeedleParticle,
                        pt, perp * Main.rand.NextFloat(-7f, 7f) + _dir * Main.rand.NextFloat(2f, 8f),
                        Main.rand.NextFloat(0.72f, 1.35f), Main.rand.Next(10, 18)
                    );
                }
            }
        }
        _age++;
        Projectile.timeLeft = Math.Max(1, LifeTicks - _age + 1);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        float p = Math.Clamp(_age / (float)LifeTicks, 0f, 1f);
        float fade = MathF.Pow(1f - p, 1.25f);
        float time = Main.GlobalTimeWrappedHourly;
        float rot = _dir.ToRotation();
        Vector2 startW = Projectile.Center + _dir * 18f;
        Vector2 endW = Projectile.Center + _dir * BeamLength;
        Vector2 midW = Vector2.Lerp(startW, endW, 0.32f);

        Vector2[] headHalf = new Vector2[5];
        Vector2[] tipHalf = new Vector2[7];
        for (int i = 0; i < 5; i++)
            headHalf[i] = Vector2.Lerp(midW, startW, i / 4f);
        for (int i = 0; i < 7; i++)
            tipHalf[i] = Vector2.Lerp(midW, endW, i / 6f);

        float wOut = BeamWidth * MathHelper.Lerp(1.22f, 0.32f, p);
        float wMid = wOut * 0.54f;
        float wCore = wOut * 0.24f;

        SpriteBatch sb = Main.spriteBatch;
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, headHalf[0], headHalf.AsSpan(1, 4), wOut, CharVoid, MoltenCrimson, DragonFlame, 0.88f * fade, 0.54f);
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, tipHalf[0], tipHalf.AsSpan(1, 6), wOut, CharVoid, MoltenCrimson, DragonFlame, 0.88f * fade, 0.54f);

        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, headHalf[0], headHalf.AsSpan(1, 4), wMid, DragonFlame, AuricGold, SolarCore, 0.96f * fade, 0.76f);
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, tipHalf[0], tipHalf.AsSpan(1, 6), wMid, DragonFlame, AuricGold, SolarCore, 0.96f * fade, 0.76f);

        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, headHalf[0], headHalf.AsSpan(1, 4), wCore, AuricGold, SolarCore, SolarCore, 1.0f * fade, 0.90f);
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, tipHalf[0], tipHalf.AsSpan(1, 6), wCore, AuricGold, SolarCore, SolarCore, 1.0f * fade, 0.90f);

        if (p < 0.72f)
        {
            EffectDrawing.DrawUltraHDLightning(
                sb, startW - Main.screenPosition, endW - Main.screenPosition,
                seed: MathF.Floor(time * 28f) * 5.3f + Projectile.identity,
                thicknessPx: (IsSuperBeam ? 3.0f : 2.0f) * fade, maxDisplacementPx: (IsSuperBeam ? 20f : 13f) * fade,
                opacity: 0.85f * fade, darkShadowColor: CharVoid,
                primaryGlowColor: AuricGold, coreColor: SolarCore, spawnBranches: IsSuperBeam
            );
        }

        EffectDrawing.DrawSharpCrossFlare(startW - Main.screenPosition, rot, p, (IsSuperBeam ? 245f : 155f) * fade, (IsSuperBeam ? 16f : 11f) * fade, CharVoid, AuricGold, SolarCore, 0.94f * fade, 0.42f);
        return false;
    }
}

/// <summary>
/// Огромная колющая контратака Солнечным Копьём (Стойка 1 `Phoenix Rebirth` при подтверждении ЛКМ в окне 1.0с
/// И Super-Strike `Solar Rebirth Nova`!):
/// - Огромное пронзающее Солнечное Копьё длиной 1020px с `BurningShockwave`, `s_rays`, 2.5D кольцами и гарантированным критом;
/// - Полностью автономно: НИКАК не замедляет и не влияет на движение, скорость или гравитацию игрока!
/// ai[0] = itemType, ai[1] = isSuperNovaFlag (1 = Solar Rebirth Nova).
/// </summary>
public sealed class YharonSolarCounterSpear : ModProjectile
{
    public override string Texture => AuricPhoenixLance.AssetPath;

    private const int LifeTicks = 22;
    private const float SpearLengthPx = 1020f;

    private static readonly Color CharVoid = new(18, 5, 4);
    private static readonly Color MoltenCrimson = new(196, 26, 14);
    private static readonly Color DragonFlame = new(255, 86, 18);
    private static readonly Color AuricGold = new(255, 208, 62);
    private static readonly Color SolarCore = new(255, 250, 224);

    private static readonly EffectDrawing.BurningShockwaveProfile SolarNovaWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = SolarCore,
            MidColor = AuricGold,
            TrailColor = CharVoid,
            StartRadiusPx = 28f,
            MaxRadiusPx = 420f,
            EdgeThicknessPx = 30f,
            TrailLengthPx = 145f,
            EdgeJaggednessPx = 22f,
            NoiseFrequency = 8.4f,
            TrailTurbulence = 0.76f,
            FlowSpeed = 7.6f,
            ExpandEasePower = 2.0f
        };

    private int ItemType => (int)Projectile.ai[0];
    private bool IsSuperNova => Projectile.ai[1] > 0.5f;

    private int _age;
    private Vector2 _originWorld;
    private Vector2 _dir = Vector2.UnitX;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2600;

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
        Projectile.timeLeft = LifeTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => (_age >= 1 && _age <= 8) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 p0 = _originWorld - _dir * 40f;
        Vector2 p1 = _originWorld + _dir * SpearLengthPx;
        float c = 0f;
        if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), p0, p1, 145f, ref c))
            return true;
        if (IsSuperNova)
        {
            Vector2 near = Vector2.Clamp(_originWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near, _originWorld) <= 360f * 360f;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= IsSuperNova ? 5.20f : 4.65f;
        modifiers.ArmorPenetration += 100;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
            YharonAfterglowSystem.EmitSolarPierceBlowout(_originWorld, target.Center, _dir, power01: 1.25f);
    }

    public override void AI()
    {
        if (_age == 0)
        {
            _originWorld = Projectile.Center;
            _dir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
            Projectile.timeLeft = LifeTicks;

            YharonAfterglowSystem.EmitSolarSeam(_originWorld - _dir * 30f, _originWorld + _dir * SpearLengthPx, widthPx: 24f, crimsonBias: 0.15f, maxAge: 28);
            YharonAfterglowSystem.EmitSolarWave(_originWorld + _dir * 35f, _dir, 5.5f, 30f, 240f, crimsonBias: 0.10f, maxAge: 24);
            YharonAfterglowSystem.EmitSolarWave(_originWorld + _dir * 165f, _dir, 8.5f, 22f, 185f, crimsonBias: 0.85f, maxAge: 20);
            if (!Main.dedServ)
            {
                EffectDrawing.SpawnParallaxNeedleWave(_originWorld + _dir * 40f, 32, 16f, 68f, AuricGold, SolarCore, 0.87f, 8, 21, 1.56f, coneAngle: _dir.ToRotation(), coneSpread: 0.72f);
                EffectDrawing.SpawnYharonBurst(_originWorld + _dir * 55f, 0.25f, 28, 7f, 26f);
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, LifeTicks - _age + 1);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float p = Math.Clamp(_age / (float)LifeTicks, 0f, 1f);
        float fade = MathF.Pow(1f - p, 1.32f);
        float time = Main.GlobalTimeWrappedHourly;
        float rot = _dir.ToRotation();

        // Огромное стремительно прорастающее Солнечное Копьё!
        float grow = 1f - MathF.Pow(1f - Math.Clamp(p * 4.5f, 0f, 1f), 2.6f);
        float curLen = MathHelper.Lerp(260f, SpearLengthPx, grow);
        Vector2 startW = _originWorld - _dir * 20f;
        Vector2 tipW = _originWorld + _dir * curLen;
        Vector2 shoulderW = Vector2.Lerp(startW, tipW, 0.28f);

        Vector2[] shaftHalf = new Vector2[5];
        Vector2[] bladeHalf = new Vector2[8];
        for (int i = 0; i < 5; i++)
            shaftHalf[i] = Vector2.Lerp(shoulderW, startW, i / 4f);
        for (int i = 0; i < 8; i++)
            bladeHalf[i] = Vector2.Lerp(shoulderW, tipW, i / 7f);

        float wOut = MathHelper.Lerp(118f, 22f, p);
        float wMid = MathHelper.Lerp(64f, 10f, p);
        float wCore = MathHelper.Lerp(28f, 4f, p);

        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, shaftHalf[0], shaftHalf.AsSpan(1, 4), wOut, CharVoid, MoltenCrimson, DragonFlame, 0.88f * fade, 0.52f);
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, bladeHalf[0], bladeHalf.AsSpan(1, 7), wOut, CharVoid, MoltenCrimson, DragonFlame, 0.88f * fade, 0.52f);

        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, shaftHalf[0], shaftHalf.AsSpan(1, 4), wMid, DragonFlame, AuricGold, SolarCore, 0.96f * fade, 0.76f);
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, bladeHalf[0], bladeHalf.AsSpan(1, 7), wMid, DragonFlame, AuricGold, SolarCore, 0.96f * fade, 0.76f);

        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, shaftHalf[0], shaftHalf.AsSpan(1, 4), wCore, AuricGold, SolarCore, SolarCore, 1.0f * fade, 0.90f);
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, bladeHalf[0], bladeHalf.AsSpan(1, 7), wCore, AuricGold, SolarCore, SolarCore, 1.0f * fade, 0.90f);

        // Внутренний призрачный силуэт гигантского копья AuricPhoenixLance!
        Texture2D glTex = EffectDrawing.Texture(AuricPhoenixLance.GlowAssetPath).Value;
        Vector2 orig = AuricPhoenixLance.LanceGrip;
        float drawRot = AuricPhoenixLance.ComputeLanceDrawRot(rot, false);
        sb.Draw(glTex, (_originWorld + _dir * (145f * grow)) - Main.screenPosition, null, EffectDrawing.Emission(AuricGold, 1.95f * fade), drawRot, orig, 1.45f, SpriteEffects.None, 0f);
        sb.Draw(glTex, (_originWorld + _dir * (145f * grow)) - Main.screenPosition, null, EffectDrawing.Emission(SolarCore, 1.15f * fade), drawRot, orig, 1.45f, SpriteEffects.None, 0f);

        // Солнечная ударная волна + s_rays в основании копья!
        EffectDrawing.DrawBurningShockwave(sb, _originWorld, p, in SolarNovaWave, opacity: (IsSuperNova ? 1.20f : 0.92f));
        Vector2 origScr = _originWorld - Main.screenPosition;
        EffectDrawing.DrawSapphireRays(sb, origScr, MathHelper.Lerp(145f, 380f, p), time * 6.4f, CharVoid, AuricGold, SolarCore, 1.05f * fade, 1.66f, 0.18f);
        EffectDrawing.DrawSharpCrossFlare(origScr, rot, p, 480f * fade, 24f * fade, CharVoid, DragonFlame, SolarCore, 0.96f * fade, 0.45f);
        EffectDrawing.DrawSharpCrossFlare(tipW - Main.screenPosition, rot, p, 320f * fade, 16f * fade, CharVoid, AuricGold, SolarCore, 0.94f * fade, 0.30f);
        return false;
    }
}

/// <summary>
/// Мощный колющий выпад с АВТОНАВОДКОЙ при дэше в Стойке 3 (`Solar Flare Thrust`):
/// Автоматически наводится на ближайшего босса/врага, пронзая его солнечным копьём-вспышкой на ходу!
/// ai[0] = targetNpcIdx (-1 если нет), ai[1] = itemType.
/// </summary>
public sealed class YharonAutoAimLunge : ModProjectile
{
    public override string Texture => AuricPhoenixLance.AssetPath;

    private const int LifeTicks = 15;
    private const float LungeReachPx = 680f;

    private static readonly Color CharVoid = new(18, 5, 4);
    private static readonly Color DragonFlame = new(255, 86, 18);
    private static readonly Color AuricGold = new(255, 208, 62);
    private static readonly Color SolarCore = new(255, 250, 224);

    private int TargetNpcIdx => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];

    private int _age;
    private Vector2 _dir = Vector2.UnitX;
    private Vector2 _startWorld;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;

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
        Projectile.timeLeft = LifeTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => (_age >= 1 && _age <= 7) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float c = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _startWorld, _startWorld + _dir * LungeReachPx, 118f, ref c);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 3.45f;
        modifiers.ArmorPenetration += 86;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
            YharonAfterglowSystem.EmitSolarPierceBlowout(_startWorld, target.Center, _dir, power01: 1.02f);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            _startWorld = owner.MountedCenter;
            _dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            if (TargetNpcIdx >= 0 && TargetNpcIdx < Main.maxNPCs && Main.npc[TargetNpcIdx].active)
                _dir = (Main.npc[TargetNpcIdx].Center - _startWorld).SafeNormalize(_dir);

            Projectile.timeLeft = LifeTicks;

            // Дополнительно выпускаем огненный лазер прямо в наведённую цель!
            if (Projectile.owner == Main.myPlayer)
            {
                int laserDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.45f));
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    _startWorld,
                    _dir,
                    ModContent.ProjectileType<YharonSolarLaserBeam>(),
                    laserDmg,
                    4.5f,
                    Projectile.owner,
                    ai0: 820f,
                    ai1: 30f,
                    ai2: 1f
                );
            }

            YharonAfterglowSystem.EmitSolarWave(_startWorld + _dir * 26f, _dir, 4.8f, 20f, 165f, 0.25f, 18);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.36f, Volume = 0.96f }, _startWorld);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.28f, Volume = 0.88f }, _startWorld);
                EffectDrawing.SpawnParallaxNeedleWave(_startWorld + _dir * 20f, 20, 14f, 54f, AuricGold, SolarCore, 0.87f, 7, 17, 1.38f, coneAngle: _dir.ToRotation(), coneSpread: 0.65f);
            }
        }

        _age++;
        Projectile.Center = owner.MountedCenter;
        _startWorld = owner.MountedCenter;
        Projectile.timeLeft = Math.Max(1, LifeTicks - _age + 1);

        // Поворачиваем копьё в сторону автонаведённого выпада!
        var yp = owner.GetModPlayer<AuricPhoenixLancePlayer>();
        float ang = _dir.ToRotation();
        float arm = ang - MathHelper.PiOver2;
        owner.ChangeDir(_dir.X >= 0f ? 1 : -1);
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
        yp.ReportActivePose(arm, ang, _dir.X < 0f, scale: 0.54f, extendPx: MathF.Sin((_age / (float)LifeTicks) * MathHelper.Pi) * 26f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        float p = Math.Clamp(_age / (float)LifeTicks, 0f, 1f);
        float fade = MathF.Pow(1f - p, 1.25f);
        Vector2 p0 = _startWorld + _dir * 16f;
        Vector2 p1 = _startWorld + _dir * MathHelper.Lerp(260f, LungeReachPx, 1f - MathF.Pow(1f - p, 2.2f));
        Vector2[] pts = new Vector2[6];
        for (int i = 0; i < 6; i++)
            pts[i] = Vector2.Lerp(p0, p1, i / 5f);

        SpriteBatch sb = Main.spriteBatch;
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, 5), 68f * fade, CharVoid, DragonFlame, AuricGold, 0.88f * fade, 0.58f);
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, 5), 24f * fade, AuricGold, SolarCore, SolarCore, 0.96f * fade, 0.86f);
        EffectDrawing.DrawSharpCrossFlare(p1 - Main.screenPosition, _dir.ToRotation(), p, 240f * fade, 14f * fade, CharVoid, AuricGold, SolarCore, 0.94f * fade, 0.34f);
        return false;
    }
}

/// <summary>
/// Самонаводящееся Огненное Перо Феникса (выпускается залпом из 3 перьев на 5-м финишере Стойки 1 `Phoenix Rebirth`!).
/// </summary>
public sealed class YharonPhoenixFeatherProj : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TrailCap = 12;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;

    private static readonly Color CharVoid = new(18, 5, 4);
    private static readonly Color DragonFlame = new(255, 96, 12);
    private static readonly Color AuricGold = new(255, 206, 26);
    private static readonly Color SolarCore = new(255, 246, 142);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 800;

    public override void SetDefaults()
    {
        Projectile.width = 26;
        Projectile.height = 26;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.timeLeft = 150;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.ArmorPenetration += 72;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<AuricPhoenixLance>());
        if (!Main.dedServ)
            YharonAfterglowSystem.EmitHitImpact(target.Center, Projectile.velocity, 0.62f, 0.35f, hit.Crit);
    }

    public override void AI()
    {
        _age++;
        if (_age >= 8)
        {
            NPC? tgt = CombatTargetingHelper.FindBossOrHighestHpTarget(Projectile.Center, 1750f);
            if (tgt != null)
            {
                Vector2 want = (tgt.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 23f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, want, 0.105f);
            }
        }

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ && _age % 3 == 0)
            ParticleSystem.Spawn(EffectDrawing.YharonSolarEmberParticle, Projectile.Center, -Projectile.velocity * 0.14f, 0.62f, 12);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        if (_trailCount >= 3)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _trail[0], _trail.AsSpan(1, _trailCount - 1), 22f, CharVoid, DragonFlame, AuricGold, 0.90f, 0.64f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, _trail[0], _trail.AsSpan(1, _trailCount - 1), 8.5f, AuricGold, SolarCore, SolarCore, 0.96f, 0.86f);
        }
        EffectDrawing.DrawSharpCrossFlare(Projectile.Center - Main.screenPosition, Projectile.velocity.ToRotation(), 0.18f, 68f, 7f, CharVoid, AuricGold, SolarCore, 0.92f, 0.35f);
        return false;
    }
}

/// <summary>
/// Полноценное объёмное Огненное Торнадо Ярона (`YharonFlarenado.fx` · 3.5с · ZERO склеенных шариков!):
/// Единая ревущая вихревая воронка со спиральным солнечным огнём, 3D-закруткой углей и плавным сведением к боссу!
/// ai[0] = targetNpcIdx (-1 если нет).
/// </summary>
public sealed class YharonFlarenadoPillar : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int MaxLifeTicks = 210; // 3.5 сек

    private static readonly Color CharVoid = new(18, 5, 4);
    private static readonly Color DragonFlame = new(255, 96, 12);
    private static readonly Color AuricGold = new(255, 206, 26);
    private static readonly Color SolarCore = new(255, 246, 132);

    private int _age;
    private float _seed;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;

    public override void SetDefaults()
    {
        Projectile.width = 165;
        Projectile.height = 480;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
        Projectile.timeLeft = MaxLifeTicks;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.73f; // +15% DPS торнадо!
        modifiers.ArmorPenetration += 84;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<AuricPhoenixLance>());
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: 2, durationTicks: 6 * 60, weaponPotency: 1.25f, sourceClass: DamageClass.Melee);
        if (!Main.dedServ)
            YharonAfterglowSystem.EmitHitImpact(target.Center, -Vector2.UnitY, 0.72f, 0.72f, hit.Crit);
    }

    public override void AI()
    {
        if (_age == 0)
            _seed = Main.rand.NextFloat(0f, 100f);

        _age++;

        int npcIdx = (int)Projectile.ai[0];
        NPC? tgt = (npcIdx >= 0 && npcIdx < Main.maxNPCs && Main.npc[npcIdx].active)
            ? Main.npc[npcIdx]
            : CombatTargetingHelper.FindBossOrHighestHpTarget(Projectile.Center, 1600f);

        if (tgt != null)
        {
            Vector2 want = (tgt.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 7.8f;
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, want, 0.065f);
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(1.0f, 0.56f, 0.14f));
            Lighting.AddLight(Projectile.Center + new Vector2(0f, -140f), new Vector3(1.0f, 0.48f, 0.12f));

            // 3D-спиральный поток углей, перьев и солнечных игл, взлетающих вдоль настоящей воронки торнадо!
            if (_age % 2 == 0)
            {
                float yUp = Main.rand.NextFloat(0.05f, 0.92f);
                float yOff = MathHelper.Lerp(215f, -215f, yUp);
                float funnelRad = MathHelper.Lerp(28f, 118f, 0.42f * yUp + 0.58f * yUp * yUp);
                float phase = _age * 0.34f + yUp * 6.5f + _seed;
                float xOff = MathF.Cos(phase) * funnelRad;
                Vector2 vel = new(-MathF.Sin(phase) * (5.5f + yUp * 6.5f), Main.rand.NextFloat(-9.5f, -4.5f));
                ParticleSystemStyle st = (_age % 6 == 0)
                    ? EffectDrawing.YharonSolarNeedleParticle
                    : (_age % 4 == 0 ? EffectDrawing.YharonCrimsonFeatherParticle : EffectDrawing.YharonSolarEmberParticle);
                ParticleSystem.Spawn(st, Projectile.Center + new Vector2(xOff, yOff), vel, Main.rand.NextFloat(0.80f, 1.50f), Main.rand.Next(16, 26));
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;
        float env = Math.Clamp(_age / 12f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 24f, 0f, 1f);
        if (env <= 0.01f)
            return false;

        // 1. Мягкое вертикальное свечение жара позади торнадо (без кругляшков!)
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 cScr = Projectile.Center - Main.screenPosition;
        sb.Draw(bloom, cScr, null, EffectDrawing.Emission(DragonFlame, 0.34f * env), 0f, bloom.Size() * 0.5f, new Vector2(1.45f, 2.85f) * env, SpriteEffects.None, 0f);
        sb.Draw(bloom, cScr + new Vector2(0f, 35f), null, EffectDrawing.Emission(AuricGold, 0.28f * env), 0f, bloom.Size() * 0.5f, new Vector2(0.85f, 2.15f) * env, SpriteEffects.None, 0f);

        // 2. ЕДИНЫЙ ОБЪЁМНЫЙ ШЕЙДЕР РЕВУЩЕГО ОГНЕННОГО ТОРНАДО (`YharonFlarenado.fx`)!
        EffectDrawing.DrawYharonFlarenado(sb, Projectile.Center, widthPx: 340f * env, heightPx: 540f * env, opacity: 0.96f * env, seed: _seed);

        // 3. Деликатное плоское приземное вихревое кольцо СТРОГО у основания воронки (+220px вниз)
        Vector2 basePos = Projectile.Center + new Vector2(0f, 220f);
        EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, basePos, 78f * env, time * 11f + _seed, 0f, 0.28f, 0f, AuricGold * (0.76f * env), additive: true);
        EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, basePos, 112f * env, -time * 8f + _seed, 0f, 0.28f, 0f, DragonFlame * (0.58f * env), additive: true);

        return false;
    }
}

/// <summary>
/// Оркестратор ВСЕХ 6 УНИКАЛЬНЫХ СВЕРХ-УДАРОВ (Auric Phoenix Lance v91_1 — 2 удара -> свап -> 2 удара -> свап!):
/// - Combo 0 (`1×2 -> 3×2 -> 2`): **SOLAR CATACLYSM 360° TORNADO** — сумасшедшее 360° огненное торнадо на ВЕСЬ ЭКРАН (2.2с, 3 гигантских 360° кольца пламени + 4 орбитальных Флейрнадо + стирание снарядов)!
/// - Combo 1 (`1×2 -> 2×2 -> 3`): **PHOENIX ORBITAL LASER STORM** — 8 сходящихся огненных лазеров (360° звёздная решётка) + Гипер-Лазер игрока!
/// - Combo 2 (`2×2 -> 1×2 -> 3`): **SUPERNOVA LANCE RAIN** — 9 гигантских Солнечных Копий обрушиваются с небес на босса!
/// - Combo 3 (`2×2 -> 3×2 -> 1`): **CRIMSON PHOENIX REBIRTH NOVA** — крылья феникса стирают пули (480px), хилят +45 HP, BurningShockwave + веер 3 Солнечных Копий!
/// - Combo 4 (`3×2 -> 1×2 -> 2`): **DRACONIC ECLIPSE GUILLOTINE** — 4 колоссальных 860px X-разреза драконьего пламени на цели + 2 сходящихся Флейрнадо!
/// - Combo 5 (`3×2 -> 2×2 -> 1`): **YHARON SOLAR RING DETONATION** — фирменное кольцо из 12 вращающихся солнечных копий/шаров, схлопывающихся в босса!
/// </summary>
public sealed class YharonSuperStrikeDirector : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private static readonly Color CharVoid = new(18, 5, 4);
    private static readonly Color DragonFlame = new(255, 96, 12);
    private static readonly Color AuricGold = new(255, 206, 26);
    private static readonly Color SolarCore = new(255, 242, 118);

    private static readonly EffectDrawing.BurningShockwaveProfile CataclysmWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = SolarCore,
            MidColor = DragonFlame,
            TrailColor = CharVoid,
            StartRadiusPx = 42f,
            MaxRadiusPx = 880f,
            EdgeThicknessPx = 42f,
            TrailLengthPx = 195f,
            EdgeJaggednessPx = 30f,
            NoiseFrequency = 8.8f,
            TrailTurbulence = 0.80f,
            FlowSpeed = 8.2f,
            ExpandEasePower = 1.95f
        };

    private int ComboId => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];

    private int _age;
    private int _maxDuration = 45;
    private float _spinAng;
    private Vector2 _focusPos;
    private int _focusNpcIdx = -1;
    private int _subShots;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3200;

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
        Projectile.timeLeft = 150;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        // В 360° Cataclysm Tornado (Combo 0) и Yharon Solar Ring (Combo 5) сам директор наносит массовый урон!
        if (ComboId == AuricPhoenixLancePlayer.Combo132_FullScreen360Tornado)
            return null;
        if (ComboId == AuricPhoenixLancePlayer.Combo321_YharonSolarRing)
            return (_age >= 34 && _age <= 42) ? null : false;
        return false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (ComboId == AuricPhoenixLancePlayer.Combo132_FullScreen360Tornado)
        {
            Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near, Projectile.Center) <= 980f * 980f;
        }
        if (ComboId == AuricPhoenixLancePlayer.Combo321_YharonSolarRing)
        {
            Vector2 near = Vector2.Clamp(_focusPos, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near, _focusPos) <= 440f * 440f;
        }
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (ComboId == AuricPhoenixLancePlayer.Combo132_FullScreen360Tornado)
        {
            modifiers.SourceDamage *= 1.90f; // +15% DPS полноэкранного торнадо!
            modifiers.ArmorPenetration += 96;
            if (_age % 24 < 12)
                modifiers.SetCrit();
            return;
        }
        modifiers.SourceDamage *= 6.40f; // Взрыв кольца 12 солнечных сфер Ярона!
        modifiers.ArmorPenetration += 100;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active && ComboId == AuricPhoenixLancePlayer.Combo132_FullScreen360Tornado)
            PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: 2, durationTicks: 6 * 60, weaponPotency: 1.30f, sourceClass: DamageClass.Melee);
        if (!Main.dedServ)
            YharonAfterglowSystem.EmitHitImpact(target.Center, (target.Center - Projectile.Center).SafeNormalize(Vector2.UnitX), 0.92f, 0.45f, hit.Crit);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            NPC? boss = CombatTargetingHelper.FindBossOrHighestHpTarget(owner.MountedCenter, 2400f);
            if (boss != null)
            {
                _focusNpcIdx = boss.whoAmI;
                _focusPos = boss.Center;
            }
            else
            {
                _focusPos = Main.MouseWorld;
            }

            _maxDuration = ComboId switch
            {
                AuricPhoenixLancePlayer.Combo132_FullScreen360Tornado => 132, // 2.2 сек 360° торнадо на ВЕСЬ ЭКРАН!
                AuricPhoenixLancePlayer.Combo123_OrbitalLaserStorm => 36,
                AuricPhoenixLancePlayer.Combo213_SupernovaLanceRain => 96,    // 1.6 сек ливень из 9 Солнечных Копий!
                AuricPhoenixLancePlayer.Combo231_PhoenixRebirthNova => 24,
                AuricPhoenixLancePlayer.Combo312_DraconicGuillotine => 34,
                _ => 48                                                        // Yharon 12-Orb Solar Ring!
            };
            Projectile.timeLeft = _maxDuration + 2;
        }

        _age++;
        Projectile.Center = owner.MountedCenter;
        Projectile.timeLeft = Math.Max(1, _maxDuration - _age + 1);

        if (_focusNpcIdx >= 0 && _focusNpcIdx < Main.maxNPCs && Main.npc[_focusNpcIdx].active)
            _focusPos = Main.npc[_focusNpcIdx].Center;

        Vector2 toFocus = (_focusPos - owner.MountedCenter).SafeNormalize(Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction));

        switch (ComboId)
        {
            // =========================================================================
            // 0) [1×2 -> 3×2 -> 2]: СУМАСШЕДШЕЕ 360° СОЛНЕЧНОЕ ТОРНАДО НА ВЕСЬ ЭКРАН!
            // =========================================================================
            case AuricPhoenixLancePlayer.Combo132_FullScreen360Tornado:
                {
                    _spinAng += 0.34f * owner.direction;

                    if (_age == 1)
                    {
                        if (Projectile.owner == Main.myPlayer)
                        {
                            int nadoDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.45f));
                            for (int k = 0; k < 4; k++)
                            {
                                float a = k * MathHelper.PiOver2 + 0.4f;
                                Vector2 p = owner.MountedCenter + a.ToRotationVector2() * 340f;
                                Projectile.NewProjectile(Projectile.GetSource_FromThis(), p, a.ToRotationVector2().RotatedBy(MathHelper.PiOver2) * 8f, ModContent.ProjectileType<YharonFlarenadoPillar>(), nadoDmg, 5f, Projectile.owner, ai0: _focusNpcIdx);
                            }
                        }
                        if (!Main.dedServ)
                        {
                            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.24f, Volume = 1.0f }, owner.MountedCenter);
                            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.34f, Volume = 1.0f }, owner.MountedCenter);
                            if (Projectile.owner == Main.myPlayer)
                            {
                                WeaponScreenEffectSystem.TriggerFisheye(owner, owner.MountedCenter, -0.40f, 0.90f, 0.16f, owner.HeldItem, 0.96f);
                                Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, Vector2.UnitY, 13.5f, 12f, 16, 2400f));
                            }
                        }
                    }

                    // Стираем вражеские снаряды в ближнем центре торнадо (240px)
                    const float eyeSq = 240f * 240f;
                    for (int i = 0; i < Main.maxProjectiles; i++)
                    {
                        Projectile pr = Main.projectile[i];
                        if (!pr.active || !pr.hostile || pr.damage <= 0) continue;
                        if (Vector2.DistanceSquared(owner.MountedCenter, pr.Center) <= eyeSq)
                        {
                            pr.active = false;
                            pr.Kill();
                        }
                    }

                    // Каждые 11 тиков — сброс урона + мощнейшие 360° огненные волны и разлёт углей на весь экран!
                    if (_age % 11 == 1)
                    {
                        Projectile.ResetLocalNPCHitImmunity();
                        YharonAfterglowSystem.EmitSolarWave(owner.MountedCenter, Vector2.UnitY, 0f, 60f, 640f, (_age / 11) % 2 == 0 ? 0.15f : 0.85f, 22);
                        YharonAfterglowSystem.EmitSolarWave(owner.MountedCenter, Vector2.UnitX, 0f, 45f, 520f, (_age / 11) % 2 == 0 ? 0.85f : 0.15f, 20);
                        if (!Main.dedServ)
                        {
                            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.22f + (_age / 132f) * 0.44f, Volume = 0.88f }, owner.MountedCenter);
                            EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 18, 16f, 72f, (_age / 11) % 2 == 0 ? AuricGold : DragonFlame, SolarCore, 0.87f, 8, 20, 1.54f);
                        }
                    }

                    if (!Main.dedServ && _age % 2 == 0)
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            float a = _spinAng + Main.rand.NextFloat(0f, MathHelper.TwoPi);
                            Vector2 pt = owner.MountedCenter + a.ToRotationVector2() * Main.rand.NextFloat(180f, 840f);
                            Vector2 tang = new Vector2(-MathF.Sin(a), MathF.Cos(a)) * (owner.direction * 18f);
                            ParticleSystem.Spawn(
                                k % 2 == 0 ? EffectDrawing.YharonSolarEmberParticle : EffectDrawing.YharonCrimsonFeatherParticle,
                                pt, tang, Main.rand.NextFloat(1.0f, 1.85f), 20
                            );
                        }
                    }

                    // Финальный взрыв на выходе из торнадо
                    if (_age == _maxDuration)
                    {
                        YharonAfterglowSystem.EmitSlash(owner.MountedCenter, 920f, _spinAng, owner.direction, 5.95f, 0.12f, 0.56f, 0.25f, 0.96f, 36);
                        YharonAfterglowSystem.EmitSlash(owner.MountedCenter, 860f, _spinAng + MathHelper.Pi, -owner.direction, 5.95f, -0.34f, 0.64f, 0.90f, 0.94f, 36);
                        if (!Main.dedServ)
                            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.18f, Volume = 1.0f }, owner.MountedCenter);
                    }
                }
                break;

            // =========================================================================
            // 1) [1×2 -> 2×2 -> 3]: PHOENIX ORBITAL LASER STORM (8× 360° звёздная сетка!)
            // =========================================================================
            case AuricPhoenixLancePlayer.Combo123_OrbitalLaserStorm:
                if (_age % 4 == 1 && _subShots < 8)
                {
                    _subShots++;
                    if (Projectile.owner == Main.myPlayer)
                    {
                        float a = (_subShots / 8f) * MathHelper.TwoPi + 0.2f;
                        Vector2 fireFrom = _focusPos + a.ToRotationVector2() * 520f;
                        Vector2 dir = (_focusPos - fireFrom).SafeNormalize(Vector2.UnitX);
                        int lDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 2.25f));
                        Projectile.NewProjectile(Projectile.GetSource_FromThis(), fireFrom, dir, ModContent.ProjectileType<YharonSolarLaserBeam>(), lDmg, 5f, Projectile.owner, ai0: 1080f, ai1: 38f, ai2: 1f);
                    }
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.16f + _subShots * 0.05f, Volume = 0.90f }, _focusPos);
                }
                if (_age == 34 && Projectile.owner == Main.myPlayer)
                {
                    int hDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 3.40f));
                    Projectile.NewProjectile(Projectile.GetSource_FromThis(), owner.MountedCenter, toFocus, ModContent.ProjectileType<YharonSolarLaserBeam>(), hDmg, 6f, Projectile.owner, ai0: 1200f, ai1: 58f, ai2: 1f);
                }
                break;

            // =========================================================================
            // 2) [2×2 -> 1×2 -> 3]: SUPERNOVA LANCE RAIN (9 гигантских падающих Копий!)
            // =========================================================================
            case AuricPhoenixLancePlayer.Combo213_SupernovaLanceRain:
                if (_age % 9 == 1 && _subShots < 9)
                {
                    _subShots++;
                    if (Projectile.owner == Main.myPlayer)
                    {
                        float xOff = Main.rand.NextFloat(-320f, 320f);
                        Vector2 skyPos = _focusPos + new Vector2(xOff, -560f);
                        Vector2 dropDir = (_focusPos + Main.rand.NextVector2Circular(70f, 40f) - skyPos).SafeNormalize(Vector2.UnitY);
                        int sDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.72f));
                        Projectile.NewProjectile(Projectile.GetSource_FromThis(), skyPos, dropDir, ModContent.ProjectileType<YharonSolarCounterSpear>(), sDmg, 6f, Projectile.owner, ai0: ItemType, ai1: 0f);
                    }
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.10f + _subShots * 0.04f, Volume = 0.88f }, _focusPos);
                }
                break;

            // =========================================================================
            // 3) [2×2 -> 3×2 -> 1]: CRIMSON PHOENIX REBIRTH NOVA (очистка 480px + +45 HP + 3 Копья!)
            // =========================================================================
            case AuricPhoenixLancePlayer.Combo231_PhoenixRebirthNova:
                if (_age == 1)
                {
                    const float clearSq = 480f * 480f;
                    for (int i = 0; i < Main.maxProjectiles; i++)
                    {
                        Projectile pr = Main.projectile[i];
                        if (!pr.active || !pr.hostile || pr.damage <= 0) continue;
                        if (Vector2.DistanceSquared(owner.MountedCenter, pr.Center) <= clearSq)
                        {
                            Vector2 pp = pr.Center;
                            pr.active = false;
                            pr.Kill();
                            if (!Main.dedServ) EffectDrawing.SpawnYharonBurst(pp, 0.15f, 5, 3f, 10f);
                        }
                    }

                    int heal = Math.Min(45, Math.Max(0, owner.statLifeMax2 - owner.statLife));
                    if (heal > 0)
                    {
                        owner.statLife += heal;
                        owner.HealEffect(heal);
                    }

                    if (Projectile.owner == Main.myPlayer)
                    {
                        // +50% урона для Phoenix Rebirth Nova!
                        int novaDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.50f));
                        for (int k = -1; k <= 1; k++)
                        {
                            Vector2 fDir = toFocus.RotatedBy(k * 0.22f);
                            Projectile.NewProjectile(Projectile.GetSource_FromThis(), owner.MountedCenter, fDir, ModContent.ProjectileType<YharonSolarCounterSpear>(), novaDmg, 6f, Projectile.owner, ai0: ItemType, ai1: k == 0 ? 1f : 0f);
                        }
                    }
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.18f, Volume = 1.0f }, owner.MountedCenter);
                        if (Projectile.owner == Main.myPlayer)
                            Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, toFocus, 11.5f, 12f, 12, 2000f));
                    }
                }
                break;

            // =========================================================================
            // 4) [3×2 -> 1×2 -> 2]: DRACONIC ECLIPSE GUILLOTINE (4× 860px X-разрезы + 2 Флейрнадо!)
            // =========================================================================
            case AuricPhoenixLancePlayer.Combo312_DraconicGuillotine:
                if (_age == 1 || _age == 12)
                {
                    float baseA = (_age == 1) ? 0.42f : 1.15f;
                    YharonAfterglowSystem.EmitSlash(_focusPos, 820f, baseA + 1.4f, 1, 5.2f, baseA, 0.36f, 0.92f, 0.98f, 36);
                    YharonAfterglowSystem.EmitSlash(_focusPos, 790f, baseA - 1.4f, -1, 5.0f, -baseA, 0.36f, 0.18f, 0.95f, 36);
                    YharonAfterglowSystem.EmitSolarSeam(_focusPos - baseA.ToRotationVector2() * 680f, _focusPos + baseA.ToRotationVector2() * 680f, 20f, 0.85f, 28);

                    int gDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 3.80f));
                    const float rSq = 820f * 820f;
                    for (int i = 0; i < Main.maxNPCs; i++)
                    {
                        NPC n = Main.npc[i];
                        if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter || !n.CanBeChasedBy()) continue;
                        Vector2 near = Vector2.Clamp(_focusPos, n.Hitbox.TopLeft(), n.Hitbox.BottomRight());
                        if (Vector2.DistanceSquared(near, _focusPos) <= rSq)
                        {
                            n.SimpleStrikeNPC(gDmg, n.Center.X >= _focusPos.X ? 1 : -1, crit: true, knockBack: 8f, damageType: DamageClass.Melee);
                            YharonAfterglowSystem.EmitHitImpact(n.Center, baseA.ToRotationVector2(), 1.18f, 0.88f, isCrit: true);
                        }
                    }

                    if (_age == 1 && Projectile.owner == Main.myPlayer)
                    {
                        int nDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 1.50f));
                        Projectile.NewProjectile(Projectile.GetSource_FromThis(), _focusPos + new Vector2(-340f, 0f), new Vector2(4f, 0f), ModContent.ProjectileType<YharonFlarenadoPillar>(), nDmg, 4f, Projectile.owner, ai0: _focusNpcIdx);
                        Projectile.NewProjectile(Projectile.GetSource_FromThis(), _focusPos + new Vector2(340f, 0f), new Vector2(-4f, 0f), ModContent.ProjectileType<YharonFlarenadoPillar>(), nDmg, 4f, Projectile.owner, ai0: _focusNpcIdx);
                    }
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.26f, Volume = 1.0f }, _focusPos);
                }
                break;

            // =========================================================================
            // 5) [3×2 -> 2×2 -> 1]: YHARON SOLAR RING DETONATION (12 солнечных сфер вокруг босса!)
            // =========================================================================
            default:
                _spinAng += 0.14f;
                if (_age == 34)
                {
                    Projectile.ResetLocalNPCHitImmunity();
                    YharonAfterglowSystem.EmitSolarWave(_focusPos, Vector2.UnitY, 0f, 36f, 440f, 0.15f, 26);
                    YharonAfterglowSystem.EmitSolarWave(_focusPos, Vector2.UnitX, 0f, 28f, 360f, 0.85f, 24);
                    YharonAfterglowSystem.EmitSlash(_focusPos, 540f, 0.2f, 1, 5.95f, 0.12f, 0.50f, 0.22f, 0.96f, 34);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.20f, Volume = 1.0f }, _focusPos);
                        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.15f, Volume = 0.96f }, _focusPos);
                        EffectDrawing.SpawnYharonBurst(_focusPos, 0.30f, 44, 7f, 28f);
                        if (Projectile.owner == Main.myPlayer)
                            Main.instance.CameraModifiers.Add(new PunchCameraModifier(_focusPos, Vector2.UnitY, 12.5f, 12f, 13, 2100f));
                    }
                }
                break;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;

        // 0) 360° SOLAR CATACLYSM TORNADO НА ВЕСЬ ЭКРАН!
        if (ComboId == AuricPhoenixLancePlayer.Combo132_FullScreen360Tornado)
        {
            float env = Math.Clamp(_age / 10f, 0f, 1f) * Math.Clamp((_maxDuration - _age) / 16f, 0f, 1f);
            Vector2 c = Projectile.Center;

            // Три колоссальных вращающихся 360° кольца пламени, покрывающих ВЕСЬ экран!
            EffectDrawing.DrawYharonPhoenixSlash(sb, c, 940f * MathHelper.Lerp(0.55f, 1.0f, Math.Clamp(_age / 18f, 0f, 1f)), _spinAng, 1, 5.95f, 0.12f, 0.56f, 0.95f * env, 0.18f, 1.0f, Projectile.identity * 3.1f);
            EffectDrawing.DrawYharonPhoenixSlash(sb, c, 740f, -_spinAng * 1.25f + 1.2f, -1, 5.85f, -0.32f, 0.62f, 0.92f * env, 0.88f, 1.0f, Projectile.identity * 7.7f);
            EffectDrawing.DrawYharonPhoenixSlash(sb, c, 520f, _spinAng * 1.65f + 2.4f, 1, 5.90f, 0.42f, 0.72f, 0.88f * env, 0.42f, 1.0f, Projectile.identity * 13.3f);

            if (_age <= 26)
                EffectDrawing.DrawBurningShockwave(sb, c, _age / 26f, in CataclysmWave, opacity: 1.18f);

            Vector2 cScr = c - Main.screenPosition;
            EffectDrawing.DrawSapphireRays(sb, cScr, 360f * env, time * 7.4f, CharVoid, AuricGold, SolarCore, 0.84f * env, 1.64f, 0.18f);
            return false;
        }

        // 3) PHOENIX REBIRTH NOVA: полная волна BurningShockwave вокруг игрока!
        if (ComboId == AuricPhoenixLancePlayer.Combo231_PhoenixRebirthNova && _age <= 22)
        {
            EffectDrawing.DrawBurningShockwave(sb, Projectile.Center, _age / 22f, in CataclysmWave, opacity: 1.15f);
            return false;
        }

        // 5) YHARON SOLAR RING DETONATION: 12 вращающихся солнечных шаров/копий, сжимающихся в босса!
        if (ComboId == AuricPhoenixLancePlayer.Combo321_YharonSolarRing)
        {
            float ringRad = _age <= 24
                ? MathHelper.Lerp(120f, 380f, Math.Clamp(_age / 14f, 0f, 1f))
                : MathHelper.Lerp(380f, 0f, MathF.Pow(Math.Clamp((_age - 24) / 10f, 0f, 1f), 2.4f));

            if (_age <= 34)
            {
                for (int k = 0; k < 12; k++)
                {
                    float a = _spinAng + (k / 12f) * MathHelper.TwoPi;
                    Vector2 orbW = _focusPos + a.ToRotationVector2() * ringRad;
                    EffectDrawing.DrawYharonSolarAura(sb, orbW, 92f, time * 4f + k, k % 2 == 0 ? 0.15f : 0.85f, 0.95f, 0.92f, k * 3.1f);
                    Vector2 orbScr = orbW - Main.screenPosition;
                    EffectDrawing.DrawSharpCrossFlare(orbScr, (_focusPos - orbW).ToRotation(), 0.18f, 125f, 9f, CharVoid, k % 2 == 0 ? AuricGold : DragonFlame, SolarCore, 0.90f, 0.42f);
                }
            }
            else
            {
                float bp = Math.Clamp((_age - 34) / 14f, 0f, 1f);
                EffectDrawing.DrawBurningShockwave(sb, _focusPos, bp, in CataclysmWave, opacity: 1.18f);
            }
        }

        return false;
    }
}

/// <summary>
/// ЛКМ Auric Phoenix Lance (v91_3!):
/// - Стойка 1 (`Phoenix Rebirth`, +24% AS): сверхбыстрое 3-осевое 360° комбо БЕЗ колющего и двойного креста:
///   0: **Vertical 360° Solar Wheel** — резкий вертикальный 360° прокрут (как огненная циркулярка!);
///   1: **Horizontal 360° Horizon Ring** — широкий горизонтальный 360° прокрут в плоскости горизонта;
///   2: **Diagonal 360° Phoenix Axis** — стремительный диагональный 360° прокрут (2 тика + крит + 3 самонаводящихся Пера Феникса!).
/// - Стойка 2 (`Dragonfire Cleave`): колоссальные размашистые удары (+35% радиус поражения, +10% урон!);
/// - Стойка 3 (`Solar Flare Thrust`): очень быстрые колющие удары с огненным лазером вперёд!
/// </summary>
public sealed class YharonLanceComboHoldout : ModProjectile
{
    public override string Texture => AuricPhoenixLance.AssetPath;

    private static readonly Color CharVoid = new(18, 5, 4);
    private static readonly Color DragonFlame = new(255, 96, 12);
    private static readonly Color AuricGold = new(255, 206, 26);
    private static readonly Color SolarCore = new(255, 246, 132);

    private int Encoded => (int)Projectile.ai[0];
    private int Stance => Encoded / 10;
    private int ComboStep => Encoded % 10;
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(6, (int)Projectile.ai[2]);

    private bool IsRebirthStance => Stance == AuricPhoenixLancePlayer.StancePhoenixRebirth;
    private bool IsDragonCleave => Stance == AuricPhoenixLancePlayer.StanceDragonfireCleave;
    private bool IsFlareThrust => Stance == AuricPhoenixLancePlayer.StanceSolarFlareThrust;
    private bool IsRebirthFinale => IsRebirthStance && ComboStep == 2;

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _totalSpan;
    private float _bladeAng;
    private float _sweptRad;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.36f;
    private float _crimsonBias;
    private float _cachedReachPx = 420f;
    private bool _secondTickReset;
    private bool _feathersSpawned;
    private float _prevExitAng;
    private bool _hasPrevBlend;
    private float _lastVisAng;

    private Vector2 GetPivot(Player owner)
    {
        if (IsDragonCleave)
            return owner.MountedCenter + _aimDir * (_cachedReachPx * 0.16f);
        if (IsRebirthStance)
        {
            // Вертикальный и диагональный слегка вынесены к курсору, горизонтальный — идеально вокруг игрока!
            float fwd = ComboStep == 1 ? 24f : 56f;
            return owner.MountedCenter + _aimDir * fwd;
        }
        return owner.MountedCenter;
    }

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2800;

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
        Projectile.timeLeft = 36;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.06f && t <= 0.94f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (IsFlareThrust)
        {
            float c = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), owner.MountedCenter, owner.MountedCenter + _aimDir * 390f, 82f, ref c);
        }

        Vector2 pivot = GetPivot(owner);
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;
        if (IsRebirthStance)
            return d.LengthSquared() <= _cachedReachPx * _cachedReachPx;

        // Стойка 2 (+35% радиус поражения!):
        Vector2 local = d.RotatedBy(-_planeRot);
        float ry = _cachedReachPx * MathF.Max(0.56f, _scaleY + 0.18f);
        return (local.X * local.X) / (_cachedReachPx * _cachedReachPx) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (IsRebirthStance)
        {
            modifiers.SourceDamage *= ComboStep switch
            {
                0 => 1.04f,                                   // Вертикальный 360°
                1 => 1.12f,                                   // Горизонтальный 360°
                _ => _secondTickReset ? 1.45f : 0.85f         // Диагональный 360° (2 тика -> 2.30x + 3 пера!)
            };
            modifiers.ArmorPenetration += IsRebirthFinale ? 74 : 58;
            if (IsRebirthFinale && _secondTickReset)
                modifiers.SetCrit();
        }
        else if (IsDragonCleave)
        {
            // Стойка 2: +10% урона!
            modifiers.SourceDamage *= ComboStep == 3 ? 2.59f : 2.12f;
            modifiers.ArmorPenetration += 80;
            if (ComboStep == 3)
                modifiers.SetCrit();
        }
        else
        {
            modifiers.SourceDamage *= 0.86f;
            modifiers.ArmorPenetration += 72;
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        float pwr = IsDragonCleave ? 0.96f : (IsRebirthFinale && _secondTickReset ? 1.02f : 0.66f);
        if (owner.active)
            owner.GetModPlayer<AuricPhoenixLancePlayer>().TriggerBladeHitFlash(pwr);

        if (!Main.dedServ)
        {
            Vector2 hitDir = (target.Center - owner.MountedCenter).SafeNormalize(_aimDir);
            YharonAfterglowSystem.EmitHitImpact(target.Center, hitDir, pwr, _crimsonBias, hit.Crit || (IsRebirthFinale && _secondTickReset));
        }
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<AuricPhoenixLancePlayer>().RecordComboExitAngle(_lastVisAng);

        if (Main.dedServ || _age < 3 || !owner.active || IsFlareThrust)
            return;

        Vector2 piv = GetPivot(owner);
        float maxArc = IsRebirthStance ? 5.95f : 4.75f;
        float handoffArc = Math.Clamp(_sweptRad * 0.95f, 0.50f, maxArc);

        YharonAfterglowSystem.EmitSlash(
            piv, _cachedReachPx, _bladeAng, _swingDir, handoffArc, _planeRot, _scaleY,
            _crimsonBias, opacity: 0.90f, maxAge: IsDragonCleave ? 32 : 20,
            seedOverride: Projectile.identity * 4.3f + ComboStep * 7.1f
        );
    }

    private static float SmoothCircularEase(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        float sInOut = t < 0.5f ? 2f * t * t : 1f - MathF.Pow(-2f * t + 2f, 2.2f) * 0.5f;
        float snapOut = 1f - MathF.Pow(1f - t, 3.0f);
        return MathHelper.Lerp(sInOut, snapOut, 0.52f);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        var yp = owner.GetModPlayer<AuricPhoenixLancePlayer>();

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            _crimsonBias = yp.CurrentStanceCrimsonBias;
            Projectile.timeLeft = DurationTicks;

            if (yp.LastComboExitTicks > 0)
            {
                _hasPrevBlend = true;
                _prevExitAng = yp.LastComboExitAngle;
            }

            if (IsRebirthStance)
            {
                // СТОЙКА 1: 3 четких, сверхбыстрых 360° прокрута по разным 3D-осям!
                switch (ComboStep)
                {
                    case 0: // 1. ВЕРТИКАЛЬНЫЙ 360° прокрут (узкая вертикальная огненная циркулярка!)
                        _cachedReachPx = 415f;
                        _crimsonBias = 0.08f;
                        _swingDir = _facing;
                        _planeRot = MathHelper.PiOver2; // Строго вертикальная плоскость!
                        _scaleY = 0.34f;
                        _startAng = -MathHelper.PiOver2;
                        _totalSpan = MathHelper.TwoPi * 0.99f;
                        break;

                    case 1: // 2. ГОРИЗОНТАЛЬНЫЙ 360° прокрут (широкое плоское огненное кольцо горизонта!)
                        _cachedReachPx = 445f;
                        _crimsonBias = 0.36f;
                        _swingDir = -_facing;
                        _planeRot = 0f; // Строго горизонтальная плоскость!
                        _scaleY = 0.36f;
                        _startAng = _aimAngle + MathHelper.Pi * _facing;
                        _totalSpan = MathHelper.TwoPi * 0.99f;
                        break;

                    default: // 3. ДИАГОНАЛЬНЫЙ 360° финишер (45° наклонная ось + 2 тика + крит + 3 Пера Феникса!)
                        _cachedReachPx = 470f;
                        _crimsonBias = 0.20f;
                        _swingDir = _facing;
                        _planeRot = 0.72f * _facing; // Яркая диагональная ось 41°!
                        _scaleY = 0.40f;
                        _startAng = _aimAngle - 2.35f * _facing;
                        _totalSpan = MathHelper.TwoPi * 1.02f;
                        yp.ReportBladeRaysBoost(1.12f, DurationTicks);
                        break;
                }
            }
            else if (IsDragonCleave)
            {
                // СТОЙКА 2: +35% радиус поражения!
                float screenHalf = Math.Clamp(Main.screenWidth * 0.30f, 460f, 620f) * 1.35f;
                _cachedReachPx = screenHalf;
                bool upStroke = ComboStep % 2 == 1;
                _swingDir = upStroke ? -_facing : _facing;
                _planeRot = _aimAngle + (upStroke ? -0.22f : 0.22f) * _facing;
                _scaleY = ComboStep == 3 ? 0.52f : 0.44f;
                _startAng = _aimAngle + (upStroke ? 2.25f : -2.25f) * _facing;
                _totalSpan = ComboStep == 3 ? 5.20f : 4.55f;
                yp.ReportBladeRaysBoost(1.08f, DurationTicks);
            }
            else
            {
                _cachedReachPx = 390f;
                _swingDir = _facing;
                _planeRot = _aimAngle;
                _scaleY = 0.30f;
                _startAng = _aimAngle;
                _totalSpan = 0f;

                if (Projectile.owner == Main.myPlayer)
                {
                    int laserDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.95f));
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        owner.MountedCenter,
                        _aimDir,
                        ModContent.ProjectileType<YharonSolarLaserBeam>(),
                        laserDmg,
                        3.5f,
                        Projectile.owner,
                        ai0: 820f,
                        ai1: 24f,
                        ai2: 0f
                    );
                }
                YharonAfterglowSystem.EmitSolarWave(owner.MountedCenter + _aimDir * 32f, _aimDir, 3.8f, 14f, 95f, 0.38f, 12);
            }

            if (!Main.dedServ)
            {
                float pitch = IsDragonCleave ? -0.22f : (IsFlareThrust ? 0.46f : (0.28f + ComboStep * 0.08f));
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = IsDragonCleave ? 1.0f : 0.86f }, owner.MountedCenter);
                if (IsFlareThrust)
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.38f, Volume = 0.62f }, owner.MountedCenter);

                EffectDrawing.SpawnParallaxNeedleWave(
                    owner.MountedCenter + _aimDir * 24f,
                    IsDragonCleave ? 20 : (IsRebirthFinale ? 16 : 10),
                    12f, IsDragonCleave ? 56f : 42f,
                    IsDragonCleave ? DragonFlame : AuricGold, SolarCore,
                    0.88f, 6, 15, IsDragonCleave ? 1.44f : 1.24f,
                    coneAngle: _aimAngle, coneSpread: IsFlareThrust ? 0.45f : 1.55f
                );
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (IsRebirthFinale && !_secondTickReset && t >= 0.48f)
        {
            _secondTickReset = true;
            Projectile.ResetLocalNPCHitImmunity();
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.14f, Volume = 0.94f }, owner.MountedCenter);
        }

        if (IsRebirthFinale && !_feathersSpawned && t >= 0.54f && Projectile.owner == Main.myPlayer)
        {
            _feathersSpawned = true;
            int fDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.92f));
            for (int k = -1; k <= 1; k++)
            {
                Vector2 fVel = _aimDir.RotatedBy(k * 0.34f) * 16f;
                Projectile.NewProjectile(Projectile.GetSource_FromThis(), owner.MountedCenter + _aimDir * 36f, fVel, ModContent.ProjectileType<YharonPhoenixFeatherProj>(), fDmg, 3f, Projectile.owner);
            }
        }

        float visAng;
        float extPx;
        if (IsFlareThrust)
        {
            float jitter = ((ComboStep % 3) - 1) * 0.055f;
            visAng = _aimAngle + jitter;
            _bladeAng = visAng;
            _lastVisAng = visAng;
            extPx = MathF.Sin(t * MathHelper.Pi) * 28f;
        }
        else
        {
            float ease = SmoothCircularEase(t);
            _sweptRad = _totalSpan * ease;
            _bladeAng = _startAng + _swingDir * _sweptRad;

            float rawVis = MathF.Atan2(MathF.Sin(_bladeAng - _planeRot) * _scaleY, MathF.Cos(_bladeAng - _planeRot)) + _planeRot;
            visAng = rawVis;
            if (_hasPrevBlend && _age <= 2)
            {
                float b01 = _age / 2f;
                float diff = MathHelper.WrapAngle(rawVis - _prevExitAng);
                visAng = _prevExitAng + diff * (b01 * b01 * (3f - 2f * b01));
            }
            _lastVisAng = visAng;
            extPx = MathF.Sin(t * MathHelper.Pi) * (IsDragonCleave ? 18f : 8f);
        }

        float arm = visAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, arm - 0.22f * _swingDir);
        bool flip = _facing < 0;
        float sc = IsDragonCleave ? 0.56f : (IsRebirthFinale ? 0.50f : 0.47f);
        yp.ReportActivePose(arm, visAng, flip, scale: sc, extendPx: extPx);

        if (_age % 2 == 0)
        {
            yp.GetCurrentLancePose(out Vector2 hW, out float dR, out bool fl, out float dS, out Vector2 aGrip);
            yp.RecordLanceAfterimage(hW, aGrip, dR, fl, dS, IsDragonCleave ? 11 : 7);
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0 || IsFlareThrust)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Min(1f, t * 4.5f) * MathHelper.Lerp(1.0f, 0.88f, t);

        float sweptVis = Math.Clamp((_sweptRad - 0.12f) / 0.36f, 0f, 1f);
        if (sweptVis <= 0.02f)
            return false;

        Vector2 pivot = GetPivot(owner);
        float maxArc = IsRebirthStance ? 5.95f : 4.75f;
        float dynArc = Math.Clamp(_sweptRad * 0.96f, 0.40f, maxArc);

        EffectDrawing.DrawYharonPhoenixSlash(
            sb, pivot, _cachedReachPx, _bladeAng, _swingDir,
            dynArc, _planeRot, _scaleY, env * sweptVis * 0.98f,
            _crimsonBias, (IsDragonCleave || IsRebirthFinale) ? 1.0f : 0.92f,
            Projectile.identity * 4.3f + ComboStep * 7.1f
        );

        float la = _bladeAng - _planeRot;
        Vector2 tip = pivot + new Vector2(MathF.Cos(la) * (_cachedReachPx * 0.93f), MathF.Sin(la) * (_cachedReachPx * 0.93f) * _scaleY).RotatedBy(_planeRot);
        Color flareCol = IsDragonCleave ? DragonFlame : AuricGold;
        EffectDrawing.DrawSharpCrossFlare(
            tip - Main.screenPosition, _bladeAng, 0.18f,
            (IsDragonCleave ? 345f : (IsRebirthFinale ? 260f : 205f)) * env * sweptVis,
            IsDragonCleave ? 20f : (IsRebirthFinale ? 15f : 12f),
            CharVoid, flareCol, SolarCore, 0.94f * env * sweptVis, 0.62f
        );

        return false;
    }
}
