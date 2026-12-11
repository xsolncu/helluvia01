#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace helluvia01.Content.UI;

public static class CustomTooltipRenderer
{
    private const string PrefixTopDivider = "helluvia_TopDivider";
    private const string PrefixBottomDivider = "helluvia_BottomDivider";
    private const string PrefixAbility = "helluvia_Ability_";
    private const string PrefixBody = "helluvia_Body_";
    private const string PrefixBullet = "helluvia_Bullet_";
    private const string PrefixBulletCont = "helluvia_BulletCont_";
    private const string PrefixQuote = "helluvia_Quote_";

    private const float AbilityTextIndent = 22f;
    private const float BulletIndent = 10f;
    private const float BulletContIndent = 20f;

    private static bool _drewTooltipThisFrame;
    private static float _activeCardInnerWidth;

    private readonly record struct LayoutLine(
        TooltipLine Source,
        LineRole Role,
        TextSnippet[] Snippets,
        float IndentX,
        float OffsetY,
        float Height,
        Color BaseColor
    );

    private enum LineRole
    {
        ItemName,
        Vanilla,
        TopDivider,
        BottomDivider,
        AbilityHeader,
        Body,
        Bullet,
        BulletCont,
        Quote
    }

    private static readonly List<LayoutLine> _layoutCache = new(32);

    public static void ResetFrameFlag() => _drewTooltipThisFrame = false;

    public static void BuildTooltips(Mod mod, List<TooltipLine> tooltips, TooltipProfile cfg)
    {
        if (tooltips.Exists(t => t.Mod == mod.Name && t.Name == PrefixTopDivider))
            return;

        // Вставляем наш блок строго перед футером Terraria (цена у торговца, исследование и т.д.)
        int insertIndex = tooltips.FindIndex(t =>
            t.Mod == "Terraria" &&
            t.Name is "Price" or "SpecialPrice" or "JourneyResearch" or "BestiaryNotes" or "OneDropLogo");

        if (insertIndex == -1)
            insertIndex = tooltips.Count;

        var generated = new List<TooltipLine>();

        if (cfg.ShowDivider)
        {
            generated.Add(new TooltipLine(mod, PrefixTopDivider, " ")
            {
                OverrideColor = Color.Transparent
            });
        }

        if (cfg.Entries is { Count: > 0 } entries)
        {
            Player player = Main.LocalPlayer;
            int lineId = 0;

            for (int i = 0; i < entries.Count; i++)
            {
                TooltipEntry entry = entries[i];
                string raw = entry.TextProvider(player);
                string[] subLines = raw.Split('\n');

                for (int s = 0; s < subLines.Length; s++)
                {
                    string prefix = entry.Kind switch
                    {
                        TooltipEntryKind.AbilityHeader => PrefixAbility,
                        TooltipEntryKind.Bullet => s == 0 ? PrefixBullet : PrefixBulletCont,
                        TooltipEntryKind.Quote => PrefixQuote,
                        _ => PrefixBody
                    };

                    string text = entry.Kind == TooltipEntryKind.Bullet && s == 0
                        ? $"• {subLines[s]}"
                        : subLines[s];

                    Color defaultColor = entry.Kind switch
                    {
                        TooltipEntryKind.AbilityHeader => cfg.PrimaryColor,
                        TooltipEntryKind.Quote => Color.Lerp(cfg.PrimaryColor, cfg.HighlightColor, 0.35f),
                        _ => Color.White
                    };

                    generated.Add(new TooltipLine(mod, $"{prefix}{lineId++}", text)
                    {
                        OverrideColor = entry.Color ?? defaultColor
                    });
                }
            }
        }

        if (cfg.ShowDivider)
        {
            generated.Add(new TooltipLine(mod, PrefixBottomDivider, " ")
            {
                OverrideColor = Color.Transparent
            });
        }

        tooltips.InsertRange(insertIndex, generated);
    }

    private static LineRole ResolveRole(Mod mod, TooltipLine line)
    {
        if (line.Mod == "Terraria" && line.Name == "ItemName")
            return LineRole.ItemName;

        if (line.Mod == mod.Name)
        {
            if (line.Name == PrefixTopDivider) return LineRole.TopDivider;
            if (line.Name == PrefixBottomDivider) return LineRole.BottomDivider;
            if (line.Name.StartsWith(PrefixAbility, StringComparison.Ordinal)) return LineRole.AbilityHeader;
            if (line.Name.StartsWith(PrefixBullet, StringComparison.Ordinal)) return LineRole.Bullet;
            if (line.Name.StartsWith(PrefixBulletCont, StringComparison.Ordinal)) return LineRole.BulletCont;
            if (line.Name.StartsWith(PrefixQuote, StringComparison.Ordinal)) return LineRole.Quote;
            if (line.Name.StartsWith(PrefixBody, StringComparison.Ordinal)) return LineRole.Body;
        }

        return LineRole.Vanilla;
    }

