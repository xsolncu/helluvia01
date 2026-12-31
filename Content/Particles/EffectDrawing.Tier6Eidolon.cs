#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? AstralScytheSlashShader =>
        GetShader("helluvia01/Content/Effects/AstralScytheSlash");

    public static Effect? AstralRiftPortalShader =>
        GetShader("helluvia01/Content/Effects/AstralRiftPortal");

    public static readonly ParticleSystemStyle EidolonAstralShardParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(10, 6, 26),
        MainColor = new Color(128, 72, 235),
        CoreColor = new Color(118, 232, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.24f,
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.93f
    };

    public static readonly ParticleSystemStyle EidolonStarlightOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(12, 8, 28),
        MainColor = new Color(156, 102, 255),
        CoreColor = new Color(242, 234, 255),
        BloomHalo = false,
        Lifetime = 20,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle EidolonRiftNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(10, 6, 24),
        MainColor = new Color(96, 224, 255),
        CoreColor = new Color(245, 240, 255),
        Lifetime = 16,
        Drag = 0.90f,
        StretchBySpeed = 7.0f
    };

    /// <summary>
    /// Рисует астрально-оккультный 2.5D-шлейф косы (AstralScytheSlash.fx)!
    /// </summary>
    public static void DrawAstralScytheSlash(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float intensity01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color voidMid = new(10, 7, 24);
        Color astralVio = new(126, 66, 228);
        Color cyanConst = new(96, 228, 255);
        Color starRim = new(244, 236, 255);
        Color goldTrim = new(238, 198, 104);

        Effect? fx = AstralScytheSlashShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.55f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.24f, 1.0f));
            fx.Parameters["uIntensity"]?.SetValue(Math.Clamp(intensity01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidMidnight"]?.SetValue(voidMid.ToVector3());
            fx.Parameters["uAstralViolet"]?.SetValue(astralVio.ToVector3());
            fx.Parameters["uCyanConstell"]?.SetValue(cyanConst.ToVector3());
            fx.Parameters["uStarlightRim"]?.SetValue(starRim.ToVector3());
            fx.Parameters["uCultistGold"]?.SetValue(goldTrim.ToVector3());

            float diam = radiusPx * 2.12f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(
            sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians,
            ellipseRotation, scaleY, opacity * 0.85f, intensity01, seed,
            voidMid, astralVio, starRim, transformMatrix
        );
    }

    /// <summary>
    /// Рисует пространственный астрально-астролябический портал Культиста (AstralRiftPortal.fx)!
    /// </summary>
    public static void DrawAstralRiftPortal(
        SpriteBatch sb,
        Vector2 worldCenter,
        float widthPx,
        float heightPx,
        float rotation,
        float open01,
        float opacity,
        float intensity01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 8f || heightPx <= 8f)
            return;

        Color voidMid = new(8, 5, 20);
        Color astralVio = new(118, 58, 224);
        Color cyanConst = new(96, 228, 255);
        Color goldTrim = new(242, 204, 108);
        Color starRim = new(246, 240, 255);

        Effect? fx = AstralRiftPortalShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uOpen01"]?.SetValue(Math.Clamp(open01, 0f, 1f));
            fx.Parameters["uIntensity"]?.SetValue(Math.Clamp(intensity01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidMidnight"]?.SetValue(voidMid.ToVector3());
            fx.Parameters["uAstralViolet"]?.SetValue(astralVio.ToVector3());
            fx.Parameters["uCyanConstell"]?.SetValue(cyanConst.ToVector3());
            fx.Parameters["uCultistGold"]?.SetValue(goldTrim.ToVector3());
            fx.Parameters["uStarlightRim"]?.SetValue(starRim.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Emission(astralVio, opacity * 0.85f),
            rotation, bloom.Size() * 0.5f, new Vector2(widthPx / bloom.Width, heightPx / bloom.Height), SpriteEffects.None, 0f);
    }
}

/// <summary>
/// Затухающие статические после-шлейфы Eidolon Riftscythe (строго на месте удара, ZERO дрейфа)!
/// </summary>
public sealed class EidolonAfterglowSystem : ModSystem
{
    private struct SlashEntry
    {
        public bool Active;
        public Vector2 PivotWorld;
        public float RadiusPx;
        public float Angle;
        public int SwingDir;
        public float ArcLength;
        public float EllipseRot;
        public float ScaleY;
        public float StartOpacity;
        public float Intensity;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private const int SlashCap = 40;
    private static readonly SlashEntry[] _slashes = new SlashEntry[SlashCap];
    private static int _slashCur;

    public static void EmitSlash(
        Vector2 pivotWorld,
        float radiusPx,
        float angle,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float opacity = 0.86f,
        float intensity = 0.85f,
        int maxAge = 15)
    {
        if (Main.dedServ || opacity <= 0.02f)
            return;

        _slashes[_slashCur] = new SlashEntry
        {
            Active = true,
            PivotWorld = pivotWorld,
            RadiusPx = radiusPx,
            Angle = angle,
            SwingDir = swingDir,
            ArcLength = arcLength,
            EllipseRot = ellipseRot,
            ScaleY = scaleY,
            StartOpacity = Math.Clamp(opacity, 0f, 1f),
            Intensity = Math.Clamp(intensity, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(6, maxAge)
        };
        _slashCur = (_slashCur + 1) % SlashCap;
    }

    public override void OnWorldUnload() => Array.Clear(_slashes, 0, _slashes.Length);

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < SlashCap; i++)
        {
            if (!_slashes[i].Active) continue;
            _slashes[i].Age++;
            if (_slashes[i].Age >= _slashes[i].MaxAge)
                _slashes[i].Active = false;
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < SlashCap && !any; i++)
            if (_slashes[i].Active) any = true;
        if (!any)
            return;

        SpriteBatch sb = Main.spriteBatch;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        for (int i = 0; i < SlashCap; i++)
        {
            ref readonly SlashEntry s = ref _slashes[i];
            if (!s.Active) continue;
            float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
            float op = s.StartOpacity * MathF.Pow(1f - p, 1.30f);
            if (op <= 0.01f) continue;

            EffectDrawing.DrawAstralScytheSlash(
                sb, s.PivotWorld, s.RadiusPx,
                s.Angle, s.SwingDir, s.ArcLength, s.EllipseRot, s.ScaleY,
                op, s.Intensity * (1f - 0.30f * p), s.Seed
            );
        }

        sb.End();
    }
}
