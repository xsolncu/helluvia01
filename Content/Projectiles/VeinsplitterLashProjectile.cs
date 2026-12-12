#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles.Weapons;

public sealed class VeinsplitterLashProjectile : ModProjectile
{
    public override string Texture => $"Terraria/Images/Projectile_{ProjectileID.SwordWhip}";

    private const int CurveSamples = 40;
    private const int HistoryLength = 9;

    private WhipWeaponProfile? Profile =>
        WhipWeaponProfile.For((int)Projectile.ai[2])
        ?? WhipWeaponProfile.For(Main.player[Projectile.owner].HeldItem.type);

    private readonly List<Vector2> _whipPoints = new(24);
    private readonly Vector2[,] _historyCurves = new Vector2[HistoryLength, CurveSamples];
    private int _historyCount;
    private bool _initialized;
    private bool _tipSnapPlayed;

    public override void SetStaticDefaults() => ProjectileID.Sets.IsAWhip[Type] = true;

    public override void SetDefaults()
    {
        Projectile.DefaultToWhip();
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.WhipSettings.Segments = 22;
        Projectile.WhipSettings.RangeMultiplier = 1.45f;
        Projectile.width = 22;
        Projectile.height = 22;
        Projectile.friendly = true;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ownerHitCheck = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
    }

    public override void PostAI()
    {
        if (!_initialized)
        {
            _initialized = true;
            if (Profile is { } cfg)
            {
                Projectile.WhipSettings.Segments = Math.Max(6, cfg.Segments);
                Projectile.WhipSettings.RangeMultiplier = cfg.RangeMultiplier;
                if (cfg.DamageType != null)
                    Projectile.DamageType = cfg.DamageType;
            }
        }

        _whipPoints.Clear();
        Projectile.FillWhipControlPoints(Projectile, _whipPoints);
        if (_whipPoints.Count < 4)
            return;

        Player owner = Main.player[Projectile.owner];
        float progress = owner.itemAnimationMax > 0
            ? 1f - (owner.itemAnimation / (float)owner.itemAnimationMax)
            : 0.5f;

        Span<Vector2> current = stackalloc Vector2[CurveSamples];
        BuildWhipCurve(_whipPoints, current, progress, owner.direction);

        for (int h = HistoryLength - 1; h > 0; h--)
        {
            for (int p = 0; p < CurveSamples; p++)
                _historyCurves[h, p] = _historyCurves[h - 1, p];
        }
        for (int p = 0; p < CurveSamples; p++)
            _historyCurves[0, p] = current[p];

        _historyCount = Math.Min(HistoryLength, _historyCount + 1);

        Vector2 tipPos = current[^1];

        if (!Main.dedServ)
        {
            Lighting.AddLight(tipPos, Profile?.BladeLight ?? new Vector3(1.15f, 0.12f, 0.24f));

            if (Main.rand.NextBool(2))
            {
                Vector2 tangent = (current[^1] - current[^2]).SafeNormalize(Vector2.UnitX);
                ParticleSystem.Spawn(
                    ParticlePresets.CrimsonNeedle,
                    tipPos,
                    tangent * Main.rand.NextFloat(5f, 12f) + Main.rand.NextVector2Circular(2.5f, 2.5f),
                    scaleMult: Main.rand.NextFloat(1.1f, 1.65f),
                    lifetimeOverride: 16
                );
            }

            // Пик щелчка: звук разрыва воздуха, крупные багровые звёзды и фокус-варп
            if (!_tipSnapPlayed && progress >= 0.48f)
            {
                _tipSnapPlayed = true;
                SoundEngine.PlaySound(SoundID.Item153 with { Pitch = -0.25f, Volume = 0.9f }, tipPos);
                ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, tipPos, 10, 3.0f, 10.5f, 1.85f, 2.65f);
                ScreenPostProcessSystem.RequestFocusWarp(tipPos, strength: 0.55f, powerScale: 0.14f, maxRadius: 0.26f);

                // Вспышка пентаграммы и небольшой кровавый взрыв с КД 2 секунды (120 тиков)
                if (owner.TryGetModPlayer(out VeinsplitterPlayer vp) && vp.TryConsumeCrackExplosionCooldown(120))
                {
                    const float blastRadius = 74f;
                    EffectDrawing.SpawnWhipCrackPentagram(tipPos, radius: blastRadius * 0.85f, durationTicks: 14);
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.35f, Volume = 0.65f }, tipPos);

                    ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, tipPos, 14, 4f, 11f, 1.1f, 1.6f);
                    ParticleSystem.SpawnBurst(ParticlePresets.CrimsonStar, tipPos, 6, 1.5f, 5f, 2.0f, 2.8f);
                    ScreenPostProcessSystem.TriggerFisheye(tipPos, strength: 0.30f, radius: 0.50f, decay: 0.18f);

