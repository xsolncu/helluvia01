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
    public static Effect? ExoGauntletPunchArcShader =>
        GetShader("helluvia01/Content/Effects/ExoGauntletPunchArc");

    public static Effect? ExoGauntletShockConeShader =>
        GetShader("helluvia01/Content/Effects/ExoGauntletShockCone");

    public static Effect? ExoGauntletReverseRingShader =>
        GetShader("helluvia01/Content/Effects/ExoGauntletReverseRing");

    public static Effect? ExoGauntletTwinBeamShader =>
        GetShader("helluvia01/Content/Effects/ExoGauntletTwinBeam");

    public static readonly ParticleSystemStyle ExoGauntletPlasmaOrb = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(4, 24, 24),
        MainColor = new Color(28, 255, 178),
        CoreColor = new Color(234, 255, 250),
        BloomHalo = false,
        Lifetime = 20,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle ExoGauntletGoldSpark = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(28, 18, 4),
        MainColor = new Color(255, 198, 56),
        CoreColor = new Color(255, 250, 224),
        BloomHalo = false,
        Lifetime = 20,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle ExoGauntletHexShard = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(4, 22, 28),
        MainColor = new Color(36, 232, 255),
        CoreColor = new Color(234, 255, 250),
        AlignToVelocity = false,
        AngularVelocity = 0.30f,
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.89f
    };

    public static readonly ParticleSystemStyle ExoGauntletMachNeedle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(4, 24, 24),
        MainColor = new Color(32, 255, 186),
        CoreColor = new Color(238, 255, 252),
        Lifetime = 15,
        Drag = 0.88f,
        StretchBySpeed = 9.0f
    };

    public static void PlayHydraulicPunchSound(Vector2 worldPos, float pitchShift = 0f, float volume = 1.0f, bool isHeavy = false)
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = Math.Clamp(0.18f + pitchShift, -0.75f, 0.75f), Volume = volume * 0.88f }, worldPos);
        SoundEngine.PlaySound(SoundID.DD2_MonkStaffGroundImpact with { Pitch = Math.Clamp(-0.18f + pitchShift * 0.6f, -0.8f, 0.5f), Volume = volume * (isHeavy ? 0.98f : 0.72f) }, worldPos);
        if (isHeavy)
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = Math.Clamp(-0.12f + pitchShift * 0.5f, -0.7f, 0.5f), Volume = volume * 0.92f }, worldPos);
    }

    public static void DrawExoGauntletPunchArc(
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

        Color exoDark = new(4, 22, 24);
        Color exoMint = new(28, 255, 178);
        Color exoCyan = new(36, 232, 255);
        Color exoGold = new(255, 198, 56);
        Color exoCore = new(234, 255, 250);

        float finalOp = Math.Clamp(opacity * 0.86f, 0f, 1f);

        Effect? fx = ExoGauntletPunchArcShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(finalOp);
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.24f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.24f, 1.0f));
            fx.Parameters["uSurge"]?.SetValue(Math.Clamp(surge01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uExoDark"]?.SetValue(exoDark.ToVector3());
            fx.Parameters["uExoMint"]?.SetValue(exoMint.ToVector3());
            fx.Parameters["uExoCyan"]?.SetValue(exoCyan.ToVector3());
            fx.Parameters["uExoGold"]?.SetValue(exoGold.ToVector3());
            fx.Parameters["uExoCore"]?.SetValue(exoCore.ToVector3());

            float diam = radiusPx * 2.2896f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, finalOp * 0.75f, surge01, seed, exoDark, exoMint, exoCore, transformMatrix);
    }

    public static void DrawExoGauntletShockCone(
        SpriteBatch sb,
        Vector2 originWorld,
        Vector2 dirNorm,
        float lengthPx,
        float widthPx,
        float progress01,
        float overdrive01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || lengthPx <= 16f || widthPx <= 12f)
            return;

        Color exoDark = new(4, 22, 24);
        Color exoMint = new(28, 255, 178);
        Color exoCyan = new(36, 232, 255);
        Color exoGold = new(255, 198, 56);
        Color exoCore = new(234, 255, 250);

        Vector2 midWorld = originWorld + dirNorm * (lengthPx * 0.5f);
        float rot = dirNorm.ToRotation();

        Effect? fx = ExoGauntletShockConeShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress01"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uOverdrive01"]?.SetValue(Math.Clamp(overdrive01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uExoDark"]?.SetValue(exoDark.ToVector3());
            fx.Parameters["uExoMint"]?.SetValue(exoMint.ToVector3());
            fx.Parameters["uExoCyan"]?.SetValue(exoCyan.ToVector3());
            fx.Parameters["uExoGold"]?.SetValue(exoGold.ToVector3());
            fx.Parameters["uExoCore"]?.SetValue(exoCore.ToVector3());

            DrawShaderQuad(sb, fx, midWorld, rot, lengthPx, widthPx, transformMatrix);
            return;
        }

        Vector2 endWorld = originWorld + dirNorm * lengthPx;
        DrawSeamlessTaperedTrailMesh(sb, originWorld, new Vector2[] { midWorld, endWorld }, widthPx * 0.45f, exoDark, exoMint, exoCore, opacity, 0.78f);
    }

    public static void DrawExoGauntletReverseRing(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float rotation,
        float progress01,
        bool isReverseIntoPlayer,
        float overdrive01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 16f)
            return;

        Color exoDark = new(4, 22, 24);
        Color exoMint = new(28, 255, 178);
        Color exoCyan = new(36, 232, 255);
        Color exoGold = new(255, 198, 56);
        Color exoCore = new(234, 255, 250);

        Effect? fx = ExoGauntletReverseRingShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress01"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uReverse01"]?.SetValue(isReverseIntoPlayer ? 1.0f : 0.0f);
            fx.Parameters["uOverdrive01"]?.SetValue(Math.Clamp(overdrive01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uExoDark"]?.SetValue(exoDark.ToVector3());
            fx.Parameters["uExoMint"]?.SetValue(exoMint.ToVector3());
            fx.Parameters["uExoCyan"]?.SetValue(exoCyan.ToVector3());
            fx.Parameters["uExoGold"]?.SetValue(exoGold.ToVector3());
            fx.Parameters["uExoCore"]?.SetValue(exoCore.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Texture2D ring = SoftShockwaveRing;
        float sc = diameterPx / ring.Width;
        sb.Draw(ring, worldCenter - Main.screenPosition, null, Emission(exoMint, opacity * (1f - progress01)), rotation, ring.Size() * 0.5f, sc, SpriteEffects.None, 0f);
    }

    public static void DrawExoGauntletTwinBeam(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 dirNorm,
        float lengthPx,
        float widthPx,
        float charge01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || lengthPx <= 16f || widthPx <= 8f)
            return;

        Color exoDark = new(4, 22, 24);
        Color exoMint = new(28, 255, 178);
        Color exoCyan = new(36, 232, 255);
        Color exoGold = new(255, 198, 56);
        Color exoCore = new(234, 255, 250);

        Vector2 midWorld = startWorld + dirNorm * (lengthPx * 0.5f);
        float rot = dirNorm.ToRotation();

        Effect? fx = ExoGauntletTwinBeamShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCharge01"]?.SetValue(Math.Clamp(charge01, 0.1f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uExoDark"]?.SetValue(exoDark.ToVector3());
            fx.Parameters["uExoMint"]?.SetValue(exoMint.ToVector3());
            fx.Parameters["uExoCyan"]?.SetValue(exoCyan.ToVector3());
            fx.Parameters["uExoGold"]?.SetValue(exoGold.ToVector3());
            fx.Parameters["uExoCore"]?.SetValue(exoCore.ToVector3());

            DrawShaderQuad(sb, fx, midWorld, rot, lengthPx, widthPx, transformMatrix);
            return;
        }

        Vector2 endWorld = startWorld + dirNorm * lengthPx;
        DrawSeamlessTaperedTrailMesh(sb, startWorld, new Vector2[] { midWorld, endWorld }, widthPx * 0.55f, exoDark, exoMint, exoCore, opacity, 0.85f);
    }

    public static void SpawnExoGauntletBurst(Vector2 centerWorld, int count = 16, float minSpeed = 5f, float maxSpeed = 22f)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            ParticleSystemStyle st = (i % 4) switch
            {
                0 => ExoGauntletPlasmaOrb,
                1 => ExoGauntletGoldSpark,
                2 => ExoGauntletHexShard,
                _ => ExoGauntletMachNeedle
            };
            Vector2 vel = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(minSpeed, maxSpeed);
            ParticleSystem.Spawn(st, centerWorld + Main.rand.NextVector2Circular(16f, 16f), vel, Main.rand.NextFloat(0.68f, 1.45f), Main.rand.Next(13, 23));
        }
    }

    /// <summary>
    /// Втягивает острые частицы `parallaxNeedle` со всех сторон ПРЯМО В ПЕРЧАТКУ (без слепящего засвета!).
    /// Каждая игла появляется на кольце `minRadiusPx..maxRadiusPx` и летит точно в центр перчатки,
    /// плавно исчезая ровно при достижении ядра!
    /// </summary>
    public static void SpawnInwardParallaxNeedles(
        Vector2 targetWorld,
        int count,
        float minRadiusPx = 46f,
        float maxRadiusPx = 128f,
        bool isGold = false,
        float scaleMult = 1.05f)
    {
        if (Main.dedServ || count <= 0)
            return;

        Color pri = isGold ? new Color(255, 198, 56) : new Color(28, 255, 178);
        Color sec = isGold ? new Color(28, 255, 178) : new Color(36, 232, 255);
        Color core = new Color(234, 255, 250);

        for (int i = 0; i < count; i++)
        {
            float ang = Main.rand.NextFloat(0f, MathHelper.TwoPi);
            float dist = Main.rand.NextFloat(minRadiusPx, maxRadiusPx);
            Vector2 spawnPos = targetWorld + ang.ToRotationVector2() * dist;
            Vector2 inDir = (targetWorld - spawnPos).SafeNormalize(Vector2.UnitX);
            int life = Main.rand.Next(7, 12);
            // Скорость подобрана с учётом drag (~0.92), чтобы игла втянулась точно в центр перчатки!
            float spd = Math.Clamp((dist / Math.Max(4, life)) * 1.42f, 8.5f, 26f);

            SpawnParallaxNeedleWave(
                spawnPos, 1,
                spd * 0.92f, spd * 1.08f,
                (i % 3 == 0) ? sec : pri, core,
                0.92f, life, life + 1, scaleMult * Main.rand.NextFloat(0.82f, 1.18f),
                coneAngle: inDir.ToRotation(), coneSpread: 0.06f
            );
        }
    }
}

