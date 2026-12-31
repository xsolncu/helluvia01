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
    public static Effect? GodsplitterRiftSlashShader =>
        GetShader("helluvia01/Content/Effects/GodsplitterRiftSlash");

    public static Effect? GodsplitterRiftSlashDissolveShader =>
        GetShader("helluvia01/Content/Effects/GodsplitterRiftSlashDissolve");

    public static Effect? GodsplitterPortalRiftShader =>
        GetShader("helluvia01/Content/Effects/GodsplitterPortalRift");

    public static readonly ParticleSystemStyle GodsplitterMagentaShardParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(10, 4, 28),
        MainColor = new Color(255, 42, 214),
        CoreColor = new Color(255, 232, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.28f,
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle GodsplitterCyanShardParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(6, 10, 32),
        MainColor = new Color(42, 236, 255),
        CoreColor = new Color(235, 252, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.26f,
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle GodsplitterVoidOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(8, 4, 26),
        MainColor = new Color(142, 52, 245),
        CoreColor = new Color(248, 240, 255),
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle GodsplitterRiftNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(8, 4, 28),
        MainColor = new Color(232, 74, 255),
        CoreColor = new Color(248, 246, 255),
        Lifetime = 18,
        Drag = 0.89f,
        StretchBySpeed = 8.2f
    };

    /// <summary>
    /// Рисует активный пространственно-глитчевый космилитовый шлейф Aetherial Godsplitter (uColorBias: 0=Маджента, 1=Циан, 0.5=Парный).
    /// </summary>
    public static void DrawGodsplitterRiftSlash(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float colorBias01,
        float whipMode01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color voidIndigo = new(6, 4, 24);
        Color cosmiliteViol = new(68, 18, 166);
        Color dogMagenta = new(255, 36, 214);
        Color dogCyan = new(42, 236, 255);
        Color hotCore = new(248, 242, 255);

        Effect? fx = GodsplitterRiftSlashShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.24f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.24f, 1.0f));
            fx.Parameters["uColorBias"]?.SetValue(Math.Clamp(colorBias01, 0f, 1f));
            fx.Parameters["uWhipMode"]?.SetValue(Math.Clamp(whipMode01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidIndigo"]?.SetValue(voidIndigo.ToVector3());
            fx.Parameters["uCosmiliteViol"]?.SetValue(cosmiliteViol.ToVector3());
            fx.Parameters["uDogMagenta"]?.SetValue(dogMagenta.ToVector3());
            fx.Parameters["uDogCyan"]?.SetValue(dogCyan.ToVector3());
            fx.Parameters["uHotCore"]?.SetValue(hotCore.ToVector3());

            // 1.08x UV buffer -> radiusPx * 2.12f * 1.08f = 2.2896f
            float diam = radiusPx * 2.2896f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        Color fallback = Color.Lerp(dogMagenta, dogCyan, colorBias01);
        DrawCrimsonShadowSweep(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity * 0.80f, 0.9f, seed, voidIndigo, fallback, hotCore, transformMatrix);
    }

    /// <summary>
    /// Рисует распадающийся на глитч-блоки и космилитовые осколки после-шлейф (GodsplitterRiftSlashDissolve.fx).
    /// </summary>
    public static void DrawGodsplitterRiftSlashDissolve(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float colorBias01,
        float dissolve01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color voidIndigo = new(6, 4, 24);
        Color cosmiliteViol = new(68, 18, 166);
        Color dogMagenta = new(255, 36, 214);
        Color dogCyan = new(42, 236, 255);
        Color hotCore = new(248, 242, 255);

        Effect? fx = GodsplitterRiftSlashDissolveShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.24f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.24f, 1.0f));
            fx.Parameters["uColorBias"]?.SetValue(Math.Clamp(colorBias01, 0f, 1f));
            fx.Parameters["uDissolve01"]?.SetValue(Math.Clamp(dissolve01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidIndigo"]?.SetValue(voidIndigo.ToVector3());
            fx.Parameters["uCosmiliteViol"]?.SetValue(cosmiliteViol.ToVector3());
            fx.Parameters["uDogMagenta"]?.SetValue(dogMagenta.ToVector3());
            fx.Parameters["uDogCyan"]?.SetValue(dogCyan.ToVector3());
            fx.Parameters["uHotCore"]?.SetValue(hotCore.ToVector3());

            float diam = radiusPx * 2.6288f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawGodsplitterRiftSlash(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity * (1f - dissolve01), colorBias01, 0f, seed, transformMatrix);
    }

    /// <summary>
    /// Рисует двуцветный (маджента + циан) портал пространственного разлома DoG (GodsplitterPortalRift.fx).
    /// </summary>
    public static void DrawGodsplitterPortalRift(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float rotation,
        float open01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 12f)
            return;

        Color voidIndigo = new(6, 4, 24);
        Color cosmiliteViol = new(68, 18, 166);
        Color dogMagenta = new(255, 36, 214);
        Color dogCyan = new(42, 236, 255);
        Color hotCore = new(248, 242, 255);

        Effect? fx = GodsplitterPortalRiftShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uOpen01"]?.SetValue(Math.Clamp(open01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uVoidIndigo"]?.SetValue(voidIndigo.ToVector3());
            fx.Parameters["uCosmiliteViol"]?.SetValue(cosmiliteViol.ToVector3());
            fx.Parameters["uDogMagenta"]?.SetValue(dogMagenta.ToVector3());
            fx.Parameters["uDogCyan"]?.SetValue(dogCyan.ToVector3());
            fx.Parameters["uHotCore"]?.SetValue(hotCore.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Emission(dogMagenta, opacity * 0.72f), rotation, bloom.Size() * 0.5f, diameterPx / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует живую ауру/свечение («lookup») обоих парных мечей в idle и замахах + направленные лучи `DrawWeaponGlowRays`
    /// из обоих клинков при сильных атаках, попаданиях и во время Cosmilite Overdrive!
    /// </summary>
    public static void DrawGodsplitterBladeAuraAndRays(SpriteBatch sb, Player owner)
    {
        if (Main.dedServ || owner == null || !owner.active || owner.dead || owner.invis)
            return;

        var gp = owner.GetModPlayer<global::helluvia01.Content.Items.Weapons.Melee.AetherialGodsplitterPlayer>();
        if (gp.IsRiftDashForm)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float hitFlash = gp.BladeHitFlash01;
        float raysBoost = gp.BladeRaysBoost01;
        float overBoost = gp.IsOverdriveActive ? 1.0f : 0f;
        float breath = 0.88f + 0.12f * MathF.Sin(time * 3.6f + owner.whoAmI);

        Color voidIndigo = new(6, 4, 24);
        Color dogMagenta = new(255, 38, 214);
        Color dogCyan = new(42, 236, 255);
        Color hotCore = new(250, 244, 255);

        gp.GetCurrentDualPoses(
            out Vector2 mainHand, out float mainRot, out bool mainFlip,
            out Vector2 offHand, out float offRot, out bool offFlip,
            out float scale
        );

        Vector2 mainGem = gp.GetMainGuardGemWorld();
        Vector2 offGem = gp.GetOffhandGuardGemWorld();
        Vector2 mainMid = gp.GetMainBladeMidWorld();
        Vector2 offMid = gp.GetOffhandBladeMidWorld();

        // 1. Всегда активный мягкий «lookup» / свечение в кристаллах гарды и вдоль середины обоих клинков (idle + замахи!)
        float gemRad = (36f + (gp.HasActivePose ? 14f : 0f) + overBoost * 34f + raysBoost * 26f + hitFlash * 38f) * breath;
        float gemOp = Math.Clamp((0.40f + (gp.HasActivePose ? 0.18f : 0f) + overBoost * 0.34f + raysBoost * 0.28f + hitFlash * 0.42f) * breath, 0f, 0.98f);

        DrawSapphireRays(sb, mainGem - Main.screenPosition, gemRad, time * 3.4f + owner.whoAmI, voidIndigo, dogMagenta, hotCore, gemOp, 1.50f, 0.16f);
        DrawSapphireRays(sb, offGem - Main.screenPosition, gemRad * 0.95f, -time * 3.6f - owner.whoAmI, voidIndigo, dogCyan, hotCore, gemOp, 1.50f, 0.16f);

        Texture2D bloom = SoftBloomCircle;
        float lookupScale = (0.36f + (gp.HasActivePose ? 0.14f : 0f) + overBoost * 0.32f + hitFlash * 0.20f) * breath;
        float lookupOp = Math.Clamp(0.24f + (gp.HasActivePose ? 0.14f : 0f) + overBoost * 0.34f + hitFlash * 0.24f, 0f, 0.85f);
        sb.Draw(bloom, mainMid - Main.screenPosition, null, Emission(dogMagenta, lookupOp), 0f, bloom.Size() * 0.5f, lookupScale, SpriteEffects.None, 0f);
        sb.Draw(bloom, offMid - Main.screenPosition, null, Emission(dogCyan, lookupOp), 0f, bloom.Size() * 0.5f, lookupScale, SpriteEffects.None, 0f);

        // 2. Направленные лучи `DrawWeaponGlowRays` прямо из спрайтов клинков!
        float rayCharge = Math.Clamp(0.20f * breath + (gp.HasActivePose ? 0.16f : 0f) + raysBoost * 0.62f + overBoost * 0.56f + hitFlash * 0.55f, 0f, 1f);
        if (rayCharge > 0.10f)
        {
            Texture2D mainGlow = Texture(global::helluvia01.Content.Items.Weapons.Melee.AetherialGodsplitter.MainGlowPath).Value;
            Texture2D offGlow = Texture(global::helluvia01.Content.Items.Weapons.Melee.AetherialGodsplitter.OffhandGlowPath).Value;

            Vector2 mGrip = global::helluvia01.Content.Items.Weapons.Melee.AetherialGodsplitter.MainGrip;
            Vector2 oGrip = global::helluvia01.Content.Items.Weapons.Melee.AetherialGodsplitter.OffhandGrip;
            Vector2 mOrig = new Vector2(mGrip.X, mainFlip ? (mainGlow.Height - mGrip.Y) : mGrip.Y);
            Vector2 oOrig = new Vector2(oGrip.X, offFlip ? (offGlow.Height - oGrip.Y) : oGrip.Y);

            float rLen = MathHelper.Lerp(0.24f, 0.58f, Math.Clamp(raysBoost * 0.7f + overBoost * 0.6f + hitFlash * 0.5f, 0f, 1f));
            float rInt = 0.54f + raysBoost * 0.72f + overBoost * 0.68f + hitFlash * 0.52f;

            DrawWeaponGlowRays(
                sb, mainGlow, mainHand, mainRot, mOrig, scale,
                mainFlip ? SpriteEffects.FlipVertically : SpriteEffects.None,
                global::helluvia01.Content.Items.Weapons.Melee.AetherialGodsplitter.MainCoreUv,
                rayCharge,
                voidIndigo, dogMagenta, hotCore,
                padScale: 2.35f, rayLength: rLen, rayDensity: 12f, intensity: rInt
            );

            DrawWeaponGlowRays(
                sb, offGlow, offHand, offRot, oOrig, scale,
                offFlip ? SpriteEffects.FlipVertically : SpriteEffects.None,
                global::helluvia01.Content.Items.Weapons.Melee.AetherialGodsplitter.OffhandCoreUv,
                rayCharge,
                voidIndigo, dogCyan, hotCore,
                padScale: 2.35f, rayLength: rLen, rayDensity: 12f, intensity: rInt
            );
        }
    }

    public static void SpawnGodsplitterBurst(Vector2 centerWorld, int count = 14, float minSpeed = 5f, float maxSpeed = 20f)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            ParticleSystemStyle st = (i % 4) switch
            {
                0 => GodsplitterMagentaShardParticle,
                1 => GodsplitterCyanShardParticle,
                2 => GodsplitterVoidOrbParticle,
                _ => GodsplitterRiftNeedleParticle
            };
            Vector2 vel = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(minSpeed, maxSpeed);
            ParticleSystem.Spawn(st, centerWorld + Main.rand.NextVector2Circular(18f, 18f), vel, Main.rand.NextFloat(0.75f, 1.52f), Main.rand.Next(15, 25));
        }
    }
}

