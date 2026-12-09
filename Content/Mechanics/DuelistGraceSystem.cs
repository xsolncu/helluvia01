#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Items;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

public struct WindNeedleParticle
{
    public Vector2 WorldPos;
    public Vector2 Velocity;
    public float Rotation;
    public float Length;
    public float Thickness;
    public int Age;
    public int MaxAge;
}

public sealed class DuelistGracePlayer : ModPlayer
{
    public readonly List<WindNeedleParticle> Needles = new(96);

    internal int ActiveSwingTicks;
    internal int ActiveSwingMaxTicks;
    internal int ActiveStrokeIndex;
    internal Vector2 ActiveSwingAim = Vector2.UnitX;

    internal int XFlareTicks;
    internal int XFlareMaxTicks;
    internal Vector2 XFlareWorldPos;
    internal float XFlareRotation;

    private readonly Vector2[] _ghostPos = new Vector2[6];
    private int _ghostCount;
    private int _ghostActiveTicks;

    public bool HoldingVajraBlade =>
        Player.HeldItem?.type == ModContent.ItemType<VajraDuelistBlade>();

    internal void TriggerGhostStep(int ticks) =>
        _ghostActiveTicks = Math.Max(_ghostActiveTicks, ticks);

    internal void SpawnWindNeedle(Vector2 worldPos, Vector2 velocity, float lengthPx, float thicknessPx, int maxAge = 14)
    {
        if (Main.dedServ || Needles.Count >= 96)
            return;

        Needles.Add(new WindNeedleParticle
        {
            WorldPos = worldPos,
            Velocity = velocity,
            Rotation = velocity.ToRotation(),
            Length = lengthPx,
            Thickness = thicknessPx,
            Age = 0,
            MaxAge = maxAge
        });
    }

    internal void NotifyLmbStroke(int stroke, Vector2 aimDir, int useTicks, DuelistGraceProfile cfg)
    {
        ActiveStrokeIndex = stroke;
        ActiveSwingAim = aimDir;
        ActiveSwingMaxTicks = Math.Max(6, useTicks);
        ActiveSwingTicks = ActiveSwingMaxTicks;

        if (stroke == 1 && cfg.EnableXCrossFlare)
        {
            XFlareWorldPos = Player.MountedCenter + aimDir * cfg.XFlareForwardOffset;
            XFlareRotation = aimDir.ToRotation() + MathHelper.PiOver4;
            XFlareMaxTicks = Math.Max(4, cfg.XFlareDurationTicks);
            XFlareTicks = XFlareMaxTicks;
        }

        if ((stroke == 2 || stroke == 3) && cfg.SpinGhostCount > 0)
            TriggerGhostStep(useTicks);
    }

    public override void PostUpdate()
    {
        if (Main.dedServ)
            return;

        DuelistGraceProfile cfg = VajraDuelistBlade.Grace;

        if (!HoldingVajraBlade || Player.dead)
        {
            ActiveSwingTicks = 0;
            XFlareTicks = 0;
            _ghostCount = 0;
            _ghostActiveTicks = 0;
        }

        if (XFlareTicks > 0)
            XFlareTicks--;

        if (ActiveSwingTicks > 0)
        {
            float progress = 1f - (ActiveSwingTicks / (float)ActiveSwingMaxTicks);
            if (progress is >= 0.16f and <= 0.78f && cfg.WindNeedlesPerTick > 0)
            {
                float sweepDir = (ActiveStrokeIndex == 1 || ActiveStrokeIndex == 3) ? -1f : 1f;
                float baseAngle = ActiveSwingAim.ToRotation() + sweepDir * Player.direction * MathHelper.Lerp(-1.8f, 1.8f, (progress - 0.16f) / 0.62f);
                Vector2 radial = baseAngle.ToRotationVector2();
                Vector2 tangent = new Vector2(-radial.Y, radial.X) * sweepDir * Player.direction;

                for (int i = 0; i < cfg.WindNeedlesPerTick; i++)
                {
                    float dist = Main.rand.NextFloat(55f, 128f);
                    Vector2 pos = Player.MountedCenter + radial * dist;
                    Vector2 vel = tangent * Main.rand.NextFloat(cfg.WindNeedleSpeed * 0.75f, cfg.WindNeedleSpeed * 1.25f) + radial * 1.4f;
                    SpawnWindNeedle(pos, vel, cfg.WindNeedleLengthPx * Main.rand.NextFloat(0.8f, 1.25f), cfg.WindNeedleThicknessPx, 13);
                }
            }
            ActiveSwingTicks--;
        }

        for (int i = Needles.Count - 1; i >= 0; i--)
        {
            WindNeedleParticle p = Needles[i];
            p.Age++;
            p.WorldPos += p.Velocity;
            p.Velocity *= 0.94f;
            if (p.Age >= p.MaxAge)
                Needles.RemoveAt(i);
            else
                Needles[i] = p;
        }

        int maxGhosts = Math.Clamp(cfg.SpinGhostCount, 0, _ghostPos.Length);
        if (_ghostActiveTicks > 0 && maxGhosts > 0)
        {
            _ghostActiveTicks--;
            for (int i = _ghostPos.Length - 1; i > 0; i--)
                _ghostPos[i] = _ghostPos[i - 1];
            _ghostPos[0] = Player.position;
            _ghostCount = Math.Min(_ghostCount + 1, maxGhosts);
        }
        else if (_ghostCount > 0)
        {
            _ghostCount--;
        }
    }

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (drawInfo.shadow != 0f || _ghostCount <= 0)
            return;

