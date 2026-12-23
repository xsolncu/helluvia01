#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;

namespace helluvia01.Content.Particles;

public static partial class EffectDrawing
{
    /// <summary>
    /// Фирменная сапфирово-лазурно-белая палитра рывков и PalmHit-взрывов игрока в Акте 1 Desperate
    /// (передаётся напрямую в `DrawMinaDashLaunchPortal` и зеркальный `DrawDesperateAzureThroughPierceEruption`).
    /// </summary>
    public static MinaBossPalette DesperateAzurePalette { get; } = new(
        ObsidianVoid: new Color(6, 16, 48),
        DeepViolet: new Color(12, 52, 158),
        ArcaneViolet: new Color(24, 152, 255),
        AmuletRuby: new Color(16, 112, 255),
        AmuletGold: new Color(92, 228, 255),
        EyeAmber: new Color(168, 242, 255),
        HotCore: new Color(245, 252, 255)
    );

    public readonly record struct DesperateAct1BgSnapshot(
        Vector2 ArenaCenterWorld,
        float HalfWidthWorld,
        float HalfHeightWorld,
        Vector2 PlayerWorld,
        Vector2 MinaWorld,
        float GlyphRevealRatio,   // 0..1: проявляет лазурные глифы по мере 5 атак игрока!
        int GlyphCharOffset,      // Перещёлкивает символы всех проявленных глифов на каждой атаке игрока
        float AzureGlyphFlash     // 0..1 вспышка лазурных глифов при каждой атаке игрока!
    );

    public readonly record struct DesperateAct1CompassSnapshot(
        bool Visible,
        Vector2 PlayerWorld,
        int TargetSector,         // 0..7 живой сектор, где прямо сейчас находится Мина (подсвечивается сапфировым!)
        int PlayerHeldSector,     // 0..7 текущее зажатое WASD игрока
        float DashReady01,        // 0..1 готовность следующего рывка игрока
        float Alpha,
        int HitsCompleted,
        int HitsTarget,
        float HitPop01,
        Vector2 ArenaCenterWorld,
        float HalfWidthWorld,
        float HalfHeightWorld
    );

    public readonly record struct DesperatePlayerSlashSnapshot(
        Vector2 StartWorld,
        Vector2 EndWorld,
        Vector2 ImpactWorld,
        bool ConnectedHit,
        float Age01               // 0 = свежий рывок игрока, 1 = растворился
    );

    public readonly record struct DesperateLaunchPortalSnapshot(
        Vector2 OriginWorld,
        float DashAngle,
        float Progress01,
        float Seed
    );

    public readonly record struct DesperatePierceEruptionSnapshot(
        Vector2 ExitWorldPos,
        Vector2 DashHitOriginWorld,
        float ExitAngle,
        int AgeTicks,
        int ImpactChargeTicks,
        int MaxLifeTicks,
        float Seed
    );

