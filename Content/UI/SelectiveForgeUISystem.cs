#nullable enable
using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;
using helluvia01.Content.Items.Currency;
using helluvia01.Content.Mechanics.Forging;

namespace helluvia01.Content.UI;

/// <summary>
/// Компактный готический UI-пикер для выборочной перековки одного слота (Alkahest Orb и будущие целевые сферы):
/// - Открывается рядом с курсором при ПКМ сферой по любому ISelectiveRerollableItem;
/// - Инпут-гард перед Vanilla: Inventory полностью блокирует прокликивание слотов инвентаря под окном;
/// - Позволяет быстро кликать по нужному слоту несколько раз подряд, сразу видя живой итог резонанса.
/// </summary>
public sealed class SelectiveForgeUISystem : ModSystem
{
    private const int PanelWidth = 396;
    private const int HeaderHeight = 46;
    private const int RowHeight = 40;
    private const int RowGap = 5;
    private const int FooterHeight = 44;
    private const int Padding = 12;

    private static readonly Color BgOuter = new(10, 14, 15, 244);
    private static readonly Color BgHeader = new(16, 26, 24, 250);
    private static readonly Color BorderEmerald = new(66, 208, 146, 235);
    private static readonly Color BorderInner = new(32, 74, 58, 220);
    private static readonly Color RowNormal = new(18, 24, 26, 232);
    private static readonly Color RowHover = new(24, 52, 42, 244);
    private static readonly Color RowLocked = new(26, 22, 16, 220);
    private static readonly Color SealedGold = new(255, 184, 77);
    private static readonly Color EmeraldBright = new(86, 242, 164);

    private static bool _isOpen;
    private static Item[]? _inv;
    private static int _context;
    private static int _slot;
    private static Item? _targetRef;
    private static int _orbItemType;
    private static Vector2 _panelPos;

    private static int _flashSlot = -1;
    private static float _flashTimer;
    private static Color _flashColor = EmeraldBright;

    private static readonly List<SelectiveSlotInfo> _slotBuffer = new(8);
    private static Rectangle _panelRect;
    private static Rectangle _closeRect;

    public static bool IsOpen => _isOpen;

    public override void Unload() => Close();

    public override void OnWorldUnload() => Close();

    public static void Close()
    {
        _isOpen = false;
        _inv = null;
        _targetRef = null;
        _flashSlot = -1;
        _flashTimer = 0f;
        _slotBuffer.Clear();
    }

    public static void Open(Item[] inv, int context, int slot, Item targetItem, int orbItemType)
    {
        if (Main.dedServ || targetItem.ModItem is not ISelectiveRerollableItem selective)
            return;

        _inv = inv;
        _context = context;
        _slot = slot;
        _targetRef = targetItem;
        _orbItemType = orbItemType;
        _isOpen = true;
        _flashSlot = -1;
        _flashTimer = 0f;

        _slotBuffer.Clear();
        selective.FillSelectiveSlots(_slotBuffer);
        int totalHeight = ComputePanelHeight(_slotBuffer.Count);

        Vector2 desired = Main.MouseScreen + new Vector2(22f, -totalHeight * 0.35f);
        float maxX = MathF.Max(12f, Main.screenWidth - PanelWidth - 14f);
        float maxY = MathF.Max(12f, Main.screenHeight - totalHeight - 14f);
        _panelPos = new Vector2(
            Math.Clamp(desired.X, 12f, maxX),
            Math.Clamp(desired.Y, 12f, maxY));

        RecomputeRects(_slotBuffer.Count);

        SoundEngine.PlaySound(SoundID.MenuOpen with { Pitch = 0.18f, Volume = 0.72f });
    }

    private static int ComputePanelHeight(int rowCount)
    {
        int rows = Math.Max(1, rowCount);
        return HeaderHeight + Padding + rows * RowHeight + Math.Max(0, rows - 1) * RowGap + Padding + FooterHeight;
    }

    private static void RecomputeRects(int rowCount)
    {
        int h = ComputePanelHeight(rowCount);
        float maxX = MathF.Max(12f, Main.screenWidth - PanelWidth - 14f);
        float maxY = MathF.Max(12f, Main.screenHeight - h - 14f);
        _panelPos = new Vector2(
            Math.Clamp(_panelPos.X, 12f, maxX),
            Math.Clamp(_panelPos.Y, 12f, maxY));

        int px = (int)_panelPos.X;
        int py = (int)_panelPos.Y;
        _panelRect = new Rectangle(px, py, PanelWidth, h);
        _closeRect = new Rectangle(px + PanelWidth - 30, py + 10, 22, 22);
    }

