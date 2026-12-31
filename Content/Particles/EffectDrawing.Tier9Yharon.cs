#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    public static Effect? YharonPhoenixSlashShader =>
        GetShader("helluvia01/Content/Effects/YharonPhoenixSlash");

    public static Effect? YharonPhoenixSlashDissolveShader =>
        GetShader("helluvia01/Content/Effects/YharonPhoenixSlashDissolve");

    public static Effect? YharonFlarenadoShader =>
        GetShader("helluvia01/Content/Effects/YharonFlarenado");

    /// <summary>
    /// Рисует полноценное объёмное огненное торнадо Ярона (`YharonFlarenado.fx`) — единая вихревая воронка
    /// со спиральными лентами солнечного пламени, S-изгибом и искрами (ZERO склеенных шариков!).
    /// </summary>
    public static void DrawYharonFlarenado(
        SpriteBatch sb,
        Vector2 centerWorld,
        float widthPx,
        float heightPx,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 12f || heightPx <= 12f)
            return;

        Color charVoid = new(28, 4, 2);
        Color crimson = new(196, 18, 4);
        Color redFire = new(255, 52, 6);
        Color infernoOrange = new(255, 132, 10);
        Color solarGold = new(255, 210, 28);
        Color sunCrest = new(255, 246, 132);

        Effect? fx = YharonFlarenadoShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uCharVoid"]?.SetValue(charVoid.ToVector3());
            fx.Parameters["uCrimson"]?.SetValue(crimson.ToVector3());
            fx.Parameters["uRedFire"]?.SetValue(redFire.ToVector3());
            fx.Parameters["uInfernoOrange"]?.SetValue(infernoOrange.ToVector3());
            fx.Parameters["uSolarGold"]?.SetValue(solarGold.ToVector3());
            fx.Parameters["uSunCrest"]?.SetValue(sunCrest.ToVector3());

            DrawShaderQuad(sb, fx, centerWorld, 0f, widthPx, heightPx, transformMatrix);
            return;
        }

        DrawYharonSolarAura(sb, centerWorld, widthPx * 0.8f, Main.GlobalTimeWrappedHourly * 4f, 0.72f, 0.85f, opacity, seed, transformMatrix);
    }

    public static Effect? YharonSolarAuraShader =>
        GetShader("helluvia01/Content/Effects/YharonSolarAura");

    public static readonly ParticleSystemStyle YharonSolarEmberParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(22, 6, 4),
        MainColor = new Color(255, 208, 62),
        CoreColor = new Color(255, 250, 224),
        AlignToVelocity = false,
        AngularVelocity = 0.28f,
        BloomHalo = false,
        Lifetime = 24,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle YharonCrimsonFeatherParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(20, 4, 4),
        MainColor = new Color(255, 68, 22),
        CoreColor = new Color(255, 232, 168),
        AlignToVelocity = true,
        BloomHalo = false,
        Lifetime = 26,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle YharonSunOrbParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(24, 6, 4),
        MainColor = new Color(255, 138, 26),
        CoreColor = new Color(255, 252, 230),
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle YharonSolarNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(24, 6, 4),
        MainColor = new Color(255, 198, 52),
        CoreColor = new Color(255, 252, 234),
        Lifetime = 18,
        Drag = 0.89f,
        StretchBySpeed = 8.8f
    };

    public static void DrawYharonPhoenixSlash(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float crimsonBias01,
        float surge01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color bloodEmber = new(196, 16, 4);
        Color redFire = new(255, 46, 6);
        Color infernoOrange = new(255, 126, 10);
        Color solarGold = new(255, 206, 26);
        Color sunCrest = new(255, 242, 108);

        // -20% прозрачности (0.86 -> 0.68) + чистое солнечное пламя без карамели и белых разводов!
        float finalOp = Math.Clamp(opacity * 0.68f, 0f, 1f);

        Effect? fx = YharonPhoenixSlashShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(finalOp);
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.24f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.24f, 1.0f));
            fx.Parameters["uCrimsonBias"]?.SetValue(Math.Clamp(crimsonBias01, 0f, 1f));
            fx.Parameters["uSurge"]?.SetValue(Math.Clamp(surge01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uBloodEmber"]?.SetValue(bloodEmber.ToVector3());
            fx.Parameters["uRedFire"]?.SetValue(redFire.ToVector3());
            fx.Parameters["uInfernoOrange"]?.SetValue(infernoOrange.ToVector3());
            fx.Parameters["uSolarGold"]?.SetValue(solarGold.ToVector3());
            fx.Parameters["uSunCrest"]?.SetValue(sunCrest.ToVector3());

            float diam = radiusPx * 2.2896f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        Color fallback = Color.Lerp(solarGold, infernoOrange, crimsonBias01);
        DrawCrimsonShadowSweep(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, finalOp, surge01, seed, bloodEmber, fallback, sunCrest, transformMatrix);
    }

    public static void DrawYharonPhoenixSlashDissolve(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float crimsonBias01,
        float dissolve01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color bloodEmber = new(196, 16, 4);
        Color redFire = new(255, 46, 6);
        Color infernoOrange = new(255, 126, 10);
        Color solarGold = new(255, 206, 26);
        Color sunCrest = new(255, 242, 108);

        float finalOp = Math.Clamp(opacity * 0.68f, 0f, 1f);

        Effect? fx = YharonPhoenixSlashDissolveShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(finalOp);
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.24f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.24f, 1.0f));
            fx.Parameters["uCrimsonBias"]?.SetValue(Math.Clamp(crimsonBias01, 0f, 1f));
            fx.Parameters["uDissolve01"]?.SetValue(Math.Clamp(dissolve01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uBloodEmber"]?.SetValue(bloodEmber.ToVector3());
            fx.Parameters["uRedFire"]?.SetValue(redFire.ToVector3());
            fx.Parameters["uInfernoOrange"]?.SetValue(infernoOrange.ToVector3());
            fx.Parameters["uSolarGold"]?.SetValue(solarGold.ToVector3());
            fx.Parameters["uSunCrest"]?.SetValue(sunCrest.ToVector3());

            float diam = radiusPx * 2.6288f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawYharonPhoenixSlash(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity * (1f - dissolve01), crimsonBias01, 0f, seed, transformMatrix);
    }

    public static void DrawYharonSolarAura(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float rotation,
        float crimsonBias01,
        float coreGlow01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 12f)
            return;

        Color charVoid = new(18, 5, 4);
        Color moltenCrimson = new(154, 18, 12);
        Color dragonFlame = new(255, 86, 18);
        Color auricGold = new(255, 208, 62);
        Color solarCore = new(255, 250, 224);

        Effect? fx = YharonSolarAuraShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCrimsonBias"]?.SetValue(Math.Clamp(crimsonBias01, 0f, 1f));
            fx.Parameters["uCoreGlow"]?.SetValue(Math.Clamp(coreGlow01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uCharVoid"]?.SetValue(charVoid.ToVector3());
            fx.Parameters["uMoltenCrimson"]?.SetValue(moltenCrimson.ToVector3());
            fx.Parameters["uDragonFlame"]?.SetValue(dragonFlame.ToVector3());
            fx.Parameters["uAuricGold"]?.SetValue(auricGold.ToVector3());
            fx.Parameters["uSolarCore"]?.SetValue(solarCore.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        Color col = Color.Lerp(auricGold, dragonFlame, crimsonBias01);
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Emission(col, opacity * 0.68f), rotation, bloom.Size() * 0.5f, diameterPx / bloom.Width, SpriteEffects.None, 0f);
    }

    public static void DrawYharonBladeAuraAndRays(SpriteBatch sb, Player owner)
    {
        if (Main.dedServ || owner == null || !owner.active || owner.dead || owner.invis)
            return;

        var yp = owner.GetModPlayer<global::helluvia01.Content.Items.Weapons.Melee.AuricPhoenixLancePlayer>();
        float time = Main.GlobalTimeWrappedHourly;
        float hitFlash = yp.BladeHitFlash01;
        float raysBoost = yp.BladeRaysBoost01;
        float counterBoost = yp.IsSolarCounterReady ? 1.0f : 0f;
        float masteryBoost = yp.IsMasteryActive ? 0.55f : 0f;
        float crimBias = yp.CurrentStanceCrimsonBias;
        float breath = 0.88f + 0.12f * MathF.Sin(time * 3.8f + owner.whoAmI);

        Color charVoid = new(18, 5, 4);
        Color auricGold = new(255, 208, 62);
        Color dragonFlame = new(255, 76, 22);
        Color solarCore = new(255, 250, 224);
        Color stanceCol = yp.CurrentStanceAccentColor;

        yp.GetCurrentLancePose(out Vector2 handWorld, out float drawRot, out bool flip, out float scale, out Vector2 activeGrip);
        Vector2 coreWorld = yp.GetSolarCoreWorld();
        Vector2 bladeMid = yp.GetBladeMidWorld();

        // 1.1. СТОЙКА 3 (Solar Flare Thrust): небольшие огненные shockwave-дуги непрерывно спавнятся у гарды
        //      и бегут вперёд по всему лезвию копья к острию (точно как на вложении 2)!
        if (yp.CurrentStance == global::helluvia01.Content.Items.Weapons.Melee.AuricPhoenixLancePlayer.StanceSolarFlareThrust)
        {
            Vector2 bBase = yp.GetBladeBaseWorld();
            Vector2 bTip = yp.GetBladeTipWorld();
            Vector2 bDelta = bTip - bBase;
            float bLen = bDelta.Length();
            if (bLen > 8f)
            {
                Vector2 bDir = bDelta / bLen;
                Vector2 bPerp = new Vector2(-bDir.Y, bDir.X);
                float bAng = bDir.ToRotation();
                float waveSpeed = yp.HasActivePose ? 3.25f : 2.15f;

                Vector2[] arcPts = new Vector2[7];
                for (int w = 0; w < 3; w++)
                {
                    float u = (time * waveSpeed + w / 3f + owner.whoAmI * 0.17f) % 1f;
                    // Плавное появление у гарды -> плотный огненный бег по клинку -> растворение при сходе с острия!
                    float inA = Math.Clamp(u / 0.16f, 0f, 1f);
                    float outA = 1f - Math.Clamp((u - 0.72f) / 0.28f, 0f, 1f);
                    float wAlpha = inA * outA;
                    if (wAlpha <= 0.02f) continue;

                    Vector2 wPos = Vector2.Lerp(bBase, bTip + bDir * 14f, u);
                    float spanHalf = MathHelper.Lerp(16f, 25f, MathF.Sin(u * MathHelper.Pi * 0.85f));
                    float bowFwd = MathHelper.Lerp(8f, 14f, u);

                    // 1) Изогнутая вперёд огненная shockwave-дуга Маха вдоль лезвия!
                    for (int p = 0; p < 7; p++)
                    {
                        float s = (p / 6f) * 2f - 1f; // -1..+1
                        float fwd = (1f - s * s) * bowFwd;
                        arcPts[p] = wPos + bPerp * (s * spanHalf) + bDir * fwd;
                    }
                    float thick = MathHelper.Lerp(7.5f, 3.8f, u);
                    DrawSeamlessTaperedTrailMesh(sb, arcPts[3], arcPts.AsSpan(4, 3), thick, charVoid, dragonFlame, auricGold, 0.92f * wAlpha, 0.65f);
                    DrawSeamlessTaperedTrailMesh(sb, arcPts[3], new Vector2[] { arcPts[2], arcPts[1], arcPts[0] }, thick, charVoid, dragonFlame, auricGold, 0.92f * wAlpha, 0.65f);
                    DrawSeamlessTaperedTrailMesh(sb, arcPts[3], arcPts.AsSpan(4, 3), thick * 0.42f, auricGold, solarCore, solarCore, 0.95f * wAlpha, 0.88f);
                    DrawSeamlessTaperedTrailMesh(sb, arcPts[3], new Vector2[] { arcPts[2], arcPts[1], arcPts[0] }, thick * 0.42f, auricGold, solarCore, solarCore, 0.95f * wAlpha, 0.88f);

                    // 2) Тонкое 3D огненное кольцо, охватывающее лезвие по мере движения вперёд!
                    float ringRad = MathHelper.Lerp(12f, 22f, u);
                    Draw3DGyroscopeQuad(sb, SoftShockwaveRing, wPos + bDir * 4f, ringRad, time * 11f + w * 2.1f, 0f, 1.24f, bAng, dragonFlame * (0.76f * wAlpha), additive: true);
                    Draw3DGyroscopeQuad(sb, SoftShockwaveRing, wPos + bDir * 4f, ringRad * 0.78f, -time * 13f + w * 2.1f, 0f, 1.24f, bAng, auricGold * (0.68f * wAlpha), additive: true);
                }
            }
        }

        // 1. Живая солнечная аура у наконечника копья + усиленное сияние при заряженной контратаке!
        if (yp.IsSolarCounterReady)
            DrawYharonSolarAura(sb, coreWorld, 118f * breath, time * 4.5f, 0.0f, 1.0f, 0.86f, owner.whoAmI * 9.3f);

        float mistSize = (50f + (yp.HasActivePose ? 24f : 0f) + masteryBoost * 24f + hitFlash * 28f) * breath;
        DrawYharonSolarAura(sb, bladeMid, mistSize, drawRot + time * 1.8f, crimBias, 0.35f + hitFlash * 0.45f, 0.48f + (yp.HasActivePose ? 0.22f : 0f), owner.whoAmI * 4.3f);

        // 2. Пылающий солнечный кристалл в крылатой гарде (`s_rays`)
        float starRad = (38f + (yp.HasActivePose ? 16f : 0f) + counterBoost * 46f + masteryBoost * 20f + raysBoost * 26f + hitFlash * 40f) * breath;
        float starOp = Math.Clamp((0.44f + (yp.HasActivePose ? 0.16f : 0f) + counterBoost * 0.45f + raysBoost * 0.26f + hitFlash * 0.42f) * breath, 0f, 0.98f);
        DrawSapphireRays(sb, coreWorld - Main.screenPosition, starRad, time * 4.2f + owner.whoAmI, charVoid, stanceCol, solarCore, starOp, 1.54f, 0.17f);

        // 3. Направленные лучи `DrawWeaponGlowRays` прямо из солнечного кристалла копья
        float rayCharge = Math.Clamp(0.20f * breath + (yp.HasActivePose ? 0.18f : 0f) + counterBoost * 0.70f + masteryBoost * 0.35f + raysBoost * 0.62f + hitFlash * 0.52f, 0f, 1f);
        if (rayCharge > 0.10f)
        {
            Texture2D glTex = Texture(global::helluvia01.Content.Items.Weapons.Melee.AuricPhoenixLance.GlowAssetPath).Value;
            Vector2 grip = activeGrip;
            Vector2 orig = new Vector2(grip.X, flip ? (glTex.Height - grip.Y) : grip.Y);

            DrawWeaponGlowRays(
                sb, glTex, handWorld, drawRot, orig, scale,
                flip ? SpriteEffects.FlipVertically : SpriteEffects.None,
                global::helluvia01.Content.Items.Weapons.Melee.AuricPhoenixLance.SolarCoreUv,
                rayCharge,
                charVoid, Color.Lerp(auricGold, dragonFlame, crimBias * 0.7f), solarCore,
                padScale: 2.35f,
                rayLength: MathHelper.Lerp(0.24f, 0.60f, Math.Clamp(counterBoost * 0.8f + raysBoost * 0.70f + hitFlash * 0.50f, 0f, 1f)),
                rayDensity: 12f,
                intensity: 0.56f + counterBoost * 0.80f + raysBoost * 0.68f + hitFlash * 0.50f
            );
        }
    }

    public static void SpawnYharonBurst(Vector2 centerWorld, float crimsonBias01 = 0.4f, int count = 14, float minSpeed = 5f, float maxSpeed = 21f)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            ParticleSystemStyle st = (i % 4) switch
            {
                0 => crimsonBias01 > 0.55f ? YharonCrimsonFeatherParticle : YharonSolarEmberParticle,
                1 => YharonSunOrbParticle,
                2 => YharonSolarNeedleParticle,
                _ => YharonCrimsonFeatherParticle
            };
            Vector2 vel = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(minSpeed, maxSpeed);
            ParticleSystem.Spawn(st, centerWorld + Main.rand.NextVector2Circular(18f, 18f), vel, Main.rand.NextFloat(0.76f, 1.54f), Main.rand.Next(15, 26));
        }
    }
}