    // =========================================================================
    // 1. OVER-HUD БАННЕР ("THE GODS ARE WATCHING" / "GET READY" / БЕЛАЯ ЗАЛИВКА)
    // =========================================================================
    public static void DrawPhase3DesperateOverHudBanner(
        SpriteBatch sb,
        float whiteAlpha,
        string? titleText,
        float textAlpha,
        float tremorAmount = 0.65f)
    {
        if (Main.dedServ)
            return;

        float wa = Math.Clamp(whiteAlpha, 0f, 1f);
        float ta = Math.Clamp(textAlpha, 0f, 1f);
        if (wa <= 0.005f && ta <= 0.005f)
            return;

        int sw = Main.screenWidth;
        int sh = Main.screenHeight;
        if (sw <= 0 || sh <= 0)
            return;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        float time = Main.GlobalTimeWrappedHourly;

        if (wa > 0.005f)
            sb.Draw(pixel, new Rectangle(0, 0, sw, sh), Color.White * wa);

        if (ta > 0.01f && !string.IsNullOrEmpty(titleText))
        {
            DynamicSpriteFont font = FontAssets.DeathText.Value;
            Vector2 rawSize = font.MeasureString(titleText);
            float scale = Math.Clamp((sw * 0.68f) / Math.Max(1f, rawSize.X), 0.72f, 1.55f);
            Vector2 scaledSize = rawSize * scale;
            Vector2 center = new(sw * 0.5f, sh * 0.5f);

            float lineHalfW = scaledSize.X * 0.54f * MathHelper.SmoothStep(0f, 1f, Math.Clamp(ta * 1.4f, 0f, 1f));
            float lineOffsetY = scaledSize.Y * 0.56f + 12f;
            Color ink = new(8, 12, 22);
            Color sapphAccent = new(18, 92, 214);

            if (lineHalfW > 8f)
            {
                sb.Draw(pixel, new Rectangle((int)(center.X - lineHalfW), (int)(center.Y - lineOffsetY), (int)(lineHalfW * 2f), 2), ink * (0.85f * ta));
                sb.Draw(pixel, new Rectangle((int)(center.X - lineHalfW), (int)(center.Y + lineOffsetY), (int)(lineHalfW * 2f), 2), ink * (0.85f * ta));
                sb.Draw(diamond, new Vector2(center.X, center.Y - lineOffsetY + 1f), null, ink * (0.95f * ta),
                    0f, diamOrig, new Vector2(22f / diamond.Width, 6f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, new Vector2(center.X, center.Y + lineOffsetY + 1f), null, ink * (0.95f * ta),
                    0f, diamOrig, new Vector2(22f / diamond.Width, 6f / diamond.Height), SpriteEffects.None, 0f);
            }

            float step = MathF.Floor(time * 42f);
            float jx = (Hash01(step * 11.3f + 2.1f) * 2f - 1f) * tremorAmount * 1.4f;
            float jy = (Hash01(step * 17.9f + 6.7f) * 2f - 1f) * tremorAmount * 1.4f;
            Vector2 textPos = center + new Vector2(jx, jy);
            Vector2 origin = rawSize * 0.5f;

            sb.DrawString(font, titleText, textPos + new Vector2(2.2f, 0f), sapphAccent * (0.28f * ta), 0f, origin, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, titleText, textPos + new Vector2(-2.2f, 0f), new Color(180, 18, 48) * (0.18f * ta), 0f, origin, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, titleText, textPos, ink * ta, 0f, origin, scale, SpriteEffects.None, 0f);
        }
    }

    // =========================================================================
    // 2. КРИСТАЛЬНО-БЕЛЫЙ ФОН АКТА 1 + ПРОЯВЛЯЮЩИЕСЯ ЛАЗУРНЫЕ ГЛИФЫ
    // =========================================================================
    public static void DrawPhase3DesperateAct1Background(
        SpriteBatch sb,
        float opacity,
        in DesperateAct1BgSnapshot bg,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || opacity <= 0.01f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        EnsurePhase3VoidGlyphField();
        float op = Math.Clamp(opacity, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = SoftBloomCircle;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.White * op);

        Vector2 vpSize = new(viewportWidth, viewportHeight);
        Vector2 vpCenter = vpSize * 0.5f;
        float azureFlash = Math.Clamp(bg.AzureGlyphFlash, 0f, 1f);

        if (azureFlash > 0.02f)
        {
            float maxDim = Math.Max(viewportWidth, viewportHeight);
            sb.Draw(bloom, vpCenter, null, Surface(new Color(172, 224, 255), 0.24f * azureFlash * op),
                0f, bloomOrig, (maxDim * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
        }

        float reveal = Math.Clamp(bg.GlyphRevealRatio, 0f, 1f);
        if (reveal <= 0.005f)
            return;

        var glyphs = _p3VoidGlyphs!;
        int libCount = AbyssGlyphs.Length;
        int charOffset = bg.GlyphCharOffset;

        Vector2 playerNorm = new(
            Math.Clamp((bg.PlayerWorld.X - bg.ArenaCenterWorld.X) / Math.Max(1f, bg.HalfWidthWorld), -1f, 1f),
            Math.Clamp((bg.PlayerWorld.Y - bg.ArenaCenterWorld.Y) / Math.Max(1f, bg.HalfHeightWorld), -1f, 1f)
        );
        Vector2 minaNorm = new(
            Math.Clamp((bg.MinaWorld.X - bg.ArenaCenterWorld.X) / Math.Max(1f, bg.HalfWidthWorld), -1f, 1f),
            Math.Clamp((bg.MinaWorld.Y - bg.ArenaCenterWorld.Y) / Math.Max(1f, bg.HalfHeightWorld), -1f, 1f)
        );
        Vector2 combinedParallax = playerNorm * 0.65f + minaNorm * 0.35f;

        Color deepSapphire = new(10, 48, 138);
        Color electricAzure = new(14, 152, 255);
        Color brightCyan = new(78, 214, 255);

        for (int i = 0; i < glyphs.Length; i++)
        {
            float unlockThreshold = Hash01(i * 19.73f + 4.11f);
            float localReveal = MathHelper.SmoothStep(0f, 1f, Math.Clamp((reveal - unlockThreshold * 0.86f) / 0.14f, 0f, 1f));
            if (localReveal <= 0.015f)
                continue;

            ref readonly Phase3VoidGlyphNode g = ref glyphs[i];
            float z = g.DepthZ;
            float invZ = 1f / Math.Max(0.45f, z);
            float nearness = Math.Clamp(1f - (z - 0.85f) / 10.65f, 0f, 1f);
            float perspPower = MathF.Pow(invZ, 0.90f);

            Vector2 drift = new(
                MathF.Sin(time * (0.18f + 0.18f * nearness) + g.Phase) * (24f * invZ),
                MathF.Cos(time * (0.15f + 0.15f * nearness) + g.Phase * 1.3f) * (18f * invZ)
            );
            Vector2 parallax = -combinedParallax * (68f * invZ);
            Vector2 sc = vpCenter + new Vector2(g.NormPos.X * vpCenter.X, g.NormPos.Y * vpCenter.Y) + drift + parallax;

            if (sc.X < -150f || sc.X > vpSize.X + 150f || sc.Y < -150f || sc.Y > vpSize.Y + 150f)
                continue;

            int glyphIdx = ((g.BaseGlyph + charOffset * g.OffsetStride) % libCount + libCount) % libCount;
            float twinkle = 0.74f + 0.26f * MathF.Sin(time * (0.90f + 0.70f * nearness) + g.Phase);
            float baseA = MathHelper.Lerp(0.16f, 0.72f, MathF.Pow(perspPower, 0.88f));
            float a = Math.Clamp((baseA * twinkle + azureFlash * (0.28f + 0.36f * perspPower)) * localReveal * op, 0f, 0.95f);
            if (a <= 0.015f)
                continue;

            Color col = Color.Lerp(deepSapphire, electricAzure, nearness * 0.78f + azureFlash * 0.45f);
            if (azureFlash > 0.10f)
                col = Color.Lerp(col, brightCyan, azureFlash * 0.45f * nearness);

            float scaleKick = 1f + 0.16f * azureFlash;
            float gScale = Math.Clamp(3.65f * g.SizeScale * invZ * scaleKick, 0.36f, 5.2f);
            float rot = g.RotOffset + time * g.RotSpeed;
            float cRot = MathF.Cos(rot), sRot = MathF.Sin(rot);
            float strokeW = Math.Clamp(2.15f * invZ * (1f + 0.32f * azureFlash), 0.82f, 3.8f);

            if (azureFlash > 0.08f || z < 2.8f)
            {
                float haloA = (z < 2.8f ? 0.10f : 0.03f) + 0.22f * azureFlash;
                sb.Draw(bloom, sc, null, Surface(brightCyan, haloA * a),
                    0f, bloomOrig, (20f * gScale * (1f + 0.35f * azureFlash)) / bloom.Width, SpriteEffects.None, 0f);
            }

            DrawDesperateWhiteBgGlyphStrokes(sb, sc, glyphIdx, gScale, cRot, sRot, strokeW, col, a, azureFlash);
        }
    }

    private static void DrawDesperateWhiteBgGlyphStrokes(
        SpriteBatch sb,
        Vector2 center,
        int glyphIndex,
        float scale,
        float cosR,
        float sinR,
        float strokeWidth,
        Color color,
        float alpha,
        float azureFlash)
    {
        Vector4[] strokes = AbyssGlyphs[glyphIndex];
        Color mainInk = Surface(color, alpha);
        Color flashRim = Surface(new Color(42, 198, 255), alpha * 0.55f * azureFlash);

        for (int s = 0; s < strokes.Length; s++)
        {
            Vector4 st = strokes[s];
            Vector2 a = center + new Vector2((st.X * cosR - st.Y * sinR) * scale, (st.X * sinR + st.Y * cosR) * scale);
            Vector2 b = center + new Vector2((st.Z * cosR - st.W * sinR) * scale, (st.Z * sinR + st.W * cosR) * scale);
            if (azureFlash > 0.12f)
                MinaTellStroke(sb, a, b, strokeWidth * 2.1f, flashRim);
            MinaTellStroke(sb, a, b, strokeWidth, mainInk);
        }
    }

    // =========================================================================
    // 3. WORLD-SPACE 1-В-1 МИНА VFX ДЛЯ ИГРОКА (ПОРТАЛ ЗАПУСКА + PALMHIT ERUPTION!)
    //    Рисуется в `MinaScenePass.DrawColoredOverWorld` с точным `targetTransform`!
    // =========================================================================
    public static void DrawPhase3DesperateWorldVfx(
        SpriteBatch sb,
        Matrix targetTransform,
        ReadOnlySpan<DesperateLaunchPortalSnapshot> portals,
        ReadOnlySpan<DesperatePierceEruptionSnapshot> eruptions)
    {
        if (Main.dedServ)
            return;

        // 1. 1-в-1 порталы запуска рывка Мины для КАЖДОГО рывка игрока (и при попадании, и при промахе!)
        for (int i = 0; i < portals.Length; i++)
        {
            ref readonly DesperateLaunchPortalSnapshot p = ref portals[i];
            if (p.Progress01 < 0f || p.Progress01 >= 1f)
                continue;

            // Оригинальный DrawMinaDashLaunchPortal в сапфирово-лазурно-белой палитре:
            // AbyssWindow, AccretionVortex, 2x SapphireRays, 3D Gyroscope, 2.5D Pentagram, RunicArc,
            // 16 лучей отдачи назад, 4 каскадных 2.5D shockwave назад, CrimsonLightning + 3 UltraHDLightning из спины!
            DrawMinaDashLaunchPortal(
                sb: sb,
                worldOrigin: p.OriginWorld,
                dashAngle: p.DashAngle,
                progress: p.Progress01,
                seed: p.Seed,
                isSuddenStrike: true,
                transformMatrix: targetTransform,
                palette: DesperateAzurePalette
            );

            // Дополнительный высококонтрастный чернильно-сапфировый контур молний из спины игрока для кристально-белого фона!
            DrawDesperateWhiteContrastLaunchRecoil(sb, p.OriginWorld, p.DashAngle, p.Progress01, p.Seed);
        }

        // 2. 1-в-1 ПОЛНЫЙ НАБОР `palmHit` / `ThroughPierceEruption` ПРИ ПОПАДАНИИ ИГРОКА ПО МИНЕ!
        //    (DrawPalmFracture + DrawMinaDashHitRays + 8-тиковая DrawCompression + DrawMinaThroughPierceEruption:
        //    вспышка, лазеры GodRayPillar + AlchemicalBeam, 17 лезвий, молнии из спины, 8 shockwave-колец!)
        for (int i = 0; i < eruptions.Length; i++)
        {
            ref readonly DesperatePierceEruptionSnapshot e = ref eruptions[i];
            if (e.AgeTicks < 0 || e.AgeTicks >= e.MaxLifeTicks)
                continue;

            float totalProgress = Math.Clamp(e.AgeTicks / (float)Math.Max(1, e.MaxLifeTicks), 0f, 1f);

            DrawDesperateAzurePalmFracture(sb, e.ExitWorldPos, e.ExitAngle, e.AgeTicks, totalProgress);

            if (e.AgeTicks < MinaDashHitRayTicks)
                DrawDesperateAzureDashHitRays(sb, e.DashHitOriginWorld, e.ExitAngle, e.AgeTicks);

            if (e.AgeTicks < e.ImpactChargeTicks)
            {
                DrawDesperateAzureCompression(sb, e.ExitWorldPos, e.ExitAngle, e.AgeTicks, e.ImpactChargeTicks);
                continue;
            }

            float eruptionProgress = Math.Clamp((e.AgeTicks - e.ImpactChargeTicks) / (float)Math.Max(1, e.MaxLifeTicks - e.ImpactChargeTicks), 0f, 1f);
            DrawDesperateAzureThroughPierceEruption(sb, e.ExitWorldPos, e.ExitAngle, eruptionProgress, e.Seed, targetTransform);
        }
    }

    private static void DrawDesperateWhiteContrastLaunchRecoil(
        SpriteBatch sb,
        Vector2 worldOrigin,
        float dashAngle,
        float progress,
        float seed)
    {
        float fade = MathF.Pow(1f - progress, 1.25f);
        if (fade <= 0.02f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 screenCenter = worldOrigin - Main.screenPosition;
        float backAngle = dashAngle + MathHelper.Pi;
        float recoilEase = 1f - MathF.Pow(1f - progress, 2.5f);

        Color deepInk = new(6, 18, 56);
        Color royalBlue = new(16, 102, 250);
        Color iceWhite = new(240, 252, 255);

        Texture2D needle = ElongatedNeedleRay;
        Vector2 needleOrig = new(0f, needle.Height * 0.5f);

        // 10 контрастных сапфировых лучей отдачи позади спины игрока (читаются как лезвия на чистом белом!)
        for (int r = 0; r < 10; r++)
        {
            float frac = (r / 9f) * 2f - 1f;
            float hLen = Hash01(seed + r * 17.3f);
            float rayAng = backAngle + frac * 0.56f;
            float len = 340f * (1f - MathF.Abs(frac) * 0.34f) * (0.72f + 0.36f * hLen) * MathHelper.Lerp(0.45f, 1f, recoilEase);
            float thick = MathHelper.Lerp(17f, 6f, MathF.Abs(frac)) * fade;
            Vector2 root = screenCenter + rayAng.ToRotationVector2() * (6f + 68f * recoilEase * (0.5f + 0.5f * hLen));

            sb.Draw(needle, root, null, Surface(deepInk, 0.72f * fade),
                rayAng, needleOrig, new Vector2((len * 1.03f) / needle.Width, (thick * 1.38f) / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, root, null, Surface(royalBlue, 0.90f * fade),
                rayAng, needleOrig, new Vector2(len / needle.Width, thick / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, root, null, Surface(iceWhite, 0.85f * fade),
                rayAng, needleOrig, new Vector2((len * 0.65f) / needle.Width, (thick * 0.30f) / needle.Height), SpriteEffects.None, 0f);
        }

        // 3 мощные молнии, вырывающиеся прямо из спины игрока на белом фоне!
        float boltTick = MathF.Floor(time * 28f);
        for (int b = -1; b <= 1; b++)
        {
            float bLen = MathHelper.Lerp(85f, 340f, recoilEase);
            Vector2 bEnd = screenCenter + (backAngle + b * 0.38f).ToRotationVector2() * bLen;
            DrawUltraHDLightning(
                sb: sb,
                startScreenPos: screenCenter,
                endScreenPos: bEnd,
                seed: boltTick * 4.7f + seed + b * 21.1f,
                thicknessPx: b == 0 ? 5.0f : 3.4f,
                maxDisplacementPx: 28f,
                opacity: 0.96f * fade,
                darkShadowColor: deepInk,
                primaryGlowColor: royalBlue,
                coreColor: iceWhite,
                spawnBranches: true
            );
        }
    }

    private static void DrawDesperateAzurePalmFracture(SpriteBatch sb, Vector2 exitWorld, float angle, int age, float progress)
    {
        Vector2 center = exitWorld - Main.screenPosition;
        Vector2 axis = angle.ToRotationVector2();
        Vector2 normal = new(-axis.Y, axis.X);
        float fade = 1f - progress;
        float open = Math.Clamp(age / 5f, 0f, 1f);

        Color ink = Surface(new Color(8, 22, 62), 0.92f * fade);
        Color azure = Surface(new Color(22, 152, 255), 0.96f * fade);
        Color ice = Surface(new Color(224, 248, 255), 0.96f * fade);

        Texture2D diamond = SoftSharpDiamond;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        for (int i = -2; i <= 2; i++)
        {
            Vector2 root = center + normal * (i * 3.2f);
            Vector2 finger = center + axis * (30f - i * i * 3.5f) + normal * (i * 8.5f);
            Vector2 seg = finger - root;
            float segLen = seg.Length();
            if (segLen > 1f)
            {
                float segRot = seg.ToRotation();
                Vector2 mid = (root + finger) * 0.5f;
                sb.Draw(diamond, mid, null, ink, segRot, diamOrig,
                    new Vector2(segLen / diamond.Width, 6.4f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, mid, null, azure, segRot, diamOrig,
                    new Vector2(segLen / diamond.Width, 4.2f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, mid, null, ice, segRot, diamOrig,
                    new Vector2((segLen * 0.86f) / diamond.Width, 1.9f / diamond.Height), SpriteEffects.None, 0f);
            }

            Vector2 prev = finger;
            for (int j = 1; j <= 6; j++)
            {
                Vector2 next = finger + axis.RotatedBy(i * 0.46f) * (open * j * 22f)
                    + normal * (MathF.Sin(i * 17f + j * 9f) * 11f * open);
                MinaTellStroke(sb, prev, next, 4.4f - j * 0.42f, ink);
                MinaTellStroke(sb, prev, next, 2.8f - j * 0.34f, azure);
                if (j == 3)
                    MinaTellStroke(sb, next, next + (next - prev).RotatedBy(0.8f) * 1.6f, 1.4f, ice);
                prev = next;
            }
        }

        for (int ring = 0; ring < 3; ring++)
        {
            float t = (age - 3f - ring * 3f) / 15f;
            if (t < 0f || t > 1f) continue;
            Vector2 origin = center + axis * (t * 175f);
            Vector2 Point(float a) => origin + (axis * (MathF.Cos(a) * 0.24f) + normal * MathF.Sin(a)) * (12f + 94f * t);
            float rf = 1f - t;
            for (int k = 0; k < 36; k++)
            {
                Vector2 p0 = Point(k * MathHelper.TwoPi / 36f);
                Vector2 p1 = Point((k + 1) * MathHelper.TwoPi / 36f);
                MinaTellStroke(sb, p0, p1, 4.5f * rf, Surface(new Color(8, 24, 68), 0.85f * rf));
                MinaTellStroke(sb, p0, p1, 2.4f * rf, Surface(new Color(52, 206, 255), rf));
            }
        }
    }

    private static void DrawDesperateAzureDashHitRays(SpriteBatch sb, Vector2 center, float angle, int age)
    {
        float t = age / (float)MinaDashHitRayTicks;
        float alpha = 1f - MathHelper.SmoothStep(0f, 1f, t);
        float extent = MathHelper.SmoothStep(0.72f, 1f, Math.Min(age / 4f, 1f));
        Vector2 origin = center - Main.screenPosition;
        Color ink = Surface(new Color(8, 22, 64), alpha * 0.96f);
        Color azure = Surface(new Color(22, 168, 255), alpha * 0.96f);
        Color core = Surface(new Color(236, 250, 255), alpha);
        float root = 24f + 42f * t * t;

        void LightningSegment(Vector2 a, Vector2 b, float width)
        {
            MinaTellStroke(sb, a, b, width + 2.2f, ink);
            MinaTellStroke(sb, a, b, width, azure);
            MinaTellStroke(sb, a, b, width * 0.45f, core);
        }

        ReadOnlySpan<(float Angle, float Length, bool Forked)> rays = stackalloc[]
        {
            (-0.43f, 228f, false), (0.54f, 206f, true), (0.13f, 179f, false),
            (-1.08f, 150f, true), (1.23f, 126f, false), (-1.97f, 92f, false),
            (2.34f, 130f, true), (-2.82f, 118f, false), (2.95f, 81f, false)
        };

        for (int i = 0; i < rays.Length; i++)
        {
            var ray = rays[i];
            Vector2 axis = (angle + ray.Angle).ToRotationVector2();
            Vector2 start = origin + axis * root;
            Vector2 end = origin + axis * (ray.Length * extent + 38f * t);
            if (!ray.Forked)
            {
                DrawBeamSegment(sb, start, end, 4.8f, ink);
                DrawBeamSegment(sb, start, end, 3.1f, azure);
                DrawBeamSegment(sb, start, Vector2.Lerp(start, end, 0.86f), 1.65f, core);
                continue;
            }

            Vector2 normal = new(-axis.Y, axis.X);
            float side = MathF.Sign(ray.Angle);
            Vector2 a = Vector2.Lerp(start, end, 0.33f) + normal * (8f * side);
            Vector2 b = Vector2.Lerp(start, end, 0.55f) - normal * (5f * side);
            Vector2 c = Vector2.Lerp(start, end, 0.78f) + normal * (5f * side);
            LightningSegment(start, a, 2.35f);
            LightningSegment(a, b, 2.0f);
            LightningSegment(b, c, 1.75f);
            LightningSegment(c, end, 1.3f);
            Vector2 fork = a + axis * 19f + normal * (17f * side);
            LightningSegment(a, fork, 1.35f);
            MinaTellStroke(sb, fork, fork + axis * 16f + normal * (9f * side), 1.4f, azure);
        }
    }

    private static void DrawDesperateAzureCompression(SpriteBatch sb, Vector2 exitWorld, float angle, int age, int impactCharge)
    {
        float t = age / (float)Math.Max(1, impactCharge);
        Vector2 p = exitWorld - Main.screenPosition;
        Vector2 axis = angle.ToRotationVector2();
        Vector2 side = new(-axis.Y, axis.X);
        Texture2D ring = SoftShockwaveRing;
        float size = 146f - 118f * t;

        sb.Draw(ring, p, null, Surface(new Color(8, 22, 62), 0.90f), angle, ring.Size() * 0.5f,
            new Vector2(size * 0.31f / ring.Width, (size * 1.04f) / ring.Height), SpriteEffects.None, 0f);
        sb.Draw(ring, p, null, Surface(new Color(32, 186, 255), 0.95f), angle, ring.Size() * 0.5f,
            new Vector2(size * 0.28f / ring.Width, size / ring.Height), SpriteEffects.None, 0f);

        for (int i = -4; i <= 4; i++)
        {
            Vector2 d = axis + side * (i * 0.33f);
            MinaTellStroke(sb, p + d * (size * 0.23f), p + d * (size * 0.46f), 3.4f, Surface(new Color(8, 22, 62), 0.88f));
            MinaTellStroke(sb, p + d * (size * 0.23f), p + d * (size * 0.46f), 1.85f, Surface(new Color(82, 224, 255), 0.96f));
        }

        DrawSharpCrossFlare(
            screenPos: p,
            forwardRotation: angle,
            progress: 0.16f,
            maxLengthPx: 57f + 83f * t,
            maxThicknessPx: 8f + 6f * t,
            darkColor: new Color(6, 16, 48),
            glowColor: new Color(18, 128, 255),
            coreColor: Color.White,
            opacity: 1f,
            crossRatio: 0.45f
        );
    }

    /// <summary>
    /// 1-в-1 зеркало `DrawMinaThroughPierceEruption` в сапфирово-лазурно-белой палитре:
    /// лазеры (GodRayPillar + AlchemicalBeam), 17 языков пламени, CrimsonLightning + 5 гигантских
    /// ветвистых UltraHDLightning из спины, SeraphicRiftSlash, 8 2.5D shockwave-колец и SharpCrossFlare!
    /// </summary>
    private static void DrawDesperateAzureThroughPierceEruption(
        SpriteBatch sb,
        Vector2 exitWorldPos,
        float exitAngle,
        float progress,
        float seed,
        Matrix transformMatrix)
    {
        if (Main.dedServ || progress < 0f || progress >= 1f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Vector2 exitScreen = exitWorldPos - Main.screenPosition;
        Vector2 dir = exitAngle.ToRotationVector2();
        Vector2 perp = new(-dir.Y, dir.X);

        float surgeEase = 1f - MathF.Pow(1f - Math.Clamp(progress / 0.24f, 0f, 1f), 3.2f);
        float dissipate = MathF.Pow(1f - progress, 1.25f);
        if (dissipate <= 0.01f)
            return;

        Color obsidianInk = new(6, 16, 48);
        Color deepSapphire = new(12, 56, 178);
        Color electricAzure = new(20, 148, 255);
        Color brightCyan = new(96, 232, 255);
        Color whiteIce = new(244, 252, 255);

        Vector2 visible = new Vector2(Main.screenWidth, Main.screenHeight) / Main.GameViewMatrix.Zoom;
        float reach = Math.Clamp(visible.Length() * 0.77f, 1040f, 3200f);
        float plumeLength = MathHelper.Lerp(185f, reach, surgeEase);
        float plumeWidth = MathHelper.Lerp(96f, 346f, surgeEase) * (0.55f + 0.45f * dissipate);

        // 1. Пространственный разлом + радиальные лучи + столб лучей (GodRayPillar) + гигантский лазер (AlchemicalBeam)!
        DrawDimensionalTear(
            worldCenter: exitWorldPos,
            rotation: exitAngle + MathHelper.PiOver2,
            lengthPx: MathHelper.Lerp(105f, 345f, surgeEase),
            widthPx: 54f * dissipate,
            openProgress: dissipate,
            seed: seed,
            abyssColor: obsidianInk,
            nebulaColor: deepSapphire,
            rimColor: electricAzure,
            intensity: 1.50f * dissipate,
            transformMatrix: transformMatrix
        );

        DrawSapphireRays(
            sb, exitScreen + dir * (plumeLength * 0.29f),
            diameterPx: plumeLength * 0.54f,
            rotation: exitAngle + progress * 1.8f,
            outerColor: obsidianInk,
            innerColor: electricAzure,
            coreColor: whiteIce,
            intensity: 1.55f * dissipate,
            rayDensity: 1.75f,
            coreRadius: 0.14f,
            transformMatrix: transformMatrix
        );

        DrawGodRayPillar(
            worldBasePos: exitWorldPos,
            heightPx: plumeLength,
            baseWidthPx: plumeWidth * 0.82f,
            directionAngle: exitAngle,
            spreadAngle: 0.50f,
            rayDensity: 18f,
            darkColor: obsidianInk,
            primaryColor: electricAzure,
            coreColor: brightCyan,
            intensity: 1.60f * dissipate,
            transformMatrix: transformMatrix
        );

        DrawAlchemicalBeam(
            sb: sb,
            startWorld: exitWorldPos,
            directionAngle: exitAngle,
            lengthPx: plumeLength * 0.86f,
            widthPx: MathHelper.Lerp(115f, 22f, progress) * dissipate,
            time: time,
            seed: seed * 1.7f,
            darkColor: obsidianInk,
            primaryColor: electricAzure,
            coreColor: whiteIce,
            opacity: 0.96f * dissipate,
            scrollSpeed: 14.0f,
            drawNozzleBloom: true,
            transformMatrix: transformMatrix
        );

        // 2. 17 острых сапфирово-лазурных лезвий-языков пламени (с тёмно-сапфировой подложкой для белого фона!)
        Texture2D needle = ElongatedNeedleRay;
        Texture2D bloom = SoftBloomCircle;
        Vector2 needleOrig = new(0f, needle.Height * 0.5f);
        const int tongueCount = 17;

        for (int i = 0; i < tongueCount; i++)
        {
            float frac = (i / (float)(tongueCount - 1)) * 2f - 1f;
            float spreadAng = exitAngle + frac * 0.56f + MathF.Sin(seed + i * 3.7f) * 0.08f;
            float lenMul = (1f - MathF.Abs(frac) * 0.34f) * (0.78f + 0.22f * Hash01(seed + i * 11.3f));
            float travelDrift = progress * (95f + (i % 3) * 38f);
            float tLen = plumeLength * 0.94f * lenMul * (1f - progress * 0.25f);
            float tThick = MathHelper.Lerp(51f, 15f, MathF.Abs(frac)) * dissipate;

            Vector2 tongueStart = exitScreen + spreadAng.ToRotationVector2() * travelDrift;
            sb.Draw(needle, tongueStart, null, Surface(obsidianInk, 0.78f * dissipate),
                spreadAng, needleOrig, new Vector2((tLen * 1.04f) / needle.Width, (tThick * 1.48f) / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, tongueStart, null, Surface(i % 2 == 0 ? deepSapphire : electricAzure, 0.94f * dissipate),
                spreadAng, needleOrig, new Vector2(tLen / needle.Width, tThick / needle.Height), SpriteEffects.None, 0f);
            sb.Draw(needle, tongueStart, null, Surface(i % 2 == 0 ? brightCyan : whiteIce, 0.88f * dissipate),
                spreadAng, needleOrig, new Vector2((tLen * 0.65f) / needle.Width, (tThick * 0.36f) / needle.Height), SpriteEffects.None, 0f);
        }

        // 3. Главный разряд `DrawCrimsonLightning` (в ледяном циане) + 5 гигантских ветвистых `DrawUltraHDLightning`!
        Vector2 endCenterWorld = exitWorldPos + dir * (plumeLength * 0.95f);
        DrawCrimsonLightning(
            startWorldPos: exitWorldPos,
            endWorldPos: endCenterWorld,
            progress: progress,
            seed: seed + 4.1f,
            intensity: 1.65f * dissipate,
            blackMode: false,
            tint: brightCyan,
            transformMatrix: transformMatrix
        );

        float lightningSnap = MathF.Floor(time * 26f);
        for (int b = -2; b <= 2; b++)
        {
            float bAng = exitAngle + b * 0.275f + MathF.Sin(lightningSnap + b * 5.3f + seed) * 0.09f;
            float bLen = plumeLength * (b == 0 ? 1.08f : 0.85f) * (0.75f + 0.25f * surgeEase);
            Vector2 bEndScreen = exitScreen + bAng.ToRotationVector2() * bLen;

            DrawUltraHDLightning(
                sb: sb,
                startScreenPos: exitScreen + perp * (b * 6f),
                endScreenPos: bEndScreen,
                seed: lightningSnap * 4.3f + seed + b * 19.1f,
                thicknessPx: b == 0 ? 7.8f : 4.2f,
                maxDisplacementPx: 48f,
                opacity: 0.96f * dissipate,
                darkShadowColor: obsidianInk,
                primaryGlowColor: b == 0 ? electricAzure : brightCyan,
                coreColor: whiteIce,
                spawnBranches: true
            );
        }

        // 4. Серафический срез разлома
        DrawSeraphicRiftSlash(
            screenCenter: exitScreen + dir * (plumeLength * 0.46f),
            rotation: exitAngle,
            progress: progress,
            lengthPx: plumeLength * 0.86f,
            thicknessPx: 138f * dissipate,
            darkColor: obsidianInk,
            primaryColor: electricAzure,
            secondaryColor: brightCyan,
            coreColor: whiteIce,
            intensity: 1.40f * dissipate
        );

        // 5. 2 ближних компрессионных фронта + 6 разгоняющихся 2.5D shockwave-колец (контрастные Surface-кольца!)
        Texture2D shock = SoftShockwaveRing;
        Vector2 shockOrig = shock.Size() * 0.5f;
        for (int k = 0; k < 2; k++)
        {
            float t = (progress - k * 0.075f) / 0.44f;
            if (t < 0f || t >= 1f) continue;
            float travel = 1f - MathF.Pow(1f - t, 2.1f);
            float diameter = 60f + travel * (k == 0 ? 314f : 226f);
            Vector2 pos = exitScreen + dir * (16f + (k == 0 ? 244f : 152f) * travel);
            Vector2 size = new(diameter * (0.24f + 0.12f * t) / shock.Width, diameter / shock.Height);
            float alpha = Math.Clamp((1f - t) * (1f - t) * 1.4f, 0f, 1f);
            sb.Draw(shock, pos, null, Surface(obsidianInk, alpha * 0.90f), exitAngle, shockOrig, size * 1.12f, SpriteEffects.None, 0f);
            sb.Draw(shock, pos, null, Surface(electricAzure, alpha), exitAngle, shockOrig, size, SpriteEffects.None, 0f);
            sb.Draw(shock, pos, null, Surface(whiteIce, alpha * 0.90f), exitAngle, shockOrig, size * 0.92f, SpriteEffects.None, 0f);
        }
        for (int s = 0; s < 6; s++)
        {
            float local = (progress - 0.049f * s) / (0.52f + 0.024f * s);
            if (local < 0f || local >= 1f) continue;
            float front = 1f - MathF.Pow(1f - local, 2.6f);
            float swTravel = 18f + front * reach * (0.87f - 0.086f * s);
            float swDiam = 52f + front * (740f - 54f * s);
            float ringFade = (1f - local) * (1f - local);
            Vector2 swPos = exitScreen + dir * swTravel;
            Vector2 scale25D = new((swDiam * 0.36f) / shock.Width, swDiam / shock.Height);

            sb.Draw(shock, swPos, null, Surface(obsidianInk, 0.78f * ringFade), exitAngle, shockOrig, scale25D * 1.08f, SpriteEffects.None, 0f);
            sb.Draw(shock, swPos, null, Surface(s == 0 ? deepSapphire : electricAzure, 0.96f * ringFade), exitAngle, shockOrig, scale25D, SpriteEffects.None, 0f);
            sb.Draw(shock, swPos, null, Surface(brightCyan, 0.84f * ringFade), exitAngle, shockOrig, scale25D * 0.92f, SpriteEffects.None, 0f);
        }

        // 6. Ядро вспышки + острый крест в точке пробития!
        sb.Draw(bloom, exitScreen, null, Surface(electricAzure, 0.65f * dissipate),
            0f, bloom.Size() * 0.5f, MathHelper.Lerp(110f, 285f, surgeEase) / bloom.Width, SpriteEffects.None, 0f);

        DrawSharpCrossFlare(
            screenPos: exitScreen,
            forwardRotation: exitAngle,
            progress: progress,
            maxLengthPx: 340f,
            maxThicknessPx: 28f,
            darkColor: obsidianInk,
            glowColor: electricAzure,
            coreColor: whiteIce,
            opacity: 1f,
            crossRatio: 0.65f
        );
    }

    // =========================================================================
    // 4. ПЕРЕДНИЙ ПЛАН АКТА 1 (КОМПАС + РОСЧЕРКИ РЫВКОВ ИГРОКА + СЧЁТЧИК 0/5)
    // =========================================================================
    public static void DrawPhase3DesperateAct1Foreground(
        SpriteBatch sb,
        float opacity,
        in DesperateAct1CompassSnapshot compass,
        ReadOnlySpan<DesperatePlayerSlashSnapshot> playerSlashes,
        ReadOnlySpan<string> sectorLabels,
        int canvasWidth,
        int canvasHeight)
    {
        if (Main.dedServ || opacity <= 0.01f || canvasWidth <= 0 || canvasHeight <= 0)
            return;

        float op = Math.Clamp(opacity, 0f, 1f);
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 canvasSize = new(canvasWidth, canvasHeight);
        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Vector2 pad = (canvasSize - screenSize) * 0.5f;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;

        // 1. Аккуратная сапфировая рамка границ 80%-экрана (чтобы игрок и Мина чувствовали простор арены)
        DrawDesperateArenaBarrier(sb, in compass, view, pad, op);

        // 2. 8-секторный сапфировый компас, живьём отслеживающий сектор убегающей Мины!
        if (compass.Visible && compass.Alpha > 0.01f)
            DrawDesperateSapphireSectorCompass(sb, in compass, sectorLabels, view, pad, op * compass.Alpha, time);

        // 3. Росчерки и молнии вдоль самих рывков игрока (и при попадании, и при промахе!)
        if (playerSlashes.Length > 0)
            DrawDesperatePlayerAzureSlashes(sb, playerSlashes, view, pad, op, time);

        // 4. Счётчик `N / 5` над головой игрока
        if (compass.HitsTarget > 0)
            DrawDesperateAct1Counter(sb, in compass, view, pad, op);
    }

    private static void DrawDesperateArenaBarrier(
        SpriteBatch sb,
        in DesperateAct1CompassSnapshot c,
        Matrix view,
        Vector2 pad,
        float opacity)
    {
        if (c.HalfWidthWorld <= 10f || c.HalfHeightWorld <= 10f)
            return;

        Vector2 tl = Vector2.Transform(c.ArenaCenterWorld + new Vector2(-c.HalfWidthWorld, -c.HalfHeightWorld) - Main.screenPosition, view) + pad;
        Vector2 tr = Vector2.Transform(c.ArenaCenterWorld + new Vector2(c.HalfWidthWorld, -c.HalfHeightWorld) - Main.screenPosition, view) + pad;
        Vector2 br = Vector2.Transform(c.ArenaCenterWorld + new Vector2(c.HalfWidthWorld, c.HalfHeightWorld) - Main.screenPosition, view) + pad;
        Vector2 bl = Vector2.Transform(c.ArenaCenterWorld + new Vector2(-c.HalfWidthWorld, c.HalfHeightWorld) - Main.screenPosition, view) + pad;

        Color borderCol = Surface(new Color(14, 78, 212), 0.34f * opacity);
        MinaTellStroke(sb, tl, tr, 2.5f, borderCol);
        MinaTellStroke(sb, tr, br, 2.5f, borderCol);
        MinaTellStroke(sb, br, bl, 2.5f, borderCol);
        MinaTellStroke(sb, bl, tl, 2.5f, borderCol);
    }

    private static void DrawDesperateSapphireSectorCompass(
        SpriteBatch sb,
        in DesperateAct1CompassSnapshot c,
        ReadOnlySpan<string> labels,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        Vector2 center = Vector2.Transform(c.PlayerWorld - Main.screenPosition, view) + pad;
        float ready = Math.Clamp(c.DashReady01, 0f, 1f);
        float pulse = 0.86f + 0.14f * MathF.Sin(time * 12f);

        Texture2D rayTex = ElongatedNeedleRay;
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 rayOrig = new(0f, rayTex.Height * 0.5f);
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color deepNavy = new(8, 22, 58);
        Color royalSapphire = new(16, 86, 232);
        Color vividAzure = new(24, 174, 255);
        Color iceCore = new(236, 250, 255);
        Color idleSlate = new(36, 62, 108);
        Color heldCyan = new(10, 148, 255);

        const float innerRadius = 36f;
        const float idleLineLen = 340f;
        const float activeLineLen = 490f;
        const float halfSector = MathHelper.Pi / 8f;

        // 1. Живая сапфировая подсветка сектора, где сейчас находится убегающая Мина!
        if ((uint)c.TargetSector < 8)
        {
            float midAngle = -MathHelper.PiOver2 + c.TargetSector * MathHelper.PiOver4;
            Vector2 midDir = midAngle.ToRotationVector2();

            sb.Draw(bloom, center + midDir * 118f, null,
                Surface(vividAzure, 0.28f * pulse * opacity),
                midAngle, bloomOrig, new Vector2(240f / bloom.Width, 148f / bloom.Height),
                SpriteEffects.None, 0f);

            const int rayCount = 11;
            for (int r = 0; r < rayCount; r++)
            {
                float frac = (r / (float)(rayCount - 1)) * 2f - 1f;
                float flutter = MathF.Sin(time * (8.5f + (r % 3) * 2.4f) + r * 1.9f);
                float a = midAngle + frac * (halfSector * 0.88f) + flutter * 0.015f;
                Vector2 rDir = a.ToRotationVector2();

                float edgeTaper = 1f - 0.28f * MathF.Abs(frac);
                float waveLen = 0.78f + 0.22f * MathF.Sin(time * (11f + (r % 4) * 2f) + r * 2.1f);
                float rLen = 210f * edgeTaper * waveLen;
                float rWidth = 14f * edgeTaper;
                float rAlpha = 0.42f * edgeTaper * pulse * opacity;

                Vector2 rStart = center + rDir * (innerRadius + 4f);
                sb.Draw(ribbon, rStart, null, Surface(royalSapphire, rAlpha * 0.82f),
                    a, ribOrig, new Vector2(rLen / ribbon.Width, (rWidth * 1.4f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(rayTex, rStart, null, Surface(vividAzure, rAlpha * 0.92f),
                    a, rayOrig, new Vector2((rLen * 0.86f) / rayTex.Width, (rWidth * 0.54f) / rayTex.Height), SpriteEffects.None, 0f);
            }

            for (int k = 0; k < 3; k++)
            {
                float u = (time * 2.4f + k / 3f) % 1f;
                float chevDist = MathHelper.Lerp(innerRadius + 26f, 320f, u);
                float chevFade = MathF.Sin(u * MathHelper.Pi) * 0.72f * opacity;
                Vector2 chevTip = center + midDir * chevDist;
                DrawDesperateSapphireChevron(sb, chevTip, midDir, 14f, chevFade, deepNavy, vividAzure);
            }
        }

        // 2. Разделители остальных секторов
        int activeEdgeA = (uint)c.TargetSector < 8 ? c.TargetSector : -1;
        int activeEdgeB = (uint)c.TargetSector < 8 ? ((c.TargetSector + 1) & 7) : -1;

        for (int e = 0; e < 8; e++)
        {
            if (e == activeEdgeA || e == activeEdgeB) continue;
            float edgeAngle = -MathHelper.PiOver2 - halfSector + e * MathHelper.PiOver4;
            Vector2 dir = edgeAngle.ToRotationVector2();
            Vector2 start = center + dir * innerRadius;
            MinaTellStroke(sb, start, start + dir * idleLineLen, 1.6f, Surface(idleSlate, 0.24f * opacity));
        }

        // 3. Яркие сапфировые рельсы живого сектора Мины
        if ((uint)c.TargetSector < 8)
        {
            float midAngle = -MathHelper.PiOver2 + c.TargetSector * MathHelper.PiOver4;
            float lineW = 6.2f * pulse;
            float a = Math.Clamp(0.92f * opacity, 0f, 1f);

            for (int side = -1; side <= 1; side += 2)
            {
                float edgeAngle = midAngle + side * halfSector;
                Vector2 dir = edgeAngle.ToRotationVector2();
                Vector2 start = center + dir * innerRadius;

                sb.Draw(ribbon, start, null, Surface(vividAzure, 0.44f * a),
                    edgeAngle, ribOrig, new Vector2(activeLineLen / ribbon.Width, (lineW * 2.8f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(rayTex, start, null, Surface(deepNavy, 0.86f * a),
                    edgeAngle, rayOrig, new Vector2(activeLineLen / rayTex.Width, (lineW * 1.48f) / rayTex.Height), SpriteEffects.None, 0f);
                sb.Draw(rayTex, start, null, Surface(royalSapphire, 0.96f * a),
                    edgeAngle, rayOrig, new Vector2(activeLineLen / rayTex.Width, lineW / rayTex.Height), SpriteEffects.None, 0f);
                sb.Draw(rayTex, start, null, Surface(iceCore, 0.94f * a),
                    edgeAngle, rayOrig, new Vector2((activeLineLen * 0.84f) / rayTex.Width, (lineW * 0.34f) / rayTex.Height), SpriteEffects.None, 0f);
            }
        }

        // 4. Внутреннее кольцо + круговой индикатор готовности рывка (мгновенно заполняется за ~0.18 с!)
        float ringDiam = innerRadius * 2f / 0.84f;
        sb.Draw(shock, center, null, Surface(deepNavy, 0.56f * opacity),
            0f, shock.Size() * 0.5f, (ringDiam * 1.03f) / shock.Width, SpriteEffects.None, 0f);

        if (ready > 0.02f)
        {
            const float timerRadius = innerRadius + 9f;
            const int totalSegs = 36;
            int litSegs = Math.Max(1, (int)MathF.Ceiling(totalSegs * ready));
            Color col = ready >= 0.99f ? vividAzure : royalSapphire;
            float startA = -MathHelper.PiOver2;
            Vector2 prev = center + startA.ToRotationVector2() * timerRadius;
            for (int s = 1; s <= litSegs; s++)
            {
                float a = startA + (s / (float)totalSegs) * MathHelper.TwoPi;
                Vector2 cur = center + a.ToRotationVector2() * timerRadius;
                MinaTellStroke(sb, prev, cur, 4.4f, Surface(deepNavy, 0.72f * opacity));
                MinaTellStroke(sb, prev, cur, 2.2f, Surface(col, 0.96f * opacity));
                prev = cur;
            }
        }

        // 5. Индикатор текущего зажатого WASD игрока на кольце
        if ((uint)c.PlayerHeldSector < 8)
        {
            bool matched = c.PlayerHeldSector == c.TargetSector;
            float heldMid = -MathHelper.PiOver2 + c.PlayerHeldSector * MathHelper.PiOver4;
            Vector2 pinPos = center + heldMid.ToRotationVector2() * (innerRadius + 2f);
            sb.Draw(diamond, pinPos, null, Surface(deepNavy, 0.96f * opacity),
                heldMid, diamOrig, new Vector2((matched ? 24f : 16f) / diamond.Width, (matched ? 11f : 7.5f) / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, pinPos, null, Surface(matched ? new Color(76, 232, 255) : vividAzure, 0.98f * opacity),
                heldMid, diamOrig, new Vector2((matched ? 18f : 11f) / diamond.Width, (matched ? 6.5f : 4.2f) / diamond.Height), SpriteEffects.None, 0f);
        }

        // 6. Чёткие подписи 8 направлений (`W + DASH`, `W+D + DASH`, ...)
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        int labelCount = Math.Min(8, labels.Length);
        for (int i = 0; i < labelCount; i++)
        {
            string text = labels[i];
            bool isActive = i == c.TargetSector;
            bool isHeld = i == c.PlayerHeldSector;
            bool isDiagonal = (i & 1) == 1;

            float midAngle = -MathHelper.PiOver2 + i * MathHelper.PiOver4;
            float dist = isDiagonal ? 174f : 154f;
            Vector2 pos = center + midAngle.ToRotationVector2() * dist;

            Vector2 textSize = font.MeasureString(text);
            Vector2 textOrigin = textSize * 0.5f;
            float scale = isActive ? 1.02f : (isHeld ? 0.84f : 0.72f);

            if (isActive)
            {
                sb.Draw(bloom, pos, null, Surface(deepNavy, 0.78f * opacity),
                    0f, bloomOrig, new Vector2((textSize.X * scale + 44f) / bloom.Width, (textSize.Y * scale + 22f) / bloom.Height),
                    SpriteEffects.None, 0f);

                Color fg = Color.Lerp(isHeld ? new Color(118, 244, 255) : Color.White, Color.White, 0.45f) * opacity;
                Color outCol = deepNavy * (0.98f * opacity);
                sb.DrawString(font, text, pos + new Vector2(-1.8f, 0f), outCol, 0f, textOrigin, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, text, pos + new Vector2(1.8f, 0f), outCol, 0f, textOrigin, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, text, pos + new Vector2(0f, -1.8f), outCol, 0f, textOrigin, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, text, pos + new Vector2(0f, 1.8f), outCol, 0f, textOrigin, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, text, pos, fg, 0f, textOrigin, scale, SpriteEffects.None, 0f);
            }
            else
            {
                Color fg = (isHeld ? heldCyan : idleSlate) * ((isHeld ? 0.86f : 0.42f) * opacity);
                sb.DrawString(font, text, pos, fg, 0f, textOrigin, scale, SpriteEffects.None, 0f);
            }
        }
    }

    private static void DrawDesperateSapphireChevron(
        SpriteBatch sb,
        Vector2 tip,
        Vector2 direction,
        float length,
        float alpha,
        Color outlineCol,
        Color fillCol)
    {
        for (int i = -1; i <= 1; i += 2)
        {
            Vector2 tail = tip - direction.RotatedBy(0.56f * i) * length;
            MinaTellStroke(sb, tail, tip, 5.2f, Surface(outlineCol, 0.92f * alpha));
            MinaTellStroke(sb, tail, tip, 2.2f, Surface(fillCol, alpha));
        }
    }

    private static void DrawDesperatePlayerAzureSlashes(
        SpriteBatch sb,
        ReadOnlySpan<DesperatePlayerSlashSnapshot> slashes,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D ray = ElongatedNeedleRay;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 rayOrig = new(0f, ray.Height * 0.5f);

        Color deepNavy = new(8, 24, 66);
        Color royalSapphire = new(16, 94, 244);
        Color electricAzure = new(44, 198, 255);
        Color whiteCore = Color.White;

        for (int i = 0; i < slashes.Length; i++)
        {
            ref readonly DesperatePlayerSlashSnapshot s = ref slashes[i];
            float p = Math.Clamp(s.Age01, 0f, 1f);
            if (p >= 0.995f)
                continue;

            float fade = MathF.Pow(1f - p, 1.38f) * opacity;
            if (fade <= 0.015f)
                continue;

            Vector2 pA = Vector2.Transform(s.StartWorld - Main.screenPosition, view) + pad;
            Vector2 pB = Vector2.Transform(s.EndWorld - Main.screenPosition, view) + pad;
            Vector2 delta = pB - pA;
            float len = delta.Length();

            if (len > 8f && len < 3600f)
            {
                float rot = delta.ToRotation();
                float w = MathHelper.Lerp(s.ConnectedHit ? 32f : 24f, 5f, p);

                sb.Draw(ribbon, pA, null, Surface(deepNavy, 0.78f * fade),
                    rot, ribOrig, new Vector2(len / ribbon.Width, (w * 2.0f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, pA, null, Surface(royalSapphire, 0.90f * fade),
                    rot, ribOrig, new Vector2(len / ribbon.Width, (w * 1.22f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, pA, null, Surface(electricAzure, 0.96f * fade),
                    rot, rayOrig, new Vector2(len / ray.Width, (w * 0.62f) / ray.Height), SpriteEffects.None, 0f);
                sb.Draw(ray, pA, null, Surface(whiteCore, 0.98f * fade),
                    rot, rayOrig, new Vector2((len * 0.94f) / ray.Width, (w * 0.26f) / ray.Height), SpriteEffects.None, 0f);

                if (p < 0.70f)
                {
                    DrawUltraHDLightning(
                        sb: sb,
                        startScreenPos: pA,
                        endScreenPos: pB,
                        seed: MathF.Floor(time * 32f) * 3.7f + i * 19.3f,
                        thicknessPx: MathHelper.Lerp(s.ConnectedHit ? 4.0f : 3.0f, 1.3f, p / 0.70f),
                        maxDisplacementPx: MathHelper.Lerp(24f, 10f, p / 0.70f),
                        opacity: fade * 0.94f,
                        darkShadowColor: deepNavy,
                        primaryGlowColor: electricAzure,
                        coreColor: whiteCore,
                        spawnBranches: s.ConnectedHit || p < 0.35f
                    );
                }
            }
        }
    }

    private static void DrawDesperateAct1Counter(
        SpriteBatch sb,
        in DesperateAct1CompassSnapshot c,
        Matrix view,
        Vector2 pad,
        float opacity)
    {
        Vector2 pSc = Vector2.Transform(c.PlayerWorld - Main.screenPosition, view) + pad;
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color deepNavy = new(8, 22, 58);
        Color royalSapphire = new(16, 94, 244);
        Color vividAzure = new(32, 186, 255);

        string text = $"{c.HitsCompleted} / {c.HitsTarget}";
        Vector2 sz = font.MeasureString(text);
        float pop = Math.Clamp(c.HitPop01, 0f, 1f);
        float scale = 1.10f + 0.36f * pop;
        Vector2 pos = pSc + new Vector2(0f, -66f - pop * 8f);
        Vector2 orig = sz * 0.5f;

        Color fill = Color.Lerp(royalSapphire, vividAzure, pop * 0.75f) * opacity;
        Color outline = deepNavy * (0.98f * opacity);

        sb.DrawString(font, text, pos + new Vector2(-1.8f, 0f), outline, 0f, orig, scale, SpriteEffects.None, 0f);
        sb.DrawString(font, text, pos + new Vector2(1.8f, 0f), outline, 0f, orig, scale, SpriteEffects.None, 0f);
        sb.DrawString(font, text, pos + new Vector2(0f, -1.8f), outline, 0f, orig, scale, SpriteEffects.None, 0f);
        sb.DrawString(font, text, pos + new Vector2(0f, 1.8f), outline, 0f, orig, scale, SpriteEffects.None, 0f);
        sb.DrawString(font, text, pos, fill, 0f, orig, scale, SpriteEffects.None, 0f);

        int total = c.HitsTarget;
        const float spacing = 16f;
        float startX = pos.X - ((total - 1) * spacing * 0.5f);
        float pipY = pos.Y + 18f;
        for (int i = 0; i < total; i++)
        {
            bool filled = i < c.HitsCompleted;
            Vector2 pipPos = new(startX + i * spacing, pipY);
            float pSz = filled ? 15f : 9f;
            sb.Draw(diamond, pipPos, null, Surface(deepNavy, (filled ? 0.96f : 0.42f) * opacity),
                0f, diamOrig, new Vector2(pSz / diamond.Width, (pSz * 0.48f) / diamond.Height), SpriteEffects.None, 0f);
            if (filled)
            {
                sb.Draw(diamond, pipPos, null, Surface(vividAzure, 0.98f * opacity),
                    0f, diamOrig, new Vector2((pSz * 0.72f) / diamond.Width, (pSz * 0.28f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }

    // =========================================================================
    // 5. ЭТАП 2 — АКТ 2 (ВСПЫШКИ ЧЁРНЫХ ГЛАЗ -> КОСМОС ГАРГАНТЮА -> БЕЛЫЙ ГЛИТЧ-ПОРТАЛ)
    //    И АКТ 3 ЧАСТЬ 1 (3D-ЧЕРВОТОЧИНА ИЗ ЧЁРНЫХ ГЛАЗ -> ЧЁРНЫЙ ГЛИТЧ-ПОРТАЛ)
    // =========================================================================
    public readonly record struct DesperateStarTrailPoint(
        Vector2 NormPos,   // -1..1 от центра экрана
        float DepthZ       // Z-глубина (0.2 = близко к камере, 6.0 = далеко в глубине)
    );

    public readonly record struct DesperateAct2CosmicSnapshot(
        float FlightTime,           // Время полёта в секундах (движет 3D-созвездия, звёзды и космические объекты по Z!)
        float GargantuaApproach01,  // 0..1 приближение к Гаргантюа
        bool MinaVisible,
        Vector2 MinaNormPos,
        float MinaDepthZ,
        float MinaVanishFlash01,    // 1..0 алая вспышка исчезновения Мины!
        Vector2 PlayerNormPos,
        float PlayerDepthZ,
        bool WhitePortalActive,
        float WhitePortalProgress01 // 0..1 приближение белого глитч-прямоугольника к игроку!
    );

    public readonly record struct DesperateWormholeSnapshot(
        float TunnelTime,           // Время полёта сквозь 3D-трубу чёрных глаз (0..3+ сек)
        Vector2 PlayerNormPos,
        float PlayerDepthZ,
        bool BlackPortalActive,
        float BlackPortalProgress01 // 0..1 приближение чёрного глитч-прямоугольника!
    );

    /// <summary>
    /// Резкие вспышки множества чёрных глаз на кристально-белом фоне перед уходом в космос Акта 2.
    /// </summary>
    public static void DrawDesperateWhiteEyeFlashOverlay(
        SpriteBatch sb,
        float flashAlpha,
        int flashSeed,
        Vector2 focusNorm,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || flashAlpha <= 0.01f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        float a = Math.Clamp(flashAlpha, 0f, 1f);
        Vector2 vpCenter = new(viewportWidth * 0.5f, viewportHeight * 0.5f);
        Vector2 focusPx = vpCenter + new Vector2(focusNorm.X * vpCenter.X, focusNorm.Y * vpCenter.Y);

        const int eyeCount = 34;
        for (int i = 0; i < eyeCount; i++)
        {
            float hx = Hash01(i * 19.31f + flashSeed * 43.7f) * 2f - 1f;
            float hy = Hash01(i * 31.17f + flashSeed * 17.9f) * 2f - 1f;
            // Оставляем центр чуть свободнее, концентрируя глаза по всему полю зрения
            Vector2 pos = vpCenter + new Vector2(hx * vpCenter.X * 0.94f, hy * vpCenter.Y * 0.92f);
            float scale = MathHelper.Lerp(0.55f, 1.55f, Hash01(i * 7.13f + flashSeed * 11.1f));
            float tilt = (Hash01(i * 53.1f + flashSeed * 5.3f) - 0.5f) * 0.38f;
            DrawStarkBlackEye(sb, pos, scale, tilt, focusPx, a * 0.96f);
        }
    }

    /// <summary>
    /// Процедурный стилизованный чёрный глаз (миндалевидный контур, чёрная склера, белое кольцо радужки
    /// и живой чёрный зрачок, следящий за игроком!). Отлично читается на кристально-белом фоне.
    /// </summary>
    private static void DrawStarkBlackEye(
        SpriteBatch sb,
        Vector2 center,
        float scale,
        float tiltRad,
        Vector2 lookTargetScreen,
        float alpha)
    {
        if (alpha <= 0.015f || scale <= 0.05f)
            return;

        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D shock = SoftShockwaveRing;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;

        Color ink = new(6, 6, 10);
        Color pureWhite = Color.White;

        float eyeW = 76f * scale;
        float eyeH = 34f * scale;

        // 1. Внешний миндалевидный силуэт глаза (угольно-чёрный)
        sb.Draw(diamond, center, null, Surface(ink, 0.98f * alpha),
            tiltRad, diamOrig, new Vector2((eyeW * 1.18f) / diamond.Width, (eyeH * 1.24f) / diamond.Height), SpriteEffects.None, 0f);

        // 2. Внутренний белый белок глаза (высокий контраст!)
        sb.Draw(diamond, center, null, Surface(pureWhite, 0.96f * alpha),
            tiltRad, diamOrig, new Vector2((eyeW * 0.88f) / diamond.Width, (eyeH * 0.78f) / diamond.Height), SpriteEffects.None, 0f);

        // 3. Зрачок, смещённый в сторону игрока
        Vector2 toTarget = lookTargetScreen - center;
        float dist = toTarget.Length();
        Vector2 lookOffset = dist > 4f ? (toTarget / dist) * Math.Min(eyeW * 0.14f, dist * 0.04f) : Vector2.Zero;
        Vector2 pupilPos = center + lookOffset;

        float irisD = 26f * scale;
        sb.Draw(bloom, pupilPos, null, Surface(ink, 0.99f * alpha),
            0f, bloomOrig, irisD / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, pupilPos, null, Surface(pureWhite, 0.72f * alpha),
            0f, shockOrig, (irisD * 0.72f) / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, pupilPos, null, Surface(ink, 0.99f * alpha),
            0f, bloomOrig, (irisD * 0.52f) / bloom.Width, SpriteEffects.None, 0f);

        // Маленький острый блик на зрачке
        sb.Draw(bloom, pupilPos + new Vector2(-irisD * 0.14f, -irisD * 0.14f), null, Surface(pureWhite, 0.92f * alpha),
            0f, bloomOrig, (irisD * 0.18f) / bloom.Width, SpriteEffects.None, 0f);
    }

    /// <summary>
    /// Космическая сцена Акта 2: глубокая туманность, Гаргантюа впереди по Z, стремительный полёт
    /// мимо 3D-созвездий и космических объектов, алая звезда Мины и синяя звезда игрока с длинными
    /// хвостами, алая вспышка исчезновения Мины и белый глитч-прямоугольник портала!
    /// </summary>
    public static void DrawDesperateCosmicChaseScene(
        SpriteBatch sb,
        float opacity,
        in DesperateAct2CosmicSnapshot snap,
        ReadOnlySpan<DesperateStarTrailPoint> minaTrail,
        ReadOnlySpan<DesperateStarTrailPoint> playerTrail,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || opacity <= 0.01f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        float op = Math.Clamp(opacity, 0f, 1f);
        float time = snap.FlightTime;
        Vector2 vpSize = new(viewportWidth, viewportHeight);
        Vector2 vpCenter = vpSize * 0.5f;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        // 1. Глубокий космический фон + многослойная туманность (индиго / фиолет / алый отсвет Гаргантюа)
        sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), new Color(4, 3, 12) * op);

        float maxDim = Math.Max(viewportWidth, viewportHeight);
        sb.Draw(bloom, vpCenter + new Vector2(-vpCenter.X * 0.32f, -vpCenter.Y * 0.22f), null,
            Emission(new Color(44, 18, 96), 0.52f * op), 0f, bloomOrig, (maxDim * 0.95f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, vpCenter + new Vector2(vpCenter.X * 0.34f, vpCenter.Y * 0.26f), null,
            Emission(new Color(92, 16, 58), 0.44f * op), 0f, bloomOrig, (maxDim * 0.85f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, vpCenter + new Vector2(0f, -vpCenter.Y * 0.08f), null,
            Emission(new Color(18, 42, 118), 0.36f * op), 0f, bloomOrig, (maxDim * 0.78f) / bloom.Width, SpriteEffects.None, 0f);

        // 2. Далёкая Гаргантюа в центре перспективы (растёт по мере приближения!)
        float gProg = Math.Clamp(snap.GargantuaApproach01, 0f, 1f);
        float gRadius = MathHelper.Lerp(62f, Math.Min(viewportWidth, viewportHeight) * 0.34f, gProg * gProg);
        Vector2 gCenter = vpCenter + new Vector2(0f, -viewportHeight * 0.04f);

        // Внешнее релятивистское свечение + наклонный аккреционный диск + чёрный горизонт событий
        sb.Draw(bloom, gCenter, null, Emission(new Color(255, 86, 42), (0.34f + 0.32f * gProg) * op),
            0f, bloomOrig, (gRadius * 5.2f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(bloom, gCenter, null, Emission(new Color(255, 198, 112), (0.48f + 0.28f * gProg) * op),
            -0.22f, bloomOrig, new Vector2((gRadius * 5.8f) / bloom.Width, (gRadius * 1.12f) / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(shock, gCenter, null, Emission(new Color(255, 146, 68), 0.86f * op),
            -0.22f, shockOrig, new Vector2((gRadius * 4.4f) / shock.Width, (gRadius * 0.92f) / shock.Height), SpriteEffects.None, 0f);
        sb.Draw(shock, gCenter, null, Emission(new Color(255, 236, 186), 0.94f * op),
            time * 0.6f, shockOrig, (gRadius * 2.18f) / shock.Width, SpriteEffects.None, 0f);
        // Чёрная дыра (горизонт событий)
        sb.Draw(bloom, gCenter, null, Surface(Color.Black, 0.99f * op),
            0f, bloomOrig, (gRadius * 2.02f) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, gCenter, null, Emission(new Color(255, 224, 156), 0.95f * op),
            -0.22f, shockOrig, new Vector2((gRadius * 3.8f) / shock.Width, (gRadius * 0.64f) / shock.Height), SpriteEffects.None, 0f);

        // 3. Звёздный варп-поток (скоростные звёзды проносятся по Z мимо камеры!)
        const int warpStarCount = 130;
        for (int i = 0; i < warpStarCount; i++)
        {
            float seed = i * 13.71f + 2.3f;
            float z = 1f - ((time * (1.35f + 0.75f * Hash01(seed + 1f)) + Hash01(seed + 2f)) % 1f);
            z = Math.Max(0.05f, z);
            float invZ = 1f / z;

            float ang = Hash01(seed + 3f) * MathHelper.TwoPi;
            float rad = 0.14f + 0.86f * Hash01(seed + 4f);
            Vector2 dir = ang.ToRotationVector2();
            Vector2 pCur = vpCenter + dir * (rad * maxDim * 0.22f * invZ);
            Vector2 pPrev = vpCenter + dir * (rad * maxDim * 0.22f / (z + 0.085f));

            if (pCur.X < -80f || pCur.X > viewportWidth + 80f || pCur.Y < -80f || pCur.Y > viewportHeight + 80f)
                continue;

            float a = Math.Clamp((1f - z) * 1.15f, 0f, 1f) * op;
            Color sCol = (i % 5) switch
            {
                0 => new Color(255, 198, 148),
                1 => new Color(138, 222, 255),
                2 => new Color(214, 168, 255),
                _ => Color.White
            };
            MinaTellStroke(sb, pPrev, pCur, Math.Clamp(1.1f + 1.8f * (1f - z), 1f, 3.2f), Emission(sCol, a * 0.82f));
        }

        // 4. 3D-созвездия и космические объекты, пролетающие мимо по Z на высокой скорости!
        const int constellCount = 9;
        for (int c = 0; c < constellCount; c++)
        {
            float cSeed = c * 29.3f + 7.1f;
            float z = 1f - ((time * 0.52f + c / (float)constellCount) % 1f);
            if (z < 0.08f || z > 0.96f) continue;

            float invZ = 1f / z;
            float ang = Hash01(cSeed) * MathHelper.TwoPi;
            float ringR = 0.34f + 0.32f * Hash01(cSeed + 1.7f);
            Vector2 baseScreen = vpCenter + ang.ToRotationVector2() * (ringR * maxDim * 0.24f * invZ);
            float fade = MathF.Sin(z * MathHelper.Pi) * op;
            if (fade <= 0.02f) continue;

            // 4-узловое светящееся созвездие
            Vector2 prevNode = Vector2.Zero;
            for (int n = 0; n < 4; n++)
            {
                float ox = (Hash01(cSeed + n * 5.1f) * 2f - 1f) * 46f * invZ;
                float oy = (Hash01(cSeed + n * 9.3f) * 2f - 1f) * 46f * invZ;
                Vector2 node = baseScreen + new Vector2(ox, oy);
                if (n > 0)
                    MinaTellStroke(sb, prevNode, node, Math.Clamp(1.1f * invZ, 0.9f, 2.8f), Emission(new Color(148, 212, 255), 0.56f * fade));
                sb.Draw(diamond, node, null, Emission(Color.White, 0.88f * fade),
                    0f, diamOrig, Math.Clamp(10f * invZ, 4f, 22f) / diamond.Width, SpriteEffects.None, 0f);
                prevNode = node;
            }
        }

        // 5. Алая звезда Мины с длинным хвостом (летит вглубь к Гаргантюа!)
        if (snap.MinaVisible)
        {
            DrawDesperateZStarAndTrail(
                sb, vpCenter, vpSize,
                snap.MinaNormPos, snap.MinaDepthZ,
                minaTrail,
                outerColor: new Color(255, 24, 62),
                midColor: new Color(255, 118, 86),
                coreColor: Color.White,
                opacity: op,
                time: time
            );
        }

        // 6. Алая вспышка исчезновения Мины!
        if (snap.MinaVanishFlash01 > 0.01f)
        {
            float vf = Math.Clamp(snap.MinaVanishFlash01, 0f, 1f);
            Vector2 mSc = ProjectDesperateStarPoint(vpCenter, vpSize, snap.MinaNormPos, snap.MinaDepthZ);
            float vDiam = MathHelper.Lerp(540f, 60f, vf);
            sb.Draw(bloom, mSc, null, Emission(new Color(255, 22, 58), 0.92f * vf * op),
                0f, bloomOrig, (vDiam * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, mSc, null, Emission(new Color(255, 198, 152), 0.96f * vf * op),
                time * 4f, shockOrig, vDiam / shock.Width, SpriteEffects.None, 0f);
            DrawSharpCrossFlare(
                screenPos: mSc,
                forwardRotation: 0f,
                progress: 1f - vf,
                maxLengthPx: 520f,
                maxThicknessPx: 32f * vf,
                darkColor: new Color(24, 2, 10),
                glowColor: new Color(255, 24, 62),
                coreColor: Color.White,
                opacity: vf * op,
                crossRatio: 0.95f
            );
        }

        // 7. Белый глитч-прямоугольник портала ("как будто кусок текстуры пропал, глитч глитча"!)
        if (snap.WhitePortalActive && snap.WhitePortalProgress01 > 0.005f)
        {
            DrawDesperateGlitchPortalRect(
                sb, vpCenter, vpSize,
                progress01: snap.WhitePortalProgress01,
                isWhitePortal: true,
                opacity: op,
                time: time
            );
        }

        // 8. Синяя звезда игрока с длинным хвостом (всегда читается поверх туманности и портала!)
        DrawDesperateZStarAndTrail(
            sb, vpCenter, vpSize,
            snap.PlayerNormPos, snap.PlayerDepthZ,
            playerTrail,
            outerColor: new Color(18, 118, 255),
            midColor: new Color(82, 222, 255),
            coreColor: Color.White,
            opacity: op,
            time: time
        );
    }

    /// <summary>
    /// Акт 3 Часть 1: 3D-ЧЕРВОТОЧИНА ИЗ ЧЁРНЫХ ГЛАЗ (3 секунды полёта)!
    /// Кристально-белый фон + цилиндрические кольца чёрных глаз в 3D-перспективе, образующие
    /// закруглённые стенки трубы, и приближающийся в конце чёрный глитч-прямоугольник!
    /// </summary>
    public static void DrawDesperateEyesWormholeScene(
        SpriteBatch sb,
        float opacity,
        in DesperateWormholeSnapshot snap,
        ReadOnlySpan<DesperateStarTrailPoint> playerTrail,
        int viewportWidth,
        int viewportHeight)
    {
        if (Main.dedServ || opacity <= 0.01f || viewportWidth <= 0 || viewportHeight <= 0)
            return;

        float op = Math.Clamp(opacity, 0f, 1f);
        float time = snap.TunnelTime;
        Vector2 vpSize = new(viewportWidth, viewportHeight);
        Vector2 vpCenter = vpSize * 0.5f;
        float maxDim = Math.Max(viewportWidth, viewportHeight);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D shock = SoftShockwaveRing;
        Vector2 shockOrig = shock.Size() * 0.5f;

        // 1. Кристально-белый фон червоточины!
        sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.White * op);

        Vector2 playerScreen = ProjectDesperateStarPoint(vpCenter, vpSize, snap.PlayerNormPos, snap.PlayerDepthZ);

        // 2. 3D-ТРУБА (ЧЕРВОТОЧИНА) ИЗ ЧЁРНЫХ ГЛАЗ: 11 колец по Z от дальних к ближним!
        //    Каждое кольцо — 12 чёрных глаз по окружности цилиндра, закругляющихся стенками трубы!
        const int ringCount = 11;
        const int eyesPerRing = 12;
        float tunnelSpeed = 1.65f;

        // Рисуем от дальнего Z к ближнему Z (правильная сортировка глубины!)
        for (int r = ringCount - 1; r >= 0; r--)
        {
            float rawZ = ((r / (float)ringCount) - (time * tunnelSpeed % 1f) + 1f) % 1f;
            float z = 0.14f + rawZ * 2.85f; // 0.14 (у камеры) .. 2.99 (глубина туннеля)
            float invZ = 1f / z;

            // Лёгкий органичный изгиб трубы червоточины по Z!
            Vector2 curveOffset = new(
                MathF.Sin(time * 2.2f + z * 1.45f) * 34f * (z - 0.14f),
                MathF.Cos(time * 1.8f + z * 1.25f) * 26f * (z - 0.14f)
            );
            Vector2 ringCenter = vpCenter + curveOffset;
            float ringRadiusX = maxDim * 0.24f * invZ;
            float ringRadiusY = maxDim * 0.20f * invZ;

            float depthFade = MathHelper.SmoothStep(0f, 1f, Math.Clamp((2.95f - z) / 1.1f, 0f, 1f))
                * MathHelper.SmoothStep(0f, 1f, Math.Clamp((z - 0.14f) / 0.16f, 0f, 1f));
            if (depthFade <= 0.02f)
                continue;

            // Тонкое тёмное ребро кольца червоточины для усиления 3D-объёма трубы
            sb.Draw(shock, ringCenter, null, Surface(new Color(14, 14, 22), 0.16f * depthFade * op),
                0f, shockOrig, new Vector2((ringRadiusX * 2.15f) / shock.Width, (ringRadiusY * 2.15f) / shock.Height), SpriteEffects.None, 0f);

            float ringTwist = r * 0.26f + MathF.Sin(time * 0.9f + r) * 0.08f;
            for (int e = 0; e < eyesPerRing; e++)
            {
                float ang = ringTwist + e * (MathHelper.TwoPi / eyesPerRing);
                Vector2 eyePos = ringCenter + new Vector2(MathF.Cos(ang) * ringRadiusX, MathF.Sin(ang) * ringRadiusY);
                if (eyePos.X < -180f || eyePos.X > viewportWidth + 180f || eyePos.Y < -180f || eyePos.Y > viewportHeight + 180f)
                    continue;

                // Глаза слегка повернуты по касательной к закруглённой стенке трубы!
                float wallTangent = ang + MathHelper.PiOver2;
                float eyeScale = Math.Clamp(0.76f * invZ, 0.22f, 2.35f);
                DrawStarkBlackEye(sb, eyePos, eyeScale, wallTangent, playerScreen, depthFade * op);
            }
        }

        // 3. Приближающийся ЧЁРНЫЙ глитч-прямоугольник выхода в бездну 3-й фазы!
        if (snap.BlackPortalActive && snap.BlackPortalProgress01 > 0.005f)
        {
            DrawDesperateGlitchPortalRect(
                sb, vpCenter, vpSize,
                progress01: snap.BlackPortalProgress01,
                isWhitePortal: false,
                opacity: op,
                time: time
            );
        }

        // 4. Синяя звезда игрока с длинным хвостом (контрастный сапфир на белом фоне!)
        DrawDesperateZStarAndTrail(
            sb, vpCenter, vpSize,
            snap.PlayerNormPos, snap.PlayerDepthZ,
            playerTrail,
            outerColor: new Color(10, 58, 212),
            midColor: new Color(24, 168, 255),
            coreColor: Color.White,
            opacity: op,
            time: time,
            onWhiteBackground: true
        );
    }

    private static Vector2 ProjectDesperateStarPoint(Vector2 vpCenter, Vector2 vpSize, Vector2 normPos, float depthZ)
    {
        float invZ = 1f / Math.Max(0.22f, depthZ);
        return vpCenter + new Vector2(normPos.X * vpSize.X * 0.36f * invZ, normPos.Y * vpSize.Y * 0.36f * invZ);
    }

    private static void DrawDesperateZStarAndTrail(
        SpriteBatch sb,
        Vector2 vpCenter,
        Vector2 vpSize,
        Vector2 headNorm,
        float headZ,
        ReadOnlySpan<DesperateStarTrailPoint> trail,
        Color outerColor,
        Color midColor,
        Color coreColor,
        float opacity,
        float time,
        bool onWhiteBackground = false)
    {
        Texture2D bloom = SoftBloomCircle;
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);

        Vector2 headSc = ProjectDesperateStarPoint(vpCenter, vpSize, headNorm, headZ);
        float headScale = Math.Clamp(1.0f / Math.Max(0.32f, headZ), 0.24f, 2.4f);

        // 1. Длинный светящийся хвост звезды в 3D-перспективе!
        if (trail.Length >= 2)
        {
            for (int i = 0; i < trail.Length - 1; i++)
            {
                float frac = 1f - (i / (float)(trail.Length - 1)); // 1 у головы -> 0 у конца хвоста
                Vector2 pA = ProjectDesperateStarPoint(vpCenter, vpSize, trail[i].NormPos, trail[i].DepthZ);
                Vector2 pB = ProjectDesperateStarPoint(vpCenter, vpSize, trail[i + 1].NormPos, trail[i + 1].DepthZ);
                Vector2 seg = pB - pA;
                float len = seg.Length();
                if (len <= 0.5f || len > 1800f) continue;

                float rot = seg.ToRotation();
                float w = MathHelper.Lerp(2.5f, 22f * headScale, frac * frac);
                float a = frac * frac * opacity;

                Color cOuter = onWhiteBackground ? Surface(outerColor, 0.82f * a) : Emission(outerColor, 0.72f * a);
                Color cMid = onWhiteBackground ? Surface(midColor, 0.90f * a) : Emission(midColor, 0.88f * a);
                Color cCore = onWhiteBackground ? Surface(coreColor, 0.88f * a) : Emission(coreColor, 0.96f * a);

                sb.Draw(ribbon, pA, null, cOuter, rot, ribOrig, new Vector2((len + 2f) / ribbon.Width, (w * 2.2f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, pA, null, cMid, rot, ribOrig, new Vector2((len + 2f) / ribbon.Width, (w * 1.1f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, pA, null, cCore, rot, ribOrig, new Vector2((len + 2f) / ribbon.Width, (w * 0.40f) / ribbon.Height), SpriteEffects.None, 0f);
            }
        }

        // 2. Ядро самой звезды + вращающийся острый 4-лучевой крест!
        Color glowC = onWhiteBackground ? Surface(outerColor, 0.58f * opacity) : Emission(outerColor, 0.78f * opacity);
        sb.Draw(bloom, headSc, null, glowC, 0f, bloomOrig, (115f * headScale) / bloom.Width, SpriteEffects.None, 0f);

        DrawSharpCrossFlare(
            screenPos: headSc,
            forwardRotation: time * 2.4f,
            progress: 0.16f,
            maxLengthPx: 148f * headScale,
            maxThicknessPx: 16f * headScale,
            darkColor: onWhiteBackground ? new Color(6, 16, 48) : outerColor,
            glowColor: midColor,
            coreColor: coreColor,
            opacity: opacity,
            crossRatio: 0.92f
        );
    }

    /// <summary>
    /// Глитч-прямоугольник портала («как будто кусок текстуры пропал, глитч глитча»):
    /// чисто-белый для входа в червоточину глаз, или угольно-чёрный для выхода в бездну 3-й фазы!
    /// </summary>
    private static void DrawDesperateGlitchPortalRect(
        SpriteBatch sb,
        Vector2 vpCenter,
        Vector2 vpSize,
        float progress01,
        bool isWhitePortal,
        float opacity,
        float time)
    {
        float p = Math.Clamp(progress01, 0f, 1f);
        // Перспективное ускорение приближения прямоугольника к камере (0 -> заполняет 100% экрана!)
        float scale = MathF.Pow(p, 2.35f);
        float w = MathHelper.Lerp(26f, vpSize.X * 1.24f, scale);
        float h = MathHelper.Lerp(40f, vpSize.Y * 1.24f, scale);

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float step = MathF.Floor(time * 36f);
        float jitterX = (Hash01(step * 17.3f) * 2f - 1f) * (1f - p * 0.7f) * 8f;
        float jitterY = (Hash01(step * 23.7f) * 2f - 1f) * (1f - p * 0.7f) * 5f;
        Vector2 c = vpCenter + new Vector2(jitterX, jitterY);

        Color fillCol = isWhitePortal ? Color.White : Color.Black;
        Color chromaA = isWhitePortal ? new Color(0, 238, 255) : new Color(255, 22, 64);
        Color chromaB = isWhitePortal ? new Color(255, 24, 118) : new Color(112, 232, 255);
        Color borderCol = isWhitePortal ? new Color(10, 12, 20) : Color.White;

        // 1. Хроматические глитч-сдвиги по краям вырезанного куска текстуры
        int rx = (int)(c.X - w * 0.5f);
        int ry = (int)(c.Y - h * 0.5f);
        int rw = Math.Max(2, (int)w);
        int rh = Math.Max(2, (int)h);

        int shift = (int)(5f + 12f * Hash01(step * 9.1f));
        sb.Draw(pixel, new Rectangle(rx - shift, ry, rw, rh), chromaA * (0.65f * opacity));
        sb.Draw(pixel, new Rectangle(rx + shift, ry, rw, rh), chromaB * (0.65f * opacity));

        // 2. Рваные горизонтальные глитч-срезы, выступающие за пределы прямоугольника
        for (int s = 0; s < 7; s++)
        {
            float syFrac = Hash01(step * 5.7f + s * 13.1f);
            int sh = Math.Max(2, (int)(h * (0.03f + 0.06f * Hash01(step * 3.1f + s * 7.7f))));
            int sw = (int)(w * (0.28f + 0.52f * Hash01(step * 11.3f + s * 4.3f)));
            int sxOff = (int)((Hash01(step * 19.1f + s * 8.9f) * 2f - 1f) * w * 0.42f);
            Color sliceCol = (s % 3 == 0) ? fillCol : (s % 2 == 0 ? chromaA : borderCol);
            sb.Draw(pixel, new Rectangle((int)(c.X - sw * 0.5f) + sxOff, ry + (int)(syFrac * rh), sw, sh), sliceCol * (0.88f * opacity));
        }

        // 3. Основное чисто-белое / чисто-чёрное тело «пропавшего куска текстуры»
        sb.Draw(pixel, new Rectangle(rx, ry, rw, rh), fillCol * opacity);

        // 4. Резкая 2-пиксельная глитч-рамка (пока портал не заполнил весь экран)
        if (p < 0.92f)
        {
            float ba = (1f - Math.Clamp((p - 0.72f) / 0.20f, 0f, 1f)) * opacity;
            sb.Draw(pixel, new Rectangle(rx, ry, rw, 2), borderCol * ba);
            sb.Draw(pixel, new Rectangle(rx, ry + rh - 2, rw, 2), borderCol * ba);
            sb.Draw(pixel, new Rectangle(rx, ry, 2, rh), borderCol * ba);
            sb.Draw(pixel, new Rectangle(rx + rw - 2, ry, 2, rh), borderCol * ba);
        }
    }
}
