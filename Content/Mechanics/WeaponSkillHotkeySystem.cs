#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace helluvia01.Content.Mechanics;

/// <summary>
/// Общая система хоткеев навыков оружия для всего мода helluvia01 (`Weapon Skill 1` -> `Weapon Skill 5`).
/// Позволяет любому оружию привязывать свои навыки 1..5 к единым настройкам управления без создания
/// отдельных биндов под каждый предмет!
/// </summary>
public sealed class WeaponSkillKeybindSystem : ModSystem
{
    public const int MaxSkillSlots = 5;
    private static readonly ModKeybind?[] _slots = new ModKeybind?[MaxSkillSlots];

    public static ModKeybind? Skill1 => _slots[0];
    public static ModKeybind? Skill2 => _slots[1];
    public static ModKeybind? Skill3 => _slots[2];
    public static ModKeybind? Skill4 => _slots[3];
    public static ModKeybind? Skill5 => _slots[4];

    public override void Load()
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < MaxSkillSlots; i++)
            _slots[i] = KeybindLoader.RegisterKeybind(Mod, $"Weapon Skill {i + 1}", "None");
    }

    public override void Unload()
    {
        for (int i = 0; i < MaxSkillSlots; i++)
            _slots[i] = null;
    }

    public static bool IsSlotJustPressed(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= MaxSkillSlots)
            return false;
        return _slots[slotIndex]?.JustPressed ?? false;
    }

    /// <summary>
    /// Возвращает индекс (0..maxSlots-1) нажатой в этом кадре клавиши Weapon Skill, либо -1.
    /// </summary>
    public static int GetJustPressedSlot(int maxSlots = MaxSkillSlots)
    {
        int lim = Math.Clamp(maxSlots, 0, MaxSkillSlots);
        for (int i = 0; i < lim; i++)
        {
            if (_slots[i]?.JustPressed == true)
                return i;
        }
        return -1;
    }

    /// <summary>
    /// Возвращает короткую подпись назначенной клавиши для HUD/колеса навыков (например, "[Z]" или "[S1]").
    /// </summary>
    public static string GetSlotKeyLabel(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= MaxSkillSlots)
            return "";
        ModKeybind? kb = _slots[slotIndex];
        if (kb != null)
        {
            var keys = kb.GetAssignedKeys();
            if (keys != null && keys.Count > 0 && !string.IsNullOrWhiteSpace(keys[0]))
                return keys[0];
        }
        return $"S{slotIndex + 1}";
    }
}

/// <summary>
/// Описание одного слота в общем радиальном колесе навыков оружия.
/// </summary>
public readonly record struct WeaponSkillSlotDescriptor(
    string ShortTitle,
    string Subtitle,
    int ManaCost,
    int CooldownTicksLeft,
    int MaxCooldownTicks,
    bool HasEnoughMana,
    Color AccentColor
);

/// <summary>
/// Переиспользуемое радиальное окно навыков оружия:
/// - Открывается ТОЛЬКО при удержании ПКМ;
/// - Пока ПКМ зажата, курсор выбирает нужный навык на колесе;
/// - Активация выбранного навыка происходит СРАЗУ в момент отпускания ПКМ!
/// </summary>
public sealed class WeaponSkillWheelController
{
    public const float CancelCenterRadiusPx = 22f;

    public bool IsOpen { get; private set; }
    public Vector2 AnchorScreen { get; private set; }
    public int HoveredSlot { get; private set; } = -1;
    public float OpenAnim01 { get; private set; }

    private bool _prevRmbDown;

    public void Close()
    {
        IsOpen = false;
        HoveredSlot = -1;
        OpenAnim01 = 0f;
        _prevRmbDown = false;
    }

