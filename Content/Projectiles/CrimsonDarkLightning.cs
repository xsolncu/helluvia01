#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class CrimsonDarkLightning : ModProjectile
{
    public override string Texture => LonginusCrimsonSpear.AssetPath;

    private const int StandardLifetimeTicks = 14;
    private const int FlashBlackLifetimeTicks = 7;

    private Vector2 StartPos => Projectile.Center;
    private Vector2 EndPos => new(Projectile.ai[0], Projectile.ai[1]);
    private bool IsBlackBolt => Projectile.ai[2] < 0f;
    private float ThicknessMult => Math.Abs(Projectile.ai[2]) > 0.01f ? Math.Abs(Projectile.ai[2]) : 1f;
    private int MaxLife => IsBlackBolt ? FlashBlackLifetimeTicks : StandardLifetimeTicks;

    private float _seed;
    private bool _chainedThisBolt;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3200;
    }

    public override void SetDefaults()
    {
        Projectile.width = 32;
        Projectile.height = 32;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.MeleeNoSpeed;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = StandardLifetimeTicks;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage() => Projectile.timeLeft >= MaxLife - 4 ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        float contact = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            StartPos,
            EndPos,
            34f * ThicknessMult,
            ref contact
        );
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.timeLeft = MaxLife;
            _seed = Main.rand.NextFloat(0f, 100f);

            // Вдоль сегментов молнии при её появлении:
            if (!Main.dedServ && Projectile.localAI[1] == 0f)
            {
                Vector2 startPos = Projectile.Center;
                Vector2 impactPos = new(Projectile.ai[0], Projectile.ai[1]);
                float thicknessScale = Projectile.ai[2] > 0f ? Projectile.ai[2] : 1f;

                // Искры вдоль канала разряда
                int trailSparks = Math.Clamp((int)(Vector2.Distance(startPos, impactPos) / 55f), 4, 24);
                for (int i = 0; i < trailSparks; i++)
                {
                    float t = Main.rand.NextFloat();
                    Vector2 pt = Vector2.Lerp(startPos, impactPos, t) + Main.rand.NextVector2Circular(18f * thicknessScale, 18f * thicknessScale);
                    Vector2 scatter = Main.rand.NextVector2Circular(4.5f, 4.5f);

                    ParticleSystem.Spawn(
                        ParticlePresets.CrimsonNeedle,
                        pt,
                        scatter,
                        scaleMult: 0.75f * thicknessScale,
                        lifetimeOverride: 16
                    );
                }

                // Вспышка в точке попадания молнии
                ParticleSystem.SpawnBurst(
                    ParticlePresets.CrimsonNeedle,
                    impactPos,
                    count: Math.Max(4, (int)(10 * thicknessScale)),
                    minSpeed: 3.5f,
                    maxSpeed: 8.5f
                );
                ParticleSystem.SpawnBurst(
                    ParticlePresets.CrimsonStar,
                    impactPos,
                    count: Math.Max(2, (int)(4 * thicknessScale)),
                    minSpeed: 1.5f,
                    maxSpeed: 4.5f
                );
            }
        }

        if (!Main.dedServ && !IsBlackBolt)
            Lighting.AddLight(EndPos, new Vector3(1.6f, 0.18f, 0.28f) * ThicknessMult);
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (_chainedThisBolt || IsBlackBolt || ThicknessMult < 0.85f || Projectile.owner != Main.myPlayer)
            return;

        _chainedThisBolt = true;
        int chainsLeft = 2;

        for (int i = 0; i < Main.maxNPCs && chainsLeft > 0; i++)
        {
            NPC other = Main.npc[i];
            if (!other.active || other.whoAmI == target.whoAmI || !other.CanBeChasedBy())
                continue;

            if (Vector2.DistanceSquared(target.Center, other.Center) <= 520f * 520f)
            {
                chainsLeft--;
                Projectile.NewProjectile(
                    Projectile.GetSource_OnHit(target),
                    target.Center,
                    (other.Center - target.Center).SafeNormalize(Vector2.UnitX),
                    Type,
                    (int)(Projectile.damage * 0.65f),
                    Projectile.knockBack * 0.4f,
                    Projectile.owner,
                    ai0: other.Center.X,
                    ai1: other.Center.Y,
                    ai2: 0.58f
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float progress = 1f - (Projectile.timeLeft / (float)MaxLife);

        // Вызов общего метода из EffectDrawing
        EffectDrawing.DrawCrimsonLightning(
            startWorldPos: StartPos,
            endWorldPos: EndPos,
            progress: progress,
            seed: _seed,
            intensity: ThicknessMult,
            blackMode: IsBlackBolt
        );

        if (!IsBlackBolt && progress < 0.78f)
        {
            float impactT = progress / 0.78f;
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: EndPos - Main.screenPosition,
                forwardRotation: 0f,
                progress: impactT,
                maxLengthPx: 145f * ThicknessMult,
                maxThicknessPx: 26f * ThicknessMult,
                darkColor: new Color(35, 3, 8),
                glowColor: new Color(210, 18, 40),
                coreColor: new Color(255, 220, 225),
                opacity: 0.95f,
                crossRatio: 0.65f
            );
        }

        return false;
    }
}