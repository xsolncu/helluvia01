using System;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using static helluvia01.Content.Mechanics.MeleeStroke;
using helluvia01.Content.Items;
using helluvia01.Content.Graphics;

namespace helluvia01.Content.Projectiles;

public class BladeSwing : MeleeSwingProjectile, ITrailProjectile
{
    private float launchFlashProgress; // 0 = не активна, > 0 до 1 = идёт анимация
    private Vector2 launchFlashPos;    // Мировая точка, где родился Crescent
    private float launchFlashRot;      // Угол вылета Crescent
    private float tipSparkFlash;

    // Preserve the registered projectile ID used by existing content and scenarios.
    public override string Name => "SakuraSwing";

    private Vector2[] tipHistory;
    private int tipCount;
    private float tipOpacity;

    private float launchFlash;
    private TrailSettings? ActiveTrail => Move.TipTrail ?? Profile.TipTrail;
    public TrailSettings TrailSettings => tipCount >= 2 && ActiveTrail is { } trail
    ? trail with { Opacity = (trail.Opacity ?? 1f) * tipOpacity } : default;
public ReadOnlyMemory<Vector2>? TrailPoints => tipHistory.AsMemory(0, tipCount);


    private void UpdateTipTrail(in TrailSettings trail)
    {
        if (!Cutting)
        {
            tipOpacity = 1f - MathHelper.Clamp((Progress - Move.End) / .16f, 0f, 1f);
            if (tipOpacity == 0f) tipCount = 0;
            return;
        }

        tipOpacity = 1f;
        tipHistory ??= new Vector2[48];
        float start = Math.Max(PreviousProgress, Move.Start);
        float end = Math.Min(Progress, Move.End);
        float startAngle = AngleAt(start);
        Vector2 startTip = HandAt(startAngle) + startAngle.ToRotationVector2() * EdgeLength;
        if (tipCount == 0 || Vector2.DistanceSquared(tipHistory[0], startTip) > trail.MaxLength * trail.MaxLength)
        {
            tipHistory[0] = startTip;
            tipCount = 1;
        }

        // Subsample a fast cut so a short animation still produces a curved ribbon.
        int steps = Math.Clamp((int)MathF.Ceiling(MathF.Abs(AngleAt(end) - startAngle) / .12f), 1, tipHistory.Length - 1);
        int keep = Math.Min(tipCount, tipHistory.Length - steps);
        Array.Copy(tipHistory, 0, tipHistory, steps, keep);
        for (int i = 0; i < steps; i++)
        {
            float angle = AngleAt(MathHelper.Lerp(end, start, i / (float)steps));
            tipHistory[i] = HandAt(angle) + angle.ToRotationVector2() * EdgeLength;
        }
        tipCount = keep + steps;
    }

    protected override void UpdateEffects()
    {
        if (ActiveTrail is { } trail)
            UpdateTipTrail(trail);

        if (launchFlash > 0f)
            launchFlash = MathHelper.Clamp(launchFlash - 0.08f, 0f, 1f);

        using var style = BladeParticles.Use(Profile.Particles);
        if (Cutting && Profile.Particles != null)
            EmitSlash();

        if (!Main.dedServ && Cutting)
        {
            if (Profile.SwingDust is { } dustCfg)
                EmitSwingDust(dustCfg);

            if (Projectile.owner == Main.myPlayer && Profile.HeavySwing is { SwingDistortion.IsEmpty: false } heavySwing)
                heavySwing.SwingDistortion.SubmitTo(Projectile.Center + Projectile.rotation.ToRotationVector2() * (EdgeLength * 0.65f));
        }

        float light = Casting ? ChargeIntensity() : TrailIntensity(Progress, 0f);
        if (Profile.BladeLight is Vector3 color)
            Lighting.AddLight(Projectile.Center + Projectile.rotation.ToRotationVector2() * EdgeLength * .82f,
                color * light);

        if (tipSparkFlash > 0f)
            tipSparkFlash = MathHelper.Clamp(tipSparkFlash - 0.08f, 0f, 1f);

        if (launchFlashProgress > 0f)
        {
            int duration = Math.Max(4, Profile.LaunchEffect?.FlashDuration ?? 16);
            launchFlashProgress += 1f / duration;
            if (launchFlashProgress >= 1f)
                launchFlashProgress = 0f;
        }
    }