    /// <summary>
    /// Обновляет состояние колеса каждый тик. Возвращает true и индекс слота (0..slotCount-1)
    /// в тот самый кадр, когда игрок отпускает ПКМ на выбранном навыке!
    /// </summary>
    public bool Update(Player player, bool canOpenNow, int slotCount, out int confirmedSlot)
    {
        confirmedSlot = -1;
        if (player.whoAmI != Main.myPlayer || slotCount <= 0)
        {
            Close();
            return false;
        }

        bool rmbDown = Main.mouseRight && !Main.mapFullscreen && !player.mouseInterface;

        if (!canOpenNow)
        {
            if (IsOpen)
                Close();
            _prevRmbDown = rmbDown;
            return false;
        }

        if (rmbDown)
        {
            if (!IsOpen && !_prevRmbDown)
            {
                IsOpen = true;
                AnchorScreen = new Vector2(Main.mouseX, Main.mouseY);
                HoveredSlot = -1;
                OpenAnim01 = 0.08f;
            }

            if (IsOpen)
            {
                OpenAnim01 = MathF.Min(1f, OpenAnim01 + 0.18f);
                Vector2 delta = new Vector2(Main.mouseX, Main.mouseY) - AnchorScreen;
                if (delta.LengthSquared() < CancelCenterRadiusPx * CancelCenterRadiusPx)
                {
                    HoveredSlot = -1;
                }
                else
                {
                    // Слот 0 сверху (-pi/2), далее по часовой стрелке: 0 = Верх, 1 = Право, 2 = Низ, 3 = Лево!
                    float ang = MathF.Atan2(delta.Y, delta.X) + MathHelper.PiOver2;
                    if (ang < 0f) ang += MathHelper.TwoPi;
                    float sector = MathHelper.TwoPi / slotCount;
                    int idx = (int)MathF.Floor((ang + sector * 0.5f) / sector) % slotCount;
                    HoveredSlot = Math.Clamp(idx, 0, slotCount - 1);
                }
            }
        }
        else if (IsOpen)
        {
            // Отпустили ПКМ -> мгновенно подтверждаем выбранный навык!
            if (HoveredSlot >= 0 && HoveredSlot < slotCount)
                confirmedSlot = HoveredSlot;

            IsOpen = false;
            HoveredSlot = -1;
            OpenAnim01 = 0f;
            _prevRmbDown = false;
            return confirmedSlot >= 0;
        }

        _prevRmbDown = rmbDown;
        return false;
    }

