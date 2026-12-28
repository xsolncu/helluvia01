#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? TectonicSlash25DShader =>
        GetShader("helluvia01/Content/Effects/TectonicSlash25D");

    public static Effect? TectonicQuakeSlamShader =>
        GetShader("helluvia01/Content/Effects/TectonicQuakeSlam");

    public static readonly ParticleSystemStyle TectonicRockChunkParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(24, 18, 14),
        MainColor = new Color(96, 76, 58),
        CoreColor = new Color(188, 148, 92),
        AlignToVelocity = false,
        AngularVelocity = 0.24f,
        BloomHalo = false,
        Lifetime = 28,
        Drag = 0.94f
    };

    public static readonly ParticleSystemStyle TectonicAmberEmberParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(36, 14, 6),
        MainColor = new Color(255, 138, 22),
        CoreColor = new Color(255, 240, 164),
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.93f
    };

    public static readonly ParticleSystemStyle TectonicSeismicNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(26, 16, 10),
        MainColor = new Color(255, 152, 32),
        CoreColor = new Color(255, 242, 182),
        Lifetime = 16,
        Drag = 0.90f,
        StretchBySpeed = 6.6f
    };

    /// <summary>
    /// Рисует 2.5D базальтово-магмовый разрез TectonicSlash25D.fx (для 360°-взмахов и 2.5D-полукругов)!
    /// </summary>
    public static void DrawTectonicSlash25D(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float heat01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 10f)
            return;

        Color basalt = new(24, 18, 14);
        Color ochre = new(132, 98, 64);
        Color amber = new(255, 138, 22);
        Color solar = new(255, 240, 174);

        Effect? fx = TectonicSlash25DShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.55f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.24f, 1.0f));
            fx.Parameters["uHeat"]?.SetValue(Math.Clamp(heat01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uBasaltDark"]?.SetValue(basalt.ToVector3());
            fx.Parameters["uEarthOchre"]?.SetValue(ochre.ToVector3());
            fx.Parameters["uMagmaAmber"]?.SetValue(amber.ToVector3());
            fx.Parameters["uSolarCore"]?.SetValue(solar.ToVector3());

            float diam = radiusPx * 2.12f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(
            sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians,
            ellipseRotation, scaleY, opacity * 0.85f, heat01, seed,
            basalt, amber, solar, transformMatrix
        );
    }

    /// <summary>
    /// Рисует каменно-земляной сейсмический разлом на пол-экрана (TectonicQuakeSlam.fx)!
    /// </summary>
    public static void DrawTectonicQuakeSlam(
        SpriteBatch sb,
        Vector2 centerWorld,
        float diameterPx,
        float progress01,
        float opacity,
        float stackPower01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 16f)
            return;

        Color basalt = new(24, 18, 14);
        Color ochre = new(138, 102, 64);
        Color amber = new(255, 136, 20);
        Color solar = new(255, 242, 178);

        Effect? fx = TectonicQuakeSlamShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uStackPower"]?.SetValue(Math.Clamp(stackPower01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uBasaltDark"]?.SetValue(basalt.ToVector3());
            fx.Parameters["uEarthOchre"]?.SetValue(ochre.ToVector3());
            fx.Parameters["uMagmaAmber"]?.SetValue(amber.ToVector3());
            fx.Parameters["uSolarCore"]?.SetValue(solar.ToVector3());

            DrawShaderQuad(sb, fx, centerWorld, 0f, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, centerWorld - Main.screenPosition, null, Emission(amber, opacity * 0.85f),
            0f, bloom.Size() * 0.5f, diameterPx / bloom.Width, SpriteEffects.None, 0f);
    }
}

