#nullable enable
using System;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Graphics;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics.Perks
{
    public sealed class FourfoldHeresyGlobalNPC : GlobalNPC
    {
        public override bool InstancePerEntity => true;

        private int _marks;
        private int _decayTicks;
        private int _detonationCooldown;
        private WeaponArchetype _lastArchetype;

        public override void ResetEffects(NPC npc)
        {
            if (_detonationCooldown > 0)
                _detonationCooldown--;

            if (_decayTicks > 0)
            {
                _decayTicks--;
                if (_decayTicks == 0)
                {
                    _marks = 0;
                    _lastArchetype = WeaponArchetype.None;
                }
            }
        }

        public override void PostAI(NPC npc)
        {
            if (_marks <= 0 || Main.dedServ)
                return;

            if (Main.GameUpdateCount % 7 == 0)
            {
                float baseAng = Main.GlobalTimeWrappedHourly * 4f;
                for (int i = 0; i < _marks; i++)
                {
                    float ang = baseAng + MathHelper.TwoPi * i / _marks;
                    Vector2 pos = npc.Center + ang.ToRotationVector2() * (Math.Max(npc.width, npc.height) * 0.45f + 10f);
                    ParticleSystem.Spawn(
                        ParticlePresets.CrimsonStar,
                        pos,
                        npc.velocity * 0.4f,
                        scaleMult: 0.72f,
                        lifetimeOverride: 9
                    );
                }
            }
        }

        public void ApplyConvergenceMark(NPC target, WeaponArchetype archetype, int hitDamage, int ownerPlayer)
        {
            if (target.friendly || target.CountsAsACritter || _detonationCooldown > 0)
                return;

            int add = (archetype != WeaponArchetype.None && _lastArchetype != WeaponArchetype.None && archetype != _lastArchetype)
                ? FourfoldHeresyPerk.MarksSwitchedArchetype
                : FourfoldHeresyPerk.MarksSameArchetype;

            if (archetype != WeaponArchetype.None)
                _lastArchetype = archetype;

            _marks += add;
            _decayTicks = FourfoldHeresyPerk.MarkDecayTicks;

            if (_marks >= FourfoldHeresyPerk.DetonationMarksRequired)
            {
                _marks = 0;
                _decayTicks = 0;
                _lastArchetype = WeaponArchetype.None;
                _detonationCooldown = FourfoldHeresyPerk.DetonationCooldownTicks;

                if (ownerPlayer == Main.myPlayer)
                {
                    int detDamage = Math.Max(1, (int)MathF.Round(hitDamage * FourfoldHeresyPerk.DetonationDamageRatio));
                    Projectile.NewProjectile(
                        Main.player[ownerPlayer].GetSource_Misc("helluvia01:FourfoldDetonation"),
                        target.Center,
                        Vector2.Zero,
                        ModContent.ProjectileType<FourfoldDetonationProj>(),
                        detDamage,
                        6f,
                        ownerPlayer
                    );
                }
            }
        }
    }

    public sealed class FourfoldDetonationProj : ModProjectile
    {
        public override string Texture => LonginusCrimsonSpear.AssetPath;

        private const int DurationTicks = 20;

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1000;
        }

        public override void SetDefaults()
        {
            Projectile.width = 48;
            Projectile.height = 48;
            Projectile.friendly = true;
            Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
            Projectile.penetrate = -1;
            Projectile.timeLeft = DurationTicks;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = -1;
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            float r = FourfoldHeresyPerk.DetonationRadiusPx;
            Vector2 closest = targetHitbox.ClosestPointInRect(Projectile.Center);
            return Vector2.DistanceSquared(Projectile.Center, closest) <= r * r;
        }

        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            // Детонация полностью игнорирует защиту цели
            modifiers.Defense *= 0f;
        }

        public override void AI()
        {
            if (Projectile.localAI[0] == 0f)
            {
                Projectile.localAI[0] = 1f;
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.25f, Volume = 0.72f }, Projectile.Center);
                    ParticleSystem.SpawnBurst(
                        ParticlePresets.CrimsonNeedle,
                        Projectile.Center,
                        count: 20,
                        minSpeed: 8f,
                        maxSpeed: 22f,
                        minScale: 1.0f,
                        maxScale: 1.45f
                    );
                    ParticleSystem.SpawnBurst(
                        ParticlePresets.AbyssAsh,
                        Projectile.Center,
                        count: 10,
                        minSpeed: 3f,
                        maxSpeed: 10f,
                        minScale: 1.05f,
                        maxScale: 1.45f
                    );

                    if (Projectile.owner == Main.myPlayer)
                    {
                        ScreenPostProcessSystem.RequestFocusWarp(
                            Projectile.Center,
                            strength: 0.45f,
                            powerScale: 0.14f,
                            maxRadius: 0.28f,
                            chroma: 0.25f
                        );
                    }
                }
            }
        }

        public override bool PreDraw(ref Color lightColor)
        {
            if (Main.dedServ)
                return false;

            float age = DurationTicks - Projectile.timeLeft;
            float t = Math.Clamp(age / DurationTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 2.4f);
            float fade = MathF.Pow(1f - t, 1.3f);

            Vector2 screenPos = Projectile.Center - Main.screenPosition;
            Texture2D bloom = EffectDrawing.SoftBloomCircle;
            Texture2D ring = EffectDrawing.SoftShockwaveRing;
            float maxDiam = FourfoldHeresyPerk.DetonationRadiusPx * 2f;

            Main.EntitySpriteDraw(
                bloom, screenPos, null,
                EffectDrawing.Emission(new Color(235, 22, 54), 0.50f * fade),
                0f, bloom.Size() * 0.5f, (maxDiam * ease) / bloom.Width,
                SpriteEffects.None, 0f
            );

            Main.EntitySpriteDraw(
                ring, screenPos, null,
                EffectDrawing.Emission(new Color(255, 70, 105), 0.90f * fade),
                0f, ring.Size() * 0.5f, (maxDiam * ease) / ring.Width,
                SpriteEffects.None, 0f
            );

            EffectDrawing.DrawSharpCrossFlare(
                screenPos: screenPos,
                forwardRotation: MathHelper.PiOver4 + age * 0.05f,
                progress: t,
                maxLengthPx: maxDiam * 1.35f,
                maxThicknessPx: 26f,
                darkColor: new Color(8, 0, 2),
                glowColor: new Color(235, 20, 52),
                coreColor: Color.White,
                opacity: fade,
                crossRatio: 0.90f
            );

            return false;
        }
    }
}