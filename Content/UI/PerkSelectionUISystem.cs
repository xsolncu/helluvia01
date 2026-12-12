#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.UI.Chat;

namespace helluvia01.Content.UI;

public sealed class PerkSelectionUISystem : ModSystem
{
    private enum CodexRarityFilter : byte
    {
        All = 0,
        Diabolical = 1,
        Angelic = 2,
        Cataclysmic = 3,
        Ascendant = 4,
        Profane = 5,
        Heretic = 6
    }

    private enum ResizeEdge : byte
    {
        None = 0,
        Right = 1,
        Bottom = 2,
        BottomRight = 3
    }

    private const int CardWidth = 316;
    private const int CardHeight = 435;
    private const int CardGap = 28;

    private const int HudIconSize = 36;
    private const int HudIconGap = 8;

    private const int CodexMinWidth = 650;
    private const int CodexMinHeight = 360;

    private static readonly Color HereticPrimary = new(242, 114, 42);
    private static readonly Color HereticDark = new(56, 12, 16);
    private static readonly Color HereticHighlight = new(255, 224, 148);

    private readonly float[] _hoverAnim = new float[6];
    private float _openAnim;

    private bool _codexOpen;
    private bool _onlyOwned;
    private bool _waitMouseReleaseBeforePick;
    private bool _draggingScrollbar;

    private Rectangle _codexBounds;
    private bool _codexBoundsInitialized;
    private bool _draggingWindow;
    private Point _dragMouseOffset;
    private ResizeEdge _resizingEdge;
    private Point _resizeStartMouse;
    private Point _resizeStartSize;

    private CodexRarityFilter _rarityFilter = CodexRarityFilter.All;
    private int _scrollRowOffset;
    private readonly List<PerkDefinition> _sortedBuffer = new(32);
    private readonly List<HereticCovenantDefinition> _hereticBuffer = new(16);

    public override void OnWorldUnload()
    {
        Array.Clear(_hoverAnim, 0, _hoverAnim.Length);
        _openAnim = 0f;
        _codexOpen = false;
        _draggingScrollbar = false;
        _draggingWindow = false;
        _resizingEdge = ResizeEdge.None;
        _codexBoundsInitialized = false;
        _scrollRowOffset = 0;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        int mouseTextIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        if (mouseTextIndex == -1)
            return;

        layers.Insert(mouseTextIndex, new LegacyGameInterfaceLayer(
            "helluvia01: Covenant HUD & Codex",
            delegate
            {
                DrawAllPerkInterfaces(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.UI
        ));
    }

    private void DrawAllPerkInterfaces(SpriteBatch sb)
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active)
            return;

        PerkPlayer perkPlayer = player.GetModPlayer<PerkPlayer>();

        if (!perkPlayer.HasPendingSelection)
            DrawBottomLeftHud(sb, player, perkPlayer);

        if (_codexOpen && !perkPlayer.HasPendingSelection)
        {
            DrawCodexWindow(sb, player, perkPlayer);
        }
        else
        {
            _draggingScrollbar = false;
            _draggingWindow = false;
            _resizingEdge = ResizeEdge.None;
        }

        if (perkPlayer.HasPendingSelection)
        {
            _codexOpen = false;
            DrawPerkSelection(sb, player, perkPlayer);
        }
        else
        {
            _openAnim = 0f;
            _waitMouseReleaseBeforePick = true;
            Array.Clear(_hoverAnim, 0, _hoverAnim.Length);
        }
    }

    // =========================================================================
    // 1. ЛЕВЫЙ НИЖНИЙ HUD АКТИВНЫХ ПЕРКОВ И HERETIC COVENANTS
    // =========================================================================
    private void DrawBottomLeftHud(SpriteBatch sb, Player player, PerkPlayer perkPlayer)
    {
        Point mouse = Main.MouseScreen.ToPoint();
        int rowY = (Main.drawingPlayerChat ? Main.screenHeight - 86 : Main.screenHeight - 24) - HudIconSize;
        int cursorX = 22;

        _sortedBuffer.Clear();
        foreach (var pair in perkPlayer.ActiveStacks)
        {
            if (pair.Value > 0 && PerkRegistry.TryGet(pair.Key, out var perk) && perk != null)
                _sortedBuffer.Add(perk);
        }

        _sortedBuffer.Sort((a, b) =>
        {
            int byRarity = b.Rarity.CompareTo(a.Rarity);
            return byRarity != 0 ? byRarity : string.Compare(a.DisplayName, b.DisplayName, StringComparison.Ordinal);
        });

        _hereticBuffer.Clear();
        IReadOnlyList<HereticCovenantDefinition> allHeretic = HereticCovenantRegistry.All;
        for (int i = 0; i < allHeretic.Count; i++)
        {
            if (perkPlayer.HasHereticCovenant(allHeretic[i].Name))
                _hereticBuffer.Add(allHeretic[i]);
        }

        Rectangle toggleRect = new(cursorX, rowY, HudIconSize, HudIconSize);
        bool toggleHover = toggleRect.Contains(mouse);
        if (toggleHover)
            player.mouseInterface = true;

        DrawCodexToggleButton(sb, toggleRect, _sortedBuffer.Count, toggleHover, _codexOpen);

        if (toggleHover && Main.mouseLeft && Main.mouseLeftRelease)
        {
            _codexOpen = !_codexOpen;
            _scrollRowOffset = 0;
            _draggingScrollbar = false;
            _draggingWindow = false;
            _resizingEdge = ResizeEdge.None;
            SoundEngine.PlaySound(SoundID.MenuTick);
        }

        cursorX += HudIconSize + HudIconGap + 4;

        PerkDefinition? hoveredHudPerk = null;
        HereticCovenantDefinition? hoveredHudCovenant = null;
        Rectangle hoveredHudRect = Rectangle.Empty;

        for (int i = 0; i < _sortedBuffer.Count; i++)
        {
            PerkDefinition perk = _sortedBuffer[i];
            int stacks = perkPlayer.GetStacks(perk.Name);
            Rectangle iconRect = new(cursorX, rowY, HudIconSize, HudIconSize);

            bool hovered = iconRect.Contains(mouse);
            if (hovered)
            {
                player.mouseInterface = true;
                hoveredHudPerk = perk;
                hoveredHudCovenant = null;
                hoveredHudRect = iconRect;
            }

            DrawPerkSigilIcon(sb, iconRect, perk, stacks, owned: true, hovered: hovered);
            cursorX += HudIconSize + HudIconGap;
        }

        // Пробуждённые Heretic Covenants отделяются тонкой вертикальной чертой
        if (_hereticBuffer.Count > 0)
        {
            if (_sortedBuffer.Count > 0)
            {
                Texture2D pixel = TextureAssets.MagicPixel.Value;
                sb.Draw(pixel, new Rectangle(cursorX, rowY + 4, 2, HudIconSize - 8), HereticPrimary * 0.7f);
                cursorX += 8;
            }

            for (int i = 0; i < _hereticBuffer.Count; i++)
            {
                HereticCovenantDefinition cov = _hereticBuffer[i];
                Rectangle iconRect = new(cursorX, rowY, HudIconSize, HudIconSize);

                bool hovered = iconRect.Contains(mouse);
                if (hovered)
                {
                    player.mouseInterface = true;
                    hoveredHudCovenant = cov;
                    hoveredHudPerk = null;
                    hoveredHudRect = iconRect;
                }

                DrawHereticSigilIcon(sb, iconRect, cov, awakened: true, hovered: hovered);
                cursorX += HudIconSize + HudIconGap;
            }
        }

        if (!_codexOpen)
        {
            if (hoveredHudPerk != null)
            {
                int stacks = perkPlayer.GetStacks(hoveredHudPerk.Name);
                int previewStacks = Math.Max(0, stacks - 1);
                TooltipProfile profile = hoveredHudPerk.BuildTooltipProfile(previewStacks, CardWidth - 36f);

                int dynamicH = CustomTooltipRenderer.MeasureCardHeight(hoveredHudPerk.DisplayName, profile, CardWidth, CardHeight);
                int cardX = Math.Clamp(hoveredHudRect.X, 16, Main.screenWidth - CardWidth - 16);
                int cardY = Math.Max(16, hoveredHudRect.Y - dynamicH - 12);
                Rectangle cardRect = new(cardX, cardY, CardWidth, dynamicH);

                CustomTooltipRenderer.DrawCustomCard(cardRect, hoveredHudPerk.DisplayName, profile, hoverGlow: 0.75f);
            }
            else if (hoveredHudCovenant != null)
            {
                TooltipProfile profile = BuildHereticTooltipProfile(hoveredHudCovenant, perkPlayer, CardWidth - 36f);
                int dynamicH = CustomTooltipRenderer.MeasureCardHeight(hoveredHudCovenant.DisplayName, profile, CardWidth, CardHeight);
                int cardX = Math.Clamp(hoveredHudRect.X, 16, Main.screenWidth - CardWidth - 16);
                int cardY = Math.Max(16, hoveredHudRect.Y - dynamicH - 12);
                Rectangle cardRect = new(cardX, cardY, CardWidth, dynamicH);

                CustomTooltipRenderer.DrawCustomCard(cardRect, hoveredHudCovenant.DisplayName, profile, hoverGlow: 0.85f);
            }
        }
    }

    // =========================================================================
    // 2. ОКНО КОДЕКСА ВСЕХ ПЕРКОВ И ВКЛАДКИ HERETIC
    // =========================================================================
    private void EnsureValidCodexBounds()
    {
        const int defaultW = 796;
        const int defaultH = 524;
        const int previewGap = 14;

        int maxAllowedW = Math.Max(CodexMinWidth, Main.screenWidth - 32);
        int maxAllowedH = Math.Max(CodexMinHeight, Main.screenHeight - 32);

        if (!_codexBoundsInitialized)
        {
            int w = Math.Min(defaultW, maxAllowedW);
            int h = Math.Min(defaultH, maxAllowedH);
            int combinedW = w + previewGap + CardWidth;
            int x = Math.Clamp((Main.screenWidth - combinedW) / 2, 16, Math.Max(16, Main.screenWidth - w - 16));
            int y = Math.Clamp((Main.screenHeight - h) / 2, 16, Math.Max(16, Main.screenHeight - h - 16));
            _codexBounds = new Rectangle(x, y, w, h);
            _codexBoundsInitialized = true;
            return;
        }

        int clampedW = Math.Clamp(_codexBounds.Width, CodexMinWidth, maxAllowedW);
        int clampedH = Math.Clamp(_codexBounds.Height, CodexMinHeight, maxAllowedH);
        int clampedX = Math.Clamp(_codexBounds.X, 12, Math.Max(12, Main.screenWidth - clampedW - 12));
        int clampedY = Math.Clamp(_codexBounds.Y, 12, Math.Max(12, Main.screenHeight - clampedH - 12));
        _codexBounds = new Rectangle(clampedX, clampedY, clampedW, clampedH);
    }

