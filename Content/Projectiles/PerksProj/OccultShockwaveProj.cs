#nullable enable
using System;
using helluvia01.Content.Effects;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Particles;
using helluvia01.Content.Mechanics.Perks;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using helluvia01.Content.Projectiles;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class OccultShockwaveProj : ModProjectile
    {
        public override string Texture => LonginusCrimsonSpear.AssetPath;

        private const int BaseDurationTicks = 26;
        private const int EchoDurationTicks = 13;

        private bool IsMirrorEcho => Projectile.ai[0] >= 1f;
        private int StreakStacks => (int)Math.Clamp(Projectile.ai[1], 0f, GolgothasCadencePerk.MaxCrescendoStreak);
        private bool IsPerfectBeat => Projectile.ai[2] >= 1f;
        private int TotalDuration => IsMirrorEcho ? EchoDurationTicks : BaseDurationTicks;

        private float MaxRadius
        {
            get
            {
                float baseR = GolgothasCadencePerk.BaseShockwaveRadiusPx + StreakStacks * GolgothasCadencePerk.RadiusBonusPerStreakPx;
                return baseR * DiabolicalChaosGlobalProjectile.GetFriendlyScaleMultiplier(Projectile);
            }
        }

        private float CurrentRadius
        {
            get
            {
                int total = TotalDuration;
                float age = total - Projectile.timeLeft;
                float t = Math.Clamp(age / total, 0f, 1f);
                float eased = 1f - MathF.Pow(1f - t, IsMirrorEcho ? 1.9f : 2.4f);
                return MaxRadius * eased;
            }
        }

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3200;
        }

        public override void SetDefaults()
        {
            Projectile.width = 64;
            Projectile.height = 64;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Generic;
            Projectile.penetrate = -1;
            Projectile.timeLeft = BaseDurationTicks;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            float r = CurrentRadius;
            Vector2 closest = targetHitbox.ClosestPointInRect(Projectile.Center);
            return Vector2.DistanceSquared(Projectile.Center, closest) <= r * r;
        }

        public override void AI()
        {
            if (Projectile.localAI[0] == 0f)
            {
                Projectile.localAI[0] = 1f;
                if (IsMirrorEcho)
                    Projectile.timeLeft = EchoDurationTicks;
            }

            if (Main.dedServ)
                return;

            int total = TotalDuration;
            float age = total - Projectile.timeLeft;
            float t = Math.Clamp(age / total, 0f, 1f);
            float r = CurrentRadius;

            int count = (int)MathHelper.Lerp(18, 6, t);
            for (int i = 0; i < count; i++)
            {
                float ang = Main.rand.NextFloat(MathHelper.TwoPi);
                Vector2 dir = ang.ToRotationVector2();
                Vector2 pos = Projectile.Center + dir * r;
                Vector2 vel = dir * Main.rand.NextFloat(8f, 20f) * (1f - t * 0.6f);

                ParticleSystem.Spawn(
                    i % 3 == 0 ? ParticlePresets.AbyssAsh : ParticlePresets.CrimsonNeedle,
                    pos,
                    vel,
                    scaleMult: MathHelper.Lerp(1.35f, 0.85f, t),
                    lifetimeOverride: 16
                );
            }

            Lighting.AddLight(Projectile.Center, new Vector3(1.4f, 0.14f, 0.28f) * (1f - t));
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            // Накладываем или детонируем метку Abyssal Resonance
            target.GetGlobalNPC<AbyssalResonanceGlobalNPC>().ApplyOrDetonate(target, damageDone, Projectile.owner);

            // Гравитационный импульс к центру волны для обычных врагов при серии Крещендо
            if (StreakStacks > 0 && !target.boss && target.knockBackResist > 0f)
            {
                Vector2 pullDir = (Projectile.Center - target.Center).SafeNormalize(Vector2.Zero);
                float pullStrength = (4f + StreakStacks * 1.1f) * target.knockBackResist;
                target.velocity = Vector2.Lerp(target.velocity, pullDir * pullStrength, 0.55f);
            }
        }

        public override void OnKill(int timeLeft)
        {
            // Только первая волна (ai0 == 0) запускает зеркальное эхо Xaeph's Mirror при завершении
            if (IsMirrorEcho || Projectile.owner != Main.myPlayer)
                return;

            Player owner = Main.player[Projectile.owner];
            if (owner.active && !owner.dead && owner.TryGetModPlayer(out GolgothasCadencePlayer gp))
            {
                gp.TriggerMirrorEchoWave(Projectile.damage, Projectile.knockBack);
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            if (Main.dedServ)
                return false;

            int total = TotalDuration;
            float age = total - Projectile.timeLeft;
            float t = Math.Clamp(age / total, 0f, 1f);
            float fade = MathF.Pow(1f - t, 1.35f);
            float radius = CurrentRadius;

            Vector2 screenCenter = Projectile.Center - Main.screenPosition;
            Texture2D diamond = EffectDrawing.SoftSharpDiamond;
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Vector2 origin = diamond.Size() * 0.5f;

            Color pitchBlack = new(6, 0, 2);
            Color bloodCrimson = IsMirrorEcho ? new Color(255, 28, 95) : new Color(235, 18, 50);
            Color hotCore = IsPerfectBeat ? Color.White : new Color(255, 210, 225);

            // Основной фронт волны: чёрный оккультный обруч с багровой плазменной кромкой
            const int segments = 72;
            float ringThickness = MathHelper.Lerp(46f, 10f, t) * fade;
            float spin = age * 0.05f;

            for (int i = 0; i < segments; i++)
            {
                float a0 = spin + MathHelper.TwoPi * i / segments;
                float a1 = spin + MathHelper.TwoPi * (i + 1) / segments;

                float jag0 = MathF.Sin(i * 3f + age * 0.6f) * 14f * (1f - t);
                float jag1 = MathF.Sin((i + 1) * 3f + age * 0.6f) * 14f * (1f - t);

                Vector2 p0 = screenCenter + a0.ToRotationVector2() * (radius + jag0);
                Vector2 p1 = screenCenter + a1.ToRotationVector2() * (radius + jag1);
                Vector2 diff = p1 - p0;
                float segLen = diff.Length();
                if (segLen < 0.5f)
                    continue;

                float rot = diff.ToRotation();
                Vector2 mid = (p0 + p1) * 0.5f;

                // Внешнее багровое свечение
                Main.EntitySpriteDraw(
                    diamond, mid, null,
                    EffectDrawing.Emission(bloodCrimson, 0.92f * fade),
                    rot, origin,
                    new Vector2((segLen * 1.38f) / diamond.Width, (ringThickness * 1.65f) / diamond.Height),
                    SpriteEffects.None, 0f
                );

                // Чёрный оккультный разрез в центре кольца
                Main.EntitySpriteDraw(
                    diamond, mid, null,
                    EffectDrawing.Surface(pitchBlack, 0.98f * fade),
                    rot, origin,
                    new Vector2((segLen * 1.32f) / diamond.Width, ringThickness / diamond.Height),
                    SpriteEffects.None, 0f
                );

                // Острая бело-розовая нить ударного фронта
                Main.EntitySpriteDraw(
                    diamond, mid, null,
                    EffectDrawing.Emission(hotCore, 0.80f * fade),
                    rot, origin,
                    new Vector2((segLen * 1.25f) / diamond.Width, (ringThickness * 0.26f) / diamond.Height),
                    SpriteEffects.None, 0f
                );
            }

            // Мягкий световой ореол волны
            Main.EntitySpriteDraw(
                bloom, screenCenter, null,
                EffectDrawing.Emission(bloodCrimson, 0.38f * fade),
                0f, bloom.Size() * 0.5f, (radius * 2.1f) / bloom.Width,
                SpriteEffects.None, 0f
            );

            return false;
        }

        /// <summary>
        /// Рисует острую крест-звезду взрыва в пост-шейдерном слое поверх варпа и хроматической аберрации.
        /// </summary>
        public void DrawPostShaderFlare(Vector2 uiCenter)
        {
            int total = TotalDuration;
            float age = total - Projectile.timeLeft;
            float t = Math.Clamp(age / total, 0f, 1f);

            if (t >= 0.50f)
                return;

            float flareT = t / 0.50f;
            float scaleMult = (IsMirrorEcho ? 0.85f : 1.0f) * (IsPerfectBeat ? 1.25f : 1.0f);

            Color pitchBlack = new(6, 0, 2);
            Color bloodCrimson = IsMirrorEcho ? new Color(255, 28, 95) : new Color(235, 18, 50);
            Color hotCore = IsPerfectBeat ? Color.White : new Color(255, 220, 230);

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: uiCenter,
                forwardRotation: age * 0.045f,
                progress: flareT,
                maxLengthPx: MaxRadius * 1.45f * scaleMult,
                maxThicknessPx: 30f * scaleMult,
                darkColor: pitchBlack,
                glowColor: bloodCrimson,
                coreColor: hotCore,
                opacity: 0.96f,
                crossRatio: 0.62f
            );
        }
    }
}