    private static bool ValidateOpenTarget(out Player player, out ISelectiveRerollableItem selective, out Item target)
    {
        player = Main.LocalPlayer;
        selective = null!;
        target = null!;

        if (!_isOpen || Main.dedServ || !Main.playerInventory || player == null || !player.active)
        {
            Close();
            return false;
        }

        if (Main.keyState.IsKeyDown(Keys.Escape))
        {
            Close();
            return false;
        }

        if (_inv == null || (uint)_slot >= (uint)_inv.Length)
        {
            Close();
            return false;
        }

        Item current = _inv[_slot];
        if (current != _targetRef || current.IsAir || current.favorited || current.ModItem is not ISelectiveRerollableItem sel)
        {
            Close();
            return false;
        }

        selective = sel;
        target = current;
        return true;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int invIdx = layers.FindIndex(l => l.Name.Equals("Vanilla: Inventory", StringComparison.Ordinal));
        if (invIdx != -1)
        {
            layers.Insert(invIdx, new LegacyGameInterfaceLayer(
                "helluvia01: Selective Forge Input Guard",
                HandleInputBeforeInventory,
                InterfaceScaleType.UI));
        }

        int mouseTextIdx = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        if (mouseTextIdx != -1)
        {
            layers.Insert(mouseTextIdx, new LegacyGameInterfaceLayer(
                "helluvia01: Selective Forge Panel",
                DrawPanel,
                InterfaceScaleType.UI));
        }
    }

    private static bool HandleInputBeforeInventory()
    {
        if (!ValidateOpenTarget(out Player player, out ISelectiveRerollableItem selective, out Item target))
            return true;

        if (_flashTimer > 0f)
            _flashTimer = MathF.Max(0f, _flashTimer - 1f / 60f);

        _slotBuffer.Clear();
        selective.FillSelectiveSlots(_slotBuffer);
        RecomputeRects(_slotBuffer.Count);

        Point mouse = Main.MouseScreen.ToPoint();
        bool inside = _panelRect.Contains(mouse);

        if (inside)
        {
            player.mouseInterface = true;
            Main.hoverItemName = string.Empty;

            bool leftClick = Main.mouseLeft && Main.mouseLeftRelease;
            bool rightClick = Main.mouseRight && Main.mouseRightRelease;

            if (leftClick)
            {
                Main.mouseLeftRelease = false;

                if (_closeRect.Contains(mouse))
                {
                    SoundEngine.PlaySound(SoundID.MenuClose with { Volume = 0.65f });
                    Close();
                    return true;
                }

                HandleRowClick(player, selective, target, mouse);
            }
            else if (rightClick)
            {
                Main.mouseRightRelease = false;
                SoundEngine.PlaySound(SoundID.MenuClose with { Volume = 0.60f });
                Close();
            }
        }
        else if (Main.mouseLeft && Main.mouseLeftRelease)
        {
            Close();
        }

        return true;
    }

    private static void HandleRowClick(Player player, ISelectiveRerollableItem selective, Item target, Point mouse)
    {
        int startY = _panelRect.Y + HeaderHeight + Padding;
        int rowX = _panelRect.X + Padding;
        int rowW = PanelWidth - Padding * 2;

        for (int i = 0; i < _slotBuffer.Count; i++)
        {
            Rectangle rowRect = new(rowX, startY + i * (RowHeight + RowGap), rowW, RowHeight);
            if (!rowRect.Contains(mouse))
                continue;

            SelectiveSlotInfo info = _slotBuffer[i];
            if (info.IsLocked)
            {
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.35f, Volume = 0.70f }, player.Center);
                CombatText.NewText(player.Hitbox, SealedGold, info.LockReason ?? "Slot is SEALED", dramatic: false);
                return;
            }

            if (CurrencyOrbHelpers.CountAvailableOrbs(player, _orbItemType) <= 0)
            {
                SoundEngine.PlaySound(SoundID.MenuClose with { Pitch = -0.25f, Volume = 0.70f }, player.Center);
                CombatText.NewText(player.Hitbox, new Color(242, 86, 102), "No Alkahest Orbs left", dramatic: false);
                return;
            }

