#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class LonginusCataclysmExplosion : ModProjectile
{
    public override string Texture => LonginusCrimsonSpear.AssetPath;

    private static readonly SoundStyle SingularityCollapseSound = new("helluvia01/Content/Assets/LonginusCrimsonSpear/SingularityCollapseSound")
    {
        Volume = 1.0f,
        PitchVariance = 0.05f
    };

    private static readonly SoundStyle SingularityHum = new("helluvia01/Content/Assets/LonginusCrimsonSpear/SingularityHum")
    {
        Volume = 0.8f,
        PitchVariance = 0.05f
    };

    private const float Stage1DamageMult = 2.4f;
    private const float Stage2DamageMult = 5.5f;
    private const float Stage3DamageMult = 14.5f;

    private const float Stage1Radius = 210f;
    private const float Stage2Radius = 420f;
    private const float Stage3Radius = 960f;

    private int ChargeStage => Math.Clamp((int)Projectile.ai[0], 1, 3);
    private bool SkipImplosion => Projectile.ai[1] > 0.5f;
    private int ImplosionEndTick => SkipImplosion ? 0 : (ChargeStage == 3 ? 12 : 8);
    private int TotalLifetime => (ChargeStage == 3 ? 52 : (ChargeStage == 2 ? 34 : 20)) + ImplosionEndTick;

    private float ScaleMult => DiabolicalChaosGlobalProjectile.GetFriendlyScaleMultiplier(Projectile);

    private float BlastRadius => (ChargeStage switch
    {
        3 => Stage3Radius,
        2 => Stage2Radius,
        _ => Stage1Radius
    }) * ScaleMult;

    private bool _burstTriggered;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 4500;
    }

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.MeleeNoSpeed;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
    }

    public override bool? CanDamage()
    {
        int age = TotalLifetime - Projectile.timeLeft;
        return age >= ImplosionEndTick && age <= ImplosionEndTick + 6 ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 closest = targetHitbox.ClosestPointInRect(Projectile.Center);
        return Vector2.DistanceSquared(Projectile.Center, closest) <= BlastRadius * BlastRadius;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float mult = ChargeStage switch
        {
            3 => Stage3DamageMult,
            2 => Stage2DamageMult,
            _ => Stage1DamageMult
        };
        modifiers.SourceDamage *= mult;
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.timeLeft = TotalLifetime;

            if (!Main.dedServ && !SkipImplosion)
            {
                SoundEngine.PlaySound(SingularityCollapseSound, Projectile.Center);
                SoundEngine.PlaySound(SingularityHum, Projectile.Center);
            }
        }

        int age = TotalLifetime - Projectile.timeLeft;

        // 1. Запросы в единый движок пост-процессинга ScreenPostProcessSystem
        if (ChargeStage == 3)
        {
            ScreenPostProcessSystem.RequestDesaturate(1.0f, rise: 0.16f, fall: 0.05f);
        }

        if (ChargeStage >= 2)
        {
            float blastProgress = age < ImplosionEndTick
                ? 0f
                : (age - ImplosionEndTick) / (float)Math.Max(1, TotalLifetime - ImplosionEndTick);
                // 1. Резкий 2–4 тиковый инверт-удар в момент схлопывания
                ScreenPostProcessSystem.TriggerImpactFrame(
                    epicenter: Projectile.Center,
                    ticks: ChargeStage == 3 ? 4 : 2,
                    withDesaturate: true
                );

                // 2. Мягкое багровое послесвечение, которое плавно тает после импакт-фрейма
                ScreenPostProcessSystem.RequestSoftScreenFlash(
                    color: new Color(235, 22, 48),
                    peakAlpha: ChargeStage == 3 ? 0.36f : 0.20f,
                    fadeInTicks: 3,
                    fadeOutTicks: ChargeStage == 3 ? 28 : 16
                );

            float stageMult = ChargeStage == 2 ? 0.24f : 1.0f;
            float warpStrength = (age < ImplosionEndTick
                ? (1.1f + 0.85f * (age / (float)ImplosionEndTick))
                : MathF.Pow(1f - blastProgress, 0.5f) * 3.2f) * stageMult;

            ScreenPostProcessSystem.ConfigureCoreSingularityWarp(threshold: 0.85f, powerScale: 0.65f, maxRadius: 0.167f);
            ScreenPostProcessSystem.RequestWorldSpaceWarp(
                worldCenter: Projectile.Center,
                strength: warpStrength,
                powerScale: 0.30f,
                maxRadius: 1.32f,
                chroma: 0f,
                rise: 0.48f,
                fall: 0.035f
            );
        }

        // 2. Фаза схлопывания (Implosion) vs Фаза взрыва (Detonation)
        if (age < ImplosionEndTick)
        {
            if (!Main.dedServ)
            {
                int pullCount = ChargeStage == 3 ? 6 : 2;
                for (int i = 0; i < pullCount; i++)
                {
                    float radius = Main.rand.NextFloat(90f, BlastRadius * 0.85f);
                    Vector2 offset = Main.rand.NextVector2CircularEdge(radius, radius);
                    Vector2 spawnPos = Projectile.Center + offset;
                    Vector2 inwardVel = (-offset / radius) * Main.rand.NextFloat(8f, 16f);

                    ParticleSystem.Spawn(
                        i % 3 == 0 ? ParticlePresets.AbyssAsh : ParticlePresets.CrimsonNeedle,
                        spawnPos,
                        inwardVel,
                        scaleMult: ChargeStage == 3 ? 1.25f : 0.9f,
                        lifetimeOverride: Math.Max(6, ImplosionEndTick - age + 2)
                    );
                }

                SpawnEpicenter200Particles(isDetonationBurst: false);
                Lighting.AddLight(Projectile.Center, new Vector3(1.2f, 0.1f, 0.2f) * (0.5f + 0.3f * ChargeStage));
            }

            if (Projectile.owner == Main.myPlayer && (age == 3 || age == ImplosionEndTick - 2))
            {
                SpawnFlashBlackBolts(4 + 3 * ChargeStage, BlastRadius * 0.85f);
            }
        }
        else
        {
            int postBlastAge = age - ImplosionEndTick;

            if (!Main.dedServ && Projectile.owner == Main.myPlayer && postBlastAge <= 24 && postBlastAge % 3 == 0)
            {
                float decay = 1f - (postBlastAge / 26f);
                Vector2 shakeDir = Main.rand.NextVector2Unit();
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    Projectile.Center,
                    shakeDir,
                    (ChargeStage == 3 ? 28f : 14f) * decay,
                    16f,
                    10,
                    2200f
                ));
            }

            if (!Main.dedServ)
            {
                if (postBlastAge <= 32)
                {
                    for (int i = 0; i < 4 * ChargeStage; i++)
                    {
                        float ang = Main.rand.NextFloat(MathHelper.TwoPi);
                        float orbitR = Main.rand.NextFloat(60f, 360f) * (0.6f + 0.25f * ChargeStage);
                        Vector2 pos = Projectile.Center + ang.ToRotationVector2() * orbitR;
                        Vector2 tangent = new(-MathF.Sin(ang), MathF.Cos(ang));
                        Vector2 inward = -ang.ToRotationVector2();
                        Vector2 vortexVel = tangent * Main.rand.NextFloat(18f, 34f) + inward * Main.rand.NextFloat(4f, 11f);

                        ParticleSystem.Spawn(
                            i % 3 == 0 ? ParticlePresets.AbyssAsh : ParticlePresets.CrimsonNeedle,
                            pos,
                            vortexVel,
                            scaleMult: Main.rand.NextFloat(0.95f, 1.45f),
                            lifetimeOverride: 18
                        );
                    }

                    SpawnEpicenter200Particles(isDetonationBurst: false);
                }

                float lightFade = Math.Clamp(1f - postBlastAge / 45f, 0f, 1f);
                Lighting.AddLight(Projectile.Center, new Vector3(1.8f, 0.22f, 0.32f) * lightFade * ChargeStage);
            }
        }

        // 3. Однократный триггер детонации в момент окончания имплозии
        if (!_burstTriggered && age >= ImplosionEndTick)
        {
            _burstTriggered = true;
            TriggerUniverseCollapseBurst();

            if (!Main.dedServ)
            {
                ParticleSystem.SpawnBurst(
                    ParticlePresets.CrimsonNeedle,
                    Projectile.Center,
                    count: 26 * ChargeStage,
                    minSpeed: 10f,
                    maxSpeed: 28f + ChargeStage * 5f,
                    minScale: 1.05f,
                    maxScale: 1.65f
                );

                ParticleSystem.SpawnBurst(
                    ParticlePresets.CrimsonStar,
                    Projectile.Center,
                    count: 8 * ChargeStage,
                    minSpeed: 4f,
                    maxSpeed: 14f + ChargeStage * 3f,
                    minScale: 1.0f,
                    maxScale: 1.7f
                );

                if (ChargeStage >= 2)
                {
                    ParticleSystem.SpawnBurst(
                        ParticlePresets.AbyssAsh,
                        Projectile.Center,
                        count: 14 * ChargeStage,
                        minSpeed: 5f,
                        maxSpeed: 16f,
                        minScale: 1.1f,
                        maxScale: 1.75f
                    );
                }
            }
        }
    }

    private void SpawnFlashBlackBolts(int count, float reach)
    {
        int lightningType = ModContent.ProjectileType<CrimsonDarkLightning>();
        for (int i = 0; i < count; i++)
        {
            float angle = (MathHelper.TwoPi * i / count) + Main.rand.NextFloat(-0.28f, 0.28f);
            float dist = reach * Main.rand.NextFloat(0.65f, 1.35f);
            Vector2 endTarget = Projectile.Center + angle.ToRotationVector2() * dist;

            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                Projectile.Center,
                angle.ToRotationVector2(),
                lightningType,
                (int)(Projectile.damage * 1.15f),
                Projectile.knockBack,
                Projectile.owner,
                ai0: endTarget.X,
                ai1: endTarget.Y,
                ai2: -(1.25f + 0.25f * ChargeStage)
            );
        }
    }

    private void TriggerUniverseCollapseBurst()
    {
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.45f, Volume = 1.0f }, Projectile.Center);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.2f, Volume = 1.0f }, Projectile.Center);
            SoundEngine.PlaySound(SoundID.Item107 with { Pitch = -0.35f, Volume = 0.9f }, Projectile.Center);

            if (ChargeStage >= 2)
            {
                ScreenPostProcessSystem.TriggerImpactFrame(
                    epicenter: Projectile.Center,
                    ticks: ChargeStage == 3 ? 4 : 2,
                    withDesaturate: true
                );
            }

            int crackCount = ChargeStage == 3 ? 8 : 3;
            for (int c = 0; c < crackCount; c++)
            {
                Vector2 pos = Projectile.Center + Main.rand.NextVector2Circular(BlastRadius * 0.35f, BlastRadius * 0.35f);
                ScreenPostProcessSystem.AddScorchCrack(pos, 1.1f + 0.35f * ChargeStage, 320);
            }

            // Плотный выброс в радиусе 200 px вокруг эпицентра + сверхбыстрые иглы разлёта
            SpawnEpicenter200Particles(isDetonationBurst: true);

            ParticleSystemStyle hyperNeedle = ParticlePresets.CrimsonNeedle with
            {
                Drag = 0.85f,
                StretchBySpeed = 6.5f,
                Lifetime = 26,
                CoreColor = Color.White
            };

            ParticleSystem.SpawnBurst(
                hyperNeedle,
                Projectile.Center,
                count: ChargeStage == 3 ? 46 : (ChargeStage == 2 ? 22 : 10),
                minSpeed: 26f,
                maxSpeed: 56f,
                minScale: 0.85f,
                maxScale: 1.4f
            );

            if (Projectile.owner == Main.myPlayer)
            {
                float mainStrength = ChargeStage == 3 ? 42f : (ChargeStage == 2 ? 22f : 10f);
                int shakeFrames = ChargeStage == 3 ? 36 : 20;

                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    Projectile.Center,
                    new Vector2(0.35f, 1f).SafeNormalize(Vector2.UnitY),
                    mainStrength,
                    18f,
                    shakeFrames,
                    2400f
                ));
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                    Projectile.Center,
                    new Vector2(-1f, 0.25f).SafeNormalize(Vector2.UnitX),
                    mainStrength * 0.85f,
                    21f,
                    shakeFrames,
                    2400f
                ));
            }
        }

        if (Projectile.owner == Main.myPlayer)
        {
            int boltCount = ChargeStage switch
            {
                3 => 18,
                2 => 9,
                _ => 4
            };

            float boltDamageMult = ChargeStage switch
            {
                3 => 1.85f,
                2 => 1.15f,
                _ => 0.75f
            };

            for (int i = 0; i < boltCount; i++)
            {
                float angle = (MathHelper.TwoPi * i / boltCount) + Main.rand.NextFloat(-0.18f, 0.18f);
                float dist = BlastRadius * Main.rand.NextFloat(1.15f, 1.85f);
                Vector2 endTarget = Projectile.Center + angle.ToRotationVector2() * dist;

                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    Projectile.Center,
                    angle.ToRotationVector2(),
                    ModContent.ProjectileType<CrimsonDarkLightning>(),
                    (int)(Projectile.damage * boltDamageMult),
                    Projectile.knockBack,
                    Projectile.owner,
                    ai0: endTarget.X,
                    ai1: endTarget.Y,
                    ai2: ChargeStage == 3 ? 1.65f : 1.2f
                );
            }

            SpawnFlashBlackBolts(6 + 4 * ChargeStage, BlastRadius * 1.45f);

            if (ChargeStage == 3)
            {
                int riftType = ModContent.ProjectileType<LonginusSpatialRift>();
                for (int r = 0; r < 8; r++)
                {
                    float rAngle = (MathHelper.TwoPi * r / 8f) + Main.rand.NextFloat(-0.15f, 0.15f);
                    Vector2 riftPos = Projectile.Center + rAngle.ToRotationVector2() * Main.rand.NextFloat(260f, 440f) * ScaleMult;

                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        riftPos,
                        Vector2.Zero,
                        riftType,
                        (int)(Projectile.damage * 2.6f),
                        Projectile.knockBack,
                        Projectile.owner,
                        ai0: Projectile.Center.X,
                        ai1: Projectile.Center.Y
                    );
                }

                for (int s = 0; s < 7; s++)
                {
                    float offsetX = Main.rand.NextFloat(-520f, 520f) * ScaleMult;
                    Vector2 passPoint = Projectile.Center + new Vector2(offsetX, 0f);
                    Vector2 skyFrom = LonginusSpearHoldout.GetOffscreenSkyOrigin(passPoint.X, 110f);
                    Vector2 groundHit = LonginusSpearHoldout.FindTileImpactPoint(skyFrom, passPoint);

                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        skyFrom,
                        (groundHit - skyFrom).SafeNormalize(Vector2.UnitY),
                        ModContent.ProjectileType<CrimsonDarkLightning>(),
                        (int)(Projectile.damage * 1.4f),
                        Projectile.knockBack,
                        Projectile.owner,
                        ai0: groundHit.X,
                        ai1: groundHit.Y,
                        ai2: 1.55f
                    );
                }
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        int age = TotalLifetime - Projectile.timeLeft;
        float phase = age < ImplosionEndTick
            ? 0.5f * (age / (float)ImplosionEndTick)
            : 0.5f + 0.5f * Math.Clamp((age - ImplosionEndTick) / (float)Math.Max(1, TotalLifetime - ImplosionEndTick), 0f, 1f);

        EffectDrawing.DrawUniverseCollapse(
            worldCenter: Projectile.Center,
            diameterPx: BlastRadius * 4.2f,
            phase: phase,
            stageScale: ChargeStage
        );

        Vector2 screenCenter = Projectile.Center - Main.screenPosition;
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;

        Color pitchBlack = new(6, 0, 2);
        Color bloodCrimson = new(215, 16, 40);
        Color hotPinkCore = new(255, 220, 228);

        if (age < ImplosionEndTick)
        {
            float implosionT = age / (float)ImplosionEndTick;
            float swell = MathF.Pow(implosionT, 1.6f);

            float outerGlowDiam = MathHelper.Lerp(BlastRadius * 0.85f, BlastRadius * 1.45f, swell);
            Main.EntitySpriteDraw(
                bloom, screenCenter, null,
                EffectDrawing.Emission(bloodCrimson, 0.55f + 0.35f * swell),
                0f, bloom.Size() * 0.5f, outerGlowDiam / bloom.Width,
                SpriteEffects.None, 0f
            );

            for (int k = 0; k < 2; k++)
            {
                float smearRot = (k == 0 ? 0.38f : -0.74f) + MathF.Sin(time * 18f + k * 2f) * 0.14f;
                float smearLen = MathHelper.Lerp(180f, BlastRadius * 1.65f, swell) * (k == 0 ? 1.0f : 0.72f);
                float smearThick = MathHelper.Lerp(38f, 95f, swell);

                Main.EntitySpriteDraw(
                    diamond, screenCenter, null,
                    EffectDrawing.Emission(bloodCrimson, 0.65f + 0.3f * swell),
                    smearRot, diamond.Size() * 0.5f,
                    new Vector2(smearLen / diamond.Width, smearThick / diamond.Height),
                    SpriteEffects.None, 0f
                );
            }

            float coreFlashDiam = MathHelper.Lerp(35f, 340f * ChargeStage * 0.45f, MathF.Pow(implosionT, 2.4f));
            Main.EntitySpriteDraw(
                bloom, screenCenter, null,
                EffectDrawing.Emission(hotPinkCore, 0.35f + 0.65f * swell),
                0f, bloom.Size() * 0.5f, coreFlashDiam / bloom.Width,
                SpriteEffects.None, 0f
            );

            int ticksToBlast = ImplosionEndTick - age;
            if (ticksToBlast <= 6)
            {
                float pinchT = 1f - (ticksToBlast / 6f);
                float pinchDiam = MathHelper.Lerp(260f, 18f, pinchT);

                Main.EntitySpriteDraw(
                    bloom, screenCenter, null,
                    EffectDrawing.Surface(pitchBlack, 0.95f * pinchT),
                    0f, bloom.Size() * 0.5f, (pinchDiam * 2.2f) / bloom.Width,
                    SpriteEffects.None, 0f
                );
                Main.EntitySpriteDraw(
                    bloom, screenCenter, null,
                    EffectDrawing.Emission(Color.White, 1.0f),
                    0f, bloom.Size() * 0.5f, pinchDiam / bloom.Width,
                    SpriteEffects.None, 0f
                );
            }
        }
        else
        {
            int postBlastAge = age - ImplosionEndTick;
            float blastT = Math.Clamp(postBlastAge / (float)Math.Max(1, TotalLifetime - ImplosionEndTick), 0f, 1f);
            float blastFade = MathF.Pow(1f - blastT, 1.25f);

            DrawCircumferentialBlackLightning(diamond, screenCenter, blastT, blastFade, pitchBlack, bloodCrimson);
            DrawVortexSwirlArms(diamond, screenCenter, blastT, blastFade, pitchBlack, bloodCrimson, hotPinkCore);

            if (blastT < 0.55f)
            {
                float slashProgress = blastT / 0.55f;
                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: screenCenter,
                    forwardRotation: 0f,
                    progress: slashProgress,
                    maxLengthPx: BlastRadius * 4.4f,
                    maxThicknessPx: 34f * ChargeStage,
                    darkColor: new Color(25, 2, 6),
                    glowColor: bloodCrimson,
                    coreColor: hotPinkCore,
                    opacity: 1.0f,
                    crossRatio: 0.22f
                );
            }

            if (postBlastAge <= 28)
            {
                float shatterProgress = postBlastAge / 28f;
                int slashCount = ChargeStage == 3 ? 14 : (ChargeStage == 2 ? 7 : 3);

                for (int s = 0; s < slashCount; s++)
                {
                    float seed = (Projectile.whoAmI * 17.3f) + s * 2.39996f;
                    float angle = seed + MathF.Sin(seed * 3.1f) * 0.4f;
                    float offsetDist = (s == 0) ? 0f : (35f + (s * 43f % 210f)) * (0.4f + 0.6f * shatterProgress);
                    Vector2 slashPos = screenCenter + (angle + MathHelper.PiOver2).ToRotationVector2() * offsetDist;

                    float maxLen = (420f + (s * 97f % 460f)) * (ChargeStage == 3 ? 1.15f : 0.75f);
                    float maxThick = (s % 3 == 0) ? 10f : 5.5f;

                    EffectDrawing.DrawSharpCrossFlare(
                        screenPos: slashPos,
                        forwardRotation: angle,
                        progress: shatterProgress,
                        maxLengthPx: maxLen,
                        maxThicknessPx: maxThick,
                        darkColor: pitchBlack,
                        glowColor: bloodCrimson,
                        coreColor: hotPinkCore,
                        opacity: 0.95f * (1f - shatterProgress * 0.45f),
                        crossRatio: 0f
                    );
                }
            }
        }

        return false;
    }

    private void DrawCircumferentialBlackLightning(
        Texture2D diamond,
        Vector2 screenCenter,
        float blastT,
        float fade,
        Color pitchBlack,
        Color crimsonEdge)
    {
        int age = TotalLifetime - Projectile.timeLeft;
        int stepSeed = age / 2;
        Vector2 origin = diamond.Size() * 0.5f;

        for (int ring = 0; ring < 2; ring++)
        {
            float baseRadius = (ring == 0 ? 115f : 165f) * ScaleMult * (0.65f + 0.25f * ChargeStage) * (1f - blastT * 0.45f);
            int segments = ring == 0 ? 22 : 28;
            float spinOffset = (ring == 0 ? 1f : -1.35f) * age * 0.28f;

            Vector2 prevPt = Vector2.Zero;
            Vector2 firstPt = Vector2.Zero;

            for (int s = 0; s <= segments; s++)
            {
                int idx = s % segments;
                float angle = spinOffset + (MathHelper.TwoPi * idx / segments);
                float hash = MathF.Sin((idx + stepSeed * 19 + ring * 73) * 127.1f) * 43758.5453f;
                float jag = ((hash - MathF.Floor(hash)) - 0.5f) * (ring == 0 ? 34f : 46f);

                Vector2 pt = screenCenter + angle.ToRotationVector2() * (baseRadius + jag);

                if (s == 0)
                {
                    firstPt = pt;
                }
                else
                {
                    Vector2 p2 = s == segments ? firstPt : pt;
                    Vector2 diff = p2 - prevPt;
                    float segLen = diff.Length();
                    if (segLen > 1f)
                    {
                        float rot = diff.ToRotation();
                        Vector2 mid = (prevPt + p2) * 0.5f;
                        float thick = (ring == 0 ? 14f : 11f) * fade;

                        Main.EntitySpriteDraw(
                            diamond, mid, null,
                            EffectDrawing.Emission(crimsonEdge, 0.95f * fade),
                            rot, origin,
                            new Vector2((segLen * 1.32f) / diamond.Width, (thick * 1.55f) / diamond.Height),
                            SpriteEffects.None, 0f
                        );

                        Main.EntitySpriteDraw(
                            diamond, mid, null,
                            EffectDrawing.Surface(pitchBlack, 0.99f * fade),
                            rot, origin,
                            new Vector2((segLen * 1.25f) / diamond.Width, thick / diamond.Height),
                            SpriteEffects.None, 0f
                        );
                    }
                }

                prevPt = pt;
            }
        }
    }

    private void DrawVortexSwirlArms(
        Texture2D diamond,
        Vector2 screenCenter,
        float blastT,
        float fade,
        Color pitchBlack,
        Color bloodCrimson,
        Color hotCore)
    {
        int age = TotalLifetime - Projectile.timeLeft;
        Vector2 origin = diamond.Size() * 0.5f;
        const int arms = 6;
        const int steps = 10;
        float maxSwirlR = (280f + 130f * ChargeStage) * ScaleMult * (1f - blastT * 0.25f);
        float baseSpin = age * 0.24f;

        for (int a = 0; a < arms; a++)
        {
            float armOffset = (MathHelper.TwoPi * a / arms) + baseSpin;
            Vector2 prev = screenCenter;

            for (int s = 1; s <= steps; s++)
            {
                float t = s / (float)steps;
                float r = MathHelper.Lerp(32f, maxSwirlR, t);
                float angle = armOffset + t * 2.35f;
                Vector2 next = screenCenter + angle.ToRotationVector2() * r;

                if (s > 1)
                {
                    Vector2 diff = next - prev;
                    float len = diff.Length();
                    if (len > 1f)
                    {
                        float rot = diff.ToRotation();
                        Vector2 mid = (prev + next) * 0.5f;
                        float arcFade = MathF.Sin(t * MathHelper.Pi) * fade;
                        float thick = MathHelper.Lerp(16f, 5f, t) * arcFade;

                        Main.EntitySpriteDraw(
                            diamond, mid, null,
                            EffectDrawing.Surface(pitchBlack, 0.85f * arcFade),
                            rot, origin,
                            new Vector2((len * 1.35f) / diamond.Width, (thick * 1.5f) / diamond.Height),
                            SpriteEffects.None, 0f
                        );
                        Main.EntitySpriteDraw(
                            diamond, mid, null,
                            EffectDrawing.Emission(bloodCrimson, 0.9f * arcFade),
                            rot, origin,
                            new Vector2((len * 1.28f) / diamond.Width, thick / diamond.Height),
                            SpriteEffects.None, 0f
                        );
                        Main.EntitySpriteDraw(
                            diamond, mid, null,
                            EffectDrawing.Emission(hotCore, 0.75f * arcFade),
                            rot, origin,
                            new Vector2((len * 1.15f) / diamond.Width, (thick * 0.35f) / diamond.Height),
                            SpriteEffects.None, 0f
                        );
                    }
                }

                prev = next;
            }
        }
    }

    private void SpawnEpicenter200Particles(bool isDetonationBurst)
    {
        if (Main.dedServ)
            return;

        const float maxEpicenterRadius = 200f;

        ParticleSystemStyle epicenterRing = new()
        {
            Shape = ParticleShape.ShockRing,
            MainColor = new Color(220, 18, 42),
            CoreColor = new Color(255, 210, 220),
            MainOpacity = 0.85f,
            CoreOpacity = 0.90f,
            Scale = 0.85f,
            Lifetime = 16
        };

        ParticleSystemStyle epicenterOrb = new()
        {
            Shape = ParticleShape.Orb,
            DarkColor = new Color(18, 0, 4),
            MainColor = new Color(225, 20, 46),
            CoreColor = new Color(255, 225, 235),
            Lifetime = 20,
            Drag = 0.91f
        };

        if (isDetonationBurst)
        {
            int total = 56 * ChargeStage;
            for (int i = 0; i < total; i++)
            {
                float r = MathF.Sqrt(Main.rand.NextFloat()) * maxEpicenterRadius;
                float ang = Main.rand.NextFloat(MathHelper.TwoPi);
                Vector2 radial = ang.ToRotationVector2();
                Vector2 pos = Projectile.Center + radial * r;
                Vector2 tangent = new(-radial.Y, radial.X);

                Vector2 vel = radial * Main.rand.NextFloat(6f, 18f) + tangent * Main.rand.NextFloat(5f, 14f);

                ParticleSystemStyle style = (i % 4) switch
                {
                    0 => ParticlePresets.CrimsonStar,
                    1 => ParticlePresets.AbyssAsh,
                    2 => epicenterOrb,
                    _ => ParticlePresets.CrimsonNeedle
                };

                ParticleSystem.Spawn(
                    style,
                    pos,
                    vel,
                    scaleMult: Main.rand.NextFloat(0.95f, 1.55f),
                    lifetimeOverride: Main.rand.Next(18, 30)
                );
            }

            for (int k = 0; k < 3; k++)
            {
                Vector2 jitter = Main.rand.NextVector2Circular(35f, 35f);
                ParticleSystem.Spawn(
                    epicenterRing,
                    Projectile.Center + jitter,
                    Vector2.Zero,
                    scaleMult: 0.9f + k * 0.45f,
                    lifetimeOverride: 14 + k * 3
                );
            }
        }
        else
        {
            int perTick = 3 * ChargeStage;
            for (int i = 0; i < perTick; i++)
            {
                float r = Main.rand.NextFloat(24f, maxEpicenterRadius);
                float ang = Main.rand.NextFloat(MathHelper.TwoPi);
                Vector2 radial = ang.ToRotationVector2();
                Vector2 tangent = new(-radial.Y, radial.X);
                Vector2 pos = Projectile.Center + radial * r;

                Vector2 swirlVel = tangent * Main.rand.NextFloat(10f, 22f) - radial * Main.rand.NextFloat(3f, 8f);

                ParticleSystemStyle style = (i % 3) switch
                {
                    0 => ParticlePresets.CrimsonStar,
                    1 => ParticlePresets.AbyssAsh,
                    _ => ParticlePresets.CrimsonNeedle
                };

                ParticleSystem.Spawn(
                    style,
                    pos,
                    swirlVel,
                    scaleMult: Main.rand.NextFloat(0.85f, 1.35f),
                    lifetimeOverride: 16
                );
            }
        }
    }
}