#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? ElysianGreataxeSlashShader =>
        GetShader("helluvia01/Content/Effects/ElysianGreataxeSlash");

    public static Effect? ElysianCrescent3DShader =>
        GetShader("helluvia01/Content/Effects/ElysianCrescent3D");

    public static readonly ParticleSystemStyle ElysianSolarFirePlumeParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(150, 16, 4),
        MainColor = new Color(255, 114, 12),
        CoreColor = new Color(255, 246, 186),
        BloomHalo = false,
        Lifetime = 20,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle ElysianEmberFlakeParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(138, 16, 4),
        MainColor = new Color(255, 136, 14),
        CoreColor = new Color(255, 250, 212),
        AlignToVelocity = false,
        AngularVelocity = 0.25f,
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle ElysianEmeraldSparkParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(165, 28, 6),
        MainColor = new Color(255, 178, 22),
        CoreColor = new Color(255, 252, 220),
        BloomHalo = false,
        Lifetime = 18,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle ElysianHolyNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(145, 16, 4),
        MainColor = new Color(255, 152, 16),
        CoreColor = new Color(255, 252, 224),
        Lifetime = 16,
        Drag = 0.90f,
        StretchBySpeed = 7.2f
    };

    /// <summary>
    /// Рисует испепеляющий шлейф солнечного пламени с горящей кромкой (ElysianGreataxeSlash.fx)!
    /// </summary>
    public static void DrawElysianGreataxeSlash(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float surge01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color deepCrimson = new(150, 14, 2);
        Color blazingRed = new(235, 46, 4);
        Color solarOrange = new(255, 134, 10);
        Color solarGold = new(255, 218, 38);
        Color whiteCore = new(255, 253, 224);

        Effect? fx = ElysianGreataxeSlashShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.24f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.22f, 1.0f));
            fx.Parameters["uSurge"]?.SetValue(Math.Clamp(surge01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uDeepCrimson"]?.SetValue(deepCrimson.ToVector3());
            fx.Parameters["uBlazingRed"]?.SetValue(blazingRed.ToVector3());
            fx.Parameters["uSolarOrange"]?.SetValue(solarOrange.ToVector3());
            fx.Parameters["uSolarGold"]?.SetValue(solarGold.ToVector3());
            fx.Parameters["uWhiteCore"]?.SetValue(whiteCore.ToVector3());

            float diam = radiusPx * 2.12f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawProfanedHolySlash(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity, surge01, seed, transformMatrix);
    }

    /// <summary>
    /// Рисует живой огненно-солнечный полумесяц с рваными лентами пламени и 4-лучевыми звёздами (ElysianCrescent3D.fx)!
    /// </summary>
    public static void DrawElysianCrescent3D(
        SpriteBatch sb,
        Vector2 worldCenter,
        float sizePx,
        float rotation,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || sizePx <= 16f)
            return;

        Color deepCrimson = new(150, 14, 2);
        Color blazingRed = new(235, 46, 4);
        Color solarOrange = new(255, 134, 10);
        Color solarGold = new(255, 218, 38);
        Color whiteCore = new(255, 253, 224);

        Effect? fx = ElysianCrescent3DShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uDeepCrimson"]?.SetValue(deepCrimson.ToVector3());
            fx.Parameters["uBlazingRed"]?.SetValue(blazingRed.ToVector3());
            fx.Parameters["uSolarOrange"]?.SetValue(solarOrange.ToVector3());
            fx.Parameters["uSolarGold"]?.SetValue(solarGold.ToVector3());
            fx.Parameters["uWhiteCore"]?.SetValue(whiteCore.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, sizePx, sizePx, transformMatrix);
            return;
        }

        DrawElysianGreataxeSlash(sb, worldCenter, sizePx * 0.48f, rotation + 1.15f, 1, 2.4f, rotation, 0.85f, opacity, 1.0f, seed, transformMatrix);
    }
}

