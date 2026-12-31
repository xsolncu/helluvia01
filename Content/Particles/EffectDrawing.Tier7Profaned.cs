#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? ProfanedHolySlashShader =>
        GetShader("helluvia01/Content/Effects/ProfanedHolySlash");

    public static Effect? ProfanedAegisBarrierShader =>
        GetShader("helluvia01/Content/Effects/ProfanedAegisBarrier");

    public static readonly ParticleSystemStyle ProfanedEmberShardParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(28, 14, 10),
        MainColor = new Color(246, 134, 24),
        CoreColor = new Color(255, 248, 208),
        AlignToVelocity = false,
        AngularVelocity = 0.24f,
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.92f
    };

    public static readonly ParticleSystemStyle ProfanedHolySparkParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(24, 12, 8),
        MainColor = new Color(255, 198, 56),
        CoreColor = new Color(255, 250, 220),
        Lifetime = 16,
        Drag = 0.90f,
        StretchBySpeed = 6.8f
    };

    public static readonly ParticleSystemStyle ProfanedSanctumOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(28, 14, 10),
        MainColor = new Color(255, 168, 38),
        CoreColor = new Color(255, 248, 214),
        BloomHalo = false,
        Lifetime = 19,
        Drag = 0.92f
    };

    /// <summary>
    /// Рисует священный 2.5D-шлейф осквернённого пламени (ProfanedHolySlash.fx)!
    /// </summary>
    public static void DrawProfanedHolySlash(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float holySurge01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color basaltChar = new(26, 12, 8);
        Color amberFlame = new(234, 108, 18);
        Color sanctumGold = new(255, 198, 58);
        Color holyCore = new(255, 248, 212);

        Effect? fx = ProfanedHolySlashShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.24f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.24f, 1.0f));
            fx.Parameters["uHolySurge"]?.SetValue(Math.Clamp(holySurge01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uBasaltChar"]?.SetValue(basaltChar.ToVector3());
            fx.Parameters["uAmberFlame"]?.SetValue(amberFlame.ToVector3());
            fx.Parameters["uSanctumGold"]?.SetValue(sanctumGold.ToVector3());
            fx.Parameters["uHolyCore"]?.SetValue(holyCore.ToVector3());

            float diam = radiusPx * 2.12f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity * 0.85f, holySurge01, seed, basaltChar, sanctumGold, holyCore, transformMatrix);
    }

    /// <summary>
    /// Рисует гексагональный паладинский барьер щита с динамической рябью в точке попадания снаряда (ProfanedAegisBarrier.fx)!
    /// </summary>
    public static void DrawProfanedAegisBarrier(
        SpriteBatch sb,
        Vector2 worldCenter,
        float widthPx,
        float heightPx,
        float rotation,
        float opacity,
        float staminaFrac,
        float blockEff01,
        float counterReady01,
        float impactProg01,
        Vector2 impactOffsetNorm,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 12f || heightPx <= 12f)
            return;

        Color basaltChar = new(24, 12, 8);
        Color amberFlame = new(234, 112, 22);
        Color sanctumGold = new(255, 202, 64);
        Color holyCore = new(255, 250, 218);

        Effect? fx = ProfanedAegisBarrierShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uStaminaFrac"]?.SetValue(Math.Clamp(staminaFrac, 0f, 1f));
            fx.Parameters["uBlockEff01"]?.SetValue(Math.Clamp(blockEff01, 0f, 1f));
            fx.Parameters["uCounterReady"]?.SetValue(Math.Clamp(counterReady01, 0f, 1f));
            fx.Parameters["uImpactProg"]?.SetValue(Math.Clamp(impactProg01, 0f, 1f));
            fx.Parameters["uImpactPos"]?.SetValue(impactOffsetNorm);
            fx.Parameters["uBasaltChar"]?.SetValue(basaltChar.ToVector3());
            fx.Parameters["uAmberFlame"]?.SetValue(amberFlame.ToVector3());
            fx.Parameters["uSanctumGold"]?.SetValue(sanctumGold.ToVector3());
            fx.Parameters["uHolyCore"]?.SetValue(holyCore.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        Draw3DGyroscopeQuad(sb, GetMagicSeal(MagicSealStyle.AlchemicalTransmutation), worldCenter, widthPx * 0.5f, Main.GlobalTimeWrappedHourly * 2f, 0f, 0.45f, rotation, sanctumGold * opacity, additive: true);
    }
}

/// <summary>
/// Затухающие статические шлейфы Profaned Sanctum Aegis (ZERO дрейфа!).
/// </summary>
public sealed class ProfanedAegisAfterglowSystem : ModSystem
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

    private const int Cap = 28;
    private static readonly SlashEntry[] _slashes = new SlashEntry[Cap];
    private static int _cur;

    public static void EmitSlash(
        Vector2 pivotWorld,
        float radiusPx,
        float angle,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float opacity = 0.72f,
        float surge = 0.85f,
        int maxAge = 14)
    {
        if (Main.dedServ || opacity <= 0.02f)
            return;

        _slashes[_cur] = new SlashEntry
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
        _cur = (_cur + 1) % Cap;
    }

    public override void OnWorldUnload() => Array.Clear(_slashes, 0, _slashes.Length);

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < Cap; i++)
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
        for (int i = 0; i < Cap && !any; i++)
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

        for (int i = 0; i < Cap; i++)
        {
            ref readonly SlashEntry s = ref _slashes[i];
            if (!s.Active) continue;
            float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
            float op = s.StartOpacity * MathF.Pow(1f - p, 1.32f);
            if (op <= 0.01f) continue;

            EffectDrawing.DrawProfanedHolySlash(
                sb, s.PivotWorld, s.RadiusPx, s.Angle, s.SwingDir,
                s.ArcLength, s.EllipseRot, s.ScaleY, op, s.Surge * (1f - 0.3f * p), s.Seed
            );
        }

        sb.End();
    }
}
