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
using helluvia01.Content.Mechanics.TinkerWands.Data;
using helluvia01.Content.Mechanics.TinkerWands.Items;
using helluvia01.Content.Mechanics.TinkerWands.Systems;

namespace helluvia01.Content.UI;

public static class CustomTooltipRenderer
{
    public enum CardAmbientStyle : byte
    {
        DiabolicalStars = 0,
        ProfaneEmbers = 1,
        CataclysmicEmbers = 2,
        AngelicMotes = 3,
        AscendantDust = 4,
        HereticInferno = 5
    }

    private const string PrefixTopDivider = "helluvia_TopDivider";
    private const string PrefixBottomDivider = "helluvia_BottomDivider";
    private const string PrefixAbility = "helluvia_Ability_";
    private const string PrefixBody = "helluvia_Body_";
    private const string PrefixBullet = "helluvia_Bullet_";
    private const string PrefixBulletCont = "helluvia_BulletCont_";
    private const string PrefixQuote = "helluvia_Quote_";

    private const string PrefixWandGrid = "helluvia_WandSpellGrid";
    private const int WandGridSlotSize = 32;
    private const int WandGridSlotGap = 4;
    private const int WandGridMaxCols = 13;

    private const float AbilityTextIndent = 22f;
    private const float BulletIndent = 10f;
    private const float BulletContIndent = 20f;
    private const int HeaderIconSize = 32;
    private const int HeaderIconGap = 6;

    private static bool _drewTooltipThisFrame;
    private static float _activeCardInnerWidth;

    private readonly record struct LayoutLine(
        TooltipLine Source,
        LineRole Role,
        TextSnippet[] Snippets,
        float IndentX,
        float OffsetY,
        float Height,
        Color BaseColor,
        bool IsFirstWrappedLine
    );

    private readonly record struct WordPiece(
        string Text,
        Color Color,
        float Scale,
        TextSnippet? AtomicSnippet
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
        Quote,
        WandSpellGrid
    }

    private static readonly List<LayoutLine> _layoutCache = new(32);

    public static void ResetFrameFlag() => _drewTooltipThisFrame = false;

    public static TooltipLine CreateWandSpellGridLine(Mod mod) =>
        new(mod, PrefixWandGrid, " ") { OverrideColor = Color.Transparent };

    /// <summary>
    /// Парсит Terraria-теги (`[c/RRGGBB:...]`, `[i:...]`) ДО переноса строк и переносит готовые `TextSnippet`
    /// строго по реальной видимой ширине шрифта, сохраняя цвет и масштаб на перенесённых строках!
    /// Устраняет баг с разрывом `[c/HEX:...]` посередине строки во всех тултипах и карточках мода.
    /// </summary>
    private static List<TextSnippet[]> WrapParsedSnippets(
        string rawText,
        DynamicSpriteFont font,
        Color baseColor,
        float firstLineMaxW,
        float contLineMaxW,
        int maxLines = 16)
    {
        var result = new List<TextSnippet[]>();
        if (string.IsNullOrEmpty(rawText))
            return result;

        TextSnippet[] parsed = ChatManager.ParseMessage(rawText, baseColor).ToArray();
        ChatManager.ConvertNormalSnippets(parsed);

        if (parsed.Length == 0)
            return result;

        // 1. Разбиваем поток сниппетов на визуальные слова (с сохранением смежных знаков препинания между тегами!)
        //    и разделители-пробелы.
        var tokens = new List<(bool IsSpace, List<WordPiece> Pieces, float Width)>(32);
        var currentWord = new List<WordPiece>(4);

        float MeasurePiece(WordPiece piece)
        {
            if (piece.AtomicSnippet != null)
                return ChatManager.GetStringSize(font, new[] { piece.AtomicSnippet }, Vector2.One).X;
            if (string.IsNullOrEmpty(piece.Text))
                return 0f;
            return font.MeasureString(piece.Text).X * piece.Scale;
        }

        void FlushWord()
        {
            if (currentWord.Count == 0)
                return;
            float w = 0f;
            for (int k = 0; k < currentWord.Count; k++)
                w += MeasurePiece(currentWord[k]);
            tokens.Add((false, new List<WordPiece>(currentWord), w));
            currentWord.Clear();
        }

        for (int i = 0; i < parsed.Length; i++)
        {
            TextSnippet sn = parsed[i];
            if (sn.DeleteWhole || sn.GetType() != typeof(TextSnippet) && !sn.GetType().Name.Contains("Color", StringComparison.Ordinal) && !sn.GetType().Name.Contains("Plain", StringComparison.Ordinal))
            {
                currentWord.Add(new WordPiece(sn.Text ?? string.Empty, sn.Color, sn.Scale, sn));
                continue;
            }

            string text = sn.Text ?? string.Empty;
            if (text.Length == 0)
                continue;

            int pos = 0;
            while (pos < text.Length)
            {
                if (text[pos] == ' ')
                {
                    FlushWord();
                    int start = pos;
                    while (pos < text.Length && text[pos] == ' ')
                        pos++;
                    string spaces = text.Substring(start, pos - start);
                    var spPiece = new WordPiece(spaces, sn.Color, sn.Scale, null);
                    tokens.Add((true, new List<WordPiece> { spPiece }, MeasurePiece(spPiece)));
                }
                else
                {
                    int start = pos;
                    while (pos < text.Length && text[pos] != ' ')
                        pos++;
                    string wordSeg = text.Substring(start, pos - start);
                    currentWord.Add(new WordPiece(wordSeg, sn.Color, sn.Scale, null));
                }
            }
        }
        FlushWord();

        if (tokens.Count == 0)
            return result;

        // 2. Укладываем визуальные слова в строки по реальной ширине без разрыва цветовых тегов
        var linePieces = new List<WordPiece>(16);
        float curW = 0f;

        void CommitLine()
        {
            // Убираем хвостовые пробелы в конце строки
            while (linePieces.Count > 0 && linePieces[^1].AtomicSnippet == null && string.IsNullOrWhiteSpace(linePieces[^1].Text))
                linePieces.RemoveAt(linePieces.Count - 1);

            if (linePieces.Count == 0)
                return;

            // Склеиваем соседние куски одинакового цвета и масштаба для чистого кернинга
            var merged = new List<TextSnippet>(linePieces.Count);
            for (int k = 0; k < linePieces.Count; k++)
            {
                WordPiece wp = linePieces[k];
                if (wp.AtomicSnippet != null)
                {
                    merged.Add(wp.AtomicSnippet);
                }
                else if (merged.Count > 0
                    && !merged[^1].DeleteWhole
                    && merged[^1].GetType() == typeof(TextSnippet)
                    && merged[^1].Color == wp.Color
                    && MathF.Abs(merged[^1].Scale - wp.Scale) < 0.001f)
                {
                    merged[^1].Text += wp.Text;
                }
                else
                {
                    merged.Add(new TextSnippet(wp.Text, wp.Color, wp.Scale));
                }
            }

            result.Add(merged.ToArray());
            linePieces.Clear();
            curW = 0f;
        }

        for (int i = 0; i < tokens.Count; i++)
        {
            var tok = tokens[i];
            float lineLimit = result.Count == 0 ? firstLineMaxW : contLineMaxW;

            if (tok.IsSpace)
            {
                // Не добавляем ведущий пробел в начало новой строки (на 1-й строке сохраняем ведущие пробелы, если они были)
                if (linePieces.Count == 0 && result.Count > 0)
                    continue;
                linePieces.AddRange(tok.Pieces);
                curW += tok.Width;
                continue;
            }

            if (linePieces.Count > 0 && curW + tok.Width > lineLimit && result.Count < maxLines - 1)
                CommitLine();

            linePieces.AddRange(tok.Pieces);
            curW += tok.Width;
        }

        CommitLine();

        if (result.Count == 0)
            result.Add(parsed);

        return result;
    }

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
            if (line.Name == PrefixWandGrid) return LineRole.WandSpellGrid;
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