    private void UpdateCodexDragAndResize(Point mouse, Rectangle headerDragRect, Rectangle rightEdgeRect, Rectangle bottomEdgeRect, Rectangle cornerGripRect)
    {
        int maxAllowedW = Math.Max(CodexMinWidth, Main.screenWidth - 24);
        int maxAllowedH = Math.Max(CodexMinHeight, Main.screenHeight - 24);

        if (!Main.mouseLeft)
        {
            _draggingWindow = false;
            _resizingEdge = ResizeEdge.None;
            return;
        }

        if (Main.mouseLeftRelease && !_draggingScrollbar)
        {
            if (cornerGripRect.Contains(mouse))
            {
                _resizingEdge = ResizeEdge.BottomRight;
                _resizeStartMouse = mouse;
                _resizeStartSize = new Point(_codexBounds.Width, _codexBounds.Height);
            }
            else if (rightEdgeRect.Contains(mouse))
            {
                _resizingEdge = ResizeEdge.Right;
                _resizeStartMouse = mouse;
                _resizeStartSize = new Point(_codexBounds.Width, _codexBounds.Height);
            }
            else if (bottomEdgeRect.Contains(mouse))
            {
                _resizingEdge = ResizeEdge.Bottom;
                _resizeStartMouse = mouse;
                _resizeStartSize = new Point(_codexBounds.Width, _codexBounds.Height);
            }
            else if (headerDragRect.Contains(mouse))
            {
                _draggingWindow = true;
                _dragMouseOffset = new Point(mouse.X - _codexBounds.X, mouse.Y - _codexBounds.Y);
            }
        }

        if (_draggingWindow)
        {
            int newX = Math.Clamp(mouse.X - _dragMouseOffset.X, 12, Math.Max(12, Main.screenWidth - _codexBounds.Width - 12));
            int newY = Math.Clamp(mouse.Y - _dragMouseOffset.Y, 12, Math.Max(12, Main.screenHeight - _codexBounds.Height - 12));
            _codexBounds.X = newX;
            _codexBounds.Y = newY;
        }
        else if (_resizingEdge != ResizeEdge.None)
        {
            int dx = mouse.X - _resizeStartMouse.X;
            int dy = mouse.Y - _resizeStartMouse.Y;

            if (_resizingEdge is ResizeEdge.Right or ResizeEdge.BottomRight)
            {
                int targetW = Math.Clamp(_resizeStartSize.X + dx, CodexMinWidth, Math.Min(maxAllowedW, Main.screenWidth - _codexBounds.X - 12));
                _codexBounds.Width = targetW;
            }

            if (_resizingEdge is ResizeEdge.Bottom or ResizeEdge.BottomRight)
            {
                int targetH = Math.Clamp(_resizeStartSize.Y + dy, CodexMinHeight, Math.Min(maxAllowedH, Main.screenHeight - _codexBounds.Y - 12));
                _codexBounds.Height = targetH;
            }
        }
    }

