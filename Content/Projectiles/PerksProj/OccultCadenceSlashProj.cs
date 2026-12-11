#nullable enable
using System;
using helluvia01.Content.Effects;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    /// <summary>
    /// Направленный оккультный серп-разрез с Motion Blur, звёздами на кромке и шлейфом CrimsonNeedle / AbyssAsh,
    /// выпускаемый к курсору при попадании в идеальный центр скилл-чека.
    /// </summary>
    public sealed class OccultCadenceSlashProj : ModProjectile
    {
        public override string Texture => LonginusCrimsonSpear.AssetPath;

        private const int LifetimeTicks = 26;
        private const float BaseArcRadius = 195f;
        private const float ArcGrowth = 70f;
        private const float HalfArcAngle = 1.12f;
        private const float PivotBackRatio = 0.76f;

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1800;
        }

        public override void SetDefaults()
        {
            Projectile.width = 72;
            Projectile.height = 72;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Generic;
            Projectile.penetrate = -1;
            Projectile.timeLeft = LifetimeTicks;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 10;
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            float age = LifetimeTicks - Projectile.timeLeft;
            float t = Math.Clamp(age / LifetimeTicks, 0f, 1f);
            float currentRadius = BaseArcRadius + ArcGrowth * t;

            Vector2 forward = Projectile.rotation.ToRotationVector2();
            Vector2 perp = forward.RotatedBy(MathHelper.PiOver2);
            float halfSpan = currentRadius * MathF.Sin(HalfArcAngle);

            Vector2 tipA = Projectile.Center - perp * halfSpan - forward * 18f;
            Vector2 tipB = Projectile.Center + perp * halfSpan - forward * 18f;
            float collisionPoint = 0f;

            return Collision.CheckAABBvLineCollision(
                targetHitbox.TopLeft(),
                targetHitbox.Size(),
                tipA,
                tipB,
                52f,
                ref collisionPoint
            );
        }

        public override void AI()
        {
            Projectile.rotation = Projectile.velocity.ToRotation();
            Projectile.velocity *= 1.035f;

            if (Main.dedServ)
                return;

            float age = LifetimeTicks - Projectile.timeLeft;
            float t = Math.Clamp(age / LifetimeTicks, 0f, 1f);
            float currentRadius = BaseArcRadius + ArcGrowth * t;
            Vector2 forward = Projectile.rotation.ToRotationVector2();
            Vector2 arcPivot = Projectile.Center - forward * (currentRadius * PivotBackRatio);

            // Выброс тех же багровых игл и пепла, что и во взрыве волны Cadence, вдоль всей изогнутой кромки
            int count = (int)MathHelper.Lerp(6, 3, t);
            for (int i = 0; i < count; i++)
            {
                float sampleAngle = Projectile.rotation + Main.rand.NextFloat(-HalfArcAngle * 0.95f, HalfArcAngle * 0.95f);
                Vector2 radialDir = sampleAngle.ToRotationVector2();
                Vector2 bladePoint = arcPivot + radialDir * currentRadius;

                Vector2 vel = radialDir * Main.rand.NextFloat(5f, 13f) * (1f - t * 0.45f)
                    - Projectile.velocity * Main.rand.NextFloat(0.08f, 0.22f);

                ParticleSystem.Spawn(
                    i % 3 == 0 ? ParticlePresets.AbyssAsh : ParticlePresets.CrimsonNeedle,
                    bladePoint,
                    vel,
                    scaleMult: MathHelper.Lerp(1.30f, 0.85f, t),
                    lifetimeOverride: 16
                );
            }

            Lighting.AddLight(Projectile.Center, new Vector3(1.45f, 0.18f, 0.36f) * (1f - t * 0.4f));
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            target.GetGlobalNPC<AbyssalResonanceGlobalNPC>().ApplyOrDetonate(target, damageDone, Projectile.owner);

            if (!Main.dedServ)
            {
                ParticleSystem.SpawnBurst(
                    ParticlePresets.CrimsonNeedle,
                    target.Center,
                    count: 10,
                    minSpeed: 6f,
                    maxSpeed: 16f,
                    minScale: 0.95f,
                    maxScale: 1.40f
                );

                ParticleSystem.SpawnBurst(
                    ParticlePresets.AbyssAsh,
                    target.Center,
                    count: 5,
                    minSpeed: 3f,
                    maxSpeed: 9f,
                    minScale: 1.0f,
                    maxScale: 1.35f
                );
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            return false;
        }

        /// <summary>
        /// Рисует изогнутый оккультный серп с Motion Blur и 3 пульсирующими крест-звёздами на кромке.
        /// </summary>
        public void DrawPostShaderSlash(Vector2 uiCenter, float zoomScale)
        {
            float age = LifetimeTicks - Projectile.timeLeft;
            float t = Math.Clamp(age / LifetimeTicks, 0f, 1f);
            float fade = MathF.Sin(t * MathF.PI);
            if (fade <= 0.01f)
                return;

            SpriteBatch sb = Main.spriteBatch;
            Texture2D diamond = EffectDrawing.SoftSharpDiamond;
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Vector2 origin = diamond.Size() * 0.5f;

            Color pitchBlack = new(5, 0, 2);
            Color deepCrimson = new(175, 10, 34);
            Color bloodCrimson = new(245, 22, 58);
            Color hotCore = Color.White;

            float dirAngle = Projectile.rotation;
            Vector2 forward = dirAngle.ToRotationVector2();
            Vector2 uiVelStep = Projectile.velocity * zoomScale;

            float arcRadius = (BaseArcRadius + ArcGrowth * t) * zoomScale;
            float time = Main.GlobalTimeWrappedHourly;

            // 1. MOTION BLUR: 5 призрачных слоёв позади лезвия вдоль вектора полёта
            const int blurSteps = 5;
            for (int b = blurSteps; b >= 1; b--)
            {
                float ratio = b / (float)blurSteps;
                Vector2 ghostCenter = uiCenter - uiVelStep * (b * 0.62f);
                float ghostRadius = arcRadius * (1f - ratio * 0.08f);
                float ghostAlpha = (1f - ratio) * 0.34f * fade;

                DrawCrescentPass(
                    sb, diamond, origin,
                    ghostCenter, dirAngle, forward,
                    ghostRadius, HalfArcAngle * (1f - ratio * 0.05f),
                    baseThickness: 38f * zoomScale * (1f + ratio * 0.35f),
                    outerColor: deepCrimson,
                    innerColor: pitchBlack,
                    edgeColor: bloodCrimson,
                    alpha: ghostAlpha,
                    drawEdge: b <= 2
                );
            }

            // 2. Мягкий фоновый ореол рассечения
            sb.Draw(
                bloom, uiCenter, null,
                EffectDrawing.Emission(bloodCrimson, 0.45f * fade),
                dirAngle, bloom.Size() * 0.5f,
                new Vector2((145f * zoomScale) / bloom.Width, (290f * zoomScale) / bloom.Height),
                SpriteEffects.None, 0f
            );

            // 3. Основной монолитный серп с чёрным телом и острой белой кромкой
            DrawCrescentPass(
                sb, diamond, origin,
                uiCenter, dirAngle, forward,
                arcRadius, HalfArcAngle,
                baseThickness: 40f * zoomScale,
                outerColor: bloodCrimson,
                innerColor: pitchBlack,
                edgeColor: hotCore,
                alpha: fade,
                drawEdge: true
            );

            // 4. ТРИ ПУЛЬСИРУЮЩИЕ КРЕСТ-ЗВЕЗДЫ НА РЕЖУЩЕЙ КРОМКЕ ЛЕЗВИЯ
            Vector2 mainPivot = uiCenter - forward * (arcRadius * PivotBackRatio);
            ReadOnlySpan<float> starOffsets = stackalloc float[] { -0.58f, 0f, 0.58f };

            for (int k = 0; k < starOffsets.Length; k++)
            {
                bool isCenterApex = k == 1;
                float bladeAngle = dirAngle + starOffsets[k];
                Vector2 bladeDir = bladeAngle.ToRotationVector2();

                float edgePush = (isCenterApex ? 11f : 7f) * zoomScale;
                Vector2 starPos = mainPivot + bladeDir * (arcRadius + edgePush);

                float pulseWave = 0.5f + 0.5f * MathF.Sin(time * 24f + k * 2.15f + age * 0.35f);
                float sizeMult = (isCenterApex ? 1.25f : 0.78f) * (0.78f + 0.42f * pulseWave);

                sb.Draw(
                    bloom, starPos, null,
                    EffectDrawing.Emission(bloodCrimson, (isCenterApex ? 0.65f : 0.45f) * fade),
                    0f, bloom.Size() * 0.5f,
                    (78f * zoomScale * sizeMult) / bloom.Width,
                    SpriteEffects.None, 0f
                );

                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: starPos,
                    forwardRotation: bladeAngle + MathF.Sin(time * 6f + k) * 0.12f,
                    progress: 0.46f,
                    maxLengthPx: 145f * zoomScale * sizeMult,
                    maxThicknessPx: 15f * zoomScale * sizeMult,
                    darkColor: pitchBlack,
                    glowColor: bloodCrimson,
                    coreColor: hotCore,
                    opacity: (isCenterApex ? 1.0f : 0.88f) * fade,
                    crossRatio: 0.85f
                );
            }
        }

        private static void DrawCrescentPass(
            SpriteBatch sb,
            Texture2D diamond,
            Vector2 origin,
            Vector2 centerPos,
            float dirAngle,
            Vector2 forward,
            float arcRadius,
            float halfArc,
            float baseThickness,
            Color outerColor,
            Color innerColor,
            Color edgeColor,
            float alpha,
            bool drawEdge)
        {
            const int segments = 36;
            Vector2 arcPivot = centerPos - forward * (arcRadius * PivotBackRatio);

            for (int i = 0; i < segments; i++)
            {
                float u0 = i / (float)segments;
                float u1 = (i + 1) / (float)segments;
                float uMid = (u0 + u1) * 0.5f;

                float taper = MathF.Pow(MathF.Sin(uMid * MathF.PI), 0.74f);
                if (taper <= 0.02f)
                    continue;

                float a0 = dirAngle + MathHelper.Lerp(-halfArc, halfArc, u0);
                float a1 = dirAngle + MathHelper.Lerp(-halfArc, halfArc, u1);

                Vector2 p0 = arcPivot + a0.ToRotationVector2() * arcRadius;
                Vector2 p1 = arcPivot + a1.ToRotationVector2() * arcRadius;
                Vector2 diff = p1 - p0;
                float segLen = diff.Length();
                if (segLen < 0.5f)
                    continue;

                float segRot = diff.ToRotation();
                Vector2 mid = (p0 + p1) * 0.5f;
                float thick = baseThickness * taper;

                sb.Draw(
                    diamond, mid, null,
                    EffectDrawing.Emission(outerColor, 0.90f * alpha),
                    segRot, origin,
                    new Vector2((segLen * 1.48f) / diamond.Width, (thick * 1.58f) / diamond.Height),
                    SpriteEffects.None, 0f
                );

                sb.Draw(
                    diamond, mid, null,
                    EffectDrawing.Surface(innerColor, 0.96f * alpha),
                    segRot, origin,
                    new Vector2((segLen * 1.40f) / diamond.Width, thick / diamond.Height),
                    SpriteEffects.None, 0f
                );

                if (drawEdge)
                {
                    Vector2 leadingEdge = mid + forward * (thick * 0.24f);
                    sb.Draw(
                        diamond, leadingEdge, null,
                        EffectDrawing.Emission(edgeColor, 0.95f * alpha),
                        segRot, origin,
                        new Vector2((segLen * 1.32f) / diamond.Width, (thick * 0.22f) / diamond.Height),
                        SpriteEffects.None, 0f
                    );
                }
            }
        }
    }
}