        // ЕДИНЫЙ ПРОХОД ЗАМЕРА И РАСКЛАДКИ С ТЕГ-БЕЗОПАСНЫМ АВТОПЕРЕНОСОМ ШИРОКИХ СТРОК
        for (int i = 0; i < lines.Count; i++)
        {
            TooltipLine line = lines[i];
            if (!line.Visible)
                continue;

            LineRole role = ResolveRole(mod, line);

            if (role == LineRole.TopDivider)
            {
                _layoutCache.Add(new LayoutLine(line, role, Array.Empty<TextSnippet>(), 0f, cursorOffsetY, 22f, Color.White, true));
                cursorOffsetY += 22f;
                inQuoteBlock = false;
                continue;
            }

            if (role == LineRole.BottomDivider)
            {
                cursorOffsetY += 6f;
                _layoutCache.Add(new LayoutLine(line, role, Array.Empty<TextSnippet>(), 0f, cursorOffsetY, 20f, Color.White, true));
                cursorOffsetY += 20f;
                inQuoteBlock = false;
                continue;
            }

            if (role == LineRole.WandSpellGrid && item.ModItem is NoitaWandBase gridWand)
            {
                gridWand.EnsureInitialized();
                Vector2 gridSize = MeasureWandSpellGrid(gridWand);
                if (gridSize.X > maxWidth)
                    maxWidth = Math.Min(maxAllowedInnerW, gridSize.X);

                cursorOffsetY += 4f;
                _layoutCache.Add(new LayoutLine(line, role, Array.Empty<TextSnippet>(), 0f, cursorOffsetY, gridSize.Y, Color.White, true));
                cursorOffsetY += gridSize.Y + 6f;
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

                _layoutCache.Add(new LayoutLine(line, role, titleSnippets, indentX, cursorOffsetY, lineHeight, baseColor, true));
                cursorOffsetY += lineHeight + 2f;
                continue;
            }

            // Тег-безопасный перенос: парсит [c/HEX:...] ДО переноса, сохраняя цвет на всех строках!
            float firstMaxW = Math.Max(160f, maxAllowedInnerW - indentX);
            float contIndent = role == LineRole.Bullet ? BulletContIndent : indentX;
            float contMaxW = Math.Max(160f, maxAllowedInnerW - contIndent);
            List<TextSnippet[]> wrappedLines = WrapParsedSnippets(line.Text, measureFont, baseColor, firstMaxW, contMaxW, maxLines: 14);

            for (int w = 0; w < wrappedLines.Count; w++)
            {
                TextSnippet[] snippets = wrappedLines[w];
                if (snippets.Length == 0)
                    continue;

                float currentIndent = (role == LineRole.Bullet && w > 0) ? BulletContIndent : indentX;
                Vector2 size = ChatManager.GetStringSize(measureFont, snippets, Vector2.One);
                float lineHeight = Math.Max(size.Y, minLineH);
                float totalLineW = size.X + currentIndent;

                if (totalLineW > maxWidth)
                    maxWidth = Math.Min(maxAllowedInnerW, totalLineW);

                _layoutCache.Add(new LayoutLine(line, role, snippets, currentIndent, cursorOffsetY, lineHeight, baseColor, w == 0));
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
        float prevInnerW = _activeCardInnerWidth;
        _activeCardInnerWidth = maxWidth;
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
                    if (entry.IsFirstWrappedLine)
                        DrawAbilityBlockDecor(drawable, cfg);
                    DrawSnippets(font, entry.Snippets, x + entry.IndentX, drawY);
                    break;

                case LineRole.Quote:
                    DrawQuoteDecor(drawable, cfg);
                    DrawSnippets(font, entry.Snippets, x + entry.IndentX, drawY);
                    break;

                case LineRole.WandSpellGrid:
                    if (item.ModItem is NoitaWandBase drawWand)
                        DrawWandSpellGrid(Main.spriteBatch, drawWand, x, drawY);
                    break;

                default:
                    DrawSnippets(font, entry.Snippets, x + entry.IndentX, drawY);
                    break;
            }
        }
        _activeCardInnerWidth = prevInnerW;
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
            DrawPentagramCardPanel(Main.spriteBatch, rect, (cfg.PrimaryColor, cfg.DarkColor, cfg.HighlightColor),
                cfg.WatermarkSpinSpeed, Main.UIScaleMatrix, Main.SamplerStateForCursor,
                Main.spriteBatch.GraphicsDevice.RasterizerState, embedded: false, background: cfg.CardBackground);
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