    private void EmitSwingDust(SwingDustProfile cfg)
    {
        Vector2 blade = Projectile.rotation.ToRotationVector2();
        Vector2 swingDir = new Vector2(-blade.Y, blade.X) * Math.Sign(AngleAt(Move.End) - AngleAt(Move.Start));

        for (int i = 0; i < cfg.CountPerTick; i++)
        {
            float dist = EdgeLength * Main.rand.NextFloat(cfg.MinBladeRatio, cfg.MaxBladeRatio);
            Vector2 pos = Projectile.Center + blade * dist;
            Vector2 vel = swingDir * Main.rand.NextFloat(cfg.TangentialSpeed * 0.65f, cfg.TangentialSpeed * 1.35f)
                + blade * Main.rand.NextFloat(0.6f, 2.0f);

            bool useSecondary = cfg.SecondaryDustType.HasValue && i == 0;
            int type = useSecondary ? cfg.SecondaryDustType.Value : cfg.PrimaryDustType;

            Dust d = Dust.NewDustPerfect(pos, type, vel, Alpha: 80, Scale: cfg.Scale * Main.rand.NextFloat(0.85f, 1.2f));
            d.noGravity = useSecondary ? cfg.SecondaryNoGravity : cfg.PrimaryNoGravity;
        }
    }

    private static float Ease(float t) => MathHelper.SmoothStep(0f, 1f, Math.Clamp(t, 0f, 1f));

    private void EmitSlash()
    {
        const int groups = 10;
        int perGroup = Math.Clamp(Move.ParticleCount ?? Profile.Particles.SlashCount ?? 1, 0, 60);
        int total = Move.ParticleCount.HasValue ? perGroup * groups :
            Math.Clamp(Profile.Particles.SwingCount ?? perGroup * groups, 0, groups * 60);
        float start = Math.Clamp((PreviousProgress - Move.Start) / (Move.End - Move.Start), 0f, 1f);
        float end = Math.Clamp((Progress - Move.Start) / (Move.End - Move.Start), 0f, 1f);
        for (int i = (int)(start * groups); i < (int)(end * groups); i++)
        {
            int count = (i + 1) * total / groups - i * total / groups;
            if (count == 0) continue;
            float t = Move.Start + (Move.End - Move.Start) * (i + .5f) / groups;
            float angle = AngleAt(t);
            Vector2 blade = angle.ToRotationVector2();
            Vector2 tangent = new Vector2(-blade.Y, blade.X) * Math.Sign(AngleAt(Move.End) - AngleAt(Move.Start));
            Vector2 position = HandAt(angle) + blade * (EdgeLength * Main.rand.NextFloat(.56f, 1f));
            BladeParticles.Slash(position, tangent, count);
        }
    }

    protected override void OnAction()
    {
        if (Profile.Crescent is not { } shot) return;

        Vector2 aim = AimAngle.ToRotationVector2();
        Vector2 tip = HandAt(AimAngle) + aim * EdgeLength;

        Vector2 origin = Owner.MountedCenter;
        Vector2 halfBox = new(10f);
        if (Collision.CanHitLine(origin, 1, 1, tip - halfBox, 20, 20) &&
            !Collision.SolidCollision(tip - halfBox, 20, 20))
            origin = tip;

        if (Projectile.owner == Main.myPlayer)
        {
            Projectile.NewProjectile(Projectile.GetSource_FromThis(), origin, aim * (shot.Speed ?? 12f),
                ModContent.ProjectileType<BladeCrescent>(), (int)MathF.Round(Projectile.damage * (shot.DamageMultiplier ?? 1f)),
                Projectile.knockBack, Projectile.owner, ai2: BladeType);
        }

        if (!Main.dedServ)
        {
            using var style = BladeParticles.Use(Profile.Particles);
            if (Profile.Particles != null) BladeParticles.Launch(tip, aim);
            if (shot.LaunchSound is { } sound) SoundEngine.PlaySound(sound, tip);

            if (Profile.LaunchEffect is { } launch)
            {
                if (launch.FlashScale > 0f)
                {
                    launchFlashProgress = 0.01f;
                    launchFlashPos = origin;
                    launchFlashRot = AimAngle;
                }

                if (launch.TipSparkScale > 0f)
                    tipSparkFlash = 1f;

                if (launch.PunchStrength > 0f && Projectile.owner == Main.myPlayer)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        tip, aim, launch.PunchStrength, 6f, launch.PunchFrames, 600f
                    ));
                }