                    if (Projectile.owner == Main.myPlayer)
                    {
                        int blastDamage = Math.Max(1, (int)(Projectile.damage * 0.65f));
                        foreach (NPC npc in Main.ActiveNPCs)
                        {
                            if (npc.friendly || npc.dontTakeDamage || !npc.CanBeChasedBy(Projectile))
                                continue;

                            if (Vector2.DistanceSquared(npc.Center, tipPos) <= blastRadius * blastRadius)
                            {
                                int hitDir = npc.Center.X >= tipPos.X ? 1 : -1;
                                owner.ApplyDamageToNPC(npc, blastDamage, Projectile.knockBack * 0.7f, hitDir, crit: false);
                                vp.AttachTether(npc);
                            }
                        }
                    }
                }
            }
        }
    }
    public override bool PreAI()
    {
        if (!_initialized)
        {
            _initialized = true;
            if (Profile is { } cfg)
            {
                Projectile.WhipSettings.Segments = Math.Max(6, cfg.Segments);
                Projectile.WhipSettings.RangeMultiplier = cfg.RangeMultiplier;
                if (cfg.DamageType != null)
                    Projectile.DamageType = cfg.DamageType;
            }
        }
        return true;
    }
    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.TryGetModPlayer(out VeinsplitterPlayer vp))
            vp.AttachTether(target);

        if (!Main.dedServ)
        {
            ParticleSystem.SpawnBurst(ParticlePresets.CrimsonNeedle, target.Center, 12, 4.5f, 12f, 0.9f, 1.35f);
            ScreenPostProcessSystem.TriggerFisheye(target.Center, strength: 0.35f, radius: 0.65f, decay: 0.16f);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (_whipPoints.Count < 4)
            return false;

        Player owner = Main.player[Projectile.owner];
        float progress = owner.itemAnimationMax > 0
            ? 1f - (owner.itemAnimation / (float)owner.itemAnimationMax)
            : 0.5f;

        WhipWeaponProfile? cfg = Profile;
         Span<Vector2> smoothCurve = stackalloc Vector2[CurveSamples];
         BuildWhipCurve(_whipPoints, smoothCurve, progress, owner.direction);

        EffectDrawing.DrawSegmentedWhip(
            sb: Main.spriteBatch,
            currentCurve: smoothCurve,
            historyCurves: _historyCurves,
            historyCount: _historyCount,
            historyStride: CurveSamples,
            segmentTexturePath: cfg?.SegmentTexture,
            segmentGlowPath: cfg?.SegmentGlowTexture,
            frameCount: cfg?.SegmentFrameCount ?? 5,
            segmentScale: cfg?.SegmentScale ?? 1f,
            progress: progress,
            time: Main.GlobalTimeWrappedHourly,
            seed: Projectile.identity * 11.3f,
            maxRibbonWidthPx: cfg?.MaxRibbonWidthPx ?? 24f,
            darkColor: cfg?.RibbonDarkColor ?? new Color(10, 1, 4),
            primaryColor: cfg?.RibbonPrimaryColor ?? new Color(225, 18, 45),
            coreColor: cfg?.RibbonCoreColor ?? new Color(255, 195, 205),
            scrollSpeed: cfg?.RibbonScrollSpeed ?? 3.6f,
            turbulence: cfg?.RibbonTurbulence ?? 1.0f,
            drawArterialTendrils: cfg?.ArterialTendrils ?? true,
            drawLightningSpine: cfg?.LightningSpine ?? true,
            tipFlareScale: cfg?.TipFlareScale ?? 1.2f,
            flareInterval: cfg?.SegmentFlareInterval ?? 4,
            flareScale: cfg?.SegmentFlareScale ?? 0.65f,
            glowStyle: cfg?.BladeGlowStyle,
            swingTrail: cfg?.SwingTrail
        );

        return false;
    }

    private static void BuildWhipCurve(List<Vector2> controls, Span<Vector2> output, float progress, int direction)
 {
     int last = controls.Count - 1;
     for (int i = 0; i < output.Length; i++)
     {
         float t = (i / (float)(output.Length - 1)) * last;
         int idx = Math.Clamp((int)t, 0, last - 1);
         float localT = t - idx;

         Vector2 p0 = controls[Math.Max(0, idx - 1)];
         Vector2 p1 = controls[idx];
         Vector2 p2 = controls[Math.Min(last, idx + 1)];
         Vector2 p3 = controls[Math.Min(last, idx + 2)];

         output[i] = Vector2.CatmullRom(p0, p1, p2, p3, localT);
     }

     float waveFront = progress * 1.35f;
     float whipEnvelope = MathF.Sin(Math.Clamp(progress, 0.05f, 0.95f) * MathHelper.Pi);

     Vector2 prevBase = output[0];
     for (int i = 1; i < output.Length; i++)
     {
         Vector2 curBase = output[i];
         float u = i / (float)(output.Length - 1);
         Vector2 tangent = (curBase - prevBase).SafeNormalize(Vector2.UnitX);
         Vector2 normal = new(-tangent.Y, tangent.X);
         prevBase = curBase;

         float travelingWave = MathF.Sin((u - waveFront) * 10.5f) * (24f * u * whipEnvelope);
         float chainSag = MathF.Sin(u * MathHelper.Pi) * (14f * (1f - whipEnvelope * 0.65f));

         output[i] = curBase + normal * (travelingWave * direction) + Vector2.UnitY * chainSag;
     }
 }
}