    private static void DrawAnimatedTitle(DrawableTooltipLine line, TooltipProfile cfg, float? availableWidth = null)
    {
        SpriteBatch sb = Main.spriteBatch;
        DynamicSpriteFont font = cfg.CustomTitleFont ?? line.Font;
        string text = line.Text;
        Vector2 basePos = new(line.X, line.Y);
        float time = Main.GlobalTimeWrappedHourly;

        Color auraColor = cfg.AuraColor ?? cfg.PrimaryColor;
        Color outlineColor = cfg.OutlineColor ?? Color.Lerp(Color.Black, cfg.DarkColor, 0.25f);

        float rawTextW = 0f;
        for (int c = 0; c < text.Length; c++)
            rawTextW += font.MeasureString(text[c].ToString()).X * line.BaseScale.X;

        Vector2 effectiveScale = line.BaseScale;
        float titleWidth = availableWidth ?? _activeCardInnerWidth;
        if (titleWidth > 40f && rawTextW + 6f > titleWidth)
        {
            float fit = (titleWidth - 6f) / rawTextW;
            effectiveScale *= fit;
            rawTextW *= fit;
        }

        Vector2 titleSize = new(rawTextW, font.LineSpacing * effectiveScale.Y);
        Vector2 titleCenter = basePos + titleSize * 0.5f;

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;

        float maxGlowW = titleWidth > 40f
            ? Math.Min(titleSize.X * 1.04f, titleWidth + 10f)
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
                charColor = new Color(6, 1, 3);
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
                float rimDist = 1.65f * MathF.Min(1f, effectiveScale.X);
                Color rimGlow = EffectDrawing.Emission(rimColor, 0.85f);
                for (int dir = 0; dir < 8; dir++)
                {
                    Vector2 off = (MathHelper.PiOver4 * dir).ToRotationVector2() * rimDist;
                    sb.DrawString(font, ch, charPos + off, rimColor, line.Rotation, line.Origin, effectiveScale, SpriteEffects.None, 0f);
                    sb.DrawString(font, ch, charPos + off * 1.35f, rimGlow, line.Rotation, line.Origin, effectiveScale, SpriteEffects.None, 0f);
                }
            }
            else
            {
                sb.DrawString(font, ch, charPos + new Vector2(-1.5f, 0f), rimColor, line.Rotation, line.Origin, effectiveScale, SpriteEffects.None, 0f);
                sb.DrawString(font, ch, charPos + new Vector2(1.5f, 0f), rimColor, line.Rotation, line.Origin, effectiveScale, SpriteEffects.None, 0f);
                sb.DrawString(font, ch, charPos + new Vector2(0f, -1.5f), rimColor, line.Rotation, line.Origin, effectiveScale, SpriteEffects.None, 0f);
                sb.DrawString(font, ch, charPos + new Vector2(0f, 1.5f), rimColor, line.Rotation, line.Origin, effectiveScale, SpriteEffects.None, 0f);
            }

