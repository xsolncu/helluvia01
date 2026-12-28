#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? RailgunPlasmaBeamShader =>
        GetShader("helluvia01/Content/Effects/RailgunPlasmaBeam");

    public static Effect? ThornbloomPetalSlashShader =>
        GetShader("helluvia01/Content/Effects/ThornbloomPetalSlash");

    public static readonly ParticleSystemStyle RailgunArcNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(10, 22, 44),
        MainColor = new Color(64, 232, 255),
        CoreColor = new Color(240, 252, 255),
        Lifetime = 14,
        Drag = 0.89f,
        StretchBySpeed = 6.2f
    };

    public static readonly ParticleSystemStyle RailgunSparkShardParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(12, 26, 52),
        MainColor = new Color(96, 238, 255),
        CoreColor = Color.White,
        AlignToVelocity = false,
        AngularVelocity = 0.28f,
        BloomHalo = true,
        Lifetime = 18,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle RailgunPlasmaOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(10, 20, 42),
        MainColor = new Color(56, 214, 255),
        CoreColor = new Color(235, 252, 255),
        BloomHalo = true,
        Lifetime = 18,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle ThornbloomPetalFlakeParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(28, 10, 26),
        MainColor = new Color(255, 76, 178),
        CoreColor = new Color(255, 226, 244),
        AlignToVelocity = false,
        AngularVelocity = 0.26f,
        BloomHalo = true,
        Lifetime = 21,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle ThornbloomVenomNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(12, 30, 10),
        MainColor = new Color(138, 248, 56),
        CoreColor = new Color(240, 255, 206),
        Lifetime = 15,
        Drag = 0.90f,
        StretchBySpeed = 5.8f
    };

    public static readonly ParticleSystemStyle ThornbloomSporeOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(14, 28, 12),
        MainColor = new Color(124, 238, 62),
        CoreColor = new Color(255, 118, 202),
        BloomHalo = true,
        Lifetime = 19,
        Drag = 0.91f
    };

    /// <summary>
    /// Рисует сверхзвуковой электромагнитный луч-клин через RailgunPlasmaBeam.fx!
    /// </summary>
    public static void DrawRailgunPlasmaBeam(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        float widthPx,
        float opacity,
        float overdrive01,
        float seed,
        Color darkColor,
        Color cyanColor,
        Color coreColor,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Vector2 delta = endWorld - startWorld;
        float len = delta.Length();
        if (len < 12f)
            return;

        float rot = delta.ToRotation();
        Vector2 mid = Vector2.Lerp(startWorld, endWorld, 0.5f);

        Effect? fx = RailgunPlasmaBeamShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uLengthPx"]?.SetValue(len);
            fx.Parameters["uOverdrive"]?.SetValue(Math.Clamp(overdrive01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uDarkColor"]?.SetValue(darkColor.ToVector3());
            fx.Parameters["uCyanColor"]?.SetValue(cyanColor.ToVector3());
            fx.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector3());

            DrawShaderQuad(sb, fx, mid, rot, len * 1.04f, widthPx, transformMatrix);
            return;
        }

        // Фоллбек до компиляции .fxb
        DrawLiquidElementArc(sb, mid, rot, len, widthPx * 0.72f, opacity, seed, darkColor, cyanColor, coreColor, 14f, 1.25f, 0.75f, transformMatrix);
    }

    /// <summary>
    /// Рисует двухцветный хлорофитово-лепестковый шлейф коротких парных катан (ThornbloomPetalSlash.fx)!
    /// </summary>
    public static void DrawThornbloomPetalSweep(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float petalBias01,
        float seed,
        Color darkColor,
        Color limeColor,
        Color magentaColor,
        Color coreColor,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 8f)
            return;

        Effect? fx = ThornbloomPetalSlashShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.45f, 6.24f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.22f, 1.0f));
            fx.Parameters["uDetailScale"]?.SetValue(Math.Clamp(radiusPx / 220f, 1.0f, 2.35f));
            fx.Parameters["uPetalBias"]?.SetValue(Math.Clamp(petalBias01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uDarkColor"]?.SetValue(darkColor.ToVector3());
            fx.Parameters["uLimeColor"]?.SetValue(limeColor.ToVector3());
            fx.Parameters["uMagentaColor"]?.SetValue(magentaColor.ToVector3());
            fx.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector3());

            float diam = radiusPx * 2.08f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        Color mainCol = Color.Lerp(limeColor, magentaColor, petalBias01);
        DrawCrimsonShadowSweep(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity * 0.80f, 0.35f, seed, darkColor, mainCol, coreColor, transformMatrix);
    }
}

