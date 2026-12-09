#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class LonginusPhantomSpear : ModProjectile
{
    public override string Texture => LonginusCrimsonSpear.AssetPath;

    public const int TotalOrbitalSpears = 6;

    private int SlotIndex => (int)Projectile.ai[0];
    private bool IsLaunched => Projectile.ai[1] > 0.5f;

    private bool _detonated;

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.MeleeNoSpeed;
        Projectile.penetrate = 1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 180;
    }

    public override bool? CanDamage() => IsLaunched ? null : false;

    public void LaunchAt(Vector2 targetWorldPos, float speed)
    {
        Projectile.ai[1] = 1f;
        Projectile.tileCollide = true;
        Projectile.timeLeft = 140;
        Projectile.extraUpdates = 1;

        Vector2 spreadTarget = targetWorldPos + Main.rand.NextVector2Circular(48f, 48f);
        Vector2 dir = (spreadTarget - Projectile.Center).SafeNormalize(Vector2.UnitX);
        Projectile.velocity = dir * speed;
        Projectile.rotation = dir.ToRotation();
        Projectile.netUpdate = true;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        if (!IsLaunched)
        {
            Projectile.timeLeft = 2;

            float angle = Main.GlobalTimeWrappedHourly * 4.8f + SlotIndex * (MathHelper.TwoPi / TotalOrbitalSpears);
            Vector2 orbitOffset = new(MathF.Cos(angle) * 95f, MathF.Sin(angle) * 125f);
            Vector2 desiredPos = owner.MountedCenter + orbitOffset;

            Projectile.Center = Vector2.Lerp(Projectile.Center, desiredPos, 0.28f);
            Projectile.velocity = Vector2.Zero;

            if (Projectile.owner == Main.myPlayer)
                Projectile.rotation = (Main.MouseWorld - Projectile.Center).SafeNormalize(Vector2.UnitX).ToRotation();

            if (!Main.dedServ && Main.rand.NextBool(3))
            {
                Vector2 ashVel = new(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-2.6f, -0.8f));
                ParticleSystem.Spawn(
                    ParticlePresets.AbyssAsh,
                    Projectile.Center + Main.rand.NextVector2Circular(10f, 10f),
                    ashVel,
                    scaleMult: 0.75f,
                    lifetimeOverride: 22
                );
            }
        }
        else
        {
            Projectile.rotation = Projectile.velocity.ToRotation();

            if (!Main.dedServ)
            {
                Vector2 trailVel = -Projectile.velocity.SafeNormalize(Vector2.Zero) * Main.rand.NextFloat(2f, 5.5f)
                    + Main.rand.NextVector2Circular(1.2f, 1.2f);

                ParticleSystem.Spawn(
                    ParticlePresets.CrimsonNeedle,
                    Projectile.Center + Main.rand.NextVector2Circular(8f, 8f),
                    trailVel,
                    scaleMult: 0.9f,
                    lifetimeOverride: 15
                );
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        DetonatePhantomSpear(Projectile.Center);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        DetonatePhantomSpear(Projectile.Center);
        return true;
    }

    private void DetonatePhantomSpear(Vector2 pos)
    {
        if (_detonated || !IsLaunched)
            return;
        _detonated = true;

        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.35f, Volume = 0.55f }, pos);

        if (Projectile.owner == Main.myPlayer)
        {
            Vector2 skyOrigin = LonginusSpearHoldout.GetOffscreenSkyOrigin(pos.X, 120f);
            Projectile.NewProjectile(
                Projectile.GetSource_Death(),
                skyOrigin,
                (pos - skyOrigin).SafeNormalize(Vector2.UnitY),
                ModContent.ProjectileType<CrimsonDarkLightning>(),
                (int)(Projectile.damage * 0.85f),
                Projectile.knockBack * 0.5f,
                Projectile.owner,
                ai0: pos.X,
                ai1: pos.Y,
                ai2: 1.15f
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Projectile[Type].Value;
        Vector2 origin = tex.Size() * 0.5f;
        float drawRot = Projectile.rotation + MathHelper.PiOver4;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        float scale = 0.36f;

        Color darkCrimson = new(45, 4, 10);
        Color bloodCrimson = new(205, 16, 38);
        Color hotCore = new(255, 135, 150);

        if (!IsLaunched)
        {
            Texture2D beam = EffectDrawing.SoftSharpDiamond;
            Vector2 p1 = owner.MountedCenter - Main.screenPosition;
            Vector2 diff = screenPos - p1;
            float len = diff.Length();
            if (len > 4f)
            {
                float arcRot = diff.ToRotation();
                Vector2 mid = (p1 + screenPos) * 0.5f;
                float flicker = Main.rand.NextFloat(0.45f, 1.0f);

                Main.EntitySpriteDraw(
                    beam, mid, null,
                    EffectDrawing.Emission(bloodCrimson, 0.55f * flicker),
                    arcRot, beam.Size() * 0.5f,
                    new Vector2(len / beam.Width, 6f / beam.Height),
                    SpriteEffects.None, 0f
                );
            }
        }
        else
        {
            for (int i = 1; i <= 4; i++)
            {
                Vector2 trailPos = screenPos - Projectile.velocity * (i * 0.5f);
                Main.EntitySpriteDraw(
                    tex, trailPos, null,
                    EffectDrawing.Emission(bloodCrimson, 0.5f * (1f - i / 5f)),
                    drawRot, origin, scale * 1.08f, SpriteEffects.None, 0f
                );
            }
        }

        Main.EntitySpriteDraw(
            tex, screenPos, null,
            EffectDrawing.Surface(darkCrimson, 0.85f),
            drawRot, origin, scale * 1.14f, SpriteEffects.None, 0f
        );

        Main.EntitySpriteDraw(
            tex, screenPos, null,
            EffectDrawing.Emission(bloodCrimson, 0.92f),
            drawRot, origin, scale * 1.04f, SpriteEffects.None, 0f
        );

        Main.EntitySpriteDraw(
            tex, screenPos, null,
            EffectDrawing.Emission(hotCore, 0.65f),
            drawRot, origin, scale * 0.92f, SpriteEffects.None, 0f
        );

        return false;
    }
}