/// <summary>
/// Система затухающих после-шлейфов 2.5D-ударов и сейсмических волн Tectonic Monolith!
/// </summary>
public sealed class TectonicAfterglowSystem : ModSystem
{
    private struct SlashEntry
    {
        public bool Active;
        public Vector2 PivotWorld;
        public float RadiusPx;
        public float Angle;
        public float AngularDrift;
        public int SwingDir;
        public float ArcLength;
        public float EllipseRot;
        public float ScaleY;
        public float StartOpacity;
        public float Heat;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct QuakeEntry
    {
        public bool Active;
        public Vector2 CenterWorld;
        public float DiameterPx;
        public float StackPower;
        public float StartOpacity;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private const int SlashCap = 24;
    private const int QuakeCap = 8;

    private static readonly SlashEntry[] _slashes = new SlashEntry[SlashCap];
    private static readonly QuakeEntry[] _quakes = new QuakeEntry[QuakeCap];
    private static int _slashCur, _quakeCur;

    public static void EmitSlash(
        Vector2 pivotWorld,
        float radiusPx,
        float angle,
        float angularDrift,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float opacity = 0.86f,
        float heat = 0.72f,
        int maxAge = 16)
    {
        if (Main.dedServ)
            return;

        _slashes[_slashCur] = new SlashEntry
        {
            Active = true,
            PivotWorld = pivotWorld,
            RadiusPx = radiusPx,
            Angle = angle,
            AngularDrift = angularDrift,
            SwingDir = swingDir,
            ArcLength = arcLength,
            EllipseRot = ellipseRot,
            ScaleY = scaleY,
            StartOpacity = Math.Clamp(opacity, 0f, 1f),
            Heat = Math.Clamp(heat, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(6, maxAge)
        };
        _slashCur = (_slashCur + 1) % SlashCap;
    }

    public static void EmitQuakeRing(Vector2 centerWorld, float diameterPx, float stackPower01, float opacity = 0.98f, int maxAge = 34)
    {
        if (Main.dedServ)
            return;

        _quakes[_quakeCur] = new QuakeEntry
        {
            Active = true,
            CenterWorld = centerWorld,
            DiameterPx = diameterPx,
            StackPower = Math.Clamp(stackPower01, 0f, 1f),
            StartOpacity = Math.Clamp(opacity, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(14, maxAge)
        };
        _quakeCur = (_quakeCur + 1) % QuakeCap;
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_slashes, 0, _slashes.Length);
        Array.Clear(_quakes, 0, _quakes.Length);
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < SlashCap; i++)
        {
            if (!_slashes[i].Active) continue;
            _slashes[i].Age++;
            _slashes[i].Angle += _slashes[i].AngularDrift;
            _slashes[i].AngularDrift *= 0.90f;
            if (_slashes[i].Age >= _slashes[i].MaxAge)
                _slashes[i].Active = false;
        }
        for (int i = 0; i < QuakeCap; i++)
        {
            if (!_quakes[i].Active) continue;
            _quakes[i].Age++;
            if (_quakes[i].Age >= _quakes[i].MaxAge)
                _quakes[i].Active = false;
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < SlashCap && !any; i++) if (_slashes[i].Active) any = true;
        for (int i = 0; i < QuakeCap && !any; i++) if (_quakes[i].Active) any = true;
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

        for (int i = 0; i < QuakeCap; i++)
        {
            ref readonly QuakeEntry q = ref _quakes[i];
            if (!q.Active) continue;
            float p = Math.Clamp(q.Age / (float)q.MaxAge, 0f, 1f);
            EffectDrawing.DrawTectonicQuakeSlam(sb, q.CenterWorld, q.DiameterPx, p, q.StartOpacity, q.StackPower, q.Seed);
        }

        for (int i = 0; i < SlashCap; i++)
        {
            ref readonly SlashEntry s = ref _slashes[i];
            if (!s.Active) continue;
            float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
            float op = s.StartOpacity * MathF.Pow(1f - p, 1.25f);
            if (op <= 0.01f) continue;

            EffectDrawing.DrawTectonicSlash25D(
                sb, s.PivotWorld, s.RadiusPx * (1f + 0.06f * p),
                s.Angle, s.SwingDir, s.ArcLength, s.EllipseRot, s.ScaleY,
                op, s.Heat * (1f - 0.35f * p), s.Seed
            );
        }

        sb.End();
    }
}
