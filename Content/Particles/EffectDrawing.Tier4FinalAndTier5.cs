#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? PhylacterySoulReapShader =>
        GetShader("helluvia01/Content/Effects/PhylacterySoulReap");

    public static Effect? SoulChainBeamShader =>
        GetShader("helluvia01/Content/Effects/SoulChainBeam");

    public static Effect? AshenCalamitySlashShader =>
        GetShader("helluvia01/Content/Effects/AshenCalamitySlash");

    public static readonly ParticleSystemStyle AshenCinderFlakeParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(18, 12, 14),
        MainColor = new Color(186, 36, 26),
        CoreColor = new Color(255, 148, 52),
        AlignToVelocity = false,
        AngularVelocity = 0.24f,
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle AshenFlameNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(18, 6, 8),
        MainColor = new Color(242, 74, 28),
        CoreColor = new Color(255, 232, 174),
        Lifetime = 15,
        Drag = 0.90f,
        StretchBySpeed = 6.2f
    };

    public static readonly ParticleSystemStyle AshenEmberSparkParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(24, 6, 8),
        MainColor = new Color(255, 118, 28),
        CoreColor = new Color(255, 244, 206),
        AlignToVelocity = false,
        AngularVelocity = 0.26f,
        BloomHalo = true,
        Lifetime = 19,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle PilebunkerSteamOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(34, 24, 18),
        MainColor = new Color(224, 198, 164),
        CoreColor = new Color(255, 246, 224),
        BloomHalo = false,
        Lifetime = 20,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle PilebunkerEmberNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(36, 12, 6),
        MainColor = new Color(255, 138, 28),
        CoreColor = new Color(255, 242, 184),
        Lifetime = 15,
        Drag = 0.90f,
        StretchBySpeed = 5.8f
    };

    public static readonly ParticleSystemStyle PilebunkerGearSparkParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(42, 22, 8),
        MainColor = new Color(255, 182, 54),
        CoreColor = new Color(255, 248, 214),
        AlignToVelocity = false,
        AngularVelocity = 0.25f,
        BloomHalo = true,
        Lifetime = 18,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle PhylacterySoulFlameParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(10, 14, 34),
        MainColor = new Color(46, 232, 214),
        CoreColor = new Color(188, 118, 255),
        BloomHalo = true,
        Lifetime = 20,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle PhylacterySoulNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(10, 12, 32),
        MainColor = new Color(64, 242, 224),
        CoreColor = new Color(235, 255, 252),
        Lifetime = 15,
        Drag = 0.90f,
        StretchBySpeed = 6.0f
    };

    public static readonly ParticleSystemStyle PhylacterySoulShardParticle = new()
    {
        Shape = ParticleShape.StarShard,
        DarkColor = new Color(16, 10, 42),
        MainColor = new Color(168, 92, 255),
        CoreColor = new Color(224, 255, 250),
        AlignToVelocity = false,
        AngularVelocity = 0.24f,
        BloomHalo = true,
        Lifetime = 19,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle PhylacteryVoidFlakeParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(8, 6, 22),
        MainColor = new Color(88, 214, 235),
        CoreColor = new Color(226, 248, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.22f,
        BloomHalo = false,
        Lifetime = 18,
        Drag = 0.92f
    };

    /// <summary>
    /// Рисует выделенный некромантский шейдер душевного пламени и разрывов (PhylacterySoulReap.fx)!
    /// </summary>
    public static void DrawPhylacterySoulSweep(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float overdrive01,
        float seed,
        Color voidColor,
        Color soulCyan,
        Color soulViolet,
        Color coreColor,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 8f)
            return;

        Effect? fx = PhylacterySoulReapShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.45f, 6.24f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.22f, 1.0f));
            fx.Parameters["uOverdrive"]?.SetValue(Math.Clamp(overdrive01, 0f, 1f));
            fx.Parameters["uDetailScale"]?.SetValue(Math.Clamp(radiusPx / 245f, 1.0f, 2.55f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidColor"]?.SetValue(voidColor.ToVector3());
            fx.Parameters["uSoulCyan"]?.SetValue(soulCyan.ToVector3());
            fx.Parameters["uSoulViolet"]?.SetValue(soulViolet.ToVector3());
            fx.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector3());

            float diam = radiusPx * 2.08f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        // Безопасный фоллбек до компиляции .fxb
        DrawCrimsonShadowSweep(
            sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians,
            ellipseRotation, scaleY, opacity, 0.45f + 0.25f * overdrive01, seed,
            voidColor, soulCyan, coreColor, transformMatrix
        );
    }

    /// <summary>
    /// Рисует мощную процедурную душевную цепь с переплетёнными звеньями и потоком эктоплазмы (SoulChainBeam.fx)!
    /// Полностью заменяет плоские тонкие нити.
    /// </summary>
    public static void DrawSoulChain(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 endWorld,
        Color darkColor,
        Color primaryColor,
        Color coreColor,
        float opacity = 1f,
        float sagPx = 12f,
        Color? secondaryViolet = null)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Vector2 delta = endWorld - startWorld;
        float totalDist = delta.Length();
        if (totalDist < 10f)
            return;

        Color violet = secondaryViolet ?? new Color(176, 98, 255);
        Effect? fx = SoulChainBeamShader;

        // Разбиваем дугу на 3-5 плавных звеньев-участков, чтобы цепь естественно изгибалась в 3D-полёте!
        int pieces = Math.Abs(sagPx) > 1.5f ? Math.Clamp((int)(totalDist / 72f), 2, 5) : 1;
        Vector2 perp = new Vector2(-delta.Y, delta.X) / totalDist;
        float time = Main.GlobalTimeWrappedHourly;

        Vector2 prev = startWorld;
        for (int i = 1; i <= pieces; i++)
        {
            float frac = i / (float)pieces;
            float arch = MathF.Sin(frac * MathHelper.Pi);
            float wave = MathF.Sin(frac * 7.0f - time * 10.0f) * 5.0f * arch;
            Vector2 cur = Vector2.Lerp(startWorld, endWorld, frac) + new Vector2(0f, sagPx * arch) + perp * wave;

            Vector2 seg = cur - prev;
            float segLen = seg.Length();
            if (segLen >= 4f)
            {
                float rot = seg.ToRotation();
                Vector2 mid = Vector2.Lerp(prev, cur, 0.5f);

                if (fx != null)
                {
                    fx.Parameters["uTime"]?.SetValue(time);
                    fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
                    fx.Parameters["uLengthPx"]?.SetValue(segLen);
                    fx.Parameters["uSeed"]?.SetValue(i * 4.7f);
                    fx.Parameters["uVoidColor"]?.SetValue(darkColor.ToVector3());
                    fx.Parameters["uSoulCyan"]?.SetValue(primaryColor.ToVector3());
                    fx.Parameters["uSoulViolet"]?.SetValue(violet.ToVector3());
                    fx.Parameters["uCoreColor"]?.SetValue(coreColor.ToVector3());

                    DrawShaderQuad(sb, fx, mid, rot, segLen + 8f, 34f);
                }
                else
                {
                    Texture2D rib = SoftBeamRibbon;
                    Vector2 ribOrig = new(0f, rib.Height * 0.5f);
                    Vector2 pScreen = prev - Main.screenPosition;
                    sb.Draw(rib, pScreen, null, Surface(darkColor, 0.92f * opacity), rot, ribOrig, new Vector2((segLen + 3f) / rib.Width, 12f / rib.Height), SpriteEffects.None, 0f);
                    sb.Draw(rib, pScreen, null, Emission(primaryColor, 0.92f * opacity), rot, ribOrig, new Vector2((segLen + 1f) / rib.Width, 6.5f / rib.Height), SpriteEffects.None, 0f);
                    sb.Draw(rib, pScreen, null, Emission(coreColor, 0.88f * opacity), rot, ribOrig, new Vector2(segLen / rib.Width, 2.5f / rib.Height), SpriteEffects.None, 0f);
                }
            }
            prev = cur;
        }
    }
}

