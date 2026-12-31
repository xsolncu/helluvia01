#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? StormLightningSlashShader =>
        GetShader("helluvia01/Content/Effects/StormLightningSlash");

    public static Effect? StormLightningSlashDissolveShader =>
        GetShader("helluvia01/Content/Effects/StormLightningSlashDissolve");

    public static Effect? StormMistCloudShader =>
        GetShader("helluvia01/Content/Effects/StormMistCloud");

    public static readonly ParticleSystemStyle VoltbreakerSparkParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(6, 14, 46),
        MainColor = new Color(112, 206, 255), // Бело-синяя голубая искра!
        CoreColor = new Color(242, 250, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.30f,
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.89f
    };

    public static readonly ParticleSystemStyle VoltbreakerMistParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(8, 6, 34),
        MainColor = new Color(102, 46, 232),
        CoreColor = new Color(188, 224, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.22f,
        BloomHalo = false,
        Lifetime = 30,
        Drag = 0.89f
    };

    public static readonly ParticleSystemStyle VoltbreakerOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(4, 12, 40),
        MainColor = new Color(64, 186, 255),
        CoreColor = new Color(224, 244, 255),
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle VoltbreakerNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(6, 12, 42),
        MainColor = new Color(128, 214, 255),
        CoreColor = new Color(242, 250, 255),
        Lifetime = 18,
        Drag = 0.88f,
        StretchBySpeed = 8.4f
    };

    /// <summary>
    /// Рисует мощный грозовой шлейф (переменная плотность тумана + бело-синие молнии внутри + рваная молния по кромке)!
    /// </summary>
    public static void DrawStormLightningSlash(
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

        Color abyssNavy = new(4, 7, 28);
        Color deepCobalt = new(12, 38, 152);
        Color stormViolet = new(88, 26, 198);
        Color skyAzure = new(56, 182, 255);
        Color whiteBlue = new(170, 228, 255);
        Color hotWhite = new(242, 250, 255);

        Effect? fx = StormLightningSlashShader;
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
            fx.Parameters["uAbyssNavy"]?.SetValue(abyssNavy.ToVector3());
            fx.Parameters["uDeepCobalt"]?.SetValue(deepCobalt.ToVector3());
            fx.Parameters["uStormViolet"]?.SetValue(stormViolet.ToVector3());
            fx.Parameters["uSkyAzure"]?.SetValue(skyAzure.ToVector3());
            fx.Parameters["uWhiteBlue"]?.SetValue(whiteBlue.ToVector3());
            fx.Parameters["uHotWhite"]?.SetValue(hotWhite.ToVector3());

            // 1.08x буфер под кромку молнии -> radiusPx * 2.12f * 1.08f = 2.2896f
            float diam = radiusPx * 2.2896f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);

            // Живые рваные дуги бело-синей молнии с ответвлениями прямо по внешней кромке шлейфа!
            DrawStormRimLightning(sb, pivotWorld, radiusPx * 0.96f, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity, seed);
            return;
        }

        DrawCrimsonShadowSweep(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity * 0.80f, surge01, seed, abyssNavy, skyAzure, hotWhite, transformMatrix);
    }

    /// <summary>
    /// Проводит рваную, ветвящуюся бело-синюю молнию строго по внешней кромке шлейфа (от хвоста до острия дуги)!
    /// </summary>
    public static void DrawStormRimLightning(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float seed)
    {
        if (Main.dedServ || opacity <= 0.08f || arcLengthRadians < 0.35f)
            return;

        Color abyssNavy = new(4, 7, 28);
        Color skyAzure = new(64, 186, 255);
        Color whiteBlue = new(186, 234, 255);
        Color hotWhite = new(244, 251, 255);

        float safeSy = Math.Clamp(scaleY, 0.22f, 1.0f);
        int dir = swingDirection >= 0 ? 1 : -1;
        float span = Math.Clamp(arcLengthRadians * 0.86f, 0.32f, 5.4f);
        int segs = Math.Clamp((int)(span / 0.56f), 2, 7);
        float time = Main.GlobalTimeWrappedHourly;
        float tSnap = MathF.Floor(time * 22f) * 5.7f + seed;

        Vector2 prevScr = Vector2.Zero;
        for (int i = 0; i <= segs; i++)
        {
            float frac = i / (float)segs; // 0 = острие (голова), 1 = хвост
            float ang = currentAngle - dir * (frac * span);
            float la = ang - ellipseRotation;
            float rJitter = radiusPx * (0.98f + 0.05f * MathF.Sin(tSnap + i * 3.1f));
            Vector2 worldPt = pivotWorld + new Vector2(MathF.Cos(la) * rJitter, MathF.Sin(la) * rJitter * safeSy).RotatedBy(ellipseRotation);
            Vector2 scrPt = worldPt - Main.screenPosition;

            if (i > 0)
            {
                float segFade = MathF.Pow(1f - frac * 0.65f, 1.1f) * opacity;
                DrawUltraHDLightning(
                    sb, prevScr, scrPt,
                    seed: tSnap + i * 11.3f,
                    thicknessPx: MathHelper.Lerp(3.6f, 1.7f, frac),
                    maxDisplacementPx: MathHelper.Lerp(26f, 15f, frac),
                    opacity: 0.96f * segFade,
                    darkShadowColor: abyssNavy,
                    primaryGlowColor: (i % 2 == 0) ? skyAzure : whiteBlue,
                    coreColor: hotWhite,
                    spawnBranches: i <= segs - 1
                );
            }
            prevScr = scrPt;
        }
    }

    public static void DrawStormLightningSlashDissolve(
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
        float dissolve01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color abyssNavy = new(4, 7, 28);
        Color deepCobalt = new(12, 38, 152);
        Color stormViolet = new(88, 26, 198);
        Color skyAzure = new(56, 182, 255);
        Color whiteBlue = new(170, 228, 255);
        Color hotWhite = new(242, 250, 255);

        Effect? fx = StormLightningSlashDissolveShader;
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
            fx.Parameters["uDissolve01"]?.SetValue(Math.Clamp(dissolve01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAbyssNavy"]?.SetValue(abyssNavy.ToVector3());
            fx.Parameters["uDeepCobalt"]?.SetValue(deepCobalt.ToVector3());
            fx.Parameters["uStormViolet"]?.SetValue(stormViolet.ToVector3());
            fx.Parameters["uSkyAzure"]?.SetValue(skyAzure.ToVector3());
            fx.Parameters["uWhiteBlue"]?.SetValue(whiteBlue.ToVector3());
            fx.Parameters["uHotWhite"]?.SetValue(hotWhite.ToVector3());

            float diam = radiusPx * 2.6288f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawStormLightningSlash(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity * (1f - dissolve01), surge01, seed, transformMatrix);
    }

    public static void DrawStormMistCloud(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float rotation,
        float flash01,
        float hover01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 12f)
            return;

        Color abyssNavy = new(4, 7, 28);
        Color deepCobalt = new(12, 38, 152);
        Color stormViolet = new(88, 26, 198);
        Color skyAzure = new(64, 192, 255);
        Color whiteBlue = new(216, 242, 255);

        Effect? fx = StormMistCloudShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uFlash01"]?.SetValue(Math.Clamp(flash01, 0f, 1f));
            fx.Parameters["uHover01"]?.SetValue(Math.Clamp(hover01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAbyssNavy"]?.SetValue(abyssNavy.ToVector3());
            fx.Parameters["uDeepCobalt"]?.SetValue(deepCobalt.ToVector3());
            fx.Parameters["uStormViolet"]?.SetValue(stormViolet.ToVector3());
            fx.Parameters["uElectricCyan"]?.SetValue(skyAzure.ToVector3());
            fx.Parameters["uWhiteBolt"]?.SetValue(whiteBlue.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Emission(skyAzure, opacity * 0.65f), rotation, bloom.Size() * 0.5f, diameterPx / bloom.Width, SpriteEffects.None, 0f);
    }

    public static void DrawAstralBladeEffects(SpriteBatch sb, Player owner, float strength01 = 0.46f)
    {
        if (Main.dedServ || owner == null || !owner.active || owner.dead || owner.invis)
            return;

        var vp = owner.GetModPlayer<global::helluvia01.Content.Items.Weapons.Melee.AstralVoltbreakerPlayer>();
        if (vp.IsLightningForm)
            return; // В форме живой молнии рисуется полная грозовая форма вместо маленькой ауры лезвия!

        float hitFlash = vp.BladeHitFlash01;
        float over01 = vp.IsOvercharged ? 1.0f : (vp.OvervoltCharges > 0 ? 0.65f : 0f);
        float strength = Math.Clamp(MathF.Max(strength01, MathF.Max(hitFlash, over01)), 0.44f, 1.15f);
        float active01 = Math.Clamp((strength - 0.46f) / 0.54f, 0f, 1f);

        vp.GetCurrentDaggerPose(out Vector2 _, out float drawRot, out bool _, out float _);
        Vector2 coreWorld = vp.GetBladeCoreWorld();
        float time = Main.GlobalTimeWrappedHourly;
        float breath = 0.88f + 0.12f * MathF.Sin(time * 3.8f + owner.whoAmI);

        // Компактный грозовой туман под уменьшенный (-50%) кинжал!
        float mistSize = MathHelper.Lerp(46f, 88f, active01) * breath * (1f + hitFlash * 0.25f);
        float boltPulse = 0.40f + 0.60f * MathF.Pow(0.5f + 0.5f * MathF.Sin(time * 10.5f + owner.whoAmI), 3.0f);
        DrawStormMistCloud(
            sb, coreWorld, mistSize,
            rotation: drawRot + time * (vp.HasActivePose ? 2.2f : 1.0f),
            flash01: Math.Clamp(boltPulse * (0.50f + 0.50f * active01) + hitFlash, 0f, 1f),
            hover01: 0f,
            opacity: Math.Clamp(0.56f + active01 * 0.30f + hitFlash * 0.22f, 0f, 0.94f),
            seed: owner.whoAmI * 6.7f + 4.3f
        );

        float rayRad = MathHelper.Lerp(34f, 78f, active01) * breath + hitFlash * 46f;
        float rayOp = Math.Clamp((0.40f + active01 * 0.26f + hitFlash * 0.50f) * breath, 0f, 0.98f);
        DrawSapphireRays(
            sb, coreWorld - Main.screenPosition,
            rayRad, time * (vp.HasActivePose ? 5.5f : 2.3f) + owner.whoAmI,
            new Color(4, 7, 28), new Color(76, 198, 255), new Color(232, 246, 255),
            rayOp, 1.52f + hitFlash * 0.22f, 0.17f
        );
        if (over01 > 0.2f || hitFlash > 0.2f)
        {
            DrawSapphireRays(
                sb, coreWorld - Main.screenPosition,
                rayRad * 0.72f, -time * 6.4f,
                new Color(4, 7, 28), new Color(118, 52, 245), new Color(242, 250, 255),
                rayOp * 0.82f, 1.44f, 0.15f
            );
        }
    }

    public static void SpawnStormBurst(Vector2 centerWorld, int count = 14, float minSpeed = 5f, float maxSpeed = 20f)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            ParticleSystemStyle st = (i % 4) switch
            {
                0 => VoltbreakerSparkParticle,
                1 => VoltbreakerMistParticle,
                2 => VoltbreakerOrbParticle,
                _ => VoltbreakerNeedleParticle
            };
            Vector2 vel = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(minSpeed, maxSpeed);
            ParticleSystem.Spawn(st, centerWorld + Main.rand.NextVector2Circular(18f, 18f), vel, Main.rand.NextFloat(0.78f, 1.55f), Main.rand.Next(16, 26));
        }
    }
}

