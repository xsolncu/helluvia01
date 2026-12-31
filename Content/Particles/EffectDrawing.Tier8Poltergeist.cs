#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? PoltergeistFlameSlashShader =>
        GetShader("helluvia01/Content/Effects/PoltergeistFlameSlash");

    public static Effect? PoltergeistFlameSlashDissolveShader =>
        GetShader("helluvia01/Content/Effects/PoltergeistFlameSlashDissolve");

    public static Effect? PoltergeistWraithAuraShader =>
        GetShader("helluvia01/Content/Effects/PoltergeistWraithAura");

    public static readonly ParticleSystemStyle PoltergeistCyanEmberParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(6, 14, 24),
        MainColor = new Color(36, 240, 255),
        CoreColor = new Color(240, 252, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.24f,
        BloomHalo = false,
        Lifetime = 26,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle PoltergeistCrimsonEmberParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(22, 4, 10),
        MainColor = new Color(255, 42, 86),
        CoreColor = new Color(255, 232, 240),
        AlignToVelocity = false,
        AngularVelocity = 0.26f,
        BloomHalo = false,
        Lifetime = 26,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle PoltergeistSoulOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(6, 14, 26),
        MainColor = new Color(64, 224, 245),
        CoreColor = new Color(244, 253, 255),
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle PoltergeistSoulNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(10, 8, 22),
        MainColor = new Color(255, 58, 102),
        CoreColor = new Color(248, 252, 255),
        Lifetime = 18,
        Drag = 0.89f,
        StretchBySpeed = 8.0f
    };

    public static void DrawPoltergeistFlameSlash(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float phase01,
        float surge01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        bool pureBlood = phase01 >= 0.95f;
        Color abyssDark = pureBlood ? new Color(18, 3, 8) : new Color(6, 10, 18);
        Color deepTeal = pureBlood ? new Color(110, 8, 28) : new Color(10, 96, 128);
        Color deepBlood = new(142, 10, 32);
        Color spectralCyan = pureBlood ? new Color(255, 76, 48) : new Color(36, 240, 255);
        Color bloodCrimson = new(255, 34, 72);
        Color ghostWhite = pureBlood ? new Color(255, 224, 228) : new Color(242, 252, 255);

        // -20% прозрачности шлейфа для воздушного, чистого и читаемого силуэта!
        float finalOp = Math.Clamp(opacity * 0.80f, 0f, 1f);

        Effect? fx = PoltergeistFlameSlashShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(finalOp);
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.24f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.24f, 1.0f));
            fx.Parameters["uPhase01"]?.SetValue(Math.Clamp(phase01, 0f, 1f));
            fx.Parameters["uSurge"]?.SetValue(Math.Clamp(surge01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAbyssDark"]?.SetValue(abyssDark.ToVector3());
            fx.Parameters["uDeepTeal"]?.SetValue(deepTeal.ToVector3());
            fx.Parameters["uDeepBlood"]?.SetValue(deepBlood.ToVector3());
            fx.Parameters["uSpectralCyan"]?.SetValue(spectralCyan.ToVector3());
            fx.Parameters["uBloodCrimson"]?.SetValue(bloodCrimson.ToVector3());
            fx.Parameters["uGhostWhite"]?.SetValue(ghostWhite.ToVector3());

            float diam = radiusPx * 2.2896f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        Color fallback = Color.Lerp(spectralCyan, bloodCrimson, phase01);
        DrawCrimsonShadowSweep(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity * 0.80f, surge01, seed, abyssDark, fallback, ghostWhite, transformMatrix);
    }

    public static void DrawPoltergeistFlameSlashDissolve(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float phase01,
        float dissolve01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        bool pureBlood = phase01 >= 0.95f;
        Color abyssDark = pureBlood ? new Color(18, 3, 8) : new Color(6, 10, 18);
        Color deepTeal = pureBlood ? new Color(110, 8, 28) : new Color(10, 96, 128);
        Color deepBlood = new(142, 10, 32);
        Color spectralCyan = pureBlood ? new Color(255, 76, 48) : new Color(36, 240, 255);
        Color bloodCrimson = new(255, 34, 72);
        Color ghostWhite = pureBlood ? new Color(255, 224, 228) : new Color(242, 252, 255);

        float finalOp = Math.Clamp(opacity * 0.80f, 0f, 1f);

        Effect? fx = PoltergeistFlameSlashDissolveShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(finalOp);
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.24f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.24f, 1.0f));
            fx.Parameters["uPhase01"]?.SetValue(Math.Clamp(phase01, 0f, 1f));
            fx.Parameters["uDissolve01"]?.SetValue(Math.Clamp(dissolve01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAbyssDark"]?.SetValue(abyssDark.ToVector3());
            fx.Parameters["uDeepTeal"]?.SetValue(deepTeal.ToVector3());
            fx.Parameters["uDeepBlood"]?.SetValue(deepBlood.ToVector3());
            fx.Parameters["uSpectralCyan"]?.SetValue(spectralCyan.ToVector3());
            fx.Parameters["uBloodCrimson"]?.SetValue(bloodCrimson.ToVector3());
            fx.Parameters["uGhostWhite"]?.SetValue(ghostWhite.ToVector3());

            float diam = radiusPx * 2.6288f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawPoltergeistFlameSlash(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity * (1f - dissolve01), phase01, 0f, seed, transformMatrix);
    }

    public static void DrawPoltergeistWraithAura(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float rotation,
        float phase01,
        float intensity01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 12f)
            return;

        bool pureBlood = phase01 >= 0.95f;
        Color abyssDark = pureBlood ? new Color(18, 3, 8) : new Color(6, 10, 18);
        Color deepTeal = pureBlood ? new Color(110, 8, 28) : new Color(10, 96, 128);
        Color deepBlood = new(142, 10, 32);
        Color spectralCyan = pureBlood ? new Color(255, 76, 48) : new Color(36, 240, 255);
        Color bloodCrimson = new(255, 34, 72);
        Color ghostWhite = pureBlood ? new Color(255, 224, 228) : new Color(242, 252, 255);

        Effect? fx = PoltergeistWraithAuraShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uPhase01"]?.SetValue(Math.Clamp(phase01, 0f, 1f));
            fx.Parameters["uIntensity"]?.SetValue(Math.Clamp(intensity01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uAbyssDark"]?.SetValue(abyssDark.ToVector3());
            fx.Parameters["uDeepTeal"]?.SetValue(deepTeal.ToVector3());
            fx.Parameters["uDeepBlood"]?.SetValue(deepBlood.ToVector3());
            fx.Parameters["uSpectralCyan"]?.SetValue(spectralCyan.ToVector3());
            fx.Parameters["uBloodCrimson"]?.SetValue(bloodCrimson.ToVector3());
            fx.Parameters["uGhostWhite"]?.SetValue(ghostWhite.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        Color col = Color.Lerp(spectralCyan, bloodCrimson, phase01);
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Emission(col, opacity * 0.65f), rotation, bloom.Size() * 0.5f, diameterPx / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Всегда активная спектральная дымка + свечение s_rays на ОБОИХ лезвиях двусторонней глефы (в idle и замахах)
    /// + направленные лучи `DrawWeaponGlowRays` при тяжёлых вращениях и смене фаз!
    /// </summary>
    public static void DrawPoltergeistBladeAuraAndRays(SpriteBatch sb, Player owner)
    {
        if (Main.dedServ || owner == null || !owner.active || owner.dead || owner.invis)
            return;

        var pp = owner.GetModPlayer<global::helluvia01.Content.Items.Weapons.Melee.PoltergeistSeverancePlayer>();
        if (pp.IsWraithDashForm)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float hitFlash = pp.BladeHitFlash01;
        float raysBoost = pp.BladeRaysBoost01;
        float phase01 = pp.IsBloodragePhase ? 1.0f : 0.0f;
        float breath = 0.88f + 0.12f * MathF.Sin(time * 3.4f + owner.whoAmI);

        Color abyssDark = new(6, 10, 18);
        Color spectralCyan = new(36, 240, 255);
        Color bloodCrimson = new(255, 42, 86);
        Color ghostWhite = new(242, 252, 255);
        Color priCol = pp.IsBloodragePhase ? bloodCrimson : spectralCyan;
        Color secCol = pp.IsBloodragePhase ? new Color(255, 86, 56) : bloodCrimson;

        pp.GetCurrentGlaivePose(out Vector2 handWorld, out float drawRot, out bool flip, out float scale);
        Vector2 topMid = pp.GetTopBladeMidWorld();
        Vector2 botMid = pp.GetBottomBladeMidWorld();

        // 1. Живая призрачная дымка PoltergeistWraithAura.fx на ОБОИХ клинках глефы (работает даже в idle!)
        float mistSize = (54f + (pp.HasActivePose ? 26f : 0f) + hitFlash * 32f) * breath;
        float mistOp = Math.Clamp(0.52f + (pp.HasActivePose ? 0.24f : 0f) + hitFlash * 0.22f, 0f, 0.90f);
        DrawPoltergeistWraithAura(sb, topMid, mistSize, drawRot + time * 1.4f, phase01, 0.45f + hitFlash * 0.55f, mistOp, owner.whoAmI * 5.3f + 1.1f);
        DrawPoltergeistWraithAura(sb, botMid, mistSize, drawRot - time * 1.4f, pp.IsBloodragePhase ? 1.0f : 1.0f - phase01, 0.45f + hitFlash * 0.55f, mistOp, owner.whoAmI * 5.3f + 9.7f);

        // 2. Мягкое свечение s_rays на обоих клинках
        float rayRad = (34f + (pp.HasActivePose ? 16f : 0f) + raysBoost * 24f + hitFlash * 36f) * breath;
        float rayOp = Math.Clamp((0.36f + (pp.HasActivePose ? 0.16f : 0f) + raysBoost * 0.24f + hitFlash * 0.42f) * breath, 0f, 0.96f);
        DrawSapphireRays(sb, topMid - Main.screenPosition, rayRad, time * 3.6f + owner.whoAmI, abyssDark, priCol, ghostWhite, rayOp, 1.48f, 0.16f);
        DrawSapphireRays(sb, botMid - Main.screenPosition, rayRad * 0.94f, -time * 3.8f - owner.whoAmI, abyssDark, secCol, ghostWhite, rayOp, 1.48f, 0.16f);

        // 3. Направленные лучи DrawWeaponGlowRays из центра глефы на замахах/ударах/смене фаз
        float rayCharge = Math.Clamp(0.18f * breath + (pp.HasActivePose ? 0.16f : 0f) + raysBoost * 0.60f + hitFlash * 0.52f, 0f, 1f);
        if (rayCharge > 0.10f)
        {
            Texture2D glTex = Texture(global::helluvia01.Content.Items.Weapons.Melee.PoltergeistSeverance.GlowAssetPath).Value;
            Vector2 grip = global::helluvia01.Content.Items.Weapons.Melee.PoltergeistSeverance.CenterGrip;
            Vector2 orig = new Vector2(grip.X, flip ? (glTex.Height - grip.Y) : grip.Y);

            DrawWeaponGlowRays(
                sb, glTex, handWorld, drawRot, orig, scale,
                flip ? SpriteEffects.FlipVertically : SpriteEffects.None,
                global::helluvia01.Content.Items.Weapons.Melee.PoltergeistSeverance.CenterCoreUv,
                rayCharge,
                abyssDark, priCol, ghostWhite,
                padScale: 2.30f,
                rayLength: MathHelper.Lerp(0.24f, 0.56f, Math.Clamp(raysBoost * 0.7f + hitFlash * 0.5f, 0f, 1f)),
                rayDensity: 12f,
                intensity: 0.56f + raysBoost * 0.68f + hitFlash * 0.48f
            );
        }
    }

    public static void SpawnPoltergeistBurst(Vector2 centerWorld, float phase01 = 0.5f, int count = 14, float minSpeed = 5f, float maxSpeed = 19f)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            bool useCrimson = phase01 >= 0.75f ? (i % 4 != 0) : (phase01 <= 0.25f ? (i % 4 == 0) : (i % 2 == 0));
            ParticleSystemStyle st = (i % 4) switch
            {
                0 => useCrimson ? PoltergeistCrimsonEmberParticle : PoltergeistCyanEmberParticle,
                1 => PoltergeistSoulOrbParticle,
                2 => useCrimson ? PoltergeistSoulNeedleParticle : PoltergeistCyanEmberParticle,
                _ => PoltergeistCrimsonEmberParticle
            };
            Vector2 vel = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(minSpeed, maxSpeed);
            ParticleSystem.Spawn(st, centerWorld + Main.rand.NextVector2Circular(18f, 18f), vel, Main.rand.NextFloat(0.75f, 1.50f), Main.rand.Next(16, 26));
        }
    }
}

/// <summary>
/// Управляет всеми призрачными эффектами Poltergeist Severance:
/// - Испаряющиеся вверх шлейфы эктоплазмы/крови (`PoltergeistFlameSlashDissolve.fx`);
/// - Спектральные цепи душ (`EmitSoulChain`), 2.5D ударные кольца, сквозные выбросы душ;
/// - Форма Живого Призрака с длинным двухцветным трейлом в рывках;
/// - Постоянная призрачная аура на обоих лезвиях + многослойные ударные `s_rays`.
/// </summary>
public sealed class PoltergeistAfterglowSystem : ModSystem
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
        public float Phase01;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct SoulChainEntry
    {
        public bool Active;
        public Vector2 FromWorld;
        public Vector2 ToWorld;
        public float Phase01;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct SpectralWaveEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public Vector2 DriftVel;
        public float AxisAngle;
        public float StartRad;
        public float EndRad;
        public float Phase01;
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
        public float Phase01;
        public bool IsCrit;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct WraithTrailNode
    {
        public Vector2 PosWorld;
        public int Age;
    }

    private static readonly Color AbyssDark = new(6, 10, 18);
    private static readonly Color DeepTeal = new(10, 96, 128);
    private static readonly Color SpectralCyan = new(36, 240, 255);
    private static readonly Color BloodCrimson = new(255, 42, 86);
    private static readonly Color GhostWhite = new(242, 252, 255);

    private const int SlashCap = 52;
    private const int ChainCap = 40;
    private const int WaveCap = 40;
    private const int HitCap = 48;
    private const int FormTrailCap = 42;
    private const int FormTrailMaxAge = 22;

    private static readonly SlashEntry[] _slashes = new SlashEntry[SlashCap];
    private static readonly SoulChainEntry[] _chains = new SoulChainEntry[ChainCap];
    private static readonly SpectralWaveEntry[] _waves = new SpectralWaveEntry[WaveCap];
    private static readonly HitImpactEntry[] _hits = new HitImpactEntry[HitCap];
    private static int _slashCur, _chainCur, _waveCur, _hitCur;

    private static readonly WraithTrailNode[] _formTrail = new WraithTrailNode[FormTrailCap];
    private static int _formTrailCount;
    private static Vector2 _formHeadWorld;
    private static Vector2 _formHeadDir = Vector2.UnitX;
    private static float _formPhase01;
    private static int _formHeadActiveTicks;

    public static void RecordWraithFormNode(Vector2 worldPos, Vector2 moveDir, float phase01)
    {
        if (Main.dedServ)
            return;

        _formHeadWorld = worldPos;
        if (moveDir.LengthSquared() > 0.04f)
            _formHeadDir = Vector2.Normalize(moveDir);
        _formPhase01 = Math.Clamp(phase01, 0f, 1f);
        _formHeadActiveTicks = 3;

        int keep = Math.Min(_formTrailCount, FormTrailCap - 1);
        for (int i = keep; i > 0; i--)
            _formTrail[i] = _formTrail[i - 1];
        _formTrail[0] = new WraithTrailNode { PosWorld = worldPos, Age = 0 };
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
        float phase01,
        float opacity = 0.90f,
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
            Phase01 = Math.Clamp(phase01, 0f, 1f),
            Seed = seedOverride ?? Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(8, maxAge)
        };
        _slashCur = (_slashCur + 1) % SlashCap;
    }

    public static void EmitSoulChain(Vector2 fromWorld, Vector2 toWorld, float phase01 = 0f, int maxAge = 28)
    {
        if (Main.dedServ)
            return;

        _chains[_chainCur] = new SoulChainEntry
        {
            Active = true,
            FromWorld = fromWorld,
            ToWorld = toWorld,
            Phase01 = Math.Clamp(phase01, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(12, maxAge)
        };
        _chainCur = (_chainCur + 1) % ChainCap;

        EffectDrawing.SpawnPoltergeistBurst(toWorld, phase01, 8, 3.5f, 12f);
    }

    /// <summary>
    /// Взрывная жатва опутанных цепями врагов (Chain-Reap Snap): вертикальный столб духовного пламени + кольца + s_rays + разлёт игл!
    /// </summary>
    public static void EmitSoulChainSnapBurst(Vector2 targetWorld, Vector2 pullToWorld, float phase01)
    {
        if (Main.dedServ)
            return;

        Vector2 pullDir = (pullToWorld - targetWorld).SafeNormalize(Vector2.UnitY);
        EmitSoulChain(targetWorld, pullToWorld, phase01, maxAge: 24);
        EmitSpectralWave(targetWorld, Vector2.UnitY, -2.5f, 20f, 175f, phase01, 20);
        EmitSpectralWave(targetWorld, pullDir, 3.8f, 16f, 130f, phase01, 18);
        EmitHitImpact(targetWorld, pullDir, power01: 1.12f, phase01: phase01, isCrit: true);

        Color nCol = phase01 >= 0.95f ? BloodCrimson : SpectralCyan;
        EffectDrawing.SpawnParallaxNeedleWave(targetWorld, 20, 14f, 56f, nCol, GhostWhite, 0.87f, 7, 18, 1.42f, coneAngle: (-Vector2.UnitY).ToRotation(), coneSpread: 0.95f);
        EffectDrawing.SpawnParallaxNeedleWave(targetWorld, 16, 13f, 50f, nCol, GhostWhite, 0.87f, 7, 17, 1.32f, coneAngle: pullDir.ToRotation(), coneSpread: 0.85f);
    }

    public static void EmitSpectralWave(
        Vector2 worldPos,
        Vector2 axisDir,
        float driftSpeed = 0f,
        float startRad = 22f,
        float endRad = 155f,
        float phase01 = 0f,
        int maxAge = 20)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = axisDir.SafeNormalize(Vector2.UnitX);
        _waves[_waveCur] = new SpectralWaveEntry
        {
            Active = true,
            PosWorld = worldPos,
            DriftVel = dir * driftSpeed,
            AxisAngle = dir.ToRotation(),
            StartRad = startRad,
            EndRad = endRad,
            Phase01 = Math.Clamp(phase01, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _waveCur = (_waveCur + 1) % WaveCap;
    }

    public static void EmitHitImpact(Vector2 hitWorld, Vector2 hitDir, float power01 = 0.72f, float phase01 = 0f, bool isCrit = false)
    {
        if (Main.dedServ)
            return;

        float pwr = Math.Clamp(power01 + (isCrit ? 0.16f : 0f), 0.42f, 1.25f);
        float dirAng = hitDir.SafeNormalize(Main.rand.NextVector2Unit()).ToRotation();

        _hits[_hitCur] = new HitImpactEntry
        {
            Active = true,
            PosWorld = hitWorld + Main.rand.NextVector2Circular(7f, 7f),
            HitAngle = dirAng,
            Power01 = pwr,
            Phase01 = Math.Clamp(phase01, 0f, 1f),
            IsCrit = isCrit,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = (int)MathF.Round(MathHelper.Lerp(13f, 23f, Math.Clamp(pwr, 0f, 1f)))
        };
        _hitCur = (_hitCur + 1) % HitCap;

        int burstCnt = (int)MathF.Round(MathHelper.Lerp(7f, 20f, Math.Clamp(pwr, 0f, 1f)));
        EffectDrawing.SpawnPoltergeistBurst(hitWorld, phase01, burstCnt, 5f, 14f + pwr * 12f);
        Color nCol = Color.Lerp(SpectralCyan, BloodCrimson, phase01);
        EffectDrawing.SpawnParallaxNeedleWave(
            hitWorld, (int)MathF.Round(MathHelper.Lerp(9f, 24f, Math.Clamp(pwr, 0f, 1f))),
            11f, 36f + pwr * 24f, nCol, GhostWhite, 0.88f, 7, 16, 1.18f + pwr * 0.44f
        );
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_slashes, 0, _slashes.Length);
        Array.Clear(_chains, 0, _chains.Length);
        Array.Clear(_waves, 0, _waves.Length);
        Array.Clear(_hits, 0, _hits.Length);
        _formTrailCount = 0;
        _formHeadActiveTicks = 0;
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        if (_formHeadActiveTicks > 0)
            _formHeadActiveTicks--;

        int alive = 0;
        for (int i = 0; i < _formTrailCount; i++)
        {
            _formTrail[i].Age++;
            if (_formTrail[i].Age < FormTrailMaxAge)
                _formTrail[alive++] = _formTrail[i];
        }
        _formTrailCount = alive;

        for (int i = 0; i < SlashCap; i++)
        {
            if (!_slashes[i].Active) continue;
            _slashes[i].Age++;
            if (_slashes[i].Age <= 14 && _slashes[i].Age % 3 == 0)
            {
                ref readonly SlashEntry s = ref _slashes[i];
                float a = s.Angle - s.SwingDir * Main.rand.NextFloat(0.06f, s.ArcLength * 0.78f);
                float la = a - s.EllipseRot;
                float rad = s.RadiusPx * Main.rand.NextFloat(0.56f, 0.96f);
                Vector2 pt = s.PivotWorld + new Vector2(MathF.Cos(la) * rad, MathF.Sin(la) * rad * s.ScaleY).RotatedBy(s.EllipseRot);
                Vector2 upDrift = new Vector2(Main.rand.NextFloat(-2.5f, 2.5f), Main.rand.NextFloat(-5.5f, -1.5f));
                ParticleSystem.Spawn(
                    s.Phase01 > 0.5f ? EffectDrawing.PoltergeistCrimsonEmberParticle : EffectDrawing.PoltergeistCyanEmberParticle,
                    pt, upDrift, Main.rand.NextFloat(0.68f, 1.32f), Main.rand.Next(15, 25)
                );
            }
            if (_slashes[i].Age >= _slashes[i].MaxAge)
                _slashes[i].Active = false;
        }

        for (int i = 0; i < ChainCap; i++)
        {
            if (!_chains[i].Active) continue;
            _chains[i].Age++;
            if (_chains[i].Age >= _chains[i].MaxAge)
                _chains[i].Active = false;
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

        for (int i = 0; i < HitCap; i++)
        {
            if (!_hits[i].Active) continue;
            _hits[i].Age++;
            if (_hits[i].Age >= _hits[i].MaxAge)
                _hits[i].Active = false;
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
            "helluvia01: Poltergeist Severance Impacts, Wraith Form & Blade Aura",
            delegate
            {
                DrawPoltergeistOverlay(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawWraithFormAndTrail(SpriteBatch sb, float time)
    {
        Color pri = Color.Lerp(SpectralCyan, BloodCrimson, _formPhase01);
        Color sec = Color.Lerp(BloodCrimson, SpectralCyan, _formPhase01);

        if (_formTrailCount >= 3)
        {
            Vector2[] pts = new Vector2[_formTrailCount];
            for (int i = 0; i < _formTrailCount; i++)
                pts[i] = _formTrail[i].PosWorld;

            float newestFade = 1f - Math.Clamp(_formTrail[0].Age / (float)FormTrailMaxAge, 0f, 1f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, _formTrailCount - 1), 66f * newestFade, AbyssDark, DeepTeal, pri, 0.88f * newestFade, 0.56f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, _formTrailCount - 1), 34f * newestFade, AbyssDark, sec, pri, 0.94f * newestFade, 0.72f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, _formTrailCount - 1), 13f * newestFade, pri, GhostWhite, GhostWhite, 0.98f * newestFade, 0.86f);
        }

        if (_formHeadActiveTicks > 0)
        {
            Vector2 dir = _formHeadDir.SafeNormalize(Vector2.UnitX);
            float ang = dir.ToRotation();
            float pulse = 0.92f + 0.12f * MathF.Sin(time * 26f);

            EffectDrawing.DrawPoltergeistWraithAura(sb, _formHeadWorld, 148f * pulse, ang + time * 4f, _formPhase01, 1.0f, 0.92f, 17.3f);
            EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, _formHeadWorld + dir * 10f, 48f * pulse, time * 13f, 0f, 1.24f, ang, pri * 0.92f, additive: true);
            EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, _formHeadWorld - dir * 20f, 66f * pulse, -time * 11f, 0f, 1.24f, ang, sec * 0.86f, additive: true);

            Vector2 coreScr = _formHeadWorld - Main.screenPosition;
            EffectDrawing.DrawSapphireRays(sb, coreScr, 142f * pulse, time * 7.4f, AbyssDark, pri, GhostWhite, 1.05f, 1.66f, 0.20f);
            EffectDrawing.DrawSharpCrossFlare((_formHeadWorld + dir * 68f) - Main.screenPosition, ang, 0.16f, 255f * pulse, 18f, AbyssDark, pri, GhostWhite, 0.98f, 0.22f);
        }
    }

    private static void DrawPoltergeistOverlay(SpriteBatch sb)
    {
        int itemType = ModContent.ItemType<global::helluvia01.Content.Items.Weapons.Melee.PoltergeistSeverance>();

        bool anyHits = false;
        for (int i = 0; i < HitCap && !anyHits; i++) if (_hits[i].Active) anyHits = true;
        bool anyWaves = false;
        for (int i = 0; i < WaveCap && !anyWaves; i++) if (_waves[i].Active) anyWaves = true;
        bool anyForm = _formTrailCount >= 2 || _formHeadActiveTicks > 0;

        bool anyHolder = false;
        for (int pIdx = 0; pIdx < Main.maxPlayers && !anyHolder; pIdx++)
        {
            Player pl = Main.player[pIdx];
            if (pl != null && pl.active && !pl.dead && !pl.invis && pl.HeldItem.type == itemType)
                anyHolder = true;
        }

        if (!anyHits && !anyWaves && !anyForm && !anyHolder)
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

        if (anyWaves)
        {
            for (int i = 0; i < WaveCap; i++)
            {
                ref readonly SpectralWaveEntry w = ref _waves[i];
                if (!w.Active) continue;
                float p = Math.Clamp(w.Age / (float)w.MaxAge, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - p, 2.5f);
                float fade = MathF.Pow(1f - p, 1.35f);
                float rad = MathHelper.Lerp(w.StartRad, w.EndRad, ease);
                Color pri = Color.Lerp(SpectralCyan, BloodCrimson, w.Phase01);
                Color sec = w.Phase01 >= 0.95f ? new Color(255, 86, 56) : Color.Lerp(BloodCrimson, SpectralCyan, w.Phase01);

                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad, time * 9.5f + w.Seed, 0f, 1.24f, w.AxisAngle, pri * (0.94f * fade), additive: true);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 0.78f, -time * 11f + w.Seed, 0f, 1.24f, w.AxisAngle, GhostWhite * (0.86f * fade), additive: true);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 1.12f, time * 6.8f, 0f, 1.24f, w.AxisAngle, sec * (0.64f * fade), additive: true);
            }
        }

        if (anyForm)
            DrawWraithFormAndTrail(sb, time);

        if (anyHolder)
        {
            for (int pIdx = 0; pIdx < Main.maxPlayers; pIdx++)
            {
                Player pl = Main.player[pIdx];
                if (pl == null || !pl.active || pl.dead || pl.invis || pl.HeldItem.type != itemType)
                    continue;
                EffectDrawing.DrawPoltergeistBladeAuraAndRays(sb, pl);
            }
        }

        if (anyHits)
        {
            for (int i = 0; i < HitCap; i++)
            {
                ref readonly HitImpactEntry h = ref _hits[i];
                if (!h.Active) continue;

                float p = Math.Clamp(h.Age / (float)h.MaxAge, 0f, 1f);
                float easeOut = 1f - MathF.Pow(1f - p, 2.4f);
                float fade = MathF.Pow(1f - p, 1.38f);
                float pwr = h.Power01;
                Vector2 scr = h.PosWorld - Main.screenPosition;

                Color primary = Color.Lerp(SpectralCyan, BloodCrimson, h.Phase01);
                Color secondary = h.Phase01 >= 0.95f ? new Color(255, 86, 56) : Color.Lerp(BloodCrimson, SpectralCyan, h.Phase01);

                EffectDrawing.DrawPoltergeistWraithAura(
                    sb, h.PosWorld,
                    MathHelper.Lerp(74f, 175f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.60f, 1.30f, easeOut),
                    h.HitAngle + p * 1.4f, h.Phase01, Math.Clamp(pwr, 0f, 1f), 0.78f * fade, h.Seed
                );

                float outerRad = MathHelper.Lerp(98f, 340f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.48f, 1.14f, easeOut);
                EffectDrawing.DrawSapphireRays(
                    sb, scr, outerRad, h.Seed + time * (4.0f + pwr * 2.2f),
                    AbyssDark, primary, GhostWhite,
                    (0.82f + 0.42f * pwr) * fade,
                    MathHelper.Lerp(1.44f, 1.82f, Math.Clamp(pwr, 0f, 1f)),
                    MathHelper.Lerp(0.15f, 0.23f, Math.Clamp(pwr, 0f, 1f))
                );

                if (pwr >= 0.54f)
                {
                    EffectDrawing.DrawSapphireRays(
                        sb, scr, outerRad * 0.72f, -h.Seed * 1.4f - time * 5.2f,
                        AbyssDark, secondary, GhostWhite,
                        (0.74f + 0.40f * (pwr - 0.35f)) * fade, 1.56f, 0.16f
                    );
                }

                float ringRad = MathHelper.Lerp(38f, 134f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.32f, 1.16f, easeOut);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, h.PosWorld, ringRad, time * 7.2f + h.Seed, 0f, 1.06f, h.HitAngle, primary * (0.90f * fade), additive: true);
                if (h.IsCrit || pwr >= 0.78f)
                    EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, h.PosWorld, ringRad * 0.78f, -time * 8.4f, 0.90f, 0.36f, h.HitAngle + MathHelper.PiOver2, secondary * (0.86f * fade), additive: true);

                EffectDrawing.DrawSharpCrossFlare(
                    scr, h.HitAngle, p,
                    MathHelper.Lerp(115f, 345f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.65f, 1.12f, easeOut),
                    MathHelper.Lerp(8.5f, 19f, Math.Clamp(pwr, 0f, 1f)),
                    AbyssDark, primary, GhostWhite,
                    opacity: (0.88f + 0.14f * pwr) * fade,
                    crossRatio: h.IsCrit ? 0.78f : 0.56f
                );
            }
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
        for (int i = 0; i < ChainCap && !any; i++) if (_chains[i].Active) any = true;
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

        // 1. Испаряющиеся вверх шлейфы эктоплазмы и духовного огня
        for (int i = 0; i < SlashCap; i++)
        {
            ref readonly SlashEntry s = ref _slashes[i];
            if (!s.Active) continue;
            float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
            float diss = MathF.Pow(p, 0.88f);
            float op = s.StartOpacity * (1f - Math.Clamp((p - 0.88f) / 0.12f, 0f, 1f));
            if (op <= 0.01f) continue;

            EffectDrawing.DrawPoltergeistFlameSlashDissolve(
                sb, s.PivotWorld, s.RadiusPx, s.Angle, s.SwingDir, s.ArcLength,
                s.EllipseRot, s.ScaleY, op, s.Phase01, diss, s.Seed
            );
        }

        // 2. Призрачные цепи душ (Spectral Soul Chains с живыми звеньями и дугами!)
        Texture2D pix = TextureAssets.MagicPixel.Value;
        Rectangle pRect = new(0, 0, 1, 1);
        for (int i = 0; i < ChainCap; i++)
        {
            ref readonly SoulChainEntry c = ref _chains[i];
            if (!c.Active) continue;
            float p = Math.Clamp(c.Age / (float)c.MaxAge, 0f, 1f);
            float fade = 1f - p * p;

            Vector2 delta = c.ToWorld - c.FromWorld;
            float len = delta.Length();
            if (len < 16f) continue;
            Vector2 dir = delta / len;
            float rot = dir.ToRotation();
            Color pri = Color.Lerp(SpectralCyan, BloodCrimson, c.Phase01);
            Color sec = c.Phase01 >= 0.95f ? new Color(255, 86, 56) : Color.Lerp(BloodCrimson, SpectralCyan, c.Phase01);

            // Рисуем светящиеся звенья спектральной цепи вдоль линии!
            int links = Math.Clamp((int)(len / 24f), 3, 28);
            for (int l = 0; l < links; l++)
            {
                float u = (l + 0.5f) / links;
                Vector2 pt = Vector2.Lerp(c.FromWorld, c.ToWorld, u) - Main.screenPosition;
                bool even = l % 2 == 0;
                float lw = even ? 16f : 11f;
                float lh = even ? 7f : 4.5f;
                sb.Draw(pix, pt, pRect, AbyssDark * (0.90f * fade), rot, new Vector2(0.5f, 0.5f), new Vector2(lw + 3f, lh + 3f), SpriteEffects.None, 0f);
                sb.Draw(pix, pt, pRect, EffectDrawing.Emission(even ? pri : sec, 0.92f * fade), rot, new Vector2(0.5f, 0.5f), new Vector2(lw, lh), SpriteEffects.None, 0f);
                sb.Draw(pix, pt, pRect, EffectDrawing.Emission(GhostWhite, 0.85f * fade), rot, new Vector2(0.5f, 0.5f), new Vector2(lw * 0.55f, lh * 0.42f), SpriteEffects.None, 0f);
            }

            EffectDrawing.DrawUltraHDLightning(
                sb, c.FromWorld - Main.screenPosition, c.ToWorld - Main.screenPosition,
                seed: MathF.Floor(time * 22f) * 5.1f + c.Seed, thicknessPx: 2.4f * fade, maxDisplacementPx: 14f,
                opacity: 0.78f * fade, darkShadowColor: AbyssDark, primaryGlowColor: pri, coreColor: GhostWhite, spawnBranches: false
            );
        }

        sb.End();
    }
}
