#nullable enable
using System;
using helluvia01.Content.Graphics;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

public sealed class LonginusThrownSpear : ModProjectile
{
    public override string Texture => LonginusCrimsonSpear.AssetPath;

    private const int ImpaleTicks = 7;

    private int ChargeStage => (int)Projectile.ai[0];
    private float VisualScale => Projectile.ai[1] > 0f ? Projectile.ai[1] : 0.46f;

    private bool _impaled;
    private int _impaleTimer;
    private int _impaledNpcIndex = -1;
    private Vector2 _impaledOffset;
    private Vector2 _impaleAnchorPos;
    private bool _detonated;

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.MeleeNoSpeed;
        Projectile.penetrate = -1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 20;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = 180;
        Projectile.extraUpdates = 1;
    }

    public override bool? CanDamage() => _impaled ? false : null;

    public override void AI()
    {
        if (!_impaled)
        {
            Projectile.rotation = Projectile.velocity.ToRotation();

        
            if (!Main.dedServ)
            {
                int stage = (int)Projectile.ai[0];
                Vector2 flightDir = Projectile.velocity.SafeNormalize(Vector2.UnitX);
                Vector2 backVel = -flightDir * Main.rand.NextFloat(2.5f, 7.5f) + Main.rand.NextVector2Circular(1.8f, 1.8f);
                Vector2 spawnPos = Projectile.Center + Main.rand.NextVector2Circular(12f, 12f);

                ParticleSystem.Spawn(
                    ParticlePresets.CrimsonNeedle,
                    spawnPos,
                    backVel,
                    scaleMult: 0.8f + stage * 0.22f,
                    lifetimeOverride: 18
                );

                if (stage >= 2 && Main.rand.NextBool(2))
                {
                    ParticleSystem.Spawn(
                        ParticlePresets.AbyssAsh,
                        spawnPos,
                        backVel * 0.55f + new Vector2(0f, -1.2f),
                        scaleMult: 0.85f + stage * 0.2f
                    );
                }

            Lighting.AddLight(Projectile.Center, new Vector3(1.1f, 0.1f, 0.2f) * (0.6f + 0.3f * ChargeStage));
            }
            return;
        }

        _impaleTimer++;
        Projectile.velocity = Vector2.Zero;

        if (_impaledNpcIndex >= 0 && _impaledNpcIndex < Main.maxNPCs && Main.npc[_impaledNpcIndex].active)
            _impaleAnchorPos = Main.npc[_impaledNpcIndex].Center + _impaledOffset;

        float t = Math.Clamp(_impaleTimer / (float)ImpaleTicks, 0f, 1f);
        Vector2 dir = Projectile.rotation.ToRotationVector2();

        Projectile.Center = _impaleAnchorPos - dir * MathHelper.Lerp(26f, -14f, t * t);

        // 1-я стадия — без варпа; 2-я — слабый шлейф (0.28f); 3-я — полный варп (1.0f)
        if (ChargeStage == 2)
        {
            ScreenPostProcessSystem.RequestFocusWarp(
                worldCenter: Projectile.Center,
                strength: 0.28f,
                powerScale: 0.15f,
                maxRadius: 0.34f,
                chroma: 0f,
                rise: 0.25f,
                fall: 0.14f
            );
        }
        else if (ChargeStage >= 3)
        {
            ScreenPostProcessSystem.ConfigureCoreSingularityWarp(threshold: 0.85f, powerScale: 0.65f, maxRadius: 0.167f);
            ScreenPostProcessSystem.RequestWorldSpaceWarp(
                worldCenter: Projectile.Center,
                strength: 1.0f,
                powerScale: 0.30f,
                maxRadius: 1.32f,
                chroma: 0f,
                rise: 0.48f,
                fall: 0.035f
            );
        }

        if (!Main.dedServ)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector2 sparkPos = _impaleAnchorPos + Main.rand.NextVector2CircularEdge(55f * (1f - t * 0.6f), 55f * (1f - t * 0.6f));
                Dust pull = Dust.NewDustPerfect(
                    sparkPos,
                    DustID.LifeDrain,
                    (_impaleAnchorPos - sparkPos) * 0.22f,
                    Alpha: 15,
                    Scale: 1.4f
                );
                pull.noGravity = true;
            }
        }

        if (_impaleTimer >= ImpaleTicks)
        {
            TriggerCataclysm(_impaleAnchorPos);
            Projectile.Kill();
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (_impaled)
            return;
        if (!Main.dedServ)
        {
            int stage = (int)Projectile.ai[0];
            ParticleSystem.SpawnBurst(
                ParticlePresets.CrimsonNeedle,
                Projectile.Center,
                count: 10 + stage * 6,
                minSpeed: 4f,
                maxSpeed: 10f + stage * 2f
            );
            ParticleSystem.SpawnBurst(
                ParticlePresets.CrimsonStar,
                Projectile.Center,
                count: 3 + stage * 2,
                minSpeed: 2f,
                maxSpeed: 6f
            );
        }

        BeginImpale(Projectile.Center, target.whoAmI, Projectile.Center - target.Center);
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (!_impaled)
        {
            Vector2 hitPoint = Projectile.Center + oldVelocity.SafeNormalize(Vector2.Zero) * 14f;
            BeginImpale(hitPoint, -1, Vector2.Zero);
        }
        return false;
    }

    private void BeginImpale(Vector2 anchorPos, int npcIndex, Vector2 npcOffset)
    {
        _impaled = true;
         if (npcIndex == -1 && ChargeStage >= 2 && !Main.dedServ)
             ScreenPostProcessSystem.AddScorchCrack(anchorPos, 0.85f + 0.25f * ChargeStage, 260);
        _impaleTimer = 0;
        _impaleAnchorPos = anchorPos;
        _impaledNpcIndex = npcIndex;
        _impaledOffset = npcOffset;
        Projectile.tileCollide = false;
        Projectile.extraUpdates = 0;
        Projectile.timeLeft = ImpaleTicks + 2;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.55f, Volume = 0.95f }, anchorPos);
            SoundEngine.PlaySound(SoundID.DD2_WitherBeastCrystalImpact with { Pitch = -0.2f, Volume = 0.9f }, anchorPos);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (!Main.dedServ)
        {
            int stage = (int)Projectile.ai[0];
            ParticleSystem.SpawnBurst(
                ParticlePresets.CrimsonNeedle,
                Projectile.Center,
                count: 10 + stage * 6,
                minSpeed: 4f,
                maxSpeed: 10f + stage * 2f
            );
            ParticleSystem.SpawnBurst(
                ParticlePresets.CrimsonStar,
                Projectile.Center,
                count: 3 + stage * 2,
                minSpeed: 2f,
                maxSpeed: 6f
            );
        }
        if (!_detonated)
            TriggerCataclysm(_impaled ? _impaleAnchorPos : Projectile.Center);
    }

    private void TriggerCataclysm(Vector2 impactPos)
    {
        if (_detonated)
            return;
        _detonated = true;

        if (Projectile.owner == Main.myPlayer)
        {
            Projectile.NewProjectile(
                Projectile.GetSource_Death(),
                impactPos,
                Vector2.Zero,
                ModContent.ProjectileType<LonginusCataclysmExplosion>(),
                Projectile.damage,
                Projectile.knockBack * 1.5f,
                Projectile.owner,
                ai0: ChargeStage
            );
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Texture2D tex = TextureAssets.Projectile[Type].Value;
        Vector2 origin = tex.Size() * 0.5f;
        float drawRot = Projectile.rotation + MathHelper.PiOver4;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;

        if (!_impaled)
        {
            for (int i = 1; i <= 5; i++)
            {
                Vector2 trailPos = screenPos - Projectile.velocity * (i * 0.55f);
                float alpha = 0.55f * (1f - i / 6f);
                Main.EntitySpriteDraw(
                    tex, trailPos, null,
                    EffectDrawing.Emission(new Color(195, 16, 36), alpha),
                    drawRot, origin, VisualScale * (1.05f + 0.08f * ChargeStage),
                    SpriteEffects.None, 0f
                );
            }

            Main.EntitySpriteDraw(tex, screenPos, null, Color.White, drawRot, origin, VisualScale, SpriteEffects.None, 0f);
            return false;
        }

        float t = Math.Clamp(_impaleTimer / (float)ImpaleTicks, 0f, 1f);
        Vector2 shake = Main.rand.NextVector2Circular(3.5f, 3.5f);
        Vector2 shrinkScale = new(VisualScale * (1f - t * 0.55f), VisualScale * (1f + t * 0.25f));

        Main.EntitySpriteDraw(
            tex, screenPos + shake, null,
            EffectDrawing.Emission(new Color(220, 18, 40), 0.95f),
            drawRot, origin, shrinkScale * 1.12f, SpriteEffects.None, 0f
        );
        Main.EntitySpriteDraw(
            tex, screenPos + shake, null,
            Color.White,
            drawRot, origin, shrinkScale, SpriteEffects.None, 0f
        );

        Vector2 anchorScreen = _impaleAnchorPos - Main.screenPosition;
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: anchorScreen,
            forwardRotation: Projectile.rotation,
            progress: t * 0.7f,
            maxLengthPx: 260f + 90f * ChargeStage,
            maxThicknessPx: 22f,
            darkColor: new Color(20, 2, 6),
            glowColor: new Color(215, 16, 38),
            coreColor: new Color(255, 230, 235),
            opacity: 1.0f,
            crossRatio: 0.45f
        );

        return false;
    }
}