/// <summary>
/// Управляет эффектами Auric Phoenix Lance (Post-Yharon · Тир 9):
/// - Испарение шлейфов в пепел и угли (`YharonPhoenixSlashDissolve.fx`);
/// - Раскалённые солнечные швы (`EmitSolarSeam`), 2.5D ударные волны (`EmitSolarWave`), пробивные взрывы (`EmitSolarPierceBlowout`);
/// - Огненный шлейф феникса при дэшах (`RecordPhoenixDashNode`);
/// - Многослойные ударные `s_rays` и постоянное сияние солнечного кристалла.
/// </summary>
public sealed class YharonAfterglowSystem : ModSystem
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
        public float CrimsonBias;
        public float StartOpacity;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct SolarSeamEntry
    {
        public bool Active;
        public Vector2 FromWorld;
        public Vector2 ToWorld;
        public float WidthPx;
        public float CrimsonBias;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct SolarWaveEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public Vector2 DriftVel;
        public float AxisAngle;
        public float StartRad;
        public float EndRad;
        public float CrimsonBias;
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
        public float CrimsonBias;
        public bool IsCrit;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct DashTrailNode
    {
        public Vector2 PosWorld;
        public float CrimsonBias;
        public int Age;
    }

    private static readonly Color CharVoid = new(18, 5, 4);
    private static readonly Color MoltenCrimson = new(176, 22, 14);
    private static readonly Color DragonFlame = new(255, 86, 18);
    private static readonly Color AuricGold = new(255, 208, 62);
    private static readonly Color SolarCore = new(255, 250, 224);

    private const int SlashCap = 56;
    private const int SeamCap = 48;
    private const int WaveCap = 48;
    private const int HitCap = 52;
    private const int DashTrailCap = 32;
    private const int DashTrailMaxAge = 18;

    private static readonly SlashEntry[] _slashes = new SlashEntry[SlashCap];
    private static readonly SolarSeamEntry[] _seams = new SolarSeamEntry[SeamCap];
    private static readonly SolarWaveEntry[] _waves = new SolarWaveEntry[WaveCap];
    private static readonly HitImpactEntry[] _hits = new HitImpactEntry[HitCap];
    private static int _slashCur, _seamCur, _waveCur, _hitCur;

    private static readonly DashTrailNode[] _dashTrail = new DashTrailNode[DashTrailCap];
    private static int _dashTrailCount;

    public static void RecordPhoenixDashNode(Vector2 worldPos, float crimsonBias)
    {
        if (Main.dedServ)
            return;

        int keep = Math.Min(_dashTrailCount, DashTrailCap - 1);
        for (int i = keep; i > 0; i--)
            _dashTrail[i] = _dashTrail[i - 1];
        _dashTrail[0] = new DashTrailNode { PosWorld = worldPos, CrimsonBias = Math.Clamp(crimsonBias, 0f, 1f), Age = 0 };
        _dashTrailCount = keep + 1;
    }

    public static void EmitSlash(
        Vector2 pivotWorld,
        float radiusPx,
        float angle,
        int swingDir,
        float arcLength,
        float ellipseRot,
        float scaleY,
        float crimsonBias = 0.25f,
        float opacity = 0.90f,
        int maxAge = 28,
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
            CrimsonBias = Math.Clamp(crimsonBias, 0f, 1f),
            StartOpacity = Math.Clamp(opacity, 0f, 1f),
            Seed = seedOverride ?? Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(8, maxAge)
        };
        _slashCur = (_slashCur + 1) % SlashCap;
    }

    public static void EmitSolarSeam(Vector2 fromWorld, Vector2 toWorld, float widthPx = 12f, float crimsonBias = 0.35f, int maxAge = 24)
    {
        if (Main.dedServ)
            return;

        _seams[_seamCur] = new SolarSeamEntry
        {
            Active = true,
            FromWorld = fromWorld,
            ToWorld = toWorld,
            WidthPx = widthPx,
            CrimsonBias = Math.Clamp(crimsonBias, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _seamCur = (_seamCur + 1) % SeamCap;

        Vector2 delta = toWorld - fromWorld;
        float len = delta.Length();
        int cnt = Math.Clamp((int)(len / 38f), 6, 20);
        Vector2 dir = len > 4f ? (delta / len) : Vector2.UnitX;
        Vector2 perp = new Vector2(-dir.Y, dir.X);
        for (int i = 0; i < cnt; i++)
        {
            Vector2 pt = Vector2.Lerp(fromWorld, toWorld, Main.rand.NextFloat(0.05f, 0.95f)) + perp * Main.rand.NextFloat(-16f, 16f);
            Vector2 vel = perp * Main.rand.NextFloat(-6.5f, 6.5f) + dir * Main.rand.NextFloat(-2f, 5f);
            ParticleSystemStyle st = (i % 3) switch
            {
                0 => EffectDrawing.YharonSolarEmberParticle,
                1 => EffectDrawing.YharonCrimsonFeatherParticle,
                _ => EffectDrawing.YharonSolarNeedleParticle
            };
            ParticleSystem.Spawn(st, pt, vel, Main.rand.NextFloat(0.75f, 1.48f), Main.rand.Next(14, 24));
        }
    }

    public static void EmitSolarWave(
        Vector2 worldPos,
        Vector2 axisDir,
        float driftSpeed = 0f,
        float startRad = 22f,
        float endRad = 165f,
        float crimsonBias = 0.25f,
        int maxAge = 20)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = axisDir.SafeNormalize(Vector2.UnitX);
        _waves[_waveCur] = new SolarWaveEntry
        {
            Active = true,
            PosWorld = worldPos,
            DriftVel = dir * driftSpeed,
            AxisAngle = dir.ToRotation(),
            StartRad = startRad,
            EndRad = endRad,
            CrimsonBias = Math.Clamp(crimsonBias, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _waveCur = (_waveCur + 1) % WaveCap;
    }

    public static void EmitHitImpact(Vector2 hitWorld, Vector2 hitDir, float power01 = 0.72f, float crimsonBias = 0.30f, bool isCrit = false)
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
            CrimsonBias = Math.Clamp(crimsonBias, 0f, 1f),
            IsCrit = isCrit,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = (int)MathF.Round(MathHelper.Lerp(12f, 22f, Math.Clamp(pwr, 0f, 1f)))
        };
        _hitCur = (_hitCur + 1) % HitCap;

        int burstCnt = (int)MathF.Round(MathHelper.Lerp(6f, 20f, Math.Clamp(pwr, 0f, 1f)));
        EffectDrawing.SpawnYharonBurst(hitWorld, crimsonBias, burstCnt, 5f, 14f + pwr * 12f);
        Color nCol = Color.Lerp(AuricGold, DragonFlame, crimsonBias);
        EffectDrawing.SpawnParallaxNeedleWave(
            hitWorld, (int)MathF.Round(MathHelper.Lerp(8f, 22f, Math.Clamp(pwr, 0f, 1f))),
            11f, 36f + pwr * 24f, nCol, SolarCore, 0.88f, 7, 16, 1.18f + pwr * 0.44f
        );
    }

    public static void EmitSolarPierceBlowout(Vector2 entryPos, Vector2 targetCenter, Vector2 pierceDir, float power01 = 1.15f)
    {
        if (Main.dedServ)
            return;

        float pwr = Math.Clamp(power01, 0.65f, 1.35f);
        Vector2 dir = pierceDir.SafeNormalize((targetCenter - entryPos).SafeNormalize(Vector2.UnitX));
        float dirAng = dir.ToRotation();
        Vector2 exitOrigin = targetCenter + dir * 20f;

        EmitSolarSeam(targetCenter - dir * 130f, targetCenter + dir * (460f * pwr), widthPx: 16f * pwr, crimsonBias: 0.25f, maxAge: 28);
        for (int k = 0; k < 5; k++)
        {
            float frac = (k / 4f) * 2f - 1f;
            float ang = dirAng + frac * 0.56f + Main.rand.NextFloat(-0.07f, 0.07f);
            EmitSolarSeam(exitOrigin, exitOrigin + ang.ToRotationVector2() * (Main.rand.NextFloat(220f, 420f) * pwr), widthPx: 8f * pwr, crimsonBias: k % 2 == 0 ? 0.1f : 0.8f, maxAge: Main.rand.Next(18, 26));
        }

        EmitSolarWave(exitOrigin + dir * 12f, dir, 3.4f, 26f, 210f * pwr, crimsonBias: 0.15f, maxAge: 24);
        EmitSolarWave(exitOrigin + dir * 50f, dir, 5.8f, 18f, 155f * pwr, crimsonBias: 0.85f, maxAge: 20);

        EffectDrawing.SpawnParallaxNeedleWave(exitOrigin, 28, 15f, 66f * pwr, AuricGold, SolarCore, 0.87f, 8, 21, 1.54f * pwr, coneAngle: dirAng, coneSpread: 1.18f);
        EffectDrawing.SpawnParallaxNeedleWave(exitOrigin, 18, 13f, 54f * pwr, DragonFlame, SolarCore, 0.87f, 8, 19, 1.38f * pwr, coneAngle: dirAng, coneSpread: 1.35f);
        EffectDrawing.SpawnYharonBurst(exitOrigin, 0.35f, 24, 7f, 25f);

        EmitHitImpact(targetCenter, dir, power01: 1.22f, crimsonBias: 0.25f, isCrit: true);
        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.10f, Volume = 1.0f }, targetCenter);
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_slashes, 0, _slashes.Length);
        Array.Clear(_seams, 0, _seams.Length);
        Array.Clear(_waves, 0, _waves.Length);
        Array.Clear(_hits, 0, _hits.Length);
        _dashTrailCount = 0;
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        int alive = 0;
        for (int i = 0; i < _dashTrailCount; i++)
        {
            _dashTrail[i].Age++;
            if (_dashTrail[i].Age < DashTrailMaxAge)
                _dashTrail[alive++] = _dashTrail[i];
        }
        _dashTrailCount = alive;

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
                ParticleSystem.Spawn(
                    s.CrimsonBias > 0.55f ? EffectDrawing.YharonCrimsonFeatherParticle : EffectDrawing.YharonSolarEmberParticle,
                    pt, new Vector2(Main.rand.NextFloat(-2.5f, 2.5f), Main.rand.NextFloat(-5.2f, -1.2f)),
                    Main.rand.NextFloat(0.68f, 1.32f), Main.rand.Next(14, 24)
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
            "helluvia01: Auric Phoenix Lance Impacts, Dash Trail & Blade Aura",
            delegate
            {
                DrawYharonOverlay(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawYharonOverlay(SpriteBatch sb)
    {
        int itemType = ModContent.ItemType<global::helluvia01.Content.Items.Weapons.Melee.AuricPhoenixLance>();

        bool anyHits = false;
        for (int i = 0; i < HitCap && !anyHits; i++) if (_hits[i].Active) anyHits = true;
        bool anyWaves = false;
        for (int i = 0; i < WaveCap && !anyWaves; i++) if (_waves[i].Active) anyWaves = true;
        bool anyDash = _dashTrailCount >= 3;

        bool anyHolder = false;
        for (int pIdx = 0; pIdx < Main.maxPlayers && !anyHolder; pIdx++)
        {
            Player pl = Main.player[pIdx];
            if (pl != null && pl.active && !pl.dead && !pl.invis && pl.HeldItem.type == itemType)
                anyHolder = true;
        }

        if (!anyHits && !anyWaves && !anyDash && !anyHolder)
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

        if (anyDash)
        {
            Vector2[] pts = new Vector2[_dashTrailCount];
            for (int i = 0; i < _dashTrailCount; i++)
                pts[i] = _dashTrail[i].PosWorld;
            float newestFade = 1f - Math.Clamp(_dashTrail[0].Age / (float)DashTrailMaxAge, 0f, 1f);
            Color pri = Color.Lerp(AuricGold, DragonFlame, _dashTrail[0].CrimsonBias);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, _dashTrailCount - 1), 54f * newestFade, CharVoid, MoltenCrimson, pri, 0.86f * newestFade, 0.56f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, _dashTrailCount - 1), 22f * newestFade, pri, SolarCore, SolarCore, 0.94f * newestFade, 0.80f);
        }

        if (anyWaves)
        {
            for (int i = 0; i < WaveCap; i++)
            {
                ref readonly SolarWaveEntry w = ref _waves[i];
                if (!w.Active) continue;
                float p = Math.Clamp(w.Age / (float)w.MaxAge, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - p, 2.5f);
                float fade = MathF.Pow(1f - p, 1.35f);
                float rad = MathHelper.Lerp(w.StartRad, w.EndRad, ease);
                Color pri = Color.Lerp(AuricGold, DragonFlame, w.CrimsonBias);
                Color sec = Color.Lerp(DragonFlame, AuricGold, w.CrimsonBias);

                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad, time * 9.5f + w.Seed, 0f, 1.24f, w.AxisAngle, pri * (0.94f * fade), additive: true);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 0.78f, -time * 11f + w.Seed, 0f, 1.24f, w.AxisAngle, SolarCore * (0.86f * fade), additive: true);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 1.12f, time * 6.8f, 0f, 1.24f, w.AxisAngle, sec * (0.64f * fade), additive: true);
            }
        }

        if (anyHolder)
        {
            for (int pIdx = 0; pIdx < Main.maxPlayers; pIdx++)
            {
                Player pl = Main.player[pIdx];
                if (pl == null || !pl.active || pl.dead || pl.invis || pl.HeldItem.type != itemType)
                    continue;
                EffectDrawing.DrawYharonBladeAuraAndRays(sb, pl);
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
                Color primary = Color.Lerp(AuricGold, DragonFlame, h.CrimsonBias);
                Color secondary = Color.Lerp(DragonFlame, AuricGold, h.CrimsonBias);

                EffectDrawing.DrawYharonSolarAura(
                    sb, h.PosWorld,
                    MathHelper.Lerp(72f, 175f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.60f, 1.28f, easeOut),
                    h.HitAngle + p * 1.4f, h.CrimsonBias, 0.58f, 0.78f * fade, h.Seed
                );

                float outerRad = MathHelper.Lerp(96f, 340f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.48f, 1.14f, easeOut);
                EffectDrawing.DrawSapphireRays(
                    sb, scr, outerRad, h.Seed + time * (4.0f + pwr * 2.2f),
                    CharVoid, primary, SolarCore,
                    (0.84f + 0.42f * pwr) * fade,
                    MathHelper.Lerp(1.44f, 1.82f, Math.Clamp(pwr, 0f, 1f)),
                    MathHelper.Lerp(0.15f, 0.23f, Math.Clamp(pwr, 0f, 1f))
                );

                if (pwr >= 0.54f)
                {
                    EffectDrawing.DrawSapphireRays(
                        sb, scr, outerRad * 0.72f, -h.Seed * 1.4f - time * 5.2f,
                        CharVoid, secondary, SolarCore,
                        (0.74f + 0.40f * (pwr - 0.35f)) * fade, 1.56f, 0.16f
                    );
                }

                float ringRad = MathHelper.Lerp(36f, 134f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.32f, 1.16f, easeOut);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, h.PosWorld, ringRad, time * 7.2f + h.Seed, 0f, 1.06f, h.HitAngle, primary * (0.90f * fade), additive: true);
                if (h.IsCrit || pwr >= 0.78f)
                    EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, h.PosWorld, ringRad * 0.78f, -time * 8.4f, 0.90f, 0.36f, h.HitAngle + MathHelper.PiOver2, secondary * (0.86f * fade), additive: true);

                EffectDrawing.DrawSharpCrossFlare(
                    scr, h.HitAngle, p,
                    MathHelper.Lerp(115f, 355f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.65f, 1.12f, easeOut),
                    MathHelper.Lerp(8.5f, 19f, Math.Clamp(pwr, 0f, 1f)),
                    CharVoid, primary, SolarCore,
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

        for (int i = 0; i < SlashCap; i++)
        {
            ref readonly SlashEntry s = ref _slashes[i];
            if (!s.Active) continue;
            float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
            float diss = MathF.Pow(p, 0.88f);
            float op = s.StartOpacity * (1f - Math.Clamp((p - 0.88f) / 0.12f, 0f, 1f));
            if (op <= 0.01f) continue;

            EffectDrawing.DrawYharonPhoenixSlashDissolve(
                sb, s.PivotWorld, s.RadiusPx, s.Angle, s.SwingDir, s.ArcLength,
                s.EllipseRot, s.ScaleY, op, s.CrimsonBias, diss, s.Seed
            );
        }

        Vector2[] seamHalfA = new Vector2[5];
        Vector2[] seamHalfB = new Vector2[5];
        for (int i = 0; i < SeamCap; i++)
        {
            ref readonly SolarSeamEntry c = ref _seams[i];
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

            Color pri = Color.Lerp(AuricGold, DragonFlame, c.CrimsonBias);
            float w = MathF.Max(5f, c.WidthPx * 1.65f * fade);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, seamHalfA[0], seamHalfA.AsSpan(1, 4), w, CharVoid, MoltenCrimson, pri, 0.94f * fade, 0.70f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, seamHalfB[0], seamHalfB.AsSpan(1, 4), w, CharVoid, MoltenCrimson, pri, 0.94f * fade, 0.70f);

            EffectDrawing.DrawUltraHDLightning(
                sb, c.FromWorld - Main.screenPosition, c.ToWorld - Main.screenPosition,
                seed: MathF.Floor(time * 24f) * 5.7f + c.Seed,
                thicknessPx: MathF.Max(1.6f, c.WidthPx * 0.34f * fade),
                maxDisplacementPx: 18f,
                opacity: 0.90f * fade,
                darkShadowColor: CharVoid,
                primaryGlowColor: pri,
                coreColor: SolarCore,
                spawnBranches: c.WidthPx >= 10f
            );
        }

        sb.End();
    }
}