/// <summary>
/// Система плавного инерционного после-шлейфа для Phylactery Greatscythe и 2 Душевных Серпов:
/// оставляет горящие бирюзово-фиолетовые дуги душевного пламени в воздухе на 13-15 тиков,
/// сплетая двойной крест и 360°-крутки в непрерывный кинематографический вихрь!
/// </summary>
public sealed class PhylacteryTrailAfterglowSystem : ModSystem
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
        public float Overdrive;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private const int Capacity = 32;
    private static readonly Entry[] _entries = new Entry[Capacity];
    private static int _cursor;

    private static readonly Color AbyssInk = new(8, 8, 22);
    private static readonly Color SoulCyan = new(56, 238, 224);
    private static readonly Color SoulViolet = new(176, 98, 255);
    private static readonly Color SoulWhite = new(235, 255, 252);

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
        float overdrive,
        float seed,
        int maxAge = 14)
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
            Overdrive = Math.Clamp(overdrive, 0f, 1f),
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
            if (_entries[i].Active)
            {
                any = true;
                break;
            }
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
            float fade = MathF.Pow(1f - p, 1.45f) * e.StartOpacity;
            if (fade <= 0.01f)
                continue;

            Vector2 pivot = e.FallbackPivot;
            if (e.OwnerWhoAmI >= 0 && e.OwnerWhoAmI < Main.maxPlayers && Main.player[e.OwnerWhoAmI].active)
                pivot = Main.player[e.OwnerWhoAmI].MountedCenter;

            EffectDrawing.DrawPhylacterySoulSweep(
                sb,
                pivotWorld: pivot,
                radiusPx: e.RadiusPx * (1f + 0.05f * p),
                currentAngle: e.Angle,
                swingDirection: e.SwingDir,
                arcLengthRadians: e.ArcLength,
                ellipseRotation: e.EllipseRot,
                scaleY: e.ScaleY,
                opacity: fade * 0.72f,
                overdrive01: e.Overdrive * (1f - 0.35f * p),
                seed: e.Seed,
                voidColor: AbyssInk,
                soulCyan: SoulCyan,
                soulViolet: SoulViolet,
                coreColor: SoulWhite
            );
        }

        sb.End();
    }
}


