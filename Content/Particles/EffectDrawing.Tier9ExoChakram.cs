#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Particles;

/// <summary>
/// Единая геометрическая утилита области между стоящими чакрамами (`Prism-Halo Chakram` v92_3):
/// - Собирает стоящие чакрамы владельца;
/// - Точно проверяет, находится ли враг (или его хитбокс) ВНУТРИ треугольника 3 чакрамов (или коридора 2 чакрамов);
/// - Используется одновременно для хоминга чакрамов, рикошета лазера и подсветки захвата цели в `ExoChakramPrismZone.fx`!
/// </summary>
public static class ExoPrismGeometry
{
    public static int CollectDeployedPositions(int ownerWhoAmI, Span<Vector2> outPos, Span<int> outProjIdx)
    {
        int depType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.ExoDeployedChakram>();
        int cnt = 0;
        for (int i = 0; i < Main.maxProjectiles && cnt < outPos.Length; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == ownerWhoAmI && p.type == depType)
            {
                outPos[cnt] = p.Center;
                if (cnt < outProjIdx.Length)
                    outProjIdx[cnt] = i;
                cnt++;
            }
        }
        return cnt;
    }

    private static float Cross2D(Vector2 a, Vector2 b, Vector2 p) =>
        (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);

    private static float DistPointToSegmentSq(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.LengthSquared();
        if (lenSq < 1e-4f) return Vector2.DistanceSquared(p, a);
        float t = Math.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0f, 1f);
        return Vector2.DistanceSquared(p, a + ab * t);
    }

    public static bool IsPointInTriangleWithMargin(Vector2 p, Vector2 a, Vector2 b, Vector2 c, float marginPx = 32f)
    {
        float c1 = Cross2D(a, b, p);
        float c2 = Cross2D(b, c, p);
        float c3 = Cross2D(c, a, p);
        bool hasNeg = (c1 < 0f) || (c2 < 0f) || (c3 < 0f);
        bool hasPos = (c1 > 0f) || (c2 > 0f) || (c3 > 0f);
        if (!(hasNeg && hasPos))
            return true;

        float mSq = marginPx * marginPx;
        return DistPointToSegmentSq(p, a, b) <= mSq
            || DistPointToSegmentSq(p, b, c) <= mSq
            || DistPointToSegmentSq(p, c, a) <= mSq;
    }

    public static bool IsNpcInsidePrismArea(NPC n, ReadOnlySpan<Vector2> prisms, int count)
    {
        if (count >= 3)
        {
            Vector2 a = prisms[0];
            Vector2 b = prisms[1];
            Vector2 c = prisms[2];
            Vector2 cent = (a + b + c) * (1f / 3f);
            // Проверяем и центр NPC, и ближайшую точку хитбокса NPC к центру треугольника (для крупных боссов!)
            Vector2 nearCent = Vector2.Clamp(cent, n.Hitbox.TopLeft(), n.Hitbox.BottomRight());
            float margin = MathF.Max(34f, MathF.Min(n.width, n.height) * 0.35f);
            return IsPointInTriangleWithMargin(n.Center, a, b, c, margin)
                || IsPointInTriangleWithMargin(nearCent, a, b, c, 28f);
        }
        if (count == 2)
        {
            Vector2 mid = (prisms[0] + prisms[1]) * 0.5f;
            Vector2 nearMid = Vector2.Clamp(mid, n.Hitbox.TopLeft(), n.Hitbox.BottomRight());
            float rad = 128f + MathF.Min(n.width, n.height) * 0.35f;
            return DistPointToSegmentSq(n.Center, prisms[0], prisms[1]) <= rad * rad
                || DistPointToSegmentSq(nearMid, prisms[0], prisms[1]) <= 128f * 128f;
        }
        return false;
    }

    /// <summary>
    /// Ищет цель СТРОГО ВНУТРИ области между стоящими чакрамами (приоритет босс, затем ближайший враг).
    /// </summary>
    public static NPC? FindTargetInsidePrismZone(int ownerWhoAmI, Vector2 searchFrom, out int prismCount)
    {
        Span<Vector2> prisms = stackalloc Vector2[3];
        Span<int> ids = stackalloc int[3];
        prismCount = CollectDeployedPositions(ownerWhoAmI, prisms, ids);
        if (prismCount < 2)
            return null;

        NPC? bestBoss = null;
        float bestBossDistSq = float.MaxValue;
        NPC? bestNormal = null;
        float bestNormalDistSq = float.MaxValue;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter || !n.CanBeChasedBy())
                continue;
            if (!IsNpcInsidePrismArea(n, prisms, prismCount))
                continue;

            float dSq = Vector2.DistanceSquared(searchFrom, n.Center);
            bool isBoss = n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type] || n.realLife >= 0;
            if (isBoss)
            {
                if (dSq < bestBossDistSq) { bestBossDistSq = dSq; bestBoss = n; }
            }
            else
            {
                if (dSq < bestNormalDistSq) { bestNormalDistSq = dSq; bestNormal = n; }
            }
        }

        return bestBoss ?? bestNormal;
    }

    public static bool LastLocalZoneAlertRed { get; private set; }
    private static ulong _lastLocalZoneUpdateTick;

    public static void SetLocalZoneAlertRed(bool isRed)
    {
        LastLocalZoneAlertRed = isRed;
        _lastLocalZoneUpdateTick = Main.GameUpdateCount;
    }

    public static bool GetCachedLocalZoneAlertRed() =>
        (Main.GameUpdateCount - _lastLocalZoneUpdateTick) <= 4 && LastLocalZoneAlertRed;

    /// <summary>
    /// Собирает до `outIndices.Length` живых врагов/боссов, находящихся ВНУТРИ области между чакрамами.
    /// </summary>
    public static int CollectTargetsInsidePrismZone(int ownerWhoAmI, ReadOnlySpan<Vector2> prisms, int prismCount, Span<int> outIndices)
    {
        if (prismCount < 2)
            return 0;

        int found = 0;
        for (int i = 0; i < Main.maxNPCs && found < outIndices.Length; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter || !n.CanBeChasedBy())
                continue;
            if (!IsNpcInsidePrismArea(n, prisms, prismCount))
                continue;
            outIndices[found++] = i;
        }
        return found;
    }

    /// <summary>
    /// Ищет ближайшего живого врага в радиусе `maxRangePx` от `searchFrom`.
    /// </summary>
    public static NPC? FindNearestEnemy(Vector2 searchFrom, float maxRangePx = 2200f)
    {
        NPC? best = null;
        float bestSq = maxRangePx * maxRangePx;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter || !n.CanBeChasedBy())
                continue;
            float dSq = Vector2.DistanceSquared(searchFrom, n.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                best = n;
            }
        }
        return best;
    }
}


/// <summary>
/// Загружает и рисует настоящие спрайты боссов XS-03 Apollo и XS-01 Artemis из Calamity Mod (Exo Mechs),
/// автоматически определяя сетку кадров spritesheet (`rows × cols`), с бесшовным фоллбеком на наши
/// 96×96 спрайты `ExoMiniApolloDrone` и `ExoMiniArtemisDrone`, если Calamity не установлен!
/// </summary>
public static class ExoCrossModSprites
{
    private static bool _resolved;
    private static int _apolloNpcId = -1;
    private static int _artemisNpcId = -1;
    private static Texture2D? _apolloCalamityGlow;
    private static Texture2D? _artemisCalamityGlow;
    private static int _apolloCols = -1;
    private static int _artemisCols = -1;

    private static void EnsureResolved()
    {
        if (_resolved)
            return;
        _resolved = true;

        _apolloNpcId = MeleeCrossMod.CalamityNpc("Apollo");
        _artemisNpcId = MeleeCrossMod.CalamityNpc("Artemis");

        if (_apolloNpcId > 0)
        {
            Main.instance.LoadNPC(_apolloNpcId);
            _apolloCalamityGlow = TryLoadGlow(
                "CalamityMod/NPCs/ExoMechs/Apollo/ApolloGlow",
                "CalamityMod/NPCs/ExoMechs/Apollo/Apollo_Glow",
                "CalamityMod/NPCs/ExoMechs/Apollo/ApolloGlowmask"
            );
        }

        if (_artemisNpcId > 0)
        {
            Main.instance.LoadNPC(_artemisNpcId);
            _artemisCalamityGlow = TryLoadGlow(
                "CalamityMod/NPCs/ExoMechs/Artemis/ArtemisGlow",
                "CalamityMod/NPCs/ExoMechs/Artemis/Artemis_Glow",
                "CalamityMod/NPCs/ExoMechs/Artemis/ArtemisGlowmask"
            );
        }
    }

    private static Texture2D? TryLoadGlow(params string[] paths)
    {
        for (int i = 0; i < paths.Length; i++)
        {
            if (ModContent.RequestIfExists<Texture2D>(paths[i], out Asset<Texture2D>? asset, AssetRequestMode.ImmediateLoad) && asset?.Value != null)
                return asset.Value;
        }
        return null;
    }

    private static int DetectBestColumnCount(int texWidth, int cellH)
    {
        if (cellH <= 0 || texWidth <= cellH)
            return 1;

        int bestCols = Math.Max(1, (int)MathF.Round(texWidth / (float)cellH));
        float bestErr = float.MaxValue;
        bool foundDivisor = false;

        for (int c = 1; c <= 16; c++)
        {
            if (texWidth % c != 0)
                continue;
            float cw = texWidth / (float)c;
            float aspect = cw / cellH;
            if (aspect < 0.55f || aspect > 1.85f)
                continue;
            float err = MathF.Abs(MathF.Log(aspect));
            if (err < bestErr)
            {
                bestErr = err;
                bestCols = c;
                foundDivisor = true;
            }
        }

        return foundDivisor ? bestCols : Math.Clamp(bestCols, 1, 16);
    }

    /// <summary>
    /// Рисует XS-03 Apollo (`isArtemis = false`) или XS-01 Artemis (`isArtemis = true`),
    /// повёрнутых глазом точно по `aimAngle`, нормализованных под желаемый визуальный размер `targetVisualPx`.
    /// Возвращает `true`, если использован настоящий спрайт Calamity, и `false`, если наш мини-фоллбек.
    /// </summary>
    public static bool DrawExoTwinSprite(
        SpriteBatch sb,
        Vector2 worldCenter,
        float aimAngle,
        float targetVisualPx,
        bool isArtemis,
        float opacity,
        float glowBoost01,
        Color tintAccent)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return false;

        EnsureResolved();
        Vector2 scr = worldCenter - Main.screenPosition;
        int npcId = isArtemis ? _artemisNpcId : _apolloNpcId;

        if (npcId > 0)
        {
            Main.instance.LoadNPC(npcId);
            Texture2D? calTex = TextureAssets.Npc[npcId]?.Value;
            if (calTex != null && calTex.Width > 0 && calTex.Height > 0)
            {
                int rows = Math.Max(1, Main.npcFrameCount[npcId]);
                int cellH = Math.Max(1, calTex.Height / rows);

                int cols = isArtemis ? _artemisCols : _apolloCols;
                if (cols <= 0)
                {
                    cols = DetectBestColumnCount(calTex.Width, cellH);
                    if (isArtemis) _artemisCols = cols;
                    else _apolloCols = cols;
                }

                int cellW = Math.Max(1, calTex.Width / cols);
                int row = (int)((Main.GameUpdateCount / 4) % (ulong)rows);
                Rectangle srcRect = new(0, row * cellH, cellW, cellH);
                Vector2 orig = new(cellW * 0.5f, cellH * 0.5f);
                float sc = targetVisualPx / MathF.Max(cellW, cellH);

                // В Calamity Mod спрайты Artemis и Apollo (как и ванильные Близнецы) смотрят ВНИЗ (+Y)!
                float drawRot = aimAngle - MathHelper.PiOver2;
                sb.Draw(calTex, scr, srcRect, Color.White * opacity, drawRot, orig, sc, SpriteEffects.None, 0f);

                Texture2D? calGlow = isArtemis ? _artemisCalamityGlow : _apolloCalamityGlow;
                if (calGlow != null && calGlow.Width == calTex.Width && calGlow.Height == calTex.Height)
                {
                    sb.Draw(calGlow, scr, srcRect, EffectDrawing.Emission(Color.White, (1.15f + glowBoost01 * 0.75f) * opacity), drawRot, orig, sc, SpriteEffects.None, 0f);
                    sb.Draw(calGlow, scr, srcRect, EffectDrawing.Emission(tintAccent, (0.55f + glowBoost01 * 0.55f) * opacity), drawRot, orig, sc, SpriteEffects.None, 0f);
                }
                else
                {
                    sb.Draw(calTex, scr, srcRect, EffectDrawing.Emission(tintAccent, (0.36f + glowBoost01 * 0.42f) * opacity), drawRot, orig, sc * 1.02f, SpriteEffects.None, 0f);
                }
                return true;
            }
        }

