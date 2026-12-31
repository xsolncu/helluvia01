#nullable enable
using System;
using helluvia01.Content.Mechanics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? CelestialArsenalTrailShader =>
        GetShader("helluvia01/Content/Effects/CelestialArsenalTrail");

    public static Effect? CelestialArsenalConeShader =>
        GetShader("helluvia01/Content/Effects/CelestialArsenalCone");

    public static readonly ParticleSystemStyle PantheonSolarSparkParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(26, 7, 3),
        MainColor = new Color(255, 134, 24),
        CoreColor = new Color(255, 244, 196),
        AlignToVelocity = false,
        AngularVelocity = 0.24f,
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle PantheonVortexNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(4, 16, 22),
        MainColor = new Color(46, 232, 248),
        CoreColor = new Color(226, 254, 255),
        Lifetime = 15,
        Drag = 0.90f,
        StretchBySpeed = 7.2f
    };

    public static readonly ParticleSystemStyle PantheonNebulaOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(18, 5, 28),
        MainColor = new Color(236, 74, 255),
        CoreColor = new Color(254, 226, 255),
        BloomHalo = false,
        Lifetime = 20,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle PantheonStardustStarParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(6, 12, 32),
        MainColor = new Color(92, 206, 255),
        CoreColor = new Color(236, 248, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.28f,
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.93f
    };

    public static readonly ParticleSystemStyle PantheonLuminiteCrystalParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(4, 20, 16),
        MainColor = new Color(72, 250, 178),
        CoreColor = new Color(234, 255, 244),
        AlignToVelocity = false,
        AngularVelocity = 0.22f,
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.93f
    };

    public static ParticleSystemStyle GetPantheonParticleStyle(PantheonWeaponForm form) => form switch
    {
        PantheonWeaponForm.SolarGreatsword => PantheonSolarSparkParticle,
        PantheonWeaponForm.VortexSpear => PantheonVortexNeedleParticle,
        PantheonWeaponForm.NebulaDualSwords => PantheonNebulaOrbParticle,
        PantheonWeaponForm.StardustScythe => PantheonStardustStarParticle,
        _ => PantheonLuminiteCrystalParticle
    };

    /// <summary>
    /// Рисует 5-цветный HD-шлейф CelestialArsenalTrail.fx с уникальными микродеталями выбранной формы!
    /// </summary>
    public static void DrawCelestialArsenalTrail(
        SpriteBatch sb,
        PantheonWeaponForm form,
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

        ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(form);
        Effect? fx = CelestialArsenalTrailShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity * 0.78f, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.22f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.22f, 1.0f));
            fx.Parameters["uIntensity"]?.SetValue(Math.Clamp(intensity01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uDetailWeights"]?.SetValue(prof.DetailWeights);
            fx.Parameters["uDarkCol"]?.SetValue(prof.DarkColor.ToVector3());
            fx.Parameters["uMidCol"]?.SetValue(prof.MidColor.ToVector3());
            fx.Parameters["uBrightCol"]?.SetValue(prof.BrightColor.ToVector3());
            fx.Parameters["uCoreCol"]?.SetValue(prof.CoreColor.ToVector3());

            float diam = radiusPx * 2.12f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(
            sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians,
            ellipseRotation, scaleY, opacity * 0.85f, intensity01, seed,
            prof.DarkColor, prof.BrightColor, prof.CoreColor, transformMatrix
        );
    }

    /// <summary>
    /// Рисует 5-цветный широкий конус / пробивающий луч CelestialArsenalCone.fx!
    /// </summary>
    public static void DrawCelestialArsenalCone(
        SpriteBatch sb,
        PantheonWeaponForm form,
        Vector2 originWorld,
        float rotation,
        float lengthPx,
        float coneHalfAngleRad,
        float progress01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || lengthPx <= 24f)
            return;

        ref readonly PantheonFormProfile prof = ref PantheonArsenalCatalog.Get(form);
        float widthPx = lengthPx * 1.06f;
        float heightPx = lengthPx * MathF.Max(0.36f, MathF.Sin(Math.Clamp(coneHalfAngleRad, 0.14f, 1.10f)) * 2.18f);
        Vector2 centerWorld = originWorld + rotation.ToRotationVector2() * (lengthPx * 0.48f);

        Effect? fx = CelestialArsenalConeShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity * 0.78f, 0f, 1f));
            fx.Parameters["uProgress"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uConeHalfAngle"]?.SetValue(Math.Clamp(coneHalfAngleRad, 0.14f, 1.10f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uDetailWeights"]?.SetValue(prof.DetailWeights);
            fx.Parameters["uDarkCol"]?.SetValue(prof.DarkColor.ToVector3());
            fx.Parameters["uMidCol"]?.SetValue(prof.MidColor.ToVector3());
            fx.Parameters["uBrightCol"]?.SetValue(prof.BrightColor.ToVector3());
            fx.Parameters["uCoreCol"]?.SetValue(prof.CoreColor.ToVector3());

            DrawShaderQuad(sb, fx, centerWorld, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        DrawLiquidElementArc(sb, centerWorld, rotation, lengthPx, heightPx * 0.42f, opacity, seed, prof.DarkColor, prof.BrightColor, prof.CoreColor, 14f, 1.2f, 0.85f, transformMatrix);
    }
}

/// <summary>
/// Затухающие статические после-шлейфы и конусы Sovereign's Pantheon (все 5 цветов, ZERO дрейфа)!
/// </summary>
public sealed class PantheonAfterglowSystem : ModSystem
{
    private struct SlashEntry
    {
        public bool Active;
        public PantheonWeaponForm Form;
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