public sealed class ThornbloomTrailAfterglowSystem : ModSystem
{
    private struct Entry
    {
        public bool Active;
        public int OwnerWhoAmI;
        public Vector2 FallbackPivot;
        public float RadiusPx;
        public float Angle;
        public float AngularDrift;
        public int SwingDir;
        public float ArcLength;
        public float EllipseRot;
        public float ScaleY;
        public float StartOpacity;
        public float PetalBias;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private const int Capacity = 32;
    private static readonly Entry[] _entries = new Entry[Capacity];
    private static int _cursor;

    private static readonly Color JungleDark = new(10, 24, 12);
    private static readonly Color ToxicLime = new(136, 248, 52);
    private static readonly Color PlanteraMagenta = new(255, 76, 178);
    private static readonly Color PetalCore = new(246, 255, 224);

    public static void Emit(
        int ownerWhoAmI,
        Vector2 pivotWorld,
        float radiusPx,
        float angle,
        float angularDrift,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float startOpacity,
        float petalBias,
        float seed,
        int maxAge = 11)
    {
        if (Main.dedServ || startOpacity <= 0.03f)
            return;

        _entries[_cursor] = new Entry
        {
            Active = true,
            OwnerWhoAmI = ownerWhoAmI,
            FallbackPivot = pivotWorld,
            RadiusPx = radiusPx,
            Angle = angle,
            AngularDrift = angularDrift,
            SwingDir = swingDir,
            ArcLength = arcLength,
            EllipseRot = ellipseRot,
            ScaleY = scaleY,
            StartOpacity = Math.Clamp(startOpacity, 0f, 1f),
            PetalBias = Math.Clamp(petalBias, 0f, 1f),
            Seed = seed,
            Age = 0,
            MaxAge = Math.Max(4, maxAge)
        };
        _cursor = (_cursor + 1) % Capacity;
    }

    public override void OnWorldUnload() => Array.Clear(_entries, 0, _entries.Length);

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < Capacity; i++)
        {
            if (!_entries[i].Active)
                continue;

            _entries[i].Age++;
            _entries[i].Angle += _entries[i].AngularDrift;
            _entries[i].AngularDrift *= 0.86f;

            if (_entries[i].Age >= _entries[i].MaxAge)
                _entries[i].Active = false;
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < Capacity; i++)
        {
            if (_entries[i].Active) { any = true; break; }
        }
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

        for (int i = 0; i < Capacity; i++)
        {
            ref readonly Entry e = ref _entries[i];
            if (!e.Active)
                continue;

            float p = Math.Clamp(e.Age / (float)e.MaxAge, 0f, 1f);
            float fade = MathF.Pow(1f - p, 1.50f) * e.StartOpacity * 0.70f;
            if (fade <= 0.01f)
                continue;

            Vector2 pivot = e.FallbackPivot;
            if (e.OwnerWhoAmI >= 0 && e.OwnerWhoAmI < Main.maxPlayers && Main.player[e.OwnerWhoAmI].active)
                pivot = Main.player[e.OwnerWhoAmI].MountedCenter;

            EffectDrawing.DrawThornbloomPetalSweep(
                sb,
                pivotWorld: pivot,
                radiusPx: e.RadiusPx * (1f + 0.04f * p),
                currentAngle: e.Angle,
                swingDirection: e.SwingDir,
                arcLengthRadians: e.ArcLength,
                ellipseRotation: e.EllipseRot,
                scaleY: e.ScaleY,
                opacity: fade,
                petalBias01: e.PetalBias,
                seed: e.Seed,
                darkColor: JungleDark,
                limeColor: ToxicLime,
                magentaColor: PlanteraMagenta,
                coreColor: PetalCore
            );
        }

        sb.End();
    }
}