/// <summary>
/// Управляет мощными визуалами Astral Voltbreaker:
/// 1) Живой формой МОЩНОЙ МОЛНИИ с длинным 42-точечным многослойным трейлом во время неуязвимых рывков;
/// 2) Вырывающимися в разные стороны молниями во время рывков (`EmitDashScatterBolts`);
/// 3) Сильной цепной бело-синей молнией на 700px (`EmitChainLightningArc`);
/// 4) Распадающимися шлейфами (`StormLightningSlashDissolve.fx`) и агрессивными объёмными `s_rays` при ударах!
/// </summary>
public sealed class StormAfterglowSystem : ModSystem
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

    private struct LightningArcEntry
    {
        public bool Active;
        public Vector2 FromWorld;
        public Vector2 ToWorld;
        public float WidthPx;
        public float MaxDispPx;
        public bool HasBranches;
        public bool HeavyMist;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct HitImpactEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public float HitAngle;
        public float Power01;
        public bool IsCrit;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct LightningTrailNode
    {
        public Vector2 PosWorld;
        public int Age;
    }

    private struct DashShockwaveEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public Vector2 DriftVel;
        public float AxisAngle;
        public float StartRad;
        public float EndRad;
        public bool IsHeavy;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private static readonly Color AbyssNavy = new(4, 7, 28);
    private static readonly Color DeepCobalt = new(14, 42, 162);
    private static readonly Color StormViolet = new(108, 42, 236);
    private static readonly Color SkyAzure = new(62, 186, 255);
    private static readonly Color WhiteBlue = new(176, 230, 255);
    private static readonly Color HotWhite = new(244, 251, 255);

    private const int SlashCap = 48;
    private const int ArcCap = 152;
    private const int HitCap = 52;
    private const int WaveCap = 58;
    private const int FormTrailCap = 46;
    private const int FormTrailMaxAge = 24;

    private static readonly SlashEntry[] _slashes = new SlashEntry[SlashCap];
    private static readonly LightningArcEntry[] _arcs = new LightningArcEntry[ArcCap];
    private static readonly HitImpactEntry[] _hits = new HitImpactEntry[HitCap];
    private static readonly DashShockwaveEntry[] _waves = new DashShockwaveEntry[WaveCap];
    private static int _slashCur, _arcCur, _hitCur, _waveCur;

    // Длинный непрерывный трейл формы живой молнии (переживает конец рывка и эффектно истаивает молниями!)
    private static readonly LightningTrailNode[] _formTrail = new LightningTrailNode[FormTrailCap];
    private static int _formTrailCount;
    private static Vector2 _formHeadWorld;
    private static Vector2 _formHeadDir = Vector2.UnitX;
    private static int _formHeadActiveTicks;

    public static void RecordLightningFormNode(Vector2 worldPos, Vector2 moveDir)
    {
        if (Main.dedServ)
            return;

        _formHeadWorld = worldPos;
        if (moveDir.LengthSquared() > 0.04f)
            _formHeadDir = Vector2.Normalize(moveDir);
        _formHeadActiveTicks = 3;

        // Сдвигаем буфер и пишем свежую точку головы молнии
        int keep = Math.Min(_formTrailCount, FormTrailCap - 1);
        for (int i = keep; i > 0; i--)
            _formTrail[i] = _formTrail[i - 1];
        _formTrail[0] = new LightningTrailNode { PosWorld = worldPos, Age = 0 };
        _formTrailCount = keep + 1;
    }

    public static void EmitSlash(
        Vector2 pivotWorld,
        float radiusPx,
        float angle,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float opacity = 0.90f,
        float surge = 0.96f,
        int maxAge = 32,
        float? seedOverride = null)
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
            Seed = seedOverride ?? Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(8, maxAge)
        };
        _slashCur = (_slashCur + 1) % SlashCap;
    }

    /// <summary>
    /// Мощная молниевая магистраль вдоль рывка с грозовым туманом и искрами.
    /// </summary>
    public static void EmitLightningSeam(Vector2 fromWorld, Vector2 toWorld, float widthPx = 4.6f, int maxAge = 24)
    {
        if (Main.dedServ)
            return;

        _arcs[_arcCur] = new LightningArcEntry
        {
            Active = true,
            FromWorld = fromWorld,
            ToWorld = toWorld,
            WidthPx = widthPx,
            MaxDispPx = 30f,
            HasBranches = true,
            HeavyMist = true,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _arcCur = (_arcCur + 1) % ArcCap;

        Vector2 delta = toWorld - fromWorld;
        float len = delta.Length();
        int cnt = Math.Clamp((int)(len / 30f), 8, 22);
        Vector2 dir = len > 4f ? (delta / len) : Vector2.UnitX;
        Vector2 perp = new(-dir.Y, dir.X);
        for (int i = 0; i < cnt; i++)
        {
            Vector2 pt = Vector2.Lerp(fromWorld, toWorld, Main.rand.NextFloat(0.05f, 0.95f)) + perp * Main.rand.NextFloat(-18f, 18f);
            Vector2 vel = perp * Main.rand.NextFloat(-7.5f, 7.5f) + dir * Main.rand.NextFloat(-2f, 6f);
            ParticleSystemStyle st = (i % 3) switch
            {
                0 => EffectDrawing.VoltbreakerSparkParticle,
                1 => EffectDrawing.VoltbreakerMistParticle,
                _ => EffectDrawing.VoltbreakerNeedleParticle
            };
            ParticleSystem.Spawn(st, pt, vel, Main.rand.NextFloat(0.80f, 1.52f), Main.rand.Next(15, 25));
        }
    }

    /// <summary>
    /// Вырывает агрессивные бело-синие ветвящиеся молнии В РАЗНЫЕ СТОРОНЫ прямо во время рывков!
    /// </summary>
    /// <summary>
    /// Спавнит 2.5D наклонный электрический shockwave, ориентированный перпендикулярно оси рывка
    /// и дрейфующий вдоль неё (driftSpeed &lt; 0 -> уходит НАЗАД от места старта; driftSpeed &gt; 0 -> вперёд при стопе)!
    /// </summary>
    public static void EmitDashShockwave(
        Vector2 worldPos,
        Vector2 dashDir,
        float driftSpeed = -2.8f,
        float startRad = 22f,
        float endRad = 135f,
        bool isHeavy = true,
        int maxAge = 20)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = dashDir.SafeNormalize(Vector2.UnitX);
        _waves[_waveCur] = new DashShockwaveEntry
        {
            Active = true,
            PosWorld = worldPos,
            DriftVel = dir * driftSpeed,
            AxisAngle = dir.ToRotation(),
            StartRad = startRad,
            EndRad = endRad,
            IsHeavy = isHeavy,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _waveCur = (_waveCur + 1) % WaveCap;
    }

    /// <summary>
    /// Выбрасывает направленный конус ветвящихся бело-синих молний в сторону `dir`.
    /// </summary>
    public static void EmitDirectionalBolts(
        Vector2 originWorld,
        Vector2 dir,
        int count = 4,
        float coneSpread = 0.85f,
        float minLen = 115f,
        float maxLen = 275f,
        float widthPx = 4.2f)
    {
        if (Main.dedServ || count <= 0)
            return;

        float baseAng = dir.SafeNormalize(Vector2.UnitX).ToRotation();
        for (int k = 0; k < count; k++)
        {
            float ang = baseAng + Main.rand.NextFloat(-coneSpread * 0.5f, coneSpread * 0.5f);
            float len = Main.rand.NextFloat(minLen, maxLen);
            Vector2 end = originWorld + ang.ToRotationVector2() * len;

            _arcs[_arcCur] = new LightningArcEntry
            {
                Active = true,
                FromWorld = originWorld + Main.rand.NextVector2Circular(12f, 12f),
                ToWorld = end,
                WidthPx = widthPx * Main.rand.NextFloat(0.75f, 1.15f),
                MaxDispPx = Main.rand.NextFloat(22f, 36f),
                HasBranches = true,
                HeavyMist = k == 0,
                Seed = Main.rand.NextFloat(0f, 100f),
                Age = 0,
                MaxAge = Main.rand.Next(13, 22)
            };
            _arcCur = (_arcCur + 1) % ArcCap;
        }
    }

    /// <summary>
    /// СТАРТ РЫВКА: 2.5D электрический shockwave, уходящий НАЗАД от места старта + веер parallaxNeedle назад и во все стороны + выброс партиклов и молний!
    /// </summary>
    public static void EmitDashLaunchBurst(Vector2 startPos, Vector2 dashDir, float power01 = 0.90f)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = dashDir.SafeNormalize(Vector2.UnitX);
        float backAng = (-dir).ToRotation();

        EmitDashShockwave(startPos - dir * 10f, dir, driftSpeed: -4.2f, startRad: 22f, endRad: 158f * power01, isHeavy: true, maxAge: 22);
        EmitDashShockwave(startPos - dir * 24f, dir, driftSpeed: -6.0f, startRad: 14f, endRad: 102f * power01, isHeavy: false, maxAge: 17);

        EffectDrawing.SpawnParallaxNeedleWave(startPos, 20, 12f, 48f, SkyAzure, HotWhite, 0.88f, 8, 19, 1.38f, coneAngle: backAng, coneSpread: 1.45f);
        EffectDrawing.SpawnParallaxNeedleWave(startPos, 12, 9f, 34f, WhiteBlue, HotWhite, 0.89f, 7, 16, 1.18f);

        EffectDrawing.SpawnStormBurst(startPos, 18, 5.5f, 19f);
        EmitDirectionalBolts(startPos, -dir, count: 4, coneSpread: 1.65f, minLen: 95f, maxLen: 215f, widthPx: 3.8f);
    }

    /// <summary>
    /// В ПРОЦЕССЕ РЫВКА: веер parallaxNeedle в обратную сторону по мере движения + искры + периодический 2.5D молниевый shockwave + молнии в стороны!
    /// </summary>
    public static void EmitDashMidPulse(Vector2 pos, Vector2 moveDir, bool spawnShockwave, bool spawnScatterBolts)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = moveDir.SafeNormalize(Vector2.UnitX);
        float backAng = (-dir).ToRotation();

        EffectDrawing.SpawnParallaxNeedleWave(pos, 7, 10f, 38f, SkyAzure, HotWhite, 0.87f, 6, 15, 1.24f, coneAngle: backAng, coneSpread: 1.75f);

        for (int k = 0; k < 3; k++)
        {
            Vector2 pVel = (-dir).RotatedBy(Main.rand.NextFloat(-0.95f, 0.95f)) * Main.rand.NextFloat(4.5f, 13.5f);
            ParticleSystemStyle st = (k % 3) switch
            {
                0 => EffectDrawing.VoltbreakerSparkParticle,
                1 => EffectDrawing.VoltbreakerOrbParticle,
                _ => EffectDrawing.VoltbreakerMistParticle
            };
            ParticleSystem.Spawn(st, pos + Main.rand.NextVector2Circular(16f, 16f), pVel, Main.rand.NextFloat(0.75f, 1.42f), Main.rand.Next(13, 22));
        }

        if (spawnShockwave)
            EmitDashShockwave(pos, dir, driftSpeed: -1.6f, startRad: 16f, endRad: 94f, isHeavy: false, maxAge: 15);

        if (spawnScatterBolts)
            EmitDashScatterBolts(pos, dir, count: 2, minLen: 120f, maxLen: 265f);
    }

    /// <summary>
    /// МГНОВЕННЫЙ СТОП РЫВКА: мощный выброс партиклов, parallaxNeedle, молний и 2.5D электрического shockwave В СТОРОНУ ДВИЖЕНИЯ!
    /// </summary>
    /// <summary>
    /// УЛЬТИМАТИВНОЕ ПРОНЗАНИЕ НАСКВОЗЬ (Volt Pierce / Mist Pierce / электрические выпады):
    /// молния с огромной силой прошивает врага насквозь, вырываясь веером из 8–11 длинных ветвящихся бело-синих молний,
    /// каскадом из 3 наклонных 2.5D shockwave, потоком parallaxNeedle и шквалом электрических партиклов ПОЗАДИ врага!
    /// </summary>
    public static void EmitThroughPierceBlowout(
        Vector2 entryPos,
        Vector2 enemyCenter,
        Vector2 pierceDir,
        float power01 = 1.0f)
    {
        if (Main.dedServ)
            return;

        float pwr = Math.Clamp(power01, 0.55f, 1.30f);
        Vector2 dir = pierceDir.SafeNormalize((enemyCenter - entryPos).SafeNormalize(Vector2.UnitX));
        float dirAng = dir.ToRotation();
        Vector2 exitOrigin = enemyCenter + dir * 16f;

        // 1. Главный сквозной стержень молнии: от входа сквозь тело врага далеко наружу (+320..480px позади!)
        Vector2 spearStart = Vector2.DistanceSquared(entryPos, enemyCenter) > 40f * 40f
            ? Vector2.Lerp(entryPos, enemyCenter, 0.20f)
            : (enemyCenter - dir * 110f);
        Vector2 spearEnd = enemyCenter + dir * (360f * pwr);
        _arcs[_arcCur] = new LightningArcEntry
        {
            Active = true,
            FromWorld = spearStart,
            ToWorld = spearEnd,
            WidthPx = 6.4f * pwr,
            MaxDispPx = 26f,
            HasBranches = true,
            HeavyMist = true,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = 24
        };
        _arcCur = (_arcCur + 1) % ArcCap;

        // Вторая переплетённая сквозная жила через врага
        _arcs[_arcCur] = new LightningArcEntry
        {
            Active = true,
            FromWorld = enemyCenter - dir * 48f,
            ToWorld = enemyCenter + dir * (430f * pwr),
            WidthPx = 4.8f * pwr,
            MaxDispPx = 38f,
            HasBranches = true,
            HeavyMist = false,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = 22
        };
        _arcCur = (_arcCur + 1) % ArcCap;

        // 2. Мощнейший веер из 7–11 длинных рваных молний, вылетающих НАСКВОЗЬ ИЗ СПИНЫ ВРАГА!
        int fanCount = pwr >= 0.95f ? 10 : (pwr >= 0.78f ? 8 : 6);
        float coneHalf = 0.64f; // ~73° широкий агрессивный веер позади врага
        for (int k = 0; k < fanCount; k++)
        {
            // Равномерно распределяем по вееру с живым рандомным смещением, чтобы не слипались в пучок
            float baseFrac = fanCount > 1 ? ((k / (float)(fanCount - 1)) * 2f - 1f) : 0f;
            float ang = dirAng + baseFrac * coneHalf + Main.rand.NextFloat(-0.11f, 0.11f);
            float centerBoost = 1f - MathF.Abs(baseFrac) * 0.24f;
            float len = Main.rand.NextFloat(240f, 540f) * pwr * centerBoost;
            Vector2 boltEnd = exitOrigin + ang.ToRotationVector2() * len;

            _arcs[_arcCur] = new LightningArcEntry
            {
                Active = true,
                FromWorld = exitOrigin + Main.rand.NextVector2Circular(12f, 12f),
                ToWorld = boltEnd,
                WidthPx = Main.rand.NextFloat(3.4f, 5.4f) * pwr * centerBoost,
                MaxDispPx = Main.rand.NextFloat(26f, 46f),
                HasBranches = true,
                HeavyMist = k % 3 == 0,
                Seed = Main.rand.NextFloat(0f, 100f),
                Age = 0,
                MaxAge = Main.rand.Next(18, 28)
            };
            _arcCur = (_arcCur + 1) % ArcCap;
        }

        // 3. Каскад из 3 наклонных 2.5D электрических shockwaves, вырывающихся сквозь спину врага вперёд!
        EmitDashShockwave(exitOrigin + dir * 10f, dir, driftSpeed: 2.8f, startRad: 26f, endRad: 185f * pwr, isHeavy: true, maxAge: 24);
        EmitDashShockwave(exitOrigin + dir * 42f, dir, driftSpeed: 5.0f, startRad: 20f, endRad: 145f * pwr, isHeavy: true, maxAge: 21);
        EmitDashShockwave(exitOrigin + dir * 86f, dir, driftSpeed: 7.4f, startRad: 14f, endRad: 108f * pwr, isHeavy: false, maxAge: 18);

        // 4. Шквал вытянутых parallaxNeedle, пробивающих насквозь веером позади врага + круговая ударная волна!
        int coneNeedles = (int)MathF.Round(38f * pwr);
        EffectDrawing.SpawnParallaxNeedleWave(
            exitOrigin, coneNeedles, 16f, 68f * pwr, SkyAzure, HotWhite,
            0.87f, 9, 22, 1.56f * pwr, coneAngle: dirAng, coneSpread: 1.28f
        );
        EffectDrawing.SpawnParallaxNeedleWave(
            enemyCenter, (int)MathF.Round(18f * pwr), 11f, 44f * pwr, WhiteBlue, HotWhite,
            0.88f, 7, 17, 1.30f * pwr
        );

        // 5. Плотный конус высокоскоростных электрических партиклов (искры, иглы, сферы, грозовой туман), летящих за врагом!
        int jetParticles = (int)MathF.Round(36f * pwr);
        for (int i = 0; i < jetParticles; i++)
        {
            float spread = Main.rand.NextFloat(-0.68f, 0.68f);
            Vector2 vDir = (dirAng + spread).ToRotationVector2();
            float spd = Main.rand.NextFloat(12f, 32f) * pwr;
            ParticleSystemStyle st = (i % 4) switch
            {
                0 => EffectDrawing.VoltbreakerSparkParticle,
                1 => EffectDrawing.VoltbreakerNeedleParticle,
                2 => EffectDrawing.VoltbreakerOrbParticle,
                _ => EffectDrawing.VoltbreakerMistParticle
            };
            ParticleSystem.Spawn(
                st,
                exitOrigin + vDir * Main.rand.NextFloat(4f, 36f),
                vDir * spd,
                scaleMult: Main.rand.NextFloat(0.92f, 1.78f),
                lifetimeOverride: Main.rand.Next(18, 32)
            );
        }

        // 6. Мощнейший ударный s_rays + 3D-кольца + вспышка CrossFlare прямо в центре пробития врага!
        EmitStormHitImpact(enemyCenter, dir, power01: Math.Clamp(pwr * 1.12f, 0.72f, 1.25f), isCrit: true);
        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.14f, Volume = 1.0f }, enemyCenter);
    }

    public static void EmitDashStopBurst(Vector2 stopPos, Vector2 moveDir, float power01 = 1.0f)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = moveDir.SafeNormalize(Vector2.UnitX);
        float fwdAng = dir.ToRotation();

        EmitDashShockwave(stopPos + dir * 12f, dir, driftSpeed: 3.4f, startRad: 26f, endRad: 182f * power01, isHeavy: true, maxAge: 23);
        EmitDashShockwave(stopPos + dir * 28f, dir, driftSpeed: 5.2f, startRad: 16f, endRad: 118f * power01, isHeavy: false, maxAge: 18);

        EffectDrawing.SpawnParallaxNeedleWave(stopPos, 28, 14f, 60f, SkyAzure, HotWhite, 0.87f, 8, 20, 1.48f, coneAngle: fwdAng, coneSpread: 1.25f);
        EffectDrawing.SpawnParallaxNeedleWave(stopPos, 16, 10f, 40f, WhiteBlue, HotWhite, 0.88f, 7, 17, 1.24f);

        EmitDirectionalBolts(stopPos, dir, count: 5, coneSpread: 0.92f, minLen: 135f, maxLen: 320f, widthPx: 4.6f);

        EffectDrawing.SpawnStormBurst(stopPos, 22, 6f, 22f);
        for (int i = 0; i < 16; i++)
        {
            Vector2 vDir = (fwdAng + Main.rand.NextFloat(-0.62f, 0.62f)).ToRotationVector2();
            float spd = Main.rand.NextFloat(10f, 25f);
            ParticleSystemStyle st = (i % 4) switch
            {
                0 => EffectDrawing.VoltbreakerSparkParticle,
                1 => EffectDrawing.VoltbreakerNeedleParticle,
                2 => EffectDrawing.VoltbreakerOrbParticle,
                _ => EffectDrawing.VoltbreakerMistParticle
            };
            ParticleSystem.Spawn(st, stopPos + vDir * Main.rand.NextFloat(4f, 20f), vDir * spd, Main.rand.NextFloat(0.85f, 1.60f), Main.rand.Next(16, 28));
        }

        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.22f, Volume = 0.84f }, stopPos);
    }

    /// <summary>
    /// Компактный, аккуратный разряд молнии, бегущий прямо вдоль лезвия кинжала (для idle / активной стойки),
    /// без длинных торчащих струй в небо!
    /// </summary>
    public static void EmitBladeAmbientArc(Vector2 fromWorld, Vector2 toWorld, bool isOvercharged = false)
    {
        if (Main.dedServ)
            return;

        Vector2 jA = Main.rand.NextVector2Circular(isOvercharged ? 9f : 5.5f, isOvercharged ? 9f : 5.5f);
        Vector2 jB = Main.rand.NextVector2Circular(isOvercharged ? 11f : 6.5f, isOvercharged ? 11f : 6.5f);

        _arcs[_arcCur] = new LightningArcEntry
        {
            Active = true,
            FromWorld = fromWorld + jA,
            ToWorld = toWorld + jB,
            WidthPx = isOvercharged ? Main.rand.NextFloat(1.9f, 2.7f) : Main.rand.NextFloat(1.3f, 1.85f),
            MaxDispPx = isOvercharged ? 10.5f : 7.0f,
            HasBranches = false,
            HeavyMist = false,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = isOvercharged ? Main.rand.Next(8, 13) : Main.rand.Next(7, 10)
        };
        _arcCur = (_arcCur + 1) % ArcCap;
    }

    public static void EmitDashScatterBolts(Vector2 originWorld, Vector2 moveDir, int count = 2, float minLen = 125f, float maxLen = 270f)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int k = 0; k < count; k++)
        {
            float ang = Main.rand.NextFloat(0f, MathHelper.TwoPi);
            float len = Main.rand.NextFloat(minLen, maxLen);
            Vector2 end = originWorld + ang.ToRotationVector2() * len;

            _arcs[_arcCur] = new LightningArcEntry
            {
                Active = true,
                FromWorld = originWorld + Main.rand.NextVector2Circular(14f, 14f),
                ToWorld = end,
                WidthPx = Main.rand.NextFloat(2.8f, 4.4f),
                MaxDispPx = Main.rand.NextFloat(24f, 38f),
                HasBranches = true,
                HeavyMist = false,
                Seed = Main.rand.NextFloat(0f, 100f),
                Age = 0,
                MaxAge = Main.rand.Next(12, 20)
            };
            _arcCur = (_arcCur + 1) % ArcCap;

            Vector2 v = ang.ToRotationVector2() * Main.rand.NextFloat(7f, 16f);
            ParticleSystem.Spawn(EffectDrawing.VoltbreakerNeedleParticle, originWorld, v, Main.rand.NextFloat(0.9f, 1.5f), 16);
        }
    }

    /// <summary>
    /// Жирная, агрессивная бело-синяя цепная молния от кинжала к врагам в радиусе 700px!
    /// </summary>
    public static void EmitChainLightningArc(Vector2 fromWorld, Vector2 toWorld, bool isPrimary = true)
    {
        if (Main.dedServ)
            return;

        _arcs[_arcCur] = new LightningArcEntry
        {
            Active = true,
            FromWorld = fromWorld,
            ToWorld = toWorld,
            WidthPx = isPrimary ? 5.0f : 3.8f,
            MaxDispPx = isPrimary ? 36f : 28f,
            HasBranches = true,
            HeavyMist = isPrimary,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = isPrimary ? 20 : 16
        };
        _arcCur = (_arcCur + 1) % ArcCap;
    }

    public static void EmitStormHitImpact(Vector2 hitWorld, Vector2 hitDir, float power01 = 0.72f, bool isCrit = false)
    {
        if (Main.dedServ)
            return;

        float pwr = Math.Clamp(power01 + (isCrit ? 0.18f : 0f), 0.42f, 1.25f);
        float dirAng = hitDir.SafeNormalize(Main.rand.NextVector2Unit()).ToRotation();

        _hits[_hitCur] = new HitImpactEntry
        {
            Active = true,
            PosWorld = hitWorld + Main.rand.NextVector2Circular(7f, 7f),
            HitAngle = dirAng,
            Power01 = pwr,
            IsCrit = isCrit,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = (int)MathF.Round(MathHelper.Lerp(14f, 24f, Math.Clamp(pwr, 0f, 1f)))
        };
        _hitCur = (_hitCur + 1) % HitCap;

        int burstCnt = (int)MathF.Round(MathHelper.Lerp(8f, 22f, Math.Clamp(pwr, 0f, 1f)));
        EffectDrawing.SpawnStormBurst(hitWorld, burstCnt, 5.5f, 15f + pwr * 14f);
        int needleCnt = (int)MathF.Round(MathHelper.Lerp(10f, 26f, Math.Clamp(pwr, 0f, 1f)));
        EffectDrawing.SpawnParallaxNeedleWave(
            hitWorld, needleCnt, 12f, 38f + pwr * 26f,
            isCrit ? SkyAzure : WhiteBlue, HotWhite,
            0.88f, 7, 17, 1.25f + pwr * 0.48f
        );

        // На сильных и критических ударах — дополнительные брызги молний от точки попадания!
        if (pwr >= 0.75f)
            EmitDashScatterBolts(hitWorld, hitDir, count: pwr >= 0.96f ? 3 : 2, minLen: 85f, maxLen: 175f);
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_slashes, 0, _slashes.Length);
        Array.Clear(_arcs, 0, _arcs.Length);
        Array.Clear(_hits, 0, _hits.Length);
        Array.Clear(_waves, 0, _waves.Length);
        _formTrailCount = 0;
        _formHeadActiveTicks = 0;
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        if (_formHeadActiveTicks > 0)
            _formHeadActiveTicks--;

        int aliveNodes = 0;
        for (int i = 0; i < _formTrailCount; i++)
        {
            _formTrail[i].Age++;
            if (_formTrail[i].Age < FormTrailMaxAge)
                _formTrail[aliveNodes++] = _formTrail[i];
        }
        _formTrailCount = aliveNodes;

        for (int i = 0; i < SlashCap; i++)
        {
            if (!_slashes[i].Active) continue;
            _slashes[i].Age++;

            if (_slashes[i].Age <= 16 && _slashes[i].Age % 3 == 0)
            {
                ref readonly SlashEntry s = ref _slashes[i];
                float a = s.Angle - s.SwingDir * Main.rand.NextFloat(0.06f, s.ArcLength * 0.78f);
                float la = a - s.EllipseRot;
                float rad = s.RadiusPx * Main.rand.NextFloat(0.56f, 0.98f);
                Vector2 pt = s.PivotWorld + new Vector2(MathF.Cos(la) * rad, MathF.Sin(la) * rad * s.ScaleY).RotatedBy(s.EllipseRot);
                Vector2 outDir = (pt - s.PivotWorld).SafeNormalize(a.ToRotationVector2());
                ParticleSystem.Spawn(
                    (i + _slashes[i].Age) % 2 == 0 ? EffectDrawing.VoltbreakerSparkParticle : EffectDrawing.VoltbreakerMistParticle,
                    pt, outDir * Main.rand.NextFloat(3.0f, 8.5f), Main.rand.NextFloat(0.70f, 1.35f), Main.rand.Next(14, 24)
                );
            }

            if (_slashes[i].Age >= _slashes[i].MaxAge)
                _slashes[i].Active = false;
        }

        for (int i = 0; i < ArcCap; i++)
        {
            if (!_arcs[i].Active) continue;
            _arcs[i].Age++;
            if (_arcs[i].Age >= _arcs[i].MaxAge)
                _arcs[i].Active = false;
        }

        for (int i = 0; i < HitCap; i++)
        {
            if (!_hits[i].Active) continue;
            _hits[i].Age++;
            if (_hits[i].Age >= _hits[i].MaxAge)
                _hits[i].Active = false;
        }

        for (int i = 0; i < WaveCap; i++)
        {
            if (!_waves[i].Active) continue;
            _waves[i].Age++;
            _waves[i].PosWorld += _waves[i].DriftVel;
            _waves[i].DriftVel *= 0.91f;
            if (_waves[i].Age >= _waves[i].MaxAge)
                _waves[i].Active = false;
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Entity Health Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.FindIndex(l => l.Name.Equals("Vanilla: Resource Bars", StringComparison.Ordinal));
        if (idx < 0)
            idx = layers.Count;

        layers.Insert(idx, new LegacyGameInterfaceLayer(
            "helluvia01: Astral Voltbreaker Storm Impacts, Lightning Form & Blade Aura",
            delegate
            {
                DrawStormOverlay(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawLightningBoltFormAndTrail(SpriteBatch sb, float time)
    {
        if (_formTrailCount < 2 && _formHeadActiveTicks <= 0)
            return;

        // 1. ДЛИННЫЙ АГРЕССИВНЫЙ МНОГОСЛОЙНЫЙ МОЛНИЕВЫЙ ТРЕЙЛ (до 44 точек!)
        if (_formTrailCount >= 3)
        {
            Vector2[] pts = new Vector2[_formTrailCount];
            for (int i = 0; i < _formTrailCount; i++)
                pts[i] = _formTrail[i].PosWorld;

            float newestFade = 1f - Math.Clamp(_formTrail[0].Age / (float)FormTrailMaxAge, 0f, 1f);

            // Внешняя объёмная грозовая полоса (кобальт + штормовой фиолет)
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                sb, pts[0], pts.AsSpan(1, _formTrailCount - 1),
                74f * newestFade,
                AbyssNavy, StormViolet, SkyAzure, 0.88f * newestFade, 0.55f
            );
            // Средняя ярко-голубая / бело-синяя плазменная жила
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                sb, pts[0], pts.AsSpan(1, _formTrailCount - 1),
                36f * newestFade,
                DeepCobalt, SkyAzure, WhiteBlue, 0.96f * newestFade, 0.72f
            );
            // Раскалённая бело-синяя сердцевина
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                sb, pts[0], pts.AsSpan(1, _formTrailCount - 1),
                14f * newestFade,
                SkyAzure, WhiteBlue, HotWhite, 0.98f * newestFade, 0.85f
            );

            // 2. Рваные высокоэнергетические дуги БЕЛО-СИНЕЙ МОЛНИИ вдоль ВСЕЙ длины трейла!
            int step = Math.Max(2, _formTrailCount / 7);
            float tSnap = MathF.Floor(time * 26f) * 6.7f;
            for (int i = 0; i + step < _formTrailCount; i += step)
            {
                float segFade = 1f - Math.Clamp(_formTrail[i].Age / (float)FormTrailMaxAge, 0f, 1f);
                if (segFade <= 0.05f) continue;

                Vector2 aScr = _formTrail[i].PosWorld - Main.screenPosition;
                Vector2 bScr = _formTrail[i + step].PosWorld - Main.screenPosition;
                if (Vector2.DistanceSquared(aScr, bScr) < 16f) continue;

                EffectDrawing.DrawUltraHDLightning(
                    sb, aScr, bScr,
                    seed: tSnap + i * 9.3f,
                    thicknessPx: 4.8f * segFade,
                    maxDisplacementPx: 34f,
                    opacity: 0.98f * segFade,
                    darkShadowColor: AbyssNavy,
                    primaryGlowColor: SkyAzure,
                    coreColor: HotWhite,
                    spawnBranches: true
                );
                EffectDrawing.DrawUltraHDLightning(
                    sb, aScr, bScr,
                    seed: tSnap * 1.4f + i * 15.7f + 23f,
                    thicknessPx: 3.0f * segFade,
                    maxDisplacementPx: 44f,
                    opacity: 0.86f * segFade,
                    darkShadowColor: AbyssNavy,
                    primaryGlowColor: WhiteBlue,
                    coreColor: HotWhite,
                    spawnBranches: false
                );
            }
        }

        // 3. САМ ПЕРСОНАЖ В ФОРМЕ ОСТРОЙ ИГЛЫ-КОНУСА-МОЛНИЕВОГО ШИПА (направлен строго по _formHeadDir!)
        if (_formHeadActiveTicks > 0)
        {
            Vector2 dir = _formHeadDir.SafeNormalize(Vector2.UnitX);
            Vector2 perp = new Vector2(-dir.Y, dir.X);
            float headAng = dir.ToRotation();
            float pulse = 0.92f + 0.12f * MathF.Sin(time * 32f);

            Vector2[] outerCone = new Vector2[6];
            Vector2[] midCone = new Vector2[6];
            Vector2[] coreNeedle = new Vector2[6];
            Vector2[] leftFin = new Vector2[5];
            Vector2[] rightFin = new Vector2[5];

            Vector2 outerStart = _formHeadWorld - dir * 48f;
            Vector2 outerTip = _formHeadWorld + dir * (112f * pulse);
            Vector2 midStart = _formHeadWorld - dir * 36f;
            Vector2 midTip = _formHeadWorld + dir * (124f * pulse);
            Vector2 coreStart = _formHeadWorld - dir * 26f;
            Vector2 coreTip = _formHeadWorld + dir * (138f * pulse);

            for (int i = 0; i < 6; i++)
            {
                float u = i / 5f;
                outerCone[i] = Vector2.Lerp(outerStart, outerTip, u);
                midCone[i] = Vector2.Lerp(midStart, midTip, u);
                coreNeedle[i] = Vector2.Lerp(coreStart, coreTip, u);
            }

            Vector2 finBase = _formHeadWorld + dir * 22f;
            Vector2 leftBack = _formHeadWorld - dir * 64f + perp * 44f;
            Vector2 rightBack = _formHeadWorld - dir * 64f - perp * 44f;
            for (int i = 0; i < 5; i++)
            {
                float u = i / 4f;
                leftFin[i] = Vector2.Lerp(finBase, leftBack, u);
                rightFin[i] = Vector2.Lerp(finBase, rightBack, u);
            }

            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, leftFin[0], leftFin.AsSpan(1, 4), 22f * pulse, AbyssNavy, StormViolet, SkyAzure, 0.90f, 0.62f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, rightFin[0], rightFin.AsSpan(1, 4), 22f * pulse, AbyssNavy, StormViolet, SkyAzure, 0.90f, 0.62f);

            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, outerCone[0], outerCone.AsSpan(1, 5), 68f * pulse, AbyssNavy, StormViolet, SkyAzure, 0.94f, 0.58f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, midCone[0], midCone.AsSpan(1, 5), 38f * pulse, DeepCobalt, SkyAzure, WhiteBlue, 0.98f, 0.74f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, coreNeedle[0], coreNeedle.AsSpan(1, 5), 16f * pulse, SkyAzure, WhiteBlue, HotWhite, 1.0f, 0.88f);

            EffectDrawing.DrawStormMistCloud(sb, _formHeadWorld - dir * 14f, 118f * pulse, headAng + time * 4f, flash01: 1.0f, hover01: 0.4f, opacity: 0.76f, seed: 13.7f);
            EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, _formHeadWorld + dir * 14f, 44f * pulse, time * 14f, 0f, 1.24f, headAng, WhiteBlue * 0.94f, additive: true);
            EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, _formHeadWorld - dir * 24f, 68f * pulse, -time * 11f, 0f, 1.24f, headAng, SkyAzure * 0.86f, additive: true);

            Vector2 tipScr = (_formHeadWorld + dir * 74f) - Main.screenPosition;
            Vector2 coreScr = _formHeadWorld - Main.screenPosition;
            EffectDrawing.DrawSharpCrossFlare(tipScr, headAng, 0.16f, 265f * pulse, 18f, AbyssNavy, SkyAzure, HotWhite, 0.98f, 0.20f);
            EffectDrawing.DrawSapphireRays(sb, coreScr, 132f * pulse, time * 8.0f, AbyssNavy, SkyAzure, HotWhite, 1.05f, 1.65f, 0.20f);

            float snap = MathF.Floor(time * 30f) * 5.1f;
            Vector2 noseScr = (_formHeadWorld + dir * 118f) - Main.screenPosition;
            Vector2 flankLScr = (_formHeadWorld - dir * 48f + perp * 38f) - Main.screenPosition;
            Vector2 flankRScr = (_formHeadWorld - dir * 48f - perp * 38f) - Main.screenPosition;
            EffectDrawing.DrawUltraHDLightning(sb, noseScr, flankLScr, seed: snap + 3.1f, thicknessPx: 3.4f, maxDisplacementPx: 18f, opacity: 0.96f, darkShadowColor: AbyssNavy, primaryGlowColor: WhiteBlue, coreColor: HotWhite, spawnBranches: true);
            EffectDrawing.DrawUltraHDLightning(sb, noseScr, flankRScr, seed: snap + 17.7f, thicknessPx: 3.4f, maxDisplacementPx: 18f, opacity: 0.96f, darkShadowColor: AbyssNavy, primaryGlowColor: SkyAzure, coreColor: HotWhite, spawnBranches: true);
        }
    }

    private static void DrawDashShockwaves(SpriteBatch sb, float time)
    {
        for (int i = 0; i < WaveCap; i++)
        {
            ref readonly DashShockwaveEntry w = ref _waves[i];
            if (!w.Active) continue;

            float p = Math.Clamp(w.Age / (float)w.MaxAge, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - p, 2.6f);
            float fade = MathF.Pow(1f - p, 1.35f);
            float rad = MathHelper.Lerp(w.StartRad, w.EndRad, ease);

            EffectDrawing.Draw3DGyroscopeQuad(
                sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad,
                time * 9.5f + w.Seed, 0f, 1.24f, w.AxisAngle,
                (w.IsHeavy ? WhiteBlue : SkyAzure) * (0.94f * fade), additive: true
            );
            EffectDrawing.Draw3DGyroscopeQuad(
                sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 0.80f,
                -time * 11f + w.Seed, 0f, 1.24f, w.AxisAngle,
                HotWhite * (0.88f * fade), additive: true
            );
            if (w.IsHeavy)
            {
                EffectDrawing.Draw3DGyroscopeQuad(
                    sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 1.14f,
                    time * 7f, 0f, 1.24f, w.AxisAngle,
                    StormViolet * (0.72f * fade), additive: true
                );
            }

            int boltCnt = w.IsHeavy ? 4 : 2;
            float snap = MathF.Floor(time * 24f) * 6.3f + w.Seed;
            float squashX = 0.34f;
            for (int k = 0; k < boltCnt; k++)
            {
                float a0 = (k / (float)boltCnt) * MathHelper.TwoPi + p * 2.2f + w.Seed;
                float a1 = a0 + 0.95f;
                Vector2 p0 = w.PosWorld + new Vector2(MathF.Cos(a0) * rad * squashX, MathF.Sin(a0) * rad).RotatedBy(w.AxisAngle);
                Vector2 p1 = w.PosWorld + new Vector2(MathF.Cos(a1) * rad * squashX, MathF.Sin(a1) * rad).RotatedBy(w.AxisAngle);
                EffectDrawing.DrawUltraHDLightning(
                    sb, p0 - Main.screenPosition, p1 - Main.screenPosition,
                    seed: snap + k * 13.7f, thicknessPx: (w.IsHeavy ? 3.2f : 2.3f) * fade, maxDisplacementPx: 14f,
                    opacity: 0.94f * fade, darkShadowColor: AbyssNavy, primaryGlowColor: SkyAzure, coreColor: HotWhite, spawnBranches: false
                );
            }
        }
    }

    private static void DrawStormOverlay(SpriteBatch sb)
    {
        int voltType = ModContent.ItemType<global::helluvia01.Content.Items.Weapons.Melee.AstralVoltbreaker>();
        bool anyHits = false;
        for (int i = 0; i < HitCap && !anyHits; i++)
            if (_hits[i].Active) anyHits = true;

        bool anyHolder = false;
        for (int pIdx = 0; pIdx < Main.maxPlayers && !anyHolder; pIdx++)
        {
            Player pl = Main.player[pIdx];
            if (pl != null && pl.active && !pl.dead && !pl.invis && pl.HeldItem.type == voltType)
                anyHolder = true;
        }

        bool anyWaves = false;
        for (int i = 0; i < WaveCap && !anyWaves; i++)
            if (_waves[i].Active) anyWaves = true;

        bool anyForm = _formTrailCount >= 2 || _formHeadActiveTicks > 0;
        if (!anyHits && !anyHolder && !anyForm && !anyWaves)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );

        // 1. 2.5D электрические shockwaves рывков (старт, полёт, стоп) + живая игла-конус молнии и длинный трейл!
        if (anyWaves)
            DrawDashShockwaves(sb, time);
        if (anyForm)
            DrawLightningBoltFormAndTrail(sb, time);

        // 2. Постоянная грозовая аура лезвия (когда игрок НЕ в форме молнии)
        if (anyHolder)
        {
            for (int pIdx = 0; pIdx < Main.maxPlayers; pIdx++)
            {
                Player pl = Main.player[pIdx];
                if (pl == null || !pl.active || pl.dead || pl.invis || pl.HeldItem.type != voltType)
                    continue;
                var vp = pl.GetModPlayer<global::helluvia01.Content.Items.Weapons.Melee.AstralVoltbreakerPlayer>();
                EffectDrawing.DrawAstralBladeEffects(sb, pl, vp.EffectiveBladeMistStrength);
            }
        }

        // 3. Мощные, объёмные, агрессивные бело-синие ударные s_rays!
        for (int i = 0; i < HitCap; i++)
        {
            ref readonly HitImpactEntry h = ref _hits[i];
            if (!h.Active) continue;

            float p = Math.Clamp(h.Age / (float)h.MaxAge, 0f, 1f);
            float easeOut = 1f - MathF.Pow(1f - p, 2.4f);
            float fade = MathF.Pow(1f - p, 1.38f);
            float pwr = h.Power01;
            Vector2 scr = h.PosWorld - Main.screenPosition;

            // Объёмный всплеск грозового тумана в точке удара
            EffectDrawing.DrawStormMistCloud(
                sb, h.PosWorld,
                MathHelper.Lerp(82f, 192f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.60f, 1.34f, easeOut),
                h.HitAngle + p * 1.6f, flash01: 1.0f - p * 0.5f, hover01: 0f, opacity: 0.82f * fade, seed: h.Seed
            );

            // Мощные внешние бело-синие / голубые s_rays
            float outerRayRad = MathHelper.Lerp(108f, 360f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.48f, 1.14f, easeOut);
            EffectDrawing.DrawSapphireRays(
                sb, scr, outerRayRad, h.Seed + time * (4.0f + pwr * 2.4f),
                AbyssNavy, (i % 3 == 0) ? WhiteBlue : SkyAzure, HotWhite,
                (0.84f + 0.44f * pwr) * fade,
                MathHelper.Lerp(1.45f, 1.85f, Math.Clamp(pwr, 0f, 1f)),
                MathHelper.Lerp(0.16f, 0.24f, Math.Clamp(pwr, 0f, 1f))
            );

            // Встречный слой штормового фиолета + бело-синего свечения
            if (pwr >= 0.52f)
            {
                EffectDrawing.DrawSapphireRays(
                    sb, scr, outerRayRad * 0.72f, -h.Seed * 1.3f - time * 5.6f,
                    AbyssNavy, StormViolet, WhiteBlue,
                    (0.74f + 0.44f * (pwr - 0.35f)) * fade, 1.58f, 0.17f
                );
            }

            // Агрессивные двойные 3D-кольца пробоя
            float ringRad = MathHelper.Lerp(40f, 140f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.32f, 1.18f, easeOut);
            EffectDrawing.Draw3DGyroscopeQuad(
                sb, EffectDrawing.SoftShockwaveRing, h.PosWorld, ringRad,
                time * 7.2f + h.Seed, 0f, 1.06f, h.HitAngle,
                (h.IsCrit ? WhiteBlue : SkyAzure) * (0.90f * fade), additive: true
            );
            if (h.IsCrit || pwr >= 0.78f)
            {
                EffectDrawing.Draw3DGyroscopeQuad(
                    sb, EffectDrawing.SoftShockwaveRing, h.PosWorld, ringRad * 0.78f,
                    -time * 8.4f, 0.90f, 0.36f, h.HitAngle + MathHelper.PiOver2,
                    HotWhite * (0.86f * fade), additive: true
                );
            }

            // Резкая агрессивная вспышка разреза CrossFlare
            EffectDrawing.DrawSharpCrossFlare(
                scr, h.HitAngle, p,
                MathHelper.Lerp(120f, 350f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.65f, 1.12f, easeOut),
                MathHelper.Lerp(9f, 20f, Math.Clamp(pwr, 0f, 1f)),
                AbyssNavy, h.IsCrit ? SkyAzure : WhiteBlue, HotWhite,
                opacity: (0.90f + 0.14f * pwr) * fade,
                crossRatio: h.IsCrit ? 0.78f : 0.54f
            );
        }

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ)
            return;

        bool any = false;
        for (int i = 0; i < SlashCap && !any; i++) if (_slashes[i].Active) any = true;
        for (int i = 0; i < ArcCap && !any; i++) if (_arcs[i].Active) any = true;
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

        // 1. Распадающиеся грозовые шлейфы
        for (int i = 0; i < SlashCap; i++)
        {
            ref readonly SlashEntry s = ref _slashes[i];
            if (!s.Active) continue;
            float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
            float diss = MathF.Pow(p, 0.86f);
            float tailClean = 1f - Math.Clamp((p - 0.88f) / 0.12f, 0f, 1f);
            float op = s.StartOpacity * tailClean;
            if (op <= 0.01f) continue;

            EffectDrawing.DrawStormLightningSlashDissolve(
                sb, s.PivotWorld, s.RadiusPx, s.Angle, s.SwingDir, s.ArcLength,
                s.EllipseRot, s.ScaleY, op, s.Surge * (1f - 0.55f * p), diss, s.Seed
            );
        }

        // 2. Все молнии: магистрали рывков, вырывающиеся в стороны разряды и сильная 700px цепная молния!
        for (int i = 0; i < ArcCap; i++)
        {
            ref readonly LightningArcEntry c = ref _arcs[i];
            if (!c.Active) continue;
            float p = Math.Clamp(c.Age / (float)c.MaxAge, 0f, 1f);
            float fade = 1f - p * p;

            if (c.HeavyMist)
            {
                Vector2 mid = (c.FromWorld + c.ToWorld) * 0.5f;
                EffectDrawing.DrawStormMistCloud(
                    sb, mid, Math.Clamp(Vector2.Distance(c.FromWorld, c.ToWorld) * 0.44f, 88f, 225f),
                    (c.ToWorld - c.FromWorld).ToRotation(), flash01: fade, hover01: 0f, opacity: 0.72f * fade, seed: c.Seed
                );
            }

            Vector2 fromScr = c.FromWorld - Main.screenPosition;
            Vector2 toScr = c.ToWorld - Main.screenPosition;

            // Основной мощный бело-синий / голубой ствол молнии
            EffectDrawing.DrawUltraHDLightning(
                sb, fromScr, toScr,
                seed: MathF.Floor(time * 26f) * 5.3f + c.Seed,
                thicknessPx: c.WidthPx * fade,
                maxDisplacementPx: c.MaxDispPx,
                opacity: 0.98f * fade,
                darkShadowColor: AbyssNavy,
                primaryGlowColor: SkyAzure,
                coreColor: HotWhite,
                spawnBranches: c.HasBranches
            );

            // Вторичная параллельная бело-синяя ветвь для объёмной агрессивности!
            EffectDrawing.DrawUltraHDLightning(
                sb, fromScr, toScr,
                seed: MathF.Floor(time * 26f) * 8.7f + c.Seed + 19f,
                thicknessPx: (c.WidthPx * 0.68f) * fade,
                maxDisplacementPx: c.MaxDispPx * 1.28f,
                opacity: 0.86f * fade,
                darkShadowColor: AbyssNavy,
                primaryGlowColor: (i % 2 == 0) ? WhiteBlue : StormViolet,
                coreColor: HotWhite,
                spawnBranches: false
            );
        }

        sb.End();
    }
}