    private struct ConeEntry
    {
        public bool Active;
        public PantheonWeaponForm Form;
        public Vector2 OriginWorld;
        public float Rotation;
        public float LengthPx;
        public float HalfAngle;
        public float StartOpacity;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private const int SlashCap = 48;
    private const int ConeCap = 16;

    private static readonly SlashEntry[] _slashes = new SlashEntry[SlashCap];
    private static readonly ConeEntry[] _cones = new ConeEntry[ConeCap];
    private static int _slashCur, _coneCur;

    public static void EmitSlash(
        PantheonWeaponForm form,
        Vector2 pivotWorld,
        float radiusPx,
        float angle,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float opacity = 0.56f,
        float intensity = 0.90f,
        int maxAge = 15)
    {
        if (Main.dedServ || opacity <= 0.02f)
            return;

        _slashes[_slashCur] = new SlashEntry
        {
            Active = true,
            Form = form,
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

    public static void EmitCone(
        PantheonWeaponForm form,
        Vector2 originWorld,
        float rotation,
        float lengthPx,
        float halfAngle,
        float opacity = 0.62f,
        int maxAge = 16)
    {
        if (Main.dedServ || opacity <= 0.02f)
            return;

        _cones[_coneCur] = new ConeEntry
        {
            Active = true,
            Form = form,
            OriginWorld = originWorld,
            Rotation = rotation,
            LengthPx = lengthPx,
            HalfAngle = halfAngle,
            StartOpacity = Math.Clamp(opacity, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(6, maxAge)
        };
        _coneCur = (_coneCur + 1) % ConeCap;
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_slashes, 0, _slashes.Length);
        Array.Clear(_cones, 0, _cones.Length);
    }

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
        for (int i = 0; i < ConeCap; i++)
        {
            if (!_cones[i].Active) continue;
            _cones[i].Age++;
            if (_cones[i].Age >= _cones[i].MaxAge)
                _cones[i].Active = false;
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < SlashCap && !any; i++) if (_slashes[i].Active) any = true;
        for (int i = 0; i < ConeCap && !any; i++) if (_cones[i].Active) any = true;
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

        for (int i = 0; i < ConeCap; i++)
        {
            ref readonly ConeEntry c = ref _cones[i];
            if (!c.Active) continue;
            float p = Math.Clamp(c.Age / (float)c.MaxAge, 0f, 1f);
            float op = c.StartOpacity * MathF.Pow(1f - p, 1.25f);
            if (op <= 0.01f) continue;

            EffectDrawing.DrawCelestialArsenalCone(
                sb, c.Form, c.OriginWorld, c.Rotation, c.LengthPx, c.HalfAngle,
                0.35f + 0.65f * p, op, c.Seed
            );
        }

        for (int i = 0; i < SlashCap; i++)
        {
            ref readonly SlashEntry s = ref _slashes[i];
            if (!s.Active) continue;
            float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
            float op = s.StartOpacity * MathF.Pow(1f - p, 1.30f);
            if (op <= 0.01f) continue;

            EffectDrawing.DrawCelestialArsenalTrail(
                sb, s.Form, s.PivotWorld, s.RadiusPx, s.Angle, s.SwingDir,
                s.ArcLength, s.EllipseRot, s.ScaleY, op, s.Intensity * (1f - 0.30f * p), s.Seed
            );
        }

        sb.End();
    }
}

/// <summary>
/// Краткие визуальные дуги цепных вихревых молний (от Эхо Копья Vortex и Триады Storm Conductor).
/// </summary>
public sealed class PantheonChainArcSystem : ModSystem
{
    private struct ArcEntry
    {
        public bool Active;
        public Vector2 From;
        public Vector2 To;
        public Color GlowColor;
        public Color CoreColor;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private const int Cap = 28;
    private static readonly ArcEntry[] _arcs = new ArcEntry[Cap];
    private static int _cur;

    public static void EmitArc(Vector2 from, Vector2 to, Color glow, Color core, int maxAge = 10)
    {
        if (Main.dedServ)
            return;
        _arcs[_cur] = new ArcEntry
        {
            Active = true,
            From = from,
            To = to,
            GlowColor = glow,
            CoreColor = core,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(4, maxAge)
        };
        _cur = (_cur + 1) % Cap;
    }

    public override void OnWorldUnload() => Array.Clear(_arcs, 0, _arcs.Length);

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;
        for (int i = 0; i < Cap; i++)
        {
            if (!_arcs[i].Active) continue;
            _arcs[i].Age++;
            if (_arcs[i].Age >= _arcs[i].MaxAge)
                _arcs[i].Active = false;
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;
        bool any = false;
        for (int i = 0; i < Cap && !any; i++) if (_arcs[i].Active) any = true;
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

        Color dark = new(4, 16, 22);
        for (int i = 0; i < Cap; i++)
        {
            ref readonly ArcEntry a = ref _arcs[i];
            if (!a.Active) continue;
            float fade = 1f - Math.Clamp(a.Age / (float)a.MaxAge, 0f, 1f);
            EffectDrawing.DrawUltraHDLightning(
                sb, a.From - Main.screenPosition, a.To - Main.screenPosition,
                seed: a.Seed + MathF.Floor(Main.GlobalTimeWrappedHourly * 28f) * 3.7f,
                thicknessPx: 2.2f * fade, maxDisplacementPx: 18f, opacity: 0.90f * fade,
                darkShadowColor: dark, primaryGlowColor: a.GlowColor, coreColor: a.CoreColor, spawnBranches: false
            );
        }

        sb.End();
    }
}
