#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? ShadowStepSlashShader =>
        GetShader("helluvia01/Content/Effects/ShadowStepSlash");

    public static Effect? ShadowStepAuraShader =>
        GetShader("helluvia01/Content/Effects/ShadowStepAura");

    public static Effect? ShadowStepBlinkRiftShader =>
        GetShader("helluvia01/Content/Effects/ShadowStepBlinkRift");

    public static readonly ParticleSystemStyle ShadowStepDarkFlakeParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(3, 3, 6),
        MainColor = new Color(32, 38, 50),
        CoreColor = new Color(165, 180, 202),
        AlignToVelocity = false,
        AngularVelocity = 0.16f,
        BloomHalo = false,
        Lifetime = 28,
        Drag = 0.94f
    };

    public static readonly ParticleSystemStyle ShadowStepSilverNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(4, 4, 8),
        MainColor = new Color(156, 174, 198),
        CoreColor = new Color(240, 246, 255),
        Lifetime = 16,
        Drag = 0.90f,
        StretchBySpeed = 6.2f
    };

    public static readonly ParticleSystemStyle ShadowStepBlackNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(2, 2, 5),
        MainColor = new Color(6, 7, 13),
        CoreColor = new Color(76, 88, 108),
        BloomHalo = false,
        Lifetime = 17,
        Drag = 0.90f,
        StretchBySpeed = 7.4f
    };

    /// <summary>
    /// Выпускает сочный веер чёрных игл (SpawnParallaxNeedleWave в угольно-чёрных тонах + ShadowStepBlackNeedleParticle)!
    /// </summary>
    public static void SpawnShadowBlackNeedleWave(
        Vector2 originWorld,
        int count,
        float minSpeed,
        float maxSpeed,
        float lengthScale = 1.25f,
        float? coneAngle = null,
        float coneSpread = MathHelper.TwoPi)
    {
        if (Main.dedServ || count <= 0)
            return;

        SpawnParallaxNeedleWave(
            originWorld,
            count: count,
            minSpeed: minSpeed,
            maxSpeed: maxSpeed,
            glowColor: new Color(5, 6, 12),
            coreColor: new Color(54, 64, 82),
            drag: 0.89f,
            minLife: 8,
            maxLife: 17,
            lengthScale: lengthScale,
            coneAngle: coneAngle,
            coneSpread: coneSpread
        );

        int darkCount = Math.Max(3, count / 2);
        for (int i = 0; i < darkCount; i++)
        {
            float ang = coneAngle.HasValue
                ? coneAngle.Value + Main.rand.NextFloat(-coneSpread * 0.5f, coneSpread * 0.5f)
                : Main.rand.NextFloat(MathHelper.TwoPi);
            float spd = Main.rand.NextFloat(minSpeed * 0.42f, maxSpeed * 0.52f);
            ParticleSystem.Spawn(
                ShadowStepBlackNeedleParticle,
                originWorld + Main.rand.NextVector2Circular(8f, 8f),
                ang.ToRotationVector2() * spd,
                scaleMult: Main.rand.NextFloat(0.85f, 1.38f) * lengthScale,
                lifetimeOverride: Main.rand.Next(12, 19)
            );
        }
    }

    public static readonly ParticleSystemStyle ShadowStepVoidOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(2, 2, 4),
        MainColor = new Color(22, 26, 36),
        CoreColor = new Color(118, 134, 156),
        BloomHalo = false,
        Lifetime = 26,
        Drag = 0.93f
    };

    /// <summary>
    /// Рисует объёмный чернильно-дымовой шлейф тьмы Shadow Step (ShadowStepSlash.fx)
    /// с поддержкой медленного разлёта клубами дыма (disperse01)!
    /// </summary>
    public static void DrawShadowStepSlash(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float disperse01,
        float awakened01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 8f)
            return;

        Color voidBlack = new(2, 2, 5);
        Color slateSmoke = new(38, 45, 58);
        Color ashMist = new(150, 166, 188);
        Color silverRim = new(238, 246, 255);

        Effect? fx = ShadowStepSlashShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.45f, 6.24f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.22f, 1.0f));
            fx.Parameters["uDetailScale"]?.SetValue(Math.Clamp(radiusPx / 245f, 1.0f, 2.25f));
            fx.Parameters["uDisperse"]?.SetValue(Math.Clamp(disperse01, 0f, 1f));
            fx.Parameters["uAwakened"]?.SetValue(Math.Clamp(awakened01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidBlack"]?.SetValue(voidBlack.ToVector3());
            fx.Parameters["uSlateSmoke"]?.SetValue(slateSmoke.ToVector3());
            fx.Parameters["uAshMist"]?.SetValue(ashMist.ToVector3());
            fx.Parameters["uSilverRim"]?.SetValue(silverRim.ToVector3());

            float diam = radiusPx * 2.12f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(
            sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians,
            ellipseRotation, scaleY, opacity * 0.85f, 0.4f, seed,
            voidBlack, slateSmoke, silverRim, transformMatrix
        );
    }

    /// <summary>
    /// Рисует живой клуб/мантию тьмы Дементора (ShadowStepAura.fx) — для ауры игрока,
    /// локонов дыма с клинков в Awakening и теневых клонов!
    /// </summary>
    public static void DrawShadowStepDementorAura(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float rotation,
        float opacity,
        float disperse01,
        Vector2 flowDir,
        float intensity01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 6f)
            return;

        Color voidBlack = new(2, 2, 5);
        Color slateSmoke = new(40, 48, 62);
        Color ashMist = new(148, 165, 188);

        Effect? fx = ShadowStepAuraShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uDisperse"]?.SetValue(Math.Clamp(disperse01, 0f, 1f));
            fx.Parameters["uFlowDirX"]?.SetValue(flowDir.X);
            fx.Parameters["uFlowDirY"]?.SetValue(flowDir.Y);
            fx.Parameters["uIntensity"]?.SetValue(Math.Clamp(intensity01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidBlack"]?.SetValue(voidBlack.ToVector3());
            fx.Parameters["uSlateSmoke"]?.SetValue(slateSmoke.ToVector3());
            fx.Parameters["uAshMist"]?.SetValue(ashMist.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Surface(voidBlack, opacity * 0.80f),
            rotation, bloom.Size() * 0.5f, diameterPx / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует коридор бурлящей тьмы с ледяным серебряным разрезом посередине (ShadowStepBlinkRift.fx)!
    /// </summary>
    public static void DrawShadowStepBlinkRift(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        float widthPx,
        float opacity,
        float age01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Vector2 delta = endWorld - startWorld;
        float len = delta.Length();
        if (len < 16f)
            return;

        float rot = delta.ToRotation();
        Vector2 mid = Vector2.Lerp(startWorld, endWorld, 0.5f);

        Color voidBlack = new(2, 2, 5);
        Color slateSmoke = new(42, 50, 64);
        Color ashMist = new(156, 174, 198);
        Color silverRim = new(242, 248, 255);

        Effect? fx = ShadowStepBlinkRiftShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uAge01"]?.SetValue(Math.Clamp(age01, 0f, 1f));
            fx.Parameters["uLengthPx"]?.SetValue(len);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidBlack"]?.SetValue(voidBlack.ToVector3());
            fx.Parameters["uSlateSmoke"]?.SetValue(slateSmoke.ToVector3());
            fx.Parameters["uAshMist"]?.SetValue(ashMist.ToVector3());
            fx.Parameters["uSilverRim"]?.SetValue(silverRim.ToVector3());

            DrawShaderQuad(sb, fx, mid, rot, len * 1.06f, widthPx, transformMatrix);
            return;
        }

        DrawLiquidElementArc(sb, mid, rot, len, widthPx * 0.72f, opacity, seed, voidBlack, slateSmoke, silverRim, 10f, 1.35f, 0.5f, transformMatrix);
    }
}

/// <summary>
/// Долгоживущая система после-шлейфов тьмы Shadow Step:
/// держит разрезы тьмы в воздухе и МЕДЛЕННО раздувает/разрывает их на завивающиеся клубы дыма (uDisperse 0 -> 1)!
/// </summary>
public sealed class ShadowStepAfterglowSystem : ModSystem
{
    private struct SlashEntry
    {
        public bool Active;
        public Vector2 PivotWorld;
        public Vector2 DriftVel;
        public float RadiusPx;
        public float Angle;
        public float AngularDrift;
        public int SwingDir;
        public float ArcLength;
        public float EllipseRot;
        public float ScaleY;
        public float StartOpacity;
        public float Awakened;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct PlumeEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public Vector2 Vel;
        public float StartDiam;
        public float EndDiam;
        public float Rotation;
        public float RotSpeed;
        public Vector2 FlowDir;
        public float StartOpacity;
        public float Intensity;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct RiftEntry
    {
        public bool Active;
        public Vector2 StartWorld;
        public Vector2 EndWorld;
        public float BaseWidth;
        public float StartOpacity;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private const int SlashCap = 36;
    private const int PlumeCap = 120;
    private const int RiftCap = 24;

    private static readonly SlashEntry[] _slashes = new SlashEntry[SlashCap];
    private static readonly PlumeEntry[] _plumes = new PlumeEntry[PlumeCap];
    private static readonly RiftEntry[] _rifts = new RiftEntry[RiftCap];
    private static int _slashCursor;
    private static int _plumeCursor;
    private static int _riftCursor;

    public static void EmitSlash(
        Vector2 pivotWorld,
        Vector2 driftVel,
        float radiusPx,
        float angle,
        float angularDrift,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float startOpacity,
        float awakened01,
        float seed,
        int maxAge = 36)
    {
        if (Main.dedServ || startOpacity <= 0.02f)
            return;

        _slashes[_slashCursor] = new SlashEntry
        {
            Active = true,
            PivotWorld = pivotWorld,
            DriftVel = driftVel,
            RadiusPx = radiusPx,
            Angle = angle,
            AngularDrift = angularDrift,
            SwingDir = swingDir,
            ArcLength = arcLength,
            EllipseRot = ellipseRot,
            ScaleY = scaleY,
            StartOpacity = Math.Clamp(startOpacity, 0f, 1f),
            Awakened = Math.Clamp(awakened01, 0f, 1f),
            Seed = seed,
            Age = 0,
            MaxAge = Math.Max(8, maxAge)
        };
        _slashCursor = (_slashCursor + 1) % SlashCap;
    }

    public static void EmitSmokePlume(
        Vector2 posWorld,
        Vector2 vel,
        float startDiam,
        float endDiam,
        Vector2 flowDir,
        float startOpacity = 0.88f,
        float intensity = 0.85f,
        int maxAge = 34)
    {
        if (Main.dedServ || startOpacity <= 0.02f)
            return;

        _plumes[_plumeCursor] = new PlumeEntry
        {
            Active = true,
            PosWorld = posWorld,
            Vel = vel,
            StartDiam = startDiam,
            EndDiam = endDiam,
            Rotation = Main.rand.NextFloat(MathHelper.TwoPi),
            RotSpeed = Main.rand.NextFloat(-0.035f, 0.035f),
            FlowDir = flowDir,
            StartOpacity = Math.Clamp(startOpacity, 0f, 1f),
            Intensity = Math.Clamp(intensity, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(8, maxAge)
        };
        _plumeCursor = (_plumeCursor + 1) % PlumeCap;
    }

    public static void EmitBlinkRift(
        Vector2 startWorld,
        Vector2 endWorld,
        float baseWidth = 148f,
        float startOpacity = 0.96f,
        int maxAge = 36)
    {
        if (Main.dedServ || startOpacity <= 0.02f)
            return;

        _rifts[_riftCursor] = new RiftEntry
        {
            Active = true,
            StartWorld = startWorld,
            EndWorld = endWorld,
            BaseWidth = baseWidth,
            StartOpacity = Math.Clamp(startOpacity, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _riftCursor = (_riftCursor + 1) % RiftCap;
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_slashes, 0, _slashes.Length);
        Array.Clear(_plumes, 0, _plumes.Length);
        Array.Clear(_rifts, 0, _rifts.Length);
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < SlashCap; i++)
        {
            if (!_slashes[i].Active) continue;
            _slashes[i].Age++;
            _slashes[i].PivotWorld += _slashes[i].DriftVel;
            _slashes[i].DriftVel *= 0.94f;
            _slashes[i].Angle += _slashes[i].AngularDrift;
            _slashes[i].AngularDrift *= 0.90f;
            if (_slashes[i].Age >= _slashes[i].MaxAge)
                _slashes[i].Active = false;
        }

        for (int i = 0; i < PlumeCap; i++)
        {
            if (!_plumes[i].Active) continue;
            _plumes[i].Age++;
            _plumes[i].PosWorld += _plumes[i].Vel;
            // Медленный дрейф клубов дыма вверх с мягким затуханием скорости!
            _plumes[i].Vel = new Vector2(_plumes[i].Vel.X * 0.93f, _plumes[i].Vel.Y * 0.93f - 0.045f);
            _plumes[i].Rotation += _plumes[i].RotSpeed;
            if (_plumes[i].Age >= _plumes[i].MaxAge)
                _plumes[i].Active = false;
        }

        for (int i = 0; i < RiftCap; i++)
        {
            if (!_rifts[i].Active) continue;
            _rifts[i].Age++;
            if (_rifts[i].Age >= _rifts[i].MaxAge)
                _rifts[i].Active = false;
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < SlashCap && !any; i++) if (_slashes[i].Active) any = true;
        for (int i = 0; i < PlumeCap && !any; i++) if (_plumes[i].Active) any = true;
        for (int i = 0; i < RiftCap && !any; i++) if (_rifts[i].Active) any = true;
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

        // 1. Клубящиеся локоны и ауры дыма Дементора (с клинков, рывков и клонов)
        for (int i = 0; i < PlumeCap; i++)
        {
            ref readonly PlumeEntry e = ref _plumes[i];
            if (!e.Active) continue;
            float p = Math.Clamp(e.Age / (float)e.MaxAge, 0f, 1f);
            float diam = MathHelper.Lerp(e.StartDiam, e.EndDiam, 1f - MathF.Pow(1f - p, 1.6f));
            float op = e.StartOpacity * MathF.Sin(MathF.Min(1f, p * 5f) * MathHelper.PiOver2) * MathF.Pow(1f - p, 1.15f);
            if (op <= 0.01f) continue;

            EffectDrawing.DrawShadowStepDementorAura(
                sb, e.PosWorld, diam, e.Rotation, op, disperse01: p,
                flowDir: e.FlowDir, intensity01: e.Intensity, seed: e.Seed
            );
        }

        // 2. Разрезанные коридоры тьмы после Shadow Blink и выпадов клонов
        for (int i = 0; i < RiftCap; i++)
        {
            ref readonly RiftEntry r = ref _rifts[i];
            if (!r.Active) continue;
            float p = Math.Clamp(r.Age / (float)r.MaxAge, 0f, 1f);
            float op = r.StartOpacity * MathF.Pow(1f - p, 1.10f);
            float w = r.BaseWidth * (1f + 0.38f * p);
            if (op <= 0.01f) continue;

            EffectDrawing.DrawShadowStepBlinkRift(sb, r.StartWorld, r.EndWorld, w, op, age01: p, seed: r.Seed);
        }

        // 3. Медленно разлетающиеся чернильно-дымовые шлейфы разрезов!
        for (int i = 0; i < SlashCap; i++)
        {
            ref readonly SlashEntry s = ref _slashes[i];
            if (!s.Active) continue;
            float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
            float op = s.StartOpacity * MathF.Pow(1f - p, 1.05f);
            if (op <= 0.01f) continue;

            EffectDrawing.DrawShadowStepSlash(
                sb,
                pivotWorld: s.PivotWorld,
                radiusPx: s.RadiusPx * (1f + 0.14f * p),
                currentAngle: s.Angle,
                swingDirection: s.SwingDir,
                arcLengthRadians: s.ArcLength,
                ellipseRotation: s.EllipseRot,
                scaleY: s.ScaleY,
                opacity: op,
                disperse01: p,
                awakened01: s.Awakened,
                seed: s.Seed
            );
        }

        sb.End();
    }
}