/// <summary>
/// Хранит затухающие солнечные шлейфы, выжженные солнечным пламенем области после BLITZ (без столба-лазера!)
/// и раскалённые швы финального разреза после SPIN!
/// </summary>
public sealed class ElysianAfterglowSystem : ModSystem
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
        public float Surge;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct AreaMarkEntry
    {
        public bool Active;
        public Vector2 CenterWorld;
        public float RadiusPx;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct RiftCutEntry
    {
        public bool Active;
        public Vector2 FromWorld;
        public Vector2 ToWorld;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private static readonly Color DeepCrimson = new(150, 14, 2);
    private static readonly Color BlazingRed = new(235, 46, 4);
    private static readonly Color SolarOrange = new(255, 134, 10);
    private static readonly Color SolarGold = new(255, 218, 38);
    private static readonly Color WhiteCore = new(255, 253, 224);

    private static readonly EffectDrawing.BurningShockwaveProfile BlitzScorchWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = WhiteCore,
            MidColor = SolarOrange,
            TrailColor = DeepCrimson,
            StartRadiusPx = 28f,
            MaxRadiusPx = 260f,
            EdgeThicknessPx = 24f,
            TrailLengthPx = 105f,
            EdgeJaggednessPx = 20f,
            NoiseFrequency = 9.0f,
            TrailTurbulence = 0.74f,
            FlowSpeed = 6.8f,
            ExpandEasePower = 2.08f
        };

    private const int SlashCap = 40;
    private const int MarkCap = 8;
    private const int CutCap = 8;

    private static readonly SlashEntry[] _slashes = new SlashEntry[SlashCap];
    private static readonly AreaMarkEntry[] _marks = new AreaMarkEntry[MarkCap];
    private static readonly RiftCutEntry[] _cuts = new RiftCutEntry[CutCap];
    private static int _slashCur, _markCur, _cutCur;

    public static void EmitSlash(
        Vector2 pivotWorld,
        float radiusPx,
        float angle,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float opacity = 0.80f,
        float surge = 0.94f,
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
            Surge = Math.Clamp(surge, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(6, maxAge)
        };
        _slashCur = (_slashCur + 1) % SlashCap;
    }

    /// <summary>
    /// Помечает область выжженной печатью испепеляющего солнечного пламени (БЕЗ странного вертикального столба-лазера!).
    /// </summary>
    public static void EmitAreaMark(Vector2 centerWorld, float radiusPx = 195f, int maxAge = 110)
    {
        if (Main.dedServ)
            return;

        _marks[_markCur] = new AreaMarkEntry
        {
            Active = true,
            CenterWorld = centerWorld,
            RadiusPx = radiusPx,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(40, maxAge)
        };
        _markCur = (_markCur + 1) % MarkCap;
    }

    public static void EmitRiftCut(Vector2 fromWorld, Vector2 toWorld, int maxAge = 34)
    {
        if (Main.dedServ)
            return;

        _cuts[_cutCur] = new RiftCutEntry
        {
            Active = true,
            FromWorld = fromWorld,
            ToWorld = toWorld,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(14, maxAge)
        };
        _cutCur = (_cutCur + 1) % CutCap;
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_slashes, 0, _slashes.Length);
        Array.Clear(_marks, 0, _marks.Length);
        Array.Clear(_cuts, 0, _cuts.Length);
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

        for (int i = 0; i < MarkCap; i++)
        {
            if (!_marks[i].Active) continue;
            _marks[i].Age++;
            if (_marks[i].Age % 2 == 0 && _marks[i].Age < _marks[i].MaxAge - 14)
            {
                Vector2 p = _marks[i].CenterWorld + Main.rand.NextVector2Circular(_marks[i].RadiusPx * 0.78f, _marks[i].RadiusPx * 0.28f);
                ParticleSystem.Spawn(
                    _marks[i].Age % 4 == 0 ? EffectDrawing.ElysianSolarFirePlumeParticle : EffectDrawing.ElysianEmberFlakeParticle,
                    p, new Vector2(Main.rand.NextFloat(-1.8f, 1.8f), Main.rand.NextFloat(-6.5f, -2.2f)),
                    scaleMult: Main.rand.NextFloat(0.75f, 1.45f), lifetimeOverride: Main.rand.Next(14, 22)
                );
            }
            if (_marks[i].Age >= _marks[i].MaxAge)
                _marks[i].Active = false;
        }

        for (int i = 0; i < CutCap; i++)
        {
            if (!_cuts[i].Active) continue;
            _cuts[i].Age++;
            if (_cuts[i].Age >= _cuts[i].MaxAge)
                _cuts[i].Active = false;
        }
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < SlashCap && !any; i++) if (_slashes[i].Active) any = true;
        for (int i = 0; i < MarkCap && !any; i++) if (_marks[i].Active) any = true;
        for (int i = 0; i < CutCap && !any; i++) if (_cuts[i].Active) any = true;
        if (!any)
            return;

        float time = Main.GlobalTimeWrappedHourly;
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

        // 1. Выжженная солнечная метка области после BLITZ (чистое раскалённое кольцо огня + печать + ударная волна, БЕЗ столба!)
        for (int i = 0; i < MarkCap; i++)
        {
            ref readonly AreaMarkEntry m = ref _marks[i];
            if (!m.Active) continue;
            float p = Math.Clamp(m.Age / (float)m.MaxAge, 0f, 1f);
            float stampIn = Math.Clamp(m.Age / 6f, 0f, 1f);
            float fade = stampIn * MathF.Pow(1f - p, 1.25f);
            float pulse = 0.86f + 0.14f * MathF.Sin(time * 11f + m.Seed);

            // Горизонтальное горящее кольцо испепеляющего солнечного пламени
            EffectDrawing.DrawElysianGreataxeSlash(
                sb, m.CenterWorld, m.RadiusPx * 0.94f, time * 4.5f + m.Seed, 1,
                6.05f, 0f, 0.34f, 0.72f * fade * pulse, 1.0f, m.Seed
            );
            EffectDrawing.Draw3DGyroscopeQuad(
                sb, EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
                m.CenterWorld, m.RadiusPx * 0.78f * MathHelper.Lerp(1.16f, 0.96f, stampIn),
                -time * 3.0f + m.Seed, 1.18f, 0f, 0f, SolarOrange * (0.78f * fade * pulse), additive: true
            );

            if (m.Age <= 20)
                EffectDrawing.DrawBurningShockwave(sb, m.CenterWorld, m.Age / 20f, in BlitzScorchWave, opacity: 0.92f);
        }

        // 2. Пылающие швы финального разреза до курсора после SPIN!
        Texture2D rib = EffectDrawing.SoftBeamRibbon;
        Vector2 ribOrig = new(0f, rib.Height * 0.5f);
        for (int i = 0; i < CutCap; i++)
        {
            ref readonly RiftCutEntry c = ref _cuts[i];
            if (!c.Active) continue;
            float p = Math.Clamp(c.Age / (float)c.MaxAge, 0f, 1f);
            float fade = 1f - p * p;
            Vector2 delta = c.ToWorld - c.FromWorld;
            float len = delta.Length();
            if (len < 12f) continue;
            float rot = delta.ToRotation();
            Vector2 fromScr = c.FromWorld - Main.screenPosition;

            sb.Draw(rib, fromScr, null, EffectDrawing.Surface(DeepCrimson, 0.88f * fade),
                rot, ribOrig, new Vector2(len / rib.Width, (34f * fade) / rib.Height), SpriteEffects.None, 0f);
            sb.Draw(rib, fromScr, null, EffectDrawing.Emission(BlazingRed, 0.95f * fade),
                rot, ribOrig, new Vector2(len / rib.Width, (20f * fade) / rib.Height), SpriteEffects.None, 0f);
            sb.Draw(rib, fromScr, null, EffectDrawing.Emission(SolarGold, 0.94f * fade),
                rot, ribOrig, new Vector2(len / rib.Width, (10f * fade) / rib.Height), SpriteEffects.None, 0f);
            sb.Draw(rib, fromScr, null, EffectDrawing.Emission(WhiteCore, 1.0f * fade),
                rot, ribOrig, new Vector2(len / rib.Width, (4f * fade) / rib.Height), SpriteEffects.None, 0f);

            for (int rIdx = 1; rIdx <= 3; rIdx++)
            {
                Vector2 rp = Vector2.Lerp(c.FromWorld, c.ToWorld, rIdx / 4f);
                EffectDrawing.Draw3DGyroscopeQuad(
                    sb, EffectDrawing.SoftShockwaveRing, rp,
                    MathHelper.Lerp(32f, 130f, p), time * 6f * (rIdx % 2 == 0 ? 1 : -1),
                    0f, 1.18f, rot, (rIdx == 2 ? SolarGold : SolarOrange) * (0.86f * fade), additive: true
                );
            }
        }

        // 3. Затухающие после-шлейфы испепеляющего пламени
        for (int i = 0; i < SlashCap; i++)
        {
            ref readonly SlashEntry s = ref _slashes[i];
            if (!s.Active) continue;
            float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
            float op = s.StartOpacity * MathF.Pow(1f - p, 1.32f);
            if (op <= 0.01f) continue;

            EffectDrawing.DrawElysianGreataxeSlash(
                sb, s.PivotWorld, s.RadiusPx, s.Angle, s.SwingDir, s.ArcLength,
                s.EllipseRot, s.ScaleY, op, s.Surge * (1f - 0.30f * p), s.Seed
            );
        }

        sb.End();
    }
}