    public static bool PreDrawTooltip(Mod mod, Item item, ReadOnlyCollection<TooltipLine> lines, TooltipProfile cfg, ref int x, ref int y)
    {
        if (!cfg.UseCustomCard || lines.Count == 0)
            return true;

        // Блокируем повторную отрисовку карточки, если tModLoader вызвал тултип дважды в одном UI-кадре
        if (_drewTooltipThisFrame)
            return false;
        _drewTooltipThisFrame = true;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        const float padX = 18f;
        const float padTop = 12f;
        const float padBottom = 14f;
        float minLineH = font.LineSpacing * 0.86f;

       _layoutCache.Clear();
        float maxAllowedInnerW = Math.Max(260f, Math.Min(540f, Main.screenWidth - 96f));
        float maxWidth = cfg.ShowDivider ? Math.Min(cfg.DividerWidth, maxAllowedInnerW) : 220f;
        float cursorOffsetY = 0f;
        bool seenFirstAbility = false;
        bool inQuoteBlock = false;

        // ЕДИНЫЙ ПРОХОД ЗАМЕРА И РАСКЛАДКИ С АВТОПЕРЕНОСОМ ШИРОКИХ СТРОК
        for (int i = 0; i < lines.Count; i++)
        {
            TooltipLine line = lines[i];
            if (!line.Visible)
                continue;

            LineRole role = ResolveRole(mod, line);

            if (role == LineRole.TopDivider)
            {
                _layoutCache.Add(new LayoutLine(line, role, Array.Empty<TextSnippet>(), 0f, cursorOffsetY, 22f, Color.White));
                cursorOffsetY += 22f;
                inQuoteBlock = false;
                continue;
            }

            if (role == LineRole.BottomDivider)
            {
                cursorOffsetY += 6f;
                _layoutCache.Add(new LayoutLine(line, role, Array.Empty<TextSnippet>(), 0f, cursorOffsetY, 20f, Color.White));
                cursorOffsetY += 20f;
                inQuoteBlock = false;
                continue;
            }

            if (role == LineRole.AbilityHeader)
            {
                if (seenFirstAbility)
                    cursorOffsetY += 7f;
                seenFirstAbility = true;
                inQuoteBlock = false;
            }
            else if (role == LineRole.Quote)
            {
                if (!inQuoteBlock)
                    cursorOffsetY += 7f;
                inQuoteBlock = true;
            }
            else
            {
                inQuoteBlock = false;
            }

            float indentX = role switch
            {
                LineRole.AbilityHeader => AbilityTextIndent,
                LineRole.Bullet => BulletIndent,
                LineRole.BulletCont => BulletContIndent,
                _ => 0f
            };

            Color baseColor = line.OverrideColor ?? (role == LineRole.ItemName ? cfg.PrimaryColor : Color.White);
            DynamicSpriteFont measureFont = (role == LineRole.ItemName && cfg.CustomTitleFont != null)
                ? cfg.CustomTitleFont
                : font;

            if (role == LineRole.ItemName && cfg.CustomTitleFont != null)
            {
                TextSnippet[] titleSnippets = ChatManager.ParseMessage(line.Text, baseColor).ToArray();
                ChatManager.ConvertNormalSnippets(titleSnippets);
                float exactW = 8f;
                for (int c = 0; c < line.Text.Length; c++)
                    exactW += measureFont.MeasureString(line.Text[c].ToString()).X;

                float lineHeight = Math.Max(measureFont.LineSpacing, measureFont.LineSpacing * 0.9f);
                if (exactW + indentX > maxWidth)
                    maxWidth = Math.Min(maxAllowedInnerW, exactW + indentX);

                _layoutCache.Add(new LayoutLine(line, role, titleSnippets, indentX, cursorOffsetY, lineHeight, baseColor));
                cursorOffsetY += lineHeight + 2f;
                continue;
            }

            // Переносим длинные строки по лимиту maxAllowedInnerW, чтобы тултип никогда не вылезал за экран
            int wrapWidth = Math.Max(160, (int)(maxAllowedInnerW - indentX));
            string[] wrapped = Utils.WordwrapString(line.Text, measureFont, wrapWidth, 12, out int lineAmount);

            for (int w = 0; w <= lineAmount && w < wrapped.Length; w++)
            {
                if (string.IsNullOrEmpty(wrapped[w]))
                    continue;

                float currentIndent = (role == LineRole.Bullet && w > 0) ? BulletContIndent : indentX;
                TextSnippet[] snippets = ChatManager.ParseMessage(wrapped[w], baseColor).ToArray();
                ChatManager.ConvertNormalSnippets(snippets);

                Vector2 size = ChatManager.GetStringSize(measureFont, snippets, Vector2.One);
                float lineHeight = Math.Max(size.Y, minLineH);
                float totalLineW = size.X + currentIndent;

                if (totalLineW > maxWidth)
                    maxWidth = Math.Min(maxAllowedInnerW, totalLineW);

                _layoutCache.Add(new LayoutLine(line, role, snippets, currentIndent, cursorOffsetY, lineHeight, baseColor));
                cursorOffsetY += lineHeight + 2f;
            }
        }
        float boxW = maxWidth + padX * 2f;
        float boxH = cursorOffsetY + padTop + padBottom;

        if (x - padX + boxW > Main.screenWidth - 8)
            x = (int)(Main.screenWidth - 8 - boxW + padX);
        if (y - padTop + boxH > Main.screenHeight - 8)
            y = (int)(Main.screenHeight - 8 - boxH + padTop);
        if (x < (int)padX + 8)
            x = (int)padX + 8;
        if (y < (int)padTop + 8)
            y = (int)padTop + 8;

        Rectangle boxRect = new((int)(x - padX), (int)(y - padTop), (int)boxW, (int)boxH);
        DrawRelicCardPanel(boxRect, cfg);

        // ЕДИНЫЙ ПРОХОД ОТРИСОВКИ ПО ГОТОВОМУ _layoutCache
        for (int i = 0; i < _layoutCache.Count; i++)
        {
            LayoutLine entry = _layoutCache[i];
            int drawY = (int)(y + entry.OffsetY);
            var drawable = new DrawableTooltipLine(entry.Source, i, x, drawY, entry.BaseColor);

            switch (entry.Role)
            {
                case LineRole.ItemName:
                    DrawAnimatedTitle(drawable, cfg);
                    break;

                case LineRole.TopDivider:
                    DrawDivider(drawable, cfg, hasCenterDiamond: true);
                    break;

                case LineRole.BottomDivider:
                    DrawDivider(drawable, cfg, hasCenterDiamond: false);
                    break;

                case LineRole.AbilityHeader:
                    DrawAbilityBlockDecor(drawable, cfg);
                    DrawSnippets(font, entry.Snippets, x + entry.IndentX, drawY);
                    break;

                case LineRole.Quote:
                    DrawQuoteDecor(drawable, cfg);
                    DrawSnippets(font, entry.Snippets, x + entry.IndentX, drawY);
                    break;

                default:
                    DrawSnippets(font, entry.Snippets, x + entry.IndentX, drawY);
                    break;
            }
        }

        return false;
    }

