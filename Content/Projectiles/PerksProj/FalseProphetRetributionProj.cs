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
    public sealed class FalseProphetRetributionProj : ModProjectile
    {
        public override string Texture => LonginusCrimsonSpear.AssetPath;

        private bool _appliedBossStrike;

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;
        }

        public override void SetDefaults()
        {
            Projectile.width = 64;
            Projectile.height = 64;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Generic;
            Projectile.penetrate = -1;
            Projectile.timeLeft = FalseProphetsGospelPerk.ExplosionVisualDurationTicks;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            float r = FalseProphetsGospelPerk.ExplosionRadiusPx;
            Vector2 closest = targetHitbox.ClosestPointInRect(Projectile.Center);
            return Vector2.DistanceSquared(Projectile.Center, closest) <= r * r;
        }

        public override void AI()
        {
            if (!_appliedBossStrike)
            {
                _appliedBossStrike = true;
                TriggerInitialVisualsAndBossStrike();
            }

            if (!Main.dedServ)
            {
                float age = FalseProphetsGospelPerk.ExplosionVisualDurationTicks - Projectile.timeLeft;
                float t = Math.Clamp(age / FalseProphetsGospelPerk.ExplosionVisualDurationTicks, 0f, 1f);
                Lighting.AddLight(Projectile.Center, new Vector3(1.8f, 0.22f, 0.42f) * (1f - t));
            }
        }

        private void TriggerInitialVisualsAndBossStrike()
        {
            int bossIdx = (int)Projectile.ai[0];
            int bossBonusDamage = (int)Projectile.ai[1];

            // Наносим прямой урон боссу (урон снаряда * 9)
            if (Projectile.owner == Main.myPlayer && bossBonusDamage > 0)
            {
                NPC? targetBoss = FindTargetBoss(bossIdx);
                if (targetBoss != null && targetBoss.active && !targetBoss.dontTakeDamage)
                {
                    targetBoss.SimpleStrikeNPC(bossBonusDamage, 0, crit: true, noPlayerInteraction: false);

                    if (!Main.dedServ)
                    {
                        ParticleSystem.SpawnBurst(
                            ParticlePresets.CrimsonNeedle,
                            targetBoss.Center,
                            count: 22,
                            minSpeed: 8f,
                            maxSpeed: 24f,
                            minScale: 1.15f,
                            maxScale: 1.65f
                        );
                    }
                }
            }

            if (!Main.dedServ)
            {
                ParticleSystem.SpawnBurst(
                    ParticlePresets.CrimsonNeedle,
                    Projectile.Center,
                    count: 34,
                    minSpeed: 10f,
                    maxSpeed: 30f,
                    minScale: 1.1f,
                    maxScale: 1.7f
                );

                ParticleSystem.SpawnBurst(
                    ParticlePresets.AbyssAsh,
                    Projectile.Center,
                    count: 16,
                    minSpeed: 4f,
                    maxSpeed: 14f,
                    minScale: 1.15f,
                    maxScale: 1.65f
                );
            }
        }

        private NPC? FindTargetBoss(int preferredBossIndex)
        {
            if (preferredBossIndex >= 0 && preferredBossIndex < Main.maxNPCs)
            {
                NPC candidate = Main.npc[preferredBossIndex];
                if (candidate.active && candidate.boss)
                    return candidate;
            }

            NPC? nearest = null;
            float bestDistSq = FalseProphetsGospelPerk.FallbackBossSearchRadiusPx * FalseProphetsGospelPerk.FallbackBossSearchRadiusPx;

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC npc = Main.npc[i];
                if (!npc.active || !npc.boss)
                    continue;

                float dSq = Vector2.DistanceSquared(Projectile.Center, npc.Center);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    nearest = npc;
                }
            }

            return nearest;
        }

        public override bool PreDraw(ref Color lightColor)
        {
            if (Main.dedServ)
                return false;

            int duration = FalseProphetsGospelPerk.ExplosionVisualDurationTicks;
            float age = duration - Projectile.timeLeft;
            float t = Math.Clamp(age / duration, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 2.6f);
            float fade = MathF.Pow(1f - t, 1.35f);
            if (fade <= 0.01f)
                return false;

            Vector2 screenPos = Projectile.Center - Main.screenPosition;
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            float maxDiam = FalseProphetsGospelPerk.ExplosionRadiusPx * 2f;

            Color pitchBlack = new(8, 0, 2);
            Color deepCrimson = new(165, 10, 32);
            Color bloodCrimson = new(245, 22, 56);
            Color hotCore = Color.White;

            // 1. Вспышка багрового пламени в эпицентре
            Main.EntitySpriteDraw(
                bloom, screenPos, null,
                EffectDrawing.Emission(bloodCrimson, 0.58f * fade),
                0f, bloom.Size() * 0.5f, (maxDiam * ease) / bloom.Width,
                SpriteEffects.None, 0f
            );

            // 2. Двойная ударная волна (чёрная подложка + горящий багровый фронт)
            float ringDiam = maxDiam * ease;
            Main.EntitySpriteDraw(
                ring, screenPos, null,
                EffectDrawing.Surface(pitchBlack, 0.85f * fade),
                0f, ring.Size() * 0.5f, (ringDiam * 1.03f) / ring.Width,
                SpriteEffects.None, 0f
            );
            Main.EntitySpriteDraw(
                ring, screenPos, null,
                EffectDrawing.Emission(bloodCrimson, 0.95f * fade),
                0f, ring.Size() * 0.5f, ringDiam / ring.Width,
                SpriteEffects.None, 0f
            );

            // 3. Оккультная печать и крест-звезда возмездия
            EffectDrawing.DrawDemonicHexSeal(
                Main.spriteBatch,
                screenPos,
                radiusPx: FalseProphetsGospelPerk.ExplosionRadiusPx * 0.62f * ease,
                rotation: age * 0.045f,
                intensity: fade * 0.95f,
                primaryColor: deepCrimson,
                accentColor: bloodCrimson,
                blackOuterRing: true,
                includePentagram: true
            );

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: screenPos,
                forwardRotation: MathHelper.PiOver4 + age * 0.02f,
                progress: t * 0.85f,
                maxLengthPx: maxDiam * 1.35f,
                maxThicknessPx: 44f,
                darkColor: pitchBlack,
                glowColor: bloodCrimson,
                coreColor: hotCore,
                opacity: fade,
                crossRatio: 0.92f
            );

            return false;
        }
    }
}