                if (launch.DustType is int dType && launch.DustCount > 0)
                {
                    for (int i = 0; i < launch.DustCount; i++)
                    {
                        Vector2 spread = aim.RotatedByRandom(0.55f) * Main.rand.NextFloat(launch.DustSpeed * 0.55f, launch.DustSpeed * 1.45f);
                        Dust d = Dust.NewDustPerfect(tip, dType, spread, Alpha: 60, Scale: launch.DustScale * Main.rand.NextFloat(0.85f, 1.25f));
                        d.noGravity = true;
                    }
                }
            }
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, BladeType);

        if (Profile.HeavySwing is { } heavy)
        {
            if (heavy.HitstopTicks > 0)
                TriggerHitstop(heavy.HitstopTicks);

            if (!Main.dedServ && Projectile.owner == Main.myPlayer)
            {
                if (heavy.HitstopShake > 0f)
                {
                    Vector2 dir = Projectile.rotation.ToRotationVector2();
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        target.Center, dir, heavy.HitstopShake, 8f, 8, 500f
                    ));
                }

                if (heavy.ImpactFrameTicks > 0)
                    ScreenPostProcessSystem.TriggerImpactFrame(target.Center, heavy.ImpactFrameTicks, withDesaturate: false);

                if (heavy.HitFisheyeStrength > 0.004f)
                    ScreenPostProcessSystem.TriggerFisheye(target.Center, heavy.HitFisheyeStrength, radius: 0.85f, decay: 0.14f);
            }
        }
    }

    private float ChargeIntensity() =>
        Ease(Progress / Math.Max(.001f, Move.ActionTime ?? 1f)) * (1f - Ease((Progress - (Move.ActionTime ?? 1f)) / .18f));

    private float TrailIntensity(float t, float lag)
    {
        float time = t - lag;
        float fadeEnd = Stroke == Profile.ComboCount - 1 ? 1f : .92f;
        return Ease((time - Move.Start) / .23f) * (1f - Ease((time - .54f) / (fadeEnd - .54f)));
    }

    protected override void DrawBehindBlade()
    {
        // 1. Плавный вершинный шлейф кончика лезвия через общий PrimitiveTrailRenderer

        if (!(Move.ContactDamage ?? true)) return;

        // 2. Остаточные силуэты тяжёлого замаха
        if (Cutting && Profile.HeavySwing is { AfterimageCount: > 0 } heavy)
        {
            Main.instance.LoadItem(BladeType);
            Texture2D bladeTex = Terraria.GameContent.TextureAssets.Item[BladeType].Value;
            bool flip = Handedness < 0f;
            Vector2 origin = Profile.Grip ?? new Vector2(0, bladeTex.Height);
            if (flip) origin.Y = bladeTex.Height - origin.Y;
            float tipOffset = (flip ? 1 : -1) * (Profile.TipAngle ?? -MathHelper.PiOver4);
            SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

            Color ghostColor = heavy.AfterimageColor ?? new Color(95, 8, 20);
            float speedWindow = MathF.Sin(MathHelper.Clamp((Progress - Move.Start) / (Move.End - Move.Start), 0f, 1f) * MathHelper.Pi);

            for (int i = heavy.AfterimageCount; i >= 1; i--)
            {
                float pastT = Math.Max(Move.Start, Progress - i * heavy.AfterimageStep);
                if (pastT >= Progress - 0.002f) continue;

                float pastAngle = AngleAt(pastT);
                Vector2 pastPos = HandAt(pastAngle) - Main.screenPosition;
                float fade = (1f - i / (float)(heavy.AfterimageCount + 1)) * heavy.AfterimageOpacity * speedWindow;

                Main.EntitySpriteDraw(bladeTex, pastPos, null, EffectDrawing.Surface(ghostColor, fade),
                    pastAngle + tipOffset, origin, BladeScale2D, fx);
            }
        }
        DrawShaderSwingTrail();
        DrawSilkSteelTrail();

        // 3. Текстурные дуги взмаха
        var arcs = Move.Arcs ?? Profile.Arcs;
        if (arcs == null) return;

        foreach (var arc in arcs)
        {
            if (arc?.Texture == null) continue;
            var texture = EffectDrawing.Texture(arc.Texture).Value;
            Vector2 top = arc.Top ?? Vector2.Zero;
            Vector2 bottom = arc.Bottom ?? new Vector2(0, texture.Height);
            float depth = arc.Depth ?? texture.Width;

            if (arc.Normalized)
            {
                top *= texture.Size();
                bottom *= texture.Size();
                depth *= texture.Width;
            }

            if (bottom.Y == top.Y) continue;
            DrawArc(texture, top, bottom, Math.Max(1f, depth), arc.Lag ?? 0f,
                arc.Radius ?? 1f, arc.Opacity ?? 1f, arc.Tint ?? Color.White, arc.Emission);
        }
    }

    protected override void DrawOverBlade()
    {
        Vector2 blade = Projectile.rotation.ToRotationVector2();

        // 0. Унифицированное процедурное свечение Glow-маски клинка при взмахе (через BladeGlowStyle)
        if (Profile.BladeGlowTexture is string swingGlowPath && Profile.BladeGlowStyle is { } glowStyle)
        {
            float swingWindow = Cutting
                ? MathF.Sin(MathHelper.Clamp((Progress - Move.Start) / (Move.End - Move.Start), 0f, 1f) * MathHelper.Pi)
                : 0.35f;

            if (swingWindow > 0.01f)
            {
                Texture2D glowTex = EffectDrawing.Texture(swingGlowPath).Value;
                bool flip = Handedness < 0f;
                Vector2 origin = Profile.Grip ?? new Vector2(0, glowTex.Height);
                if (flip) origin.Y = glowTex.Height - origin.Y;

                float rot = Projectile.rotation + ((flip ? 1 : -1) * (Profile.TipAngle ?? -MathHelper.PiOver4));
                SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;

                EffectDrawing.DrawGlowOnly(
                    glowTex, Projectile.Center - Main.screenPosition, origin, rot, BladeScale2D,
                    glowStyle, swingWindow, fx);
            }
        }

        // 1. Блик на острие при прорубании
        if (Cutting && Profile.SheenColor is Color sheen && Profile.ChargeTexture is string glintPath)
        {
            float t = MathHelper.Clamp((Progress - Move.Start) / (Move.End - Move.Start), 0f, 1f);
            float pulse = MathF.Sin(t * MathHelper.Pi);
            Texture2D glint = EffectDrawing.Texture(glintPath).Value;
            Vector2 point = Projectile.Center - Main.screenPosition + blade * (EdgeLength * (.18f + .8f * t));
            float unit = Projectile.scale / glint.Width;
            Main.EntitySpriteDraw(glint, point, null, EffectDrawing.Emission(sheen, .48f * pulse),
                Projectile.rotation, glint.Size() * .5f, new Vector2(46f, 18f) * unit, SpriteEffects.None);
            Main.EntitySpriteDraw(glint, point, null, EffectDrawing.Surface(new Color(255, 231, 215), .88f * pulse),
                Projectile.rotation + MathHelper.PiOver2, glint.Size() * .5f, 16f * unit, SpriteEffects.None);
        }
        // 1.5. Звезда на кончике клинка перед завершением удара в комбо
        if (BladeType == ModContent.ItemType<VajraDuelistBlade>()
            && VajraDuelistBlade.Grace is { EnableComboTipStar: true } graceCfg
            && Progress >= graceCfg.ComboTipStarStartProgress)
        {
            float starT = MathHelper.Clamp(
                (Progress - graceCfg.ComboTipStarStartProgress) / Math.Max(0.01f, 1f - graceCfg.ComboTipStarStartProgress),
                0f, 1f
            );

            // Пробегает от середины лезвия до самого кончика за первую половину интервала, затем сидит на острие
            float slideT = 1f - MathF.Pow(1f - Math.Min(1f, starT * 1.45f), 2.2f);
            float bladeDist = EdgeLength * MathHelper.Lerp(0.45f, 1.01f, slideT);
            Vector2 starPos = Projectile.Center - Main.screenPosition + blade * bladeDist;

            // Плавно увеличивается в размере и растворяется через opacity к самому концу удара
            float sizeGrow = MathHelper.Lerp(0.35f, 1.45f, MathF.Pow(starT, 0.75f));
            float starOpacity = starT < 0.25f
                ? starT / 0.25f
                : MathF.Pow(1f - (starT - 0.25f) / 0.75f, 1.4f);

            if (starOpacity > 0.01f)
            {
                Texture2D starTex = EffectDrawing.PointedStarRay;
                Vector2 starOrigin = starTex.Size() * 0.5f;
                float maxSpan = graceCfg.ComboTipStarSizePx * sizeGrow;
                float thickness = 4.2f * sizeGrow;

                Color halo = graceCfg.ComboTipStarColor == default
                    ? new Color(200, 225, 255)
                    : graceCfg.ComboTipStarColor;

                Vector2 hScale = new(maxSpan / starTex.Width, thickness / starTex.Height);
                Vector2 vScale = new((maxSpan * 0.85f) / starTex.Width, (thickness * 0.9f) / starTex.Height);

                // Внешнее серебристое сияние креста
                Main.EntitySpriteDraw(starTex, starPos, null, EffectDrawing.Emission(halo, 0.90f * starOpacity),
                    Projectile.rotation, starOrigin, hScale * 1.15f, SpriteEffects.None);
                Main.EntitySpriteDraw(starTex, starPos, null, EffectDrawing.Emission(halo, 0.90f * starOpacity),
                    Projectile.rotation + MathHelper.PiOver2, starOrigin, vScale * 1.15f, SpriteEffects.None);

                // Яркое белое ядро
                Main.EntitySpriteDraw(starTex, starPos, null, EffectDrawing.Emission(Color.White, starOpacity),
                    Projectile.rotation, starOrigin, hScale * new Vector2(0.75f, 0.45f), SpriteEffects.None);
                Main.EntitySpriteDraw(starTex, starPos, null, EffectDrawing.Emission(Color.White, starOpacity),
                    Projectile.rotation + MathHelper.PiOver2, starOrigin, vScale * new Vector2(0.75f, 0.45f), SpriteEffects.None);
            }
        }

        // 2. Заряд на кончике при замахе
        if (Casting && Profile.ChargeTexture != null)
        {
            float pulse = ChargeIntensity();
            Texture2D spark = EffectDrawing.Texture(Profile.ChargeTexture).Value;
            Main.EntitySpriteDraw(spark, Projectile.Center + blade * EdgeLength - Main.screenPosition, null,
                EffectDrawing.Emission(Profile.SheenColor ?? new Color(255, 225, 202), .8f * pulse), .5f * Progress, spark.Size() * .5f,
                (5f + 23f * pulse) / spark.Width, SpriteEffects.None);
        }

        // 3. Искра на кончике лезвия при выпуске снаряда
        if (tipSparkFlash > 0.01f && Profile.LaunchEffect is { TipSparkScale: > 0f, TipSparkOpacity: > 0f } tipCfg && Profile.ChargeTexture is string tipStarPath)
        {
            Texture2D tipStar = EffectDrawing.Texture(tipStarPath).Value;
            Vector2 tipPos = Projectile.Center + blade * EdgeLength - Main.screenPosition;

            float targetSize = (28f + 42f * tipSparkFlash) * tipCfg.TipSparkScale * Projectile.scale;
            float unit = targetSize / tipStar.Width;
            float op = tipSparkFlash * tipCfg.TipSparkOpacity;

            Color dark = tipCfg.FlashDarkColor ?? new Color(35, 3, 8);
            Color halo = tipCfg.FlashColor ?? Profile.SheenColor ?? new Color(220, 20, 45);
            Color core = tipCfg.FlashCoreColor ?? new Color(255, 225, 230);

            Vector2 originCenter = tipStar.Size() * 0.5f;
            Vector2 mainScale = new(unit * 1.45f, unit * 0.85f);

            Main.EntitySpriteDraw(tipStar, tipPos, null, EffectDrawing.Surface(dark, 0.85f * op),
                Projectile.rotation, originCenter, mainScale * 1.12f, SpriteEffects.None);
            Main.EntitySpriteDraw(tipStar, tipPos, null, EffectDrawing.Emission(halo, 0.95f * op),
                Projectile.rotation, originCenter, mainScale, SpriteEffects.None);
            Main.EntitySpriteDraw(tipStar, tipPos, null, EffectDrawing.Surface(core, 0.85f * op),
                Projectile.rotation, originCenter, mainScale * 0.55f, SpriteEffects.None);
            Main.EntitySpriteDraw(tipStar, tipPos, null, EffectDrawing.Emission(Color.White, 0.8f * op),
                Projectile.rotation, originCenter, mainScale * 0.38f, SpriteEffects.None);
        }

        // 4. Крестообразная вспышка в мировой точке вылета Crescent
        string? crossPath = Profile.LaunchEffect?.FlashTexture ?? Profile.ChargeTexture;
        if (launchFlashProgress > 0f && Profile.LaunchEffect is { FlashScale: > 0f, FlashOpacity: > 0f } launch && crossPath != null)
        {
            Texture2D cross = EffectDrawing.Texture(crossPath).Value;
            Vector2 drawPos = launchFlashPos - Main.screenPosition;

            float growT = MathHelper.Clamp(launchFlashProgress / 0.28f, 0f, 1f);
            float easeGrow = 1f - MathF.Pow(1f - growT, 3f);

            float fadeT = MathHelper.Clamp((launchFlashProgress - 0.28f) / 0.72f, 0f, 1f);
            float alpha = (1f - fadeT * fadeT) * launch.FlashOpacity;

            float targetSize = (18f + 92f * easeGrow) * launch.FlashScale;
            float unit = targetSize / cross.Width;

            float rayLength = unit * (1.35f + 0.25f * fadeT);
            float rayThickness = unit * (0.42f * (1f - 0.30f * fadeT));

            Color darkCrimson = launch.FlashDarkColor ?? new Color(45, 4, 10);
            Color mainCrimson = launch.FlashColor ?? new Color(195, 16, 36);
            Color coreCrimson = launch.FlashCoreColor ?? new Color(255, 130, 145);

            Vector2 originCenter = cross.Size() * 0.5f;
            Vector2 horizScale = new(rayLength, rayThickness);
            Vector2 vertScale = new(rayThickness, rayLength * 1.15f);

            Main.EntitySpriteDraw(cross, drawPos, null, EffectDrawing.Surface(darkCrimson, 0.90f * alpha),
                launchFlashRot, originCenter, horizScale * 1.10f, SpriteEffects.None);
            Main.EntitySpriteDraw(cross, drawPos, null, EffectDrawing.Surface(darkCrimson, 0.90f * alpha),
                launchFlashRot, originCenter, vertScale * 1.10f, SpriteEffects.None);

            Main.EntitySpriteDraw(cross, drawPos, null, EffectDrawing.Emission(mainCrimson, 0.95f * alpha),
                launchFlashRot, originCenter, horizScale, SpriteEffects.None);
            Main.EntitySpriteDraw(cross, drawPos, null, EffectDrawing.Emission(mainCrimson, 0.95f * alpha),
                launchFlashRot, originCenter, vertScale, SpriteEffects.None);

            float coreAlpha = alpha * (1f - fadeT * 0.5f);
            Main.EntitySpriteDraw(cross, drawPos, null, EffectDrawing.Emission(coreCrimson, 0.85f * coreAlpha),
                launchFlashRot, originCenter, horizScale * 0.45f, SpriteEffects.None);
            Main.EntitySpriteDraw(cross, drawPos, null, EffectDrawing.Emission(coreCrimson, 0.85f * coreAlpha),
                launchFlashRot, originCenter, vertScale * 0.45f, SpriteEffects.None);
        }

        // 5. Подсветка клинка в режиме пробуждения (Awakening)
        float awakenCharge = Owner.GetModPlayer<MeleeComboPlayer>().AwakeningCharge;
        if (awakenCharge > 0f && Profile.Awakening is { BladeGlowIntensity: > 0f } awakenCfg)
        {
            string? glowPath = Profile.BladeGlowTexture ?? Profile.Texture;
            if (glowPath != null)
            {
                Texture2D glowTex = EffectDrawing.Texture(glowPath).Value;
                bool flip = Handedness < 0f;
                Vector2 origin = Profile.Grip ?? new Vector2(0, glowTex.Height);
                if (flip) origin.Y = glowTex.Height - origin.Y;

                float rot = Projectile.rotation + ((flip ? 1 : -1) * (Profile.TipAngle ?? -MathHelper.PiOver4));
                SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
                Vector2 pos = Projectile.Center - Main.screenPosition;

                float pulse = 0.72f + 0.28f * MathF.Sin(Main.GlobalTimeWrappedHourly * 9f);
                float intensity = awakenCharge * pulse * awakenCfg.BladeGlowIntensity;

                Color dark = awakenCfg.BladeDarkColor ?? new Color(45, 3, 10);
                Color glow = awakenCfg.BladeGlowColor ?? new Color(225, 20, 45);

                Main.EntitySpriteDraw(glowTex, pos, null, EffectDrawing.Surface(dark, Math.Clamp(0.75f * intensity, 0f, 1f)),
                    rot, origin, BladeScale2D, fx);

                var awakenStyle = new EffectDrawing.GlowStyleProfile(
                    PrimaryColor: glow,
                    SecondaryColor: dark,
                    Intensity: 0.95f * intensity,
                    Spread: 0.20f,
                    BloomOpacity: 0.25f,
                    WorldLight: glow.ToVector3() * 0.85f,
                    TightContour: true
                );

                EffectDrawing.DrawProceduralGlow(
                    glowTex, pos, origin, rot, BladeScale2D,
                    awakenStyle, 1f, fx, Projectile.Center);
            }
        }
        // -1. Святой меч в форме латинского креста из нестабильного света (HolyCrossLight)
        if (Profile.HolyCrossLight is { } holyCross)
        {
            float comboRatio = Profile.ComboCount > 1
                ? Stroke / (float)(Profile.ComboCount - 1)
                : 0f;
            bool isFinisher = Stroke >= Profile.ComboCount - 1;

            float swingWindow = Cutting
                ? MathF.Sin(MathHelper.Clamp((Progress - Move.Start) / Math.Max(0.001f, Move.End - Move.Start), 0f, 1f) * MathHelper.Pi)
                : 0.45f;

            float lengthScale = (EdgeLength / Math.Max(1f, Profile.Length ?? EdgeLength)) * (1f + comboRatio * 0.14f);
            float envelope = MathHelper.Clamp(0.65f + 0.45f * swingWindow, 0f, 1f);

            var activeCross = holyCross with
            {
                BladeLength = EdgeLength,
                GuardHalfLength = holyCross.GuardHalfLength * lengthScale,
                PommelLength = holyCross.PommelLength * lengthScale,
                BladeThickness = holyCross.BladeThickness * (1f + comboRatio * 0.18f),
                GuardThickness = holyCross.GuardThickness * (1f + comboRatio * 0.15f),
                HubRaysDiameter = holyCross.HubRaysDiameter * (1f + comboRatio * 0.28f),
                Instability = holyCross.Instability * (1f + comboRatio * 0.55f),
                PulseSpeed = holyCross.PulseSpeed * (1f + comboRatio * 0.30f)
            };

            SpriteBatch sb = Main.spriteBatch;
            Vector2 gripScreen = Projectile.Center - Main.screenPosition;

            sb.End();
            EffectDrawing.DrawHolyCrossLightSword(
                sb,
                gripScreen,
                Projectile.rotation,
                in activeCross,
                intensity: envelope
            );

            // На завершающих фазах комбо вокруг перекрестия вспыхивают ангельские руны
            if (Stroke >= 1 && swingWindow > 0.12f)
            {
                sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

                Vector2 crossHub = gripScreen + blade * (activeCross.PommelLength * 0.58f);
                int runeCount = isFinisher ? 4 : 2;
                float time = Main.GlobalTimeWrappedHourly;

                for (int i = 0; i < runeCount; i++)
                {
                    Texture2D? glyph = EffectDrawing.GetAngelicGlyph(i + Stroke);
                    if (glyph == null)
                        continue;

                    float a = Projectile.rotation + MathHelper.TwoPi * i / runeCount + time * 2.4f;
                    Vector2 pos = crossHub + a.ToRotationVector2() * (32f + comboRatio * 12f);
                    float gScale = 18f / Math.Max(glyph.Width, glyph.Height);

                    sb.Draw(glyph, pos, null, EffectDrawing.Emission(new Color(125, 228, 255), 0.78f * swingWindow),
                        a + MathHelper.PiOver2, glyph.Size() * 0.5f, gScale * 1.22f, SpriteEffects.None, 0f);
                    sb.Draw(glyph, pos, null, Color.White * swingWindow,
                        a + MathHelper.PiOver2, glyph.Size() * 0.5f, gScale, SpriteEffects.None, 0f);
                }

                sb.End();
            }

            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        }
    }

    private void DrawArc(Texture2D texture, Vector2 top, Vector2 bottom, float sourceDepth, float lag, float radiusScale,
        float opacity, Color tint, bool emission)
    {
        float t = Math.Clamp(Progress - lag, Move.Start, Move.End);
        float leading = AngleAt(t);
        float swept = leading - AngleAt(Move.Start);
        float span = Math.Min(MathF.Abs(swept), 2.55f);
        float strength = TrailIntensity(Progress, lag) * opacity * (Stroke == Profile.ComboCount - 1 ? 1f : .88f);
        if (span < .10f || strength < .015f)
            return;

        float half = span * .5f;
        float middle = leading - MathF.CopySign(half, swept);
        Vector2 leadingDirection = leading.ToRotationVector2();
        Vector2 pivot = HandAt(leading) - leadingDirection * 10f;
        float radius = (EdgeLength + 10f) * radiusScale;

        float scaleX = radius * (1f - MathF.Cos(half)) / sourceDepth;
        float chord = 2f * radius * MathF.Sin(half);
        float dx = (bottom.X - top.X) * scaleX;
        float dy = MathF.Sqrt(Math.Max(0f, chord * chord - dx * dx));
        if (Move.PerspectiveTilt > 0f)
        {
            float cutT = MathHelper.Clamp((Progress - Move.Start) / (Move.End - Move.Start), 0f, 1f);
            float tilt = MathHelper.Clamp(Move.PerspectiveTilt, 0f, 0.85f) * MathF.Sin(cutT * MathHelper.Pi);
            dy *= 1f - tilt * 0.65f;
        }
        float slope = MathF.Atan2(dy, dx);
        Color color = emission ? EffectDrawing.Emission(tint, strength) : EffectDrawing.Surface(tint, strength);

        if (swept <= 0f)
        {
            Vector2 topPosition = pivot + (middle - half).ToRotationVector2() * radius;
            float rotation = middle + MathHelper.PiOver2 - slope;
            Main.EntitySpriteDraw(texture, topPosition - Main.screenPosition, null,
                color, rotation, top,
                new Vector2(scaleX, dy / (bottom.Y - top.Y)), SpriteEffects.None);
        }
        else
        {
            Vector2 leadingPosition = pivot + (middle + half).ToRotationVector2() * radius;
            Vector2 flippedTop = new(top.X, texture.Height - top.Y);
            float rotation = middle - MathHelper.PiOver2 + slope;
            Main.EntitySpriteDraw(texture, leadingPosition - Main.screenPosition, null,
                color, rotation, flippedTop,
                new Vector2(scaleX, dy / (bottom.Y - top.Y)), SpriteEffects.FlipVertically);
        }
    }
    private void DrawShaderSwingTrail()
    {
        var trail = Move.SwingTrail ?? Profile.SwingTrail;
        if (trail == null || Progress <= Move.Start)
            return;

        float swept = 0f;
        const int angleSamples = 8;
        float prevAngle = AngleAt(Move.Start);
        for (int i = 1; i <= angleSamples; i++)
        {
            float sampleT = MathHelper.Lerp(Move.Start, Move.End, i / (float)angleSamples);
            float nextAngle = AngleAt(sampleT);
            swept += MathHelper.WrapAngle(nextAngle - prevAngle);
            prevAngle = nextAngle;
        }

        int swingDir = Math.Sign(swept);
        if (swingDir == 0)
            return;

        float cutProgress = Math.Min(Progress, Move.End);
        float currentSwept = 0f;
        prevAngle = AngleAt(Move.Start);
        for (int i = 1; i <= angleSamples; i++)
        {
            float sampleT = MathHelper.Lerp(Move.Start, cutProgress, i / (float)angleSamples);
            float nextAngle = AngleAt(sampleT);
            currentSwept += MathHelper.WrapAngle(nextAngle - prevAngle);
            prevAngle = nextAngle;
        }

        float absCurrentSwept = MathF.Abs(currentSwept);
        float fadeIn = Ease((Progress - Move.Start) / 0.12f);
        float fadeOut = Progress <= Move.End
            ? 1f
            : 1f - Ease((Progress - Move.End) / 0.14f);
        float strength = fadeIn * fadeOut;

        if (absCurrentSwept < 0.06f || strength <= 0.01f)
            return;

        float dynamicArc = Math.Min(absCurrentSwept, trail.ArcLengthRadians) * fadeOut;

        float dynamicTilt = 0f;
        if (Move.PerspectiveTilt > 0f)
        {
            float cutT = MathHelper.Clamp((Progress - Move.Start) / Math.Max(0.001f, Move.End - Move.Start), 0f, 1f);
            dynamicTilt = MathHelper.Clamp(Move.PerspectiveTilt, 0f, 0.85f) * MathF.Sin(cutT * MathHelper.Pi);
        }

        EffectDrawing.SwingTrailProfile activeProfile = trail with
        {
            ArcLengthRadians = dynamicArc
        };

        EffectDrawing.DrawSwingTrail(
            pivotWorldPos: Projectile.Center,
            currentAngle: Projectile.rotation,
            swingDirection: swingDir,
            bladeLength: EdgeLength,
            perspectiveTilt: dynamicTilt,
            profile: activeProfile,
            fadeMultiplier: strength
        );
    }
    private void DrawSilkSteelTrail()
    {
        var trail = Move.SilkSteelTrail ?? Profile.SilkSteelTrail;
        if (trail == null || Progress <= Move.Start)
            return;

        float swept = 0f;
        const int angleSamples = 8;
        float prevAngle = AngleAt(Move.Start);
        for (int i = 1; i <= angleSamples; i++)
        {
            float sampleT = MathHelper.Lerp(Move.Start, Move.End, i / (float)angleSamples);
            float nextAngle = AngleAt(sampleT);
            swept += MathHelper.WrapAngle(nextAngle - prevAngle);
            prevAngle = nextAngle;
        }

        int swingDir = Math.Sign(swept);
        if (swingDir == 0)
            return;

        float cutProgress = Math.Min(Progress, Move.End);
        float currentSwept = 0f;
        prevAngle = AngleAt(Move.Start);
        for (int i = 1; i <= angleSamples; i++)
        {
            float sampleT = MathHelper.Lerp(Move.Start, cutProgress, i / (float)angleSamples);
            float nextAngle = AngleAt(sampleT);
            currentSwept += MathHelper.WrapAngle(nextAngle - prevAngle);
            prevAngle = nextAngle;
        }

        float absCurrentSwept = MathF.Abs(currentSwept);
        float fadeIn = Ease((Progress - Move.Start) / 0.12f);
        float fadeOut = Progress <= Move.End ? 1f : 1f - Ease((Progress - Move.End) / 0.14f);
        float strength = fadeIn * fadeOut;

        if (absCurrentSwept < 0.06f || strength <= 0.01f)
            return;

        float dynamicTilt = 0f;
        if (Move.PerspectiveTilt > 0f)
        {
            float cutT = MathHelper.Clamp((Progress - Move.Start) / Math.Max(0.001f, Move.End - Move.Start), 0f, 1f);
            dynamicTilt = MathHelper.Clamp(Move.PerspectiveTilt, 0f, 0.85f) * MathF.Sin(cutT * MathHelper.Pi);
        }

        var activeProfile = trail with
        {
            ArcLengthRadians = Math.Min(absCurrentSwept, trail.ArcLengthRadians) * fadeOut
        };

        EffectDrawing.DrawSilkSteelTrail(
            pivotWorldPos: Projectile.Center,
            currentAngle: Projectile.rotation,
            swingDirection: swingDir,
            bladeLength: EdgeLength,
            perspectiveTilt: dynamicTilt,
            profile: activeProfile,
            fadeMultiplier: strength
        );
    }
}