    private static void DrawSnippets(DynamicSpriteFont font, TextSnippet[] snippets, float drawX, float drawY)
    {
        ChatManager.DrawColorCodedStringWithShadow(
            Main.spriteBatch,
            font,
            snippets,
            new Vector2(drawX, drawY),
            0f,
            Vector2.Zero,
            Vector2.One,
            out _,
            -1f
        );
    }
    private static void DrawRelicCardPanel(Rectangle rect, TooltipProfile cfg)
    {
        if (cfg.IsDiabolicalCard)
        {
            DrawDiabolicalVoidCardPanel(rect, cfg);
            return;
        }
        SpriteBatch sb = Main.spriteBatch;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        float time = Main.GlobalTimeWrappedHourly;

        Color bgDeep = cfg.CardBackground ?? Color.Lerp(new Color(8, 4, 10), cfg.DarkColor, 0.42f) * 0.96f;
        Color outerShadow = Color.Black * 0.78f;

        sb.Draw(pixel, new Rectangle(rect.X - 3, rect.Y - 3, rect.Width + 6, rect.Height + 6), outerShadow);
        sb.Draw(pixel, rect, bgDeep);

        Vector2 center = new(rect.Center.X, rect.Center.Y);

        sb.Draw(
            bloom,
            new Vector2(center.X, rect.Y + 18f),
            null,
            EffectDrawing.Emission(cfg.PrimaryColor, 0.24f),
            0f,
            bloom.Size() * 0.5f,
            new Vector2((rect.Width * 0.95f) / bloom.Width, 80f / bloom.Height),
            SpriteEffects.None,
            0f
        );

        sb.Draw(
            bloom,
            new Vector2(center.X, rect.Bottom - 10f),
            null,
            EffectDrawing.Emission(cfg.DarkColor, 0.35f),
            0f,
            bloom.Size() * 0.5f,
            new Vector2((rect.Width * 0.95f) / bloom.Width, 60f / bloom.Height),
            SpriteEffects.None,
            0f
        );

        if (cfg.ShowRuneWatermark)
        {
            Texture2D runeRing = EffectDrawing.SeraphicRuneRing;
            // Вписываем кольцо строго внутрь карточки, чтобы не вылезало за границы без ScissorRectangle
            float ringDiam = Math.Min(rect.Width, rect.Height) * 0.82f;
            float ringScale = ringDiam / runeRing.Width;
            float spin = time * cfg.WatermarkSpinSpeed;

            sb.Draw(
                runeRing,
                center,
                null,
                EffectDrawing.Emission(cfg.PrimaryColor, 0.085f),
                spin,
                runeRing.Size() * 0.5f,
                ringScale,
                SpriteEffects.None,
                0f
            );

            sb.Draw(
                runeRing,
                center,
                null,
                EffectDrawing.Emission(cfg.HighlightColor, 0.055f),
                -spin * 0.65f,
                runeRing.Size() * 0.5f,
                ringScale * 0.72f,
                SpriteEffects.None,
                0f
            );
        }

        for (int i = 0; i < 12; i++)
        {
            float seed = i * 2.13f;
            float life = (time * (0.28f + (i % 3) * 0.09f) + seed) % 1f;
            float alpha = MathF.Sin(life * MathHelper.Pi) * 0.24f;
            float px = rect.X + 14f + ((i * 53 + (int)(MathF.Sin(time + seed) * 14f)) % Math.Max(20, rect.Width - 28));
            float py = rect.Bottom - 8f - life * (rect.Height - 16f);
            float pSize = (6f + (i % 3) * 3f) / bloom.Width;

            sb.Draw(bloom, new Vector2(px, py), null, EffectDrawing.Emission(cfg.PrimaryColor, alpha),
                0f, bloom.Size() * 0.5f, pSize, SpriteEffects.None, 0f);
        }

        Color borderDark = Color.Lerp(Color.Black, cfg.DarkColor, 0.85f);
        Color borderMain = Color.Lerp(cfg.DarkColor, cfg.PrimaryColor, 0.78f);

        DrawRectOutline(sb, pixel, rect, borderDark, 2);
        Rectangle innerRect = new(rect.X + 2, rect.Y + 2, rect.Width - 4, rect.Height - 4);
        DrawRectOutline(sb, pixel, innerRect, borderMain, 1);

        float runnerT = 0.5f + 0.5f * MathF.Sin(time * 2.4f);
        float runnerX = MathHelper.Lerp(rect.X + 28f, rect.Right - 28f, runnerT);
        float streakW = Math.Min(180f, rect.Width * 0.42f);

        sb.Draw(diamond, new Vector2(runnerX, rect.Y + 2f), null, EffectDrawing.Emission(cfg.HighlightColor, 0.75f),
            0f, diamond.Size() * 0.5f, new Vector2(streakW / diamond.Width, 6f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, new Vector2(rect.Right - (runnerX - rect.X), rect.Bottom - 2f), null, EffectDrawing.Emission(cfg.PrimaryColor, 0.65f),
            0f, diamond.Size() * 0.5f, new Vector2(streakW / diamond.Width, 6f / diamond.Height), SpriteEffects.None, 0f);

        if (cfg.ShowCornerFlares)
        {
            Vector2[] corners =
            {
                new(rect.X + 2f, rect.Y + 2f),
                new(rect.Right - 2f, rect.Y + 2f),
                new(rect.X + 2f, rect.Bottom - 2f),
                new(rect.Right - 2f, rect.Bottom - 2f)
            };

            float cornerPulse = 0.85f + 0.15f * MathF.Sin(time * 4.5f);
            for (int c = 0; c < corners.Length; c++)
            {
                Vector2 cp = corners[c];
                sb.Draw(diamond, cp, null, EffectDrawing.Emission(cfg.PrimaryColor, 0.85f * cornerPulse),
                    0f, diamond.Size() * 0.5f, new Vector2(22f / diamond.Width, 4.5f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(diamond, cp, null, EffectDrawing.Emission(cfg.PrimaryColor, 0.85f * cornerPulse),
                    MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2(22f / diamond.Width, 4.5f / diamond.Height), SpriteEffects.None, 0f);
                sb.Draw(bloom, cp, null, EffectDrawing.Emission(cfg.HighlightColor, 0.9f * cornerPulse),
                    0f, bloom.Size() * 0.5f, 8f / bloom.Width, SpriteEffects.None, 0f);
            }
        }
    }

    private static void DrawRectOutline(SpriteBatch sb, Texture2D pixel, Rectangle r, Color color, int thickness)
    {
        sb.Draw(pixel, new Rectangle(r.X, r.Y, r.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(r.X, r.Bottom - thickness, r.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(r.X, r.Y, thickness, r.Height), color);
        sb.Draw(pixel, new Rectangle(r.Right - thickness, r.Y, thickness, r.Height), color);
    }

    private static void DrawAbilityBlockDecor(DrawableTooltipLine line, TooltipProfile cfg)
    {
        SpriteBatch sb = Main.spriteBatch;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;

        float time = Main.GlobalTimeWrappedHourly;
        float wave = 0.5f + 0.5f * MathF.Sin(time * 4.2f + line.Y * 0.08f);
        float lineHeight = line.Font.LineSpacing * line.BaseScale.Y;
        // Геометрический центр глифов MouseText находится на 0.46 от LineSpacing
        float visualCenterY = line.Y + lineHeight * 0.46f;
        float cardWidth = Math.Max(_activeCardInnerWidth, cfg.DividerWidth);

        if (cfg.AbilityCardHighlight)
        {
            float plateW = cardWidth + 8f;
            float plateH = lineHeight * 0.80f;
            float plateTop = visualCenterY - plateH * 0.5f;
            const int cols = 24;
            float colW = plateW / cols;

            for (int c = 0; c < cols; c++)
            {
                float t = c / (float)(cols - 1);
                float fade = MathF.Pow(1f - t, 1.35f);
                Color plateCol = Color.Lerp(Color.Black, cfg.DarkColor, 0.72f) * (0.48f * fade);
                sb.Draw(
                    pixel,
                    new Rectangle((int)(line.X - 6f + c * colW), (int)plateTop, (int)MathF.Ceiling(colW), (int)plateH),
                    plateCol
                );
            }

            Vector2 barCenter = new(line.X - 6f, visualCenterY);
            sb.Draw(
                diamond,
                barCenter,
                null,
                EffectDrawing.Emission(Color.Lerp(cfg.PrimaryColor, cfg.HighlightColor, wave), 0.9f),
                MathHelper.PiOver2,
                diamond.Size() * 0.5f,
                new Vector2(plateH / diamond.Width, 5.5f / diamond.Height),
                SpriteEffects.None,
                0f
            );
        }

        // Четырёхлучевой кристалл строго по центру 22px-отступа перед текстом способности
        Vector2 gemPos = new(line.X + 9f, visualCenterY);
        float gemScale = 1.0f + 0.14f * MathF.Sin(time * 6f + line.Y * 0.1f);

        sb.Draw(bloom, gemPos, null, EffectDrawing.Emission(cfg.PrimaryColor, 0.7f),
            0f, bloom.Size() * 0.5f, (20f * gemScale) / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(diamond, gemPos, null, EffectDrawing.Emission(cfg.HighlightColor, 0.95f),
            0f, diamond.Size() * 0.5f, new Vector2((16f * gemScale) / diamond.Width, (4.8f * gemScale) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, gemPos, null, EffectDrawing.Emission(cfg.HighlightColor, 0.95f),
            MathHelper.PiOver2, diamond.Size() * 0.5f, new Vector2((16f * gemScale) / diamond.Width, (4.8f * gemScale) / diamond.Height), SpriteEffects.None, 0f);
    }

    private static void DrawQuoteDecor(DrawableTooltipLine line, TooltipProfile cfg)
    {
        SpriteBatch sb = Main.spriteBatch;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        float lineHeight = line.Font.LineSpacing * line.BaseScale.Y;
        float pulse = 0.65f + 0.35f * MathF.Sin(Main.GlobalTimeWrappedHourly * 3f);

        Vector2 barPos = new(line.X - 6f, line.Y + lineHeight * 0.46f);
        sb.Draw(
            diamond,
            barPos,
            null,
            EffectDrawing.Emission(cfg.PrimaryColor, 0.72f * pulse),
            MathHelper.PiOver2,
            diamond.Size() * 0.5f,
            new Vector2((lineHeight * 0.82f) / diamond.Width, 4.5f / diamond.Height),
            SpriteEffects.None,
            0f
        );
    }

    private static void DrawAnimatedTitle(DrawableTooltipLine line, TooltipProfile cfg)
    {
        SpriteBatch sb = Main.spriteBatch;
        DynamicSpriteFont font = cfg.CustomTitleFont ?? line.Font;
        string text = line.Text;
        Vector2 basePos = new(line.X, line.Y);
        float time = Main.GlobalTimeWrappedHourly;

        Color auraColor = cfg.AuraColor ?? cfg.PrimaryColor;
        Color outlineColor = cfg.OutlineColor ?? Color.Lerp(Color.Black, cfg.DarkColor, 0.25f);

        // 1. Считаем реальную ширину посимвольной отрисовки и подгоняем масштаб под ширину карточки
        float rawTextW = 0f;
        for (int c = 0; c < text.Length; c++)
            rawTextW += font.MeasureString(text[c].ToString()).X * line.BaseScale.X;

        Vector2 effectiveScale = line.BaseScale;
        if (_activeCardInnerWidth > 40f && rawTextW + 6f > _activeCardInnerWidth)
        {
            float fit = (_activeCardInnerWidth - 6f) / rawTextW;
            effectiveScale *= fit;
            rawTextW *= fit;
        }

        Vector2 titleSize = new(rawTextW, font.LineSpacing * effectiveScale.Y);
        Vector2 titleCenter = basePos + titleSize * 0.5f;

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;

        // 2. Компактная фоновая вспышка, не выходящая за края карточки
        float maxGlowW = _activeCardInnerWidth > 40f
            ? Math.Min(titleSize.X * 1.04f, _activeCardInnerWidth + 10f)
            : titleSize.X * 1.04f;
        float flarePulse = 0.85f + 0.15f * MathF.Sin(time * 4.5f);

        sb.Draw(
            diamond,
            titleCenter,
            null,
            EffectDrawing.Emission(auraColor, 0.36f * flarePulse),
            0f,
            diamond.Size() * 0.5f,
            new Vector2(maxGlowW / diamond.Width, (titleSize.Y * 0.85f) / diamond.Height),
            SpriteEffects.None,
            0f
        );

        // 3. Аура вокруг букв с тем же посимвольным шагом и effectiveScale (без призрачного хвоста)
        float auraPulse = 0.28f + 0.14f * MathF.Sin(time * 5f);
        Color auraEmission = EffectDrawing.Emission(auraColor, auraPulse);
        float auraCursorX = basePos.X;
        for (int i = 0; i < text.Length; i++)
        {
            string ch = text[i].ToString();
            float cw = font.MeasureString(ch).X * effectiveScale.X;
            for (int d = 0; d < 4; d++)
            {
                Vector2 offset = (MathHelper.PiOver2 * d + time * 1.5f).ToRotationVector2() * 1.4f;
                sb.DrawString(font, ch, new Vector2(auraCursorX, basePos.Y) + offset,
                    auraEmission, line.Rotation, line.Origin, effectiveScale, SpriteEffects.None, 0f);
            }
            auraCursorX += cw;
        }

        // 4. Искры над названием (строго в пределах ширины заголовка)
        if (cfg.EmberCount > 0)
        {
            float textWidth = Math.Max(20f, titleSize.X);
            for (int i = 0; i < cfg.EmberCount; i++)
            {
                float phase = i * 1.37f;
                float speed = 1.05f + (i % 4) * 0.22f;
                float life = (time * speed + phase) % 1f;
                float alpha = MathF.Sin(life * MathHelper.Pi) * 0.72f;

                float baseX = ((i + 0.5f) / cfg.EmberCount) * textWidth;
                float x = Math.Clamp(basePos.X + baseX + MathF.Sin(time * 3.2f + phase) * 3.5f, basePos.X, basePos.X + textWidth);
                float y = basePos.Y + titleSize.Y * 0.8f - life * 20f;

                Color emberBase = Color.Lerp(cfg.PrimaryColor, cfg.HighlightColor, 1f - life);
                float glowDiam = (7f + (i % 3) * 2.5f) * (1f - life * 0.4f);

                sb.Draw(bloom, new Vector2(x, y), null, EffectDrawing.Emission(emberBase, alpha * 0.6f),
                    0f, bloom.Size() * 0.5f, glowDiam / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, new Vector2(x, y), null, EffectDrawing.Emission(emberBase, alpha),
                    MathHelper.PiOver2, diamond.Size() * 0.5f,
                    new Vector2((glowDiam * 1.1f) / diamond.Width, (glowDiam * 0.3f) / diamond.Height),
                    SpriteEffects.None, 0f);
            }
        }

        // Посимвольная отрисовка текста с волной и обводкой
        bool isAbyssBlackText = cfg.IsDiabolicalCard;
        float cursorX = basePos.X;
        for (int i = 0; i < text.Length; i++)
        {
            string ch = text[i].ToString();
            float charWidth = font.MeasureString(ch).X * effectiveScale.X;

            float wave = MathF.Sin(time * cfg.WaveSpeed - i * 0.42f);

            Color charColor;
            Color rimColor;
            if (isAbyssBlackText)
            {
                // Глубокая чёрная сердцевина букв
                charColor = new Color(6, 1, 3);
                // Горящая багрово-красная окантовка с пульсацией
                rimColor = wave < 0f
                    ? Color.Lerp(cfg.PrimaryColor, new Color(170, 10, 28), -wave * 0.45f)
                    : Color.Lerp(cfg.PrimaryColor, cfg.HighlightColor, MathF.Pow(wave, 1.4f) * 0.65f);
            }
            else
            {
                charColor = wave < 0f
                    ? Color.Lerp(cfg.PrimaryColor, cfg.DarkColor, -wave * 0.38f)
                    : Color.Lerp(cfg.PrimaryColor, cfg.HighlightColor, MathF.Pow(wave, 1.5f));
                rimColor = outlineColor;
            }

            float bobY = cfg.BobAmplitude > 0f
                ? MathF.Sin(time * (cfg.WaveSpeed + 0.4f) - i * 0.55f) * cfg.BobAmplitude
                : 0f;
            Vector2 charPos = new(cursorX, basePos.Y + bobY);

            if (isAbyssBlackText)
            {
                // Плотная 8-сторонняя красная окантовка + аддитивный ореол
                float rimDist = 1.65f;
                Color rimGlow = EffectDrawing.Emission(rimColor, 0.85f);
                for (int dir = 0; dir < 8; dir++)
                {
                    Vector2 off = (MathHelper.PiOver4 * dir).ToRotationVector2() * rimDist;
                    sb.DrawString(font, ch, charPos + off, rimColor, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);
                    sb.DrawString(font, ch, charPos + off * 1.35f, rimGlow, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);
                }
            }
            else
            {
                sb.DrawString(font, ch, charPos + new Vector2(-1.5f, 0f), rimColor, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);
                sb.DrawString(font, ch, charPos + new Vector2(1.5f, 0f), rimColor, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);
                sb.DrawString(font, ch, charPos + new Vector2(0f, -1.5f), rimColor, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);
                sb.DrawString(font, ch, charPos + new Vector2(0f, 1.5f), rimColor, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);
            }

            sb.DrawString(font, ch, charPos, charColor, line.Rotation, line.Origin, effectiveScale, SpriteEffects.None, 0f);
            cursorX += charWidth;
        }

        // Молния поверх заголовка
        if (cfg.ShowTitleLightning)
        {
            Texture2D star = EffectDrawing.PointedStarRay;
            Vector2 diamondOrigin = diamond.Size() * 0.5f;
            Color boltMain = cfg.PrimaryColor;
            Color boltCore = cfg.LightningCoreColor ?? cfg.HighlightColor;

            int step = (int)(time * 12f);
            const int segments = 10;
            Vector2 prevPt = Vector2.Zero;

            for (int s = 0; s <= segments; s++)
            {
                float t = s / (float)segments;
                float hash = MathF.Sin((s + step * 17) * 127.1f) * 43758.5453f;
                float rand01 = hash - MathF.Floor(hash);

                float envelope = MathF.Sin(t * MathHelper.Pi);
                float offsetY = (rand01 - 0.5f) * titleSize.Y * 0.72f * envelope;
                Vector2 currPt = new(basePos.X + titleSize.X * t, titleCenter.Y + offsetY);

                if (s > 0)
                {
                    Vector2 diff = currPt - prevPt;
                    float len = diff.Length();
                    if (len > 0.5f)
                    {
                        float rot = diff.ToRotation();
                        Vector2 mid = (prevPt + currPt) * 0.5f;
                        float thick = 1.6f * (0.4f + 0.6f * envelope);

                        sb.Draw(
                            diamond, mid, null,
                            EffectDrawing.Emission(boltMain, 0.70f),
                            rot, diamondOrigin,
                            new Vector2((len * 1.25f) / diamond.Width, (thick * 1.5f) / diamond.Height),
                            SpriteEffects.None, 0f
                        );
                        sb.Draw(
                            diamond, mid, null,
                            EffectDrawing.Emission(boltCore, 0.82f),
                            rot, diamondOrigin,
                            new Vector2((len * 1.15f) / diamond.Width, (thick * 0.42f) / diamond.Height),
                            SpriteEffects.None, 0f
                        );
                    }
                }

                prevPt = currPt;
            }

            float starHash = MathF.Sin(step * 41.3f) * 43758.5453f;
            float starPosT = starHash - MathF.Floor(starHash);
            Vector2 sparkPos = new(basePos.X + titleSize.X * starPosT, titleCenter.Y);
            float starPulse = 0.6f + 0.4f * MathF.Sin(time * 24f);

            for (int arm = 0; arm < 2; arm++)
            {
                sb.Draw(
                    star, sparkPos, null,
                    EffectDrawing.Emission(boltCore, 0.85f * starPulse),
                    time * 3f + arm * MathHelper.PiOver2,
                    star.Size() * 0.5f,
                    new Vector2((18f * starPulse) / star.Width, (4.0f * starPulse) / star.Height),
                    SpriteEffects.None, 0f
                );
            }
        }
    }

    private static void DrawDivider(DrawableTooltipLine line, TooltipProfile cfg, bool hasCenterDiamond)
    {
        SpriteBatch sb = Main.spriteBatch;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D starRay = EffectDrawing.PointedStarRay;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        float time = Main.GlobalTimeWrappedHourly;

        float width = Math.Max(_activeCardInnerWidth, cfg.DividerWidth);
        Vector2 center = new(line.X + width * 0.5f, line.Y + 11f);
        float shimmer = 0.85f + 0.15f * MathF.Sin(time * 4.5f);

        sb.Draw(
            diamond,
            center,
            null,
            EffectDrawing.Surface(Color.Lerp(Color.Black, cfg.DarkColor, 0.5f), 0.9f),
            0f,
            diamond.Size() * 0.5f,
            new Vector2((width * 1.02f) / diamond.Width, 9f / diamond.Height),
            SpriteEffects.None,
            0f
        );

        sb.Draw(
            diamond,
            center,
            null,
            EffectDrawing.Emission(cfg.PrimaryColor, 0.95f * shimmer),
            0f,
            diamond.Size() * 0.5f,
            new Vector2(width / diamond.Width, 5.5f / diamond.Height),
            SpriteEffects.None,
            0f
        );

        sb.Draw(
            diamond,
            center,
            null,
            EffectDrawing.Emission(cfg.HighlightColor, 0.9f * shimmer),
            0f,
            diamond.Size() * 0.5f,
            new Vector2((width * 0.86f) / diamond.Width, 2.2f / diamond.Height),
            SpriteEffects.None,
            0f
        );

        if (hasCenterDiamond)
        {
            float pulse = 1.0f + 0.16f * MathF.Sin(time * 5.2f);
            float starSpan = 34f * pulse;
            float starThick = 10f * pulse;

            sb.Draw(bloom, center, null, EffectDrawing.Emission(cfg.PrimaryColor, 0.6f),
                0f, bloom.Size() * 0.5f, (26f * pulse) / bloom.Width, SpriteEffects.None, 0f);

            sb.Draw(starRay, center, null, EffectDrawing.Emission(cfg.HighlightColor, 1.0f),
                0f, starRay.Size() * 0.5f, new Vector2(starSpan / starRay.Width, starThick / starRay.Height), SpriteEffects.None, 0f);
            sb.Draw(starRay, center, null, EffectDrawing.Emission(cfg.HighlightColor, 1.0f),
                MathHelper.PiOver2, starRay.Size() * 0.5f, new Vector2(starSpan / starRay.Width, starThick / starRay.Height), SpriteEffects.None, 0f);
        }
    }
    /// <summary>
/// Универсальная отрисовка карточки с рамкой, рунами, анимированным заголовком и блоками TooltipProfile
/// в произвольном прямоугольнике UI (например, для выбора перков в стиле Noita).
/// </summary>
/// /// <summary>
    /// Вычисляет минимальную необходимую высоту карточки для DrawCustomCard,
    /// чтобы ни одна строка и цитата внизу не обрезались.
    /// </summary>
    public static int MeasureCardHeight(string title, TooltipProfile cfg, int cardWidth, int minHeight = 435)
    {
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        const float padX = 18f;
        const float padTop = 14f;
        float innerWidth = Math.Max(120f, cardWidth - padX * 2f);
        float minLineH = font.LineSpacing * 0.84f;

        float cursorY = padTop;

        DynamicSpriteFont titleFont = cfg.CustomTitleFont ?? font;
        cursorY += Math.Max(titleFont.MeasureString(title).Y, minLineH) + 2f;

        if (cfg.ShowDivider)
            cursorY += 22f;

        if (cfg.Entries is { Count: > 0 } entries)
        {
            Player player = Main.LocalPlayer;
            bool seenFirstAbility = false;
            bool inQuoteBlock = false;

            for (int i = 0; i < entries.Count; i++)
            {
                TooltipEntry entry = entries[i];
                string raw = entry.TextProvider(player);
                string[] paragraphs = raw.Split('\n');

                for (int p = 0; p < paragraphs.Length; p++)
                {
                    float indentX = entry.Kind switch
                    {
                        TooltipEntryKind.AbilityHeader => AbilityTextIndent,
                        TooltipEntryKind.Bullet => BulletIndent,
                        _ => 0f
                    };

                    string baseText = entry.Kind == TooltipEntryKind.Bullet && p == 0
                        ? $"• {paragraphs[p]}"
                        : paragraphs[p];

                    if (entry.Kind == TooltipEntryKind.AbilityHeader)
                    {
                        if (seenFirstAbility) cursorY += 5f;
                        seenFirstAbility = true;
                        inQuoteBlock = false;
                    }
                    else if (entry.Kind == TooltipEntryKind.Quote)
                    {
                        if (!inQuoteBlock) cursorY += 6f;
                        inQuoteBlock = true;
                    }
                    else
                    {
                        inQuoteBlock = false;
                    }

                    string[] visualLines = Utils.WordwrapString(baseText, font, (int)(innerWidth - indentX), 10, out int lineAmount);
                    for (int v = 0; v <= lineAmount && v < visualLines.Length; v++)
                    {
                        if (string.IsNullOrEmpty(visualLines[v]))
                            continue;

                        TextSnippet[] snippets = ChatManager.ParseMessage(visualLines[v], Color.White).ToArray();
                        ChatManager.ConvertNormalSnippets(snippets);
                        cursorY += Math.Max(ChatManager.GetStringSize(font, snippets, Vector2.One).Y, minLineH) + 1f;
                    }
                }
            }
        }

        int totalHeight = (int)MathF.Ceiling(cursorY + (cfg.ShowDivider ? 30f : 16f));
        return Math.Max(minHeight, totalHeight);
    }
public static void DrawCustomCard(Rectangle bounds, string title, TooltipProfile cfg, float hoverGlow = 0f)
{
    DynamicSpriteFont font = FontAssets.MouseText.Value;
    const float padX = 18f;
    const float padTop = 14f;
    float innerWidth = Math.Max(120f, bounds.Width - padX * 2f);
    float minLineH = font.LineSpacing * 0.86f;

    float prevInnerW = _activeCardInnerWidth;
    _activeCardInnerWidth = innerWidth;

    DrawRelicCardPanel(bounds, cfg);

    // Дополнительная золотая/багровая подсветка рамки при наведении курсора
    if (hoverGlow > 0.01f)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Color hoverBorder = EffectDrawing.Emission(cfg.HighlightColor, 0.55f * hoverGlow);
        DrawRectOutline(Main.spriteBatch, pixel, new Rectangle(bounds.X + 1, bounds.Y + 1, bounds.Width - 2, bounds.Height - 2), hoverBorder, 2);
    }

    int drawX = (int)(bounds.X + padX);
    float cursorY = bounds.Y + padTop;

    // 1. Анимированный заголовок карточки
    var titleLine = new TooltipLine(ModContent.GetInstance<helluvia01>(), "ItemName", title)
    {
        OverrideColor = cfg.PrimaryColor
    };
    var titleDrawable = new DrawableTooltipLine(titleLine, 0, drawX, (int)cursorY, cfg.PrimaryColor);
    DrawAnimatedTitle(titleDrawable, cfg);
    DynamicSpriteFont titleFont = cfg.CustomTitleFont ?? font;
    cursorY += Math.Max(titleFont.MeasureString(title).Y, minLineH) + 2f;

    // 2. Верхний разделитель с центральным кристаллом
    if (cfg.ShowDivider)
    {
        var divLine = new TooltipLine(ModContent.GetInstance<helluvia01>(), PrefixTopDivider, " ");
        var divDrawable = new DrawableTooltipLine(divLine, 1, drawX, (int)cursorY, Color.White);
        DrawDivider(divDrawable, cfg, hasCenterDiamond: true);
        cursorY += 22f;
    }

    // 3. Строки из cfg.Entries с переносом по ширине карточки
    if (cfg.Entries is { Count: > 0 } entries)
    {
        Player player = Main.LocalPlayer;
        bool seenFirstAbility = false;
        bool inQuoteBlock = false;
        int lineIdx = 2;

        for (int i = 0; i < entries.Count; i++)
        {
            TooltipEntry entry = entries[i];
            string raw = entry.TextProvider(player);
            string[] paragraphs = raw.Split('\n');

            for (int p = 0; p < paragraphs.Length; p++)
            {
                float indentX = entry.Kind switch
                {
                    TooltipEntryKind.AbilityHeader => AbilityTextIndent,
                    TooltipEntryKind.Bullet => BulletIndent,
                    _ => 0f
                };

                string baseText = entry.Kind == TooltipEntryKind.Bullet && p == 0
                    ? $"• {paragraphs[p]}"
                    : paragraphs[p];

                Color lineColor = entry.Color ?? (entry.Kind switch
                {
                    TooltipEntryKind.AbilityHeader => cfg.PrimaryColor,
                    TooltipEntryKind.Quote => Color.Lerp(cfg.PrimaryColor, cfg.HighlightColor, 0.35f),
                    _ => Color.White
                });

                if (entry.Kind == TooltipEntryKind.AbilityHeader)
                {
                    if (seenFirstAbility) cursorY += 6f;
                    seenFirstAbility = true;
                    inQuoteBlock = false;
                }
                else if (entry.Kind == TooltipEntryKind.Quote)
                {
                    if (!inQuoteBlock) cursorY += 6f;
                    inQuoteBlock = true;
                }
                else
                {
                    inQuoteBlock = false;
                }

                // Перенос длинного текста под ширину карточки (WordwrapString возвращает массив с null-хвостом после lineAmount)
                string[] visualLines = Utils.WordwrapString(baseText, font, (int)(innerWidth - indentX), 10, out int lineAmount);

                for (int v = 0; v <= lineAmount && v < visualLines.Length; v++)
                {
                    if (string.IsNullOrEmpty(visualLines[v]))
                        continue;

                    if (cursorY + minLineH > bounds.Bottom - (cfg.ShowDivider ? 26f : 12f))
                        break;

                    float currentIndent = (entry.Kind == TooltipEntryKind.Bullet && v > 0)
                        ? BulletContIndent
                        : indentX;

                    var dummyLine = new TooltipLine(ModContent.GetInstance<helluvia01>(), $"{PrefixBody}{lineIdx}", visualLines[v])
                    {
                        OverrideColor = lineColor
                    };
                    var drawable = new DrawableTooltipLine(dummyLine, lineIdx++, drawX, (int)cursorY, lineColor);

                    if (entry.Kind == TooltipEntryKind.AbilityHeader && v == 0)
                        DrawAbilityBlockDecor(drawable, cfg);
                    else if (entry.Kind == TooltipEntryKind.Quote)
                        DrawQuoteDecor(drawable, cfg);

                    TextSnippet[] snippets = ChatManager.ParseMessage(visualLines[v], lineColor).ToArray();
                    ChatManager.ConvertNormalSnippets(snippets);
                    DrawSnippets(font, snippets, drawX + currentIndent, cursorY);

                    cursorY += Math.Max(ChatManager.GetStringSize(font, snippets, Vector2.One).Y, minLineH * 0.92f) + 1f;
                }
            }
        }
    }

    // 4. Нижний разделитель у основания карточки
    if (cfg.ShowDivider)
    {
        var botLine = new TooltipLine(ModContent.GetInstance<helluvia01>(), PrefixBottomDivider, " ");
        var botDrawable = new DrawableTooltipLine(botLine, 99, drawX, bounds.Bottom - 24, Color.White);
        DrawDivider(botDrawable, cfg, hasCenterDiamond: false);
    }

    _activeCardInnerWidth = prevInnerW;
}
private static void DrawDiabolicalVoidCardPanel(Rectangle rect, TooltipProfile cfg)
    {
        SpriteBatch sb = Main.spriteBatch;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        float time = Main.GlobalTimeWrappedHourly;

        sb.Draw(pixel, new Rectangle(rect.X - 4, rect.Y - 4, rect.Width + 8, rect.Height + 8), Color.Black * 0.88f);
        sb.Draw(pixel, rect, cfg.CardBackground ?? new Color(4, 1, 2, 250));

        Rectangle prevScissor = sb.GraphicsDevice.ScissorRectangle;
        RasterizerState prevRasterizer = sb.GraphicsDevice.RasterizerState;

        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            new RasterizerState { CullMode = CullMode.None, ScissorTestEnable = true },
            null,
            Main.UIScaleMatrix
        );

        Rectangle screenBounds = new(0, 0, Main.screenWidth, Main.screenHeight);
        Rectangle scaledScissor = new(
            (int)(rect.X * Main.UIScale),
            (int)(rect.Y * Main.UIScale),
            (int)(rect.Width * Main.UIScale),
            (int)(rect.Height * Main.UIScale)
        );
        sb.GraphicsDevice.ScissorRectangle = Rectangle.Intersect(scaledScissor, screenBounds);

        Vector2 center = new(rect.Center.X, rect.Center.Y);

        sb.Draw(bloom, new Vector2(center.X, rect.Y + 20f), null, EffectDrawing.Emission(cfg.PrimaryColor, 0.28f),
            0f, bloom.Size() * 0.5f, new Vector2((rect.Width * 1.1f) / bloom.Width, 95f / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, new Vector2(center.X, rect.Bottom - 16f), null, EffectDrawing.Emission(cfg.DarkColor, 0.45f),
            0f, bloom.Size() * 0.5f, new Vector2((rect.Width * 1.1f) / bloom.Width, 85f / bloom.Height), SpriteEffects.None, 0f);

        float sealRadius = Math.Min(rect.Width, rect.Height) * 0.46f;
        EffectDrawing.DrawDemonicHexSeal(
            sb,
            center,
            sealRadius,
            time * cfg.WatermarkSpinSpeed,
            intensity: 0.13f,
            primaryColor: new Color(165, 12, 34),
            accentColor: new Color(255, 36, 68),
            blackOuterRing: false,
            includePentagram: true
        );

        for (int i = 0; i < 11; i++)
        {
            float hx = ((i * 73 + 19) % 100) / 100f;
            float hy = ((i * 41 + 53) % 100) / 100f;
            Vector2 starPos = new(
                MathHelper.Lerp(rect.Left + 16f, rect.Right - 16f, hx),
                MathHelper.Lerp(rect.Top + 20f, rect.Bottom - 20f, hy)
            );
            float twinkle = 0.20f + 0.80f * MathF.Pow(0.5f + 0.5f * MathF.Sin(time * 2.6f + i * 1.7f), 2f);
            float starLen = 8f + (i % 3) * 4.5f;

            EffectDrawing.DrawBlackCrimsonStar(
                sb,
                starPos,
                rotation: 0f,
                mainLengthPx: starLen,
                crossLengthPx: starLen,
                thicknessPx: 3.0f,
                intensity: 0.50f * twinkle,
                outerGlowColor: new Color(150, 10, 28),
                rimColor: new Color(255, 42, 72)
            );
        }

        sb.End();
        sb.GraphicsDevice.ScissorRectangle = prevScissor;
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.SamplerStateForCursor,
            DepthStencilState.None,
            prevRasterizer,
            null,
            Main.UIScaleMatrix
        );

        DrawRectOutline(sb, pixel, rect, Color.Black, 2);
        DrawRectOutline(sb, pixel, new Rectangle(rect.X + 2, rect.Y + 2, rect.Width - 4, rect.Height - 4), cfg.PrimaryColor, 1);
        DrawRectOutline(sb, pixel, new Rectangle(rect.X + 4, rect.Y + 4, rect.Width - 8, rect.Height - 8), new Color(110, 8, 24), 1);

        float runnerT = 0.5f + 0.5f * MathF.Sin(time * 2.8f);
        float runnerX = MathHelper.Lerp(rect.X + 32f, rect.Right - 32f, runnerT);
        float streakW = Math.Min(200f, rect.Width * 0.45f);

        sb.Draw(diamond, new Vector2(runnerX, rect.Y + 2f), null, EffectDrawing.Emission(cfg.HighlightColor, 0.85f),
            0f, diamond.Size() * 0.5f, new Vector2(streakW / diamond.Width, 6.5f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, new Vector2(rect.Right - (runnerX - rect.X), rect.Bottom - 2f), null, EffectDrawing.Emission(cfg.PrimaryColor, 0.75f),
            0f, diamond.Size() * 0.5f, new Vector2(streakW / diamond.Width, 6.5f / diamond.Height), SpriteEffects.None, 0f);

        Vector2[] corners =
        {
            new(rect.Left + 1f, rect.Top + 1f),
            new(rect.Right - 1f, rect.Top + 1f),
            new(rect.Left + 1f, rect.Bottom - 1f),
            new(rect.Right - 1f, rect.Bottom - 1f)
        };

        float cornerPulse = 1.0f + 0.10f * MathF.Sin(time * 4.8f);
        for (int c = 0; c < corners.Length; c++)
        {
            EffectDrawing.DrawBlackCrimsonStar(
                sb,
                corners[c],
                rotation: 0f,
                mainLengthPx: 38f * cornerPulse,
                crossLengthPx: 38f * cornerPulse,
                thicknessPx: 10f,
                intensity: 1.0f,
                outerGlowColor: new Color(210, 14, 42),
                rimColor: new Color(255, 65, 95)
            );
        }
    }
    // Методы DrawRelicCardPanel, DrawRectOutline, DrawAbilityBlockDecor,
    // DrawQuoteDecor, DrawAnimatedTitle и DrawDivider остаются без изменений из твоего класса.
}