/// <summary>
/// Управляет всеми космилитовыми эффектами Aetherial Godsplitter:
/// - Глитч-распад после-шлейфов (`GodsplitterRiftSlashDissolve.fx`);
/// - Порталы разломов (`GodsplitterPortalRift.fx`) и линии пространственных разрезов;
/// - 2.5D ударные кольца, пронзающие выбросы, `s_rays` на ударах;
/// - Форма Живого Разлома с длинным двухцветным трейлом во время неуязвимых рывков;
/// - Постоянное мягкое свечение `s_rays` в кристаллах гарды обоих клинков.
/// </summary>
public sealed class GodsplitterAfterglowSystem : ModSystem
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
        public float ColorBias;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct RiftSeamEntry
    {
        public bool Active;
        public Vector2 FromWorld;
        public Vector2 ToWorld;
        public float WidthPx;
        public float ColorBias;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct PortalEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public float DiameterPx;
        public float Rotation;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct DimensionalWaveEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public Vector2 DriftVel;
        public float AxisAngle;
        public float StartRad;
        public float EndRad;
        public bool IsCyan;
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
        public float ColorBias;
        public bool IsCrit;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct RiftTrailNode
    {
        public Vector2 PosWorld;
        public int Age;
    }

    private static readonly Color VoidIndigo = new(6, 4, 24);
    private static readonly Color CosmiliteViol = new(82, 26, 204);
    private static readonly Color DogMagenta = new(255, 38, 214);
    private static readonly Color DogCyan = new(42, 236, 255);
    private static readonly Color HotCore = new(250, 244, 255);

    private const int SlashCap = 48;
    private const int SeamCap = 64;
    private const int PortalCap = 12;
    private const int WaveCap = 40;
    private const int HitCap = 48;
    private const int FormTrailCap = 42;
    private const int FormTrailMaxAge = 22;

    private static readonly SlashEntry[] _slashes = new SlashEntry[SlashCap];
    private static readonly RiftSeamEntry[] _seams = new RiftSeamEntry[SeamCap];
    private static readonly PortalEntry[] _portals = new PortalEntry[PortalCap];
    private static readonly DimensionalWaveEntry[] _waves = new DimensionalWaveEntry[WaveCap];
    private static readonly HitImpactEntry[] _hits = new HitImpactEntry[HitCap];
    private static int _slashCur, _seamCur, _portalCur, _waveCur, _hitCur;

    private static readonly RiftTrailNode[] _formTrail = new RiftTrailNode[FormTrailCap];
    private static int _formTrailCount;
    private static Vector2 _formHeadWorld;
    private static Vector2 _formHeadDir = Vector2.UnitX;
    private static int _formHeadActiveTicks;

    public static void RecordRiftFormNode(Vector2 worldPos, Vector2 moveDir)
    {
        if (Main.dedServ)
            return;

        _formHeadWorld = worldPos;
        if (moveDir.LengthSquared() > 0.04f)
            _formHeadDir = Vector2.Normalize(moveDir);
        _formHeadActiveTicks = 3;

        int keep = Math.Min(_formTrailCount, FormTrailCap - 1);
        for (int i = keep; i > 0; i--)
            _formTrail[i] = _formTrail[i - 1];
        _formTrail[0] = new RiftTrailNode { PosWorld = worldPos, Age = 0 };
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
        float colorBias01,
        float opacity = 0.90f,
        int maxAge = 30,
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
            ColorBias = Math.Clamp(colorBias01, 0f, 1f),
            Seed = seedOverride ?? Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(8, maxAge)
        };
        _slashCur = (_slashCur + 1) % SlashCap;
    }

    public static void EmitRiftSeam(Vector2 fromWorld, Vector2 toWorld, float widthPx = 10f, float colorBias01 = 0.5f, int maxAge = 24)
    {
        if (Main.dedServ)
            return;

        _seams[_seamCur] = new RiftSeamEntry
        {
            Active = true,
            FromWorld = fromWorld,
            ToWorld = toWorld,
            WidthPx = widthPx,
            ColorBias = Math.Clamp(colorBias01, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _seamCur = (_seamCur + 1) % SeamCap;

        Vector2 delta = toWorld - fromWorld;
        float len = delta.Length();
        int cnt = Math.Clamp((int)(len / 34f), 6, 18);
        Vector2 dir = len > 4f ? (delta / len) : Vector2.UnitX;
        Vector2 perp = new Vector2(-dir.Y, dir.X);
        for (int i = 0; i < cnt; i++)
        {
            Vector2 pt = Vector2.Lerp(fromWorld, toWorld, Main.rand.NextFloat(0.05f, 0.95f)) + perp * Main.rand.NextFloat(-16f, 16f);
            Vector2 vel = perp * Main.rand.NextFloat(-6.5f, 6.5f) + dir * Main.rand.NextFloat(-2f, 5f);
            ParticleSystemStyle st = (i % 3) switch
            {
                0 => EffectDrawing.GodsplitterMagentaShardParticle,
                1 => EffectDrawing.GodsplitterCyanShardParticle,
                _ => EffectDrawing.GodsplitterRiftNeedleParticle
            };
            ParticleSystem.Spawn(st, pt, vel, Main.rand.NextFloat(0.72f, 1.44f), Main.rand.Next(14, 24));
        }
    }

    public const int GridShapeDiagonalDiamond = 0;
    public const int GridShapeOrthogonalSquare = 1;        // 1-я квадратная решётка (0°/90°, линии на (k + 0.5)*S)
    public const int GridShapePinchedFanWeb = 2;
    public const int GridShapeOrthogonalSquareShifted = 3; // 2-я последовательная квадратная решётка (линии на k*S — бьёт ровно в середину каждого квадрата!)

    /// <summary>
    /// Разворачивает фирменную полноэкранную DSP-сетку лазеров Calamity Ragnarok DoG:
    /// - Ускоренный сфокусированный ЦИАНОВЫЙ телеграф (19 тиков) -> мощнейший МАДЖЕНТОВО-ФИОЛЕТОВЫЙ плазменный залп!
    /// - Две последовательные квадратные решётки: GridShapeOrthogonalSquare -> сразу GridShapeOrthogonalSquareShifted!
    /// </summary>
    public static void SpawnDspLaserGrid(
        Terraria.DataStructures.IEntitySource source,
        int ownerWhoAmI,
        Vector2 centerWorld,
        int damage,
        int telegraphTicks = 19,
        int shape = GridShapeOrthogonalSquare,
        float spacingPx = 200f)
    {
        if (ownerWhoAmI != Main.myPlayer)
            return;

        int beamType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.GodsplitterLaserBeam>();
        int idx = 0;

        if (shape == GridShapePinchedFanWeb)
        {
            // 1. Знаменитый сходящийся веер / «песочные часы» из 14 лучей через фокус рядом с целью!
            bool verticalPinch = Main.rand.NextBool();
            float axisBase = verticalPinch ? MathHelper.PiOver2 : 0f;
            for (int k = -6; k <= 6; k++)
            {
                float ang = axisBase + k * 0.115f;
                float flags = (idx == 0 ? 20f : 22f); // 20/22 = полноэкранный DSP-луч (20 со звуком, 22 тихий)
                Projectile.NewProjectile(source, centerWorld, ang.ToRotationVector2(), beamType, damage, 4.5f, ownerWhoAmI, ai0: telegraphTicks, ai1: 1380f, ai2: flags);
                idx++;
            }

            // 2. Поперечная сетка перпендикулярных стен (создаёт точную геометрию 03:12–03:16!)
            Vector2 crossDir = (axisBase + MathHelper.PiOver2).ToRotationVector2();
            Vector2 stepDir = axisBase.ToRotationVector2();
            for (int k = -3; k <= 3; k++)
            {
                Vector2 pos = centerWorld + stepDir * (k * spacingPx);
                Projectile.NewProjectile(source, pos, crossDir, beamType, damage, 4.5f, ownerWhoAmI, ai0: telegraphTicks, ai1: 1380f, ai2: 22f);
                idx++;
            }
            return;
        }

        if (shape == GridShapeOrthogonalSquare || shape == GridShapeOrthogonalSquareShifted)
        {
            // 1-я решётка: линии на (k + 0.5)*S; 2-я последовательная: линии на k*S (бьёт точно в центры квадратов 1-й!)
            bool shifted = shape == GridShapeOrthogonalSquareShifted;
            Vector2 dirH = Vector2.UnitX;
            Vector2 dirV = Vector2.UnitY;
            int kMin = shifted ? -4 : -4;
            int kMax = shifted ? 4 : 3;
            for (int k = kMin; k <= kMax; k++)
            {
                float off = (shifted ? k : (k + 0.5f)) * spacingPx;
                float flags = (idx == 0 ? 20f : 22f);
                Projectile.NewProjectile(source, centerWorld + dirV * off, dirH, beamType, damage, 4.5f, ownerWhoAmI, ai0: telegraphTicks, ai1: 1420f, ai2: flags);
                idx++;
            }
            for (int k = kMin; k <= kMax; k++)
            {
                float off = (shifted ? k : (k + 0.5f)) * spacingPx;
                Projectile.NewProjectile(source, centerWorld + dirH * off, dirV, beamType, damage, 4.5f, ownerWhoAmI, ai0: telegraphTicks, ai1: 1420f, ai2: 22f);
                idx++;
            }
            return;
        }

        // Наклонная (45°/135°) решётка с перпендикулярным шагом S / sqrt(2):
        // КАЖДЫЙ квадрат предыдущей квадратной решётки пробивается идеальным X РОВНО В СЕРЕДИНУ!
        Vector2 dirD1 = MathHelper.PiOver4.ToRotationVector2();
        Vector2 dirD2 = (MathHelper.PiOver4 + MathHelper.PiOver2).ToRotationVector2();
        float diagStep = spacingPx * 0.70710678f;

        for (int m = -5; m <= 5; m++)
        {
            Vector2 pos = centerWorld + dirD2 * (m * diagStep);
            float flags = (idx == 0 ? 20f : 22f);
            Projectile.NewProjectile(source, pos, dirD1, beamType, damage, 4.5f, ownerWhoAmI, ai0: telegraphTicks, ai1: 1420f, ai2: flags);
            idx++;
        }

        for (int m = -5; m <= 5; m++)
        {
            Vector2 pos = centerWorld + dirD1 * (m * diagStep);
            Projectile.NewProjectile(source, pos, dirD2, beamType, damage, 4.5f, ownerWhoAmI, ai0: telegraphTicks, ai1: 1420f, ai2: 22f);
            idx++;
        }
    }

    /// <summary>
    /// Выпускает тонкий пронзительный циановый луч-снайпер прямо из сияющего портала DoG сквозь босса (как на 03:06–03:14)!
    /// </summary>
    public static void SpawnPortalTrackingBeam(
        Terraria.DataStructures.IEntitySource source,
        int ownerWhoAmI,
        Vector2 portalPos,
        Vector2 targetWorld,
        int damage,
        int telegraphTicks = 22)
    {
        if (ownerWhoAmI != Main.myPlayer)
            return;

        Vector2 dir = (targetWorld - portalPos).SafeNormalize(Vector2.UnitX);
        Vector2 mid = portalPos + dir * 560f;
        int beamType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.GodsplitterLaserBeam>();
        // ai2 = 10f -> специальный режим: Циановый луч-снайпер из портала!
        Projectile.NewProjectile(source, mid, dir, beamType, damage, 4.5f, ownerWhoAmI, ai0: telegraphTicks, ai1: 680f, ai2: 10f);
    }

    public static void EmitPortal(Vector2 worldCenter, float diameterPx = 155f, float rotation = 0f, int maxAge = 44)
    {
        if (Main.dedServ)
            return;

        _portals[_portalCur] = new PortalEntry
        {
            Active = true,
            PosWorld = worldCenter,
            DiameterPx = diameterPx * 1.20f, // +20% увеличенный размер всех порталов DoG!
            Rotation = rotation,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(18, maxAge)
        };
        _portalCur = (_portalCur + 1) % PortalCap;

        EffectDrawing.SpawnGodsplitterBurst(worldCenter, 16, 4.5f, 16f);
        EffectDrawing.SpawnParallaxNeedleWave(worldCenter, 16, 10f, 38f, DogMagenta, HotCore, 0.88f, 7, 17, 1.24f);
    }

    public static void EmitDimensionalShockwave(
        Vector2 worldPos,
        Vector2 axisDir,
        float driftSpeed = 0f,
        float startRad = 22f,
        float endRad = 150f,
        bool isCyan = false,
        int maxAge = 20)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = axisDir.SafeNormalize(Vector2.UnitX);
        _waves[_waveCur] = new DimensionalWaveEntry
        {
            Active = true,
            PosWorld = worldPos,
            DriftVel = dir * driftSpeed,
            AxisAngle = dir.ToRotation(),
            StartRad = startRad,
            EndRad = endRad,
            IsCyan = isCyan,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _waveCur = (_waveCur + 1) % WaveCap;
    }

    public static void EmitGodsplitterHitImpact(Vector2 hitWorld, Vector2 hitDir, float power01 = 0.72f, float colorBias01 = 0.5f, bool isCrit = false)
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
            ColorBias = Math.Clamp(colorBias01, 0f, 1f),
            IsCrit = isCrit,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = (int)MathF.Round(MathHelper.Lerp(13f, 23f, Math.Clamp(pwr, 0f, 1f)))
        };
        _hitCur = (_hitCur + 1) % HitCap;

        int burstCnt = (int)MathF.Round(MathHelper.Lerp(7f, 20f, Math.Clamp(pwr, 0f, 1f)));
        EffectDrawing.SpawnGodsplitterBurst(hitWorld, burstCnt, 5f, 14f + pwr * 12f);
        Color nCol = Color.Lerp(DogMagenta, DogCyan, colorBias01);
        EffectDrawing.SpawnParallaxNeedleWave(
            hitWorld, (int)MathF.Round(MathHelper.Lerp(9f, 24f, Math.Clamp(pwr, 0f, 1f))),
            11f, 36f + pwr * 24f, nCol, HotCore, 0.88f, 7, 16, 1.18f + pwr * 0.44f
        );
    }

    /// <summary>
    /// Мощнейший двухцветный пронзающий выброс разлома позади цели (для Godsplitter Sever и Dimensional Rift-Walk).
    /// </summary>
    public static void EmitDimensionalSeverBlowout(Vector2 entryPos, Vector2 targetCenter, Vector2 severDir, float power01 = 1.12f)
    {
        if (Main.dedServ)
            return;

        float pwr = Math.Clamp(power01, 0.65f, 1.30f);
        Vector2 dir = severDir.SafeNormalize((targetCenter - entryPos).SafeNormalize(Vector2.UnitX));
        float dirAng = dir.ToRotation();
        Vector2 exitOrigin = targetCenter + dir * 18f;

        // 1. Главный сквозной двухцветный разлом реальности сквозь врага
        EmitRiftSeam(targetCenter - dir * 130f, targetCenter + dir * (420f * pwr), widthPx: 14f * pwr, colorBias01: 0.0f, maxAge: 28);
        EmitRiftSeam(targetCenter - dir * 90f, targetCenter + dir * (380f * pwr), widthPx: 11f * pwr, colorBias01: 1.0f, maxAge: 26);

        // 2. Веер из 6 рваных пространственных разрывов (чередование Маджента / Циан!) позади врага
        for (int k = 0; k < 6; k++)
        {
            float frac = (k / 5f) * 2f - 1f;
            float ang = dirAng + frac * 0.66f + Main.rand.NextFloat(-0.10f, 0.10f);
            float len = Main.rand.NextFloat(220f, 440f) * pwr;
            EmitRiftSeam(exitOrigin, exitOrigin + ang.ToRotationVector2() * len, widthPx: 7.5f * pwr, colorBias01: k % 2 == 0 ? 0.0f : 1.0f, maxAge: Main.rand.Next(18, 26));
        }

        // 3. Каскад 2.5D ударных колец маджента -> циан -> маджента
        EmitDimensionalShockwave(exitOrigin + dir * 10f, dir, driftSpeed: 2.8f, startRad: 26f, endRad: 188f * pwr, isCyan: false, maxAge: 24);
        EmitDimensionalShockwave(exitOrigin + dir * 44f, dir, driftSpeed: 5.0f, startRad: 20f, endRad: 145f * pwr, isCyan: true, maxAge: 21);
        EmitDimensionalShockwave(exitOrigin + dir * 82f, dir, driftSpeed: 7.2f, startRad: 14f, endRad: 108f * pwr, isCyan: false, maxAge: 18);

        // 4. Веер parallaxNeedle (маджента + циан) и плотный выброс космилитовых осколков позади врага
        EffectDrawing.SpawnParallaxNeedleWave(exitOrigin, 24, 15f, 64f * pwr, DogMagenta, HotCore, 0.87f, 8, 21, 1.50f * pwr, coneAngle: dirAng, coneSpread: 1.25f);
        EffectDrawing.SpawnParallaxNeedleWave(exitOrigin, 20, 14f, 58f * pwr, DogCyan, HotCore, 0.87f, 8, 20, 1.44f * pwr, coneAngle: dirAng, coneSpread: 1.35f);

        for (int i = 0; i < 28; i++)
        {
            Vector2 vDir = (dirAng + Main.rand.NextFloat(-0.66f, 0.66f)).ToRotationVector2();
            float spd = Main.rand.NextFloat(12f, 30f) * pwr;
            ParticleSystemStyle st = (i % 4) switch
            {
                0 => EffectDrawing.GodsplitterMagentaShardParticle,
                1 => EffectDrawing.GodsplitterCyanShardParticle,
                2 => EffectDrawing.GodsplitterRiftNeedleParticle,
                _ => EffectDrawing.GodsplitterVoidOrbParticle
            };
            ParticleSystem.Spawn(st, exitOrigin + vDir * Main.rand.NextFloat(4f, 30f), vDir * spd, Main.rand.NextFloat(0.92f, 1.72f), Main.rand.Next(18, 30));
        }

        EmitGodsplitterHitImpact(targetCenter, dir, power01: 1.18f, colorBias01: 0.5f, isCrit: true);
        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.12f, Volume = 1.0f }, targetCenter);
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_slashes, 0, _slashes.Length);
        Array.Clear(_seams, 0, _seams.Length);
        Array.Clear(_portals, 0, _portals.Length);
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
                Vector2 outDir = (pt - s.PivotWorld).SafeNormalize(a.ToRotationVector2());
                ParticleSystem.Spawn(
                    s.ColorBias > 0.5f ? EffectDrawing.GodsplitterCyanShardParticle : EffectDrawing.GodsplitterMagentaShardParticle,
                    pt, outDir * Main.rand.NextFloat(2.8f, 8.2f), Main.rand.NextFloat(0.68f, 1.32f), Main.rand.Next(14, 24)
                );
            }
            if (_slashes[i].Age >= _slashes[i].MaxAge)
                _slashes[i].Active = false;
        }

        for (int i = 0; i < SeamCap; i++)
        {
            if (!_seams[i].Active) continue;
            _seams[i].Age++;
            if (_seams[i].Age >= _seams[i].MaxAge)
                _seams[i].Active = false;
        }

        for (int i = 0; i < PortalCap; i++)
        {
            if (!_portals[i].Active) continue;
            _portals[i].Age++;
            if (_portals[i].Age >= _portals[i].MaxAge)
                _portals[i].Active = false;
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
            "helluvia01: Aetherial Godsplitter Impacts, Rift Form & Dual Aura",
            delegate
            {
                DrawGodsplitterOverlay(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawRiftFormAndTrail(SpriteBatch sb, float time)
    {
        if (_formTrailCount >= 3)
        {
            Vector2[] pts = new Vector2[_formTrailCount];
            for (int i = 0; i < _formTrailCount; i++)
                pts[i] = _formTrail[i].PosWorld;

            float newestFade = 1f - Math.Clamp(_formTrail[0].Age / (float)FormTrailMaxAge, 0f, 1f);

            // Трёхслойный двухцветный космилитовый трейл (Индиго -> Маджента -> Циан -> Белое ядро!)
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, _formTrailCount - 1), 68f * newestFade, VoidIndigo, CosmiliteViol, DogMagenta, 0.88f * newestFade, 0.56f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, _formTrailCount - 1), 36f * newestFade, CosmiliteViol, DogMagenta, DogCyan, 0.94f * newestFade, 0.72f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, _formTrailCount - 1), 13f * newestFade, DogCyan, HotCore, HotCore, 0.98f * newestFade, 0.86f);
        }

        if (_formHeadActiveTicks > 0)
        {
            Vector2 dir = _formHeadDir.SafeNormalize(Vector2.UnitX);
            Vector2 perp = new Vector2(-dir.Y, dir.X);
            float ang = dir.ToRotation();
            float pulse = 0.92f + 0.12f * MathF.Sin(time * 28f);

            // Двойное сходящееся лезвие-конус разлома (Маджента сверху + Циан снизу -> единое острие!)
            Vector2[] magBlade = new Vector2[5];
            Vector2[] cynBlade = new Vector2[5];
            Vector2 nose = _formHeadWorld + dir * (118f * pulse);
            Vector2 backTop = _formHeadWorld - dir * 56f + perp * 32f;
            Vector2 backBot = _formHeadWorld - dir * 56f - perp * 32f;
            for (int i = 0; i < 5; i++)
            {
                float u = i / 4f;
                magBlade[i] = Vector2.Lerp(backTop, nose, u);
                cynBlade[i] = Vector2.Lerp(backBot, nose, u);
            }

            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, magBlade[0], magBlade.AsSpan(1, 4), 28f * pulse, VoidIndigo, DogMagenta, HotCore, 0.96f, 0.72f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, cynBlade[0], cynBlade.AsSpan(1, 4), 28f * pulse, VoidIndigo, DogCyan, HotCore, 0.96f, 0.72f);

            EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, _formHeadWorld + dir * 10f, 48f * pulse, time * 13f, 0f, 1.24f, ang, DogMagenta * 0.92f, additive: true);
            EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, _formHeadWorld - dir * 20f, 66f * pulse, -time * 11f, 0f, 1.24f, ang, DogCyan * 0.88f, additive: true);

            Vector2 coreScr = _formHeadWorld - Main.screenPosition;
            EffectDrawing.DrawSapphireRays(sb, coreScr, 136f * pulse, time * 7.8f, VoidIndigo, DogMagenta, HotCore, 1.05f, 1.66f, 0.20f);
            EffectDrawing.DrawSapphireRays(sb, coreScr, 102f * pulse, -time * 9.0f, VoidIndigo, DogCyan, HotCore, 0.92f, 1.54f, 0.17f);
            EffectDrawing.DrawSharpCrossFlare((_formHeadWorld + dir * 70f) - Main.screenPosition, ang, 0.16f, 250f * pulse, 17f, VoidIndigo, DogMagenta, HotCore, 0.98f, 0.22f);
        }
    }

    private static void DrawGodsplitterOverlay(SpriteBatch sb)
    {
        int itemType = ModContent.ItemType<global::helluvia01.Content.Items.Weapons.Melee.AetherialGodsplitter>();

        bool anyHits = false;
        for (int i = 0; i < HitCap && !anyHits; i++) if (_hits[i].Active) anyHits = true;
        bool anyWaves = false;
        for (int i = 0; i < WaveCap && !anyWaves; i++) if (_waves[i].Active) anyWaves = true;
        bool anyPortals = false;
        for (int i = 0; i < PortalCap && !anyPortals; i++) if (_portals[i].Active) anyPortals = true;
        bool anyForm = _formTrailCount >= 2 || _formHeadActiveTicks > 0;

        bool anyHolder = false;
        for (int pIdx = 0; pIdx < Main.maxPlayers && !anyHolder; pIdx++)
        {
            Player pl = Main.player[pIdx];
            if (pl != null && pl.active && !pl.dead && !pl.invis && pl.HeldItem.type == itemType)
                anyHolder = true;
        }

        if (!anyHits && !anyWaves && !anyPortals && !anyForm && !anyHolder)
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

        // 1. Сияющие спиральные галактические Порталы Devourer of Gods (как на 03:01–03:15!)
        if (anyPortals)
        {
            Texture2D pBloom = EffectDrawing.SoftBloomCircle;
            for (int i = 0; i < PortalCap; i++)
            {
                ref readonly PortalEntry pt = ref _portals[i];
                if (!pt.Active) continue;
                float open = Math.Clamp(pt.Age / 8f, 0f, 1f) * Math.Clamp((pt.MaxAge - pt.Age) / 14f, 0f, 1f);
                float smoothOpen = open * open * (3f - 2f * open);
                float diam = pt.DiameterPx * MathHelper.Lerp(0.45f, 1.10f, smoothOpen);
                Vector2 scr = pt.PosWorld - Main.screenPosition;

                // Мягкий внешний фиолетовый ореол + чистый спиральный галактический вихрь с ослепительно-белым центром!
                sb.Draw(pBloom, scr, null, EffectDrawing.Emission(CosmiliteViol, 0.62f * smoothOpen), 0f, pBloom.Size() * 0.5f, (diam * 1.35f) / pBloom.Width, SpriteEffects.None, 0f);
                EffectDrawing.DrawGodsplitterPortalRift(sb, pt.PosWorld, diam, pt.Rotation, smoothOpen, 0.99f * smoothOpen, pt.Seed);
                EffectDrawing.DrawSapphireRays(sb, scr, diam * 0.66f, time * 2.8f + pt.Seed, VoidIndigo, DogMagenta, HotCore, 0.54f * smoothOpen, 1.48f, 0.16f);
            }
        }

        // 2. 2.5D ударные кольца
        if (anyWaves)
        {
            for (int i = 0; i < WaveCap; i++)
            {
                ref readonly DimensionalWaveEntry w = ref _waves[i];
                if (!w.Active) continue;
                float p = Math.Clamp(w.Age / (float)w.MaxAge, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - p, 2.5f);
                float fade = MathF.Pow(1f - p, 1.35f);
                float rad = MathHelper.Lerp(w.StartRad, w.EndRad, ease);
                Color mainCol = w.IsCyan ? DogCyan : DogMagenta;
                Color subCol = w.IsCyan ? DogMagenta : DogCyan;

                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad, time * 9.5f + w.Seed, 0f, 1.24f, w.AxisAngle, mainCol * (0.94f * fade), additive: true);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 0.78f, -time * 11f + w.Seed, 0f, 1.24f, w.AxisAngle, HotCore * (0.86f * fade), additive: true);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 1.12f, time * 6.8f, 0f, 1.24f, w.AxisAngle, subCol * (0.64f * fade), additive: true);
            }
        }

        // 3. Форма Живого Разлома и длинный трейл
        if (anyForm)
            DrawRiftFormAndTrail(sb, time);

        // 4. Живой lookup/свечение обоих клинков в idle и замахах + направленные лучи DrawWeaponGlowRays!
        if (anyHolder)
        {
            for (int pIdx = 0; pIdx < Main.maxPlayers; pIdx++)
            {
                Player pl = Main.player[pIdx];
                if (pl == null || !pl.active || pl.dead || pl.invis || pl.HeldItem.type != itemType)
                    continue;
                EffectDrawing.DrawGodsplitterBladeAuraAndRays(sb, pl);
            }
        }

        // 5. Многослойные ударные s_rays (Маджента + Циан + 3D кольца + CrossFlare)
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

                Color primary = Color.Lerp(DogMagenta, DogCyan, h.ColorBias);
                Color secondary = Color.Lerp(DogCyan, DogMagenta, h.ColorBias);

                float outerRad = MathHelper.Lerp(98f, 340f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.48f, 1.14f, easeOut);
                EffectDrawing.DrawSapphireRays(
                    sb, scr, outerRad, h.Seed + time * (4.0f + pwr * 2.2f),
                    VoidIndigo, primary, HotCore,
                    (0.82f + 0.42f * pwr) * fade,
                    MathHelper.Lerp(1.44f, 1.82f, Math.Clamp(pwr, 0f, 1f)),
                    MathHelper.Lerp(0.15f, 0.23f, Math.Clamp(pwr, 0f, 1f))
                );

                if (pwr >= 0.54f)
                {
                    EffectDrawing.DrawSapphireRays(
                        sb, scr, outerRad * 0.72f, -h.Seed * 1.4f - time * 5.2f,
                        VoidIndigo, secondary, HotCore,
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
                    VoidIndigo, primary, HotCore,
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
        for (int i = 0; i < SeamCap && !any; i++) if (_seams[i].Active) any = true;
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

        // 1. Распадающиеся глитч-шлейфы
        for (int i = 0; i < SlashCap; i++)
        {
            ref readonly SlashEntry s = ref _slashes[i];
            if (!s.Active) continue;
            float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
            float diss = MathF.Pow(p, 0.88f);
            float op = s.StartOpacity * (1f - Math.Clamp((p - 0.88f) / 0.12f, 0f, 1f));
            if (op <= 0.01f) continue;

            EffectDrawing.DrawGodsplitterRiftSlashDissolve(
                sb, s.PivotWorld, s.RadiusPx, s.Angle, s.SwingDir, s.ArcLength,
                s.EllipseRot, s.ScaleY, op, s.ColorBias, diss, s.Seed
            );
        }

        // 2. Пространственные швы-разрывы (острые, сужающиеся к концам ленты + космилитовые разряды!)
        Vector2[] seamHalfA = new Vector2[5];
        Vector2[] seamHalfB = new Vector2[5];
        for (int i = 0; i < SeamCap; i++)
        {
            ref readonly RiftSeamEntry c = ref _seams[i];
            if (!c.Active) continue;
            float p = Math.Clamp(c.Age / (float)c.MaxAge, 0f, 1f);
            float fade = 1f - p * p;

            Vector2 delta = c.ToWorld - c.FromWorld;
            float len = delta.Length();
            if (len < 12f) continue;

            Vector2 mid = (c.FromWorld + c.ToWorld) * 0.5f;
            for (int k = 0; k < 5; k++)
            {
                float u = k / 4f;
                seamHalfA[k] = Vector2.Lerp(mid, c.FromWorld, u);
                seamHalfB[k] = Vector2.Lerp(mid, c.ToWorld, u);
            }

            Color primary = Color.Lerp(DogMagenta, DogCyan, c.ColorBias);
            float w = MathF.Max(5f, c.WidthPx * 1.65f * fade);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, seamHalfA[0], seamHalfA.AsSpan(1, 4), w, VoidIndigo, primary, HotCore, 0.92f * fade, 0.68f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, seamHalfB[0], seamHalfB.AsSpan(1, 4), w, VoidIndigo, primary, HotCore, 0.92f * fade, 0.68f);

            EffectDrawing.DrawUltraHDLightning(
                sb, c.FromWorld - Main.screenPosition, c.ToWorld - Main.screenPosition,
                seed: MathF.Floor(time * 24f) * 5.7f + c.Seed,
                thicknessPx: MathF.Max(1.6f, c.WidthPx * 0.34f * fade),
                maxDisplacementPx: 18f,
                opacity: 0.90f * fade,
                darkShadowColor: VoidIndigo,
                primaryGlowColor: primary,
                coreColor: HotCore,
                spawnBranches: c.WidthPx >= 9f
            );
        }

        sb.End();
    }
}
