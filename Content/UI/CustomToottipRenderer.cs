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
        float maxWidth = cfg.ShowDivider ? cfg.DividerWidth : 220f;
        float cursorOffsetY = 0f;
        bool seenFirstAbility = false;
        bool inQuoteBlock = false;

        // ЕДИНЫЙ ПРОХОД ЗАМЕРА И РАСКЛАДКИ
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
            TextSnippet[] snippets = ChatManager.ParseMessage(line.Text, baseColor).ToArray();
            ChatManager.ConvertNormalSnippets(snippets);

            Vector2 size = ChatManager.GetStringSize(font, snippets, Vector2.One);
            float lineHeight = Math.Max(size.Y, minLineH);
            float totalLineW = size.X + indentX;

            if (totalLineW > maxWidth)
                maxWidth = totalLineW;

            _layoutCache.Add(new LayoutLine(line, role, snippets, indentX, cursorOffsetY, lineHeight, baseColor));
            cursorOffsetY += lineHeight + 2f;
        }

        _activeCardInnerWidth = maxWidth;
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
        DynamicSpriteFont font = line.Font;
        string text = line.Text;
        Vector2 basePos = new(line.X, line.Y);
        float time = Main.GlobalTimeWrappedHourly;

        Color auraColor = cfg.AuraColor ?? cfg.PrimaryColor;
        Color outlineColor = cfg.OutlineColor ?? Color.Lerp(Color.Black, cfg.DarkColor, 0.25f);
        Vector2 titleSize = font.MeasureString(text) * line.BaseScale;
        Vector2 titleCenter = basePos + titleSize * 0.5f;

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;

        // Фоновая вспышка за заголовком
        float flarePulse = 0.85f + 0.15f * MathF.Sin(time * 4.5f);
        sb.Draw(
            diamond,
            titleCenter,
            null,
            EffectDrawing.Emission(auraColor, 0.52f * flarePulse),
            0f,
            diamond.Size() * 0.5f,
            new Vector2((titleSize.X * 1.45f) / diamond.Width, (titleSize.Y * 1.2f) / diamond.Height),
            SpriteEffects.None,
            0f
        );

        // Аура вокруг букв (рисуем в том же SpriteBatch через Emission с A = 0, без sb.End/Begin)
        float auraPulse = 0.42f + 0.20f * MathF.Sin(time * 5f);
        Color auraEmission = EffectDrawing.Emission(auraColor, auraPulse);
        for (int d = 0; d < 4; d++)
        {
            Vector2 offset = (MathHelper.PiOver2 * d + time * 1.5f).ToRotationVector2() * 2.0f;
            ChatManager.DrawColorCodedString(sb, font, text, basePos + offset,
                auraEmission, line.Rotation, line.Origin, line.BaseScale);
        }

        // Искры над названием
        if (cfg.EmberCount > 0)
        {
            float textWidth = Math.Max(20f, titleSize.X);
            for (int i = 0; i < cfg.EmberCount; i++)
            {
                float phase = i * 1.37f;
                float speed = 1.05f + (i % 4) * 0.22f;
                float life = (time * speed + phase) % 1f;
                float alpha = MathF.Sin(life * MathHelper.Pi) * 0.85f;

                float baseX = ((i + 0.5f) / cfg.EmberCount) * textWidth;
                float x = basePos.X + baseX + MathF.Sin(time * 3.2f + phase) * 5.5f;
                float y = basePos.Y + titleSize.Y * 0.8f - life * 24f;

                Color emberBase = Color.Lerp(cfg.PrimaryColor, cfg.HighlightColor, 1f - life);
                float glowDiam = (9f + (i % 3) * 3f) * (1f - life * 0.4f);

                sb.Draw(bloom, new Vector2(x, y), null, EffectDrawing.Emission(emberBase, alpha * 0.7f),
                    0f, bloom.Size() * 0.5f, glowDiam / bloom.Width, SpriteEffects.None, 0f);
                sb.Draw(diamond, new Vector2(x, y), null, EffectDrawing.Emission(emberBase, alpha),
                    MathHelper.PiOver2, diamond.Size() * 0.5f,
                    new Vector2((glowDiam * 1.2f) / diamond.Width, (glowDiam * 0.35f) / diamond.Height),
                    SpriteEffects.None, 0f);
            }
        }

        // Посимвольная отрисовка текста с волной и обводкой
        float cursorX = basePos.X;
        for (int i = 0; i < text.Length; i++)
        {
            string ch = text[i].ToString();
            float charWidth = font.MeasureString(ch).X * line.BaseScale.X;

            float wave = MathF.Sin(time * cfg.WaveSpeed - i * 0.42f);
            Color charColor = wave < 0f
                ? Color.Lerp(cfg.PrimaryColor, cfg.DarkColor, -wave * 0.38f)
                : Color.Lerp(cfg.PrimaryColor, cfg.HighlightColor, MathF.Pow(wave, 1.5f));

            float bobY = cfg.BobAmplitude > 0f
                ? MathF.Sin(time * (cfg.WaveSpeed + 0.4f) - i * 0.55f) * cfg.BobAmplitude
                : 0f;
            Vector2 charPos = new(cursorX, basePos.Y + bobY);

            sb.DrawString(font, ch, charPos + new Vector2(-1.5f, 0f), outlineColor, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);
            sb.DrawString(font, ch, charPos + new Vector2(1.5f, 0f), outlineColor, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);
            sb.DrawString(font, ch, charPos + new Vector2(0f, -1.5f), outlineColor, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);
            sb.DrawString(font, ch, charPos + new Vector2(0f, 1.5f), outlineColor, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);

            sb.DrawString(font, ch, charPos, charColor, line.Rotation, line.Origin, line.BaseScale, SpriteEffects.None, 0f);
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

    // Методы DrawRelicCardPanel, DrawRectOutline, DrawAbilityBlockDecor,
    // DrawQuoteDecor, DrawAnimatedTitle и DrawDivider остаются без изменений из твоего класса.
}