    private void DrawCodexWindow(SpriteBatch sb, Player player, PerkPlayer perkPlayer)
    {
        if (Main.keyState.IsKeyDown(Keys.Escape))
        {
            _codexOpen = false;
            _draggingScrollbar = false;
            _draggingWindow = false;
            _resizingEdge = ResizeEdge.None;
            SoundEngine.PlaySound(SoundID.MenuClose);
            return;
        }

        EnsureValidCodexBounds();

        Point mouse = Main.MouseScreen.ToPoint();
        bool shiftHeld = Main.keyState.IsKeyDown(Keys.LeftShift) || Main.keyState.IsKeyDown(Keys.RightShift);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        DynamicSpriteFont font = FontAssets.MouseText.Value;

        Rectangle panelRect = _codexBounds;
        const int previewGap = 14;

        Rectangle cornerGripRect = new(panelRect.Right - 18, panelRect.Bottom - 18, 18, 18);
        Rectangle rightEdgeRect = new(panelRect.Right - 6, panelRect.Y + 42, 8, panelRect.Height - 60);
        Rectangle bottomEdgeRect = new(panelRect.X + 12, panelRect.Bottom - 6, panelRect.Width - 30, 8);

        Rectangle closeRect = new(panelRect.Right - 36, panelRect.Y + 12, 24, 24);
        const string clearLabel = "CLEAR ALL";
        int clearW = (int)(font.MeasureString(clearLabel).X * 0.74f) + 14;
        Rectangle clearRect = new(closeRect.X - 10 - clearW, panelRect.Y + 13, clearW, 22);

        const string rollLabel = "TEST ROLL";
        int rollW = (int)(font.MeasureString(rollLabel).X * 0.74f) + 14;
        Rectangle rollRect = new(clearRect.X - 8 - rollW, panelRect.Y + 13, rollW, 22);

        Rectangle headerDragRect = new(panelRect.X + 6, panelRect.Y + 4, Math.Max(80, rollRect.X - panelRect.X - 12), 38);

        bool isInteractingWithFrame = _draggingWindow || _resizingEdge != ResizeEdge.None || _draggingScrollbar;
        if (panelRect.Contains(mouse) || cornerGripRect.Contains(mouse) || isInteractingWithFrame)
            player.mouseInterface = true;

        UpdateCodexDragAndResize(mouse, headerDragRect, rightEdgeRect, bottomEdgeRect, cornerGripRect);
        panelRect = _codexBounds;

        closeRect = new(panelRect.Right - 36, panelRect.Y + 12, 24, 24);
        clearRect = new(closeRect.X - 10 - clearW, panelRect.Y + 13, clearW, 22);
        rollRect = new(clearRect.X - 8 - rollW, panelRect.Y + 13, rollW, 22);
        cornerGripRect = new(panelRect.Right - 18, panelRect.Bottom - 18, 18, 18);

        Color frameAccent = _rarityFilter switch
        {
            CodexRarityFilter.Diabolical => GetRarityColor(PerkRarity.Diabolical),
            CodexRarityFilter.Angelic => GetRarityColor(PerkRarity.Angelic),
            CodexRarityFilter.Cataclysmic => GetRarityColor(PerkRarity.Cataclysmic),
            CodexRarityFilter.Ascendant => GetRarityColor(PerkRarity.Ascendant),
            CodexRarityFilter.Profane => GetRarityColor(PerkRarity.Profane),
            CodexRarityFilter.Heretic => HereticPrimary,
            _ => new Color(215, 28, 56)
        };

        // Подложка и двойная оккультная рамка
        sb.Draw(pixel, new Rectangle(panelRect.X - 4, panelRect.Y - 4, panelRect.Width + 8, panelRect.Height + 8), Color.Black * 0.86f);
        sb.Draw(pixel, panelRect, new Color(10, 4, 12) * 0.97f);
        DrawRectOutline(sb, pixel, panelRect, Color.Lerp(Color.Black, frameAccent, 0.32f), 2);
        DrawRectOutline(sb, pixel, new Rectangle(panelRect.X + 2, panelRect.Y + 2, panelRect.Width - 4, panelRect.Height - 4), frameAccent * 0.88f, 1);

        if (_draggingWindow || headerDragRect.Contains(mouse))
        {
            sb.Draw(pixel, new Rectangle(panelRect.X + 3, panelRect.Y + 3, panelRect.Width - 6, 38), frameAccent * 0.08f);
        }

        ChatManager.DrawColorCodedStringWithShadow(
            sb,
            FontAssets.DeathText.Value,
            "BLOOD COVENANTS",
            new Vector2(panelRect.X + 20f, panelRect.Y + 13f),
            new Color(255, 220, 215),
            0f,
            Vector2.Zero,
            new Vector2(0.42f)
        );

        int ownedRanks = 0;
        int ownedPerksCount = 0;
        foreach (int s in perkPlayer.ActiveStacks.Values)
        {
            if (s > 0)
            {
                ownedRanks += s;
                ownedPerksCount++;
            }
        }

        // Кнопка [X]
        bool closeHover = !isInteractingWithFrame && closeRect.Contains(mouse);
        sb.Draw(pixel, closeRect, (closeHover ? new Color(130, 16, 34) : new Color(40, 6, 14)) * 0.95f);
        DrawRectOutline(sb, pixel, closeRect, closeHover ? new Color(255, 120, 140) : new Color(150, 20, 38), 1);
        ChatManager.DrawColorCodedStringWithShadow(
            sb, font, "X",
            new Vector2(closeRect.X + 7f, closeRect.Y + 3f),
            closeHover ? Color.White : new Color(220, 160, 170),
            0f, Vector2.Zero, new Vector2(0.85f)
        );

        if (closeHover && Main.mouseLeft && Main.mouseLeftRelease)
        {
            _codexOpen = false;
            _draggingScrollbar = false;
            SoundEngine.PlaySound(SoundID.MenuClose);
            return;
        }

        // Кнопка [CLEAR ALL]
        bool clearHover = !isInteractingWithFrame && ownedRanks > 0 && clearRect.Contains(mouse);
        sb.Draw(pixel, clearRect, (clearHover ? new Color(125, 18, 36) : new Color(36, 8, 15)) * (ownedRanks > 0 ? 0.95f : 0.45f));
        DrawRectOutline(sb, pixel, clearRect, (clearHover ? new Color(255, 130, 145) : new Color(135, 22, 42)) * (ownedRanks > 0 ? 1f : 0.45f), 1);
        ChatManager.DrawColorCodedStringWithShadow(
            sb, font, clearLabel,
            new Vector2(clearRect.X + 7f, clearRect.Y + 3f),
            (clearHover ? Color.White : new Color(235, 165, 175)) * (ownedRanks > 0 ? 1f : 0.45f),
            0f, Vector2.Zero, new Vector2(0.74f)
        );

        if (clearHover && Main.mouseLeft && Main.mouseLeftRelease)
        {
            perkPlayer.ClearPerks();
            SoundEngine.PlaySound(SoundID.MenuClose);
        }

        // Кнопка [TEST ROLL]
        bool rollHover = !isInteractingWithFrame && rollRect.Contains(mouse);
        sb.Draw(pixel, rollRect, (rollHover ? new Color(115, 78, 18) : new Color(46, 30, 8)) * 0.95f);
        DrawRectOutline(sb, pixel, rollRect, rollHover ? new Color(255, 225, 120) : new Color(185, 135, 38), 1);
        ChatManager.DrawColorCodedStringWithShadow(
            sb, font, rollLabel,
            new Vector2(rollRect.X + 7f, rollRect.Y + 3f),
            rollHover ? Color.White : new Color(255, 215, 115),
            0f, Vector2.Zero, new Vector2(0.74f)
        );

        if (rollHover && Main.mouseLeft && Main.mouseLeftRelease)
        {
            if (perkPlayer.OpenSelection(3))
            {
                _codexOpen = false;
                _draggingScrollbar = false;
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.25f, Volume = 0.8f });
                return;
            }
        }

        string counterText = $"BOUND: {ownedPerksCount}  •  RANKS: {ownedRanks}";
        Vector2 counterSize = font.MeasureString(counterText) * 0.76f;
        if (rollRect.X - 14f - counterSize.X > panelRect.X + 245f)
        {
            ChatManager.DrawColorCodedStringWithShadow(
                sb,
                font,
                counterText,
                new Vector2(rollRect.X - 14f - counterSize.X, panelRect.Y + 16f),
                new Color(215, 195, 200),
                0f,
                Vector2.Zero,
                new Vector2(0.76f)
            );
        }

        // ---------------------------------------------------------------------
        // ВЕРХНЯЯ ПАНЕЛЬ ВКЛАДОК: 5 РЕДКОСТЕЙ + HERETIC + BOUND: ON/OFF
        // ---------------------------------------------------------------------
        int tabY = panelRect.Y + 48;
        int tabX = panelRect.X + 18;
        const int tabH = 26;
        const int tabGap = 5;

        string ownedLabel = _onlyOwned ? "BOUND: ON" : "BOUND: OFF";
        int ownedW = (int)(font.MeasureString(ownedLabel).X * 0.70f) + 12;
        Rectangle ownedRect = new(panelRect.Right - 18 - ownedW, tabY, ownedW, tabH);

        (CodexRarityFilter filter, string label, Color accent)[] tabs =
        {
            (CodexRarityFilter.All, "ALL", new Color(225, 210, 215)),
            (CodexRarityFilter.Diabolical, "DIABOLICAL", GetRarityColor(PerkRarity.Diabolical)),
            (CodexRarityFilter.Angelic, "ANGELIC", GetRarityColor(PerkRarity.Angelic)),
            (CodexRarityFilter.Cataclysmic, "CATACLYSMIC", GetRarityColor(PerkRarity.Cataclysmic)),
            (CodexRarityFilter.Ascendant, "ASCENDANT", GetRarityColor(PerkRarity.Ascendant)),
            (CodexRarityFilter.Profane, "PROFANE", GetRarityColor(PerkRarity.Profane)),
            (CodexRarityFilter.Heretic, "HERETIC", HereticPrimary)
        };

        // Динамически поджимаем масштаб текста вкладок, если окно сузили до минимума
        float rawTabsTextWidth = 0f;
        for (int t = 0; t < tabs.Length; t++)
            rawTabsTextWidth += font.MeasureString(tabs[t].label).X;

        int maxTabsSpace = ownedRect.X - 8 - tabX;
        int fixedPadding = tabs.Length * 10 + (tabs.Length - 1) * tabGap;
        float tabTextScale = Math.Min(0.70f, Math.Max(0.56f, (maxTabsSpace - fixedPadding) / Math.Max(1f, rawTabsTextWidth)));

        for (int t = 0; t < tabs.Length; t++)
        {
            var tab = tabs[t];
            int tabW = (int)MathF.Ceiling(font.MeasureString(tab.label).X * tabTextScale) + 10;
            Rectangle tabRect = new(tabX, tabY, tabW, tabH);
            bool active = _rarityFilter == tab.filter;
            bool hover = !isInteractingWithFrame && tabRect.Contains(mouse);

            Color bg = active
                ? Color.Lerp(Color.Black, tab.accent, 0.34f)
                : (hover ? new Color(34, 14, 22) : new Color(18, 6, 12));
            Color border = active ? tab.accent : (hover ? tab.accent * 0.75f : new Color(75, 18, 30));

            sb.Draw(pixel, tabRect, bg * 0.96f);
            DrawRectOutline(sb, pixel, tabRect, border, active ? 2 : 1);

            ChatManager.DrawColorCodedStringWithShadow(
                sb,
                font,
                tab.label,
                new Vector2(tabRect.X + 5f, tabRect.Y + 5f),
                active ? Color.White : Color.Lerp(tab.accent, Color.White, 0.30f),
                0f,
                Vector2.Zero,
                new Vector2(tabTextScale)
            );

            if (hover && Main.mouseLeft && Main.mouseLeftRelease)
            {
                _rarityFilter = tab.filter;
                _scrollRowOffset = 0;
                SoundEngine.PlaySound(SoundID.MenuTick);
            }

            tabX += tabW + tabGap;
        }

        bool ownedHover = !isInteractingWithFrame && ownedRect.Contains(mouse);
        sb.Draw(pixel, ownedRect, (_onlyOwned ? new Color(85, 14, 28) : new Color(18, 6, 12)) * 0.96f);
        DrawRectOutline(sb, pixel, ownedRect, _onlyOwned ? new Color(255, 125, 145) : new Color(75, 18, 30), 1);
        ChatManager.DrawColorCodedStringWithShadow(
            sb, font, ownedLabel,
            new Vector2(ownedRect.X + 6f, ownedRect.Y + 5f),
            _onlyOwned ? new Color(255, 220, 225) : new Color(175, 160, 165),
            0f, Vector2.Zero, new Vector2(0.70f)
        );

        if (ownedHover && Main.mouseLeft && Main.mouseLeftRelease)
        {
            _onlyOwned = !_onlyOwned;
            _scrollRowOffset = 0;
            SoundEngine.PlaySound(SoundID.MenuTick);
        }

        sb.Draw(
            diamond,
            new Vector2(panelRect.Center.X, tabY + tabH + 10f),
            null,
            EffectDrawing.Emission(frameAccent, 0.75f),
            0f,
            diamond.Size() * 0.5f,
            new Vector2((panelRect.Width - 36f) / diamond.Width, 4f / diamond.Height),
            SpriteEffects.None,
            0f
        );

        // =====================================================================
        // РЕЖИМ ВКЛАДКИ HERETIC: ОТРИСОВКА СЛИЯНИЙ (HERETIC COVENANTS)
        // =====================================================================
        if (_rarityFilter == CodexRarityFilter.Heretic)
        {
            DrawHereticCodexContent(sb, perkPlayer, panelRect, tabY + tabH + 20, mouse, isInteractingWithFrame, frameAccent, cornerGripRect, previewGap);
            return;
        }

        // ---------------------------------------------------------------------
        // СБОР И СОРТИРОВКА ОБЫЧНЫХ ПЕРКОВ
        // ---------------------------------------------------------------------
        _sortedBuffer.Clear();
        IReadOnlyList<PerkDefinition> all = PerkRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            PerkDefinition p = all[i];
            int stacks = perkPlayer.GetStacks(p.Name);
            if (_onlyOwned && stacks <= 0)
                continue;

            _sortedBuffer.Add(p);
        }

        _sortedBuffer.Sort((a, b) =>
        {
            if (_rarityFilter != CodexRarityFilter.All)
            {
                bool aMatch = MatchesRarityFilter(a.Rarity, _rarityFilter);
                bool bMatch = MatchesRarityFilter(b.Rarity, _rarityFilter);
                if (aMatch != bMatch)
                    return aMatch ? -1 : 1;
            }

            int rarityCmp = b.Rarity.CompareTo(a.Rarity);
            if (rarityCmp != 0)
                return rarityCmp;

            bool aOwned = perkPlayer.GetStacks(a.Name) > 0;
            bool bOwned = perkPlayer.GetStacks(b.Name) > 0;
            if (aOwned != bOwned)
                return aOwned ? -1 : 1;

            return string.Compare(a.DisplayName, b.DisplayName, StringComparison.Ordinal);
        });

        int cols = panelRect.Width >= 1020 ? 3 : 2;
        const int cellH = 68;
        const int cellGapX = 12;
        const int cellGapY = 10;
        const int scrollBarW = 8;
        const int scrollBarGap = 10;

        int gridStartX = panelRect.X + 18;
        int gridStartY = tabY + tabH + 20;
        int availableGridW = panelRect.Width - 36 - scrollBarW - scrollBarGap;
        int cellW = Math.Max(240, (availableGridW - (cols - 1) * cellGapX) / cols);

        int availableGridH = Math.Max(cellH, panelRect.Bottom - 36 - gridStartY);
        int visibleRows = Math.Max(2, (availableGridH + cellGapY) / (cellH + cellGapY));
        int gridTotalH = visibleRows * cellH + (visibleRows - 1) * cellGapY;

        int totalRows = (int)Math.Ceiling(_sortedBuffer.Count / (float)cols);
        int maxScroll = Math.Max(0, totalRows - visibleRows);
        _scrollRowOffset = Math.Clamp(_scrollRowOffset, 0, maxScroll);

        if (panelRect.Contains(mouse) && PlayerInput.ScrollWheelDeltaForUI != 0)
        {
            int dir = Math.Sign(PlayerInput.ScrollWheelDeltaForUI);
            _scrollRowOffset = Math.Clamp(_scrollRowOffset - dir, 0, maxScroll);
        }

        Rectangle scrollTrackRect = new(gridStartX + cols * cellW + (cols - 1) * cellGapX + scrollBarGap, gridStartY, scrollBarW, gridTotalH);
        DrawScrollbar(sb, pixel, scrollTrackRect, mouse, totalRows, visibleRows, maxScroll, frameAccent, isInteractingWithFrame);

        PerkDefinition? hoveredCodexPerk = null;

        if (_sortedBuffer.Count == 0)
        {
            ChatManager.DrawColorCodedStringWithShadow(
                sb, font, "No Blood Covenants match the active filter.",
                new Vector2(gridStartX + 12f, gridStartY + 18f),
                new Color(165, 150, 160), 0f, Vector2.Zero, new Vector2(0.92f)
            );
        }

        for (int row = 0; row < visibleRows; row++)
        {
            int actualRow = row + _scrollRowOffset;
            if (actualRow >= totalRows)
                break;

            for (int col = 0; col < cols; col++)
            {
                int idx = actualRow * cols + col;
                if (idx >= _sortedBuffer.Count)
                    break;

                PerkDefinition perk = _sortedBuffer[idx];
                int stacks = perkPlayer.GetStacks(perk.Name);
                bool owned = stacks > 0;
                bool matchesFilter = _rarityFilter == CodexRarityFilter.All || MatchesRarityFilter(perk.Rarity, _rarityFilter);

                int cx = gridStartX + col * (cellW + cellGapX);
                int cy = gridStartY + row * (cellH + cellGapY);
                Rectangle cellRect = new(cx, cy, cellW, cellH);

                bool cellHover = !isInteractingWithFrame && cellRect.Contains(mouse);
                if (cellHover)
                {
                    hoveredCodexPerk = perk;
                    perk.PreviewVisual(player, stacks > 0 ? stacks : 1);
                }

                (Color rarityCol, Color darkCol, Color highlightCol) = PerkDefinition.GetRarityColors(perk.Rarity);
                float dimMult = matchesFilter ? 1f : 0.42f;

                Color cellBg = owned
                    ? Color.Lerp(new Color(14, 5, 12), darkCol, 0.68f)
                    : Color.Lerp(new Color(11, 5, 11), darkCol, 0.22f);
                Color cellBorder = cellHover
                    ? Color.Lerp(rarityCol, Color.White, 0.38f)
                    : (owned ? rarityCol * 0.90f : Color.Lerp(new Color(52, 20, 30), rarityCol, 0.24f));

                sb.Draw(pixel, cellRect, cellBg * (0.95f * dimMult));
                DrawRarityCellAccents(sb, cellRect, perk.Rarity, rarityCol, highlightCol, owned, cellHover, dimMult);
                DrawRectOutline(sb, pixel, cellRect, cellBorder * dimMult, cellHover || owned ? 2 : 1);

                Rectangle sigilRect = new(cellRect.X + 10, cellRect.Y + (cellH - 46) / 2, 46, 46);
                DrawPerkSigilIcon(sb, sigilRect, perk, stacks, owned, cellHover);

                Rectangle minusRect = new(cellRect.Right - 56, cellRect.Y + (cellH - 22) / 2, 22, 22);
                Rectangle plusRect = new(cellRect.Right - 30, cellRect.Y + (cellH - 22) / 2, 22, 22);

                float textStartX = sigilRect.Right + 10f;
                float maxTitleWidth = (minusRect.X - 10f) - textStartX;
                Vector2 rawTitleSize = font.MeasureString(perk.DisplayName);
                float titleScale = rawTitleSize.X > 0f
                    ? Math.Min(0.86f, maxTitleWidth / rawTitleSize.X)
                    : 0.86f;

                Color titleCol = (owned
                    ? Color.Lerp(rarityCol, highlightCol, 0.58f)
                    : Color.Lerp(rarityCol, new Color(210, 200, 205), 0.38f)) * dimMult;

                ChatManager.DrawColorCodedStringWithShadow(
                    sb, font, perk.DisplayName,
                    new Vector2(textStartX, cellRect.Y + 11f),
                    titleCol, 0f, Vector2.Zero, new Vector2(titleScale)
                );

                string rarityName = perk.Rarity.ToString().ToUpperInvariant();
                string statusText = owned
                    ? $"{rarityName}  •  RANK {stacks}/{perk.MaxStacks}"
                    : $"{rarityName}  •  UNBOUND";

                Color statusCol = (owned ? rarityCol : rarityCol * 0.72f) * dimMult;
                ChatManager.DrawColorCodedStringWithShadow(
                    sb, font, statusText,
                    new Vector2(textStartX, cellRect.Y + 37f),
                    statusCol, 0f, Vector2.Zero, new Vector2(0.75f)
                );

                bool canRemove = stacks > 0;
                bool canAdd = stacks < perk.MaxStacks;
                bool minusHover = !isInteractingWithFrame && canRemove && minusRect.Contains(mouse);
                bool plusHover = !isInteractingWithFrame && canAdd && plusRect.Contains(mouse);

                sb.Draw(pixel, minusRect, (minusHover ? new Color(135, 22, 42) : new Color(28, 10, 16)) * (canRemove ? 0.95f : 0.45f));
                DrawRectOutline(sb, pixel, minusRect, (minusHover ? new Color(255, 130, 145) : new Color(120, 28, 44)) * (canRemove ? 1f : 0.45f), 1);
                ChatManager.DrawColorCodedStringWithShadow(
                    sb, font, "-",
                    new Vector2(minusRect.X + 7f, minusRect.Y + 1f),
                    (minusHover ? Color.White : new Color(235, 150, 165)) * (canRemove ? 1f : 0.4f),
                    0f, Vector2.Zero, new Vector2(0.85f)
                );

                sb.Draw(pixel, plusRect, (plusHover ? new Color(95, 72, 18) : new Color(28, 22, 10)) * (canAdd ? 0.95f : 0.45f));
                DrawRectOutline(sb, pixel, plusRect, (plusHover ? new Color(255, 225, 115) : new Color(165, 125, 38)) * (canAdd ? 1f : 0.45f), 1);
                ChatManager.DrawColorCodedStringWithShadow(
                    sb, font, "+",
                    new Vector2(plusRect.X + 6f, plusRect.Y + 1f),
                    (plusHover ? Color.White : new Color(255, 215, 110)) * (canAdd ? 1f : 0.4f),
                    0f, Vector2.Zero, new Vector2(0.85f)
                );

                if (minusHover && Main.mouseLeft && Main.mouseLeftRelease)
                {
                    if (shiftHeld)
                    {
                        while (perkPlayer.TryRemovePerk(perk)) { }
                        SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.4f });
                    }
                    else if (perkPlayer.TryRemovePerk(perk))
                    {
                        SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.25f });
                    }
                }
                else if (plusHover && Main.mouseLeft && Main.mouseLeftRelease)
                {
                    if (shiftHeld)
                    {
                        while (perkPlayer.TryGrantPerk(perk)) { }
                        SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.4f });
                    }
                    else if (perkPlayer.TryGrantPerk(perk))
                    {
                        SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.2f });
                    }
                }
                else if (cellHover && !minusRect.Contains(mouse) && !plusRect.Contains(mouse))
                {
                    if (Main.mouseLeft && Main.mouseLeftRelease)
                    {
                        if (shiftHeld)
                        {
                            while (perkPlayer.TryGrantPerk(perk)) { }
                            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.4f });
                        }
                        else if (perkPlayer.TryGrantPerk(perk))
                        {
                            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.2f });
                        }
                    }
                    else if (Main.mouseRight && Main.mouseRightRelease)
                    {
                        if (shiftHeld)
                        {
                            while (perkPlayer.TryRemovePerk(perk)) { }
                            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.4f });
                        }
                        else if (perkPlayer.TryRemovePerk(perk))
                        {
                            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.25f });
                        }
                    }
                }
            }
        }

        int footerY = panelRect.Bottom - 26;
        ChatManager.DrawColorCodedStringWithShadow(
            sb,
            font,
            "[LMB/+] Bind   [RMB/-] Unbind   [Shift] Max/Clear   [Drag Header/Corner] Move & Resize",
            new Vector2(panelRect.X + 18f, footerY),
            new Color(145, 130, 140),
            0f,
            Vector2.Zero,
            new Vector2(0.68f)
        );

        string pageInfo = totalRows > visibleRows
            ? $"ROWS {_scrollRowOffset + 1}-{Math.Min(totalRows, _scrollRowOffset + visibleRows)}/{totalRows} ({_sortedBuffer.Count})"
            : $"{_sortedBuffer.Count} COVENANTS";
        Vector2 pageSize = font.MeasureString(pageInfo) * 0.68f;
        if (panelRect.Right - 24f - pageSize.X > panelRect.X + 490f)
        {
            ChatManager.DrawColorCodedStringWithShadow(
                sb,
                font,
                pageInfo,
                new Vector2(panelRect.Right - 24f - pageSize.X, footerY),
                new Color(185, 165, 175),
                0f,
                Vector2.Zero,
                new Vector2(0.68f)
            );
        }

        DrawResizeGrip(sb, pixel, cornerGripRect, frameAccent, _resizingEdge != ResizeEdge.None || cornerGripRect.Contains(mouse));
        DrawWindowCornerFlares(sb, panelRect, frameAccent);

        if (hoveredCodexPerk != null)
        {
            int stacks = perkPlayer.GetStacks(hoveredCodexPerk.Name);
            int previewStacks = stacks > 0 ? stacks - 1 : 0;
            TooltipProfile profile = hoveredCodexPerk.BuildTooltipProfile(previewStacks, CardWidth - 36f);

            int cardX = panelRect.Right + previewGap;
            if (cardX + CardWidth > Main.screenWidth - 12)
                cardX = Math.Max(12, panelRect.X - CardWidth - previewGap);

            int dynamicH = CustomTooltipRenderer.MeasureCardHeight(hoveredCodexPerk.DisplayName, profile, CardWidth, CardHeight);
            int maxCardY = Math.Max(16, Main.screenHeight - dynamicH - 16);
            int cardY = Math.Clamp(panelRect.Y + 12, 16, maxCardY);
            CustomTooltipRenderer.DrawCustomCard(new Rectangle(cardX, cardY, CardWidth, dynamicH), hoveredCodexPerk.DisplayName, profile, hoverGlow: 0.85f);
        }
    }

    private void DrawHereticCodexContent(
        SpriteBatch sb,
        PerkPlayer perkPlayer,
        Rectangle panelRect,
        int gridStartY,
        Point mouse,
        bool isInteractingWithFrame,
        Color frameAccent,
        Rectangle cornerGripRect,
        int previewGap)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        DynamicSpriteFont font = FontAssets.MouseText.Value;

        _hereticBuffer.Clear();
        IReadOnlyList<HereticCovenantDefinition> all = HereticCovenantRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            HereticCovenantDefinition cov = all[i];
            if (_onlyOwned && !perkPlayer.HasHereticCovenant(cov.Name))
                continue;

            _hereticBuffer.Add(cov);
        }

        _hereticBuffer.Sort((a, b) =>
        {
            bool aAwakened = perkPlayer.HasHereticCovenant(a.Name);
            bool bAwakened = perkPlayer.HasHereticCovenant(b.Name);
            if (aAwakened != bAwakened)
                return aAwakened ? -1 : 1;

            return string.Compare(a.DisplayName, b.DisplayName, StringComparison.Ordinal);
        });

        int cols = panelRect.Width >= 1020 ? 3 : 2;
        const int cellH = 74;
        const int cellGapX = 12;
        const int cellGapY = 10;
        const int scrollBarW = 8;
        const int scrollBarGap = 10;

        int gridStartX = panelRect.X + 18;
        int availableGridW = panelRect.Width - 36 - scrollBarW - scrollBarGap;
        int cellW = Math.Max(240, (availableGridW - (cols - 1) * cellGapX) / cols);

        int availableGridH = Math.Max(cellH, panelRect.Bottom - 36 - gridStartY);
        int visibleRows = Math.Max(2, (availableGridH + cellGapY) / (cellH + cellGapY));
        int gridTotalH = visibleRows * cellH + (visibleRows - 1) * cellGapY;

        int totalRows = (int)Math.Ceiling(_hereticBuffer.Count / (float)cols);
        int maxScroll = Math.Max(0, totalRows - visibleRows);
        _scrollRowOffset = Math.Clamp(_scrollRowOffset, 0, maxScroll);

        if (panelRect.Contains(mouse) && PlayerInput.ScrollWheelDeltaForUI != 0)
        {
            int dir = Math.Sign(PlayerInput.ScrollWheelDeltaForUI);
            _scrollRowOffset = Math.Clamp(_scrollRowOffset - dir, 0, maxScroll);
        }

        Rectangle scrollTrackRect = new(gridStartX + cols * cellW + (cols - 1) * cellGapX + scrollBarGap, gridStartY, scrollBarW, gridTotalH);
        DrawScrollbar(sb, pixel, scrollTrackRect, mouse, totalRows, visibleRows, maxScroll, frameAccent, isInteractingWithFrame);

        HereticCovenantDefinition? hoveredCovenant = null;

        if (_hereticBuffer.Count == 0)
        {
            ChatManager.DrawColorCodedStringWithShadow(
                sb, font, "No Heretic Covenants match the active filter.",
                new Vector2(gridStartX + 12f, gridStartY + 18f),
                new Color(165, 150, 160), 0f, Vector2.Zero, new Vector2(0.92f)
            );
        }

        float time = Main.GlobalTimeWrappedHourly;

        for (int row = 0; row < visibleRows; row++)
        {
            int actualRow = row + _scrollRowOffset;
            if (actualRow >= totalRows)
                break;

            for (int col = 0; col < cols; col++)
            {
                int idx = actualRow * cols + col;
                if (idx >= _hereticBuffer.Count)
                    break;

                HereticCovenantDefinition cov = _hereticBuffer[idx];
                bool awakened = perkPlayer.HasHereticCovenant(cov.Name);

                int ownedParts = 0;
                int totalParts = cov.RequiredPerkNames.Count;
                for (int r = 0; r < totalParts; r++)
                {
                    if (perkPlayer.GetStacks(cov.RequiredPerkNames[r]) > 0)
                        ownedParts++;
                }

                int cx = gridStartX + col * (cellW + cellGapX);
                int cy = gridStartY + row * (cellH + cellGapY);
                Rectangle cellRect = new(cx, cy, cellW, cellH);

                bool cellHover = !isInteractingWithFrame && cellRect.Contains(mouse);
                if (cellHover)
                    hoveredCovenant = cov;

                Color cellBg = awakened
                    ? Color.Lerp(new Color(14, 4, 10), HereticDark, 0.78f)
                    : Color.Lerp(new Color(11, 5, 11), HereticDark, 0.28f);
                Color cellBorder = cellHover
                    ? Color.Lerp(HereticPrimary, Color.White, 0.38f)
                    : (awakened ? HereticPrimary * 0.94f : Color.Lerp(new Color(52, 20, 30), HereticPrimary, 0.28f));

                sb.Draw(pixel, cellRect, cellBg * 0.96f);

                if (awakened || cellHover)
                {
                    float pulse = 0.72f + 0.28f * MathF.Sin(time * 5.2f + cellRect.Y * 0.04f);
                    float strength = cellHover ? 0.88f : 0.56f;
                    sb.Draw(
                        diamond,
                        new Vector2(cellRect.Center.X, cellRect.Top + 2f),
                        null,
                        EffectDrawing.Emission(HereticHighlight, 0.65f * strength * pulse),
                        0f,
                        diamond.Size() * 0.5f,
                        new Vector2((cellRect.Width * 0.80f) / diamond.Width, 3.5f / diamond.Height),
                        SpriteEffects.None,
                        0f
                    );
                    sb.Draw(
                        diamond,
                        new Vector2(cellRect.Center.X, cellRect.Bottom - 2f),
                        null,
                        EffectDrawing.Emission(HereticPrimary, 0.68f * strength * pulse),
                        0f,
                        diamond.Size() * 0.5f,
                        new Vector2((cellRect.Width * 0.80f) / diamond.Width, 3.5f / diamond.Height),
                        SpriteEffects.None,
                        0f
                    );
                }

                DrawRectOutline(sb, pixel, cellRect, cellBorder, cellHover || awakened ? 2 : 1);

                Rectangle sigilRect = new(cellRect.X + 10, cellRect.Y + (cellH - 48) / 2, 48, 48);
                DrawHereticSigilIcon(sb, sigilRect, cov, awakened, cellHover);

                Rectangle minusRect = new(cellRect.Right - 56, cellRect.Y + (cellH - 22) / 2, 22, 22);
                Rectangle plusRect = new(cellRect.Right - 30, cellRect.Y + (cellH - 22) / 2, 22, 22);

                float textStartX = sigilRect.Right + 10f;
                float maxTitleWidth = (minusRect.X - 10f) - textStartX;
                Vector2 rawTitleSize = font.MeasureString(cov.DisplayName);
                float titleScale = rawTitleSize.X > 0f
                    ? Math.Min(0.86f, maxTitleWidth / rawTitleSize.X)
                    : 0.86f;

                Color titleCol = awakened
                    ? Color.Lerp(HereticPrimary, HereticHighlight, 0.62f)
                    : Color.Lerp(HereticPrimary, new Color(210, 200, 205), 0.36f);

                ChatManager.DrawColorCodedStringWithShadow(
                    sb, font, cov.DisplayName,
                    new Vector2(textStartX, cellRect.Y + 13f),
                    titleCol, 0f, Vector2.Zero, new Vector2(titleScale)
                );

                string statusText = awakened
                    ? $"HERETIC  •  AWAKENED ({ownedParts}/{totalParts})"
                    : $"HERETIC  •  DORMANT ({ownedParts}/{totalParts})";

                Color statusCol = awakened ? HereticPrimary : HereticPrimary * 0.72f;
                ChatManager.DrawColorCodedStringWithShadow(
                    sb, font, statusText,
                    new Vector2(textStartX, cellRect.Y + 41f),
                    statusCol, 0f, Vector2.Zero, new Vector2(0.74f)
                );

                bool canRemove = ownedParts > 0;
                bool canAdd = !awakened;
                bool minusHover = !isInteractingWithFrame && canRemove && minusRect.Contains(mouse);
                bool plusHover = !isInteractingWithFrame && canAdd && plusRect.Contains(mouse);

                sb.Draw(pixel, minusRect, (minusHover ? new Color(135, 22, 42) : new Color(28, 10, 16)) * (canRemove ? 0.95f : 0.45f));
                DrawRectOutline(sb, pixel, minusRect, (minusHover ? new Color(255, 130, 145) : new Color(120, 28, 44)) * (canRemove ? 1f : 0.45f), 1);
                ChatManager.DrawColorCodedStringWithShadow(
                    sb, font, "-",
                    new Vector2(minusRect.X + 7f, minusRect.Y + 1f),
                    (minusHover ? Color.White : new Color(235, 150, 165)) * (canRemove ? 1f : 0.4f),
                    0f, Vector2.Zero, new Vector2(0.85f)
                );

                sb.Draw(pixel, plusRect, (plusHover ? new Color(125, 62, 18) : new Color(34, 18, 10)) * (canAdd ? 0.95f : 0.45f));
                DrawRectOutline(sb, pixel, plusRect, (plusHover ? new Color(255, 210, 125) : HereticPrimary * 0.75f) * (canAdd ? 1f : 0.45f), 1);
                ChatManager.DrawColorCodedStringWithShadow(
                    sb, font, "+",
                    new Vector2(plusRect.X + 6f, plusRect.Y + 1f),
                    (plusHover ? Color.White : HereticHighlight) * (canAdd ? 1f : 0.4f),
                    0f, Vector2.Zero, new Vector2(0.85f)
                );

                // Выдача / снятие всех компонентов еретического завета по клику
                bool triggerAwaken = (plusHover && Main.mouseLeft && Main.mouseLeftRelease)
                    || (cellHover && !minusRect.Contains(mouse) && !plusRect.Contains(mouse) && Main.mouseLeft && Main.mouseLeftRelease);
                bool triggerSever = (minusHover && Main.mouseLeft && Main.mouseLeftRelease)
                    || (cellHover && !minusRect.Contains(mouse) && !plusRect.Contains(mouse) && Main.mouseRight && Main.mouseRightRelease);

                if (triggerAwaken && canAdd)
                {
                    bool anyGranted = false;
                    for (int r = 0; r < totalParts; r++)
                    {
                        string reqName = cov.RequiredPerkNames[r];
                        if (perkPlayer.GetStacks(reqName) <= 0 && PerkRegistry.TryGet(reqName, out var reqPerk) && reqPerk != null)
                        {
                            if (perkPlayer.TryGrantPerk(reqPerk))
                                anyGranted = true;
                        }
                    }

                    if (anyGranted)
                        SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.1f, Volume = 0.8f });
                }
                else if (triggerSever && canRemove)
                {
                    bool anyRemoved = false;
                    for (int r = 0; r < totalParts; r++)
                    {
                        string reqName = cov.RequiredPerkNames[r];
                        if (PerkRegistry.TryGet(reqName, out var reqPerk) && reqPerk != null)
                        {
                            while (perkPlayer.TryRemovePerk(reqPerk))
                                anyRemoved = true;
                        }
                    }

                    if (anyRemoved)
                        SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.35f });
                }
            }
        }

        int footerY = panelRect.Bottom - 26;
        ChatManager.DrawColorCodedStringWithShadow(
            sb,
            font,
            "[LMB/+] Awaken Heresy   [RMB/-] Sever Components   [Drag Header/Corner] Move & Resize",
            new Vector2(panelRect.X + 18f, footerY),
            new Color(145, 130, 140),
            0f,
            Vector2.Zero,
            new Vector2(0.68f)
        );

        string pageInfo = $"{_hereticBuffer.Count} HERESIES";
        Vector2 pageSize = font.MeasureString(pageInfo) * 0.68f;
        if (panelRect.Right - 24f - pageSize.X > panelRect.X + 490f)
        {
            ChatManager.DrawColorCodedStringWithShadow(
                sb,
                font,
                pageInfo,
                new Vector2(panelRect.Right - 24f - pageSize.X, footerY),
                new Color(185, 165, 175),
                0f,
                Vector2.Zero,
                new Vector2(0.68f)
            );
        }

        DrawResizeGrip(sb, pixel, cornerGripRect, frameAccent, _resizingEdge != ResizeEdge.None || cornerGripRect.Contains(mouse));
        DrawWindowCornerFlares(sb, panelRect, frameAccent);

        if (hoveredCovenant != null)
        {
            TooltipProfile profile = BuildHereticTooltipProfile(hoveredCovenant, perkPlayer, CardWidth - 36f);

            int cardX = panelRect.Right + previewGap;
            if (cardX + CardWidth > Main.screenWidth - 12)
                cardX = Math.Max(12, panelRect.X - CardWidth - previewGap);

            int dynamicH = CustomTooltipRenderer.MeasureCardHeight(hoveredCovenant.DisplayName, profile, CardWidth, CardHeight);
            int maxCardY = Math.Max(16, Main.screenHeight - dynamicH - 16);
            int cardY = Math.Clamp(panelRect.Y + 12, 16, maxCardY);
            CustomTooltipRenderer.DrawCustomCard(new Rectangle(cardX, cardY, CardWidth, dynamicH), hoveredCovenant.DisplayName, profile, hoverGlow: 0.90f);
        }
    }

    private static TooltipProfile BuildHereticTooltipProfile(HereticCovenantDefinition cov, PerkPlayer perkPlayer, float cardInnerWidth)
    {
        bool awakened = perkPlayer.HasHereticCovenant(cov.Name);
        IReadOnlyList<string> reqs = cov.RequiredPerkNames;
        var entries = new List<TooltipEntry>(reqs.Count + 6);

        int boundCount = 0;
        for (int i = 0; i < reqs.Count; i++)
        {
            if (perkPlayer.GetStacks(reqs[i]) > 0)
                boundCount++;
        }

        entries.Add(new TooltipEntry(
            TooltipEntryKind.Body,
            _ => awakened
                ? $"Status: AWAKENED ({boundCount}/{reqs.Count})"
                : $"Status: DORMANT ({boundCount}/{reqs.Count} Bound)",
            awakened ? HereticHighlight : new Color(185, 165, 170)
        ));

        entries.Add(new TooltipEntry(
            TooltipEntryKind.AbilityHeader,
            _ => "REQUIRED COVENANTS",
            new Color(235, 78, 92)
        ));

        for (int i = 0; i < reqs.Count; i++)
        {
            string reqName = reqs[i];
            bool isBound = perkPlayer.GetStacks(reqName) > 0;
            string reqTitle = PerkRegistry.TryGet(reqName, out var reqPerk) && reqPerk != null
                ? reqPerk.DisplayName
                : reqName;

            string line = isBound ? $"{reqTitle} [BOUND]" : $"{reqTitle} [MISSING]";
            Color lineCol = isBound ? new Color(255, 220, 125) : new Color(210, 125, 135);

            entries.Add(new TooltipEntry(
                TooltipEntryKind.Bullet,
                _ => line,
                lineCol
            ));
        }

        if (!string.IsNullOrWhiteSpace(cov.Summary))
        {
            string summary = cov.Summary;
            entries.Add(new TooltipEntry(
                TooltipEntryKind.AbilityHeader,
                _ => "HERETIC SYNERGY",
                HereticPrimary
            ));
            entries.Add(new TooltipEntry(
                TooltipEntryKind.Bullet,
                _ => summary,
                new Color(248, 236, 218)
            ));
        }

        return new TooltipProfile(
            PrimaryColor: HereticPrimary,
            DarkColor: HereticDark,
            HighlightColor: HereticHighlight,
            UseCustomCard: true,
            ShowDivider: true,
            DividerWidth: cardInnerWidth,
            ShowRuneWatermark: true,
            WatermarkSpinSpeed: 0.44f,
            ShowCornerFlares: true,
            AbilityCardHighlight: true,
            EmberCount: awakened ? 16 : 10,
            ShowTitleLightning: awakened,
            Entries: entries
        );
    }

    private void DrawScrollbar(
        SpriteBatch sb,
        Texture2D pixel,
        Rectangle scrollTrackRect,
        Point mouse,
        int totalRows,
        int visibleRows,
        int maxScroll,
        Color frameAccent,
        bool isInteractingWithFrame)
    {
        sb.Draw(pixel, scrollTrackRect, new Color(22, 8, 14) * 0.92f);
        DrawRectOutline(sb, pixel, scrollTrackRect, new Color(68, 18, 30), 1);

        if (maxScroll > 0)
        {
            float thumbRatio = visibleRows / (float)totalRows;
            int thumbH = Math.Max(28, (int)(scrollTrackRect.Height * thumbRatio));
            float scrollProgress = _scrollRowOffset / (float)maxScroll;
            int thumbY = scrollTrackRect.Y + (int)((scrollTrackRect.Height - thumbH) * scrollProgress);
            Rectangle thumbRect = new(scrollTrackRect.X, thumbY, scrollTrackRect.Width, thumbH);

            bool thumbHover = scrollTrackRect.Contains(mouse);
            if (thumbHover && Main.mouseLeft && !Main.mouseLeftRelease && !_draggingScrollbar && !isInteractingWithFrame)
                _draggingScrollbar = true;

            if (!Main.mouseLeft)
                _draggingScrollbar = false;

            if (_draggingScrollbar)
            {
                float relY = MathHelper.Clamp((mouse.Y - scrollTrackRect.Y - thumbH * 0.5f) / Math.Max(1f, scrollTrackRect.Height - thumbH), 0f, 1f);
                _scrollRowOffset = (int)MathF.Round(relY * maxScroll);
            }

            Color thumbCol = (_draggingScrollbar || thumbHover) ? Color.Lerp(frameAccent, Color.White, 0.25f) : frameAccent * 0.85f;
            sb.Draw(pixel, thumbRect, thumbCol);
        }
        else
        {
            sb.Draw(pixel, new Rectangle(scrollTrackRect.X + 1, scrollTrackRect.Y + 1, scrollTrackRect.Width - 2, scrollTrackRect.Height - 2), new Color(65, 20, 32) * 0.5f);
        }
    }

    // =========================================================================
    // 3. МОДАЛЬНОЕ ОКНО ВЫБОРА ИЗ 3 ПЕРКОВ
    // =========================================================================
    private void DrawPerkSelection(SpriteBatch sb, Player player, PerkPlayer perkPlayer)
    {
        IReadOnlyList<PerkDefinition> choices = perkPlayer.PendingChoices;
        int count = choices.Count;
        if (count == 0)
            return;

        _openAnim = MathHelper.Lerp(_openAnim, 1f, 0.16f);

        if (_waitMouseReleaseBeforePick && !Main.mouseLeft)
            _waitMouseReleaseBeforePick = false;

        bool canConfirmChoice = !_waitMouseReleaseBeforePick && _openAnim >= 0.65f;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        sb.Draw(
            pixel,
            new Rectangle(0, 0, Main.screenWidth, Main.screenHeight),
            Color.Black * (0.48f * _openAnim)
        );

        int totalWidth = count * CardWidth + (count - 1) * CardGap;
        int startX = (Main.screenWidth - totalWidth) / 2;
        int baseY = (Main.screenHeight - CardHeight) / 2 + 24;

        TooltipProfile[] profiles = new TooltipProfile[count];
        int[] dynamicHeights = new int[count];
        int[] cardTops = new int[count];
        int minCardTopY = baseY;

        for (int i = 0; i < count; i++)
        {
            PerkDefinition perk = choices[i];
            int currentStacks = perkPlayer.GetStacks(perk.Name);
            profiles[i] = perk.BuildTooltipProfile(currentStacks, CardWidth - 36f);
            dynamicHeights[i] = CustomTooltipRenderer.MeasureCardHeight(perk.DisplayName, profiles[i], CardWidth, CardHeight);

            int yAdjust = (dynamicHeights[i] - CardHeight) / 2;
            int topY = Math.Max(68, baseY - yAdjust);
            cardTops[i] = topY;

            if (topY < minCardTopY)
                minCardTopY = topY;
        }

        Point mouse = Main.MouseScreen.ToPoint();
        ScreenDistortionProfile previewDistortion = ScreenDistortionProfile.None;

        for (int i = 0; i < count; i++)
        {
            PerkDefinition perk = choices[i];
            int currentStacks = perkPlayer.GetStacks(perk.Name);
            int cardX = startX + i * (CardWidth + CardGap);
            int dynamicH = dynamicHeights[i];
            int topY = cardTops[i];

            Rectangle hitRect = new(cardX, topY, CardWidth, dynamicH);

            bool hovered = hitRect.Contains(mouse);
            if (hovered)
            {
                player.mouseInterface = true;
                perk.PreviewVisual(player, currentStacks + 1);
            }

            float targetHover = hovered ? 1f : 0f;
            if (i < _hoverAnim.Length)
                _hoverAnim[i] = MathHelper.Lerp(_hoverAnim[i], targetHover, 0.18f);

            float hoverVal = i < _hoverAnim.Length ? _hoverAnim[i] : 0f;

            int slideOffset = (int)((1f - _openAnim) * 28f - hoverVal * 10f);
            Rectangle drawRect = new(cardX, topY + slideOffset, CardWidth, dynamicH);

            CustomTooltipRenderer.DrawCustomCard(
                bounds: drawRect,
                title: perk.DisplayName,
                cfg: profiles[i],
                hoverGlow: hoverVal
            );

            if (hoverVal > 0.02f)
            {
                ScreenDistortionProfile targetDistortion = perk.GetDistortion(player, currentStacks + 1);
                ScreenDistortionProfile scaled = targetDistortion.Scale(hoverVal * 0.75f);
                previewDistortion = ScreenDistortionProfile.Max(in previewDistortion, in scaled);
            }

            if (canConfirmChoice && hovered && Main.mouseLeft && Main.mouseLeftRelease)
            {
                if (perkPlayer.ConfirmChoice(i))
                {
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.25f, Volume = 0.85f }, player.Center);

                    (Color flashColor, float peakAlpha, int fadeOut) = GetRarityFlashStyle(perk.Rarity);
                    ScreenPostProcessSystem.RequestSoftScreenFlash(
                        color: flashColor,
                        peakAlpha: peakAlpha,
                        fadeInTicks: 3,
                        fadeOutTicks: fadeOut,
                        worldCenter: player.Center
                    );

                    Array.Clear(_hoverAnim, 0, _hoverAnim.Length);
                    _openAnim = 0f;
                    return;
                }
            }
        }

        float headerY = Math.Max(26f, minCardTopY - 38f);
        DrawSelectionHeader(sb, Main.screenWidth * 0.5f, headerY, _openAnim);

        if (!previewDistortion.IsEmpty)
        {
            previewDistortion.SubmitTo(player.MountedCenter);
        }
    }

    // =========================================================================
    // ВСПОМОГАТЕЛЬНАЯ ОТРИСОВКА СИГИЛОВ, ЭФФЕКТОВ РЕДКОСТЕЙ И УГЛОВЫХ CROSSFLARE
    // =========================================================================
    private static bool MatchesRarityFilter(PerkRarity rarity, CodexRarityFilter filter) => filter switch
    {
        CodexRarityFilter.Diabolical => rarity == PerkRarity.Diabolical,
        CodexRarityFilter.Angelic => rarity == PerkRarity.Angelic,
        CodexRarityFilter.Cataclysmic => rarity == PerkRarity.Cataclysmic,
        CodexRarityFilter.Ascendant => rarity == PerkRarity.Ascendant,
        CodexRarityFilter.Profane => rarity == PerkRarity.Profane,
        _ => true
    };

    private static Color GetRarityColor(PerkRarity rarity) => PerkDefinition.GetRarityColors(rarity).primary;

    private static (Color color, float peakAlpha, int fadeOutTicks) GetRarityFlashStyle(PerkRarity rarity) => rarity switch
    {
        PerkRarity.Ascendant => (new Color(255, 200, 68), 0.34f, 24),
        PerkRarity.Cataclysmic => (new Color(255, 72, 38), 0.42f, 28),
        PerkRarity.Angelic => (new Color(115, 226, 255), 0.36f, 26),
        PerkRarity.Diabolical => (new Color(238, 18, 64), 0.48f, 34),
        _ => (new Color(198, 42, 64), 0.28f, 20)
    };

    private static void DrawRarityCellAccents(
        SpriteBatch sb,
        Rectangle cellRect,
        PerkRarity rarity,
        Color rarityCol,
        Color highlightCol,
        bool owned,
        bool hovered,
        float dimMult)
    {
        if (!owned && !hovered)
            return;

        float time = Main.GlobalTimeWrappedHourly;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 dOrigin = diamond.Size() * 0.5f;

        float strength = (hovered ? 0.85f : 0.48f) * dimMult;

        switch (rarity)
        {
            case PerkRarity.Diabolical:
            {
                float pulse = 0.65f + 0.35f * MathF.Sin(time * 6.5f + cellRect.Y * 0.05f);
                sb.Draw(
                    diamond,
                    new Vector2(cellRect.Center.X, cellRect.Bottom - 2f),
                    null,
                    EffectDrawing.Emission(rarityCol, 0.72f * strength * pulse),
                    0f,
                    dOrigin,
                    new Vector2((cellRect.Width * 0.82f) / diamond.Width, 4f / diamond.Height),
                    SpriteEffects.None,
                    0f
                );
                DrawSharpCrossRay(sb, diamond, dOrigin, new Vector2(cellRect.Right - 6f, cellRect.Top + 6f), 0f, 14f, 2.2f, new Color(18, 2, 6), rarityCol, highlightCol, strength * 0.75f);
                DrawSharpCrossRay(sb, diamond, dOrigin, new Vector2(cellRect.Right - 6f, cellRect.Top + 6f), MathHelper.PiOver2, 14f, 2.2f, new Color(18, 2, 6), rarityCol, highlightCol, strength * 0.75f);
                break;
            }
            case PerkRarity.Angelic:
            {
                sb.Draw(
                    bloom,
                    new Vector2(cellRect.X + 33f, cellRect.Center.Y),
                    null,
                    EffectDrawing.Emission(rarityCol, 0.26f * strength),
                    0f,
                    bloom.Size() * 0.5f,
                    76f / bloom.Width,
                    SpriteEffects.None,
                    0f
                );
                sb.Draw(
                    diamond,
                    new Vector2(cellRect.Center.X, cellRect.Top + 2f),
                    null,
                    EffectDrawing.Emission(highlightCol, 0.65f * strength),
                    0f,
                    dOrigin,
                    new Vector2((cellRect.Width * 0.75f) / diamond.Width, 3.2f / diamond.Height),
                    SpriteEffects.None,
                    0f
                );
                break;
            }
            case PerkRarity.Cataclysmic:
            {
                float flicker = 0.60f + 0.40f * MathF.Sin(time * 9.5f + cellRect.X * 0.03f);
                sb.Draw(
                    diamond,
                    new Vector2(cellRect.Left + 2f, cellRect.Center.Y),
                    null,
                    EffectDrawing.Emission(rarityCol, 0.75f * strength * flicker),
                    MathHelper.PiOver2,
                    dOrigin,
                    new Vector2((cellRect.Height * 0.85f) / diamond.Width, 4.5f / diamond.Height),
                    SpriteEffects.None,
                    0f
                );
                break;
            }
            case PerkRarity.Ascendant:
            {
                float shimmer = 0.70f + 0.30f * MathF.Sin(time * 3.8f);
                sb.Draw(
                    diamond,
                    new Vector2(cellRect.Center.X, cellRect.Top + 2f),
                    null,
                    EffectDrawing.Emission(highlightCol, 0.60f * strength * shimmer),
                    0f,
                    dOrigin,
                    new Vector2((cellRect.Width * 0.72f) / diamond.Width, 3.2f / diamond.Height),
                    SpriteEffects.None,
                    0f
                );
                break;
            }
            default:
            {
                sb.Draw(
                    diamond,
                    new Vector2(cellRect.Left + 2f, cellRect.Center.Y),
                    null,
                    EffectDrawing.Emission(rarityCol, 0.50f * strength),
                    MathHelper.PiOver2,
                    dOrigin,
                    new Vector2((cellRect.Height * 0.70f) / diamond.Width, 3.2f / diamond.Height),
                    SpriteEffects.None,
                    0f
                );
                break;
            }
        }
    }

    private static void DrawWindowCornerFlares(SpriteBatch sb, Rectangle panelRect, Color accentColor)
    {
        float time = Main.GlobalTimeWrappedHourly;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Vector2 dOrigin = diamond.Size() * 0.5f;
        Vector2 bOrigin = bloom.Size() * 0.5f;

        Color darkInk = new(14, 2, 6);
        Color coreWhite = new(255, 245, 240);

        Vector2[] corners =
        {
            new(panelRect.Left + 2f, panelRect.Top + 2f),
            new(panelRect.Right - 2f, panelRect.Top + 2f),
            new(panelRect.Left + 2f, panelRect.Bottom - 2f),
            new(panelRect.Right - 2f, panelRect.Bottom - 2f)
        };

        for (int i = 0; i < corners.Length; i++)
        {
            float phase = 0.72f + 0.28f * MathF.Sin(time * 3.2f + i * 1.57f);
            float hLen = 34f * phase;
            float vLen = 34f * phase;
            float thick = 3.4f;

            sb.Draw(
                bloom,
                corners[i],
                null,
                EffectDrawing.Emission(accentColor, 0.36f * phase),
                0f,
                bOrigin,
                28f / bloom.Width,
                SpriteEffects.None,
                0f
            );

            DrawSharpCrossRay(sb, diamond, dOrigin, corners[i], 0f, hLen, thick, darkInk, accentColor, coreWhite, 0.88f * phase);
            DrawSharpCrossRay(sb, diamond, dOrigin, corners[i], MathHelper.PiOver2, vLen, thick, darkInk, accentColor, coreWhite, 0.88f * phase);
        }
    }

    private static void DrawResizeGrip(SpriteBatch sb, Texture2D pixel, Rectangle gripRect, Color accentColor, bool highlighted)
    {
        Color lineCol = (highlighted ? Color.Lerp(accentColor, Color.White, 0.45f) : accentColor * 0.65f);
        for (int i = 0; i < 3; i++)
        {
            int offset = 4 + i * 4;
            for (int step = 0; step < offset; step++)
            {
                int px = gripRect.Right - 3 - step;
                int py = gripRect.Bottom - 3 - (offset - step);
                sb.Draw(pixel, new Rectangle(px, py, 2, 2), lineCol);
            }
        }
    }

    private static void DrawHereticSigilIcon(SpriteBatch sb, Rectangle rect, HereticCovenantDefinition cov, bool awakened, bool hovered)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D runeRing = EffectDrawing.SeraphicRuneRing;
        Texture2D rayBurst = EffectDrawing.SapphireRayBurst;

        float alphaMult = awakened ? 1f : 0.56f;
        Color bg = awakened
            ? Color.Lerp(new Color(10, 4, 12), HereticDark, 0.82f)
            : Color.Lerp(new Color(10, 5, 10), HereticDark, 0.34f);
        Color border = hovered
            ? Color.Lerp(HereticPrimary, Color.White, 0.42f)
            : (awakened ? HereticPrimary : Color.Lerp(new Color(65, 28, 38), HereticPrimary, 0.34f));

        sb.Draw(pixel, new Rectangle(rect.X - 2, rect.Y - 2, rect.Width + 4, rect.Height + 4), Color.Black * 0.84f);
        sb.Draw(pixel, rect, bg * 0.96f);
        DrawRectOutline(sb, pixel, rect, border * alphaMult, hovered || awakened ? 2 : 1);

        Vector2 center = new(rect.Center.X, rect.Center.Y);
        float time = Main.GlobalTimeWrappedHourly;

        if (awakened || hovered)
        {
            sb.Draw(
                bloom, center, null,
                EffectDrawing.Emission(HereticPrimary, hovered ? 0.62f : 0.44f),
                0f, bloom.Size() * 0.5f, (rect.Width * 1.24f) / bloom.Width,
                SpriteEffects.None, 0f
            );
        }

        // Двойное встречное вращение рунического круга и лучевой звезды для Heretic Covenants
        sb.Draw(
            runeRing, center, null,
            EffectDrawing.Emission(HereticPrimary, awakened ? 0.65f : (hovered ? 0.46f : 0.26f)),
            time * (awakened ? 0.58f : 0.18f),
            runeRing.Size() * 0.5f, (rect.Width * 0.86f) / runeRing.Width, SpriteEffects.None, 0f
        );

        sb.Draw(
            rayBurst, center, null,
            EffectDrawing.Emission(HereticHighlight, awakened ? 0.52f : (hovered ? 0.34f : 0.16f)),
            -time * 0.42f,
            rayBurst.Size() * 0.5f, (rect.Width * 0.72f) / rayBurst.Width, SpriteEffects.None, 0f
        );

        string initial = string.IsNullOrEmpty(cov.DisplayName) ? "H" : cov.DisplayName.Substring(0, 1).ToUpperInvariant();
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Vector2 charSize = font.MeasureString(initial) * 0.95f;
        ChatManager.DrawColorCodedStringWithShadow(
            sb, font, initial,
            center - charSize * 0.5f + new Vector2(0f, 1f),
            (awakened ? HereticHighlight : Color.Lerp(HereticPrimary, Color.White, 0.35f)) * alphaMult,
            0f, Vector2.Zero, new Vector2(0.95f)
        );
    }

    private static void DrawPerkSigilIcon(SpriteBatch sb, Rectangle rect, PerkDefinition perk, int stacks, bool owned, bool hovered)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D runeRing = EffectDrawing.SeraphicRuneRing;

        (Color rarityCol, Color darkCol, Color highlightCol) = PerkDefinition.GetRarityColors(perk.Rarity);
        float alphaMult = owned ? 1f : 0.56f;

        Color bg = owned
            ? Color.Lerp(new Color(10, 4, 12), darkCol, 0.74f)
            : Color.Lerp(new Color(10, 5, 10), darkCol, 0.32f);
        Color border = hovered
            ? Color.Lerp(rarityCol, Color.White, 0.4f)
            : (owned ? rarityCol : Color.Lerp(new Color(65, 28, 38), rarityCol, 0.32f));

        sb.Draw(pixel, new Rectangle(rect.X - 2, rect.Y - 2, rect.Width + 4, rect.Height + 4), Color.Black * 0.82f);
        sb.Draw(pixel, rect, bg * 0.95f);
        DrawRectOutline(sb, pixel, rect, border * alphaMult, hovered || owned ? 2 : 1);

        Vector2 center = new(rect.Center.X, rect.Center.Y);
        float time = Main.GlobalTimeWrappedHourly;

        if (owned || hovered)
        {
            sb.Draw(
                bloom, center, null,
                EffectDrawing.Emission(rarityCol, hovered ? 0.58f : 0.38f),
                0f, bloom.Size() * 0.5f, (rect.Width * 1.18f) / bloom.Width,
                SpriteEffects.None, 0f
            );
        }

        float ringScale = (rect.Width * 0.84f) / runeRing.Width;
        float spin = perk.Rarity switch
        {
            PerkRarity.Diabolical => -time * 0.65f,
            PerkRarity.Cataclysmic => time * 0.55f,
            PerkRarity.Angelic => time * 0.32f,
            _ => time * (owned ? 0.42f : 0.16f)
        };

        sb.Draw(
            runeRing, center, null,
            EffectDrawing.Emission(rarityCol, owned ? 0.58f : (hovered ? 0.45f : 0.26f)),
            spin,
            runeRing.Size() * 0.5f, ringScale, SpriteEffects.None, 0f
        );

        if (!string.IsNullOrWhiteSpace(perk.IconTexture) && ModContent.HasAsset(perk.IconTexture))
        {
            Texture2D iconTex = ModContent.Request<Texture2D>(perk.IconTexture).Value;
            float scale = Math.Min((rect.Width - 8f) / iconTex.Width, (rect.Height - 8f) / iconTex.Height);
            sb.Draw(iconTex, center, null, Color.White * (owned ? 1f : 0.78f), 0f, iconTex.Size() * 0.5f, scale, SpriteEffects.None, 0f);
        }
        else
        {
            string initial = string.IsNullOrEmpty(perk.DisplayName) ? "?" : perk.DisplayName.Substring(0, 1).ToUpperInvariant();
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            Vector2 charSize = font.MeasureString(initial) * 0.95f;
            ChatManager.DrawColorCodedStringWithShadow(
                sb, font, initial,
                center - charSize * 0.5f + new Vector2(0f, 1f),
                (owned ? Color.Lerp(rarityCol, highlightCol, 0.65f) : Color.Lerp(rarityCol, Color.White, 0.35f)) * alphaMult,
                0f, Vector2.Zero, new Vector2(0.95f)
            );
        }

        if (owned && (stacks > 1 || perk.MaxStacks > 1))
        {
            string rankStr = ToRoman(stacks);
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            Vector2 rSize = font.MeasureString(rankStr) * 0.68f;
            ChatManager.DrawColorCodedStringWithShadow(
                sb, font, rankStr,
                new Vector2(rect.Right - rSize.X - 3f, rect.Bottom - rSize.Y + 2f),
                highlightCol,
                0f, Vector2.Zero, new Vector2(0.68f)
            );
        }
    }

    private static void DrawCodexToggleButton(SpriteBatch sb, Rectangle rect, int activeCount, bool hovered, bool isOpen)
    {
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 crossCenter = new(rect.Center.X, rect.Center.Y);

        float glintWave = MathF.Max(0f, MathF.Sin(time * 2.4f));
        float glint = MathF.Pow(glintWave, 6f);
        if (hovered || isOpen)
            glint = Math.Max(glint, isOpen ? 0.95f : 0.75f);

        float flareStrength = 0.35f + 0.65f * glint;
        const float crossMaxLengthPx = 30f;

        Color crimsonGlow = new(220, 18, 42);
        Color goldGlow = new(255, 205, 75);

        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        sb.Draw(
            bloom,
            crossCenter,
            null,
            EffectDrawing.Emission(crimsonGlow, 0.42f * flareStrength),
            0f,
            bloom.Size() * 0.5f,
            (crossMaxLengthPx * 0.95f * (0.65f + 0.35f * glint)) / bloom.Width,
            SpriteEffects.None,
            0f
        );

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        Vector2 diamondOrigin = diamond.Size() * 0.5f;

        float horizLen = crossMaxLengthPx * (0.58f + 0.42f * glint);
        float horizThick = 4.6f + 2.4f * glint;
        float vertLen = crossMaxLengthPx * 1.12f * (0.58f + 0.42f * glint);
        float vertThick = 4.0f + 2.0f * glint;

        Color darkInk = new(18, 2, 6);
        Color flareColor = Color.Lerp(crimsonGlow, goldGlow, 0.35f + 0.65f * glint);
        Color coreColor = new(255, 245, 235);

        DrawSharpCrossRay(sb, diamond, diamondOrigin, crossCenter, 0f, horizLen, horizThick, darkInk, flareColor, coreColor, flareStrength);
        DrawSharpCrossRay(sb, diamond, diamondOrigin, crossCenter, MathHelper.PiOver2, vertLen, vertThick, darkInk, flareColor, coreColor, flareStrength * 0.94f);

        if (activeCount > 0)
        {
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            string countText = activeCount.ToString();
            Vector2 countSize = font.MeasureString(countText) * 0.68f;
            ChatManager.DrawColorCodedStringWithShadow(
                sb,
                font,
                countText,
                new Vector2(rect.Right - countSize.X - 1f, rect.Bottom - countSize.Y + 2f),
                new Color(255, 235, 195),
                0f,
                Vector2.Zero,
                new Vector2(0.68f)
            );
        }
    }

    private static void DrawSharpCrossRay(
        SpriteBatch sb,
        Texture2D diamond,
        Vector2 origin,
        Vector2 center,
        float rotation,
        float length,
        float thickness,
        Color darkInk,
        Color flareColor,
        Color coreColor,
        float strength)
    {
        sb.Draw(diamond, center, null, EffectDrawing.Surface(darkInk, 0.85f * strength),
            rotation, origin, new Vector2((length * 1.16f) / diamond.Width, (thickness * 1.45f) / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, EffectDrawing.Emission(flareColor, 0.95f * strength),
            rotation, origin, new Vector2(length / diamond.Width, thickness / diamond.Height), SpriteEffects.None, 0f);
        sb.Draw(diamond, center, null, EffectDrawing.Emission(coreColor, 0.95f * strength),
            rotation, origin, new Vector2((length * 0.68f) / diamond.Width, (thickness * 0.36f) / diamond.Height), SpriteEffects.None, 0f);
    }

    private static void DrawSelectionHeader(SpriteBatch sb, float centerX, float centerY, float alpha)
    {
        const string headerText = "CHOOSE A BLOOD COVENANT";
        DynamicSpriteFont font = FontAssets.DeathText.Value;
        const float scale = 0.52f;

        Vector2 size = font.MeasureString(headerText) * scale;
        Vector2 pos = new(centerX - size.X * 0.5f, centerY - size.Y * 0.5f);

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        sb.Draw(
            diamond,
            new Vector2(centerX, centerY + size.Y * 0.35f),
            null,
            EffectDrawing.Emission(new Color(215, 22, 46), 0.75f * alpha),
            0f,
            diamond.Size() * 0.5f,
            new Vector2((size.X * 1.45f) / diamond.Width, 6f / diamond.Height),
            SpriteEffects.None,
            0f
        );

        ChatManager.DrawColorCodedStringWithShadow(
            sb,
            font,
            headerText,
            pos,
            new Color(255, 225, 220) * alpha,
            0f,
            Vector2.Zero,
            new Vector2(scale)
        );
    }

    private static void DrawRectOutline(SpriteBatch sb, Texture2D pixel, Rectangle r, Color color, int thickness)
    {
        sb.Draw(pixel, new Rectangle(r.X, r.Y, r.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(r.X, r.Bottom - thickness, r.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(r.X, r.Y, thickness, r.Height), color);
        sb.Draw(pixel, new Rectangle(r.Right - thickness, r.Y, thickness, r.Height), color);
    }

    private static string ToRoman(int value) => value switch
    {
        1 => "I",
        2 => "II",
        3 => "III",
        4 => "IV",
        5 => "V",
        _ => value.ToString()
    };
}