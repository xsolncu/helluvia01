#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class HemorrhagicRuptureProj : ModProjectile
    {
        public override string Texture => LonginusCrimsonSpear.AssetPath;

        private const int DurationTicks = 16;
        private int _healedThisBurst;

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.DrawScreenCheckFluff[Type] = 800;
        }

        public override void SetDefaults()
        {
            Projectile.width = 48;
            Projectile.height = 48;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Generic;
            Projectile.penetrate = -1;
            Projectile.timeLeft = DurationTicks;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            float r = HemorrhagicTempoPerk.RuptureRadiusPx;
            Vector2 closest = targetHitbox.ClosestPointInRect(Projectile.Center);
            return Vector2.DistanceSquared(Projectile.Center, closest) <= r * r;
        }

        public override void AI()
        {
            if (Projectile.localAI[0] == 0f)
            {
                Projectile.localAI[0] = 1f;
                if (!Main.dedServ)
                {
                    ParticleSystem.SpawnBurst(
                        ParticlePresets.CrimsonNeedle,
                        Projectile.Center,
                        count: 18,
                        minSpeed: 8f,
                        maxSpeed: 22f,
                        minScale: 1.0f,
                        maxScale: 1.45f
                    );

                    ParticleSystem.SpawnBurst(
                        ParticlePresets.AbyssAsh,
                        Projectile.Center,
                        count: 8,
                        minSpeed: 3f,
                        maxSpeed: 10f,
                        minScale: 1.05f,
                        maxScale: 1.40f
                    );
                }
            }
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (_healedThisBurst >= HemorrhagicTempoPerk.MaxHealPerRupture)
                return;

            Player owner = Main.player[Projectile.owner];
            if (owner.active && !owner.dead)
            {
                int heal = Math.Min(HemorrhagicTempoPerk.HealPerRuptureTarget, HemorrhagicTempoPerk.MaxHealPerRupture - _healedThisBurst);
                _healedThisBurst += heal;
                owner.Heal(heal);
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            if (Main.dedServ)
                return false;

            float age = DurationTicks - Projectile.timeLeft;
            float t = Math.Clamp(age / DurationTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 2.2f);
            float fade = MathF.Pow(1f - t, 1.3f);

            Vector2 screenPos = Projectile.Center - Main.screenPosition;
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            float diam = HemorrhagicTempoPerk.RuptureRadiusPx * 2f * ease;

            Main.EntitySpriteDraw(
                bloom, screenPos, null,
                EffectDrawing.Emission(new Color(220, 16, 44), 0.55f * fade),
                0f, bloom.Size() * 0.5f, diam / bloom.Width,
                SpriteEffects.None, 0f
            );

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: screenPos,
                forwardRotation: Projectile.whoAmI * 0.7f + age * 0.08f,
                progress: t,
                maxLengthPx: HemorrhagicTempoPerk.RuptureRadiusPx * 1.65f,
                maxThicknessPx: 22f,
                darkColor: new Color(12, 0, 3),
                glowColor: new Color(235, 20, 50),
                coreColor: new Color(255, 195, 210),
                opacity: 0.95f,
                crossRatio: 0.75f
            );

            return false;
        }
    }
}