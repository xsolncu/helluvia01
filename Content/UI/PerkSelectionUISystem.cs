#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Graphics;
using helluvia01.Content.Mechanics.Perks;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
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
        Profane = 1,
        Ascendant = 2,
        Cataclysmic = 3
    }

    private const int CardWidth = 316;
    private const int CardHeight = 435;
    private const int CardGap = 28;

    private const int HudIconSize = 36;
    private const int HudIconGap = 8;

    private readonly float[] _hoverAnim = new float[6];
    private float _openAnim;

    private bool _codexOpen;
    private bool _onlyOwned;
    private bool _waitMouseReleaseBeforePick;
    private CodexRarityFilter _rarityFilter = CodexRarityFilter.All;
    private int _scrollRowOffset;
    private readonly List<PerkDefinition> _sortedBuffer = new(32);

    public override void OnWorldUnload()
    {
        Array.Clear(_hoverAnim, 0, _hoverAnim.Length);
        _openAnim = 0f;
        _codexOpen = false;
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

        // 1. Всегда рисуем компактный HUD в левом нижнем углу (если не открыто окно выбора 3 карт)
        if (!perkPlayer.HasPendingSelection)
            DrawBottomLeftHud(sb, player, perkPlayer);

        // 2. Если открыт Кодекс всех перков — рисуем окно со списком и сортировкой по редкости
        if (_codexOpen && !perkPlayer.HasPendingSelection)
            DrawCodexWindow(sb, player, perkPlayer);

        // 3. Окно выбора 3 пактов (при использовании реликвии)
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
    // 1. ЛЕВЫЙ НИЖНИЙ HUD АКТИВНЫХ ПЕРКОВ + КНОПКА ОТКРЫТИЯ ОКНА
    // =========================================================================
    private void DrawBottomLeftHud(SpriteBatch sb, Player player, PerkPlayer perkPlayer)
    {
        Point mouse = Main.MouseScreen.ToPoint();
        int rowY = (Main.drawingPlayerChat ? Main.screenHeight - 86 : Main.screenHeight - 24) - HudIconSize;
        int cursorX = 22;

        // Собираем активные перки игрока и сортируем от высшей редкости к низшей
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

        // 1. Парящая звезда-крест открытия/закрытия Кодекса в начале ряда (без фона и рамки)
        Rectangle toggleRect = new(cursorX, rowY, HudIconSize, HudIconSize);
        bool toggleHover = toggleRect.Contains(mouse);
        if (toggleHover)
            player.mouseInterface = true;

        DrawCodexToggleButton(sb, toggleRect, _sortedBuffer.Count, toggleHover, _codexOpen);

        if (toggleHover && Main.mouseLeft && Main.mouseLeftRelease)
        {
            _codexOpen = !_codexOpen;
            _scrollRowOffset = 0;
            SoundEngine.PlaySound(SoundID.MenuTick);
        }

        cursorX += HudIconSize + HudIconGap + 4;

        // 2. Иконки активных перков в ряд справа от звезды
        PerkDefinition? hoveredHudPerk = null;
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
                hoveredHudRect = iconRect;
            }

            DrawPerkSigilIcon(sb, iconRect, perk, stacks, owned: true, hovered: hovered);
            cursorX += HudIconSize + HudIconGap;
        }

        // Карточка перка раскрывается вверх над наведённой иконкой
        if (hoveredHudPerk != null && !_codexOpen)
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
    }

    // =========================================================================
    // 2. ОКНО ВСЕХ ПЕРКОВ С СОРТИРОВКОЙ ПО РЕДКОСТИ СВЕРХУ
    // =========================================================================
    private void DrawCodexWindow(SpriteBatch sb, Player player, PerkPlayer perkPlayer)
    {
        if (Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Escape))
        {
            _codexOpen = false;
            SoundEngine.PlaySound(SoundID.MenuClose);
            return;
        }

        Point mouse = Main.MouseScreen.ToPoint();
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        DynamicSpriteFont font = FontAssets.MouseText.Value;

        const int panelW = 660;
        const int panelH = 490;
        int panelX = (Main.screenWidth - panelW) / 2 - 140;
        if (panelX < 74)
            panelX = 74;
        int panelY = (Main.screenHeight - panelH) / 2;

        Rectangle panelRect = new(panelX, panelY, panelW, panelH);
        if (panelRect.Contains(mouse))
            player.mouseInterface = true;

        // Подложка и двойная рамка окна в стиле карт helluvia01
        sb.Draw(pixel, new Rectangle(panelRect.X - 4, panelRect.Y - 4, panelRect.Width + 8, panelRect.Height + 8), Color.Black * 0.84f);
        sb.Draw(pixel, panelRect, new Color(10, 4, 12) * 0.96f);
        DrawRectOutline(sb, pixel, panelRect, new Color(55, 8, 18), 2);
        DrawRectOutline(sb, pixel, new Rectangle(panelRect.X + 2, panelRect.Y + 2, panelRect.Width - 4, panelRect.Height - 4), new Color(195, 22, 46), 1);

        // Заголовок окна и кнопка закрытия [X]
        ChatManager.DrawColorCodedStringWithShadow(
            sb,
            FontAssets.DeathText.Value,
            "BLOOD COVENANTS",
            new Vector2(panelRect.X + 20f, panelRect.Y + 14f),
            new Color(255, 215, 210),
            0f,
            Vector2.Zero,
            new Vector2(0.42f)
        );

        int ownedRanks = 0;
        foreach (int s in perkPlayer.ActiveStacks.Values)
            ownedRanks += s;

        // Кнопка [CLEAR ALL] для мгновенного сброса всех перков
        const string clearLabel = "CLEAR ALL";
        int clearW = (int)(font.MeasureString(clearLabel).X * 0.74f) + 14;
        Rectangle clearRect = new(panelRect.Right - 46 - clearW, panelRect.Y + 13, clearW, 22);
        bool clearHover = clearRect.Contains(mouse);
        sb.Draw(pixel, clearRect, (clearHover ? new Color(125, 18, 36) : new Color(42, 8, 16)) * 0.95f);
        DrawRectOutline(sb, pixel, clearRect, clearHover ? new Color(255, 130, 145) : new Color(145, 22, 42), 1);
        ChatManager.DrawColorCodedStringWithShadow(
            sb, font, clearLabel,
            new Vector2(clearRect.X + 7f, clearRect.Y + 3f),
            clearHover ? Color.White : new Color(235, 165, 175),
            0f, Vector2.Zero, new Vector2(0.74f)
        );

        if (clearHover && Main.mouseLeft && Main.mouseLeftRelease)
        {
            perkPlayer.ClearPerks();
            SoundEngine.PlaySound(SoundID.MenuClose);
        }

        // Кнопка [TEST ROLL] для вызова окна выбора 3 карт без расхода реликвии
        const string rollLabel = "TEST ROLL";
        int rollW = (int)(font.MeasureString(rollLabel).X * 0.74f) + 14;
        Rectangle rollRect = new(clearRect.X - 8 - rollW, panelRect.Y + 13, rollW, 22);
        bool rollHover = rollRect.Contains(mouse);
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
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.25f, Volume = 0.8f });
                return;
            }
        }

        string counterText = $"RANKS: {ownedRanks}";
        Vector2 counterSize = font.MeasureString(counterText) * 0.78f;
        ChatManager.DrawColorCodedStringWithShadow(
            sb,
            font,
            counterText,
            new Vector2(rollRect.X - 12f - counterSize.X, panelRect.Y + 16f),
            new Color(215, 195, 200),
            0f,
            Vector2.Zero,
            new Vector2(0.78f)
        );

        Rectangle closeRect = new(panelRect.Right - 36, panelRect.Y + 12, 24, 24);
        bool closeHover = closeRect.Contains(mouse);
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
            SoundEngine.PlaySound(SoundID.MenuClose);
            return;
        }

        // ---------------------------------------------------------------------
        // ВЕРХНЯЯ ПАНЕЛЬ СОРТИРОВКИ ПО РЕДКОСТИ (ALL / PROFANE / ASCENDANT / CATACLYSMIC)
        // ---------------------------------------------------------------------
        int tabY = panelRect.Y + 48;
        int tabX = panelRect.X + 18;
        const int tabH = 26;
        const int tabGap = 8;

        (CodexRarityFilter filter, string label, Color accent)[] tabs =
        {
            (CodexRarityFilter.All, "ALL (BY RARITY)", new Color(220, 200, 205)),
            (CodexRarityFilter.Profane, "PROFANE", new Color(215, 35, 58)),
            (CodexRarityFilter.Ascendant, "ASCENDANT", new Color(255, 205, 75)),
            (CodexRarityFilter.Cataclysmic, "CATACLYSMIC", new Color(255, 55, 85))
        };

        for (int t = 0; t < tabs.Length; t++)
        {
            var tab = tabs[t];
            int tabW = (int)(font.MeasureString(tab.label).X * 0.78f) + 18;
            Rectangle tabRect = new(tabX, tabY, tabW, tabH);
            bool active = _rarityFilter == tab.filter;
            bool hover = tabRect.Contains(mouse);

            Color bg = active
                ? Color.Lerp(Color.Black, tab.accent, 0.34f)
                : (hover ? new Color(36, 12, 20) : new Color(18, 6, 12));
            Color border = active ? tab.accent : (hover ? tab.accent * 0.75f : new Color(75, 18, 30));

            sb.Draw(pixel, tabRect, bg * 0.96f);
            DrawRectOutline(sb, pixel, tabRect, border, active ? 2 : 1);

            ChatManager.DrawColorCodedStringWithShadow(
                sb,
                font,
                tab.label,
                new Vector2(tabRect.X + 9f, tabRect.Y + 5f),
                active ? Color.White : Color.Lerp(tab.accent, Color.White, 0.35f),
                0f,
                Vector2.Zero,
                new Vector2(0.78f)
            );

            if (hover && Main.mouseLeft && Main.mouseLeftRelease)
            {
                _rarityFilter = tab.filter;
                _scrollRowOffset = 0;
                SoundEngine.PlaySound(SoundID.MenuTick);
            }

            tabX += tabW + tabGap;
        }

        // Переключатель "ONLY BOUND" (показать только мои перки) справа в той же строке
        string ownedLabel = _onlyOwned ? "ONLY BOUND: ON" : "ONLY BOUND: OFF";
        int ownedW = (int)(font.MeasureString(ownedLabel).X * 0.76f) + 16;
        Rectangle ownedRect = new(panelRect.Right - 18 - ownedW, tabY, ownedW, tabH);
        bool ownedHover = ownedRect.Contains(mouse);
        sb.Draw(pixel, ownedRect, (_onlyOwned ? new Color(85, 14, 28) : new Color(18, 6, 12)) * 0.96f);
        DrawRectOutline(sb, pixel, ownedRect, _onlyOwned ? new Color(255, 125, 145) : new Color(75, 18, 30), 1);
        ChatManager.DrawColorCodedStringWithShadow(
            sb, font, ownedLabel,
            new Vector2(ownedRect.X + 8f, ownedRect.Y + 5f),
            _onlyOwned ? new Color(255, 220, 225) : new Color(175, 160, 165),
            0f, Vector2.Zero, new Vector2(0.76f)
        );

        if (ownedHover && Main.mouseLeft && Main.mouseLeftRelease)
        {
            _onlyOwned = !_onlyOwned;
            _scrollRowOffset = 0;
            SoundEngine.PlaySound(SoundID.MenuTick);
        }

        // Разделительная линия под панелью фильтров
        sb.Draw(
            diamond,
            new Vector2(panelRect.Center.X, tabY + tabH + 10f),
            null,
            EffectDrawing.Emission(new Color(215, 24, 48), 0.75f),
            0f,
            diamond.Size() * 0.5f,
            new Vector2((panelW - 36f) / diamond.Width, 4f / diamond.Height),
            SpriteEffects.None,
            0f
        );

        // ---------------------------------------------------------------------
        // СБОР И СОРТИРОВКА ПЕРКОВ ПО ВЫБРАННОЙ РЕДКОСТИ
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
            // 1. Если выбрана конкретная редкость сверху — поднимаем её на самый верх
            if (_rarityFilter != CodexRarityFilter.All)
            {
                PerkRarity target = (PerkRarity)((byte)_rarityFilter - 1);
                bool aMatch = a.Rarity == target;
                bool bMatch = b.Rarity == target;
                if (aMatch != bMatch)
                    return aMatch ? -1 : 1;
            }

            // 2. Сортировка по редкости (Cataclysmic -> Ascendant -> Profane)
            int rarityCmp = b.Rarity.CompareTo(a.Rarity);
            if (rarityCmp != 0)
                return rarityCmp;

            // 3. Принятые игроком перки выше непринятых
            bool aOwned = perkPlayer.GetStacks(a.Name) > 0;
            bool bOwned = perkPlayer.GetStacks(b.Name) > 0;
            if (aOwned != bOwned)
                return aOwned ? -1 : 1;

            return string.Compare(a.DisplayName, b.DisplayName, StringComparison.Ordinal);
        });

        // ---------------------------------------------------------------------
        // СЕТКА КАРТОЧЕК/ЯЧЕЕК ПЕРКОВ ВНУТРИ ОКНА (2 КОЛОНКИ × 5 СТРОК)
        // ---------------------------------------------------------------------
        const int cols = 2;
        const int visibleRows = 5;
        const int cellW = 304;
        const int cellH = 66;
        const int cellGapX = 14;
        const int cellGapY = 10;

        int gridStartX = panelRect.X + 18;
        int gridStartY = tabY + tabH + 20;

        int totalRows = (int)Math.Ceiling(_sortedBuffer.Count / (float)cols);
        int maxScroll = Math.Max(0, totalRows - visibleRows);
        _scrollRowOffset = Math.Clamp(_scrollRowOffset, 0, maxScroll);

        if (panelRect.Contains(mouse) && Terraria.GameInput.PlayerInput.ScrollWheelDeltaForUI != 0)
        {
            int dir = Math.Sign(Terraria.GameInput.PlayerInput.ScrollWheelDeltaForUI);
            _scrollRowOffset = Math.Clamp(_scrollRowOffset - dir, 0, maxScroll);
        }

        PerkDefinition? hoveredCodexPerk = null;

        if (_sortedBuffer.Count == 0)
        {
            ChatManager.DrawColorCodedStringWithShadow(
                sb, font, "No Blood Covenants bound yet.",
                new Vector2(gridStartX + 12f, gridStartY + 18f),
                new Color(165, 150, 160), 0f, Vector2.Zero, new Vector2(0.95f)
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

                // Если включён фильтр конкретной редкости — слегка затемняем перки других редкостей ниже по списку
                bool matchesFilter = _rarityFilter == CodexRarityFilter.All
                    || perk.Rarity == (PerkRarity)((byte)_rarityFilter - 1);

                int cx = gridStartX + col * (cellW + cellGapX);
                int cy = gridStartY + row * (cellH + cellGapY);
                Rectangle cellRect = new(cx, cy, cellW, cellH);

                bool cellHover = cellRect.Contains(mouse);
                if (cellHover)
                {
                    hoveredCodexPerk = perk;
                    perk.PreviewVisual(player, stacks > 0 ? stacks : 1);
                }

                Color rarityCol = GetRarityColor(perk.Rarity);
                float dimMult = matchesFilter ? 1f : 0.45f;

                Color cellBg = owned
                    ? Color.Lerp(new Color(16, 6, 14), rarityCol, 0.22f)
                    : new Color(12, 6, 12);
                Color cellBorder = cellHover
                    ? Color.Lerp(rarityCol, Color.White, 0.35f)
                    : (owned ? rarityCol * 0.85f : new Color(58, 22, 32));

                sb.Draw(pixel, cellRect, cellBg * (0.94f * dimMult));
                DrawRectOutline(sb, pixel, cellRect, cellBorder * dimMult, cellHover || owned ? 2 : 1);

                // Иконка сигила слева внутри ячейки
                Rectangle sigilRect = new(cellRect.X + 10, cellRect.Y + (cellH - 44) / 2, 44, 44);
                DrawPerkSigilIcon(sb, sigilRect, perk, stacks, owned, cellHover);

                // Название перка
                Color titleCol = (owned ? Color.White : new Color(185, 175, 180)) * dimMult;
                ChatManager.DrawColorCodedStringWithShadow(
                    sb, font, perk.DisplayName,
                    new Vector2(sigilRect.Right + 10f, cellRect.Y + 10f),
                    titleCol, 0f, Vector2.Zero, new Vector2(0.88f)
                );

                // Подзаголовок: редкость и ранг
                string rarityName = perk.Rarity.ToString().ToUpperInvariant();
                string statusText = owned
                    ? $"{rarityName}  •  RANK {stacks}/{perk.MaxStacks}"
                    : $"{rarityName}  •  UNBOUND";

                Color statusCol = (owned ? rarityCol : new Color(130, 115, 125)) * dimMult;
                ChatManager.DrawColorCodedStringWithShadow(
                    sb, font, statusText,
                    new Vector2(sigilRect.Right + 10f, cellRect.Y + 35f),
                    statusCol, 0f, Vector2.Zero, new Vector2(0.76f)
                );

                // Кнопки управления рангами [-] и [+] справа внутри ячейки
                Rectangle minusRect = new(cellRect.Right - 56, cellRect.Y + (cellH - 22) / 2, 22, 22);
                Rectangle plusRect = new(cellRect.Right - 30, cellRect.Y + (cellH - 22) / 2, 22, 22);

                bool canRemove = stacks > 0;
                bool canAdd = stacks < perk.MaxStacks;
                bool minusHover = canRemove && minusRect.Contains(mouse);
                bool plusHover = canAdd && plusRect.Contains(mouse);

                // Кнопка [-]
                sb.Draw(pixel, minusRect, (minusHover ? new Color(135, 22, 42) : new Color(28, 10, 16)) * (canRemove ? 0.95f : 0.45f));
                DrawRectOutline(sb, pixel, minusRect, (minusHover ? new Color(255, 130, 145) : new Color(120, 28, 44)) * (canRemove ? 1f : 0.45f), 1);
                ChatManager.DrawColorCodedStringWithShadow(
                    sb, font, "-",
                    new Vector2(minusRect.X + 7f, minusRect.Y + 1f),
                    (minusHover ? Color.White : new Color(235, 150, 165)) * (canRemove ? 1f : 0.4f),
                    0f, Vector2.Zero, new Vector2(0.85f)
                );

                // Кнопка [+]
                sb.Draw(pixel, plusRect, (plusHover ? new Color(95, 72, 18) : new Color(28, 22, 10)) * (canAdd ? 0.95f : 0.45f));
                DrawRectOutline(sb, pixel, plusRect, (plusHover ? new Color(255, 225, 115) : new Color(165, 125, 38)) * (canAdd ? 1f : 0.45f), 1);
                ChatManager.DrawColorCodedStringWithShadow(
                    sb, font, "+",
                    new Vector2(plusRect.X + 6f, plusRect.Y + 1f),
                    (plusHover ? Color.White : new Color(255, 215, 110)) * (canAdd ? 1f : 0.4f),
                    0f, Vector2.Zero, new Vector2(0.85f)
                );

                // Обработка кликов: [-] или ПКМ по ячейке снимает ранг, [+] или ЛКМ по ячейке добавляет ранг
                if (minusHover && Main.mouseLeft && Main.mouseLeftRelease)
                {
                    if (perkPlayer.TryRemovePerk(perk))
                        SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.25f });
                }
                else if (plusHover && Main.mouseLeft && Main.mouseLeftRelease)
                {
                    if (perkPlayer.TryGrantPerk(perk))
                        SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.2f });
                }
                else if (cellHover && !minusRect.Contains(mouse) && !plusRect.Contains(mouse))
                {
                    if (Main.mouseLeft && Main.mouseLeftRelease && perkPlayer.TryGrantPerk(perk))
                        SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.2f });
                    else if (Main.mouseRight && Main.mouseRightRelease && perkPlayer.TryRemovePerk(perk))
                        SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.25f });
                }
            }
        }

        // Если курсор наведён на любую ячейку — показываем справа от окна полноценную карточку перка
        if (hoveredCodexPerk != null)
        {
            int stacks = perkPlayer.GetStacks(hoveredCodexPerk.Name);
            int previewStacks = stacks > 0 ? stacks - 1 : 0;
            TooltipProfile profile = hoveredCodexPerk.BuildTooltipProfile(previewStacks, CardWidth - 36f);

            int cardX = panelRect.Right + 14;
            if (cardX + CardWidth > Main.screenWidth - 12)
                cardX = Math.Max(12, panelRect.X - CardWidth - 14);

            int dynamicH = CustomTooltipRenderer.MeasureCardHeight(hoveredCodexPerk.DisplayName, profile, CardWidth, CardHeight);
            int cardY = Math.Clamp(panelRect.Y + 24, 16, Main.screenHeight - dynamicH - 16);
            CustomTooltipRenderer.DrawCustomCard(new Rectangle(cardX, cardY, CardWidth, dynamicH), hoveredCodexPerk.DisplayName, profile, hoverGlow: 0.85f);
        }
    }

    // =========================================================================
    // 3. МОДАЛЬНОЕ ОКНО ВЫБОРА ИЗ 3 ПЕРКОВ (ПРИ ИСПОЛЬЗОВАНИИ РЕЛИКВИИ)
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

        // 1. Предварительно считаем профили и высоту всех карт, чтобы найти самую высокую верхнюю границу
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
            int topY = Math.Max(68, baseY - yAdjust); // Оставляем минимум 68 px сверху для заголовка
            cardTops[i] = topY;

            if (topY < minCardTopY)
                minCardTopY = topY;
        }

        Point mouse = Main.MouseScreen.ToPoint();
        ScreenDistortionProfile previewDistortion = ScreenDistortionProfile.None;

        // 2. Рисуем карточки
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

                    // Мягкая вспышка экрана в цвет редкости принятого пакта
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

        // 3. Рисуем заголовок строго над самой высокой карточкой и поверх слоя карт
        float headerY = Math.Max(26f, minCardTopY - 38f);
        DrawSelectionHeader(sb, Main.screenWidth * 0.5f, headerY, _openAnim);

        if (!previewDistortion.IsEmpty)
        {
            previewDistortion.SubmitTo(player.MountedCenter);
        }
    }
    // =========================================================================
    // ВСПОМОГАТЕЛЬНАЯ ОТРИСОВКА СИГИЛОВ, КНОПОК И ЗАГОЛОВКОВ
    // =========================================================================
    private static (Color color, float peakAlpha, int fadeOutTicks) GetRarityFlashStyle(PerkRarity rarity) => rarity switch
    {
        PerkRarity.Ascendant => (new Color(255, 205, 75), 0.34f, 24),
        PerkRarity.Cataclysmic => (new Color(245, 32, 62), 0.42f, 28),
        PerkRarity.Diabolical => (new Color(220, 14, 42), 0.48f, 34),
        _ => (new Color(205, 35, 58), 0.28f, 20) // Profane и базовые
    };
    private static void DrawPerkSigilIcon(SpriteBatch sb, Rectangle rect, PerkDefinition perk, int stacks, bool owned, bool hovered)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D runeRing = EffectDrawing.SeraphicRuneRing;

        Color rarityCol = GetRarityColor(perk.Rarity);
        float alphaMult = owned ? 1f : 0.45f;

        Color bg = owned
            ? Color.Lerp(new Color(12, 4, 12), rarityCol, 0.24f)
            : new Color(10, 5, 10);
        Color border = hovered
            ? Color.Lerp(rarityCol, Color.White, 0.4f)
            : (owned ? rarityCol : new Color(65, 28, 38));

        sb.Draw(pixel, new Rectangle(rect.X - 2, rect.Y - 2, rect.Width + 4, rect.Height + 4), Color.Black * 0.82f);
        sb.Draw(pixel, rect, bg * 0.95f);
        DrawRectOutline(sb, pixel, rect, border * alphaMult, hovered || owned ? 2 : 1);

        Vector2 center = new(rect.Center.X, rect.Center.Y);
        float time = Main.GlobalTimeWrappedHourly;

        if (owned)
        {
            sb.Draw(
                bloom, center, null,
                EffectDrawing.Emission(rarityCol, hovered ? 0.55f : 0.35f),
                0f, bloom.Size() * 0.5f, (rect.Width * 1.15f) / bloom.Width,
                SpriteEffects.None, 0f
            );
        }

        // Если задан свой спрайт IconTexture — рисуем его, иначе процедурный рунический сигил с монограммой
        if (!string.IsNullOrWhiteSpace(perk.IconTexture) && ModContent.HasAsset(perk.IconTexture))
        {
            Texture2D iconTex = ModContent.Request<Texture2D>(perk.IconTexture).Value;
            float scale = Math.Min((rect.Width - 6f) / iconTex.Width, (rect.Height - 6f) / iconTex.Height);
            sb.Draw(iconTex, center, null, Color.White * alphaMult, 0f, iconTex.Size() * 0.5f, scale, SpriteEffects.None, 0f);
        }
        else
        {
            float ringScale = (rect.Width * 0.78f) / runeRing.Width;
            sb.Draw(
                runeRing, center, null,
                EffectDrawing.Emission(rarityCol, (owned ? 0.48f : 0.18f)),
                time * (owned ? 0.45f : 0.12f),
                runeRing.Size() * 0.5f, ringScale, SpriteEffects.None, 0f
            );

            string initial = string.IsNullOrEmpty(perk.DisplayName) ? "?" : perk.DisplayName.Substring(0, 1).ToUpperInvariant();
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            Vector2 charSize = font.MeasureString(initial) * 0.95f;
            ChatManager.DrawColorCodedStringWithShadow(
                sb, font, initial,
                center - charSize * 0.5f + new Vector2(0f, 1f),
                (owned ? Color.Lerp(rarityCol, Color.White, 0.55f) : new Color(130, 115, 125)) * alphaMult,
                0f, Vector2.Zero, new Vector2(0.95f)
            );
        }

        // Римская цифра ранга в правом нижнем углу иконки (если ранг > 1 или MaxStacks > 1)
        if (owned && (stacks > 1 || perk.MaxStacks > 1))
        {
            string rankStr = ToRoman(stacks);
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            Vector2 rSize = font.MeasureString(rankStr) * 0.68f;
            ChatManager.DrawColorCodedStringWithShadow(
                sb, font, rankStr,
                new Vector2(rect.Right - rSize.X - 3f, rect.Bottom - rSize.Y + 2f),
                new Color(255, 235, 180),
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

        // Мягкий ореол под крестом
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

    private static Color GetRarityColor(PerkRarity rarity) => rarity switch
    {
        PerkRarity.Ascendant => new Color(255, 205, 75),
        PerkRarity.Cataclysmic => new Color(245, 35, 62),
        _ => new Color(215, 35, 58)
    };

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