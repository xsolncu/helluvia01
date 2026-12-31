#nullable enable
using System;
using helluvia01.Content.Mechanics.CombatDummy;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// Тренировочный враждебный прожектайл Helluvia Dummy для тестирования защитных аксессуаров
/// (GlassHeart, NocturnalSilk graze, парирования, щитов и i-frames).
/// Трёхслойный обсидианово-багровый визуал через EffectDrawing и ParticleSystem.
/// </summary>
public sealed class HelluviaDummyBolt : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private static readonly Color VoidShadow = new(8, 2, 6);
    private static readonly Color CrimsonGlow = new(238, 24, 56);
    private static readonly Color CoreIvory = new(255, 232, 198);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 540;

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 240;
    }

    public override void AI()
    {
        if (HelluviaDummySettings.IsAnyBossAlive())
        {
            Projectile.Kill();
            return;
        }

        if (Projectile.velocity.LengthSquared() > 0.16f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.95f, 0.16f, 0.28f));
            if (Projectile.timeLeft % 3 == 0)
            {
                ParticleSystem.Spawn(
                    EffectDrawing.BrimstoneFlameEmberParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(4f, 4f),
                    -Projectile.velocity * 0.16f + Main.rand.NextVector2Circular(1.4f, 1.4f),
                    scaleMult: Main.rand.NextFloat(0.45f, 0.85f),
                    lifetimeOverride: 11);
            }
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item10 with { Pitch = -0.35f, Volume = 0.45f }, Projectile.Center);
        EffectDrawing.SpawnParallaxNeedleWave(
            Projectile.Center,
            count: 8,
            minSpeed: 5f,
            maxSpeed: 16f,
            glowColor: CrimsonGlow,
            coreColor: CoreIvory,
            drag: 0.89f,
            minLife: 6,
            maxLife: 12,
            lengthScale: 0.82f);
        ParticleSystem.SpawnBurst(EffectDrawing.BrimstoneFlameEmberParticle, Projectile.Center, 5, 2f, 8f, 0.55f, 1.0f);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float fade = MathHelper.Clamp(Projectile.timeLeft / 12f, 0f, 1f);

        if (_trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                sb,
                headWorld: Projectile.Center,
                trailWorld: _trail.AsSpan(0, _trailCount),
                maxWidthPx: 14f,
                darkOutlineColor: VoidShadow,
                primaryGlowColor: CrimsonGlow,
                coreGlowColor: CoreIvory,
                opacity: 0.90f * fade,
                darkAlpha: 0.72f);
        }

        Vector2 screenPos = Projectile.Center - Main.screenPosition;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D star = EffectDrawing.PointedStarRay;

        sb.Draw(bloom, screenPos, null, EffectDrawing.Emission(CrimsonGlow, 0.48f * fade),
            0f, bloom.Size() * 0.5f, 34f / bloom.Width, SpriteEffects.None, 0f);

        Vector2 dOrig = diamond.Size() * 0.5f;
        sb.Draw(diamond, screenPos, null, EffectDrawing.Surface(VoidShadow, 0.95f * fade),
            Projectile.rotation, dOrig, new Vector2(34f / diamond.Width, 12.5f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, screenPos, null, EffectDrawing.Emission(CrimsonGlow, 0.96f * fade),
            Projectile.rotation, dOrig, new Vector2(28f / diamond.Width, 8.2f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, screenPos, null, EffectDrawing.Emission(CoreIvory, 0.98f * fade),
            Projectile.rotation, dOrig, new Vector2(18f / diamond.Width, 3.6f / diamond.Height), SpriteEffects.None, 0f);

        float glintRot = Projectile.rotation + MathHelper.PiOver4;
        Vector2 sOrig = star.Size() * 0.5f;
        sb.Draw(star, screenPos, null, EffectDrawing.Emission(CoreIvory, 0.72f * fade),
            glintRot, sOrig, new Vector2(18f / star.Width, 2.2f / star.Height), SpriteEffects.None, 0f);
        sb.Draw(star, screenPos, null, EffectDrawing.Emission(CoreIvory, 0.72f * fade),
            glintRot + MathHelper.PiOver2, sOrig, new Vector2(18f / star.Width, 2.2f / star.Height), SpriteEffects.None, 0f);

        return false;
    }
}