            sb.DrawString(font, ch, charPos, charColor, line.Rotation, line.Origin, effectiveScale, SpriteEffects.None, 0f);
            cursorX += charWidth;
        }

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

    public static int MeasureCardHeight(string title, TooltipProfile cfg, int cardWidth, int minHeight = 435)
    {
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        const float padX = 18f;
        const float padTop = 14f;
        float innerWidth = Math.Max(120f, cardWidth - padX * 2f);
        float minLineH = font.LineSpacing * 0.84f;

        float cursorY = padTop;

        DynamicSpriteFont titleFont = cfg.CustomTitleFont ?? font;
        cursorY += CardTitleHeight(cfg, titleFont, title, minLineH) + 2f;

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

                    float firstMaxW = Math.Max(80f, innerWidth - indentX);
                    float contMaxW = Math.Max(80f, innerWidth - (entry.Kind == TooltipEntryKind.Bullet ? BulletContIndent : indentX));
                    List<TextSnippet[]> wrappedLines = WrapParsedSnippets(baseText, font, Color.White, firstMaxW, contMaxW, maxLines: 12);
                    for (int v = 0; v < wrappedLines.Count; v++)
                    {
                        if (wrappedLines[v].Length == 0)
                            continue;
                        cursorY += Math.Max(ChatManager.GetStringSize(font, wrappedLines[v], Vector2.One).Y, minLineH) + 1f;
                    }
                }
            }
        }

        int totalHeight = (int)MathF.Ceiling(cursorY + (cfg.ShowDivider ? 30f : 16f));
        return Math.Max(minHeight, totalHeight);
    }

    private static float CardTitleHeight(TooltipProfile cfg, DynamicSpriteFont font, string title, float minLineHeight) =>
        Math.Max(Math.Max(font.MeasureString(title).Y, minLineHeight), cfg.HeaderIcon != null ? HeaderIconSize : 0);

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

        if (hoverGlow > 0.01f)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Color hoverBorder = EffectDrawing.Emission(cfg.HighlightColor, 0.55f * hoverGlow);
            DrawRectOutline(Main.spriteBatch, pixel, new Rectangle(bounds.X + 1, bounds.Y + 1, bounds.Width - 2, bounds.Height - 2), hoverBorder, 2);
        }

        int drawX = (int)(bounds.X + padX);
        float cursorY = bounds.Y + padTop;

        var titleLine = new TooltipLine(ModContent.GetInstance<helluvia01>(), "ItemName", title)
        {
            OverrideColor = cfg.PrimaryColor
        };
        DynamicSpriteFont titleFont = cfg.CustomTitleFont ?? font;
        float titleHeight = CardTitleHeight(cfg, titleFont, title, minLineH);
        int titleInset = 0;
        int titleY = (int)cursorY;
        if (cfg.HeaderIcon is { } icon)
        {
            int iconY = (int)(cursorY + (titleHeight - HeaderIconSize) * 0.5f);
            Rectangle iconBounds = new(drawX, iconY, HeaderIconSize, HeaderIconSize);
            if (iconBounds.Contains(Main.MouseScreen.ToPoint()))
                EffectDrawing.DrawPerkIconPentagram(Main.spriteBatch, iconBounds, cfg.PrimaryColor, cfg.DarkColor, cfg.HighlightColor);
            Main.spriteBatch.Draw(icon.Value, iconBounds, Color.White);
            titleInset = HeaderIconSize + HeaderIconGap;
            titleY += (int)((titleHeight - titleFont.MeasureString(title).Y) * 0.5f);
        }
        var titleDrawable = new DrawableTooltipLine(titleLine, 0, drawX + titleInset, titleY, cfg.PrimaryColor);
        DrawAnimatedTitle(titleDrawable, cfg, innerWidth - titleInset);
        cursorY += titleHeight + 2f;

        if (cfg.ShowDivider)
        {
            var divLine = new TooltipLine(ModContent.GetInstance<helluvia01>(), PrefixTopDivider, " ");
            var divDrawable = new DrawableTooltipLine(divLine, 1, drawX, (int)cursorY, Color.White);
            DrawDivider(divDrawable, cfg, hasCenterDiamond: true);
            cursorY += 22f;
        }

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

                    float firstMaxW = Math.Max(80f, innerWidth - indentX);
                    float contMaxW = Math.Max(80f, innerWidth - (entry.Kind == TooltipEntryKind.Bullet ? BulletContIndent : indentX));
                    List<TextSnippet[]> wrappedLines = WrapParsedSnippets(baseText, font, lineColor, firstMaxW, contMaxW, maxLines: 12);

                    for (int v = 0; v < wrappedLines.Count; v++)
                    {
                        TextSnippet[] snippets = wrappedLines[v];
                        if (snippets.Length == 0)
                            continue;

                        if (cursorY + minLineH > bounds.Bottom - (cfg.ShowDivider ? 26f : 12f))
                            break;

                        float currentIndent = (entry.Kind == TooltipEntryKind.Bullet && v > 0)
                            ? BulletContIndent
                            : indentX;

                        var dummyLine = new TooltipLine(ModContent.GetInstance<helluvia01>(), $"{PrefixBody}{lineIdx}", " ")
                        {
                            OverrideColor = lineColor
                        };
                        var drawable = new DrawableTooltipLine(dummyLine, lineIdx++, drawX, (int)cursorY, lineColor);

                        if (entry.Kind == TooltipEntryKind.AbilityHeader && v == 0)
                            DrawAbilityBlockDecor(drawable, cfg);
                        else if (entry.Kind == TooltipEntryKind.Quote)
                            DrawQuoteDecor(drawable, cfg);

                        DrawSnippets(font, snippets, drawX + currentIndent, cursorY);

                        cursorY += Math.Max(ChatManager.GetStringSize(font, snippets, Vector2.One).Y, minLineH * 0.92f) + 1f;
                    }
                }
            }
        }

        if (cfg.ShowDivider)
        {
            var botLine = new TooltipLine(ModContent.GetInstance<helluvia01>(), PrefixBottomDivider, " ");
            var botDrawable = new DrawableTooltipLine(botLine, 99, drawX, bounds.Bottom - 24, Color.White);
            DrawDivider(botDrawable, cfg, hasCenterDiamond: false);
        }

        _activeCardInnerWidth = prevInnerW;
    }

    private static readonly RasterizerState CardScissor = new() { CullMode = CullMode.None, ScissorTestEnable = true };

    internal static void DrawCardTitle(
        string title,
        int x,
        int y,
        float availableWidth,
        TooltipProfile cfg,
        float scale = 1f,
        DynamicSpriteFont? fallbackFont = null)
    {
        TooltipProfile effectiveCfg = cfg.CustomTitleFont == null && fallbackFont != null
            ? cfg with { CustomTitleFont = fallbackFont }
            : cfg;

        var titleLine = new TooltipLine(ModContent.GetInstance<helluvia01>(), "ItemName", title)
        {
            OverrideColor = effectiveCfg.PrimaryColor
        };
        var drawable = new DrawableTooltipLine(titleLine, 0, x, y, effectiveCfg.PrimaryColor)
        {
            BaseScale = new Vector2(scale)
        };

        float prevInnerW = _activeCardInnerWidth;
        _activeCardInnerWidth = availableWidth;
        DrawAnimatedTitle(drawable, effectiveCfg, availableWidth);
        _activeCardInnerWidth = prevInnerW;
    }

    internal static void DrawCardDivider(int x, int y, float width, TooltipProfile cfg, bool hasCenterDiamond)
    {
        var divLine = new TooltipLine(ModContent.GetInstance<helluvia01>(), PrefixTopDivider, " ");
        var drawable = new DrawableTooltipLine(divLine, 1, x, y, Color.White);

        float prevInnerW = _activeCardInnerWidth;
        _activeCardInnerWidth = width;
        DrawDivider(drawable, cfg, hasCenterDiamond);
        _activeCardInnerWidth = prevInnerW;
    }

    internal static void DrawCardAbilityHeader(int x, int y, float innerWidth, TooltipProfile cfg)
    {
        var line = new TooltipLine(ModContent.GetInstance<helluvia01>(), PrefixAbility + "0", " ");
        var drawable = new DrawableTooltipLine(line, 2, x, y, cfg.PrimaryColor);

        float prevInnerW = _activeCardInnerWidth;
        _activeCardInnerWidth = innerWidth;
        DrawAbilityBlockDecor(drawable, cfg);
        _activeCardInnerWidth = prevInnerW;
    }

    internal static void DrawCardQuoteDecor(int x, int y, TooltipProfile cfg)
    {
        var line = new TooltipLine(ModContent.GetInstance<helluvia01>(), PrefixQuote + "0", " ");
        var drawable = new DrawableTooltipLine(line, 3, x, y, cfg.PrimaryColor);
        DrawQuoteDecor(drawable, cfg);
    }

    internal static void DrawPentagramCardPanel(
        SpriteBatch sb,
        Rectangle rect,
        (Color Primary, Color Dark, Color Highlight) colors,
        float spinSpeed,
        Matrix transform,
        SamplerState resumeSampler,
        RasterizerState resumeRasterizer,
        bool embedded,
        Color? background = null,
        CardAmbientStyle ambientStyle = CardAmbientStyle.DiabolicalStars,
        int ambientSeed = 0)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float time = Main.GlobalTimeWrappedHourly;
        if (!embedded)
            sb.Draw(pixel, new Rectangle(rect.X - 4, rect.Y - 4, rect.Width + 8, rect.Height + 8), Color.Black * 0.88f);
        sb.Draw(pixel, rect, background ?? new Color(4, 1, 2, 250));

        GraphicsDevice device = sb.GraphicsDevice;
        Rectangle previous = device.ScissorRectangle;
        Vector2 first = Vector2.Transform(new Vector2(rect.Left, rect.Top), transform);
        Vector2 last = Vector2.Transform(new Vector2(rect.Right, rect.Bottom), transform);
        Rectangle clip = new((int)MathF.Floor(first.X), (int)MathF.Floor(first.Y), 0, 0);
        clip.Width = (int)MathF.Ceiling(last.X) - clip.X;
        clip.Height = (int)MathF.Ceiling(last.Y) - clip.Y;
        clip = Rectangle.Intersect(clip, resumeRasterizer.ScissorTestEnable ? previous : device.Viewport.Bounds);
        if (clip.Width <= 0 || clip.Height <= 0)
            return;
        sb.End();
        device.ScissorRectangle = clip;
        sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, CardScissor, null, transform);
        try
        {
            DrawPentagramCardInterior(sb, rect, colors, time, spinSpeed, transform, embedded, ambientStyle, ambientSeed);
            if (embedded)
                DrawPentagramCardFrame(sb, rect, colors, time, embedded);
        }
        finally
        {
            sb.End();
            device.ScissorRectangle = previous;
            sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, resumeSampler, DepthStencilState.None, resumeRasterizer, null, transform);
        }
        if (!embedded)
            DrawPentagramCardFrame(sb, rect, colors, time, embedded);
    }

    private static void DrawPentagramCardInterior(
        SpriteBatch sb,
        Rectangle rect,
        (Color Primary, Color Dark, Color Highlight) colors,
        float time,
        float spinSpeed,
        Matrix transform,
        bool embedded,
        CardAmbientStyle ambientStyle,
        int ambientSeed)
    {
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 center = new(rect.Center.X, rect.Center.Y);
        sb.Draw(bloom, new Vector2(center.X, rect.Y + 20f), null, EffectDrawing.Emission(colors.Primary, embedded ? 0.22f : 0.28f),
            0f, bloom.Size() * 0.5f, new Vector2((rect.Width * 1.1f) / bloom.Width, 95f / bloom.Height), SpriteEffects.None, 0f);
        sb.Draw(bloom, new Vector2(center.X, rect.Bottom - 16f), null, EffectDrawing.Emission(colors.Dark, embedded ? 0.34f : 0.45f),
            0f, bloom.Size() * 0.5f, new Vector2((rect.Width * 1.1f) / bloom.Width, 85f / bloom.Height), SpriteEffects.None, 0f);

        float sealRadius = Math.Min(rect.Width, rect.Height) * 0.46f;
        if (embedded)
            center.X = Math.Min(rect.Right - sealRadius - 7f, center.X + rect.Width * 0.18f);

        EffectDrawing.DrawDemonicHexSeal(
            sb,
            center,
            sealRadius,
            time * spinSpeed,
            intensity: embedded ? 0.28f : 0.13f,
            primaryColor: embedded ? colors.Primary : new Color(165, 12, 34),
            accentColor: embedded ? colors.Highlight : new Color(255, 36, 68),
            blackOuterRing: false,
            transformMatrix: transform,
            rasterizer: CardScissor,
            resumeSampler: SamplerState.LinearClamp
        );

        EffectDrawing.DrawCardWatermarkPentagram(
            sb,
            center,
            sealRadius,
            time * spinSpeed,
            embedded ? colors.Primary : new Color(165, 12, 34),
            colors.Dark,
            embedded ? colors.Highlight : new Color(255, 36, 68),
            embedded ? 0.26f : 0.20f
        );

        if (embedded)
        {
            DrawRarityAmbientParticles(sb, rect, colors.Primary, colors.Highlight, ambientStyle, ambientSeed, intensity: 0.90f);
            return;
        }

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
    }

    internal static void DrawRarityAmbientParticles(
        SpriteBatch sb,
        Rectangle area,
        Color primary,
        Color highlight,
        CardAmbientStyle style,
        int seed,
        float intensity = 1f)
    {
        if (area.Width < 24 || area.Height < 20 || intensity <= 0.01f)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 bOrigin = bloom.Size() * 0.5f;
        Vector2 dOrigin = diamond.Size() * 0.5f;

        bool compact = area.Height < 110;
        float padX = compact ? 12f : 16f;
        float padY = compact ? 8f : 18f;
        float usableW = Math.Max(8f, area.Width - padX * 2f);
        float usableH = Math.Max(8f, area.Height - padY * 2f);

        switch (style)
        {
            case CardAmbientStyle.DiabolicalStars:
            {
                int starCount = compact ? 8 : 16;
                for (int i = 0; i < starCount; i++)
                {
                    float speed = 1.45f + AmbientHash(seed + i * 19) * 1.55f;
                    float offset = AmbientHash(seed + i * 43) * MathHelper.TwoPi;
                    float phase = time * speed + offset;
                    float wave = MathF.Sin(phase);
                    if (wave <= 0f)
                        continue;

                    float twinkle = MathF.Pow(wave, 2.2f);
                    if (twinkle < 0.05f)
                        continue;

                    int cycle = (int)MathF.Floor(phase / MathHelper.TwoPi);
                    float hx = AmbientHash(seed ^ (cycle * 73 + i * 131));
                    float hy = AmbientHash(seed ^ (cycle * 97 + i * 211));
                    Vector2 pos = new(area.Left + padX + hx * usableW, area.Top + padY + hy * usableH);
                    float len = (compact ? 7f : 9f) + (i % 3) * 4.5f;

                    EffectDrawing.DrawBlackCrimsonStar(
                        sb,
                        pos,
                        rotation: 0f,
                        mainLengthPx: len * (0.55f + 0.45f * twinkle),
                        crossLengthPx: len * (0.55f + 0.45f * twinkle),
                        thicknessPx: compact ? 2.6f : 3.2f,
                        intensity: 0.65f * twinkle * intensity,
                        outerGlowColor: primary,
                        rimColor: highlight
                    );
                }

                DrawRisingCardEmbers(sb, area, bloom, diamond, bOrigin, dOrigin, primary, highlight,
                    count: compact ? 5 : 8, baseSpeed: 0.11f, sway: compact ? 4f : 7f, seed: seed + 501, intensity: intensity * 0.65f);
                break;
            }
            case CardAmbientStyle.ProfaneEmbers:
                DrawRisingCardEmbers(sb, area, bloom, diamond, bOrigin, dOrigin, primary, highlight,
                    count: compact ? 10 : 22, baseSpeed: 0.18f, sway: compact ? 5f : 9f, seed: seed + 101, intensity: intensity);
                break;

            case CardAmbientStyle.CataclysmicEmbers:
                DrawRisingCardEmbers(sb, area, bloom, diamond, bOrigin, dOrigin, primary, new Color(255, 232, 150),
                    count: compact ? 12 : 24, baseSpeed: 0.25f, sway: compact ? 7f : 12f, seed: seed + 202, intensity: intensity);
                break;

            case CardAmbientStyle.AngelicMotes:
            {
                DrawRisingCardEmbers(sb, area, bloom, diamond, bOrigin, dOrigin, primary, Color.White,
                    count: compact ? 8 : 16, baseSpeed: 0.12f, sway: compact ? 5f : 8f, seed: seed + 303, intensity: intensity * 0.90f);

                int starCount = compact ? 5 : 10;
                for (int i = 0; i < starCount; i++)
                {
                    float phase = time * (1.2f + AmbientHash(seed + i * 29) * 1.1f) + i * 1.3f;
                    float wave = MathF.Sin(phase);
                    if (wave <= 0f)
                        continue;

                    float twinkle = MathF.Pow(wave, 2.4f);
                    int cycle = (int)MathF.Floor(phase / MathHelper.TwoPi);
                    Vector2 pos = new(
                        area.Left + padX + AmbientHash(seed ^ (cycle * 41 + i * 89)) * usableW,
                        area.Top + padY + AmbientHash(seed ^ (cycle * 67 + i * 113)) * usableH
                    );
                    float len = (compact ? 6.5f : 8.5f) + (i % 3) * 3.5f;

                    EffectDrawing.DrawBlackCrimsonStar(
                        sb, pos, 0f, len * twinkle, len * twinkle, 2.4f,
                        0.55f * twinkle * intensity, primary, Color.White);
                }
                break;
            }
            case CardAmbientStyle.AscendantDust:
                DrawRisingCardEmbers(sb, area, bloom, diamond, bOrigin, dOrigin, primary, highlight,
                    count: compact ? 10 : 20, baseSpeed: 0.14f, sway: compact ? 5f : 7f, seed: seed + 404, intensity: intensity);
                break;

            default:
            {
                DrawRisingCardEmbers(sb, area, bloom, diamond, bOrigin, dOrigin, primary, highlight,
                    count: compact ? 10 : 20, baseSpeed: 0.21f, sway: compact ? 6f : 11f, seed: seed + 606, intensity: intensity);

                int starCount = compact ? 5 : 10;
                for (int i = 0; i < starCount; i++)
                {
                    float phase = time * (1.6f + AmbientHash(seed + i * 23) * 1.3f) + i * 1.1f;
                    float wave = MathF.Sin(phase);
                    if (wave <= 0f)
                        continue;

                    float twinkle = MathF.Pow(wave, 2.3f);
                    int cycle = (int)MathF.Floor(phase / MathHelper.TwoPi);
                    Vector2 pos = new(
                        area.Left + padX + AmbientHash(seed ^ (cycle * 59 + i * 107)) * usableW,
                        area.Top + padY + AmbientHash(seed ^ (cycle * 83 + i * 149)) * usableH
                    );
                    float len = (compact ? 7f : 9f) + (i % 3) * 3.5f;

                    EffectDrawing.DrawBlackCrimsonStar(
                        sb, pos, 0f, len * twinkle, len * twinkle, 2.6f,
                        0.60f * twinkle * intensity, primary, highlight);
                }
                break;
            }
        }
    }

    private static void DrawRisingCardEmbers(
        SpriteBatch sb,
        Rectangle area,
        Texture2D bloom,
        Texture2D diamond,
        Vector2 bOrigin,
        Vector2 dOrigin,
        Color primary,
        Color highlight,
        int count,
        float baseSpeed,
        float sway,
        int seed,
        float intensity)
    {
        float time = Main.GlobalTimeWrappedHourly;
        float minX = area.X + 8f;
        float maxX = area.Right - 8f;
        float topY = area.Y + 6f;
        float bottomY = area.Bottom - 6f;
        float spanW = Math.Max(4f, maxX - minX);

        for (int i = 0; i < count; i++)
        {
            float speed = baseSpeed * (0.65f + 0.80f * AmbientHash(seed + i * 17));
            float phase = AmbientHash(seed + i * 31);
            float progress = (time * speed + phase) % 1f;
            if (progress < 0f)
                progress += 1f;

            float fade = MathF.Sin(progress * MathHelper.Pi);
            float flicker = 0.72f + 0.28f * MathF.Sin(time * (5.5f + i * 0.4f) + i);
            float alpha = fade * flicker * intensity;
            if (alpha < 0.04f)
                continue;

            float baseX = minX + AmbientHash(seed + i * 53) * spanW;
            float drift = MathF.Sin(time * (1.8f + AmbientHash(seed + i * 71) * 1.4f) + i * 2.1f) * sway;
            Vector2 pos = new(Math.Clamp(baseX + drift, minX, maxX), MathHelper.Lerp(bottomY, topY, progress));

            float size = 4.2f + 3.8f * AmbientHash(seed + i * 89);

            sb.Draw(bloom, pos, null, EffectDrawing.Emission(primary, 0.46f * alpha),
                0f, bOrigin, (size * 2.8f) / bloom.Width, SpriteEffects.None, 0f);
            sb.Draw(diamond, pos, null, EffectDrawing.Emission(highlight, 0.88f * alpha),
                MathHelper.PiOver2, dOrigin, new Vector2((size * 1.8f) / diamond.Width, (size * 0.85f) / diamond.Height), SpriteEffects.None, 0f);
        }
    }

    private static float AmbientHash(int n)
    {
        unchecked
        {
            uint x = (uint)n;
            x ^= x >> 16;
            x *= 0x7feb352du;
            x ^= x >> 15;
            x *= 0x846ca68bu;
            x ^= x >> 16;
            return (x & 0x00FFFFFFu) / 16777216f;
        }
    }

    private static void DrawPentagramCardFrame(SpriteBatch sb, Rectangle rect, (Color Primary, Color Dark, Color Highlight) colors, float time, bool embedded)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        DrawRectOutline(sb, pixel, rect, Color.Black, 2);
        DrawRectOutline(sb, pixel, new Rectangle(rect.X + 2, rect.Y + 2, rect.Width - 4, rect.Height - 4), colors.Primary, 1);
        Color inner = embedded ? Color.Lerp(colors.Dark, colors.Primary, 0.40f) : new Color(110, 8, 24);
        DrawRectOutline(sb, pixel, new Rectangle(rect.X + 4, rect.Y + 4, rect.Width - 8, rect.Height - 8), inner, 1);

        float runnerT = 0.5f + 0.5f * MathF.Sin(time * 2.8f);
        float runnerX = MathHelper.Lerp(rect.X + 32f, rect.Right - 32f, runnerT);
        float streakW = Math.Min(200f, rect.Width * 0.45f);

        sb.Draw(diamond, new Vector2(runnerX, rect.Y + 2f), null, EffectDrawing.Emission(colors.Highlight, 0.85f),
            0f, diamond.Size() * 0.5f, new Vector2(streakW / diamond.Width, 6.5f / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, new Vector2(rect.Right - (runnerX - rect.X), rect.Bottom - 2f), null, EffectDrawing.Emission(colors.Primary, 0.75f),
            0f, diamond.Size() * 0.5f, new Vector2(streakW / diamond.Width, 6.5f / diamond.Height), SpriteEffects.None, 0f);

        float cornerPulse = 1.0f + 0.10f * MathF.Sin(time * 4.8f);
        float inset = embedded ? 4f : 1f;
        for (int c = 0; c < 4; c++)
        {
            Vector2 corner = new((c & 1) == 0 ? rect.Left + inset : rect.Right - inset,
                c < 2 ? rect.Top + inset : rect.Bottom - inset);
            EffectDrawing.DrawBlackCrimsonStar(
                sb,
                corner,
                rotation: 0f,
                mainLengthPx: (embedded ? 25f : 38f) * cornerPulse,
                crossLengthPx: (embedded ? 25f : 38f) * cornerPulse,
                thicknessPx: embedded ? 6f : 10f,
                intensity: embedded ? 0.72f : 1.0f,
                outerGlowColor: embedded ? colors.Primary : new Color(210, 14, 42),
                rimColor: embedded ? colors.Highlight : new Color(255, 65, 95)
            );
        }
    }

    private static Vector2 MeasureWandSpellGrid(NoitaWandBase wand)
    {
        int cap = Math.Max(1, wand.SpellSlots.Length);
        int cols = Math.Min(cap, WandGridMaxCols);
        int rows = (cap + WandGridMaxCols - 1) / WandGridMaxCols;

        bool hasAlwaysCast = wand.BaseStats.AlwaysCast != SpellId.None;
        float acOffset = hasAlwaysCast ? (WandGridSlotSize + 12f) : 0f;

        float width = acOffset + cols * WandGridSlotSize + Math.Max(0, cols - 1) * WandGridSlotGap;
        float height = rows * WandGridSlotSize + Math.Max(0, rows - 1) * WandGridSlotGap;
        return new Vector2(width, height);
    }

    private static void DrawWandSpellGrid(SpriteBatch sb, NoitaWandBase wand, float startX, float startY)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        float offsetX = 0f;

        if (wand.BaseStats.AlwaysCast != SpellId.None)
        {
            var acDef = SpellRegistry.Get(wand.BaseStats.AlwaysCast);
            int acItemType = TinkerWandContentSystem.GetSpellItemType(wand.BaseStats.AlwaysCast);
            Rectangle acRect = new((int)startX, (int)startY, WandGridSlotSize, WandGridSlotSize);

            DrawSingleTooltipSpellSlot(sb, pixel, bloom, acRect, acItemType, acDef, labelTop: "AC", isAlwaysCast: true);

            sb.Draw(pixel, new Rectangle(acRect.Right + 5, acRect.Y + 2, 2, WandGridSlotSize - 4), new Color(105, 255, 175, 165));
            offsetX = WandGridSlotSize + 12f;
        }

        int cap = wand.SpellSlots.Length;
        for (int i = 0; i < cap; i++)
        {
            int col = i % WandGridMaxCols;
            int row = i / WandGridMaxCols;

            int sx = (int)(startX + offsetX + col * (WandGridSlotSize + WandGridSlotGap));
            int sy = (int)(startY + row * (WandGridSlotSize + WandGridSlotGap));
            Rectangle slotRect = new(sx, sy, WandGridSlotSize, WandGridSlotSize);

            Item slotItem = wand.SpellSlots[i];
            SpellDefinition? def = (slotItem != null && !slotItem.IsAir && slotItem.ModItem is NoitaSpellItem si)
                ? si.Definition
                : null;
            int itemType = (slotItem != null && !slotItem.IsAir) ? slotItem.type : 0;

            DrawSingleTooltipSpellSlot(sb, pixel, bloom, slotRect, itemType, def, labelTop: (i + 1).ToString(), isAlwaysCast: false);
        }
    }

    private static void DrawSingleTooltipSpellSlot(
        SpriteBatch sb,
        Texture2D pixel,
        Texture2D bloom,
        Rectangle rect,
        int itemType,
        SpellDefinition? def,
        string labelTop,
        bool isAlwaysCast)
    {
        Color borderColor = isAlwaysCast
            ? new Color(105, 255, 175)
            : def?.Category switch
            {
                SpellCategory.Projectile => new Color(175, 115, 255),
                SpellCategory.Modifier => new Color(85, 210, 255),
                SpellCategory.Multicast => new Color(255, 220, 100),
                SpellCategory.Meta => new Color(255, 95, 125),
                _ => new Color(62, 54, 78, 190)
            };

        Color bgColor = def != null
            ? new Color(18, 13, 28, 238)
            : new Color(11, 8, 18, 195);

        sb.Draw(pixel, rect, bgColor);
        DrawRectOutline(sb, pixel, rect, borderColor, 1);

        Color topLabelCol = isAlwaysCast ? new Color(125, 255, 185) : new Color(130, 130, 155, 210);
        Utils.DrawBorderString(sb, labelTop, new Vector2(rect.X + 2, rect.Y + 1), topLabelCol, 0.48f);

        if (def == null || itemType <= 0)
            return;

        Color accent = def.AccentColor;

        sb.Draw(
            bloom,
            rect.Center.ToVector2(),
            null,
            EffectDrawing.Emission(accent, isAlwaysCast ? 0.42f : 0.28f),
            0f,
            bloom.Size() * 0.5f,
            (WandGridSlotSize * 0.92f) / bloom.Width,
            SpriteEffects.None,
            0f
        );

        Main.instance.LoadItem(itemType);
        Main.GetItemDrawFrame(itemType, out Texture2D tex, out Rectangle frame);

        int maxDim = Math.Max(1, Math.Max(frame.Width, frame.Height));
        float iconScale = Math.Min(1f, 18f / maxDim);
        Vector2 iconCenter = rect.Center.ToVector2() + new Vector2(0f, -1f);
        sb.Draw(tex, iconCenter, frame, accent, 0f, frame.Size() * 0.5f, iconScale, SpriteEffects.None, 0f);

        Utils.DrawBorderString(sb, def.ShortCode, new Vector2(rect.X + 2, rect.Bottom - 11), accent, 0.44f);
    }
}