            if (!selective.TryRerollSingleSlot(info.SlotIndex, player, Main.rand, out RerollResult result, out string? failReason))
            {
                SoundEngine.PlaySound(SoundID.MenuClose with { Pitch = -0.25f, Volume = 0.70f }, player.Center);
                if (!string.IsNullOrEmpty(failReason))
                    CombatText.NewText(player.Hitbox, new Color(242, 86, 102), failReason, dramatic: false);
                return;
            }

            CurrencyOrbHelpers.TryConsumeOneOrb(player, _orbItemType);
            CurrencyOrbHelpers.SyncModifiedSlot(player, target, _context, _slot);

            _flashSlot = info.SlotIndex;
            _flashTimer = 0.55f;
            _flashColor = result.AccentColor == default ? EmeraldBright : result.AccentColor;

            AlkahestOrb.EmitSelectiveRerollVfx(player, result);
            return;
        }
    }

    private static bool DrawPanel()
    {
        if (!ValidateOpenTarget(out Player player, out ISelectiveRerollableItem selective, out _))
            return true;

        _slotBuffer.Clear();
        selective.FillSelectiveSlots(_slotBuffer);
        RecomputeRects(_slotBuffer.Count);

        SpriteBatch sb = Main.spriteBatch;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Point mouse = Main.MouseScreen.ToPoint();

        Rectangle shadow = new(_panelRect.X + 4, _panelRect.Y + 5, _panelRect.Width, _panelRect.Height);
        sb.Draw(pixel, shadow, new Color(0, 0, 0, 145));

        sb.Draw(pixel, _panelRect, BgOuter);
        Rectangle headerRect = new(_panelRect.X + 1, _panelRect.Y + 1, _panelRect.Width - 2, HeaderHeight - 1);
        sb.Draw(pixel, headerRect, BgHeader);

        DrawBorder(sb, pixel, _panelRect, BorderEmerald, 2);
        Rectangle innerRect = new(_panelRect.X + 3, _panelRect.Y + 3, _panelRect.Width - 6, _panelRect.Height - 6);
        DrawBorder(sb, pixel, innerRect, BorderInner, 1);

        sb.Draw(pixel, new Rectangle(_panelRect.X + 8, _panelRect.Y + HeaderHeight, _panelRect.Width - 16, 1), new Color(66, 208, 146, 130));

        Utils.DrawBorderString(
            sb,
            "ALKAHEST FORGE",
            new Vector2(_panelRect.X + 14, _panelRect.Y + 7),
            EmeraldBright,
            0.84f);

        Utils.DrawBorderString(
            sb,
            selective.SelectiveHeaderTitle,
            new Vector2(_panelRect.X + 14, _panelRect.Y + 26),
            new Color(172, 206, 194),
            0.66f);

        int orbsLeft = CurrencyOrbHelpers.CountAvailableOrbs(player, _orbItemType);
        string orbText = orbsLeft > 0 ? $"ORBS: x{orbsLeft}" : "NO ORBS";
        Color orbCol = orbsLeft > 0 ? new Color(152, 255, 208) : new Color(242, 92, 108);
        Vector2 orbMeasure = FontAssets.MouseText.Value.MeasureString(orbText) * 0.72f;
        Rectangle badgeRect = new(_closeRect.X - (int)orbMeasure.X - 20, _panelRect.Y + 11, (int)orbMeasure.X + 12, 22);
        sb.Draw(pixel, badgeRect, orbsLeft > 0 ? new Color(18, 46, 36, 230) : new Color(48, 18, 22, 230));
        DrawBorder(sb, pixel, badgeRect, orbsLeft > 0 ? new Color(72, 218, 152, 180) : new Color(220, 74, 88, 180), 1);
        Utils.DrawBorderString(sb, orbText, new Vector2(badgeRect.X + 6, badgeRect.Y + 3), orbCol, 0.72f);

        bool hoverClose = _closeRect.Contains(mouse);
        sb.Draw(pixel, _closeRect, hoverClose ? new Color(156, 38, 52, 240) : new Color(36, 22, 28, 230));
        DrawBorder(sb, pixel, _closeRect, hoverClose ? new Color(255, 118, 132) : new Color(110, 68, 76), 1);
        Utils.DrawBorderString(sb, "X", new Vector2(_closeRect.X + 6, _closeRect.Y + 2), Color.White, 0.76f);

        int startY = _panelRect.Y + HeaderHeight + Padding;
        int rowX = _panelRect.X + Padding;
        int rowW = PanelWidth - Padding * 2;

        for (int i = 0; i < _slotBuffer.Count; i++)
        {
            SelectiveSlotInfo slot = _slotBuffer[i];
            Rectangle rowRect = new(rowX, startY + i * (RowHeight + RowGap), rowW, RowHeight);
            bool hover = !slot.IsLocked && rowRect.Contains(mouse) && orbsLeft > 0;

            Color bg = slot.IsLocked ? RowLocked : hover ? RowHover : RowNormal;
            sb.Draw(pixel, rowRect, bg);

            if (_flashTimer > 0f && _flashSlot == slot.SlotIndex)
            {
                float a = Math.Clamp(_flashTimer / 0.55f, 0f, 1f);
                sb.Draw(pixel, rowRect, _flashColor * (0.28f * a));
            }

            Color stripeCol = slot.IsLocked ? SealedGold : slot.AccentColor;
            sb.Draw(pixel, new Rectangle(rowRect.X, rowRect.Y, 4, rowRect.Height), stripeCol);

            Color rowBorder = slot.IsLocked
                ? new Color(196, 142, 54, 175)
                : hover
                    ? new Color(96, 246, 174, 230)
                    : new Color(46, 68, 64, 170);
            DrawBorder(sb, pixel, rowRect, rowBorder, 1);

            string numText = $"#{slot.SlotIndex + 1}";
            Utils.DrawBorderString(
                sb,
                numText,
                new Vector2(rowRect.X + 10, rowRect.Y + 10),
                slot.IsLocked ? SealedGold : new Color(142, 168, 162),
                0.76f);

            Utils.DrawBorderString(
                sb,
                slot.Label,
                new Vector2(rowRect.X + 38, rowRect.Y + 4),
                slot.AccentColor,
                0.78f);

            Utils.DrawBorderString(
                sb,
                slot.Detail,
                new Vector2(rowRect.X + 38, rowRect.Y + 21),
                new Color(196, 206, 204),
                0.66f);

            if (slot.IsLocked)
            {
                Rectangle tagRect = new(rowRect.Right - 72, rowRect.Y + 10, 64, 20);
                sb.Draw(pixel, tagRect, new Color(62, 42, 14, 230));
                DrawBorder(sb, pixel, tagRect, SealedGold * 0.85f, 1);
                Utils.DrawBorderString(sb, "SEALED", new Vector2(tagRect.X + 8, tagRect.Y + 3), SealedGold, 0.66f);
            }
            else
            {
                Rectangle tagRect = new(rowRect.Right - 72, rowRect.Y + 10, 64, 20);
                Color tagBg = hover ? new Color(34, 118, 82, 240) : new Color(22, 44, 38, 220);
                Color tagBorder = hover ? EmeraldBright : new Color(62, 134, 104, 180);
                Color tagTxt = orbsLeft > 0 ? (hover ? Color.White : EmeraldBright) : new Color(130, 140, 138);
                sb.Draw(pixel, tagRect, tagBg);
                DrawBorder(sb, pixel, tagRect, tagBorder, 1);
                Utils.DrawBorderString(sb, "REROLL", new Vector2(tagRect.X + 8, tagRect.Y + 3), tagTxt, 0.66f);
            }
        }

        int footerY = _panelRect.Bottom - FooterHeight;
        sb.Draw(pixel, new Rectangle(_panelRect.X + 8, footerY, _panelRect.Width - 16, 1), new Color(66, 208, 146, 100));

        string? summary = selective.GetSelectiveFooterSummary();
        if (!string.IsNullOrEmpty(summary))
        {
            if (summary.Length > 54)
                summary = summary[..51] + "...";
            Utils.DrawBorderString(
                sb,
                summary,
                new Vector2(_panelRect.X + 14, footerY + 6),
                new Color(255, 228, 146),
                0.67f);
        }

        Utils.DrawBorderString(
            sb,
            "LMB slot to reforge (1 orb) · RMB / Esc / outside to close",
            new Vector2(_panelRect.X + 14, footerY + 23),
            new Color(142, 170, 162),
            0.62f);

        return true;
    }

    private static void DrawBorder(SpriteBatch sb, Texture2D pixel, Rectangle r, Color color, int thickness)
    {
        sb.Draw(pixel, new Rectangle(r.X, r.Y, r.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(r.X, r.Bottom - thickness, r.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(r.X, r.Y, thickness, r.Height), color);
        sb.Draw(pixel, new Rectangle(r.Right - thickness, r.Y, thickness, r.Height), color);
    }
}