        // Фоллбек на наши 96×96 спрайты Mini-Apollo / Mini-Artemis (смотрят ВПРАВО +X)!
        string basePath = isArtemis
            ? global::helluvia01.Content.Items.Weapons.Melee.PrismHaloChakram.ArtemisAssetPath
            : global::helluvia01.Content.Items.Weapons.Melee.PrismHaloChakram.ApolloAssetPath;
        string glowPath = isArtemis
            ? global::helluvia01.Content.Items.Weapons.Melee.PrismHaloChakram.ArtemisGlowAssetPath
            : global::helluvia01.Content.Items.Weapons.Melee.PrismHaloChakram.ApolloGlowAssetPath;

        Texture2D tex = EffectDrawing.Texture(basePath).Value;
        Texture2D glTex = EffectDrawing.Texture(glowPath).Value;
        Vector2 fOrig = tex.Size() * 0.5f;
        float fSc = targetVisualPx / MathF.Max(tex.Width, tex.Height);
        SpriteEffects fx = MathF.Cos(aimAngle) < 0f ? SpriteEffects.FlipVertically : SpriteEffects.None;

        sb.Draw(tex, scr, null, Color.White * opacity, aimAngle, fOrig, fSc, fx, 0f);
        sb.Draw(glTex, scr, null, EffectDrawing.Emission(tintAccent, (1.65f + glowBoost01 * 0.85f) * opacity), aimAngle, fOrig, fSc, fx, 0f);
        sb.Draw(glTex, scr, null, EffectDrawing.Emission(Color.White, (0.55f + glowBoost01 * 0.50f) * opacity), aimAngle, fOrig, fSc, fx, 0f);
        return false;
    }
}

public static partial class EffectDrawing
{
    public static Effect? ExoChakramSlashShader =>
        GetShader("helluvia01/Content/Effects/ExoChakramSlash");

    public static Effect? ExoChakramSlashDissolveShader =>
        GetShader("helluvia01/Content/Effects/ExoChakramSlashDissolve");

    public static Effect? ExoChakramTechFieldShader =>
        GetShader("helluvia01/Content/Effects/ExoChakramTechField");

    public static Effect? ExoChakramWarpGlitchShader =>
        GetShader("helluvia01/Content/Effects/ExoChakramWarpGlitch");

    public static Effect? ExoChakramHoloPortalShader =>
        GetShader("helluvia01/Content/Effects/ExoChakramHoloPortal");

    public static Effect? ExoChakramSciGridShader =>
        GetShader("helluvia01/Content/Effects/ExoChakramSciGrid");

    public static Effect? ExoChakramLaserBeamShader =>
        GetShader("helluvia01/Content/Effects/ExoChakramLaserBeam");

    public static Effect? ExoChakramPrismZoneShader =>
        GetShader("helluvia01/Content/Effects/ExoChakramPrismZone");

    public static Effect? ExoChakramBinaryTrailShader =>
        GetShader("helluvia01/Content/Effects/ExoChakramBinaryTrail");

    public static Effect? ExoChakramSoftSciGridShader =>
        GetShader("helluvia01/Content/Effects/ExoChakramSoftSciGrid");

    public static Effect? ExoChakramOrbitalPortalShader =>
        GetShader("helluvia01/Content/Effects/ExoChakramOrbitalPortal");

    public static Effect? ExoChakramApolloScanShader =>
        GetShader("helluvia01/Content/Effects/ExoChakramApolloScan");

    public static readonly ParticleSystemStyle ExoCyanDataParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(6, 16, 28),
        MainColor = new Color(28, 234, 255),
        CoreColor = new Color(238, 255, 255),
        AlignToVelocity = false,
        AngularVelocity = 0.28f,
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle ExoEmeraldShardParticle = new()
    {
        Shape = ParticleShape.DiamondFlake,
        DarkColor = new Color(6, 24, 16),
        MainColor = new Color(46, 255, 152),
        CoreColor = new Color(232, 255, 244),
        AlignToVelocity = false,
        AngularVelocity = 0.26f,
        BloomHalo = false,
        Lifetime = 22,
        Drag = 0.90f
    };

    public static readonly ParticleSystemStyle ExoGoldSparkParticle = new()
    {
        Shape = ParticleShape.Orb,
        DarkColor = new Color(22, 16, 6),
        MainColor = new Color(255, 218, 62),
        CoreColor = new Color(255, 252, 228),
        BloomHalo = false,
        Lifetime = 20,
        Drag = 0.91f
    };

    public static readonly ParticleSystemStyle ExoPrismNeedleParticle = new()
    {
        Shape = ParticleShape.Needle,
        DarkColor = new Color(6, 16, 28),
        MainColor = new Color(36, 242, 255),
        CoreColor = new Color(242, 255, 255),
        Lifetime = 16,
        Drag = 0.89f,
        StretchBySpeed = 8.6f
    };

    public static void DrawExoChakramSlash(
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

        Color techDark = new(2, 18, 10);
        Color exoCyan = new(52, 255, 178);
        Color exoEmerald = new(24, 255, 112);
        Color exoGold = new(206, 255, 76);
        Color prismWhite = new(228, 255, 238);

        float finalOp = Math.Clamp(opacity * 0.88f, 0f, 1f);

        Effect? fx = ExoChakramSlashShader;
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
            fx.Parameters["uTechDark"]?.SetValue(techDark.ToVector3());
            fx.Parameters["uExoCyan"]?.SetValue(exoCyan.ToVector3());
            fx.Parameters["uExoEmerald"]?.SetValue(exoEmerald.ToVector3());
            fx.Parameters["uExoGold"]?.SetValue(exoGold.ToVector3());
            fx.Parameters["uPrismWhite"]?.SetValue(prismWhite.ToVector3());

            float diam = radiusPx * 2.2896f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawCrimsonShadowSweep(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, finalOp, surge01, seed, techDark, exoEmerald, prismWhite, transformMatrix);
    }

    public static void DrawExoChakramSlashDissolve(
        SpriteBatch sb,
        Vector2 pivotWorld,
        float radiusPx,
        float currentAngle,
        int swingDirection,
        float arcLengthRadians,
        float ellipseRotation,
        float scaleY,
        float opacity,
        float dissolve01,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || radiusPx <= 12f)
            return;

        Color techDark = new(2, 18, 10);
        Color exoCyan = new(52, 255, 178);
        Color exoEmerald = new(24, 255, 112);
        Color exoGold = new(206, 255, 76);
        Color prismWhite = new(228, 255, 238);

        float finalOp = Math.Clamp(opacity * 0.84f, 0f, 1f);

        Effect? fx = ExoChakramSlashDissolveShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(finalOp);
            fx.Parameters["uCurrentAngle"]?.SetValue(currentAngle);
            fx.Parameters["uSwingDir"]?.SetValue(swingDirection >= 0 ? 1f : -1f);
            fx.Parameters["uArcLength"]?.SetValue(Math.Clamp(arcLengthRadians, 0.24f, 6.22f));
            fx.Parameters["uEllipseRot"]?.SetValue(ellipseRotation);
            fx.Parameters["uScaleY"]?.SetValue(Math.Clamp(scaleY, 0.24f, 1.0f));
            fx.Parameters["uDissolve01"]?.SetValue(Math.Clamp(dissolve01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uTechDark"]?.SetValue(techDark.ToVector3());
            fx.Parameters["uExoCyan"]?.SetValue(exoCyan.ToVector3());
            fx.Parameters["uExoEmerald"]?.SetValue(exoEmerald.ToVector3());
            fx.Parameters["uExoGold"]?.SetValue(exoGold.ToVector3());
            fx.Parameters["uPrismWhite"]?.SetValue(prismWhite.ToVector3());

            float diam = radiusPx * 2.36f;
            DrawShaderQuad(sb, fx, pivotWorld, 0f, diam, diam, transformMatrix);
            return;
        }

        DrawExoChakramSlash(sb, pivotWorld, radiusPx, currentAngle, swingDirection, arcLengthRadians, ellipseRotation, scaleY, opacity * (1f - dissolve01), 0f, seed, transformMatrix);
    }

    public static void DrawExoChakramTechField(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float rotation,
        float glitch01,
        float hovered01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 12f)
            return;

        Color exoCyan = new(52, 255, 178);
        Color exoEmerald = new(24, 255, 112);
        Color exoGold = new(206, 255, 76);
        Color prismWhite = new(228, 255, 238);

        Effect? fx = ExoChakramTechFieldShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uGlitch01"]?.SetValue(Math.Clamp(glitch01, 0f, 1f));
            fx.Parameters["uHovered01"]?.SetValue(Math.Clamp(hovered01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uExoCyan"]?.SetValue(exoCyan.ToVector3());
            fx.Parameters["uExoEmerald"]?.SetValue(exoEmerald.ToVector3());
            fx.Parameters["uExoGold"]?.SetValue(exoGold.ToVector3());
            fx.Parameters["uPrismWhite"]?.SetValue(prismWhite.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, diameterPx, diameterPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Emission(exoCyan, opacity * 0.65f), rotation, bloom.Size() * 0.5f, diameterPx / bloom.Width, SpriteEffects.None, 0f);
    }

    public static void DrawExoChakramWarpGlitch(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float rotation,
        float progress01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 12f)
            return;

        Color exoCyan = new(52, 255, 178);
        Color exoEmerald = new(24, 255, 112);
        Color exoGold = new(206, 255, 76);
        Color prismWhite = new(228, 255, 238);

        Effect? fx = ExoChakramWarpGlitchShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uProgress01"]?.SetValue(Math.Clamp(progress01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uExoCyan"]?.SetValue(exoCyan.ToVector3());
            fx.Parameters["uExoEmerald"]?.SetValue(exoEmerald.ToVector3());
            fx.Parameters["uExoGold"]?.SetValue(exoGold.ToVector3());
            fx.Parameters["uPrismWhite"]?.SetValue(prismWhite.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, diameterPx, diameterPx, transformMatrix);
            return;
        }

        DrawExoChakramTechField(sb, worldCenter, diameterPx, rotation, 1f - progress01, 0f, opacity * (1f - progress01), seed, transformMatrix);
    }

    public static void DrawExoChakramHoloPortal(
        SpriteBatch sb,
        Vector2 worldCenter,
        float diameterPx,
        float rotation,
        float open01,
        float lag01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || diameterPx <= 12f || open01 <= 0.01f)
            return;

        Color greenDark = new(4, 26, 18);
        Color greenMid = new(24, 218, 118);
        Color greenBright = new(82, 255, 168);
        Color sciCyan = new(56, 244, 255);
        Color holoWhite = new(232, 255, 242);

        Effect? fx = ExoChakramHoloPortalShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uOpen01"]?.SetValue(Math.Clamp(open01, 0f, 1f));
            fx.Parameters["uLag01"]?.SetValue(Math.Clamp(lag01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uGreenDark"]?.SetValue(greenDark.ToVector3());
            fx.Parameters["uGreenMid"]?.SetValue(greenMid.ToVector3());
            fx.Parameters["uGreenBright"]?.SetValue(greenBright.ToVector3());
            fx.Parameters["uSciCyan"]?.SetValue(sciCyan.ToVector3());
            fx.Parameters["uHoloWhite"]?.SetValue(holoWhite.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, diameterPx, diameterPx, transformMatrix);
            return;
        }

        DrawExoChakramTechField(sb, worldCenter, diameterPx, rotation, lag01 * 0.5f, 0f, opacity * open01, seed, transformMatrix);
    }

    public static void DrawExoChakramSciGrid(
        SpriteBatch sb,
        Vector2 worldCenter,
        float widthPx,
        float heightPx,
        float rotation,
        float alertGold01,
        float lag01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null,
        float alertRed01 = 0f)
    {
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 12f || heightPx <= 12f)
            return;

        float r01 = Math.Clamp(alertRed01, 0f, 1f);
        Color techDark = Color.Lerp(new Color(2, 18, 10), new Color(34, 3, 8), r01);
        Color sciGreen = Color.Lerp(new Color(24, 255, 112), new Color(255, 30, 58), r01);
        Color exoCyan = Color.Lerp(new Color(52, 255, 178), new Color(255, 108, 72), r01);
        Color exoGold = Color.Lerp(new Color(206, 255, 76), new Color(255, 42, 72), r01);
        Color alertRed = new(255, 30, 58);
        Color prismWhite = Color.Lerp(new Color(228, 255, 238), new Color(255, 222, 226), r01);

        Effect? fx = ExoChakramSciGridShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uAlertGold01"]?.SetValue(Math.Clamp(alertGold01, 0f, 1f));
            fx.Parameters["uAlertRed01"]?.SetValue(r01);
            fx.Parameters["uLag01"]?.SetValue(Math.Clamp(lag01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uTechDark"]?.SetValue(techDark.ToVector3());
            fx.Parameters["uSciGreen"]?.SetValue(sciGreen.ToVector3());
            fx.Parameters["uExoCyan"]?.SetValue(exoCyan.ToVector3());
            fx.Parameters["uExoGold"]?.SetValue(exoGold.ToVector3());
            fx.Parameters["uAlertRed"]?.SetValue(alertRed.ToVector3());
            fx.Parameters["uPrismWhite"]?.SetValue(prismWhite.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        DrawExoChakramTechField(sb, worldCenter, widthPx, rotation, lag01 * 0.4f, alertGold01, opacity, seed, transformMatrix);
    }

    public static void DrawExoChakramLaserBeam(
        SpriteBatch sb,
        Vector2 startWorld,
        Vector2 dirNorm,
        float lengthPx,
        float widthPx,
        float charge01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null,
        float alertRed01 = 0f)
    {
        if (Main.dedServ || opacity <= 0.01f || lengthPx <= 20f || widthPx <= 6f)
            return;

        float r01 = Math.Clamp(alertRed01, 0f, 1f);
        Color techDark = Color.Lerp(new Color(2, 18, 10), new Color(34, 3, 8), r01);
        Color sciGreen = Color.Lerp(new Color(24, 255, 112), new Color(255, 30, 58), r01);
        Color exoCyan = Color.Lerp(new Color(52, 255, 178), new Color(255, 102, 68), r01);
        Color exoGold = Color.Lerp(new Color(206, 255, 76), new Color(255, 42, 74), r01);
        Color alertRed = new(255, 30, 58);
        Color prismWhite = Color.Lerp(new Color(228, 255, 238), new Color(255, 222, 226), r01);

        Vector2 midWorld = startWorld + dirNorm * (lengthPx * 0.5f);
        float rot = dirNorm.ToRotation();

        Effect? fx = ExoChakramLaserBeamShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCharge01"]?.SetValue(Math.Clamp(charge01, 0.1f, 1f));
            fx.Parameters["uAlertRed01"]?.SetValue(r01);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uTechDark"]?.SetValue(techDark.ToVector3());
            fx.Parameters["uSciGreen"]?.SetValue(sciGreen.ToVector3());
            fx.Parameters["uExoCyan"]?.SetValue(exoCyan.ToVector3());
            fx.Parameters["uExoGold"]?.SetValue(exoGold.ToVector3());
            fx.Parameters["uAlertRed"]?.SetValue(alertRed.ToVector3());
            fx.Parameters["uPrismWhite"]?.SetValue(prismWhite.ToVector3());

            DrawShaderQuad(sb, fx, midWorld, rot, lengthPx, widthPx, transformMatrix);
            return;
        }

        Vector2 endWorld = startWorld + dirNorm * lengthPx;
        DrawSeamlessTaperedTrailMesh(sb, startWorld, new Vector2[] { Vector2.Lerp(startWorld, endWorld, 0.35f), Vector2.Lerp(startWorld, endWorld, 0.7f), endWorld }, widthPx * 0.6f, techDark, exoCyan, prismWhite, opacity, 0.85f);
    }

    /// <summary>
    /// Рисует высокотехнологичную голографическую область-треугольник между 3 стоящими чакрамами (`ExoChakramPrismZone.fx`)!
    /// </summary>
    public static void DrawExoChakramPrismZone(
        SpriteBatch sb,
        Vector2 pA,
        Vector2 pB,
        Vector2 pC,
        float targetLocked01,
        float opacity,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        float minX = MathF.Min(pA.X, MathF.Min(pB.X, pC.X)) - 36f;
        float maxX = MathF.Max(pA.X, MathF.Max(pB.X, pC.X)) + 36f;
        float minY = MathF.Min(pA.Y, MathF.Min(pB.Y, pC.Y)) - 36f;
        float maxY = MathF.Max(pA.Y, MathF.Max(pB.Y, pC.Y)) + 36f;
        float w = maxX - minX;
        float h = maxY - minY;
        if (w < 48f || h < 48f || w > 2800f || h > 2800f)
            return;

        Vector2 quadCenter = new((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
        Vector2 uvA = new((pA.X - minX) / w, (pA.Y - minY) / h);
        Vector2 uvB = new((pB.X - minX) / w, (pB.Y - minY) / h);
        Vector2 uvC = new((pC.X - minX) / w, (pC.Y - minY) / h);
        float area2 = (uvB.X - uvA.X) * (uvC.Y - uvA.Y) - (uvB.Y - uvA.Y) * (uvC.X - uvA.X);
        if (MathF.Abs(area2) < 0.008f)
            return;

        float r01 = Math.Clamp(targetLocked01, 0f, 1f);
        Color alertDark = new(34, 3, 8);
        Color alertRed = new(255, 30, 58);
        Color alertHot = new(255, 108, 72);
        // Интерполируем базовые цвета в C# тоже (гарантированный красный даже на старом .fxb + идеальная работа на новом!)
        Color techDark = Color.Lerp(new Color(2, 18, 10), alertDark, r01);
        Color sciGreen = Color.Lerp(new Color(24, 255, 112), alertRed, r01);
        Color exoCyan = Color.Lerp(new Color(52, 255, 178), alertHot, r01);
        Color prismWhite = Color.Lerp(new Color(228, 255, 238), new Color(255, 222, 226), r01);

        Effect? fx = ExoChakramPrismZoneShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uTargetLocked01"]?.SetValue(r01);
            fx.Parameters["uTriSign"]?.SetValue(area2 >= 0f ? 1f : -1f);
            fx.Parameters["uQuadSize"]?.SetValue(new Vector2(w, h));
            fx.Parameters["uTriA"]?.SetValue(uvA);
            fx.Parameters["uTriB"]?.SetValue(uvB);
            fx.Parameters["uTriC"]?.SetValue(uvC);
            fx.Parameters["uTechDark"]?.SetValue(techDark.ToVector3());
            fx.Parameters["uSciGreen"]?.SetValue(sciGreen.ToVector3());
            fx.Parameters["uExoCyan"]?.SetValue(exoCyan.ToVector3());
            fx.Parameters["uExoGold"]?.SetValue(alertRed.ToVector3()); // Фоллбек-совместимость со старым .fxb!
            fx.Parameters["uAlertDark"]?.SetValue(alertDark.ToVector3());
            fx.Parameters["uAlertRed"]?.SetValue(alertRed.ToVector3());
            fx.Parameters["uAlertHot"]?.SetValue(alertHot.ToVector3());
            fx.Parameters["uPrismWhite"]?.SetValue(prismWhite.ToVector3());

            DrawShaderQuad(sb, fx, quadCenter, 0f, w, h, transformMatrix);
        }
    }

    /// <summary>
    /// Рисует зелёно-клетчатый технологичный трейл с процедурным `010101101` двоичным кодом (`ExoChakramBinaryTrail.fx`)!
    /// </summary>
    public static void DrawExoChakramBinaryTrail(
        SpriteBatch sb,
        Vector2 headWorld,
        Vector2 tailWorld,
        float widthPx,
        float opacity,
        float seed,
        Matrix? transformMatrix = null,
        float phaseU = 0f,
        float taperStart = 0.92f,
        float taperEnd = 0.28f,
        float fadeStart = 1.0f,
        float fadeEnd = 0.18f)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Vector2 delta = tailWorld - headWorld;
        float len = delta.Length();
        if (len < 10f)
            return;

        Color techDark = new(2, 18, 10);
        Color sciGreen = new(24, 255, 112);
        Color exoCyan = new(52, 255, 178);
        Color prismWhite = new(228, 255, 238);

        Vector2 mid = (headWorld + tailWorld) * 0.5f;
        float rot = delta.ToRotation();
        float cellStepPx = MathF.Max(13f, widthPx * 0.34f);
        float cellsU = Math.Clamp(len / cellStepPx, 1.0f, 36f);

        Effect? fx = ExoChakramBinaryTrailShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uCellsU"]?.SetValue(cellsU);
            fx.Parameters["uPhaseU"]?.SetValue(phaseU);
            fx.Parameters["uTaperStart"]?.SetValue(Math.Clamp(taperStart, 0.24f, 0.94f));
            fx.Parameters["uTaperEnd"]?.SetValue(Math.Clamp(taperEnd, 0.24f, 0.94f));
            fx.Parameters["uFadeStart"]?.SetValue(Math.Clamp(fadeStart, 0f, 1f));
            fx.Parameters["uFadeEnd"]?.SetValue(Math.Clamp(fadeEnd, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uTechDark"]?.SetValue(techDark.ToVector3());
            fx.Parameters["uSciGreen"]?.SetValue(sciGreen.ToVector3());
            fx.Parameters["uExoCyan"]?.SetValue(exoCyan.ToVector3());
            fx.Parameters["uPrismWhite"]?.SetValue(prismWhite.ToVector3());

            DrawShaderQuad(sb, fx, mid, rot, len, widthPx, transformMatrix);
            return;
        }

        DrawSeamlessTaperedTrailMesh(sb, headWorld, new Vector2[] { mid, tailWorld }, widthPx * 0.5f, techDark, sciGreen, prismWhite, opacity, 0.72f);
    }

    /// <summary>
    /// Рисует мягкую научно-зелёную сеточную область ПОЗАДИ всех эффектов (`ExoChakramSoftSciGrid.fx` в `PostDrawTiles`):
    /// без резкой видимой границы, с плавным размытием к краям, пульсацией и дрожанием сетки!
    /// </summary>
    public static void DrawExoChakramSoftSciGrid(
        SpriteBatch sb,
        Vector2 worldCenter,
        float widthPx,
        float heightPx,
        float rotation,
        float cellPx,
        float tremor01,
        float pulse01,
        float alertRed01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || widthPx <= 16f || heightPx <= 16f)
            return;

        float r01 = Math.Clamp(alertRed01, 0f, 1f);
        Color techDark = Color.Lerp(new Color(2, 22, 12), new Color(34, 4, 10), r01);
        Color sciGreen = Color.Lerp(new Color(24, 255, 112), new Color(255, 34, 62), r01);
        Color exoCyan = Color.Lerp(new Color(52, 255, 178), new Color(255, 112, 76), r01);
        Color alertRed = new(255, 34, 62);
        Color prismWhite = Color.Lerp(new Color(224, 255, 236), new Color(255, 220, 226), r01);

        Effect? fx = ExoChakramSoftSciGridShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uQuadSize"]?.SetValue(new Vector2(widthPx, heightPx));
            fx.Parameters["uCellPx"]?.SetValue(Math.Clamp(cellPx, 12f, 64f));
            fx.Parameters["uTremor01"]?.SetValue(Math.Clamp(tremor01, 0f, 1f));
            fx.Parameters["uPulse01"]?.SetValue(Math.Clamp(pulse01, 0f, 1f));
            fx.Parameters["uAlertRed01"]?.SetValue(r01);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uTechDark"]?.SetValue(techDark.ToVector3());
            fx.Parameters["uSciGreen"]?.SetValue(sciGreen.ToVector3());
            fx.Parameters["uExoCyan"]?.SetValue(exoCyan.ToVector3());
            fx.Parameters["uAlertRed"]?.SetValue(alertRed.ToVector3());
            fx.Parameters["uPrismWhite"]?.SetValue(prismWhite.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, rotation, widthPx, heightPx, transformMatrix);
            return;
        }

        Texture2D bloom = SoftBloomCircle;
        sb.Draw(bloom, worldCenter - Main.screenPosition, null, Emission(sciGreen, opacity * 0.28f), rotation, bloom.Size() * 0.5f, new Vector2(widthPx, heightPx) / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Рисует горизонтальный 2.5D/3D орбитальный портал Дрэйдона в небе (`ExoChakramOrbitalPortal.fx`)!
    /// </summary>
    public static void DrawExoChakramOrbitalPortal(
        SpriteBatch sb,
        Vector2 worldCenter,
        float widthPx,
        float heightPx,
        float open01,
        float fireSurge01,
        float alertRed01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f || open01 <= 0.01f || widthPx <= 16f || heightPx <= 8f)
            return;

        float r01 = Math.Clamp(alertRed01, 0f, 1f);
        Color techDark = Color.Lerp(new Color(2, 20, 12), new Color(34, 4, 10), r01);
        Color sciGreen = Color.Lerp(new Color(24, 255, 112), new Color(255, 30, 58), r01);
        Color exoCyan = Color.Lerp(new Color(52, 255, 178), new Color(255, 108, 72), r01);
        Color exoGold = Color.Lerp(new Color(206, 255, 76), new Color(255, 42, 74), r01);
        Color alertRed = new(255, 30, 58);
        Color prismWhite = Color.Lerp(new Color(228, 255, 238), new Color(255, 222, 226), r01);

        Effect? fx = ExoChakramOrbitalPortalShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uOpen01"]?.SetValue(Math.Clamp(open01, 0f, 1f));
            fx.Parameters["uFireSurge01"]?.SetValue(Math.Clamp(fireSurge01, 0f, 1f));
            fx.Parameters["uAlertRed01"]?.SetValue(r01);
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uTechDark"]?.SetValue(techDark.ToVector3());
            fx.Parameters["uSciGreen"]?.SetValue(sciGreen.ToVector3());
            fx.Parameters["uExoCyan"]?.SetValue(exoCyan.ToVector3());
            fx.Parameters["uExoGold"]?.SetValue(exoGold.ToVector3());
            fx.Parameters["uAlertRed"]?.SetValue(alertRed.ToVector3());
            fx.Parameters["uPrismWhite"]?.SetValue(prismWhite.ToVector3());

            DrawShaderQuad(sb, fx, worldCenter, 0f, widthPx, heightPx, transformMatrix);
            return;
        }

        DrawExoChakramSciGrid(sb, worldCenter, widthPx, heightPx, 0f, 0f, 0.35f, opacity * open01, seed, transformMatrix, alertRed01: r01);
    }

    /// <summary>
    /// Рисует объёмный 2.5D/3D медицинский конус сканирования от глаза мини-дрона Apollo на игрока (`ExoChakramApolloScan.fx`)!
    /// </summary>
    public static void DrawExoChakramApolloScan(
        SpriteBatch sb,
        Vector2 lensWorld,
        Vector2 targetWorld,
        float coneWidthPx,
        float healPulse01,
        float opacity,
        float seed,
        Matrix? transformMatrix = null)
    {
        if (Main.dedServ || opacity <= 0.01f)
            return;

        Vector2 delta = targetWorld - lensWorld;
        float len = delta.Length();
        if (len < 16f)
            return;

        Vector2 mid = (lensWorld + targetWorld) * 0.5f;
        float rot = delta.ToRotation();
        Color techDark = new(2, 20, 12);
        Color sciGreen = new(24, 255, 112);
        Color exoCyan = new(52, 255, 178);
        Color prismWhite = new(228, 255, 238);

        Effect? fx = ExoChakramApolloScanShader;
        if (fx != null)
        {
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uOpacity"]?.SetValue(Math.Clamp(opacity, 0f, 1f));
            fx.Parameters["uHealPulse01"]?.SetValue(Math.Clamp(healPulse01, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uTechDark"]?.SetValue(techDark.ToVector3());
            fx.Parameters["uSciGreen"]?.SetValue(sciGreen.ToVector3());
            fx.Parameters["uExoCyan"]?.SetValue(exoCyan.ToVector3());
            fx.Parameters["uPrismWhite"]?.SetValue(prismWhite.ToVector3());

            DrawShaderQuad(sb, fx, mid, rot, len, coneWidthPx, transformMatrix);
            return;
        }

        DrawSeamlessTaperedTrailMesh(sb, lensWorld, new Vector2[] { mid, targetWorld }, coneWidthPx * 0.32f, techDark, sciGreen, prismWhite, opacity * 0.65f, 0.72f);
    }

    /// <summary>
    /// Рисует голографическую область-треугольник между чакрамами, объёмные технологичные лазеры-связи,
    /// тактическую матрицу вокруг игрока и орбитальный чакрам!
    /// </summary>
    public static void DrawExoChakramOrbitAuraAndRays(SpriteBatch sb, Player owner)
    {
        if (Main.dedServ || owner == null || !owner.active || owner.dead || owner.invis)
            return;

        var cp = owner.GetModPlayer<global::helluvia01.Content.Items.Weapons.Melee.PrismHaloChakramPlayer>();
        if (cp.IsWarpDashForm)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        float hitFlash = cp.BladeHitFlash01;
        float raysBoost = cp.BladeRaysBoost01;
        float triBoost = cp.AllThreeChakramsDeployed ? 1.0f : 0f;
        float alert01 = cp.IsEmergencyWarpArmed ? 1.0f : (cp.IsXsTwinEscortActive ? 0.55f : 0f);
        float breath = 0.90f + 0.10f * MathF.Sin(time * 4.2f + owner.whoAmI);

        Color techDark = new(2, 18, 10);
        Color sciGreen = new(24, 255, 112);
        Color exoCyan = new(52, 255, 178);
        Color exoGold = new(206, 255, 76);
        Color prismWhite = new(228, 255, 238);

        // 1. ГОЛОГРАФИЧЕСКАЯ ОБЛАСТЬ МЕЖДУ ЧАКРАМАМИ + ОБЪЁМНЫЕ ТЕХНОЛОГИЧНЫЕ ЛАЗЕРЫ-СВЯЗИ!
        Span<Vector2> depPos = stackalloc Vector2[3];
        Span<int> depIds = stackalloc int[3];
        int depCnt = ExoPrismGeometry.CollectDeployedPositions(owner.whoAmI, depPos, depIds);

        if (depCnt >= 2)
        {
            Span<int> insideIds = stackalloc int[6];
            int insideCnt = ExoPrismGeometry.CollectTargetsInsidePrismZone(owner.whoAmI, depPos, depCnt, insideIds);
            bool anyInside = insideCnt > 0;
            float locked01 = anyInside ? 1.0f : 0f;
            if (owner.whoAmI == Main.myPlayer)
                ExoPrismGeometry.SetLocalZoneAlertRed(anyInside && depCnt >= 3);

            // Если стоят 3 чакрама -> заливаем область изотропным радар-шейдером `ExoChakramPrismZone.fx` (КРАСНЫМ если враг внутри!)
            if (depCnt == 3)
                DrawExoChakramPrismZone(sb, depPos[0], depPos[1], depPos[2], locked01, anyInside ? 0.86f : 0.78f);

            // Объёмные технологичные лазеры-связи между призмами (подрезаны на 24px у краёв, чтобы не замазывать спрайт чакрама!)
            int pairs = depCnt == 3 ? 3 : 1;
            Color alertRed = new(255, 30, 58);
            for (int k = 0; k < pairs; k++)
            {
                Vector2 a = depPos[k];
                Vector2 b = depPos[(k + 1) % depCnt];
                Vector2 delta = b - a;
                float len = delta.Length();
                if (len < 56f) continue;
                Vector2 dir = delta / len;

                Vector2 beamStart = a + dir * 24f;
                Vector2 beamEnd = b - dir * 24f;
                float trimmedLen = len - 48f;

                float linkW = depCnt == 3 ? (anyInside ? 30f : 22f) : 18f;
                DrawExoChakramLaserBeam(sb, beamStart, dir, trimmedLen, linkW, charge01: 0.90f, opacity: depCnt == 3 ? 0.90f : 0.74f, seed: k * 7.1f + owner.whoAmI, alertRed01: locked01);

                float pktU = (time * 1.15f + k * 0.33f) % 1f;
                Vector2 pktPos = Vector2.Lerp(beamStart, beamEnd, pktU);
                DrawSharpCrossFlare(pktPos - Main.screenPosition, dir.ToRotation(), 0.16f, 62f, 6.5f, techDark, anyInside ? alertRed : sciGreen, prismWhite, 0.92f, 0.38f);

                if (depCnt == 3)
                {
                    DrawUltraHDLightning(
                        sb, beamStart - Main.screenPosition, beamEnd - Main.screenPosition,
                        seed: MathF.Floor(time * 18f) * 5.3f + k * 11.7f,
                        thicknessPx: 1.5f, maxDisplacementPx: 8.5f, opacity: 0.62f,
                        darkShadowColor: techDark, primaryGlowColor: anyInside ? alertRed : sciGreen, coreColor: prismWhite, spawnBranches: false
                    );
                }
            }

            // Рисуем КРАСНЫЙ тактический маркер захвата на ВСЕХ врагах/боссах внутри области призм (до 6 одновременно!)
            for (int tIdx = 0; tIdx < insideCnt; tIdx++)
            {
                NPC tgt = Main.npc[insideIds[tIdx]];
                float lockDiam = Math.Clamp(MathF.Max(tgt.width, tgt.height) * 1.45f, 92f, 230f);
                DrawExoChakramSciGrid(sb, tgt.Center, lockDiam, lockDiam, time * 2.4f + tIdx * 0.7f, alertGold01: 0f, lag01: 0.42f, opacity: 0.86f, seed: tgt.whoAmI * 3.7f, alertRed01: 1.0f);
            }
        }
        else if (owner.whoAmI == Main.myPlayer)
        {
            ExoPrismGeometry.SetLocalZoneAlertRed(false);
        }

        // 2. Голографическая тактическая матрица вокруг игрока
        if (cp.IsXsTwinEscortActive || cp.IsEmergencyWarpArmed)
        {
            DrawExoChakramSciGrid(sb, owner.MountedCenter, 138f * breath, 138f * breath, time * 0.85f, alert01, 0.45f, 0.62f, owner.whoAmI * 4.1f);
        }
        else if (!cp.HasActivePose && !cp.IsPrismArrayChanneling && !cp.IsHoloLaserChanneling)
        {
            DrawExoChakramSciGrid(sb, owner.MountedCenter + new Vector2(0f, 16f), 86f, 28f, 0f, triBoost * 0.7f, 0.25f, 0.46f, owner.whoAmI * 2.7f);
        }

        if (cp.IsPrismArrayChanneling || cp.IsHoloLaserChanneling)
            return;

        cp.GetCurrentChakramPose(out Vector2 centerWorld, out float drawRot, out float scale);

        float fieldDiam = (54f + (cp.HasActivePose ? 16f : 0f) + triBoost * 20f + hitFlash * 18f) * breath;
        float fieldOp = Math.Clamp(0.56f + (cp.HasActivePose ? 0.20f : 0f) + triBoost * 0.28f + hitFlash * 0.20f, 0f, 0.94f);
        DrawExoChakramTechField(sb, centerWorld, fieldDiam, drawRot * 0.35f, hitFlash * 0.50f + triBoost * 0.18f, triBoost, fieldOp, owner.whoAmI * 6.3f);

        float rayRad = (28f + (cp.HasActivePose ? 12f : 0f) + triBoost * 22f + raysBoost * 16f + hitFlash * 24f) * breath;
        float rayOp = Math.Clamp((0.36f + (cp.HasActivePose ? 0.14f : 0f) + triBoost * 0.34f + raysBoost * 0.22f + hitFlash * 0.40f) * breath, 0f, 0.96f);
        DrawSapphireRays(sb, centerWorld - Main.screenPosition, rayRad, time * 4.6f + owner.whoAmI, techDark, triBoost > 0.5f ? exoGold : exoCyan, prismWhite, rayOp, 1.50f, 0.16f);

        float rayCharge = Math.Clamp(0.20f * breath + (cp.HasActivePose ? 0.16f : 0f) + triBoost * 0.60f + raysBoost * 0.56f + hitFlash * 0.50f, 0f, 1f);
        if (rayCharge > 0.10f)
        {
            Texture2D glTex = Texture(global::helluvia01.Content.Items.Weapons.Melee.PrismHaloChakram.GlowAssetPath).Value;
            Vector2 orig = glTex.Size() * 0.5f;
            DrawWeaponGlowRays(
                sb, glTex, centerWorld, drawRot, orig, scale, SpriteEffects.None,
                new Vector2(0.5f, 0.5f),
                rayCharge,
                techDark, triBoost > 0.5f ? exoGold : sciGreen, prismWhite,
                padScale: 2.25f,
                rayLength: MathHelper.Lerp(0.22f, 0.54f, Math.Clamp(triBoost * 0.70f + raysBoost * 0.62f + hitFlash * 0.48f, 0f, 1f)),
                rayDensity: 12f,
                intensity: 0.50f + triBoost * 0.68f + raysBoost * 0.62f + hitFlash * 0.44f
            );
        }
    }

    public static void SpawnExoBurst(Vector2 centerWorld, int count = 14, float minSpeed = 5f, float maxSpeed = 20f)
    {
        if (Main.dedServ || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            ParticleSystemStyle st = (i % 4) switch
            {
                0 => ExoCyanDataParticle,
                1 => ExoEmeraldShardParticle,
                2 => ExoGoldSparkParticle,
                _ => ExoPrismNeedleParticle
            };
            Vector2 vel = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(minSpeed, maxSpeed);
            ParticleSystem.Spawn(st, centerWorld + Main.rand.NextVector2Circular(16f, 16f), vel, Main.rand.NextFloat(0.68f, 1.38f), Main.rand.Next(14, 24));
        }
    }
}

/// <summary>
/// Управляет всеми технологичными эффектами Prism-Halo Chakram (v92_3):
/// - Двойные 3D голографические кольца-ускорители перед игроком при Hyper Chakram Ricochet (`EmitHyperMuzzleRings`);
/// - Тактические матрицы (`EmitSciGridBurst`), RGB-коридоры телепорта, глитч-импульсы, техно-волны и ударные `s_rays`!
/// </summary>
public sealed class ExoChakramAfterglowSystem : ModSystem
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
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct HyperMuzzleRingEntry
    {
        public bool Active;
        public Vector2 OriginWorld;
        public Vector2 AimDir;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct CinematicStarEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public float AxisAngle;
        public float Scale;
        public bool IsAmber;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct SciGridBurstEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public float StartDiam;
        public float EndDiam;
        public float Rotation;
        public float AlertGold01;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct WarpGlitchEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public float DiameterPx;
        public float Rotation;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct WarpCorridorEntry
    {
        public bool Active;
        public Vector2 FromWorld;
        public Vector2 ToWorld;
        public float WidthPx;
        public float Seed;
        public int Age;
        public int MaxAge;
    }

    private struct TechWaveEntry
    {
        public bool Active;
        public Vector2 PosWorld;
        public Vector2 DriftVel;
        public float AxisAngle;
        public float StartRad;
        public float EndRad;
        public bool IsGold;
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

    private struct DashTrailNode
    {
        public Vector2 PosWorld;
        public int Age;
    }

    private struct BinaryDigitEntry
    {
        public bool Active;
        public Vector2 AnchorWorld;
        public Vector2 LocalOffset;
        public Vector2 DriftVel;
        public float DepthZ;         // 0.42..1.48 разная глубина Z (параллакс + скейл + прозрачность!)
        public float BaseSize;       // 0.55..1.35 разный размер!
        public int BaseBit;          // 0 или 1
        public int CharacterOffset;  // Быстро инкрементируется каждые 2-4 тика -> моментальная смена 0 <-> 1!
        public int FlipInterval;
        public int FlipFlashTicks;
        public bool IsRedAlert;
        public int Age;
        public int MaxAge;
    }

    private static readonly Color TechDark = new(2, 18, 10);
    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ExoCyan = new(52, 255, 178);
    private static readonly Color ExoGold = new(206, 255, 76);
    private static readonly Color RgbRed = new(255, 42, 74);
    private static readonly Color PrismWhite = new(228, 255, 238);

    private const int SlashCap = 36;
    private const int MuzzleCap = 16;
    private const int StarCap = 24;
    private const int SciGridCap = 36;
    private const int GlitchCap = 40;
    private const int CorridorCap = 32;
    private const int WaveCap = 44;
    private const int HitCap = 48;
    private const int DigitCap = 180;
    private const int DashTrailCap = 38;
    private const int DashTrailMaxAge = 18;

    private static readonly SlashEntry[] _slashes = new SlashEntry[SlashCap];
    private static readonly HyperMuzzleRingEntry[] _muzzles = new HyperMuzzleRingEntry[MuzzleCap];
    private static readonly CinematicStarEntry[] _stars = new CinematicStarEntry[StarCap];
    private static readonly SciGridBurstEntry[] _sciGrids = new SciGridBurstEntry[SciGridCap];
    private static readonly WarpGlitchEntry[] _glitches = new WarpGlitchEntry[GlitchCap];
    private static readonly WarpCorridorEntry[] _corridors = new WarpCorridorEntry[CorridorCap];
    private static readonly TechWaveEntry[] _waves = new TechWaveEntry[WaveCap];
    private static readonly HitImpactEntry[] _hits = new HitImpactEntry[HitCap];
    private static readonly BinaryDigitEntry[] _digits = new BinaryDigitEntry[DigitCap];
    private static int _slashCur, _muzzleCur, _starCur, _sciGridCur, _glitchCur, _corridorCur, _waveCur, _hitCur, _digitCur;

    /// <summary>
    /// Спавнит вокруг летающих/стоящих призм голографическую цифру `0` / `1` разной Z-глубины и размера,
    /// которая быстро переключается через `CharacterOffset`!
    /// </summary>
    public static void SpawnPrismBinaryDigit(Vector2 centerWorld, float radiusPx = 46f, bool isRedAlert = false)
    {
        if (Main.dedServ)
            return;

        float ang = Main.rand.NextFloat(0f, MathHelper.TwoPi);
        float rad = Main.rand.NextFloat(radiusPx * 0.28f, radiusPx);
        Vector2 off = ang.ToRotationVector2() * rad;
        float z = Main.rand.NextFloat(0.42f, 1.48f);

        _digits[_digitCur] = new BinaryDigitEntry
        {
            Active = true,
            AnchorWorld = centerWorld,
            LocalOffset = off,
            DriftVel = new Vector2(MathF.Cos(ang) * Main.rand.NextFloat(0.25f, 0.95f), Main.rand.NextFloat(-1.65f, -0.35f)) * (0.65f + z * 0.45f),
            DepthZ = z,
            BaseSize = Main.rand.NextFloat(0.55f, 1.32f),
            BaseBit = Main.rand.Next(0, 2),
            CharacterOffset = Main.rand.Next(0, 8),
            FlipInterval = Main.rand.Next(2, 5), // Быстрая смена каждые 2-4 тика через CharacterOffset!
            FlipFlashTicks = 2,
            IsRedAlert = isRedAlert,
            Age = 0,
            MaxAge = Main.rand.Next(18, 34)
        };
        _digitCur = (_digitCur + 1) % DigitCap;
    }

    private static void DrawCrispBinaryDigit(SpriteBatch sb, Vector2 scrPos, bool isOne, float pxSize, Color glowCol, Color coreCol, float alpha)
    {
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        string ch = isOne ? "1" : "0";
        float fontScale = Math.Clamp(pxSize * 0.62f, 0.36f, 1.05f);
        Vector2 orig = font.MeasureString(ch) * 0.5f;

        // Мягкое круглое свечение за цифрой (ZERO прямоугольников!)
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        sb.Draw(bloom, scrPos, null, EffectDrawing.Emission(glowCol, 0.28f * alpha), 0f, bloom.Size() * 0.5f, (16f * fontScale) / bloom.Width, SpriteEffects.None, 0f);

        // Чёткое 4-направленное голографическое свечение + сама цифра шрифта "0" / "1"!
        Color gC = EffectDrawing.Emission(glowCol, 0.78f * alpha);
        float off = 1.25f * fontScale;
        sb.DrawString(font, ch, scrPos + new Vector2(off, 0f), gC, 0f, orig, fontScale, SpriteEffects.None, 0f);
        sb.DrawString(font, ch, scrPos + new Vector2(-off, 0f), gC, 0f, orig, fontScale, SpriteEffects.None, 0f);
        sb.DrawString(font, ch, scrPos + new Vector2(0f, off), gC, 0f, orig, fontScale, SpriteEffects.None, 0f);
        sb.DrawString(font, ch, scrPos + new Vector2(0f, -off), gC, 0f, orig, fontScale, SpriteEffects.None, 0f);

        sb.DrawString(font, ch, scrPos, EffectDrawing.Emission(coreCol, 0.98f * alpha), 0f, orig, fontScale, SpriteEffects.None, 0f);
    }

    private static readonly DashTrailNode[] _dashTrail = new DashTrailNode[DashTrailCap];
    private static int _dashTrailCount;
    private static Vector2 _dashHeadWorld;
    private static Vector2 _dashHeadDir = Vector2.UnitX;
    private static int _dashHeadActiveTicks;

    public static void RecordDashNode(Vector2 worldPos, Vector2 moveDir)
    {
        if (Main.dedServ)
            return;

        _dashHeadWorld = worldPos;
        if (moveDir.LengthSquared() > 0.04f)
            _dashHeadDir = Vector2.Normalize(moveDir);
        _dashHeadActiveTicks = 3;

        int keep = Math.Min(_dashTrailCount, DashTrailCap - 1);
        for (int i = keep; i > 0; i--)
            _dashTrail[i] = _dashTrail[i - 1];
        _dashTrail[0] = new DashTrailNode { PosWorld = worldPos, Age = 0 };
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
        float opacity = 0.85f,
        int maxAge = 14,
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
            Seed = seedOverride ?? Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(6, maxAge)
        };
        _slashCur = (_slashCur + 1) % SlashCap;
    }

    /// <summary>
    /// Рисует 2 вращающихся 3D голографических кольца перед игроком (как в лазере, только 2!) при броске Hyper Chakram Ricochet!
    /// </summary>
    public static void EmitHyperMuzzleRings(Vector2 originWorld, Vector2 aimDir, int maxAge = 18)
    {
        if (Main.dedServ)
            return;

        _muzzles[_muzzleCur] = new HyperMuzzleRingEntry
        {
            Active = true,
            OriginWorld = originWorld,
            AimDir = aimDir.SafeNormalize(Vector2.UnitX),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _muzzleCur = (_muzzleCur + 1) % MuzzleCap;
    }

    /// <summary>
    /// Кинематографичная «звёздочка» на портале + мощный обратный выброс `parallaxNeedle` против направления полёта!
    /// Используется при резком вылете XS-дронов из портала и мощном влёте обратно в портал!
    /// </summary>
    public static void EmitCinematicPortalStar(
        Vector2 portalWorld,
        Vector2 flightDir,
        bool isAmber = false,
        float scale = 1.0f,
        bool isEntry = false)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = flightDir.SafeNormalize(Vector2.UnitX);
        Vector2 backDir = -dir;
        float backAngle = backDir.ToRotation();
        Color pri = isAmber ? new Color(255, 148, 44) : SciGreen;
        Color sec = isAmber ? ExoGold : ExoCyan;

        _stars[_starCur] = new CinematicStarEntry
        {
            Active = true,
            PosWorld = portalWorld,
            AxisAngle = dir.ToRotation(),
            Scale = Math.Clamp(scale, 0.55f, 1.85f),
            IsAmber = isAmber,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = isEntry ? 15 : 18
        };
        _starCur = (_starCur + 1) % StarCap;

        // 1. Огромный выброс parallaxNeedle строго В ОБРАТНУЮ СТОРОНУ ОТ ПОЛЁТА (широкий веер + быстрое ядро)!
        int mainNeedles = isEntry ? 26 : 38;
        int coreNeedles = isEntry ? 12 : 18;
        EffectDrawing.SpawnParallaxNeedleWave(
            portalWorld, mainNeedles,
            16f * scale, 64f * scale, pri, PrismWhite,
            0.86f, 8, 20, 1.38f * scale,
            coneAngle: backAngle, coneSpread: isEntry ? 0.92f : 0.76f
        );
        EffectDrawing.SpawnParallaxNeedleWave(
            portalWorld, coreNeedles,
            24f * scale, 78f * scale, sec, PrismWhite,
            0.88f, 6, 15, 1.50f * scale,
            coneAngle: backAngle, coneSpread: 0.34f
        );

        // 2. Разлёт техно-частиц, глитч-кольцо и ударная волна в обратную сторону!
        EffectDrawing.SpawnExoBurst(portalWorld, isEntry ? 18 : 26, 6f * scale, 22f * scale);
        EmitWarpGlitchBurst(portalWorld, (isEntry ? 195f : 245f) * scale, dir.ToRotation(), 15);
        EmitTechWave(portalWorld, backDir, 6.2f * scale, 22f * scale, (isEntry ? 165f : 220f) * scale, isGold: isAmber, maxAge: 18);
        EmitSciGridBurst(portalWorld, 76f * scale, (isEntry ? 220f : 275f) * scale, alertGold01: isAmber ? 0.85f : 0.25f, maxAge: 18);
    }

    public static void EmitSciGridBurst(Vector2 worldPos, float startDiam = 90f, float endDiam = 240f, float alertGold01 = 0f, int maxAge = 20)
    {
        if (Main.dedServ)
            return;

        _sciGrids[_sciGridCur] = new SciGridBurstEntry
        {
            Active = true,
            PosWorld = worldPos,
            StartDiam = startDiam,
            EndDiam = endDiam,
            Rotation = Main.rand.NextFloat(-0.35f, 0.35f),
            AlertGold01 = Math.Clamp(alertGold01, 0f, 1f),
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _sciGridCur = (_sciGridCur + 1) % SciGridCap;
    }

    public static void EmitWarpGlitchBurst(Vector2 worldPos, float diameterPx = 155f, float rotation = 0f, int maxAge = 14)
    {
        if (Main.dedServ)
            return;

        _glitches[_glitchCur] = new WarpGlitchEntry
        {
            Active = true,
            PosWorld = worldPos,
            DiameterPx = diameterPx,
            Rotation = rotation,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(8, maxAge)
        };
        _glitchCur = (_glitchCur + 1) % GlitchCap;
    }

    public static void EmitWarpCorridor(Vector2 fromWorld, Vector2 toWorld, float widthPx = 16f, bool isEmergencyGold = false, int maxAge = 24)
    {
        if (Main.dedServ)
            return;

        _corridors[_corridorCur] = new WarpCorridorEntry
        {
            Active = true,
            FromWorld = fromWorld,
            ToWorld = toWorld,
            WidthPx = widthPx,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _corridorCur = (_corridorCur + 1) % CorridorCap;

        float rot = (toWorld - fromWorld).ToRotation();
        EmitWarpGlitchBurst(fromWorld, 175f, rot, 15);
        EmitWarpGlitchBurst(toWorld, 215f, rot, 16);
        EmitSciGridBurst(fromWorld, 90f, 220f, isEmergencyGold ? 1.0f : 0.2f, 20);
        EmitSciGridBurst(toWorld, 110f, 290f, isEmergencyGold ? 1.0f : 0.45f, 24);
    }

    public static void EmitTechWave(
        Vector2 worldPos,
        Vector2 axisDir,
        float driftSpeed = 0f,
        float startRad = 20f,
        float endRad = 155f,
        bool isGold = false,
        int maxAge = 18)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = axisDir.SafeNormalize(Vector2.UnitX);
        _waves[_waveCur] = new TechWaveEntry
        {
            Active = true,
            PosWorld = worldPos,
            DriftVel = dir * driftSpeed,
            AxisAngle = dir.ToRotation(),
            StartRad = startRad,
            EndRad = endRad,
            IsGold = isGold,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = Math.Max(10, maxAge)
        };
        _waveCur = (_waveCur + 1) % WaveCap;
    }

    public static void EmitHitImpact(Vector2 hitWorld, Vector2 hitDir, float power01 = 0.72f, bool isCrit = false)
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
            IsCrit = isCrit,
            Seed = Main.rand.NextFloat(0f, 100f),
            Age = 0,
            MaxAge = (int)MathF.Round(MathHelper.Lerp(12f, 22f, Math.Clamp(pwr, 0f, 1f)))
        };
        _hitCur = (_hitCur + 1) % HitCap;

        if (isCrit || pwr >= 0.86f)
            EmitSciGridBurst(hitWorld, 64f, 155f * pwr, isCrit ? 0.55f : 0.0f, 16);

        int burstCnt = (int)MathF.Round(MathHelper.Lerp(6f, 18f, Math.Clamp(pwr, 0f, 1f)));
        EffectDrawing.SpawnExoBurst(hitWorld, burstCnt, 5f, 14f + pwr * 12f);
        EffectDrawing.SpawnParallaxNeedleWave(
            hitWorld, (int)MathF.Round(MathHelper.Lerp(8f, 20f, Math.Clamp(pwr, 0f, 1f))),
            11f, 36f + pwr * 22f, isCrit ? ExoGold : SciGreen, PrismWhite, 0.88f, 7, 16, 1.18f + pwr * 0.44f
        );
    }

    public override void OnWorldUnload()
    {
        Array.Clear(_slashes, 0, _slashes.Length);
        Array.Clear(_muzzles, 0, _muzzles.Length);
        Array.Clear(_stars, 0, _stars.Length);
        Array.Clear(_sciGrids, 0, _sciGrids.Length);
        Array.Clear(_glitches, 0, _glitches.Length);
        Array.Clear(_corridors, 0, _corridors.Length);
        Array.Clear(_waves, 0, _waves.Length);
        Array.Clear(_hits, 0, _hits.Length);
        Array.Clear(_digits, 0, _digits.Length);
        _dashTrailCount = 0;
        _dashHeadActiveTicks = 0;
    }

    public override void PostUpdateProjectiles()
    {
        if (Main.dedServ)
            return;

        if (_dashHeadActiveTicks > 0)
            _dashHeadActiveTicks--;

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
            if (_slashes[i].Age >= _slashes[i].MaxAge) _slashes[i].Active = false;
        }

        for (int i = 0; i < MuzzleCap; i++)
        {
            if (!_muzzles[i].Active) continue;
            _muzzles[i].Age++;
            if (_muzzles[i].Age >= _muzzles[i].MaxAge) _muzzles[i].Active = false;
        }

        for (int i = 0; i < StarCap; i++)
        {
            if (!_stars[i].Active) continue;
            _stars[i].Age++;
            if (_stars[i].Age >= _stars[i].MaxAge) _stars[i].Active = false;
        }

        for (int i = 0; i < SciGridCap; i++)
        {
            if (!_sciGrids[i].Active) continue;
            _sciGrids[i].Age++;
            if (_sciGrids[i].Age >= _sciGrids[i].MaxAge) _sciGrids[i].Active = false;
        }

        for (int i = 0; i < GlitchCap; i++)
        {
            if (!_glitches[i].Active) continue;
            _glitches[i].Age++;
            if (_glitches[i].Age >= _glitches[i].MaxAge) _glitches[i].Active = false;
        }

        for (int i = 0; i < CorridorCap; i++)
        {
            if (!_corridors[i].Active) continue;
            _corridors[i].Age++;
            if (_corridors[i].Age >= _corridors[i].MaxAge) _corridors[i].Active = false;
        }

        for (int i = 0; i < WaveCap; i++)
        {
            if (!_waves[i].Active) continue;
            _waves[i].Age++;
            _waves[i].PosWorld += _waves[i].DriftVel;
            _waves[i].DriftVel *= 0.90f;
            if (_waves[i].Age >= _waves[i].MaxAge) _waves[i].Active = false;
        }

        for (int i = 0; i < HitCap; i++)
        {
            if (!_hits[i].Active) continue;
            _hits[i].Age++;
            if (_hits[i].Age >= _hits[i].MaxAge) _hits[i].Active = false;
        }

        for (int i = 0; i < DigitCap; i++)
        {
            if (!_digits[i].Active) continue;
            _digits[i].Age++;
            _digits[i].LocalOffset += _digits[i].DriftVel;
            if (_digits[i].FlipFlashTicks > 0)
                _digits[i].FlipFlashTicks--;
            if (_digits[i].Age % _digits[i].FlipInterval == 0)
            {
                // Быстрое переключение 0 <-> 1 через CharacterOffset!
                _digits[i].CharacterOffset++;
                _digits[i].FlipFlashTicks = 2;
            }
            if (_digits[i].Age >= _digits[i].MaxAge)
                _digits[i].Active = false;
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
            "helluvia01: Prism-Halo Chakram Sci-Grid, Prism Zone & Orbit Aura",
            delegate
            {
                DrawExoOverlay(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawExoOverlay(SpriteBatch sb)
    {
        int itemType = ModContent.ItemType<global::helluvia01.Content.Items.Weapons.Melee.PrismHaloChakram>();

        bool anyMuzzle = false;
        for (int i = 0; i < MuzzleCap && !anyMuzzle; i++) if (_muzzles[i].Active) anyMuzzle = true;
        bool anyStars = false;
        for (int i = 0; i < StarCap && !anyStars; i++) if (_stars[i].Active) anyStars = true;
        bool anyGrid = false;
        for (int i = 0; i < SciGridCap && !anyGrid; i++) if (_sciGrids[i].Active) anyGrid = true;
        bool anyGlitch = false;
        for (int i = 0; i < GlitchCap && !anyGlitch; i++) if (_glitches[i].Active) anyGlitch = true;
        bool anyCorr = false;
        for (int i = 0; i < CorridorCap && !anyCorr; i++) if (_corridors[i].Active) anyCorr = true;
        bool anyWaves = false;
        for (int i = 0; i < WaveCap && !anyWaves; i++) if (_waves[i].Active) anyWaves = true;
        bool anyHits = false;
        for (int i = 0; i < HitCap && !anyHits; i++) if (_hits[i].Active) anyHits = true;
        bool anyDigits = false;
        for (int i = 0; i < DigitCap && !anyDigits; i++) if (_digits[i].Active) anyDigits = true;
        bool anyDash = _dashTrailCount >= 3 || _dashHeadActiveTicks > 0;

        bool anyHolder = false;
        for (int pIdx = 0; pIdx < Main.maxPlayers && !anyHolder; pIdx++)
        {
            Player pl = Main.player[pIdx];
            if (pl != null && pl.active && !pl.dead && !pl.invis && pl.HeldItem.type == itemType)
                anyHolder = true;
        }

        if (!anyMuzzle && !anyStars && !anyGrid && !anyGlitch && !anyCorr && !anyWaves && !anyHits && !anyDigits && !anyDash && !anyHolder)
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

        // 0. Отрисовка держателя (треугольник области между чакрамами, объёмные лазеры-связи, орбитальный чакрам)
        if (anyHolder)
        {
            for (int pIdx = 0; pIdx < Main.maxPlayers; pIdx++)
            {
                Player pl = Main.player[pIdx];
                if (pl == null || !pl.active || pl.dead || pl.invis || pl.HeldItem.type != itemType)
                    continue;
                EffectDrawing.DrawExoChakramOrbitAuraAndRays(sb, pl);
            }
        }

        // 0.5. Парящие цифры 0-1 разной глубины Z и размера вокруг летающих призм (быстрая смена через CharacterOffset!)
        if (anyDigits)
        {
            Vector2 camCenter = Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
            for (int i = 0; i < DigitCap; i++)
            {
                ref readonly BinaryDigitEntry d = ref _digits[i];
                if (!d.Active) continue;
                float p = Math.Clamp(d.Age / (float)d.MaxAge, 0f, 1f);
                float env = MathF.Min(1f, p * 5.0f) * (1f - Math.Clamp((p - 0.65f) / 0.35f, 0f, 1f));
                if (env <= 0.02f) continue;

                // Локальная Z-глубина вокруг самой призмы + деликатный экранный параллакс (цифры не улетают на край экрана!)
                Vector2 depthLocal = d.LocalOffset * MathHelper.Lerp(0.76f, 1.24f, Math.Clamp((d.DepthZ - 0.42f) / 1.06f, 0f, 1f));
                Vector2 worldPos = d.AnchorWorld + depthLocal;
                Vector2 subtleCamPar = (d.AnchorWorld - camCenter) * (d.DepthZ - 1.0f) * 0.035f;
                Vector2 scr = (worldPos + subtleCamPar) - Main.screenPosition;

                float pxSize = d.BaseSize * MathHelper.Lerp(0.62f, 1.38f, Math.Clamp((d.DepthZ - 0.42f) / 1.06f, 0f, 1f));
                float depthAlpha = MathHelper.Lerp(0.38f, 0.96f, Math.Clamp((d.DepthZ - 0.42f) / 1.06f, 0f, 1f)) * env;
                bool isOne = ((d.BaseBit + d.CharacterOffset) & 1) == 1;

                Color gCol = d.IsRedAlert ? RgbRed : SciGreen;
                Color cCol = d.FlipFlashTicks > 0 ? PrismWhite : (d.IsRedAlert ? new Color(255, 195, 205) : new Color(188, 255, 214));
                DrawCrispBinaryDigit(sb, scr, isOne, pxSize, gCol, cCol, depthAlpha);
            }
        }

        // 1. 2 вращающихся 3D кольца-ускорителя перед игроком при броске Hyper Chakram Ricochet (точно как в лазере, только 2!)
        if (anyMuzzle)
        {
            Texture2D glTex = EffectDrawing.Texture(global::helluvia01.Content.Items.Weapons.Melee.PrismHaloChakram.GlowAssetPath).Value;
            for (int i = 0; i < MuzzleCap; i++)
            {
                ref readonly HyperMuzzleRingEntry m = ref _muzzles[i];
                if (!m.Active) continue;
                float p = Math.Clamp(m.Age / (float)m.MaxAge, 0f, 1f);
                float env = MathF.Min(1f, p * 5f) * MathF.Pow(1f - p, 1.35f);
                float ang = m.AimDir.ToRotation();
                float grow = MathHelper.Lerp(0.68f, 1.16f, 1f - MathF.Pow(1f - p, 2.4f));

                for (int k = 0; k < 2; k++)
                {
                    float dist = (k == 0 ? 30f : 64f) + p * (k == 0 ? 10f : 22f);
                    float rad = (k == 0 ? 48f : 74f) * grow;
                    Vector2 rPos = m.OriginWorld + m.AimDir * dist;
                    Color rCol = k == 0 ? ExoCyan : SciGreen;

                    EffectDrawing.Draw3DGyroscopeQuad(sb, glTex, rPos, rad, time * (k == 0 ? 16f : -16f) + m.Seed, 0f, 1.18f, ang, rCol * (0.96f * env), additive: true);
                    EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, rPos, rad * 1.14f, -time * 12f + m.Seed, 0f, 1.18f, ang, PrismWhite * (0.86f * env), additive: true);
                }

                EffectDrawing.DrawSharpCrossFlare((m.OriginWorld + m.AimDir * 36f) - Main.screenPosition, ang, p, 210f * env, 14f * env, TechDark, ExoGold, PrismWhite, 0.94f * env, 0.44f);
            }
        }

        if (anyGrid)
        {
            for (int i = 0; i < SciGridCap; i++)
            {
                ref readonly SciGridBurstEntry g = ref _sciGrids[i];
                if (!g.Active) continue;
                float p = Math.Clamp(g.Age / (float)g.MaxAge, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - p, 2.4f);
                float fade = MathF.Pow(1f - p, 1.25f);
                float diam = MathHelper.Lerp(g.StartDiam, g.EndDiam, ease);
                EffectDrawing.DrawExoChakramSciGrid(sb, g.PosWorld, diam, diam, g.Rotation + p * 0.4f, g.AlertGold01, 0.55f * (1f - p), 0.94f * fade, g.Seed);
            }
        }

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
                Vector2 delta = c.ToWorld - c.FromWorld;
                float len = delta.Length();
                if (len < 12f) continue;

                Vector2 dir = delta / len;
                Vector2 perp = new Vector2(-dir.Y, dir.X);
                Vector2 mid = (c.FromWorld + c.ToWorld) * 0.5f;
                float rgbShift = MathHelper.Lerp(9f, 2f, p);

                for (int k = 0; k < 5; k++)
                {
                    float u = k / 4f;
                    halfA[k] = Vector2.Lerp(mid, c.FromWorld, u);
                    halfB[k] = Vector2.Lerp(mid, c.ToWorld, u);
                }

                Vector2[] rA = new Vector2[5];
                Vector2[] bA = new Vector2[5];
                for (int k = 0; k < 5; k++)
                {
                    rA[k] = halfA[k] + perp * rgbShift;
                    bA[k] = halfA[k] - perp * rgbShift;
                }
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, rA[0], rA.AsSpan(1, 4), c.WidthPx * 1.15f * fade, TechDark, RgbRed, ExoGold, 0.78f * fade, 0.60f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, bA[0], bA.AsSpan(1, 4), c.WidthPx * 1.15f * fade, TechDark, ExoCyan, PrismWhite, 0.82f * fade, 0.60f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfA[0], halfA.AsSpan(1, 4), c.WidthPx * 0.90f * fade, SciGreen, PrismWhite, PrismWhite, 0.95f * fade, 0.84f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, halfB[0], halfB.AsSpan(1, 4), c.WidthPx * 0.90f * fade, SciGreen, PrismWhite, PrismWhite, 0.95f * fade, 0.84f);

                EffectDrawing.DrawUltraHDLightning(
                    sb, c.FromWorld - Main.screenPosition, c.ToWorld - Main.screenPosition,
                    seed: MathF.Floor(time * 30f) * 6.3f + c.Seed, thicknessPx: 2.4f * fade, maxDisplacementPx: 18f,
                    opacity: 0.90f * fade, darkShadowColor: TechDark, primaryGlowColor: SciGreen, coreColor: PrismWhite, spawnBranches: true
                );
            }
        }

        if (anyDash)
        {
            if (_dashTrailCount >= 3)
            {
                Vector2[] pts = new Vector2[_dashTrailCount];
                Vector2[] ptsR = new Vector2[_dashTrailCount];
                Vector2[] ptsB = new Vector2[_dashTrailCount];
                Vector2 perp = new Vector2(-_dashHeadDir.Y, _dashHeadDir.X);
                for (int i = 0; i < _dashTrailCount; i++)
                {
                    pts[i] = _dashTrail[i].PosWorld;
                    ptsR[i] = pts[i] + perp * 6.5f;
                    ptsB[i] = pts[i] - perp * 6.5f;
                }
                float newestFade = 1f - Math.Clamp(_dashTrail[0].Age / (float)DashTrailMaxAge, 0f, 1f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, ptsR[0], ptsR.AsSpan(1, _dashTrailCount - 1), 32f * newestFade, TechDark, RgbRed, ExoGold, 0.72f * newestFade, 0.56f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, ptsB[0], ptsB.AsSpan(1, _dashTrailCount - 1), 32f * newestFade, TechDark, ExoCyan, SciGreen, 0.78f * newestFade, 0.56f);
                EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, pts[0], pts.AsSpan(1, _dashTrailCount - 1), 14f * newestFade, ExoCyan, PrismWhite, PrismWhite, 0.96f * newestFade, 0.86f);
            }

            if (_dashHeadActiveTicks > 0)
            {
                float ang = _dashHeadDir.ToRotation();
                EffectDrawing.DrawExoChakramSciGrid(sb, _dashHeadWorld, 118f, 118f, ang + time * 4f, 0.25f, 0.60f, 0.92f, 13.7f);
                EffectDrawing.DrawSharpCrossFlare((_dashHeadWorld + _dashHeadDir * 48f) - Main.screenPosition, ang, 0.16f, 200f, 13f, TechDark, ExoCyan, PrismWhite, 0.96f, 0.24f);
            }
        }

        if (anyGlitch)
        {
            for (int i = 0; i < GlitchCap; i++)
            {
                ref readonly WarpGlitchEntry g = ref _glitches[i];
                if (!g.Active) continue;
                float p = Math.Clamp(g.Age / (float)g.MaxAge, 0f, 1f);
                EffectDrawing.DrawExoChakramWarpGlitch(sb, g.PosWorld, g.DiameterPx, g.Rotation, p, 0.94f, g.Seed);
            }
        }

        if (anyWaves)
        {
            for (int i = 0; i < WaveCap; i++)
            {
                ref readonly TechWaveEntry w = ref _waves[i];
                if (!w.Active) continue;
                float p = Math.Clamp(w.Age / (float)w.MaxAge, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - p, 2.5f);
                float fade = MathF.Pow(1f - p, 1.35f);
                float rad = MathHelper.Lerp(w.StartRad, w.EndRad, ease);
                Color pri = w.IsGold ? ExoGold : ExoCyan;
                Color sec = w.IsGold ? ExoCyan : SciGreen;

                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad, time * 10f + w.Seed, 0f, 1.24f, w.AxisAngle, pri * (0.94f * fade), additive: true);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 0.78f, -time * 12f + w.Seed, 0f, 1.24f, w.AxisAngle, PrismWhite * (0.86f * fade), additive: true);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, w.PosWorld, rad * 1.12f, time * 7.5f, 0f, 1.24f, w.AxisAngle, sec * (0.64f * fade), additive: true);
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
                Color primary = h.IsCrit ? ExoGold : SciGreen;
                Color secondary = ExoCyan;

                float outerRad = MathHelper.Lerp(92f, 320f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.48f, 1.14f, easeOut);
                EffectDrawing.DrawSapphireRays(
                    sb, scr, outerRad, h.Seed + time * (4.2f + pwr * 2.2f),
                    TechDark, primary, PrismWhite,
                    (0.84f + 0.42f * pwr) * fade,
                    MathHelper.Lerp(1.44f, 1.82f, Math.Clamp(pwr, 0f, 1f)),
                    MathHelper.Lerp(0.15f, 0.23f, Math.Clamp(pwr, 0f, 1f))
                );

                if (pwr >= 0.56f)
                {
                    EffectDrawing.DrawSapphireRays(
                        sb, scr, outerRad * 0.72f, -h.Seed * 1.4f - time * 5.2f,
                        TechDark, secondary, PrismWhite,
                        (0.74f + 0.38f * (pwr - 0.35f)) * fade, 1.56f, 0.16f
                    );
                }

                float ringRad = MathHelper.Lerp(34f, 126f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.32f, 1.16f, easeOut);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, h.PosWorld, ringRad, time * 7.5f + h.Seed, 0f, 1.06f, h.HitAngle, primary * (0.90f * fade), additive: true);
                EffectDrawing.DrawSharpCrossFlare(
                    scr, h.HitAngle, p,
                    MathHelper.Lerp(110f, 335f, Math.Clamp(pwr, 0f, 1f)) * MathHelper.Lerp(0.65f, 1.12f, easeOut),
                    MathHelper.Lerp(8.5f, 18f, Math.Clamp(pwr, 0f, 1f)),
                    TechDark, primary, PrismWhite,
                    opacity: (0.88f + 0.14f * pwr) * fade,
                    crossRatio: h.IsCrit ? 0.78f : 0.54f
                );
            }
        }

        // Кинематографичные 4+4-лучевые «звёздочки» на порталах при резком вылете/влёте!
        if (anyStars)
        {
            for (int i = 0; i < StarCap; i++)
            {
                ref readonly CinematicStarEntry st = ref _stars[i];
                if (!st.Active) continue;
                float p = Math.Clamp(st.Age / (float)st.MaxAge, 0f, 1f);
                // Мгновенный всплеск за 2 тика -> резкое кинематографичное схлопывание в сверкающую искру!
                float popIn = Math.Clamp(p / 0.14f, 0f, 1f);
                float snapCurve = popIn * MathF.Pow(1f - p, 1.55f);
                float armLen = MathHelper.Lerp(370f, 42f, MathF.Pow(p, 0.72f)) * st.Scale * popIn;
                float armThick = MathHelper.Lerp(17f, 2.5f, p) * st.Scale;

                Color pri = st.IsAmber ? new Color(255, 148, 44) : SciGreen;
                Color sec = st.IsAmber ? ExoGold : ExoCyan;
                Vector2 scr = st.PosWorld - Main.screenPosition;

                // 1. Главная кинематографичная 4-лучевая звезда (чёткий ослепительный крест!)
                EffectDrawing.DrawSharpCrossFlare(
                    scr, st.AxisAngle + p * 0.22f, p * 0.55f,
                    armLen, armThick,
                    TechDark, pri, PrismWhite,
                    opacity: Math.Clamp(snapCurve * 1.25f, 0f, 1f),
                    crossRatio: 0.94f
                );

                // 2. Вторичная 45° диагональная звезда (8-лучевой блеск!)
                EffectDrawing.DrawSharpCrossFlare(
                    scr, st.AxisAngle + MathHelper.PiOver4 - p * 0.18f, p * 0.65f,
                    armLen * 0.58f, armThick * 0.72f,
                    TechDark, sec, PrismWhite,
                    opacity: Math.Clamp(snapCurve * 0.95f, 0f, 1f),
                    crossRatio: 0.86f
                );

                // 3. Ослепительное звёздное ядро + тонкое сжимающееся/расходящееся 3D-кольцо
                float coreRad = MathHelper.Lerp(148f, 18f, MathF.Pow(p, 0.68f)) * st.Scale * popIn;
                EffectDrawing.DrawSapphireRays(sb, scr, coreRad, st.Seed + time * 10f, TechDark, pri, PrismWhite, Math.Clamp(snapCurve * 1.15f, 0f, 1f), 1.72f, 0.20f);
                float ringRad = MathHelper.Lerp(26f, 142f, 1f - MathF.Pow(1f - p, 2.6f)) * st.Scale;
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, st.PosWorld, ringRad, time * 12f + st.Seed, 0f, 1.18f, st.AxisAngle, PrismWhite * (0.92f * snapCurve), additive: true);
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

        int depType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.ExoDeployedChakram>();
        int arrType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.ExoPrismArrayHoldout>();
        int lasType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.ExoHoloLaserHoldout>();
        int wrpType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.ExoChakramWarpCleaveHoldout>();
        int orbType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.ExoOrbitalStrikeDirector>();
        int ancType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.ExoHoloAnchorBeacon>();
        int apoType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.ExoMiniApolloDrone>();
        int twinType = ModContent.ProjectileType<global::helluvia01.Content.Projectiles.ExoTwinCombatDrone>();

        bool anySlash = false;
        for (int i = 0; i < SlashCap && !anySlash; i++) if (_slashes[i].Active) anySlash = true;

        bool anyBackdropProj = false;
        for (int i = 0; i < Main.maxProjectiles && !anyBackdropProj; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active) continue;
            if (p.type == depType || p.type == arrType || p.type == lasType || p.type == wrpType
                || p.type == orbType || p.type == ancType || p.type == apoType || p.type == twinType)
                anyBackdropProj = true;
        }

        if (!anySlash && !anyBackdropProj)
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

        // 1. ЗЕЛЁНЫЙ СЕТОЧНЫЙ НАУЧНЫЙ ЭФФЕКТ ПОЗАДИ ВСЕХ ЭФФЕКТОВ (размытые края, пульсация и дрожание!):
        if (anyBackdropProj)
        {
            bool localRed = ExoPrismGeometry.GetCachedLocalZoneAlertRed();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (!p.active) continue;

                if (p.type == depType && p.ModProjectile is global::helluvia01.Content.Projectiles.ExoDeployedChakram dep)
                {
                    float vis = dep.BackdropFade01;
                    if (vis <= 0.01f) continue;
                    float gl = dep.BackdropGlitch01;
                    float red01 = (p.owner == Main.myPlayer && localRed) ? 1.0f : 0f;
                    float diam = (dep.IsLockedInPlace ? 235f : 170f) * (1f + gl * 0.16f);
                    EffectDrawing.DrawExoChakramSoftSciGrid(
                        sb, p.Center, diam, diam, 0f,
                        cellPx: 23f, tremor01: 0.10f + gl * 0.72f, pulse01: 0.48f + gl * 0.45f,
                        alertRed01: red01, opacity: 0.74f * vis, seed: p.identity * 4.7f
                    );
                }
                else if (p.type == arrType && p.ModProjectile is global::helluvia01.Content.Projectiles.ExoPrismArrayHoldout arr)
                {
                    float vis = arr.BackdropVis01;
                    if (vis <= 0.01f) continue;
                    float diam = 610f * (0.42f + 0.58f * vis);
                    EffectDrawing.DrawExoChakramSoftSciGrid(
                        sb, arr.BackdropCenterWorld, diam, diam, 0f,
                        cellPx: 30f, tremor01: arr.BackdropTremor01, pulse01: 0.86f,
                        alertRed01: 0f, opacity: 0.80f * vis, seed: p.identity * 3.3f
                    );
                }
                else if (p.type == lasType && p.ModProjectile is global::helluvia01.Content.Projectiles.ExoHoloLaserHoldout las)
                {
                    // Сетка у лазера строго по центру персонажа и едва ли меньше его самого (~40x36px видимое ядро)!
                    float vis = las.BackdropVis01;
                    if (vis <= 0.01f) continue;
                    float tremor = las.IsLaserFiring ? 0.88f : (0.30f * vis);
                    EffectDrawing.DrawExoChakramSoftSciGrid(
                        sb, las.BackdropCenterWorld, 68f, 62f, 0f,
                        cellPx: 12f, tremor01: tremor, pulse01: las.IsLaserFiring ? 0.92f : 0.56f,
                        alertRed01: 0f, opacity: (las.IsLaserFiring ? 0.86f : 0.68f) * vis, seed: p.identity * 6.1f
                    );
                }
                else if (p.type == wrpType && p.ModProjectile is global::helluvia01.Content.Projectiles.ExoChakramWarpCleaveHoldout wrp)
                {
                    float vis = wrp.BackdropVis01;
                    if (vis <= 0.01f) continue;
                    EffectDrawing.DrawExoChakramSoftSciGrid(
                        sb, p.Center, 290f, 290f, 0f,
                        cellPx: 24f, tremor01: 0.72f, pulse01: 0.90f,
                        alertRed01: 0f, opacity: 0.76f * vis, seed: p.identity * 8.1f
                    );
                }
                else if (p.type == orbType && p.ModProjectile is global::helluvia01.Content.Projectiles.ExoOrbitalStrikeDirector orb)
                {
                    float vis = orb.BackdropVis01;
                    if (vis <= 0.01f) continue;
                    float red01 = orb.IsRedOverdrive ? 1.0f : 0f;
                    float trem = orb.IsBeamActive ? 0.95f : 0.35f;
                    EffectDrawing.DrawExoChakramSoftSciGrid(
                        sb, orb.SkyPortalWorld, 560f, 240f, 0f,
                        cellPx: 26f, tremor01: trem, pulse01: 0.92f,
                        alertRed01: red01, opacity: 0.84f * vis, seed: p.identity * 5.7f
                    );
                    EffectDrawing.DrawExoChakramSoftSciGrid(
                        sb, orb.ImpactFocusWorld, 440f, 210f, 0f,
                        cellPx: 24f, tremor01: trem, pulse01: 0.88f,
                        alertRed01: red01, opacity: 0.74f * vis, seed: p.identity * 9.1f
                    );
                }
                else if (p.type == ancType && p.ModProjectile is global::helluvia01.Content.Projectiles.ExoHoloAnchorBeacon anc)
                {
                    float vis = anc.BackdropVis01;
                    if (vis <= 0.01f) continue;
                    EffectDrawing.DrawExoChakramSoftSciGrid(
                        sb, p.Center, 215f, 215f, 0f,
                        cellPx: 20f, tremor01: anc.HasNearbyThreat ? 0.78f : 0.14f, pulse01: 0.65f,
                        alertRed01: anc.HasNearbyThreat ? 0.95f : 0f, opacity: 0.70f * vis, seed: p.identity * 6.7f
                    );
                }
                else if (p.type == apoType && p.ModProjectile is global::helluvia01.Content.Projectiles.ExoMiniApolloDrone apo)
                {
                    float pVis = apo.PortalBackdropVis01;
                    if (pVis > 0.01f)
                    {
                        EffectDrawing.DrawExoChakramSoftSciGrid(
                            sb, apo.ActivePortalWorld, 310f * (0.45f + 0.55f * pVis), 310f * (0.45f + 0.55f * pVis), 0f,
                            cellPx: 24f, tremor01: 0.42f, pulse01: 0.88f,
                            alertRed01: 0f, opacity: 0.76f * pVis, seed: p.identity * 4.9f
                        );
                    }
                }
                else if (p.type == twinType && p.ModProjectile is global::helluvia01.Content.Projectiles.ExoTwinCombatDrone twin)
                {
                    float pVis = twin.PortalBackdropVis01;
                    if (pVis > 0.01f)
                    {
                        EffectDrawing.DrawExoChakramSoftSciGrid(
                            sb, twin.ActivePortalWorld, 260f * (0.45f + 0.55f * pVis), 260f * (0.45f + 0.55f * pVis), 0f,
                            cellPx: 22f, tremor01: 0.48f, pulse01: 0.85f,
                            alertRed01: twin.IsArtemis ? 0.88f : 0f, opacity: 0.72f * pVis, seed: p.identity * 5.3f
                        );
                    }
                }
            }
        }

        // 2. Быстрый радар-отголосок вспышек
        if (anySlash)
        {
            for (int i = 0; i < SlashCap; i++)
            {
                ref readonly SlashEntry s = ref _slashes[i];
                if (!s.Active) continue;
                float p = Math.Clamp(s.Age / (float)s.MaxAge, 0f, 1f);
                float diss = MathF.Pow(p, 0.85f);
                float op = s.StartOpacity * (1f - Math.Clamp((p - 0.85f) / 0.15f, 0f, 1f));
                if (op <= 0.01f) continue;

                EffectDrawing.DrawExoChakramSlashDissolve(
                    sb, s.PivotWorld, s.RadiusPx, s.Angle, s.SwingDir, s.ArcLength,
                    s.EllipseRot, s.ScaleY, op, diss, s.Seed
                );
            }
        }

        sb.End();
    }
}
