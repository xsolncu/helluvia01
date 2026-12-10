#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Effects;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class BladeCrescent : ModProjectile
{
    public override string Name => "SakuraCrescent";

    private MeleeWeaponProfile? Profile => MeleeWeaponProfile.For((int)Projectile.ai[2]);
    private CrescentProfile? Shot => Profile?.Crescent;

    private static readonly EffectDrawing.HeatArcProfile SolarisHeatFront = new(
        ForwardOffset: 7f,
        ShockwaveThickness: 9f,
        ShockwaveIntensity: 0.65f,
        PlumeCount: 15,
        PlumeHeight: 22f,
        PlumeOpacity: 0.28f
    );

    private struct ContourDust
    {
        public int Index;
        public float U;            // 0 (центр острия) -> -1 (верхнее крыло) или +1 (нижнее крыло)
        public float SideSign;     // -1 вверх, +1 вниз
        public float SpeedU;       // Скорость скольжения вдоль контура
        public float NormalOffset; // Отступ наружу перед лезвием
    }

    private readonly List<ContourDust> _contourDust = new(64);

    private int Lifetime => Math.Max(1, Shot?.Lifetime ?? 84);
    private float EffectiveArcScale =>
        Math.Max(0f, Shot?.ArcScale ?? 1f) * DiabolicalChaosGlobalProjectile.GetFriendlyScaleMultiplier(Projectile);
    private bool started;
    private const int TrailSamples = 24;
    private bool bloomed;
    private Vector2 _spawnPos;

    public override string Texture => "helluvia01/Content/Assets/Sakura/SlashMain";

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = TrailSamples;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void SetDefaults()
    {
        Projectile.width = Projectile.height = 20;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = true;
        Projectile.timeLeft = 84;
    }

    private float CurrentScaleFactor()
    {
        int age = Lifetime - Projectile.timeLeft;
        float expandT = Shot?.ExpandTicks is > 0
            ? MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(age / (float)Shot.ExpandTicks.Value, 0f, 1f))
            : 1f;
        float grow = MathHelper.Lerp(Shot?.StartScale ?? 1f, 1f, expandT);

        float shrink = Shot?.FadeOutTicks is > 0
            ? MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(Projectile.timeLeft / (float)Shot.FadeOutTicks.Value, 0f, 1f))
            : 1f;

        return grow * shrink;
    }

    private float CurrentOpacity()
    {
        int age = Lifetime - Projectile.timeLeft;
        float fadeIn = Shot?.FadeInTicks is > 0
            ? MathHelper.Clamp(age / (float)Shot.FadeInTicks.Value, 0f, 1f)
            : 1f;
        float fadeOut = Shot?.FadeOutTicks is > 0
            ? MathHelper.Clamp(Projectile.timeLeft / (float)Shot.FadeOutTicks.Value, 0f, 1f)
            : 1f;

        return fadeIn * fadeOut;
    }

    public override void AI()
    {
        if (Shot == null)
        {
            Projectile.Kill();
            return;
        }

        Texture2D crescentTex = Shot.Texture is string path
            ? EffectDrawing.Texture(path).Value
            : TextureAssets.Projectile[Type].Value;
        var geom = GetGeometry(crescentTex, Shot.Texture ?? Name);

        if (!started)
        {
            _spawnPos = Projectile.Center;
            Projectile.timeLeft = Lifetime;
            Projectile.tileCollide = Shot.TileCollision ?? true;
            Projectile.penetrate = Shot.Penetrate ?? 1;
            Projectile.localNPCHitCooldown = Shot.HitCooldown ?? -1;
            started = true;
        }

        int baseTileSize = Shot.Hitbox?.TileHitboxSize ?? 20;
        int targetSize = Math.Max(8, (int)MathF.Round(baseTileSize * CurrentScaleFactor()));
        if (Projectile.width != targetSize)
            Projectile.Resize(targetSize, targetSize);

        if (Shot.ForwardAcceleration is float accel && accel != 0f && Projectile.velocity.LengthSquared() > 0.001f)
            Projectile.velocity += Vector2.Normalize(Projectile.velocity) * accel;

        Projectile.velocity += Shot.Acceleration ?? Vector2.Zero;
        Projectile.rotation = Projectile.velocity.ToRotation();

        if (Main.dedServ)
            return;

        if (Shot.Texture?.Contains("Solaris", StringComparison.OrdinalIgnoreCase) == true)
        {
            float arcScale = Math.Max(0f, Shot.ArcScale ?? 1f) * CurrentScaleFactor();

            float d = Math.Max(1f, geom.Depth);
            float h = Math.Max(1f, geom.HalfSpanY);
            float baseRadius = (h * h + d * d) / (2f * d);
            float radiusPx = baseRadius * arcScale;

            float noseOffset = geom.EdgeSamples.Length > 0 ? geom.EdgeSamples[geom.EdgeSamples.Length / 2].X : 0f;
            Vector2 forwardDir = Projectile.rotation.ToRotationVector2();
            Vector2 arcCurvatureCenter = Projectile.Center + forwardDir * ((noseOffset - baseRadius) * arcScale);

            float bandOffsetPx = (SolarisHeatFront.ForwardOffset + 6f) * arcScale;

            SolarisHeatSystem.UpdateArcDistortion(
                arcCurvatureCenter,
                Projectile.rotation,
                radiusPx,
                bandOffsetPx,
                CurrentOpacity()
            );
        }

        if (Shot.Light is Vector3 light)
            Lighting.AddLight(Projectile.Center, light * CurrentOpacity());

        using var style = BladeParticles.Use(Profile?.Particles);
        if (Profile?.Particles != null && Shot.FlightDust?.ReverseFlow != true)
            BladeParticles.Flight(Projectile.Center, Projectile.velocity);

        if (Shot.FlightDust is CrescentDustProfile dust)
        {
            SpawnFlightDust(dust);
            UpdateContourDust(dust);
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float lifeScale = CurrentScaleFactor();
        if (lifeScale <= 0.15f)
            return false;

        CrescentHitbox hb = Shot?.Hitbox ?? new CrescentHitbox();
        float mult = lifeScale * (hb.ScaleWithArc ? Math.Max(0f, Shot?.ArcScale ?? 1f) : 1f);
        if (mult <= 0.05f)
            return false;

        Vector2 direction = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 tangent = new(-direction.Y, direction.X);

        Vector2 nose = Projectile.Center + (hb.NoseOffset * mult) * direction;
        Vector2 tailCenter = Projectile.Center + (hb.TailOffset * mult) * direction;
        Vector2 wingOffset = tangent * (hb.HalfWidth * mult);
        float thickness = hb.Thickness * mult;

        Vector2 box = targetHitbox.TopLeft();
        Vector2 size = targetHitbox.Size();
        float contact = 0f;

        return Collision.CheckAABBvLineCollision(box, size, tailCenter - wingOffset, nose, thickness, ref contact)
            || Collision.CheckAABBvLineCollision(box, size, nose, tailCenter + wingOffset, thickness, ref contact);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        int itemType = (int)Projectile.ai[2];
        MeleeHitEffects.OnHit(Projectile, target, hit, itemType);
        Vector2 contact = Vector2.Clamp(Projectile.Center, target.Hitbox.TopLeft(), target.Hitbox.BottomRight());

        if (Shot?.BloomOnHit == true)
            SpawnBloom(contact, target.whoAmI + 1);

        if (Shot?.ImpactSlash is { } slash && Projectile.owner == Main.myPlayer)
        {
            float targetSpan = Math.Max(target.width, target.height) * 0.65f;
            float finalLength = slash.Length + targetSpan;
            float angle = Projectile.velocity.SafeNormalize(Vector2.UnitX).ToRotation()
                + Main.rand.NextFloat(-slash.AngleJitter, slash.AngleJitter);

            int slashIdx = Projectile.NewProjectile(
                Projectile.GetSource_OnHit(target),
                target.Center,
                Vector2.Zero,
                ModContent.ProjectileType<CrescentImpactSlash>(),
                0, 0f, Projectile.owner,
                ai0: itemType,
                ai1: target.whoAmI,
                ai2: finalLength
            );

            if (slashIdx >= 0 && slashIdx < Main.maxProjectiles)
                Main.projectile[slashIdx].rotation = angle;
        }
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (!bloomed && Shot?.BloomOnTile == true)
        {
            bloomed = true;
            SpawnBloom(Projectile.Center + oldVelocity, 0);
        }
        return true;
    }

    private void SpawnBloom(Vector2 center, int struckNpc)
    {
        if (Projectile.owner != Main.myPlayer)
            return;

        Projectile.NewProjectile(Projectile.GetSource_FromThis(), center, Vector2.Zero,
            ModContent.ProjectileType<BladeBloom>(), (int)(Projectile.damage * (Shot?.BloomDamage ?? 1f)),
            Projectile.knockBack, Projectile.owner, struckNpc, Projectile.rotation, Projectile.ai[2]);
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ)
            return;

        if (timeLeft > 0)
            return;

        if (Projectile.owner == Main.myPlayer && Profile?.Crescent?.DeathFlash is { } deathFlash)
        {
            float rot = deathFlash.InheritProjectileAngle ? Projectile.rotation : 0f;
            int idx = Projectile.NewProjectile(
                Projectile.GetSource_Death(),
                Projectile.Center,
                Vector2.Zero,
                ModContent.ProjectileType<CrescentEndFlash>(),
                0,
                0f,
                Projectile.owner,
                ai0: (int)Projectile.ai[2]
            );
            if (idx >= 0 && idx < Main.maxProjectiles)
                Main.projectile[idx].rotation = rot;
        }

        int count = Math.Max(0, Shot?.EndParticleCount ?? 5);
        if (count == 0)
            return;

        if (Shot?.EndParticle is string endTex)
        {
            using var style = BladeParticles.Use(new ParticleStyle(
                Texture: endTex,
                Tint: Shot.Tint ?? Color.White,
                Scale: 1.15f,
                Lifetime: Shot?.EndParticleLifetime ?? 18f));
            BladeParticles.Burst(Projectile.Center, count);
        }
        else if (Profile?.Particles != null)
        {
            using var style = BladeParticles.Use(Profile.Particles);
            BladeParticles.Burst(Projectile.Center, Shot?.EndParticleCount ?? 8);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Shot == null)
            return false;

        Texture2D crescent = Shot.Texture is string path
            ? EffectDrawing.Texture(path).Value
            : TextureAssets.Projectile[Type].Value;
        var geom = GetGeometry(crescent, Shot.Texture ?? Name);
        Texture2D? ribbon = Shot.Ribbon is string ribbonPath ? EffectDrawing.Texture(ribbonPath).Value : null;

        Vector2 direction = Projectile.rotation.ToRotationVector2();
        Vector2 normal = new(-direction.Y, direction.X);
        Vector2 head = Projectile.Center - Main.screenPosition;
        Vector2 origin = new(crescent.Width * .85f, crescent.Height * .5f);

        float arcScale = Math.Max(0f, Shot.ArcScale ?? 1f) * CurrentScaleFactor();
        float opacity = CurrentOpacity();
        int age = Lifetime - Projectile.timeLeft;
        DrawLaunchFlare(age, opacity);

        if (arcScale <= 0.005f || opacity <= 0.005f)
            return false;

        float phase = age * .27f + Projectile.identity;

        // Вибрация лезвия от скорости и напряжения энергии (сжатие/растяжение в противофазе)
        float vibStrength = Math.Max(0f, Shot.VibrationStrength);
        float speedNorm = MathHelper.Clamp(Projectile.velocity.Length() / 24f, 0.25f, 1.35f) * vibStrength;
        float vibWave = MathF.Sin(age * 1.65f + Projectile.identity);
        float vibSecondary = MathF.Cos(age * 2.85f);

        Vector2 vibScale = new(
            1f + vibWave * 0.028f * speedNorm,
            1f - vibWave * 0.022f * speedNorm
        );
        Vector2 scale = new Vector2(46f / crescent.Width, 49f / crescent.Height) * arcScale * vibScale;

        Vector2 vibOffset = normal * (vibSecondary * 1.35f * speedNorm);
        Vector2 drawHead = head + vibOffset;

        // Кастомный двухцветный прозрачный шлейф за краями крыльев
        if (Shot.EdgeTrailColor is Color edgeColor)
            DrawEdgeTrails(edgeColor, arcScale, opacity, age, geom);

        // Шлейф эхо-копий дуги
        if (Shot.TrailStartColor is Color trailStart)
        {
            Color trailEnd = Shot.TrailEndColor ?? Color.Transparent;
            int maxTrail = Math.Min(TrailSamples, 7);
            for (int i = maxTrail - 1; i >= 1; i--)
            {
                if (age <= i || Projectile.oldPos[i] == Vector2.Zero)
                    continue;

                float t = i / (float)maxTrail;
                float trailAlpha = (1f - t) * (1f - t) * 0.62f * opacity;
                Color trailColor = Color.Lerp(trailStart, trailEnd, t);
                Vector2 echo = Projectile.oldPos[i] + Projectile.Size * .5f - Main.screenPosition;

                Main.EntitySpriteDraw(crescent, echo, null, EffectDrawing.Surface(trailColor, trailAlpha),
                    Projectile.rotation, origin, scale * (1f - 0.45f * t), SpriteEffects.None);
            }
        }
        else
        {
            // Стандартный волновой эхо-след (например, для SakuraKatana)
            for (int i = 6; i >= 2; i -= 2)
            {
                if (age <= i || Projectile.oldPos[i] == Vector2.Zero)
                    continue;

                float strength = 1f - i / 8f;
                Vector2 echo = Projectile.oldPos[i] + Projectile.Size * .5f - Main.screenPosition;
                echo += normal * (3.5f * MathF.Sin(phase - i * .5f));
                Main.EntitySpriteDraw(crescent, echo, null,
                    EffectDrawing.Emission(Profile?.SheenColor ?? new Color(199, 139, 238), .25f * strength),
                    Projectile.rotation, origin, scale * (.52f + .4f * strength), SpriteEffects.None);
            }
        }

        Color mainTint = Shot.Tint ?? new Color(232, 186, 242);
        Texture2D? glowTex = Shot.GlowTexture is string glowPath
            ? EffectDrawing.Texture(glowPath).Value
            : crescent;

        float finalOpacity = opacity * (Shot.Opacity ?? 1f);

        if (Shot.GlowStyle is { } crescentStyle)
        {
            if (crescentStyle.BloomOpacity <= 0.005f && glowTex != null)
            {
                Main.EntitySpriteDraw(
                    crescent, drawHead, null,
                    EffectDrawing.Surface(mainTint, finalOpacity),
                    Projectile.rotation, origin, scale, SpriteEffects.None, 0f);

                EffectDrawing.DrawArcContourGlow(
                    glowTex, drawHead, origin, Projectile.rotation, scale,
                    crescentStyle, finalOpacity, SpriteEffects.None, Projectile.Center);
            }
            else
            {
                EffectDrawing.DrawWithGlow(
                    crescent, glowTex, drawHead, origin, Projectile.rotation, scale,
                    mainTint, crescentStyle, finalOpacity, SpriteEffects.None, Projectile.Center);
            }
        }
        else
        {
            float glowPulse = 1f + 0.045f * MathF.Sin(age * 0.85f);
            Vector2 glowDrift = direction * (1.8f * MathF.Cos(age * 0.65f) * speedNorm);

            EffectDrawing.DrawTextureGlow(
                baseTex: crescent,
                glowTex: glowTex,
                screenPos: drawHead,
                origin: origin,
                rotation: Projectile.rotation,
                baseScale: scale,
                baseTint: mainTint,
                glowTint: Shot.GlowTint ?? new Color(243, 144, 215),
                glowIntensity: (Shot.GlowIntensity ?? (Shot.GlowTexture != null ? 1.0f : 0.42f)) * glowPulse,
                glowScale: (Shot.GlowScale ?? 1f) * (1f + 0.025f * MathF.Sin(age * 1.1f)),
                opacity: finalOpacity,
                effects: SpriteEffects.None,
                worldPosForLight: Projectile.Center,
                worldLight: Shot.Light
            );

            // Скользящий энергетический отблеск по маске
            if (glowTex != null)
            {
                float shimmerAlpha = (0.28f + 0.16f * MathF.Sin(age * 0.9f)) * finalOpacity;
                Vector2 sizeRatio = new(crescent.Width / (float)glowTex.Width, crescent.Height / (float)glowTex.Height);
                Vector2 glowOrigin = new(origin.X / sizeRatio.X, origin.Y / sizeRatio.Y);

                Main.EntitySpriteDraw(
                    glowTex,
                    drawHead + glowDrift,
                    null,
                    EffectDrawing.Emission(Shot.GlowTint ?? new Color(255, 95, 115), shimmerAlpha),
                    Projectile.rotation,
                    glowOrigin,
                    scale * sizeRatio * 1.03f,
                    SpriteEffects.None,
                    0f
                );
            }
        }

        // Эффект экстремальной температуры перед дугой для SolarisCrescent
        if (Shot.Texture?.Contains("SolarisCrescent", StringComparison.Ordinal) == true)
        {
            EffectDrawing.DrawHeatArcAlongSamples(
                drawHead,
                Projectile.rotation,
                arcScale,
                finalOpacity,
                age,
                geom.EdgeSamples,
                SolarisHeatFront
            );
        }

        if (ribbon != null)
        {
            float length = 38f + 81f * MathHelper.Clamp(age / 6f, 0f, 1f);
            Main.EntitySpriteDraw(ribbon, drawHead + direction * 3f, null, Color.White * opacity,
                Projectile.rotation, ribbon.Size() * new Vector2(.91f, .50f),
                new Vector2(length / ribbon.Width, 35f / ribbon.Height), SpriteEffects.None);
        }

        if (Shot.Shockwave is { Color: Color waveColor } wave)
            DrawShockwave(wave, waveColor, crescent, drawHead, origin, scale, direction, arcScale, opacity, age);

        if (Shot.EdgeSparkTexture is string && Shot.EdgeSparkColor is Color sparkColor)
            DrawEdgeSparks(sparkColor, arcScale, opacity, age);

        return false;
    }

    private static readonly Vector2[] _wingPointsBuffer = new Vector2[TrailSamples];

    private void DrawEdgeTrails(Color edgeColor, float arcScale, float opacity, int age, CrescentGeometry geom)
    {
        int maxSamples = Math.Clamp(Shot?.EdgeTrailLength ?? 18, 3, TrailSamples);
        float baseWidth = (Shot?.EdgeTrailWidth ?? 6f) * MathF.Min(arcScale * 0.25f, 1.35f);
        Color endColor = Shot?.TrailEndColor ?? (edgeColor * 0.15f);

        for (int side = -1; side <= 1; side += 2)
        {
            Vector2 baseTip = Shot?.EdgeTrailOffset is Vector2 customOffset
                ? new Vector2(customOffset.X, customOffset.Y * side) * arcScale
                : (side < 0 ? geom.TopWingTip : geom.BottomWingTip) * arcScale;

            int count = 0;
            for (int i = 0; i < maxSamples; i++)
            {
                Vector2 center;
                float rot;
                if (i == 0)
                {
                    center = Projectile.Center;
                    rot = Projectile.rotation;
                }
                else
                {
                    if (age <= i || Projectile.oldPos[i] == Vector2.Zero)
                        break;
                    center = Projectile.oldPos[i] + Projectile.Size * 0.5f;
                    rot = Projectile.oldRot[i];
                }

                float t = i / (float)(maxSamples - 1);
                float decay = 1f - t;
                float scaleRatio = 0.65f + 0.35f * decay;
                _wingPointsBuffer[count++] = center + (baseTip * scaleRatio).RotatedBy(rot);
            }

            if (count >= 2)
            {
                var slice = new ArraySegment<Vector2>(_wingPointsBuffer, 0, count);
                PrimitiveTrailRenderer.DrawGradientTrail(slice, baseWidth, edgeColor, endColor, opacity, headTaper: true);
            }
        }
    }

    private void DrawEdgeSparks(Color sparkColor, float arcScale, float opacity, int age)
    {
        float fadeInTicks = Shot?.EdgeSparkFadeInTicks ?? 15f;
        float ramp = fadeInTicks > 0f
            ? MathHelper.Clamp(age / fadeInTicks, 0f, 1f)
            : 1f;

        float intensity = MathHelper.SmoothStep(0f, 1f, ramp) * opacity;
        if (intensity <= 0.01f || string.IsNullOrEmpty(Shot?.EdgeSparkTexture))
            return;

        Texture2D starTex = EffectDrawing.Texture(Shot.EdgeSparkTexture).Value;
        Vector2 origin = starTex.Size() * 0.5f;

        Color coreColor = Shot.EdgeSparkCoreColor ?? new Color(255, 235, 240);
        float baseScale = (Shot.EdgeSparkScale ?? 1f) * MathF.Min(arcScale * 0.35f, 1.6f);

        float noseX = 1.2f * arcScale;
        float tailX = (Shot.EdgeTrailOffset?.X ?? -23f) * arcScale;
        float halfSpanY = MathF.Abs(Shot.EdgeTrailOffset?.Y ?? 20.5f) * arcScale;

        // Центральная пульсирующая корона на острие (u = 0)
        // 1. Опорные пульсирующие короны вдоль дуги (количество, разброс и тряска задаются в CrescentProfile)
        int crownCount = Math.Max(0, Shot.EdgeSparkCrownCount);
        float spread = Math.Clamp(Shot.EdgeSparkCrownSpread, 0f, 1f);
        float sideRatio = Math.Max(0f, Shot.EdgeSparkSideScaleRatio);
        float pulseAmp = Math.Max(0f, Shot.EdgeSparkPulseAmplitude);
        float pulseSpeed = Shot.EdgeSparkPulseSpeed;

        for (int i = 0; i < crownCount; i++)
        {
            float t = crownCount == 1 ? 0f : (i / (float)(crownCount - 1)) * 2f - 1f; // -1 .. 0 .. +1
            float u = t * spread;

            // Центральная корона (t == 0) имеет множитель 1.15, крайние — sideRatio
            float weight = MathHelper.Lerp(1.15f, sideRatio, MathF.Abs(t));

            float localX = MathHelper.Lerp(noseX, tailX, u * u);
            float localY = u * halfSpanY;
            Vector2 anchorPos = Projectile.Center + new Vector2(localX, localY).RotatedBy(Projectile.rotation) - Main.screenPosition;

            float nodeAngle = Projectile.rotation + u * 0.55f;
            float pulse = 1f + pulseAmp * MathF.Sin(age * pulseSpeed + i * 1.4f);
            float nodeScale = baseScale * weight * intensity * pulse;

            Main.EntitySpriteDraw(
                starTex, anchorPos, null,
                EffectDrawing.Emission(sparkColor, 0.88f * intensity),
                nodeAngle, origin,
                new Vector2(nodeScale * 1.50f, nodeScale * 0.95f), SpriteEffects.None, 0f);

            Main.EntitySpriteDraw(
                starTex, anchorPos, null,
                EffectDrawing.Emission(coreColor, 0.98f * intensity),
                nodeAngle, origin,
                nodeScale * 0.54f, SpriteEffects.None, 0f);
        }

        // 2. 3 пары бликов, непрерывно скользящих от центра (0) к верхнему (-1) и нижнему (+1) крыльям
        const int wavePairs = 3;
        for (int k = 0; k < wavePairs; k++)
        {
            float travel = (age * 0.068f + k / (float)wavePairs) % 1f;
            float uAbs = MathF.Pow(travel, 0.78f);

            float travelAlpha = MathF.Sin(travel * MathHelper.Pi);
            if (travelAlpha <= 0.02f)
                continue;

            for (int side = -1; side <= 1; side += 2)
            {
                float u = uAbs * side;
                float localX = MathHelper.Lerp(noseX, tailX, u * u);
                float localY = u * halfSpanY;

                Vector2 worldPos = Projectile.Center + new Vector2(localX, localY).RotatedBy(Projectile.rotation);
                Vector2 screenPos = worldPos - Main.screenPosition;

                float dxdu = 2f * (tailX - noseX) * u;
                float dydu = halfSpanY;
                float tangentLocal = MathF.Atan2(dydu * side, dxdu * side);
                float worldTangent = Projectile.rotation + tangentLocal;

                float s = baseScale * MathHelper.Lerp(1.05f, 0.55f, uAbs) * intensity * travelAlpha;

                Main.EntitySpriteDraw(
                    starTex, screenPos, null,
                    EffectDrawing.Emission(sparkColor, 0.85f * intensity * travelAlpha),
                    worldTangent, origin,
                    new Vector2(s * 1.85f, s * 0.65f), SpriteEffects.None, 0f);

                Main.EntitySpriteDraw(
                    starTex, screenPos, null,
                    EffectDrawing.Emission(coreColor, 0.95f * intensity * travelAlpha),
                    worldTangent, origin,
                    new Vector2(s * 0.85f, s * 0.42f), SpriteEffects.None, 0f);
            }
        }
    }

    private void DrawShockwave(ShockwaveProfile wave, Color waveColor, Texture2D defaultTex,
        Vector2 head, Vector2 defaultOrigin, Vector2 baseScale, Vector2 direction,
        float arcScale, float opacity, int age)
    {
        Texture2D tex = wave.Texture is string path ? EffectDrawing.Texture(path).Value : defaultTex;
        Vector2 origin = wave.Texture != null ? new Vector2(tex.Width * 0.85f, tex.Height * 0.5f) : defaultOrigin;

        float speedFactor = MathHelper.Clamp(Projectile.velocity.Length() / 16f, 0.4f, 1.5f);
        float pulse = 0.92f + 0.08f * MathF.Sin(age * 0.65f);

        float offset = wave.ForwardOffset * arcScale * pulse;
        Vector2 wavePos = head + direction * offset;

        Vector2 deform = wave.Scale ?? new Vector2(0.55f, 1.12f);
        Vector2 waveScale = baseScale * deform;

        float alpha = wave.Opacity * opacity * speedFactor;
        Color drawColor = wave.Emission
            ? EffectDrawing.Emission(waveColor, alpha)
            : EffectDrawing.Surface(waveColor, alpha);

        Main.EntitySpriteDraw(tex, wavePos, null, drawColor,
            Projectile.rotation, origin, waveScale, SpriteEffects.None);
    }

    private readonly record struct CrescentGeometry(
        Vector2 TopWingTip,
        Vector2 BottomWingTip,
        Vector2[] EdgeSamples,
        float Depth,
        float HalfSpanY
    );

    private static readonly Dictionary<string, CrescentGeometry> GeometryCache = new();

    private static CrescentGeometry GetGeometry(Texture2D tex, string cacheKey)
    {
        if (GeometryCache.TryGetValue(cacheKey, out var cached))
            return cached;

        int w = tex.Width;
        int h = tex.Height;
        Color[] pixels = new Color[w * h];
        tex.GetData(pixels);

        int minX = w, maxX = 0, minY = h, maxY = 0;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (pixels[y * w + x].A > 35)
                {
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }
        }

        if (maxX <= minX || maxY <= minY)
        {
            var fallback = new CrescentGeometry(new Vector2(-18f, -18f), new Vector2(-18f, 18f), new[] { Vector2.Zero }, 14f, 18f);
            GeometryCache[cacheKey] = fallback;
            return fallback;
        }

        float originX = w * 0.85f;
        float originY = h * 0.5f;
        float normX = 46f / w;
        float normY = 49f / h;

        int band = Math.Max(1, (maxY - minY) / 28);
        int topRightX = minX, botRightX = minX;
        for (int y = minY; y <= Math.Min(maxY, minY + band); y++)
            for (int x = minX; x <= maxX; x++)
                if (pixels[y * w + x].A > 80 && x > topRightX) topRightX = x;

        for (int y = Math.Max(minY, maxY - band); y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
                if (pixels[y * w + x].A > 80 && x > botRightX) botRightX = x;

        Vector2 topWing = new((topRightX - originX) * normX, (minY - originY) * normY);
        Vector2 botWing = new((botRightX - originX) * normX, (maxY - originY) * normY);

        const int sampleCount = 21;
        Vector2[] edgeSamples = new Vector2[sampleCount];
        float noseX = -999f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)(sampleCount - 1);
            int y = (int)MathHelper.Lerp(minY + 1, maxY - 1, t);
            int frontX = maxX;
            for (int x = maxX; x >= minX; x--)
            {
                if (pixels[y * w + x].A > 65)
                {
                    frontX = x;
                    break;
                }
            }
            float lx = (frontX - originX) * normX;
            float ly = (y - originY) * normY;
            if (lx > noseX) noseX = lx;
            edgeSamples[i] = new Vector2(lx, ly);
        }

        float avgTailX = (topWing.X + botWing.X) * 0.5f;
        float depth = Math.Max(6f, noseX - avgTailX);
        float halfSpanY = ((maxY - minY) * 0.5f) * normY;

        var result = new CrescentGeometry(topWing, botWing, edgeSamples, depth, halfSpanY);
        GeometryCache[cacheKey] = result;
        return result;
    }

    private void SpawnFlightDust(CrescentDustProfile cfg)
    {
        float arcScale = Math.Max(0f, Shot?.ArcScale ?? 1f) * CurrentScaleFactor();
        if (arcScale <= 0.1f)
            return;

        int spawnCount = Math.Max(2, cfg.CountPerTick / 3);

        for (int i = 0; i < spawnCount; i++)
        {
            float sideSign = (i % 2 == 0) ? -1f : 1f;
            float startU = sideSign * Main.rand.NextFloat(0.01f, 0.12f);
            float normalOffset = Main.rand.NextFloat(0.8f, 3.2f);

            Vector2 localPos = SampleCrescentArc(startU, normalOffset) * arcScale;
            Vector2 worldPos = Projectile.Center + localPos.RotatedBy(Projectile.rotation);

            Dust d = Dust.NewDustPerfect(
                worldPos,
                cfg.DustType,
                Vector2.Zero,
                Alpha: 0,
                Scale: cfg.Scale * Main.rand.NextFloat(1.5f, 2.0f)
            );
            d.noGravity = true;
            d.fadeIn = 1.15f;

            if (d.dustIndex >= 0 && d.dustIndex < Main.maxDust)
            {
                _contourDust.Add(new ContourDust
                {
                    Index = d.dustIndex,
                    U = startU,
                    SideSign = sideSign,
                    SpeedU = Main.rand.NextFloat(0.08f, 0.11f),
                    NormalOffset = normalOffset
                });
            }
        }
    }

    private void UpdateContourDust(CrescentDustProfile cfg)
    {
        float arcScale = Math.Max(0f, Shot?.ArcScale ?? 1f) * CurrentScaleFactor();

        for (int i = _contourDust.Count - 1; i >= 0; i--)
        {
            ContourDust item = _contourDust[i];
            if (item.Index < 0 || item.Index >= Main.maxDust)
            {
                _contourDust.RemoveAt(i);
                continue;
            }

            Dust d = Main.dust[item.Index];
            if (!d.active)
            {
                _contourDust.RemoveAt(i);
                continue;
            }

            item.U += item.SideSign * item.SpeedU;

            if (MathF.Abs(item.U) < 1f && arcScale > 0.1f)
            {
                Vector2 localTarget = SampleCrescentArc(item.U, item.NormalOffset) * arcScale;
                Vector2 worldTarget = Projectile.Center + localTarget.RotatedBy(Projectile.rotation);

                d.position = worldTarget;
                d.velocity = Vector2.Zero;
                d.scale = Math.Max(d.scale, cfg.Scale * 1.45f);
                _contourDust[i] = item;
            }
            else
            {
                Vector2 pWing = SampleCrescentArc(item.SideSign, item.NormalOffset);
                Vector2 pPrev = SampleCrescentArc(item.SideSign * 0.85f, item.NormalOffset);
                Vector2 tangent = (pWing - pPrev).SafeNormalize(new Vector2(-0.6f, item.SideSign * 0.8f));

                Vector2 exitDir = Vector2.Normalize(tangent + new Vector2(-0.35f, item.SideSign * 0.15f));
                d.velocity = exitDir.RotatedBy(Projectile.rotation) * (cfg.SpreadSpeed * 1.1f);
                _contourDust.RemoveAt(i);
            }
        }
    }

    private Vector2 SampleCrescentArc(float u, float normalOffset)
    {
        float noseX = 1.5f;
        float tailX = Shot?.EdgeTrailOffset?.X ?? -23f;
        float halfSpanY = MathF.Abs(Shot?.EdgeTrailOffset?.Y ?? 20.5f);

        float clampedU = Math.Clamp(u, -1f, 1f);
        float x = MathHelper.Lerp(noseX, tailX, clampedU * clampedU);
        float y = clampedU * halfSpanY;

        float dxdu = 2f * (tailX - noseX) * clampedU;
        float dydu = halfSpanY;
        Vector2 outward = new Vector2(dydu, -dxdu).SafeNormalize(Vector2.UnitX);

        return new Vector2(x, y) + outward * normalOffset;
    }
    // private void DrawLaunchFlare(int age, float opacity)
    // {
    //     const int flareDuration = 16;
    //     if (age >= flareDuration || _spawnPos == Vector2.Zero)
    //         return;

    //     float t = age / (float)flareDuration; // 0 -> 1

    //     // Мгновенный прострел на всю ширину дуги за первые 2 тика
    //     float stretchT = Math.Clamp(t / 0.14f, 0f, 1f);
    //     float lengthEase = 1f - MathF.Pow(1f - stretchT, 3f);

    //     // Резкое раскрытие и плавное схлопывание в тонкую световую нить
    //     float thicknessEase = t < 0.15f
    //         ? MathHelper.SmoothStep(0.35f, 1f, t / 0.15f)
    //         : MathF.Pow(1f - (t - 0.15f) / 0.85f, 1.35f);

    //     float alpha = MathF.Pow(1f - t, 1.15f) * Math.Max(opacity, 0.55f);
    //     if (alpha <= 0.01f || thicknessEase <= 0.01f)
    //         return;

    //     Texture2D diamond = EffectDrawing.SoftSharpDiamond;
    //     Vector2 origin = diamond.Size() * 0.5f;
    //     Vector2 screenPos = _spawnPos - Main.screenPosition;

    //     // Строго перпендикулярно направлению полёта полумесяца
    //     float perpAngle = Projectile.rotation + MathHelper.PiOver2;

    //     float arcScale = Math.Max(1f, Shot?.ArcScale ?? 1f);
    //     float maxLengthPx = 88f * arcScale * lengthEase;   // ~475 px (на весь размах полумесяца)
    //     float maxThickPx = 18f * arcScale * thicknessEase; // ~97 px в пике перед схлопыванием

    //     Vector2 mainScale = new(maxLengthPx / diamond.Width, maxThickPx / diamond.Height);

    //     Color darkColor = Profile?.LaunchEffect?.FlashDarkColor ?? new Color(35, 10, 6);
    //     Color glowColor = Shot?.GlowTint ?? Profile?.LaunchEffect?.FlashColor ?? new Color(255, 185, 45);
    //     Color coreColor = Profile?.LaunchEffect?.FlashCoreColor ?? new Color(255, 250, 215);

    //     // 1. Тёмный контрастный контур
    //     Main.EntitySpriteDraw(
    //         diamond, screenPos, null,
    //         EffectDrawing.Surface(darkColor, 0.85f * alpha),
    //         perpAngle, origin, mainScale * new Vector2(1.06f, 1.45f), SpriteEffects.None, 0f);

    //     // 2. Широкий цветной энергетический ореол
    //     Main.EntitySpriteDraw(
    //         diamond, screenPos, null,
    //         EffectDrawing.Emission(glowColor, 0.95f * alpha),
    //         perpAngle, origin, mainScale * new Vector2(1.03f, 1.25f), SpriteEffects.None, 0f);

    //     // 3. Ослепительно-белая бритвенная сердцевина
    //     Main.EntitySpriteDraw(
    //         diamond, screenPos, null,
    //         EffectDrawing.Emission(coreColor, 1.0f * alpha),
    //         perpAngle, origin, mainScale * new Vector2(0.95f, 0.55f), SpriteEffects.None, 0f);

    //     // 4. Поперечный блик вдоль оси вылета для объёма креста
    //     Vector2 crossScale = new((maxLengthPx * 0.42f) / diamond.Width, (maxThickPx * 0.75f) / diamond.Height);
    //     Main.EntitySpriteDraw(
    //         diamond, screenPos, null,
    //         EffectDrawing.Emission(glowColor, 0.85f * alpha),
    //         Projectile.rotation, origin, crossScale, SpriteEffects.None, 0f);

    //     Main.EntitySpriteDraw(
    //         diamond, screenPos, null,
    //         EffectDrawing.Emission(coreColor, 0.95f * alpha),
    //         Projectile.rotation, origin, crossScale * new Vector2(0.88f, 0.48f), SpriteEffects.None, 0f);
    // }

    private void DrawLaunchFlare(int age, float opacity)
    {
        const int flareDuration = 16;
        if (age >= flareDuration || _spawnPos == Vector2.Zero)
            return;

        float fullArcScale = Math.Max(1f, Shot?.ArcScale ?? 1f);

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: _spawnPos - Main.screenPosition,
            forwardRotation: Projectile.rotation,
            progress: age / (float)flareDuration,
            maxLengthPx: 88f * fullArcScale,
            maxThicknessPx: 18f * fullArcScale,
            darkColor: Profile?.LaunchEffect?.FlashDarkColor ?? new Color(35, 10, 6),
            glowColor: Shot?.GlowTint ?? Profile?.LaunchEffect?.FlashColor ?? new Color(255, 185, 45),
            coreColor: Profile?.LaunchEffect?.FlashCoreColor ?? new Color(255, 250, 215),
            opacity: Math.Max(opacity, 0.55f)
        );
    }
}