    /// <summary>
    /// Рисует стильное полупрозрачное радиальное колесо навыков в экранных координатах (InterfaceScaleType.UI / None).
    /// </summary>
    public void Draw(
        SpriteBatch sb,
        WeaponSkillSlotDescriptor[] slots,
        Color darkBg,
        Color primaryBorder,
        Color coreColor)
    {
        if (!IsOpen || slots == null || slots.Length == 0)
            return;

        float anim = OpenAnim01 * OpenAnim01 * (3f - 2f * OpenAnim01);
        float radius = MathHelper.Lerp(46f, 112f, anim);
        Texture2D pix = TextureAssets.MagicPixel.Value;
        Rectangle pixRect = new(0, 0, 1, 1);
        DynamicSpriteFont font = FontAssets.MouseText.Value;

        // 1. Центральный кружок отмены
        const int cSize = 36;
        Rectangle cRect = new((int)(AnchorScreen.X - cSize * 0.5f), (int)(AnchorScreen.Y - cSize * 0.5f), cSize, cSize);
        sb.Draw(pix, cRect, pixRect, darkBg * (0.76f * anim));
        DrawRectBorder(sb, pix, cRect, (HoveredSlot < 0 ? coreColor : primaryBorder) * (0.85f * anim), 2);
        const string cTxt = "×";
        Vector2 cOrig = font.MeasureString(cTxt) * 0.5f;
        sb.DrawString(font, cTxt, AnchorScreen + new Vector2(0f, 1f), (HoveredSlot < 0 ? coreColor : primaryBorder) * anim, 0f, cOrig, 0.72f, SpriteEffects.None, 0f);

        // 2. Карточки навыков по окружности (0 = Верх, 1 = Право, 2 = Низ, 3 = Лево)
        float sector = MathHelper.TwoPi / slots.Length;
        for (int i = 0; i < slots.Length; i++)
        {
            ref readonly WeaponSkillSlotDescriptor s = ref slots[i];
            float ang = -MathHelper.PiOver2 + i * sector;
            bool hovered = HoveredSlot == i;
            bool ready = s.CooldownTicksLeft <= 0 && s.HasEnoughMana;

            Vector2 cardCenter = AnchorScreen + ang.ToRotationVector2() * (radius + (hovered ? 12f : 0f));

            // Тонкая соединительная линия от центра к выбранному навыку
            if (hovered)
            {
                Vector2 lineDir = cardCenter - AnchorScreen;
                float lineLen = lineDir.Length();
                if (lineLen > 8f)
                {
                    sb.Draw(pix, AnchorScreen, pixRect, s.AccentColor * (0.80f * anim), lineDir.ToRotation(), new Vector2(0f, 0.5f), new Vector2(lineLen, 2.5f), SpriteEffects.None, 0f);
                }
            }

            int w = hovered ? 168 : 152;
            int h = hovered ? 56 : 50;
            Rectangle box = new((int)(cardCenter.X - w * 0.5f), (int)(cardCenter.Y - h * 0.5f), w, h);

            Color fillCol = hovered
                ? Color.Lerp(darkBg, s.AccentColor, 0.24f) * (0.94f * anim)
                : darkBg * (0.84f * anim);
            Color borderCol = hovered
                ? (ready ? coreColor : new Color(255, 110, 110))
                : (ready ? s.AccentColor * 0.85f : new Color(108, 112, 132) * 0.72f);

            sb.Draw(pix, box, pixRect, fillCol);
            DrawRectBorder(sb, pix, box, borderCol * anim, hovered ? 3 : 2);

            // Полоска перезарядки внизу карточки
            if (s.CooldownTicksLeft > 0 && s.MaxCooldownTicks > 0)
            {
                float frac = Math.Clamp(s.CooldownTicksLeft / (float)s.MaxCooldownTicks, 0f, 1f);
                int barW = (int)((w - 4) * frac);
                sb.Draw(pix, new Rectangle(box.X + 2, box.Bottom - 5, barW, 3), pixRect, new Color(255, 96, 112) * (0.92f * anim));
            }

            string keyTag = WeaponSkillKeybindSystem.GetSlotKeyLabel(i);
            string titleLine = $"[{keyTag}] {s.ShortTitle}";
            string statusLine = s.CooldownTicksLeft > 0
                ? $"CD {s.CooldownTicksLeft / 60f:0.0}s • {s.ManaCost} MP"
                : (!s.HasEnoughMana ? $"LOW MANA ({s.ManaCost} MP)" : $"{s.Subtitle} • {s.ManaCost} MP");

            Color titleCol = hovered ? coreColor : (ready ? s.AccentColor : new Color(156, 162, 182));
            Color subCol = s.CooldownTicksLeft > 0 || !s.HasEnoughMana
                ? new Color(255, 126, 126)
                : (hovered ? coreColor * 0.92f : new Color(188, 218, 244));

            Vector2 tOrig = font.MeasureString(titleLine) * 0.5f;
            Vector2 sOrig = font.MeasureString(statusLine) * 0.5f;
            Vector2 tPos = cardCenter + new Vector2(0f, -9f);
            Vector2 sPos = cardCenter + new Vector2(0f, 10f);

            sb.DrawString(font, titleLine, tPos + new Vector2(1.2f, 1.2f), Color.Black * anim, 0f, tOrig, hovered ? 0.62f : 0.56f, SpriteEffects.None, 0f);
            sb.DrawString(font, titleLine, tPos, titleCol * anim, 0f, tOrig, hovered ? 0.62f : 0.56f, SpriteEffects.None, 0f);
            sb.DrawString(font, statusLine, sPos + new Vector2(1.1f, 1.1f), Color.Black * anim, 0f, sOrig, 0.48f, SpriteEffects.None, 0f);
            sb.DrawString(font, statusLine, sPos, subCol * anim, 0f, sOrig, 0.48f, SpriteEffects.None, 0f);
        }
    }

    private static void DrawRectBorder(SpriteBatch sb, Texture2D pix, Rectangle r, Color col, int t)
    {
        Rectangle p = new(0, 0, 1, 1);
        sb.Draw(pix, new Rectangle(r.X, r.Y, r.Width, t), p, col);
        sb.Draw(pix, new Rectangle(r.X, r.Bottom - t, r.Width, t), p, col);
        sb.Draw(pix, new Rectangle(r.X, r.Y, t, r.Height), p, col);
        sb.Draw(pix, new Rectangle(r.Right - t, r.Y, t, r.Height), p, col);
    }
}
