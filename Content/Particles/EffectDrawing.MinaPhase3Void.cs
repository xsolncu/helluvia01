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
    public readonly record struct Phase3VoidCrossSnapshot(
        bool Active,
        Vector2 MinaWorld,
        Vector2 AimDir,
        float Progress01,      // 0..1 over 19 ticks (~317ms)
        bool IsDoubleFollowup,
        bool IsLungingNow,
        Vector2 LungeStartWorld,
        Vector2 LungeEndWorld,
        float LungeFlash01,
        bool IsCloneAzure = false,
        bool IsLungeAzure = false
    );

    public readonly record struct Phase3VoidBoundsSnapshot(
        Vector2 ArenaCenterWorld,
        float HalfWidthWorld,
        float HalfHeightWorld,
        Vector2 PlayerWorld,
        Vector2 MinaWorld,
        int GlyphCharOffset,
        float GlyphShiftFlash,
        float GlyphRedFlash,
        bool WhiteIaijutsuMode,
        bool IsStunned,
        float StunProgress01,
        float GlyphWhiteFakeout = 0f,
        float ShellRevealAlpha = 0f,
        string? ShellMinaOverheadText = null
    );

    public readonly record struct Phase3VoidHudSnapshot(
        bool ShowParryCounter,
        int ParryCount,
        int ParryTarget,
        bool FlawlessSoFar,
        float ParryPop01,
        bool ShowIaijutsuHint,
        float IaijutsuTension01,
        int LastReactionMs,
        float ReactionPopAlpha,
        byte ReactionKind, // 0=None, 1=Parry(<=232ms), 2=FastParry(<205ms), 3=Late(exact ms), 4=LateTimeout(>232ms), 5=Early, 6=Fakeout
        bool ShowShellPlayerHint = false
    );

    public readonly record struct Phase3DashConstellationSnapshot(
        Vector2 StartWorld,
        Vector2 EndWorld,
        float Life01,
        float Seed,
        bool IsLunge
    );

    public readonly record struct Phase3VoidRingSnapshot(
        Vector2 WorldPos,
        float Life01,
        float MaxRadiusPx,
        byte Kind,     // 0 = Feint violet ring, 1 = Parry cyan-gold burst, 2 = Lunge crimson slash ring, 3 = Iaijutsu clash star
        float Seed
    );

    private readonly record struct Phase3VoidGlyphNode(
        Vector2 NormPos,
        float DepthZ,
        float SizeScale,
        float Phase,
        float RotOffset,
        float RotSpeed,
        int BaseGlyph,
        int OffsetStride,
        byte TintKind
    );

    private const int Phase3VoidGlyphCount = 180;
    private static Phase3VoidGlyphNode[]? _p3VoidGlyphs;

    private static void EnsurePhase3VoidGlyphField()
    {
        if (_p3VoidGlyphs != null)
            return;

        var list = new Phase3VoidGlyphNode[Phase3VoidGlyphCount];
        int libCount = AbyssGlyphs.Length;

        for (int i = 0; i < Phase3VoidGlyphCount; i++)
        {
            float s = 73.1f + i * 31.7f;

            float z;
            if (i < 95)
                z = MathHelper.Lerp(5.20f, 11.50f, Hash01(s + 1.1f));
            else if (i < 150)
                z = MathHelper.Lerp(2.20f, 5.20f, Hash01(s + 1.7f));
            else if (i < 174)
                z = MathHelper.Lerp(1.15f, 2.20f, Hash01(s + 2.3f));
            else
                z = MathHelper.Lerp(0.85f, 1.15f, Hash01(s + 2.9f));

            float goldenAng = i * 2.3999632f + Hash01(s + 3.9f) * 0.65f;
            float radNorm = i >= 174
                ? MathHelper.Lerp(0.72f, 1.02f, Hash01(s + 4.3f))
                : MathF.Sqrt((i + 0.45f) / 174f) * 1.04f;

            float nx = Math.Clamp(MathF.Cos(goldenAng) * radNorm * 1.18f, -1.04f, 1.04f);
            float ny = Math.Clamp(MathF.Sin(goldenAng) * radNorm * 1.02f, -1.00f, 1.00f);

            byte tint = (i % 9 == 0) ? (byte)1 : ((i % 3 == 0) ? (byte)2 : (byte)0);
            int stride = 1 + ((int)(Hash01(s + 19.3f) * 5f));

            list[i] = new Phase3VoidGlyphNode(
                NormPos: new Vector2(nx, ny),
                DepthZ: z,
                SizeScale: MathHelper.Lerp(0.78f, 1.48f, Hash01(s + 5.7f)),
                Phase: Hash01(s + 8.3f) * MathHelper.TwoPi,
                RotOffset: (Hash01(s + 11.1f) - 0.5f) * 1.15f,
                RotSpeed: (Hash01(s + 13.7f) - 0.5f) * 0.22f,
                BaseGlyph: ((int)(Hash01(s + 17.9f) * libCount)) % libCount,
                OffsetStride: stride,
                TintKind: tint
            );
        }

        Array.Sort(list, (a, b) => b.DepthZ.CompareTo(a.DepthZ));
        _p3VoidGlyphs = list;
    }

    /// <summary>
    /// Сплошной чёрный фон 3-й фазы со 180 глифами на огромной 3D-глубине (z = 0.85..11.5):
    /// - В обычном режиме: characterOffset при каждом рывке + алая вспышка при атакующем выпаде;
    /// - В момент белой вспышки Атаки 2 (`WhiteIaijutsuMode`): все 180 глифов загораются ярким белым,
    ///   чтобы `ScreenDuotone(bg=White, fg=Black)` превратил фон в БЕЛЫЙ, а ВСЕ глифы — в чёткие ЧЁРНЫЕ!
    /// </summary>
    public static void DrawPhase3VoidBackground(
        SpriteBatch sb,
        float opacity,
        in Phase3VoidBoundsSnapshot bounds,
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

        sb.Draw(pixel, new Rectangle(0, 0, viewportWidth, viewportHeight), Color.Black * op);

        Vector2 vpSize = new(viewportWidth, viewportHeight);
        Vector2 vpCenter = vpSize * 0.5f;

        float redFlash = Math.Clamp(bounds.GlyphRedFlash, 0f, 1f);
        float shiftFlash = Math.Clamp(bounds.GlyphShiftFlash, 0f, 1f);
        float fakeWhite = Math.Clamp(bounds.GlyphWhiteFakeout, 0f, 1f);
        bool whiteMode = bounds.WhiteIaijutsuMode;
        int charOffset = bounds.GlyphCharOffset;

        if (!whiteMode && redFlash > 0.02f)
        {
            float maxDim = Math.Max(viewportWidth, viewportHeight);
            sb.Draw(bloom, vpCenter, null, Emission(new Color(155, 8, 30), 0.18f * redFlash * op),
                0f, bloomOrig, (maxDim * 1.15f) / bloom.Width, SpriteEffects.None, 0f);
        }

        Vector2 playerNorm = new(
            Math.Clamp((bounds.PlayerWorld.X - bounds.ArenaCenterWorld.X) / Math.Max(1f, bounds.HalfWidthWorld), -1f, 1f),
            Math.Clamp((bounds.PlayerWorld.Y - bounds.ArenaCenterWorld.Y) / Math.Max(1f, bounds.HalfHeightWorld), -1f, 1f)
        );
        Vector2 minaNorm = new(
            Math.Clamp((bounds.MinaWorld.X - bounds.ArenaCenterWorld.X) / Math.Max(1f, bounds.HalfWidthWorld), -1f, 1f),
            Math.Clamp((bounds.MinaWorld.Y - bounds.ArenaCenterWorld.Y) / Math.Max(1f, bounds.HalfHeightWorld), -1f, 1f)
        );
        Vector2 combinedParallax = playerNorm * 0.72f + minaNorm * 0.28f;

        var glyphs = _p3VoidGlyphs!;
        int libCount = AbyssGlyphs.Length;

        Color deepCrimson = new(165, 10, 32);
        Color brightCrimson = new(255, 22, 56);
        Color hotCrimsonCore = new(255, 198, 212);

        for (int i = 0; i < glyphs.Length; i++)
        {
            ref readonly Phase3VoidGlyphNode g = ref glyphs[i];
            float z = g.DepthZ;
            float invZ = 1f / Math.Max(0.45f, z);
            float nearness = Math.Clamp(1f - (z - 0.85f) / 10.65f, 0f, 1f);
            float perspPower = MathF.Pow(invZ, 0.92f);

            Vector2 drift = new(
                MathF.Sin(time * (0.16f + 0.18f * nearness) + g.Phase) * (26f * invZ),
                MathF.Cos(time * (0.13f + 0.15f * nearness) + g.Phase * 1.3f) * (20f * invZ)
            );
            Vector2 parallax = -combinedParallax * (78f * invZ);
            Vector2 sc = vpCenter + new Vector2(g.NormPos.X * vpCenter.X, g.NormPos.Y * vpCenter.Y) + drift + parallax;

            if (sc.X < -150f || sc.X > vpSize.X + 150f || sc.Y < -150f || sc.Y > vpSize.Y + 150f)
                continue;

            int glyphIdx = ((g.BaseGlyph + charOffset * g.OffsetStride) % libCount + libCount) % libCount;

            float twinkle = 0.70f + 0.30f * MathF.Sin(time * (0.75f + 0.65f * nearness) + g.Phase);
            float depthAlpha = whiteMode
                ? MathHelper.Lerp(0.48f, 1.0f, MathF.Pow(perspPower, 0.70f))
                : MathHelper.Lerp(0.085f, 0.56f, MathF.Pow(perspPower, 0.95f));
            float fakeBoostA = fakeWhite * (0.34f + 0.48f * perspPower);
            float a = Math.Clamp((depthAlpha * twinkle + shiftFlash * 0.16f * perspPower + fakeBoostA + redFlash * (0.18f + 0.36f * perspPower)) * op, 0f, 1f);
            if (a <= 0.012f)
                continue;

            Color col;
            if (whiteMode)
            {
                // Высокая яркость до пост-процесса -> ScreenDuotone(White, Black) превратит каждый глиф в ЧЁРНЫЙ!
                col = Color.White;
            }
            else
            {
                Color baseCol = g.TintKind switch
                {
                    1 => Color.Lerp(new Color(92, 16, 32), new Color(196, 32, 62), nearness),
                    2 => Color.Lerp(new Color(74, 68, 112), new Color(186, 178, 228), nearness),
                    _ => Color.Lerp(new Color(76, 82, 102), new Color(208, 218, 238), nearness)
                };

                // На обманке 3-го парирования глифы на мгновенье резко белеют (фон остаётся ЧЁРНЫМ!)
                col = Color.Lerp(baseCol, Color.White, Math.Clamp(shiftFlash * 0.55f + fakeWhite * 0.98f, 0f, 1f));
                if (redFlash > 0.01f)
                {
                    Color redTarget = Color.Lerp(deepCrimson, brightCrimson, Math.Clamp(perspPower * 1.15f, 0f, 1f));
                    col = Color.Lerp(col, redTarget, Math.Clamp(redFlash * 1.12f, 0f, 1f));
                }
            }

            float scaleKick = 1f + 0.12f * shiftFlash + 0.10f * redFlash + 0.14f * fakeWhite + (whiteMode ? 0.14f : 0f);
            float gScale = Math.Clamp(3.65f * g.SizeScale * invZ * scaleKick, 0.34f, 5.2f);
            float rot = g.RotOffset + time * g.RotSpeed;
            float cRot = MathF.Cos(rot), sRot = MathF.Sin(rot);
            float strokeW = Math.Clamp(2.05f * invZ * (1f + 0.25f * redFlash + 0.28f * fakeWhite + (whiteMode ? 0.35f : 0f)), 0.78f, 3.8f);

            if (!whiteMode && (z < 3.2f || redFlash > 0.10f || fakeWhite > 0.08f))
            {
                float bloomA = (z < 3.2f ? 0.14f : 0.04f) + 0.28f * redFlash + 0.10f * shiftFlash + 0.32f * fakeWhite;
                Color bCol = redFlash > 0.15f ? brightCrimson : (fakeWhite > 0.15f ? Color.White : col);
                sb.Draw(bloom, sc, null, Emission(bCol, bloomA * a),
                    0f, bloomOrig, (22f * gScale * (1f + 0.35f * redFlash + 0.30f * fakeWhite)) / bloom.Width, SpriteEffects.None, 0f);
            }

            float whiteCore = whiteMode
                ? 0.92f
                : (fakeWhite > 0.08f
                    ? Math.Clamp(0.85f * fakeWhite, 0f, 0.95f)
                    : (redFlash > 0.25f
                        ? (nearness > 0.35f ? (0.42f * redFlash) : 0f)
                        : (nearness > 0.52f ? (0.26f + 0.34f * shiftFlash) : 0f)));

            DrawAbyssGlyphStrokes(sb, sc, glyphIdx, gScale, cRot, sRot, strokeW,
                (!whiteMode && redFlash > 0.4f && nearness > 0.7f) ? Color.Lerp(col, hotCrimsonCore, 0.25f * redFlash) : col,
                a, whiteCoreAlpha: whiteCore);
        }
    }

    public static void DrawPhase3VoidForeground(
        SpriteBatch sb,
        float opacity,
        in Phase3VoidBoundsSnapshot bounds,
        ReadOnlySpan<Phase3VoidCrossSnapshot> crosses,
        in Phase3VoidHudSnapshot hud,
        ReadOnlySpan<Phase3DashConstellationSnapshot> dashConstells,
        ReadOnlySpan<Phase3VoidRingSnapshot> shockRings,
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

        // 1. Мимолётные созвездия позади рывков настоящей Мины и всех её копий!
        if (dashConstells.Length > 0)
            DrawPhase3DashConstellations(sb, dashConstells, canvasSize, view, pad, op, time);

        // 2. Эпичные ударные волны и вспышки (финты, парирования, клэши!)
        if (shockRings.Length > 0)
            DrawPhase3VoidRings(sb, shockRings, canvasSize, view, pad, op, time);

        // 3. Аура оглушения вокруг Мины во время стана
        if (bounds.IsStunned)
            DrawPhase3StunAuraOnMina(sb, bounds.MinaWorld, bounds.StunProgress01, canvasSize, view, pad, op, time);

        // 4. Подсветка настоящей Мины сверху по центру перед началом игры в напёрстки (Акт 2)
        if (bounds.ShellRevealAlpha > 0.02f)
            DrawPhase3ShellRevealHalo(sb, bounds.MinaWorld, bounds.ShellRevealAlpha * op, bounds.ShellMinaOverheadText, canvasSize, view, pad, time);

        // 5. Рамка удержания границ экрана
        DrawPhase3ScreenEdgeBarrier(sb, in bounds, canvasSize, view, pad, op);

        // 6. Вспышки-росчерки и молнии ВСЕХ одновременных выпадов (алый у Мины, бело-лазурный у клонов!)
        Texture2D ribbon = SoftBeamRibbon;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        for (int ci = 0; ci < crosses.Length; ci++)
        {
            ref readonly Phase3VoidCrossSnapshot cross = ref crosses[ci];
            if (cross.LungeFlash01 <= 0.02f)
                continue;

            Vector2 pA = Vector2.Transform(cross.LungeStartWorld - Main.screenPosition, view) + pad;
            Vector2 pB = Vector2.Transform(cross.LungeEndWorld - Main.screenPosition, view) + pad;
            Vector2 delta = pB - pA;
            float len = delta.Length();
            if (len <= 4f || len >= 3600f)
                continue;

            float rot = delta.ToRotation();
            float f = Math.Clamp(cross.LungeFlash01 * op, 0f, 1f);
            float w = MathHelper.Lerp(5f, cross.IsLungeAzure ? 22f : 28f, f);

            Color slashOuter = cross.IsLungeAzure ? new Color(76, 224, 255) : new Color(255, 20, 56);
            Color slashBolt = cross.IsLungeAzure ? new Color(138, 240, 255) : new Color(255, 42, 86);
            Color slashDark = cross.IsLungeAzure ? new Color(4, 18, 28) : new Color(14, 2, 18);

            sb.Draw(ribbon, pA, null, Emission(slashOuter, (cross.IsLungeAzure ? 0.56f : 0.66f) * f),
                rot, ribOrig, new Vector2(len / ribbon.Width, (w * 3.1f) / ribbon.Height), SpriteEffects.None, 0f);
            sb.Draw(ribbon, pA, null, Emission(Color.White, 0.96f * f),
                rot, ribOrig, new Vector2(len / ribbon.Width, (w * 0.58f) / ribbon.Height), SpriteEffects.None, 0f);

            if (f > 0.18f)
            {
                DrawUltraHDLightning(
                    sb: sb,
                    startScreenPos: pA,
                    endScreenPos: pB,
                    seed: MathF.Floor(time * 32f) * 3.1f + ci * 17.3f,
                    thicknessPx: 1.5f + 2.3f * f,
                    maxDisplacementPx: 9f + 15f * f,
                    opacity: f * 0.92f,
                    darkShadowColor: slashDark,
                    primaryGlowColor: slashBolt,
                    coreColor: Color.White,
                    spawnBranches: !cross.IsLungeAzure && f > 0.55f
                );
            }
        }

        // 7. Острые КРЕСТЫ-ТЕЛЕГРАФЫ (поддержка нескольких одновременных атак — алый Мины всегда рисуется поверх!)
        for (int ci = 0; ci < crosses.Length; ci++)
        {
            if (crosses[ci].Active && crosses[ci].IsCloneAzure)
                DrawPhase3LungeCross(sb, in crosses[ci], canvasSize, view, pad, op, time);
        }
        for (int ci = 0; ci < crosses.Length; ci++)
        {
            if (crosses[ci].Active && !crosses[ci].IsCloneAzure)
                DrawPhase3LungeCross(sb, in crosses[ci], canvasSize, view, pad, op, time);
        }

        // 8. Счётчик парирований над головой игрока (`N / 10`, `N / 4`, `N / 2`), подсказка Атаки 2 и `ms` попап!
        DrawPhase3PlayerHudOverHead(sb, bounds.PlayerWorld, in hud, bounds.WhiteIaijutsuMode, canvasSize, view, pad, op, time);
    }

    private static void DrawPhase3ShellRevealHalo(
        SpriteBatch sb,
        Vector2 minaWorld,
        float alpha,
        string? overheadLine,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float time)
    {
        Vector2 sc = Vector2.Transform(minaWorld - Main.screenPosition, view) + pad;
        if (sc.X < -240f || sc.X > canvasSize.X + 240f || sc.Y < -240f || sc.Y > canvasSize.Y + 240f)
            return;

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        float a = Math.Clamp(alpha, 0f, 1f);
        float pulse = 0.90f + 0.10f * MathF.Sin(time * 10f);
        Color ruby = new(255, 32, 68);
        Color gold = new(255, 224, 128);

        sb.Draw(bloom, sc, null, Emission(ruby, 0.44f * pulse * a),
            0f, bloomOrig, 210f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, sc, null, Emission(gold, 0.88f * a),
            time * 2.6f, shockOrig, (132f * pulse) / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, sc, null, Emission(ruby, 0.72f * a),
            -time * 3.4f, shockOrig, (166f * pulse) / shock.Width, SpriteEffects.None, 0f);

        // Аккуратная золотая стрелка-звезда над головой настоящей Мины в начале раунда
        Vector2 marker = sc + new Vector2(0f, -78f - 5f * MathF.Sin(time * 8f));
        sb.Draw(diamond, marker, null, Emission(gold, 0.96f * a),
            MathHelper.PiOver2, diamOrig, new Vector2(34f / diamond.Width, 11f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, marker, null, Emission(Color.White, 0.96f * a),
            MathHelper.PiOver2, diamOrig, new Vector2(22f / diamond.Width, 5f / diamond.Height), SpriteEffects.None, 0f);

        // Реплика Мины прямо НАД её головой — игрок мгновенно считывает суть игры и видит настоящую Мину!
        if (!string.IsNullOrEmpty(overheadLine))
        {
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            const float textScale = 1.06f;
            Vector2 sz = font.MeasureString(overheadLine);
            float maxHalfW = sz.X * 0.5f * textScale + 22f;
            float tx = Math.Clamp(sc.X, maxHalfW, canvasSize.X - maxHalfW);
            float ty = Math.Clamp(sc.Y - 122f, 34f, canvasSize.Y - 140f);
            Vector2 textPos = new(tx, ty);
            Vector2 textOrig = sz * 0.5f;

            sb.Draw(bloom, textPos, null, Emission(ruby, 0.36f * a),
                0f, bloomOrig, new Vector2((sz.X * textScale * 1.40f) / bloom.Width, 44f / bloom.Height), SpriteEffects.None, 0f);

            Color outlineCol = new Color(6, 2, 10) * (0.98f * a);
            Color fillCol = Color.Lerp(gold, Color.White, 0.25f + 0.15f * MathF.Sin(time * 9f)) * a;

            sb.DrawString(font, overheadLine, textPos + new Vector2(-2.0f, 0f), outlineCol, 0f, textOrig, textScale, SpriteEffects.None, 0f);
            sb.DrawString(font, overheadLine, textPos + new Vector2(2.0f, 0f), outlineCol, 0f, textOrig, textScale, SpriteEffects.None, 0f);
            sb.DrawString(font, overheadLine, textPos + new Vector2(0f, -2.0f), outlineCol, 0f, textOrig, textScale, SpriteEffects.None, 0f);
            sb.DrawString(font, overheadLine, textPos + new Vector2(0f, 2.0f), outlineCol, 0f, textOrig, textScale, SpriteEffects.None, 0f);
            sb.DrawString(font, overheadLine, textPos, fillCol, 0f, textOrig, textScale, SpriteEffects.None, 0f);
        }
    }

    private static void DrawPhase3VoidRings(
        SpriteBatch sb,
        ReadOnlySpan<Phase3VoidRingSnapshot> rings,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        Texture2D shock = SoftShockwaveRing;
        Texture2D bloom = SoftBloomCircle;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        for (int i = 0; i < rings.Length; i++)
        {
            ref readonly Phase3VoidRingSnapshot r = ref rings[i];
            float t = Math.Clamp(r.Life01, 0f, 1f);
            if (t >= 0.995f) continue;

            Vector2 sc = Vector2.Transform(r.WorldPos - Main.screenPosition, view) + pad;
            if (sc.X < -320f || sc.X > canvasSize.X + 320f || sc.Y < -320f || sc.Y > canvasSize.Y + 320f)
                continue;

            float ease = 1f - MathF.Pow(1f - t, 2.8f);
            float fade = MathF.Pow(1f - t, 1.35f) * opacity;
            float diam = MathHelper.Lerp(24f, r.MaxRadiusPx * 2f, ease);

            Color col = r.Kind switch
            {
                1 => new Color(92, 236, 255),  // Parry cyan-gold!
                2 => new Color(255, 28, 64),   // Lunge crimson!
                3 => new Color(255, 224, 132), // Clash / Break gold!
                4 => new Color(134, 238, 255), // White-azure clone attack flash!
                _ => new Color(172, 122, 255)  // Feint arcane violet!
            };

            sb.Draw(bloom, sc, null, Emission(col, (r.Kind == 0 ? 0.24f : 0.48f) * fade),
                0f, bloomOrig, (diam * 0.95f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(shock, sc, null, Emission(col, (r.Kind == 0 ? 0.58f : 0.92f) * fade),
                r.Seed + time * 2.2f, shockOrig, diam / shock.Width, SpriteEffects.None, 0f);

            if (r.Kind >= 1)
            {
                // Вторая встречная тонкая белая волна + бритвенная звёздная вспышка в момент клэша/парирования!
                sb.Draw(shock, sc, null, Emission(Color.White, 0.72f * fade),
                    -r.Seed - time * 3.1f, shockOrig, (diam * 0.76f) / shock.Width, SpriteEffects.None, 0f);

                if (t < 0.45f)
                {
                    float flashF = (1f - t / 0.45f) * opacity;
                    float starLen = r.MaxRadiusPx * (r.Kind == 3 ? 2.4f : 1.5f) * (0.45f + 0.55f * ease);
                    DrawSharpCrossFlare(
                        screenPos: sc,
                        forwardRotation: r.Seed * 0.5f,
                        progress: t * 1.4f,
                        maxLengthPx: starLen,
                        maxThicknessPx: r.Kind == 3 ? 26f : 16f,
                        darkColor: new Color(10, 0, 12),
                        glowColor: col,
                        coreColor: Color.White,
                        opacity: flashF,
                        crossRatio: 0.78f
                    );
                }
            }
            else if (t < 0.35f)
            {
                float sLen = r.MaxRadiusPx * 0.95f;
                sb.Draw(diamond, sc, null, Emission(Color.White, (1f - t / 0.35f) * 0.65f * opacity),
                    r.Seed, diamOrig, new Vector2(sLen / diamond.Width, 4.5f / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }

    private static void DrawPhase3StunAuraOnMina(
        SpriteBatch sb,
        Vector2 minaWorld,
        float stunRemaining01,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        Vector2 sc = Vector2.Transform(minaWorld - Main.screenPosition, view) + pad;
        if (sc.X < -240f || sc.X > canvasSize.X + 240f || sc.Y < -240f || sc.Y > canvasSize.Y + 240f)
            return;

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        float env = MathHelper.SmoothStep(0f, 1f, Math.Clamp(stunRemaining01 / 0.14f, 0f, 1f));
        float pulse = 0.88f + 0.12f * MathF.Sin(time * 12f);
        float a = env * opacity;

        Color stunCyan = new(96, 234, 255);
        Color stunGold = new(255, 224, 132);

        sb.Draw(bloom, sc, null, Emission(stunCyan, 0.38f * pulse * a),
            0f, bloomOrig, 230f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, sc, null, Emission(stunGold, 0.80f * a),
            time * 2.1f, shockOrig, (148f * pulse) / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, sc, null, Emission(stunCyan, 0.72f * a),
            -time * 2.8f, shockOrig, new Vector2(184f / shock.Width, 72f / shock.Height), SpriteEffects.None, 0f);

        // 3 вращающиеся звёздочки оглушения над головой Мины
        for (int k = 0; k < 3; k++)
        {
            float ang = time * 4.2f + k * (MathHelper.TwoPi / 3f);
            Vector2 orbitPos = sc + new Vector2(MathF.Cos(ang) * 44f, -68f + MathF.Sin(ang) * 14f);
            sb.Draw(diamond, orbitPos, null, Emission(stunGold, 0.96f * a),
                0f, diamOrig, new Vector2(22f / diamond.Width, 5.5f / diamond.Height), SpriteEffects.None, 0f);
            sb.Draw(diamond, orbitPos, null, Emission(Color.White, 0.96f * a),
                MathHelper.PiOver2, diamOrig, new Vector2(18f / diamond.Width, 4.5f / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    /// Рисует HUD прямо над головой игрока:
    /// 1) Счётчик парирований (`N / 10` в Атаке 1, `N / 4` в Атаке 2);
    /// 2) Дрожащими побуквенными символами подсказку `"WAIT FOR THE WHITE BACKGROUND AND DASH AS SOON AS YOU CAN"` в Атаке 2;
    /// 3) Попап скорости реакции (`"132 ms!"`) при парировании в Атаке 2!
    /// </summary>
    private static void DrawPhase3PlayerHudOverHead(
        SpriteBatch sb,
        Vector2 playerWorld,
        in Phase3VoidHudSnapshot hud,
        bool whiteMode,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        Vector2 pSc = Vector2.Transform(playerWorld - Main.screenPosition, view) + pad;
        if (pSc.X < -240f || pSc.X > canvasSize.X + 240f || pSc.Y < -240f || pSc.Y > canvasSize.Y + 240f)
            return;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        // 1. СЧЁТЧИК ПАРИРОВАНИЙ НАД ГОЛОВОЙ ИГРОКА (`0 / 10` или `0 / 4`)
        if (hud.ShowParryCounter && hud.ParryTarget > 0)
        {
            string countText = $"{hud.ParryCount} / {hud.ParryTarget}";
            Vector2 sz = font.MeasureString(countText);
            float pop = Math.Clamp(hud.ParryPop01, 0f, 1f);
            float scale = 1.06f + 0.36f * pop;
            Vector2 pos = pSc + new Vector2(0f, -64f - pop * 8f);
            Vector2 orig = sz * 0.5f;

            Color accentCol = whiteMode
                ? Color.White
                : (hud.FlawlessSoFar ? new Color(255, 224, 128) : new Color(118, 232, 255));
            Color outlineCol = new Color(6, 4, 10) * (0.96f * opacity);
            Color fillCol = Color.Lerp(accentCol, Color.White, pop * 0.65f) * opacity;

            if (!whiteMode)
            {
                sb.Draw(bloom, pos, null, Emission(accentCol, (0.28f + 0.42f * pop) * opacity),
                    0f, bloomOrig, new Vector2((sz.X * 1.65f) / bloom.Width, 42f / bloom.Height), SpriteEffects.None, 0f);
            }

            sb.DrawString(font, countText, pos + new Vector2(-1.8f, 0f), outlineCol, 0f, orig, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, countText, pos + new Vector2(1.8f, 0f), outlineCol, 0f, orig, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, countText, pos + new Vector2(0f, -1.8f), outlineCol, 0f, orig, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, countText, pos + new Vector2(0f, 1.8f), outlineCol, 0f, orig, scale, SpriteEffects.None, 0f);
            sb.DrawString(font, countText, pos, fillCol, 0f, orig, scale, SpriteEffects.None, 0f);

            // Маленькие звёздные отметки-пипсы прямо под цифрами (сразу считывается прогресс периферийным зрением!)
            int total = hud.ParryTarget;
            float pipSpacing = total <= 4 ? 16f : 11f;
            float rowStartX = pos.X - ((total - 1) * pipSpacing * 0.5f);
            float pipY = pos.Y + 17f;
            for (int i = 0; i < total; i++)
            {
                bool filled = i < hud.ParryCount;
                Vector2 pipPos = new(rowStartX + i * pipSpacing, pipY);
                float pSz = filled ? (total <= 4 ? 14f : 10f) : (total <= 4 ? 8f : 6f);
                Color pCol = filled ? accentCol : new Color(90, 96, 112);
                sb.Draw(diamond, pipPos, null, Emission(pCol, (filled ? 0.96f : 0.42f) * opacity),
                    0f, diamOrig, new Vector2(pSz / diamond.Width, (pSz * 0.42f) / diamond.Height), SpriteEffects.None, 0f);
                if (filled)
                {
                    sb.Draw(diamond, pipPos, null, Emission(Color.White, 0.92f * opacity),
                        MathHelper.PiOver2, diamOrig, new Vector2((pSz * 0.85f) / diamond.Width, (pSz * 0.24f) / diamond.Height), SpriteEffects.None, 0f);
                }
            }
        }

        // 1b. ПОДСКАЗКА НАД ИГРОКОМ В АКТЕ 2 (НАПЁРСТКИ): "Parry the true one"
        if (hud.ShowShellPlayerHint)
        {
            const string shellHint = "Parry the true one";
            const float hintScale = 0.96f;
            Vector2 hSz = font.MeasureString(shellHint);
            float maxHalfW = hSz.X * 0.5f * hintScale + 20f;
            float hx = Math.Clamp(pSc.X, maxHalfW, canvasSize.X - maxHalfW);
            float hy = Math.Clamp(pSc.Y - 98f, 44f, canvasSize.Y - 96f);
            Vector2 hPos = new(hx, hy);
            Vector2 hOrig = hSz * 0.5f;

            float pulse = 0.86f + 0.14f * MathF.Sin(time * 7.5f);
            Color hintGlow = new(255, 42, 78);
            Color hintFill = Color.Lerp(Color.White, new Color(255, 224, 152), 0.35f * pulse) * opacity;
            Color hintOut = new Color(6, 2, 10) * (0.98f * opacity);

            sb.Draw(bloom, hPos, null, Emission(hintGlow, 0.28f * pulse * opacity),
                0f, bloomOrig, new Vector2((hSz.X * hintScale * 1.45f) / bloom.Width, 36f / bloom.Height), SpriteEffects.None, 0f);

            sb.DrawString(font, shellHint, hPos + new Vector2(-1.8f, 0f), hintOut, 0f, hOrig, hintScale, SpriteEffects.None, 0f);
            sb.DrawString(font, shellHint, hPos + new Vector2(1.8f, 0f), hintOut, 0f, hOrig, hintScale, SpriteEffects.None, 0f);
            sb.DrawString(font, shellHint, hPos + new Vector2(0f, -1.8f), hintOut, 0f, hOrig, hintScale, SpriteEffects.None, 0f);
            sb.DrawString(font, shellHint, hPos + new Vector2(0f, 1.8f), hintOut, 0f, hOrig, hintScale, SpriteEffects.None, 0f);
            sb.DrawString(font, shellHint, hPos, hintFill, 0f, hOrig, hintScale, SpriteEffects.None, 0f);
        }

        // 2. ДРОЖАЩАЯ ПОБУКВЕННАЯ ПОДСКАЗКА АТАКИ 2: "WAIT FOR THE WHITE BACKGROUND AND DASH AS SOON AS YOU CAN"
        if (hud.ShowIaijutsuHint)
        {
            const string line1 = "WAIT FOR THE WHITE BACKGROUND";
            const string line2 = "AND DASH AS SOON AS YOU CAN";
            float jitterAmp = MathHelper.Lerp(1.55f, 3.10f, Math.Clamp(hud.IaijutsuTension01, 0f, 1f));
            float textScale = 0.88f;

            // Гарантируем, что текст не вылезает за левый/правый край экрана, даже когда игрок стоит в углу!
            float maxHalfW = Math.Max(font.MeasureString(line1).X, font.MeasureString(line2).X) * 0.5f * textScale + 24f;
            float clampedCenterX = Math.Clamp(pSc.X, maxHalfW, canvasSize.X - maxHalfW);
            float baseY = Math.Clamp(pSc.Y - 122f, 64f, canvasSize.Y - 120f);

            Color textFill = Color.Lerp(Color.White, new Color(255, 196, 206), hud.IaijutsuTension01 * 0.55f) * opacity;
            Color textOutline = new Color(4, 2, 8) * (0.98f * opacity);

            DrawTremblingLine(sb, font, line1, new Vector2(clampedCenterX, baseY), textScale, jitterAmp, textFill, textOutline, time, seedOffset: 0f);
            DrawTremblingLine(sb, font, line2, new Vector2(clampedCenterX, baseY + 23f), textScale, jitterAmp, textFill, textOutline, time, seedOffset: 47.3f);
        }

        // 3. ТАЙМЕР РЕАКЦИИ ПРЯМО НАД ГОЛОВОЙ ИГРОКА (ПОКАЗЫВАЕТ И УСПЕХ `142 ms!`, И ОПОЗДАНИЕ `LATE 214 ms`!)
        if (hud.ReactionPopAlpha > 0.02f && hud.ReactionKind != 0)
        {
            string msText = hud.ReactionKind switch
            {
                2 => $"{hud.LastReactionMs} ms!!",
                1 => $"{hud.LastReactionMs} ms",
                3 => $"LATE {hud.LastReactionMs} ms",
                4 => "LATE >232 ms",
                5 => "EARLY!",
                6 => "FAKEOUT!",
                _ => string.Empty
            };

            if (msText.Length > 0)
            {
                Vector2 sz = font.MeasureString(msText);
                float a = Math.Clamp(MathHelper.SmoothStep(0f, 1f, Math.Clamp(hud.ReactionPopAlpha / 0.25f, 0f, 1f)) * opacity, 0f, 1f);
                float lift = (1f - hud.ReactionPopAlpha) * 20f;
                float sc = hud.ReactionKind switch
                {
                    2 => 1.24f,
                    3 or 4 => 1.12f,
                    _ => 1.06f
                };

                float maxHalfW = sz.X * 0.5f * sc + 16f;
                float clampedX = Math.Clamp(pSc.X, maxHalfW, canvasSize.X - maxHalfW);
                float clampedY = Math.Clamp(pSc.Y - 104f - lift, 42f, canvasSize.Y - 60f);
                Vector2 pos = new(clampedX, clampedY);
                Vector2 orig = sz * 0.5f;

                Color baseFill = hud.ReactionKind switch
                {
                    2 => new Color(255, 226, 110), // < 205 мс — яркое золото!
                    1 => new Color(110, 246, 255), // <= 232 мс — яркий циан!
                    3 or 4 => new Color(255, 68, 96), // LATE — яркий алый!
                    _ => new Color(255, 138, 64)   // EARLY / FAKEOUT — оранжево-красный!
                };
                Color fill = (whiteMode ? Color.White : baseFill) * a;
                Color outCol = new Color(4, 2, 8) * (0.98f * a);

                if (!whiteMode)
                {
                    sb.Draw(bloom, pos, null, Emission(baseFill, 0.36f * a),
                        0f, bloomOrig, new Vector2((sz.X * sc * 1.55f) / bloom.Width, 38f / bloom.Height), SpriteEffects.None, 0f);
                }

                sb.DrawString(font, msText, pos + new Vector2(-1.8f, 0f), outCol, 0f, orig, sc, SpriteEffects.None, 0f);
                sb.DrawString(font, msText, pos + new Vector2(1.8f, 0f), outCol, 0f, orig, sc, SpriteEffects.None, 0f);
                sb.DrawString(font, msText, pos + new Vector2(0f, -1.8f), outCol, 0f, orig, sc, SpriteEffects.None, 0f);
                sb.DrawString(font, msText, pos + new Vector2(0f, 1.8f), outCol, 0f, orig, sc, SpriteEffects.None, 0f);
                sb.DrawString(font, msText, pos, fill, 0f, orig, sc, SpriteEffects.None, 0f);
            }
        }
    }

    private static void DrawTremblingLine(
        SpriteBatch sb,
        DynamicSpriteFont font,
        string text,
        Vector2 centerPos,
        float scale,
        float jitterAmp,
        Color fill,
        Color outline,
        float time,
        float seedOffset)
    {
        float totalW = font.MeasureString(text).X * scale;
        float x = centerPos.X - totalW * 0.5f;
        float y = centerPos.Y;
        float tickStep = MathF.Floor(time * 48f);

        for (int i = 0; i < text.Length; i++)
        {
            string ch = text.Substring(i, 1);
            float adv = font.MeasureString(ch).X * scale;
            if (ch != " ")
            {
                float hX = Hash01(tickStep * 13.7f + i * 7.3f + seedOffset) * 2f - 1f;
                float hY = Hash01(tickStep * 19.1f + i * 11.9f + seedOffset + 5.2f) * 2f - 1f;
                Vector2 p = new(x + hX * jitterAmp, y + hY * jitterAmp);

                sb.DrawString(font, ch, p + new Vector2(-1.5f, 0f), outline, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, ch, p + new Vector2(1.5f, 0f), outline, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, ch, p + new Vector2(0f, -1.5f), outline, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, ch, p + new Vector2(0f, 1.5f), outline, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                sb.DrawString(font, ch, p, fill, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }
            x += adv;
        }
    }

    private static void DrawPhase3DashConstellations(
        SpriteBatch sb,
        ReadOnlySpan<Phase3DashConstellationSnapshot> traces,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        Texture2D ribbon = SoftBeamRibbon;
        Texture2D diamond = SoftSharpDiamond;
        Texture2D bloom = SoftBloomCircle;
        Vector2 ribOrig = new(0f, ribbon.Height * 0.5f);
        Vector2 diamOrig = diamond.Size() * 0.5f;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        Color feintGlow = new(156, 178, 255);
        Color feintMid = new(218, 228, 255);
        Color lungeGlow = new(255, 28, 64);
        Color lungeMid = new(255, 198, 126);

        Span<Vector2> spine = stackalloc Vector2[6];

        for (int tIdx = 0; tIdx < traces.Length; tIdx++)
        {
            ref readonly Phase3DashConstellationSnapshot tr = ref traces[tIdx];
            float life01 = Math.Clamp(tr.Life01, 0f, 1f);
            if (life01 >= 0.995f)
                continue;

            float fadeIn = MathHelper.SmoothStep(0f, 1f, Math.Clamp(life01 / 0.07f, 0f, 1f));
            float fadeOut = MathF.Pow(1f - life01, 1.48f);
            float a = fadeIn * fadeOut * opacity;
            if (a <= 0.02f)
                continue;

            Vector2 pStart = Vector2.Transform(tr.StartWorld - Main.screenPosition, view) + pad;
            Vector2 pEnd = Vector2.Transform(tr.EndWorld - Main.screenPosition, view) + pad;
            Vector2 delta = pEnd - pStart;
            float totalLen = delta.Length();
            if (totalLen < 24f || totalLen > 3200f)
                continue;

            Vector2 axis = delta / totalLen;
            Vector2 perp = new(-axis.Y, axis.X);

            int starCount = totalLen > 480f ? 6 : (totalLen > 240f ? 5 : 4);
            float jitterAmp = Math.Clamp(totalLen * 0.11f, 18f, 54f);

            for (int k = 0; k < starCount; k++)
            {
                float u = k / (float)(starCount - 1);
                float sideJitter = (k == 0 || k == starCount - 1)
                    ? 0f
                    : ((Hash01(tr.Seed * 7.3f + k * 19.1f) - 0.5f) * 2f * jitterAmp);
                if (k > 0 && k < starCount - 1 && MathF.Abs(sideJitter) < jitterAmp * 0.35f)
                    sideJitter = ((k & 1) == 0 ? 1f : -1f) * jitterAmp * 0.55f;

                spine[k] = pStart + axis * (totalLen * u) + perp * sideJitter;
            }

            Color glowCol = tr.IsLunge ? lungeGlow : feintGlow;
            Color midCol = tr.IsLunge ? lungeMid : feintMid;
            float baseLineW = tr.IsLunge ? 4.4f : 2.9f;
            float baseStarSz = tr.IsLunge ? 24f : 16f;
            float twinkle = 0.84f + 0.16f * MathF.Sin(time * 12f + tr.Seed);

            for (int k = 0; k < starCount - 1; k++)
            {
                Vector2 seg = spine[k + 1] - spine[k];
                float len = seg.Length();
                if (len < 2f) continue;
                float rot = seg.ToRotation();
                float w = baseLineW * (0.65f + 0.35f * fadeOut);

                sb.Draw(ribbon, spine[k], null, Emission(glowCol, (tr.IsLunge ? 0.52f : 0.34f) * a * twinkle),
                    rot, ribOrig, new Vector2((len + 2f) / ribbon.Width, (w * 3.1f) / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, spine[k], null, Emission(midCol, (tr.IsLunge ? 0.88f : 0.72f) * a),
                    rot, ribOrig, new Vector2((len + 1f) / ribbon.Width, w / ribbon.Height), SpriteEffects.None, 0f);
                sb.Draw(ribbon, spine[k], null, Emission(Color.White, (tr.IsLunge ? 0.82f : 0.58f) * a),
                    rot, ribOrig, new Vector2(len / ribbon.Width, (w * 0.38f) / ribbon.Height), SpriteEffects.None, 0f);
            }

            for (int k = 1; k < starCount - 1; k++)
            {
                if (Hash01(tr.Seed * 13.7f + k * 23.3f) > 0.72f)
                    continue;

                float branchSide = ((k + (int)tr.Seed) & 1) == 0 ? 1f : -1f;
                float branchLen = MathHelper.Lerp(32f, 78f, Hash01(tr.Seed * 5.9f + k * 11.7f));
                float branchAlong = (Hash01(tr.Seed * 3.1f + k * 7.7f) - 0.5f) * 44f;
                Vector2 bPt = spine[k] + perp * (branchSide * branchLen) + axis * branchAlong;

                Vector2 bSeg = bPt - spine[k];
                float bLen = bSeg.Length();
                if (bLen > 4f)
                {
                    float bRot = bSeg.ToRotation();
                    float bw = baseLineW * 0.65f;
                    sb.Draw(ribbon, spine[k], null, Emission(glowCol, 0.28f * a),
                        bRot, ribOrig, new Vector2(bLen / ribbon.Width, (bw * 2.6f) / ribbon.Height), SpriteEffects.None, 0f);
                    sb.Draw(ribbon, spine[k], null, Emission(midCol, 0.62f * a),
                        bRot, ribOrig, new Vector2(bLen / ribbon.Width, bw / ribbon.Height), SpriteEffects.None, 0f);
                }

                float bSz = baseStarSz * 0.74f * (0.75f + 0.25f * twinkle);
                sb.Draw(bloom, bPt, null, Emission(glowCol, 0.34f * a),
                    0f, bloomOrig, (bSz * 1.45f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, bPt, null, Emission(Color.White, 0.90f * a),
                    0f, diamOrig, new Vector2(bSz / diamond.Width, (bSz * 0.20f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, bPt, null, Emission(Color.White, 0.90f * a),
                    MathHelper.PiOver2, diamOrig, new Vector2(bSz / diamond.Width, (bSz * 0.20f) / diamond.Height), SpriteEffects.None, 0f);
            }

            for (int k = 0; k < starCount; k++)
            {
                Vector2 pt = spine[k];
                if (pt.X < -80f || pt.X > canvasSize.X + 80f || pt.Y < -80f || pt.Y > canvasSize.Y + 80f)
                    continue;

                bool isAnchor = k == 0 || k == starCount - 1;
                float sz = baseStarSz * (isAnchor ? 1.18f : 0.92f) * (0.82f + 0.18f * MathF.Sin(time * 10f + tr.Seed + k));
                float spin = time * 1.4f + tr.Seed + k * 0.6f;

                sb.Draw(bloom, pt, null, Emission(glowCol, (tr.IsLunge ? 0.54f : 0.36f) * a),
                    0f, bloomOrig, (sz * 1.65f) / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, pt, null, Emission(midCol, 0.92f * a),
                    spin, diamOrig, new Vector2((sz * 0.72f) / diamond.Width, (sz * 0.14f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pt, null, Emission(Color.White, 0.98f * a),
                    0f, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.20f) / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, pt, null, Emission(Color.White, 0.98f * a),
                    MathHelper.PiOver2, diamOrig, new Vector2(sz / diamond.Width, (sz * 0.20f) / diamond.Height), SpriteEffects.None, 0f);
            }
        }
    }

    private static void DrawPhase3ScreenEdgeBarrier(
        SpriteBatch sb,
        in Phase3VoidBoundsSnapshot bounds,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = SoftBloomCircle;
        Vector2 bloomOrig = bloom.Size() * 0.5f;

        Color edgeCol = bounds.WhiteIaijutsuMode ? Color.White : new Color(220, 26, 58);

        float baseA = (0.14f + 0.16f * Math.Clamp(bounds.GlyphRedFlash, 0f, 1f)) * opacity;
        sb.Draw(pixel, new Rectangle(0, 0, (int)canvasSize.X, 2), Emission(edgeCol, baseA));
        sb.Draw(pixel, new Rectangle(0, (int)canvasSize.Y - 2, (int)canvasSize.X, 2), Emission(edgeCol, baseA));
        sb.Draw(pixel, new Rectangle(0, 0, 2, (int)canvasSize.Y), Emission(edgeCol, baseA));
        sb.Draw(pixel, new Rectangle((int)canvasSize.X - 2, 0, 2, (int)canvasSize.Y), Emission(edgeCol, baseA));

        Vector2 pSc = Vector2.Transform(bounds.PlayerWorld - Main.screenPosition, view) + pad;
        const float triggerDist = 140f;

        float dLeft = Math.Clamp(1f - pSc.X / triggerDist, 0f, 1f);
        float dRight = Math.Clamp(1f - (canvasSize.X - pSc.X) / triggerDist, 0f, 1f);
        float dTop = Math.Clamp(1f - pSc.Y / triggerDist, 0f, 1f);
        float dBot = Math.Clamp(1f - (canvasSize.Y - pSc.Y) / triggerDist, 0f, 1f);

        if (dLeft > 0.02f)
            sb.Draw(bloom, new Vector2(0f, Math.Clamp(pSc.Y, 0f, canvasSize.Y)), null, Emission(edgeCol, 0.55f * dLeft * opacity),
                0f, bloomOrig, new Vector2(28f / bloom.Width, (240f * dLeft) / bloom.Height), SpriteEffects.None, 0f);
        if (dRight > 0.02f)
            sb.Draw(bloom, new Vector2(canvasSize.X, Math.Clamp(pSc.Y, 0f, canvasSize.Y)), null, Emission(edgeCol, 0.55f * dRight * opacity),
                0f, bloomOrig, new Vector2(28f / bloom.Width, (240f * dRight) / bloom.Height), SpriteEffects.None, 0f);
        if (dTop > 0.02f)
            sb.Draw(bloom, new Vector2(Math.Clamp(pSc.X, 0f, canvasSize.X), 0f), null, Emission(edgeCol, 0.55f * dTop * opacity),
                0f, bloomOrig, new Vector2((240f * dTop) / bloom.Width, 28f / bloom.Height), SpriteEffects.None, 0f);
        if (dBot > 0.02f)
            sb.Draw(bloom, new Vector2(Math.Clamp(pSc.X, 0f, canvasSize.X), canvasSize.Y), null, Emission(edgeCol, 0.55f * dBot * opacity),
                0f, bloomOrig, new Vector2((240f * dBot) / bloom.Width, 28f / bloom.Height), SpriteEffects.None, 0f);
    }

    private static void DrawPhase3LungeCross(
        SpriteBatch sb,
        in Phase3VoidCrossSnapshot cross,
        Vector2 canvasSize,
        Matrix view,
        Vector2 pad,
        float opacity,
        float time)
    {
        Vector2 sc = Vector2.Transform(cross.MinaWorld - Main.screenPosition, view) + pad;
        if (sc.X < -280f || sc.X > canvasSize.X + 280f || sc.Y < -280f || sc.Y > canvasSize.Y + 280f)
            return;

        float p = Math.Clamp(cross.Progress01, 0f, 1f);
        float appear = MathHelper.SmoothStep(0f, 1f, Math.Clamp(p / 0.16f, 0f, 1f));
        float finalWhite = MathHelper.SmoothStep(0f, 1f, Math.Clamp((p - 0.72f) / 0.28f, 0f, 1f));
        float a = Math.Clamp(appear * opacity, 0f, 1f);
        if (a <= 0.02f)
            return;

        Texture2D bloom = SoftBloomCircle;
        Texture2D shock = SoftShockwaveRing;
        Texture2D diamond = SoftSharpDiamond;
        Vector2 bloomOrig = bloom.Size() * 0.5f;
        Vector2 shockOrig = shock.Size() * 0.5f;
        Vector2 diamOrig = diamond.Size() * 0.5f;

        Color darkInk = cross.IsCloneAzure ? new Color(4, 18, 28) : new Color(10, 0, 12);
        Color primaryCol = cross.IsCloneAzure ? new Color(76, 224, 255) : new Color(255, 18, 52);
        Color endCol = cross.IsCloneAzure ? new Color(235, 252, 255) : new Color(255, 224, 152);
        Color activeGlow = Color.Lerp(primaryCol, endCol, finalWhite * 0.72f);
        Color hotCore = Color.White;

        // Двойные сходящиеся кольца тайминга для эпичного чтения ~285 мс креста
        float ringD = MathHelper.Lerp(215f, 40f, MathF.Pow(p, 1.15f));
        float outerRingD = MathHelper.Lerp(290f, 88f, MathF.Pow(p, 0.90f));
        sb.Draw(bloom, sc, null, Emission(activeGlow, (0.64f + 0.36f * finalWhite) * a),
            0f, bloomOrig, (MathHelper.Lerp(175f, 265f, p)) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, sc, null, Emission(activeGlow, 0.94f * a),
            time * 5.2f, shockOrig, ringD / shock.Width, SpriteEffects.None, 0f);
        sb.Draw(shock, sc, null, Emission(Color.White, 0.54f * a),
            -time * 3.8f, shockOrig, outerRingD / shock.Width, SpriteEffects.None, 0f);

        float aimRot = cross.AimDir.SafeNormalize(Vector2.UnitX).ToRotation();
        float crossRot = MathHelper.Lerp(MathHelper.PiOver4, 0f, MathF.Pow(p, 0.72f));
        float crossLen = MathHelper.Lerp(185f, 355f, MathF.Pow(p, 0.65f)) * (1f + 0.28f * finalWhite);
        float crossThick = MathHelper.Lerp(18f, 28f, p) * (1f + 0.24f * finalWhite);

        DrawSharpCrossFlare(
            screenPos: sc,
            forwardRotation: crossRot,
            progress: 0.14f,
            maxLengthPx: crossLen,
            maxThicknessPx: crossThick,
            darkColor: darkInk,
            glowColor: activeGlow,
            coreColor: hotCore,
            opacity: a,
            crossRatio: 0.95f
        );

        float xLen = crossLen * 0.62f;
        sb.Draw(diamond, sc, null, Emission(activeGlow, 0.90f * a),
            crossRot + MathHelper.PiOver4, diamOrig, new Vector2(xLen / diamond.Width, (crossThick * 0.44f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, sc, null, Emission(activeGlow, 0.90f * a),
            crossRot - MathHelper.PiOver4, diamOrig, new Vector2(xLen / diamond.Width, (crossThick * 0.44f) / diamond.Height), SpriteEffects.None, 0f);

        if (p > 0.42f)
        {
            float lockA = MathHelper.SmoothStep(0f, 1f, (p - 0.42f) / 0.58f) * a;
            Vector2 tipPos = sc + cross.AimDir.SafeNormalize(Vector2.UnitX) * MathHelper.Lerp(58f, 102f, lockA);
            sb.Draw(diamond, tipPos, null, Emission(Color.White, 0.96f * lockA),
                aimRot, diamOrig, new Vector2((104f * lockA) / diamond.Width, 7.5f / diamond.Height), SpriteEffects.None, 0f);
        }
    }
}