public static partial class EffectDrawing
{
    /// <summary>
    /// Рисует пепельно-оранжево-тёмно-алый шейдерный шлейф катаны (AshenCalamitySlash.fx)
    /// с автоматическим масштабированием детализации uDetailScale под любой радиус удара!
    /// </summary>
    public static void DrawAshenCalamitySweep(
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
        Color ashDark,
        Color deepCrimson,
        Color burntOrange,
        Color emberCore,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 8f)
            return;

        Effect? fx = AshenCalamitySlashShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.45f, 6.24f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.22f, 1.0f));
            fx.Parameters["uDetailScale"]?.SetValue(Math.Clamp(radiusPx / 240f, 1.0f, 2.75f));
            fx.Parameters["uHeat"]?.SetValue(Math.Clamp(heat01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAshDark"]?.SetValue(ashDark.ToVector3());
            fx.Parameters["uDeepCrimson"]?.SetValue(deepCrimson.ToVector3());
            fx.Parameters["uBurntOrange"]?.SetValue(burntOrange.ToVector3());
            fx.Parameters["uEmberCore"]?.SetValue(emberCore.ToVector3());

            float diam = radiusPx * 2.08f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(
            sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians,
            ellipseRotation, scaleY, opacity * 0.78f, 0.35f, seed,
            ashDark, deepCrimson, burntOrange, transformMatrix
        );
    }
}

/// <summary>
/// Инерционный после-шлейф для Ashen Calamity Katana (держит пепельно-алые разрезы в воздухе на 13 тиков).
/// </summary>
public sealed class AshenTrailAfterglowSystem : ModSystem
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
        public float Heat;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private const int Capacity = 28;
    private static readonly Entry[] _entries = new Entry[Capacity];
    private static int _cursor;

    private static readonly Color AshDark = new(4, 1, 3);
    private static readonly Color DeepCrimson = new(238, 16, 30);
    private static readonly Color BurntOrange = new(255, 114, 26);
    private static readonly Color EmberCore = new(255, 240, 192);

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
        float heat,
        float seed,
        int maxAge = 13)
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
            Heat = Math.Clamp(heat, 0f, 1f),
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
            if (_entries[i].Active)
            {
                any = true;
                break;
            }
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
            float fade = MathF.Pow(1f - p, 1.50f) * e.StartOpacity * 0.72f;
            if (fade <= 0.01f)
                continue;

            Vector2 pivot = e.FallbackPivot;
            if (e.OwnerWhoAmI >= 0 && e.OwnerWhoAmI < Main.maxPlayers && Main.player[e.OwnerWhoAmI].active)
                pivot = Main.player[e.OwnerWhoAmI].MountedCenter;

            EffectDrawing.DrawAshenCalamitySweep(
                sb,
                pivotWorld: pivot,
                radiusPx: e.RadiusPx * (1f + 0.04f * p),
                currentAngle: e.Angle,
                swingDirection: e.SwingDir,
                arcLengthRadians: e.ArcLength,
                ellipseRotation: e.EllipseRot,
                scaleY: e.ScaleY,
                opacity: fade,
                heat01: e.Heat * (1f - 0.35f * p),
                seed: e.Seed,
                ashDark: AshDark,
                deepCrimson: DeepCrimson,
                burntOrange: BurntOrange,
                emberCore: EmberCore
            );
        }

        sb.End();
    }
}