        DuelistGraceProfile cfg = VajraDuelistBlade.Grace;
        for (int i = _ghostCount - 1; i >= 0; i--)
        {
            float progress = (i + 1) / (float)(_ghostCount + 1);
            float alpha = (1f - progress) * cfg.SpinGhostOpacity;
            if (alpha <= 0.01f)
                continue;

            Main.PlayerRenderer.DrawPlayer(
                Main.Camera,
                Player,
                _ghostPos[i],
                Player.fullRotation,
                Player.fullRotationOrigin,
                shadow: 1f - alpha
            );
        }
    }

    public override void UpdateDead()
    {
        Needles.Clear();
        ActiveSwingTicks = XFlareTicks = _ghostCount = _ghostActiveTicks = 0;
    }
}

public sealed class DuelistVfxLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f || drawInfo.drawPlayer.dead || drawInfo.drawPlayer.invis)
            return false;

        return drawInfo.drawPlayer.TryGetModPlayer(out DuelistGracePlayer gp)
               && (gp.Needles.Count > 0 || gp.XFlareTicks > 0);
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        if (!drawInfo.drawPlayer.TryGetModPlayer(out DuelistGracePlayer gp))
            return;

        DuelistGraceProfile cfg = VajraDuelistBlade.Grace;

        if (gp.XFlareTicks > 0)
        {
            float progress = 1f - (gp.XFlareTicks / (float)gp.XFlareMaxTicks);
            EffectDrawing.DrawSharpCrossFlare(
                screenPos: gp.XFlareWorldPos - Main.screenPosition,
                forwardRotation: gp.XFlareRotation,
                progress: progress,
                maxLengthPx: cfg.XFlareMaxLengthPx,
                maxThicknessPx: cfg.XFlareThicknessPx,
                darkColor: cfg.XFlareDarkColor,
                glowColor: cfg.XFlareGlowColor,
                coreColor: cfg.XFlareCoreColor,
                opacity: 0.96f
            );
        }

        if (gp.Needles.Count > 0)
        {
            Texture2D ray = EffectDrawing.PointedStarRay;
            Vector2 rayOrigin = ray.Size() * 0.5f;
            Color inkColor = new(18, 22, 34);
            Color silverColor = new(215, 232, 255);

            for (int i = 0; i < gp.Needles.Count; i++)
            {
                WindNeedleParticle p = gp.Needles[i];
                float t = p.Age / (float)p.MaxAge;
                float alpha = MathF.Sin(t * MathHelper.Pi);
                if (alpha <= 0.02f)
                    continue;

                Vector2 pos = p.WorldPos - Main.screenPosition;
                Vector2 scale = new(p.Length / ray.Width, p.Thickness / ray.Height);

                drawInfo.DrawDataCache.Add(new DrawData(
                    ray, pos, null,
                    EffectDrawing.Surface(inkColor, 0.50f * alpha),
                    p.Rotation, rayOrigin, scale * new Vector2(1.05f, 1.45f), SpriteEffects.None, 0
                ));
                drawInfo.DrawDataCache.Add(new DrawData(
                    ray, pos, null,
                    EffectDrawing.Emission(silverColor, 0.95f * alpha),
                    p.Rotation, rayOrigin, scale, SpriteEffects.None, 0
                ));
            }
        }
    }
}