/// <summary>
/// Тотальная система эффектов для Exo-Engineer Gauntlets (Тир 9 #4/5 · v94_1):
/// - **Пройденные сквозь игрока shockwave** (`ShockRingEntry` + `MachWave3DEntry` имеют реальный вектор `VelWorld` ОТ направления удара и плавно исчезают через `opacity` и `scale`!);
/// - **Кинетический выброс вперёд (`EmitKineticFunnelPunch`)**: 14 изогнутых энергетических потоков (`FunnelStreamEntry`) собираются сзади и вокруг игрока в фокусную точку перед кулаком ->
///   рождают центральный взрыв (откуда летят shockwave НАЗАД сквозь игрока) -> перенаправляются в концентрированный поток энергии вперёд!
/// </summary>
public sealed class ExoGauntletsFxSystem : ModSystem
{
    private struct ShockConeEntry
    {
        public bool Active;
        public Vector2 OriginWorld;
        public Vector2 DirNorm;
        public float LengthPx;
        public float WidthPx;
        public bool IsOverdrive;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct ShockRingEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public Vector2 VelWorld;
        public float Drag;
        public float StartDiamPx;
        public float EndDiamPx;
        public float Rotation;
        public bool IsReverse;
        public bool IsOverdrive;
        public float Seed;
        public int DelayTicks;
        public int Age;
        public int MaxAge;
    }

    private struct MachWave3DEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public Vector2 DriftVel;
        public float Drag;
        public float AxisAngle;
        public float StartRad;
        public float EndRad;
        public bool IsGold;
        public float Seed;
        public int DelayTicks;
        public int Age;
        public int MaxAge;
    }

    /// <summary>
    /// Изогнутый энергетический поток, собирающийся сзади/сверху/снизу игрока в фокусную точку удара
    /// и затем прорывающийся вперёд в концентрированную струю (точная реализация эскиза!).
    /// </summary>
    private struct FunnelStreamEntry
    {
        public bool Active;
        public Vector2 StartWorld;
        public Vector2 CtrlWorld;
        public Vector2 FocalWorld;
        public Vector2 OutEndWorld;
        public float WidthPx;
        public bool IsGold;
        public int DelayTicks;
        public int Age;
        public int MaxAge;
    }

    private struct WarpCorridorEntry
    {
        public bool Active;
        public Vector2 FromWorld;
        public Vector2 ToWorld;
        public float WidthPx;
        public bool IsGoldOverdrive;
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

    private static readonly Color ExoDark = new(4, 22, 24);
    private static readonly Color ExoMint = new(28, 255, 178);
    private static readonly Color ExoCyan = new(36, 232, 255);
    private static readonly Color ExoGold = new(255, 198, 56);
    private static readonly Color ExoCore = new(234, 255, 250);

    private const int ConeCap = 32;
    private const int RingCap = 72;
    private const int MachCap = 80;
    private const int FunnelCap = 128;
    private const int CorridorCap = 24;
    private const int HitCap = 56;

    private static readonly ShockConeEntry[] _cones = new ShockConeEntry[ConeCap];
    private static readonly ShockRingEntry[] _rings = new ShockRingEntry[RingCap];
    private static readonly MachWave3DEntry[] _machs = new MachWave3DEntry[MachCap];
    private static readonly FunnelStreamEntry[] _funnels = new FunnelStreamEntry[FunnelCap];
    private static readonly WarpCorridorEntry[] _corridors = new WarpCorridorEntry[CorridorCap];
    private static readonly HitImpactEntry[] _hits = new HitImpactEntry[HitCap];
    private static int _coneCur, _ringCur, _machCur, _funnelCur, _corridorCur, _hitCur;

    public static void EmitShockCone(Vector2 originWorld, Vector2 dir, float lengthPx, float widthPx, bool isOverdrive = false, int maxAge = 16)
    {
        if (Main.dedServ)
            return;

        _cones[_coneCur] = new ShockConeEntry
        {
            Active = true,
            OriginWorld = originWorld,
            DirNorm = dir.SafeNormalize(Vector2.UnitX),
            LengthPx = lengthPx,
            WidthPx = widthPx,
            IsOverdrive = isOverdrive,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(8, maxAge)
        };
        _coneCur = (_coneCur + 1) % ConeCap;
    }

    public static void EmitShockRing(
        Vector2 worldCenter,
        float diameterPx,
        bool isReverse = false,
        bool isOverdrive = false,
        int maxAge = 18,
        int delayTicks = 0,
        Vector2 velocityWorld = default,
        float startScale = 0.55f)
    {
        if (Main.dedServ)
            return;

        float endDiam = MathF.Max(48f, diameterPx);
        _rings[_ringCur] = new ShockRingEntry
        {
            Active = true,
            PosWorld = worldCenter,
            VelWorld = velocityWorld,
            Drag = velocityWorld.LengthSquared() > 0.1f ? 0.93f : 1.0f,
            StartDiamPx = MathF.Max(24f, endDiam * Math.Clamp(startScale, 0.25f, 1.0f)),
            EndDiamPx = endDiam,
            Rotation = Main.rand.NextFloat(0f, MathHelper.TwoPi),
            IsReverse = isReverse,
            IsOverdrive = isOverdrive,
            Seed = Main.rand.NextFloat(0f, 100f),
            DelayTicks = Math.Max(0, delayTicks),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _ringCur = (_ringCur + 1) % RingCap;
    }

    public static void EmitMach3DWave(
        Vector2 posWorld,
        Vector2 axisDir,
        float driftSpeed,
        float startRad,
        float endRad,
        bool isGold = false,
        int maxAge = 16,
        int delayTicks = 0,
        float drag = 0.92f)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = axisDir.SafeNormalize(Vector2.UnitX);
        _machs[_machCur] = new MachWave3DEntry
        {
            Active = true,
            PosWorld = posWorld,
            DriftVel = dir * driftSpeed,
            Drag = drag,
            AxisAngle = dir.ToRotation(),
            StartRad = startRad,
            EndRad = endRad,
            IsGold = isGold,
            Seed = Main.rand.NextFloat(0f, 100f),
            DelayTicks = Math.Max(0, delayTicks),
            Age = 0,
            MaxAge = Math.Max(8, maxAge)
        };
        _machCur = (_machCur + 1) % MachCap;
    }

    /// <summary>
    /// ПРОЛЕТАЮЩИЙ СКВОЗЬ ИГРОКА ДВОЙНОЙ ОБРАТНЫЙ SHOCKWAVE (v94_1):
    /// Волны рождаются в точке удара/взрыва перед кулаком, имеют реальную скорость ОТ направления удара (`-punchDir`),
    /// физически ПРОХОДЯТ СКВОЗЬ ПЕРСОНАЖА, улетают за спину и мягко исчезают через `opacity` и `scale`!
    /// </summary>
    public static void EmitDoubleReverseShockwaveIntoPlayer(Player owner, Vector2 punchOrigin, Vector2 punchDir, float power01 = 1.0f)
    {
        if (Main.dedServ || owner == null || !owner.active)
            return;

        Vector2 dir = punchDir.SafeNormalize(Vector2.UnitX * owner.direction);
        Vector2 backDir = -dir;
        float p = Math.Clamp(power01, 0.55f, 1.65f);

        // 1. Два наклонных 3D shockwave-кольца отдачи, летящие с высокой скоростью ОТ удара НАЗАД сквозь игрока!
        EmitMach3DWave(punchOrigin, backDir, 13.5f * p, 24f * p, 148f * p, isGold: false, maxAge: 17, delayTicks: 0, drag: 0.94f);
        EmitMach3DWave(punchOrigin + dir * 10f, backDir, 16.5f * p, 30f * p, 188f * p, isGold: true, maxAge: 20, delayTicks: 3, drag: 0.94f);

        // 2. Два 2D шейдерных кольца отдачи (`ExoGauntletReverseRing.fx`), летящие назад сквозь игрока с мягким scale + opacity fade!
        EmitShockRing(punchOrigin, 210f * p, isReverse: false, isOverdrive: p >= 1.10f, maxAge: 17, delayTicks: 0, velocityWorld: backDir * (12.5f * p), startScale: 0.42f);
        EmitShockRing(punchOrigin, 275f * p, isReverse: false, isOverdrive: true, maxAge: 20, delayTicks: 4, velocityWorld: backDir * (15.0f * p), startScale: 0.38f);

        // 3. Обратный конус параллакс-игл и выхлоп искр сквозь спину игрока!
        EffectDrawing.SpawnParallaxNeedleWave(
            owner.MountedCenter + backDir * 8f,
            (int)MathF.Round(13 * p),
            15f * p, 52f * p,
            p >= 1.15f ? ExoGold : ExoMint, ExoCore,
            0.86f, 6, 16, 1.18f * p,
            coneAngle: backDir.ToRotation(), coneSpread: 0.88f
        );
        EffectDrawing.SpawnExoGauntletBurst(owner.MountedCenter + backDir * 14f, (int)MathF.Round(8 * p), 4f, 14f * p);
    }

    /// <summary>
    /// ПОЛНОЦЕННЫЙ МОЩНЫЙ ПРЯМОЙ УДАР ВПЕРЁД С ВЫБРОСОМ ЭНЕРГИИ (по зелёному эскизу v94_1!):
    /// 1) 14 изогнутых энергетических потоков собираются СЗАДИ, СВЕРХУ и СНИЗУ игрока, сходясь в фокусную точку перед кулаком;
    /// 2) В фокусном центре рождается плотный взрыв (`focalWorld`), из которого НАЗАД СКВОЗЬ ПЕРСОНАЖА вылетают 2-3 shockwave;
    /// 3) Вся собранная энергия перенаправляется ВПЕРЁД в мощный концентрированный поток (`ExoGauntletShockCone.fx` v2 +
    ///    вперёд-ускоряющиеся 3D Mach-кольца + шквал `parallaxNeedle` вперёд)!
    /// </summary>
    public static void EmitKineticFunnelPunch(
        Player owner,
        Vector2 focalWorld,
        Vector2 punchDir,
        float streamLenPx,
        float streamWidthPx,
        float power01 = 1.0f,
        bool isOverdrive = false)
    {
        if (Main.dedServ || owner == null || !owner.active)
            return;

        Vector2 dir = punchDir.SafeNormalize(Vector2.UnitX * owner.direction);
        Vector2 backDir = -dir;
        Vector2 perp = new(-dir.Y, dir.X);
        float p = Math.Clamp(power01, 0.70f, 1.65f);

        // 1. 14 сходящихся изогнутых энергетических потоков (сзади/сверху/снизу игрока -> в фокусный центр -> вперёд в поток!)
        int streamCnt = isOverdrive ? 16 : 12;
        for (int i = 0; i < streamCnt; i++)
        {
            float side = (i % 2 == 0) ? 1f : -1f;
            float spreadFrac = ((i / 2) + 0.5f) / (streamCnt * 0.5f); // 0..1 от ближнего к широкому вееру сзади!
            float backDist = MathHelper.Lerp(68f, 165f, spreadFrac) * p * Main.rand.NextFloat(0.85f, 1.18f);
            float lateral = side * MathHelper.Lerp(32f, 148f, spreadFrac) * p * Main.rand.NextFloat(0.85f, 1.18f);

            Vector2 startPt = owner.MountedCenter + backDir * backDist + perp * lateral;
            Vector2 ctrlPt = owner.MountedCenter + backDir * (backDist * 0.25f) + perp * (lateral * 0.58f);
            float outSpread = side * MathHelper.Lerp(4f, streamWidthPx * 0.24f, spreadFrac);
            float outLen = streamLenPx * Main.rand.NextFloat(0.68f, 1.08f);
            Vector2 outEnd = focalWorld + dir * outLen + perp * outSpread;

            _funnels[_funnelCur] = new FunnelStreamEntry
            {
                Active = true,
                StartWorld = startPt,
                CtrlWorld = ctrlPt,
                FocalWorld = focalWorld,
                OutEndWorld = outEnd,
                WidthPx = MathHelper.Lerp(11f, 5.5f, spreadFrac) * (isOverdrive ? 1.22f : 1.0f),
                IsGold = isOverdrive && (i % 3 == 0),
                DelayTicks = i % 3,
                Age = 0,
                MaxAge = isOverdrive ? 16 : 13
            };
            _funnelCur = (_funnelCur + 1) % FunnelCap;

            // Втягивающиеся искры вдоль каждой сходящейся линии к фокусному центру!
            Vector2 inVel = (focalWorld - startPt).SafeNormalize(dir) * Main.rand.NextFloat(10f, 19f);
            ParticleSystem.Spawn(
                (i % 3 == 0) ? EffectDrawing.ExoGauntletGoldSpark : EffectDrawing.ExoGauntletPlasmaOrb,
                startPt, inVel, Main.rand.NextFloat(0.65f, 1.20f), 11
            );
        }

        // 2. Взрыв в фокусном центре -> ПРОЛЕТАЮЩИЕ НАЗАД СКВОЗЬ ИГРОКА SHOCKWAVE!
        EmitDoubleReverseShockwaveIntoPlayer(owner, focalWorld, dir, p);
        EmitHitImpact(focalWorld, dir, 0.92f * p, isCrit: isOverdrive);

        // 3. Перенаправление энергии ВПЕРЁД в концентрированный поток (`ExoGauntletShockCone.fx` v2 + Mach-кольца + needleParallax)!
        EmitShockCone(focalWorld - dir * 12f, dir, streamLenPx, streamWidthPx, isOverdrive: isOverdrive, maxAge: isOverdrive ? 18 : 15);
        EmitMach3DWave(focalWorld + dir * 14f, dir, 14.5f * p, 18f * p, 118f * p, isGold: isOverdrive, maxAge: 14, delayTicks: 0, drag: 0.93f);
        EmitMach3DWave(focalWorld + dir * 26f, dir, 22.0f * p, 14f * p, 88f * p, isGold: false, maxAge: 15, delayTicks: 2, drag: 0.95f);

        EffectDrawing.SpawnParallaxNeedleWave(
            focalWorld, isOverdrive ? 34 : 22,
            22f * p, (isOverdrive ? 88f : 66f) * p,
            isOverdrive ? ExoGold : ExoMint, ExoCore,
            0.88f, 8, 19, (isOverdrive ? 1.50f : 1.28f) * p,
            coneAngle: dir.ToRotation(), coneSpread: 0.34f // Узкий концентрированный поток вперёд!
        );
        EffectDrawing.SpawnParallaxNeedleWave(
            focalWorld, isOverdrive ? 16 : 10,
            14f * p, 48f * p,
            ExoCyan, ExoCore,
            0.86f, 6, 15, 1.18f * p,
            coneAngle: dir.ToRotation(), coneSpread: 0.85f // Рассеивающийся внешний шлейф!
        );
    }

    public static void EmitWarpCorridor(Vector2 fromWorld, Vector2 toWorld, float widthPx = 22f, bool isGoldOverdrive = false, int maxAge = 24)
    {
        if (Main.dedServ)
            return;

        _corridors[_corridorCur] = new WarpCorridorEntry
        {
            Active = true,
            FromWorld = fromWorld,
            ToWorld = toWorld,
            WidthPx = widthPx,
            IsGoldOverdrive = isGoldOverdrive,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(12, maxAge)
        };
        _corridorCur = (_corridorCur + 1) % CorridorCap;

        Vector2 d = (toWorld - fromWorld).SafeNormalize(Vector2.UnitX);
        EmitShockRing(fromWorld, 195f, isReverse: false, isOverdrive: isGoldOverdrive, maxAge: 18, velocityWorld: -d * 5f);
        EmitShockRing(toWorld, 230f, isReverse: false, isOverdrive: isGoldOverdrive, maxAge: 20, velocityWorld: d * 4f);
    }

    public static void EmitHitImpact(Vector2 hitWorld, Vector2 hitDir, float power01 = 0.80f, bool isCrit = false)
    {
        if (Main.dedServ)
            return;

        float pwr = Math.Clamp(power01 + (isCrit ? 0.18f : 0f), 0.45f, 1.40f);
        float dirAng = hitDir.SafeNormalize(Main.rand.NextVector2Unit()).ToRotation();

        _hits[_hitCur] = new HitImpactEntry
        {
            Active = true,
            PosWorld = hitWorld + Main.rand.NextVector2Circular(8f, 8f),
            HitAngle = dirAng,
            Power01 = pwr,
            IsCrit = isCrit,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = (int)MathF.Round(MathHelper.Lerp(12f, 22f, Math.Clamp(pwr, 0f, 1f)))
        };
        _hitCur = (_hitCur + 1) % HitCap;

        EffectDrawing.SpawnExoGauntletBurst(hitWorld, (int)MathF.Round(8f + pwr * 12f), 5f, 16f + pwr * 12f);
        EffectDrawing.SpawnParallaxNeedleWave(
            hitWorld, (int)MathF.Round(10f + pwr * 14f),
            13f, 40f + pwr * 26f,
            isCrit ? ExoGold : ExoMint, ExoCore,
            0.87f, 7, 17, 1.18f + pwr * 0.42f
        );
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_cones, 0, _cones.Length);
        Array.Clear(_rings, 0, _rings.Length);
        Array.Clear(_machs, 0, _machs.Length);
        Array.Clear(_funnels, 0, _funnels.Length);
        Array.Clear(_corridors, 0, _corridors.Length);
        Array.Clear(_hits, 0, _hits.Length);
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < ConeCap; i++)
        {
            if (!_cones[i].Active) continue;
            _cones[i].Age++;
            if (_cones[i].Age >= _cones[i].MaxAge) _cones[i].Active = false;
        }

        for (int i = 0; i < RingCap; i++)
        {
            if (!_rings[i].Active) continue;
            if (_rings[i].DelayTicks > 0)
            {
                _rings[i].DelayTicks--;
                continue;
            }
            _rings[i].PosWorld += _rings[i].VelWorld;
            _rings[i].VelWorld *= _rings[i].Drag;
            _rings[i].Age++;
            if (_rings[i].Age >= _rings[i].MaxAge) _rings[i].Active = false;
        }

        for (int i = 0; i < MachCap; i++)
        {
            if (!_machs[i].Active) continue;
            if (_machs[i].DelayTicks > 0)
            {
                _machs[i].DelayTicks--;
                continue;
            }
            _machs[i].Age++;
            _machs[i].PosWorld += _machs[i].DriftVel;
            _machs[i].DriftVel *= _machs[i].Drag;
            if (_machs[i].Age >= _machs[i].MaxAge) _machs[i].Active = false;
        }

        for (int i = 0; i < FunnelCap; i++)
        {
            if (!_funnels[i].Active) continue;
            if (_funnels[i].DelayTicks > 0)
            {
                _funnels[i].DelayTicks--;
                continue;
            }
            _funnels[i].Age++;
            if (_funnels[i].Age >= _funnels[i].MaxAge) _funnels[i].Active = false;
        }

        for (int i = 0; i < CorridorCap; i++)
        {
            if (!_corridors[i].Active) continue;
            _corridors[i].Age++;
            if (_corridors[i].Age >= _corridors[i].MaxAge) _corridors[i].Active = false;
        }

        for (int i = 0; i < HitCap; i++)
        {
            if (!_hits[i].Active) continue;
            _hits[i].Age++;
            if (_hits[i].Age >= _hits[i].MaxAge) _hits[i].Active = false;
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
            "helluvia01: Exo-Engineer Gauntlets Shockwaves, Funnels & Impacts",
            delegate
            {
                DrawGauntletsOverlay(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static Vector2 SampleFunnelCurve(in FunnelStreamEntry f, float s)
    {
        // s in [0..0.42]: сходящаяся дуга сзади игрока в фокусную точку; [0.42..1.0]: концентрированный выстрел вперёд!
        if (s <= 0.42f)
        {
            float u = s / 0.42f;
            float inv = 1f - u;
            return inv * inv * f.StartWorld + 2f * inv * u * f.CtrlWorld + u * u * f.FocalWorld;
        }
        float v = (s - 0.42f) / 0.58f;
        return Vector2.Lerp(f.FocalWorld, f.OutEndWorld, v);
    }

    private static void DrawGauntletsOverlay(SpriteBatch sb)
    {
        bool anyCone = false;
        for (int i = 0; i < ConeCap && !anyCone; i++) if (_cones[i].Active) anyCone = true;
        bool anyRing = false;
        for (int i = 0; i < RingCap && !anyRing; i++) if (_rings[i].Active && _rings[i].DelayTicks <= 0) anyRing = true;
        bool anyMach = false;
        for (int i = 0; i < MachCap && !anyMach; i++) if (_machs[i].Active && _machs[i].DelayTicks <= 0) anyMach = true;
        bool anyFunnel = false;
        for (int i = 0; i < FunnelCap && !anyFunnel; i++) if (_funnels[i].Active && _funnels[i].DelayTicks <= 0) anyFunnel = true;
        bool anyCorr = false;
        for (int i = 0; i < CorridorCap && !anyCorr; i++) if (_corridors[i].Active) anyCorr = true;
        bool anyHit = false;
        for (int i = 0; i < HitCap && !anyHit; i++) if (_hits[i].Active) anyHit = true;

        if (!anyCone && !anyRing && !anyMach && !anyFunnel && !anyCorr && !anyHit)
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

        // 0. Сходящиеся потоки энергии сзади игрока -> фокусный взрыв -> концентрированный поток вперёд!
        if (anyFunnel)
        {
            Vector2[] pts = new Vector2[7];
            for (int i = 0; i < FunnelCap; i++)
            {
                ref readonly FunnelStreamEntry f = ref _funnels[i];
                if (!f.Active || f.DelayTicks > 0) continue;

                float p = Math.Clamp(f.Age / (float)f.MaxAge, 0f, 1f);
                // Голова бежит от 0.25 до 1.0, хвост догоняет от 0.0 до 0.88 -> ощущение потока, втянутого сзади и выстрелившего вперёд!
                float headS = Math.Clamp(0.28f + p * 0.92f, 0f, 1f);
                float tailS = Math.Clamp(p * 0.96f - 0.14f, 0f, MathF.Max(0f, headS - 0.06f));
                float fade = MathF.Min(1f, p * 5.5f) * (1f - p * p);
                if (fade <= 0.02f || headS - tailS <= 0.03f)
                    continue;

                for (int k = 0; k < 7; k++)
                {
                    float s = MathHelper.Lerp(headS, tailS, k / 6f);
                    pts[k] = SampleFunnelCurve(in f, s);
                }

                Color pri = f.IsGold ? ExoGold : ExoMint;
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, 6), f.WidthPx * fade, ExoDark, pri, ExoCore, 0.92f * fade, 0.72f);
            }
        }

        // 1. Объёмные концентрированные потоки энергии вперёд (`ExoGauntletShockCone.fx` v2)
        if (anyCone)
        {
            for (int i = 0; i < ConeCap; i++)
            {
                ref readonly ShockConeEntry c = ref _cones[i];
                if (!c.Active) continue;
                float p = Math.Clamp(c.Age / (float)c.MaxAge, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - p, 2.3f);
                float len = c.LengthPx * (0.42f + 0.68f * ease);
                float w = c.WidthPx * (0.62f + 0.48f * ease);
                EffectDrawing.DrawExoGauntletShockCone(sb, c.OriginWorld, c.DirNorm, len, w, p, c.IsOverdrive ? 1.0f : 0f, 0.96f, c.Seed);
            }
        }

        // 2. Пролетающие сквозь игрока и исходящие shockwave-кольца (`ExoGauntletReverseRing.fx` с плавным scale + opacity!)
        if (anyRing)
        {
            for (int i = 0; i < RingCap; i++)
            {
                ref readonly ShockRingEntry r = ref _rings[i];
                if (!r.Active || r.DelayTicks > 0) continue;
                float p = Math.Clamp(r.Age / (float)r.MaxAge, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - p, 2.1f);
                float diam = MathHelper.Lerp(r.StartDiamPx, r.EndDiamPx, ease);
                float opFade = MathF.Min(1f, p * 6f) * MathF.Pow(1f - p, 1.35f);
                EffectDrawing.DrawExoGauntletReverseRing(sb, r.PosWorld, diam, r.Rotation + p * (r.IsReverse ? -0.9f : 0.6f), p, r.IsReverse, r.IsOverdrive ? 1.0f : 0f, 0.94f * opFade, r.Seed);
            }
        }

        // 3. 3D сверхзвуковые Mach-кольца, пролетающие сквозь игрока назад или ускоряющиеся вперёд!
        if (anyMach)
        {
            for (int i = 0; i < MachCap; i++)
            {
                ref readonly MachWave3DEntry w = ref _machs[i];
                if (!w.Active || w.DelayTicks > 0) continue;
                float p = Math.Clamp(w.Age / (float)w.MaxAge, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - p, 2.2f);
                float fade = MathF.Min(1f, p * 6f) * MathF.Pow(1f - p, 1.45f);
                float rad = MathHelper.Lerp(w.StartRad, w.EndRad, ease);
                Color pri = w.IsGold ? ExoGold : ExoMint;
                Color sec = w.IsGold ? ExoMint : ExoCyan;

                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad, time * 11f + w.Seed, 0f, 1.24f, w.AxisAngle, pri * (0.94f * fade), additive: true);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 0.78f, -time * 13f + w.Seed, 0f, 1.24f, w.AxisAngle, ExoCore * (0.86f * fade), additive: true);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 1.12f, time * 8f, 0f, 1.24f, w.AxisAngle, sec * (0.64f * fade), additive: true);
            }
        }

        // 4. Кинетические коридоры рывков и телепортов (Skills 1, 2, 3)
        if (anyCorr)
        {
            Vector2[] halfA = new Vector2[5];
            Vector2[] halfB = new Vector2[5];
            for (int i = 0; i < CorridorCap; i++)
            {
                ref readonly WarpCorridorEntry c = ref _corridors[i];
                if (!c.Active) continue;
                float p = Math.Clamp(c.Age / (float)c.MaxAge, 0f, 1f);
                float fade = 1f - p * p;
                Vector2 mid = (c.FromWorld + c.ToWorld) * 0.5f;
                for (int k = 0; k < 5; k++)
                {
                    float u = k / 4f;
                    halfA[k] = Vector2.Lerp(mid, c.FromWorld, u);
                    halfB[k] = Vector2.Lerp(mid, c.ToWorld, u);
                }
                Color mainC = c.IsGoldOverdrive ? ExoGold : ExoMint;
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 4), c.WidthPx * 1.2f * fade, ExoDark, mainC, ExoCyan, 0.88f * fade, 0.62f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 4), c.WidthPx * 1.2f * fade, ExoDark, mainC, ExoCyan, 0.88f * fade, 0.62f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 4), c.WidthPx * 0.46f * fade, mainC, ExoCore, ExoCore, 0.96f * fade, 0.85f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 4), c.WidthPx * 0.46f * fade, mainC, ExoCore, ExoCore, 0.96f * fade, 0.85f);
                EffectDrawing.DrawUltraHDLightning(
                    sb, c.FromWorld - Main.screenPosition, c.ToWorld - Main.screenPosition,
                    seed: MathF.Floor(time * 32f) * 6.5f + c.Seed, thicknessPx: 2.6f * fade, maxDisplacementPx: 20f * fade,
                    opacity: 0.94f * fade, darkShadowColor: ExoDark, primaryGlowColor: mainC, coreColor: ExoCore, spawnBranches: true
                );
            }
        }

        // 5. Взрывные ударные вспышки `s_rays` + `CrossFlare`
        if (anyHit)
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
                Color pri = h.IsCrit ? ExoGold : ExoMint;

                float outerRad = MathHelper.Lerp(92f, 325f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.48f, 1.14f, easeOut);
                EffectDrawing.DrawSapphireRays(
                    sb, scr, outerRad, h.Seed + time * (4.4f + pwr * 2.2f),
                    ExoDark, pri, ExoCore, (0.86f + 0.40f * pwr) * fade,
                    MathHelper.Lerp(1.46f, 1.84f, Math.Clamp(pwr, 0f, 1f)),
                    MathHelper.Lerp(0.15f, 0.23f, Math.Clamp(pwr, 0f, 1f))
                );
                EffectDrawing.DrawSharpCrossFlare(
                    scr, h.HitAngle, p,
                    MathHelper.Lerp(112f, 345f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.65f, 1.14f, easeOut),
                    MathHelper.Lerp(9f, 19f, Math.Clamp(pwr, 0f, 1f)),
                    ExoDark, pri, ExoCore,
                    opacity: (0.90f + 0.14f * pwr) * fade,
                    crossRatio: h.IsCrit ? 0.80f : 0.54f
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
}
