#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using helluvia01.Content.Projectiles;
using helluvia01.Content.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.Items.Weapons.Melee;

/// <summary>
/// Управляет экзо-чакрамом Prism-Halo Chakram (Post-Exo Mechs / Draedon · Тир 9 #2 · Melee · v92_3 — Full Radar & Tech Overhaul!):
/// - Компактный чакрам (-50% размера, -15% радиус) летает по 3D-орбите вокруг оси игрока и вдоль дуг ЛКМ;
/// - ЛКМ (<3 чакрамов): 4-шаговое комбо с тактическим радарным шлейфом (`ExoChakramSlash.fx`, БЕЗ остаточной сетки!);
/// - ЛКМ (3/3 чакрамов): бросок сверх-быстрого чакрама через 2 3D-кольца перед игроком с зелёно-клетчатым `010101101` трейлом
///   (`ExoChakramBinaryTrail.fx`); рикошетит через чакрамы и наводится СТРОГО на цели ВНУТРИ голографической области между ними (-50% урона рикошета);
/// - Рывок на стоящий чакрам (курсором при дэше или пролётом через него): чакрам исчезает и выстреливает в ближайшую цель!
/// - Навыки (удержание ПКМ -> отпускание или глобальные бинды Weapon Skill 1–4):
///   1. Prism Chakram Deploy / Reposition / Warp-Cleave (3× 22с КД, 0с между бросками, перестановка старейшего в КД!, телепорт 8с):
///      кидает чакрам в курсор (или переставляет самый давний, если все заряды в КД!); повторное нажатие на чакрам —
///      телепорт с 0.25с неуязвимостью и ударом в сторону курсора ровно через 0.25с!
///   2. Exo-Recall (35с КД • 100 MP): заменяет следующие 3 дэша на техно-телепорт <=600px (КД 0!) + 360° вертикальный удар;
///   3. Holo-Laser (20с КД • 110 MP): заряд 0.6с -> удержание широкого (+40%) объёмного лазера с искажением, +30% WASD-левитацией,
///      выхлопом частиц от движения и автоматическим рикошетом через стоящие чакрамы в ближайшую цель!
///   4. Prism Array (18с КД • 150 MP): удержание -> всё больше растущих чакрамов из зелёных голопорталов с лазерными связями;
///      >3.5с удержания -> Emergency Tech-Warp (>=700px от босса при получении урона)!
/// </summary>

/// <summary>
/// Выделенное 5-слотовое радиальное меню выбора для Prism-Halo Chakram (v92_9):
/// устраняет наложение двух нижних карточек ([V] и [C]) — гарантированный зазор >=56px между всеми 5 слотами!
/// </summary>
public readonly record struct ExoChakramWheelSlot(
    string Title,
    string Subtitle,
    int ManaCost,
    int CooldownTicks,
    int MaxCooldownTicks,
    bool CanAfford,
    Color AccentColor
);

public sealed class ExoChakramSkillWheel
{
    private const int OpenHoldTicks = 9;
    private const float DeadZonePx = 26f;

    public bool IsOpen { get; private set; }
    private bool _rmbWasDown;
    private int _rmbHoldTicks;
    private Vector2 _centerScreen;
    private int _hoveredSlot = -1;

    private static readonly Vector2[] SlotOffsets = new Vector2[]
    {
        new(   0f, -142f), // 0: Верх (-90°) — Deploy Prism / Warp
        new( 212f,  -46f), // 1: Право-верх (-18°) — XS-Twin Escort
        new( 130f,  126f), // 2: Право-низ (+54°) — Holo-Laser
        new(-130f,  126f), // 3: Лево-низ (+126°) — Prism Array
        new(-212f,  -46f)  // 4: Лево-верх (+198°) — Holo-Anchor
    };

    public void Close()
    {
        IsOpen = false;
        _rmbHoldTicks = 0;
        _hoveredSlot = -1;
    }

    public bool Update(Player player, bool allowed, int slotCount, out int confirmedSlot)
    {
        confirmedSlot = -1;
        if (!allowed || player.mouseInterface || Main.playerInventory || Main.inFancyUI)
        {
            Close();
            _rmbWasDown = Main.mouseRight;
            return false;
        }

        bool rmbDown = Main.mouseRight;
        if (rmbDown)
        {
            if (!_rmbWasDown)
            {
                _rmbHoldTicks = 0;
                _centerScreen = Main.MouseScreen;
            }
            _rmbHoldTicks++;
            if (!IsOpen && _rmbHoldTicks >= OpenHoldTicks)
            {
                IsOpen = true;
                _centerScreen = Main.MouseScreen;
            }

            if (IsOpen)
            {
                Vector2 delta = Main.MouseScreen - _centerScreen;
                if (delta.LengthSquared() < DeadZonePx * DeadZonePx)
                {
                    _hoveredSlot = -1;
                }
                else
                {
                    float ang = delta.ToRotation(); // -Pi..Pi
                    float rel = ang + MathHelper.PiOver2; // 0 = вверх (-90°)
                    if (rel < 0f) rel += MathHelper.TwoPi;
                    float sectorSize = MathHelper.TwoPi / Math.Max(1, slotCount);
                    int idx = (int)MathF.Floor((rel + sectorSize * 0.5f) / sectorSize) % Math.Max(1, slotCount);
                    _hoveredSlot = Math.Clamp(idx, 0, Math.Max(0, slotCount - 1));
                }
            }
        }
        else if (_rmbWasDown)
        {
            if (IsOpen && _hoveredSlot >= 0 && _hoveredSlot < slotCount)
                confirmedSlot = _hoveredSlot;
            Close();
        }

        _rmbWasDown = rmbDown;
        return confirmedSlot >= 0;
    }

    private static void DrawBorderedRect(SpriteBatch sb, Rectangle rect, Color fill, Color border, int thickness = 2)
    {
        Texture2D pix = TextureAssets.MagicPixel.Value;
        sb.Draw(pix, rect, fill);
        sb.Draw(pix, new Rectangle(rect.X, rect.Y, rect.Width, thickness), border);
        sb.Draw(pix, new Rectangle(rect.X, rect.Bottom - thickness, rect.Width, thickness), border);
        sb.Draw(pix, new Rectangle(rect.X, rect.Y, thickness, rect.Height), border);
        sb.Draw(pix, new Rectangle(rect.Right - thickness, rect.Y, thickness, rect.Height), border);
    }

    public void Draw(SpriteBatch sb, ExoChakramWheelSlot[] descriptors, Color darkBg, Color accentCol, Color whiteCol)
    {
        if (!IsOpen || descriptors == null || descriptors.Length == 0)
            return;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Texture2D pix = TextureAssets.MagicPixel.Value;
        int cnt = Math.Min(descriptors.Length, SlotOffsets.Length);

        const float cardW = 198f;
        const float cardH = 54f;

        // Линия наведения от центра к выбранной карточке
        if (_hoveredSlot >= 0 && _hoveredSlot < cnt)
        {
            Vector2 tgt = _centerScreen + SlotOffsets[_hoveredSlot];
            Vector2 d = tgt - _centerScreen;
            float len = d.Length();
            if (len > 8f)
                sb.Draw(pix, _centerScreen, new Rectangle(0, 0, 1, 1), descriptors[_hoveredSlot].AccentColor * 0.65f, d.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len, 2.2f), SpriteEffects.None, 0f);
        }

        // Центральный тактический маркер колеса
        Rectangle centerBox = new((int)(_centerScreen.X - 10f), (int)(_centerScreen.Y - 10f), 20, 20);
        DrawBorderedRect(sb, centerBox, darkBg * 0.90f, (_hoveredSlot >= 0 ? accentCol : whiteCol) * 0.92f, 2);

        for (int i = 0; i < cnt; i++)
        {
            ref readonly ExoChakramWheelSlot d = ref descriptors[i];
            bool hovered = (i == _hoveredSlot);
            bool ready = d.CooldownTicks <= 0 && d.CanAfford;

            Vector2 cardCenter = _centerScreen + SlotOffsets[i];
            // Держим карточки в пределах экрана
            cardCenter.X = Math.Clamp(cardCenter.X, cardW * 0.5f + 12f, Main.screenWidth - cardW * 0.5f - 12f);
            cardCenter.Y = Math.Clamp(cardCenter.Y, cardH * 0.5f + 12f, Main.screenHeight - cardH * 0.5f - 12f);

            Rectangle rect = new((int)(cardCenter.X - cardW * 0.5f), (int)(cardCenter.Y - cardH * 0.5f), (int)cardW, (int)cardH);
            Color borderCol = hovered ? whiteCol : (ready ? d.AccentColor : d.AccentColor * 0.42f);
            Color fillCol = hovered ? Color.Lerp(darkBg, d.AccentColor, 0.24f) * 0.96f : darkBg * 0.90f;
            DrawBorderedRect(sb, rect, fillCol, borderCol, hovered ? 2 : 1);

            // Полоса перезарядки внизу карточки
            if (d.CooldownTicks > 0 && d.MaxCooldownTicks > 0)
            {
                float prog = 1f - Math.Clamp(d.CooldownTicks / (float)d.MaxCooldownTicks, 0f, 1f);
                int barW = (int)MathF.Round((rect.Width - 6) * prog);
                if (barW > 0)
                    sb.Draw(pix, new Rectangle(rect.X + 3, rect.Bottom - 5, barW, 2), d.AccentColor * 0.85f);
            }

            string kLbl = WeaponSkillKeybindSystem.GetSlotKeyLabel(i);
            string title = $"[{kLbl}] {d.Title}";
            string sub = d.CooldownTicks > 0
                ? $"CD {d.CooldownTicks / 60f:0.0}s • {d.Subtitle}"
                : (d.ManaCost > 0 ? $"{d.Subtitle} • {d.ManaCost} MP" : d.Subtitle);

            Vector2 tSize = font.MeasureString(title);
            float tScale = Math.Min(0.68f, (cardW - 14f) / MathF.Max(1f, tSize.X));
            Vector2 tPos = new(cardCenter.X, cardCenter.Y - 11f);
            sb.DrawString(font, title, tPos + new Vector2(1f, 1f), Color.Black, 0f, tSize * 0.5f, tScale, SpriteEffects.None, 0f);
            sb.DrawString(font, title, tPos, hovered ? whiteCol : (ready ? d.AccentColor : Color.Gray), 0f, tSize * 0.5f, tScale, SpriteEffects.None, 0f);

            Vector2 sSize = font.MeasureString(sub);
            float sScale = Math.Min(0.56f, (cardW - 14f) / MathF.Max(1f, sSize.X));
            Vector2 sPos = new(cardCenter.X, cardCenter.Y + 11f);
            sb.DrawString(font, sub, sPos + new Vector2(1f, 1f), Color.Black, 0f, sSize * 0.5f, sScale, SpriteEffects.None, 0f);
            sb.DrawString(font, sub, sPos, ready ? whiteCol * 0.92f : new Color(175, 190, 195), 0f, sSize * 0.5f, sScale, SpriteEffects.None, 0f);
        }
    }
}

public sealed class PrismHaloChakramPlayer : ModPlayer
{
    public const int SkillChakramDeployOrWarp = 0;
    public const int SkillExoRecall = 1;
    public const int SkillHoloLaser = 2;
    public const int SkillPrismArray = 3;
    public const int SkillHoloAnchor = 4;

    // 5 слотов: Призма (15с), XS-Twin Escort (28с), Holo-Laser (20с), Prism Array (18с), Holo-Anchor (25с после возврата)!
    public static readonly int[] SkillCooldownTicks = new int[] { 15 * 60, 28 * 60, 20 * 60, 18 * 60, 25 * 60 };
    public static readonly int[] SkillManaCosts = new int[] { 55, 100, 110, 150, 90 };

    public const int MaxDeployedChakrams = 3;
    public const int SingleChakramCooldownTicks = 15 * 60;
    public const int WarpTeleportCooldownTicks = 2 * 60;
    public const float MaxPrismSpreadPx = 1000f;
    public const int XsTwinDurationTicks = 576; // 9.6 сек орбитальной атаки XS-01 Artemis & XS-03 Apollo!
    public const int EmergencyWarpArmHoldTicks = 210;
    public const int EmergencyWarpBuffDurationTicks = 12 * 60;

    // Пассивка 1 (Orbital Strike после >8с использования) + Навык 5 (Holo-Anchor 8с, 0.2с i-frames, 60px check) + Пассивка 2 (Mini-Apollo 30с КД с взятия в руки!)
    public const int OrbitalStrikeChargeTicks = 8 * 60;   // 8.0 сек использования чакрама
    public const int HoloAnchorDurationTicks = 8 * 60;    // 8.0 сек жизни голограммы возврата
    public const int HoloAnchorReturnInvulnTicks = 12;    // 0.20 сек (12 тиков) неуязвимости после возврата!
    public const float HoloAnchorDangerRadiusPx = 60f;    // Проверка вражеских снарядов в 60px!
    public const int ApolloDroneCooldownTicks = 30 * 60;  // 30 сек КД с момента взятия оружия в руки!

    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ExoCyan = new(52, 255, 178);
    private static readonly Color ExoGold = new(206, 255, 76);
    private static readonly Color PrismWhite = new(228, 255, 238);

    public readonly ExoChakramSkillWheel SkillWheel = new();

    private WeaponSwapCooldownTracker _swapCdTracker;
    private readonly int[] _chakramChargeCds = new int[MaxDeployedChakrams];
    private int _warpTeleportCdTicks;
    private int _repositionDebounceTicks;
    private readonly int[] _otherSkillCds = new int[5];

    // Пассивка 1: Sat-Link Orbital Strike (>8с активного использования чакрама)
    private int _orbitalUsageTicks;
    private int _orbitalActiveGraceTicks;

    // Пассивка 2: Мини-дрон XS-03m Apollo (КД 30с стартует при взятии в руки; <50% HP -> лечение до 220 HP за 10с)
    private bool _wasHoldingChakram;
    private int _apolloDroneCdTicks = ApolloDroneCooldownTicks;

    // Отслеживание удержания хоткея / мыши для Prism Array и Holo-Laser
    private KeyboardState _prevKeyState;
    private Keys _trackedChannelKey = Keys.None;
    private bool _trackedChannelMiddleMouse;
    private int _trackedChannelSlot = -1;
    private bool _launchedFromWheel;

    // Окно дэша для запуска стоящего чакрама в ближайшую цель
    private int _dashActiveWindowTicks;
    private int _prevDashDelay;
    private float _prevSpeed;

    // Prism Array Emergency Tech-Warp (>3.5с удержания -> ТП >=700px от босса при уроне)
    private int _emergencyWarpTicksLeft;

    // 3D-орбита компактного чакрама вокруг оси игрока + свободный полёт во время ЛКМ
    private float _orbitAngle;
    private float _spinAngle;
    private int _activePoseTicks;
    private Vector2 _activeChakramWorld;
    private float _activeSpinRot;
    private bool _activeBehindPlayer;
    public float ChakramScale { get; private set; } = 0.19f;

    // Активные состояния каналов / форм
    private int _warpFormTicks;
    private Vector2 _warpFormDir = Vector2.UnitX;
    private int _prismArrayTicks;
    private int _holoLaserTicks;

    // Защитные окна
    private int _fullImmuneTicks;
    private int _contactImmuneTicks;

    // Плавные переходы комбо
    public float LastComboExitAngle { get; private set; }
    public int LastComboExitTicks { get; private set; }

    public struct ChakramAfterimage
    {
        public bool Active;
        public Vector2 CenterWorld;
        public float Rot;
        public float Scale;
        public int Age;
        public int MaxAge;
    }

    public const int AfterimageCap = 14;
    public readonly ChakramAfterimage[] Afterimages = new ChakramAfterimage[AfterimageCap];
    private int _afterimageCur;
    private int _shadowTicks;

    public int BladeHitFlashTicks { get; private set; }
    public float BladeHitFlashPower { get; private set; }
    private int _bladeRaysTicks;
    private float _bladeRaysPower;

    public bool HasActivePose => _activePoseTicks > 0;
    public bool IsWarpDashForm => _warpFormTicks > 0;
    public bool IsPrismArrayChanneling => _prismArrayTicks > 0;
    public bool IsHoloLaserChanneling => _holoLaserTicks > 0;
    public bool IsXsTwinEscortActive => Player.ownedProjectileCounts[ModContent.ProjectileType<ExoTwinCombatDrone>()] > 0;
    public int XsTwinTimeLeftTicks
    {
        get
        {
            int t = ModContent.ProjectileType<ExoTwinCombatDrone>();
            int best = 0;
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == Player.whoAmI && p.type == t && p.timeLeft > best)
                    best = p.timeLeft;
            }
            return best;
        }
    }
    public bool IsEmergencyWarpArmed => _emergencyWarpTicksLeft > 0;
    public int EmergencyWarpTicksLeft => _emergencyWarpTicksLeft;
    public bool IsOrbitBehindPlayer => HasActivePose ? _activeBehindPlayer : (MathF.Sin(_orbitAngle) < 0f);
    public int WarpTeleportCooldownLeft => _warpTeleportCdTicks;
    public float BladeHitFlash01 => Math.Clamp(BladeHitFlashTicks / 12f, 0f, 1f) * BladeHitFlashPower;
    public float BladeRaysBoost01 => Math.Clamp(_bladeRaysTicks / 12f, 0f, 1f) * _bladeRaysPower;

    public int ReadyChakramCharges
    {
        get
        {
            int c = 0;
            for (int i = 0; i < MaxDeployedChakrams; i++)
                if (_chakramChargeCds[i] <= 0) c++;
            return c;
        }
    }

    public int ShortestChakramChargeCd
    {
        get
        {
            int best = int.MaxValue;
            for (int i = 0; i < MaxDeployedChakrams; i++)
                if (_chakramChargeCds[i] > 0 && _chakramChargeCds[i] < best) best = _chakramChargeCds[i];
            return best == int.MaxValue ? 0 : best;
        }
    }

    public int DeployedChakramCount
    {
        get
        {
            int t = ModContent.ProjectileType<ExoDeployedChakram>();
            int cnt = 0;
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (p.active && p.owner == Player.whoAmI && p.type == t)
                    cnt++;
            }
            return cnt;
        }
    }

    public bool AllThreeChakramsDeployed => DeployedChakramCount >= MaxDeployedChakrams;
    public int OrbitalUsageTicks => _orbitalUsageTicks;
    public float OrbitalCharge01 => Math.Clamp(_orbitalUsageTicks / (float)OrbitalStrikeChargeTicks, 0f, 1f);
    public int ApolloDroneCooldownLeft => _apolloDroneCdTicks;
    public bool IsApolloDroneActive => Player.ownedProjectileCounts[ModContent.ProjectileType<ExoMiniApolloDrone>()] > 0;

    public int FindActiveHoloAnchorIdx()
    {
        int t = ModContent.ProjectileType<ExoHoloAnchorBeacon>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == t)
                return i;
        }
        return -1;
    }

    public bool HasActiveHoloAnchor => FindActiveHoloAnchorIdx() >= 0;

    public int HoloAnchorTimeLeftTicks
    {
        get
        {
            int idx = FindActiveHoloAnchorIdx();
            return idx >= 0 ? Main.projectile[idx].timeLeft : 0;
        }
    }

    public void NotifyChakramUsed(int graceTicks = 120)
    {
        _orbitalActiveGraceTicks = Math.Max(_orbitalActiveGraceTicks, graceTicks);
    }

    public int GetSkillCooldown(int slot)
    {
        if (slot == SkillChakramDeployOrWarp)
            return (ReadyChakramCharges > 0 || DeployedChakramCount > 0) ? 0 : ShortestChakramChargeCd;
        if (slot == SkillHoloAnchor && HasActiveHoloAnchor)
            return 0; // Повторное нажатие для мгновенного возврата всегда доступно!
        return (slot >= 0 && slot < 5) ? _otherSkillCds[slot] : 0;
    }

    public void RecordComboExitAngle(float worldAngle)
    {
        LastComboExitAngle = worldAngle;
        LastComboExitTicks = 30;
    }

    public void KeepCombatProtection(int fullImmuneTicks = 0, int contactImmuneTicks = 0)
    {
        _contactImmuneTicks = Math.Max(_contactImmuneTicks, contactImmuneTicks);
        if (fullImmuneTicks > 0)
        {
            _fullImmuneTicks = Math.Max(_fullImmuneTicks, fullImmuneTicks);
            Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, fullImmuneTicks));
        }
    }

    public void KeepTechAfterimages(int ticks = 6) =>
        _shadowTicks = Math.Max(_shadowTicks, ticks);

    public void KeepWarpDashForm(Vector2 moveDir, int ticks = 3)
    {
        _warpFormTicks = Math.Max(_warpFormTicks, ticks);
        if (moveDir.LengthSquared() > 0.04f)
            _warpFormDir = Vector2.Normalize(moveDir);
        ExoChakramAfterglowSystem.RecordDashNode(Player.MountedCenter, _warpFormDir);
    }

    public void KeepPrismArrayChannel(int ticks = 3) => _prismArrayTicks = Math.Max(_prismArrayTicks, ticks);
    public void KeepHoloLaserChannel(int ticks = 3) => _holoLaserTicks = Math.Max(_holoLaserTicks, ticks);

    public void ArmEmergencyWarpProtocol()
    {
        bool firstTime = _emergencyWarpTicksLeft <= 0;
        _emergencyWarpTicksLeft = EmergencyWarpBuffDurationTicks;
        if (firstTime && !Main.dedServ)
        {
            ExoChakramAfterglowSystem.EmitSciGridBurst(Player.MountedCenter, 100f, 300f, alertGold01: 1.0f, maxAge: 26);
            ExoChakramAfterglowSystem.EmitWarpGlitchBurst(Player.MountedCenter, 240f, 0f, 16);
            SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.48f, Volume = 0.98f }, Player.MountedCenter);
            if (Player.whoAmI == Main.myPlayer)
            {
                CombatText.NewText(Player.Hitbox, ExoGold, "✦ EMERGENCY TECH-WARP ARMED (>=700px FROM BOSS!) ✦", dramatic: true);
                WeaponScreenEffectSystem.TriggerFisheye(Player, Player.MountedCenter, -0.26f, 0.88f, 0.14f, Player.HeldItem, 0.88f);
            }
        }
    }

    public bool IsChannelInputHeld(int slot)
    {
        if (Player.whoAmI != Main.myPlayer)
            return false;

        if (_trackedChannelSlot == slot)
        {
            if (_trackedChannelKey != Keys.None && Main.keyState.IsKeyDown(_trackedChannelKey))
                return true;
            if (_trackedChannelMiddleMouse && Main.mouseMiddle)
                return true;
        }

        if (Main.mouseLeft && !Player.mouseInterface)
            return true;
        if (_launchedFromWheel && Main.mouseRight && !Player.mouseInterface)
            return true;

        return false;
    }

    private static bool IsMovementKey(Keys k) =>
        k == Keys.W || k == Keys.A || k == Keys.S || k == Keys.D
        || k == Keys.Space || k == Keys.LeftShift || k == Keys.RightShift
        || k == Keys.Up || k == Keys.Down || k == Keys.Left || k == Keys.Right;

    private void CaptureChannelKeyForSlot(int slot, bool fromWheel)
    {
        _trackedChannelSlot = slot;
        _launchedFromWheel = fromWheel;
        _trackedChannelKey = Keys.None;
        _trackedChannelMiddleMouse = false;

        if (fromWheel)
            return;

        if (Main.mouseMiddle)
        {
            _trackedChannelMiddleMouse = true;
            return;
        }

        Keys[] pressed = Main.keyState.GetPressedKeys();
        for (int i = 0; i < pressed.Length; i++)
        {
            Keys k = pressed[i];
            if (IsMovementKey(k)) continue;
            if (!_prevKeyState.IsKeyDown(k))
            {
                _trackedChannelKey = k;
                return;
            }
        }
        for (int i = 0; i < pressed.Length; i++)
        {
            if (!IsMovementKey(pressed[i]))
            {
                _trackedChannelKey = pressed[i];
                return;
            }
        }
    }

    public void ReportBladeRaysBoost(float power01 = 0.85f, int ticks = 10)
    {
        _bladeRaysTicks = Math.Max(_bladeRaysTicks, ticks);
        _bladeRaysPower = MathF.Max(_bladeRaysPower, Math.Clamp(power01, 0.25f, 1.15f));
    }

    public void TriggerBladeHitFlash(float power01 = 0.72f)
    {
        BladeHitFlashTicks = Math.Max(BladeHitFlashTicks, power01 >= 0.85f ? 14 : 10);
        BladeHitFlashPower = MathF.Max(BladeHitFlashPower, Math.Clamp(power01, 0.35f, 1.15f));
    }

    public void ReportFlyingChakramPose(Vector2 worldCenter, float spinRot, float scale = 0.21f, bool behindPlayer = false)
    {
        _activePoseTicks = 2;
        _activeChakramWorld = worldCenter;
        _activeSpinRot = spinRot;
        ChakramScale = scale;
        _activeBehindPlayer = behindPlayer;
    }

    public void GetCurrentChakramPose(out Vector2 centerWorld, out float drawRot, out float scale)
    {
        if (HasActivePose)
        {
            centerWorld = _activeChakramWorld;
            drawRot = _activeSpinRot;
            scale = ChakramScale;
            return;
        }

        float depthZ = MathF.Sin(_orbitAngle);
        float ox = MathF.Cos(_orbitAngle) * 38f;
        float oy = depthZ * 13f - 2f + MathF.Sin(_orbitAngle * 2f) * 2.5f;
        centerWorld = Player.MountedCenter + new Vector2(ox, oy);
        drawRot = _spinAngle;
        scale = 0.19f * (0.88f + 0.16f * depthZ);
    }

    public void RecordChakramAfterimage(Vector2 centerWorld, float rot, float scale, int maxAge = 9)
    {
        Afterimages[_afterimageCur] = new ChakramAfterimage
        {
            Active = true,
            CenterWorld = centerWorld,
            Rot = rot,
            Scale = scale,
            Age = 0,
            MaxAge = Math.Max(5, maxAge)
        };
        _afterimageCur = (_afterimageCur + 1) % AfterimageCap;
    }

    public bool TryFindDeployedChakramNear(Vector2 worldPoint, out int projIdx, out Vector2 chakramPos, float maxDistPx = 120f)
    {
        projIdx = -1;
        chakramPos = Vector2.Zero;
        int t = ModContent.ProjectileType<ExoDeployedChakram>();
        float bestSq = maxDistPx * maxDistPx;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Player.whoAmI || p.type != t)
                continue;
            float dSq = Vector2.DistanceSquared(worldPoint, p.Center);
            if (dSq < bestSq)
            {
                bestSq = dSq;
                projIdx = i;
                chakramPos = p.Center;
            }
        }
        return projIdx >= 0;
    }

    private int FindOldestDeployedChakramIdx()
    {
        int t = ModContent.ProjectileType<ExoDeployedChakram>();
        int oldestIdx = -1;
        ulong earliestOrder = ulong.MaxValue;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Player.whoAmI || p.type != t)
                continue;
            if (p.ModProjectile is ExoDeployedChakram dep && dep.LastOrderTick < earliestOrder)
            {
                earliestOrder = dep.LastOrderTick;
                oldestIdx = i;
            }
        }
        return oldestIdx;
    }

    /// <summary>
    /// Гарантирует, что новая или переставленная призма находится не дальше `1000px` от КАЖДОЙ другой активной призмы!
    /// Использует итеративную проекцию на пересечение окружностей радиуса `1000px`.
    /// </summary>
    private Vector2 ClampDropPositionWithinPrisms(Vector2 rawPos, int excludeProjIdx)
    {
        int t = ModContent.ProjectileType<ExoDeployedChakram>();
        Span<Vector2> others = stackalloc Vector2[MaxDeployedChakrams];
        int cnt = 0;
        for (int i = 0; i < Main.maxProjectiles && cnt < MaxDeployedChakrams; i++)
        {
            if (i == excludeProjIdx) continue;
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Player.whoAmI || p.type != t) continue;
            Vector2 anchor = p.ModProjectile is ExoDeployedChakram dep ? dep.TargetAnchorPos : p.Center;
            others[cnt++] = anchor;
        }
        if (cnt == 0)
            return rawPos;

        const float maxR = MaxPrismSpreadPx - 2f;
        const float maxRSq = maxR * maxR;
        Vector2 pos = rawPos;
        for (int iter = 0; iter < 6; iter++)
        {
            bool moved = false;
            for (int k = 0; k < cnt; k++)
            {
                Vector2 diff = pos - others[k];
                float dSq = diff.LengthSquared();
                if (dSq > maxRSq)
                {
                    pos = others[k] + (diff / MathF.Sqrt(dSq)) * maxR;
                    moved = true;
                }
            }
            if (!moved)
                break;
        }
        return pos;
    }

    private bool ConsumeOneChakramCharge()
    {
        for (int i = 0; i < MaxDeployedChakrams; i++)
        {
            if (_chakramChargeCds[i] <= 0)
            {
                _chakramChargeCds[i] = SingleChakramCooldownTicks; // 22с КД (+10с!)
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Если игрок делает рывок на стоящий чакрам (курсором на чакраме при старте рывка или пролётом через чакрам):
    /// чакрам ИСЧЕЗАЕТ и выстреливает в ближайшую цель с `010101101` бинарным трейлом!
    /// </summary>
    private bool TryLaunchChakramOnDash(bool checkCursorHover)
    {
        if (Player.whoAmI != Main.myPlayer)
            return false;

        int foundIdx = -1;
        if (checkCursorHover && TryFindDeployedChakramNear(Main.MouseWorld, out int hoverIdx, out _, maxDistPx: 145f))
            foundIdx = hoverIdx;
        else if (TryFindDeployedChakramNear(Player.MountedCenter, out int bodyIdx, out _, maxDistPx: 96f))
            foundIdx = bodyIdx;

        if (foundIdx < 0)
            return false;

        Projectile depProj = Main.projectile[foundIdx];
        Vector2 launchOrigin = depProj.Center;
        depProj.Kill(); // Чакрам исчезает с позиции!

        // Ищем ближайшую цель (приоритет внутри оставшейся области призм, иначе ближайший враг/босс!)
        NPC? target = ExoPrismGeometry.FindTargetInsidePrismZone(Player.whoAmI, launchOrigin, out _)
            ?? ExoPrismGeometry.FindNearestEnemy(launchOrigin, 2200f)
            ?? CombatTargetingHelper.FindBossOrHighestHpTarget(launchOrigin, 2400f);

        Vector2 dir = target != null
            ? (target.Center - launchOrigin).SafeNormalize(Vector2.UnitX * Player.direction)
            : (Main.MouseWorld - launchOrigin).SafeNormalize(Vector2.UnitX * Player.direction);

        Item held = Player.HeldItem;
        int dmg = Player.GetWeaponDamage(held);
        float kb = Player.GetWeaponKnockback(held);

        Projectile.NewProjectile(
            Player.GetSource_ItemUse(held),
            launchOrigin,
            dir * 32.3f, // -15% скорость прожектайла!
            ModContent.ProjectileType<ExoDashLaunchedChakram>(),
            dmg,
            kb * 1.4f,
            Player.whoAmI,
            ai0: target != null ? target.whoAmI : -1,
            ai1: held.type
        );

        ExoChakramAfterglowSystem.EmitSciGridBurst(launchOrigin, 75f, 210f, alertGold01: 0.75f, maxAge: 18);
        ExoChakramAfterglowSystem.EmitWarpGlitchBurst(launchOrigin, 165f, dir.ToRotation(), 14);
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.38f, Volume = 0.94f }, launchOrigin);
            SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.46f, Volume = 0.90f }, launchOrigin);
            CombatText.NewText(depProj.Hitbox, SciGreen, "✦ CHAKRAM DASH-LAUNCH! ✦", dramatic: true);
        }
        return true;
    }

    private bool TryTriggerEmergencyWarp700()
    {
        if (!IsEmergencyWarpArmed)
            return false;

        _emergencyWarpTicksLeft = 0;
        Vector2 startPos = Player.MountedCenter;
        NPC? boss = CombatTargetingHelper.FindBossOrHighestHpTarget(startPos, 2800f);
        Vector2 threatCenter = boss != null ? boss.Center : startPos;
        Vector2 away = (startPos - threatCenter).SafeNormalize(new Vector2(-Player.direction, -0.45f));

        Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
            Player,
            startPos,
            minDist: 700f,
            maxDist: 1080f,
            preferredDir: away,
            avoidCenter: threatCenter,
            minDistFromAvoid: 700f,
            requireClearPath: true
        );
        if (boss != null && Vector2.Distance(safeSpot, boss.Center) < 700f)
        {
            Vector2 pushed = boss.Center + (safeSpot - boss.Center).SafeNormalize(away) * 740f;
            safeSpot = ProjectileWeavePathfinder.HasUnobstructedRoute(Player, startPos, pushed)
                ? pushed
                : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(Player, startPos, pushed);
        }

        ProjectileWeavePathfinder.TrySafeBlinkTo(Player, safeSpot, out Vector2 landed);
        KeepCombatProtection(fullImmuneTicks: 30, contactImmuneTicks: 30);
        KeepTechAfterimages(18);
        ExoChakramAfterglowSystem.EmitWarpCorridor(startPos, landed, widthPx: 22f, isEmergencyGold: true, maxAge: 28);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.28f, Volume = 1.0f }, landed);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.32f, Volume = 0.98f }, landed);
            EffectDrawing.SpawnExoBurst(startPos, 18, 5f, 18f);
            EffectDrawing.SpawnExoBurst(landed, 22, 6f, 22f);
            if (Player.whoAmI == Main.myPlayer)
            {
                CombatText.NewText(Player.Hitbox, ExoGold, "✦ EMERGENCY TECH-WARP (>=700px SAFE!) ✦", dramatic: true);
                WeaponScreenEffectSystem.TriggerFisheye(Player, landed, -0.32f, 0.88f, 0.14f, Player.HeldItem, 0.92f);
            }
        }

        return true;
    }

    public static bool HasHostileProjectileWithin(Vector2 posWorld, float radiusPx)
    {
        float rSq = radiusPx * radiusPx;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || !p.hostile || p.damage <= 0)
                continue;
            Vector2 near = Vector2.Clamp(posWorld, p.Hitbox.TopLeft(), p.Hitbox.BottomRight());
            if (Vector2.DistanceSquared(near, posWorld) <= rSq)
                return true;
        }
        return false;
    }

    private Vector2 FindSafeAnchorReturnPosition(Vector2 anchorWorld)
    {
        bool centerBlocked = Collision.SolidCollision(anchorWorld - Player.Size * 0.5f, Player.width, Player.height);
        if (!centerBlocked && !HasHostileProjectileWithin(anchorWorld, HoloAnchorDangerRadiusPx))
            return anchorWorld;

        // Если в радиусе 60px от голограммы есть вражеские снаряды (или стена) -> ищем ближайшую чистую безопасную точку!
        float[] rings = new float[] { 72f, 104f, 138f, 176f, 218f, 264f };
        for (int rIdx = 0; rIdx < rings.Length; rIdx++)
        {
            float rad = rings[rIdx];
            for (int aIdx = 0; aIdx < 16; aIdx++)
            {
                float ang = aIdx * (MathHelper.TwoPi / 16f);
                Vector2 cand = anchorWorld + ang.ToRotationVector2() * rad;
                if (Collision.SolidCollision(cand - Player.Size * 0.5f, Player.width, Player.height))
                    continue;
                if (HasHostileProjectileWithin(cand, HoloAnchorDangerRadiusPx + 6f))
                    continue;
                return cand;
            }
        }

        // Последний фоллбек: SafeCombatPositionFinder
        return SafeCombatPositionFinder.FindNearestSafeEscapePoint(
            Player, anchorWorld,
            minDist: 70f, maxDist: 280f,
            preferredDir: -Vector2.UnitY,
            avoidCenter: anchorWorld, minDistFromAvoid: 64f,
            requireClearPath: false
        );
    }

    /// <summary>
    /// Возвращает игрока к голограмме (или в ближайшую безопасную точку, если в 60px есть вражеские снаряды),
    /// даёт `0.2с` (12 тиков) полной неуязвимости, уничтожает голограмму и запускает КД `25с`!
    /// При смертельном уроне (`isLethalSave = true`) срабатывает автоматически СТРОГО БЕЗ ХИЛА!
    /// </summary>
    public bool TryExecuteHoloAnchorReturn(bool isLethalSave)
    {
        int ancIdx = FindActiveHoloAnchorIdx();
        if (ancIdx < 0)
            return false;

        Projectile ancProj = Main.projectile[ancIdx];
        Vector2 startPos = Player.MountedCenter;
        Vector2 anchorPos = ancProj.Center;

        // Помечаем маяк, чтобы его OnKill не пытался повторно вызвать возврат
        if (ancProj.ModProjectile is ExoHoloAnchorBeacon beacon)
            beacon.MarkConsumed();
        ancProj.Kill();

        Vector2 safeDest = FindSafeAnchorReturnPosition(anchorPos);
        ProjectileWeavePathfinder.TrySafeBlinkTo(Player, safeDest, out Vector2 landed);

        // Ровно 0.20 сек (12 тиков) неуязвимости после возврата!
        KeepCombatProtection(fullImmuneTicks: HoloAnchorReturnInvulnTicks, contactImmuneTicks: HoloAnchorReturnInvulnTicks);
        KeepTechAfterimages(14);
        _otherSkillCds[SkillHoloAnchor] = SkillCooldownTicks[SkillHoloAnchor]; // 25с КД после возврата

        ExoChakramAfterglowSystem.EmitWarpCorridor(startPos, landed, widthPx: 20f, isEmergencyGold: isLethalSave, maxAge: 24);
        ExoChakramAfterglowSystem.EmitWarpGlitchBurst(landed, 220f, 0f, 15);
        ExoChakramAfterglowSystem.EmitSciGridBurst(landed, 90f, 270f, alertGold01: isLethalSave ? 0.95f : 0.25f, maxAge: 22);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = isLethalSave ? 0.18f : 0.42f, Volume = 1.0f }, landed);
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.28f, Volume = 0.94f }, landed);
            EffectDrawing.SpawnExoBurst(startPos, 14, 5f, 16f);
            EffectDrawing.SpawnExoBurst(landed, 20, 6f, 20f);
            if (Player.whoAmI == Main.myPlayer)
            {
                string msg = isLethalSave
                    ? "✦ HOLO-ANCHOR LETHAL OVERRIDE! (NO HEAL • 0.2s INVULN) ✦"
                    : "✦ HOLO-ANCHOR RECALL! (0.2s INVULN) ✦";
                CombatText.NewText(Player.Hitbox, isLethalSave ? ExoGold : SciGreen, msg, dramatic: true);
                WeaponScreenEffectSystem.TriggerFisheye(Player, landed, -0.26f, 0.88f, 0.12f, Player.HeldItem, 0.88f);
            }
        }
        return true;
    }

    private bool TryTriggerPassiveOrbitalStrike()
    {
        if (Player.whoAmI != Main.myPlayer)
            return false;

        Item held = Player.HeldItem;
        if (held.type != ModContent.ItemType<PrismHaloChakram>())
            return false;

        // СТРОГО ТОЛЬКО В ОБЛАСТИ МЕЖДУ 3 ПРИЗМАМИ! Никогда не бьёт в пустоту, курсор или сам чакрам!
        NPC? insideTgt = ExoPrismGeometry.FindTargetInsidePrismZone(Player.whoAmI, Player.MountedCenter, out int pCnt);
        if (pCnt < 3 || insideTgt == null)
            return false;

        Vector2 strikePos = insideTgt.Center;
        int dmg = Player.GetWeaponDamage(held);
        float kb = Player.GetWeaponKnockback(held);

        Projectile.NewProjectile(
            Player.GetSource_ItemUse(held),
            strikePos,
            Vector2.Zero,
            ModContent.ProjectileType<ExoOrbitalStrikeDirector>(),
            dmg,
            kb * 1.8f,
            Player.whoAmI,
            ai0: insideTgt.whoAmI,
            ai1: 1f, // Всегда в красной зоне 3 призм!
            ai2: held.type
        );

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item122 with { Pitch = -0.10f, Volume = 1.0f }, strikePos);
            CombatText.NewText(Player.Hitbox, new Color(255, 62, 86), "✦ SAT-LINK ORBITAL STRIKE — 3-PRISM LOCK! ✦", dramatic: true);
        }
        return true;
    }

    public bool TryCastSkill(int slot, bool fromWheel = false)
    {
        if (slot < 0 || slot >= 5 || Player.whoAmI != Main.myPlayer)
            return false;

        NotifyChakramUsed(120);

        Item held = Player.HeldItem;
        int dmg = Player.GetWeaponDamage(held);
        float kb = Player.GetWeaponKnockback(held);
        IEntitySource src = Player.GetSource_ItemUse(held);
        Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);

        if (slot == SkillChakramDeployOrWarp)
        {
            // 1) Повторное нажатие на стоящий чакрам -> телепорт (0.25с неуязвимость -> удар в курсор через 0.25с!)
            if (TryFindDeployedChakramNear(Main.MouseWorld, out int targetProjIdx, out _, maxDistPx: 120f))
            {
                if (_warpTeleportCdTicks > 0)
                {
                    if (!Main.dedServ)
                        CombatText.NewText(Player.Hitbox, ExoCyan, $"Warp CD {_warpTeleportCdTicks / 60f:0.0}s");
                    return false;
                }

                if (Player.ownedProjectileCounts[ModContent.ProjectileType<ExoChakramWarpCleaveHoldout>()] > 0
                    || Player.ownedProjectileCounts[ModContent.ProjectileType<ExoPrismArrayHoldout>()] > 0
                    || Player.ownedProjectileCounts[ModContent.ProjectileType<ExoHoloLaserHoldout>()] > 0)
                    return false;

                if (!Player.CheckMana(45, pay: true))
                    return false;

                KillActiveComboHoldouts();
                _warpTeleportCdTicks = WarpTeleportCooldownTicks;
                Player.manaRegenDelay = (int)Player.maxRegenDelay;

                Projectile.NewProjectile(
                    src, Player.MountedCenter, aim,
                    ModContent.ProjectileType<ExoChakramWarpCleaveHoldout>(),
                    dmg, kb * 1.7f, Player.whoAmI,
                    ai0: ExoChakramWarpCleaveHoldout.ModeWarpCleave,
                    ai1: held.type,
                    ai2: targetProjIdx
                );
                return true;
            }

            Vector2 dropPos = Main.MouseWorld;
            Vector2 dToCursor = dropPos - Player.MountedCenter;
            if (dToCursor.Length() > 1150f)
                dropPos = Player.MountedCenter + Vector2.Normalize(dToCursor) * 1150f;

            // 2) ПЕРЕСТАНОВКА САМОГО ДАВНЕГО ЧАКРАМА, если все заряды в КД (или уже стоит 3/3) — продлевает на +1.35с, макс. 1000px между призмами!
            int depCount = DeployedChakramCount;
            if (ReadyChakramCharges <= 0 || depCount >= MaxDeployedChakrams)
            {
                if (_repositionDebounceTicks > 0)
                    return false;

                int oldestIdx = FindOldestDeployedChakramIdx();
                if (oldestIdx >= 0 && Main.projectile[oldestIdx].ModProjectile is ExoDeployedChakram oldestChakram)
                {
                    _repositionDebounceTicks = 6;
                    Vector2 clampedPos = ClampDropPositionWithinPrisms(dropPos, excludeProjIdx: oldestIdx);
                    oldestChakram.RepositionTo(clampedPos);
                    ReportBladeRaysBoost(0.85f, 10);
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.50f, Volume = 0.86f }, Player.MountedCenter);
                    return true;
                }

                if (!Main.dedServ)
                    CombatText.NewText(Player.Hitbox, ExoCyan, $"Chakram CD {ShortestChakramChargeCd / 60f:0.0}s");
                return false;
            }

            // 3) Обычная установка нового чакрама (3 заряда по 15с, КД между бросками = 0с, макс. 1000px между призмами!)
            int mana1 = SkillManaCosts[SkillChakramDeployOrWarp];
            if (!Player.CheckMana(mana1, pay: true))
            {
                if (!Main.dedServ)
                    CombatText.NewText(Player.Hitbox, ExoCyan, $"Need {mana1} Mana!");
                return false;
            }

            ConsumeOneChakramCharge();
            Player.manaRegenDelay = (int)Player.maxRegenDelay;

            Vector2 finalDrop = ClampDropPositionWithinPrisms(dropPos, excludeProjIdx: -1);
            Vector2 throwDir = (finalDrop - Player.MountedCenter).SafeNormalize(aim);
            Projectile.NewProjectile(
                src, Player.MountedCenter + throwDir * 24f, throwDir * 37.4f,
                ModContent.ProjectileType<ExoDeployedChakram>(),
                dmg, kb, Player.whoAmI,
                ai0: finalDrop.X, ai1: finalDrop.Y, ai2: held.type
            );

            ReportBladeRaysBoost(0.95f, 12);
            ExoChakramAfterglowSystem.EmitTechWave(Player.MountedCenter + aim * 20f, aim, 3.6f, 14f, 96f, isGold: false, maxAge: 14);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.44f, Volume = 0.88f }, Player.MountedCenter);
            return true;
        }

        // НАВЫК 5 (Holo-Anchor): если голограмма уже стоит -> мгновенный возврат без затрат маны!
        if (slot == SkillHoloAnchor && HasActiveHoloAnchor)
            return TryExecuteHoloAnchorReturn(isLethalSave: false);

        if (_otherSkillCds[slot] > 0)
            return false;

        if ((slot == SkillHoloLaser || slot == SkillPrismArray)
            && (Player.ownedProjectileCounts[ModContent.ProjectileType<ExoChakramWarpCleaveHoldout>()] > 0
                || Player.ownedProjectileCounts[ModContent.ProjectileType<ExoPrismArrayHoldout>()] > 0
                || Player.ownedProjectileCounts[ModContent.ProjectileType<ExoHoloLaserHoldout>()] > 0))
            return false;

        int manaCost = SkillManaCosts[slot];
        if (!Player.CheckMana(manaCost, pay: true))
        {
            if (!Main.dedServ)
                CombatText.NewText(Player.Hitbox, ExoCyan, $"Need {manaCost} Mana!");
            return false;
        }

        _otherSkillCds[slot] = SkillCooldownTicks[slot];
        Player.manaRegenDelay = (int)Player.maxRegenDelay;

        switch (slot)
        {
            case SkillExoRecall:
                {
                    // Убираем прошлых XS-дронов, если вдруг ещё живы
                    int twinT = ModContent.ProjectileType<ExoTwinCombatDrone>();
                    for (int i = 0; i < Main.maxProjectiles; i++)
                    {
                        Projectile p = Main.projectile[i];
                        if (p.active && p.owner == Player.whoAmI && p.type == twinT)
                            p.Kill();
                    }

                    NPC? focus = ExoPrismGeometry.FindTargetInsidePrismZone(Player.whoAmI, Player.MountedCenter, out _)
                        ?? CombatTargetingHelper.FindBossOrHighestHpTarget(Player.MountedCenter, 2600f)
                        ?? ExoPrismGeometry.FindNearestEnemy(Player.MountedCenter, 2200f);

                    Vector2 anchor = focus != null ? focus.Center : Main.MouseWorld;
                    int tgtIdx = focus != null ? focus.whoAmI : -1;

                    // Призываем пару настоящих XS: Apollo (ai0=0) и Artemis (ai0=1) на противоположных сторонах орбиты!
                    for (int twinIdx = 0; twinIdx < 2; twinIdx++)
                    {
                        Vector2 spawnOff = (twinIdx == 0 ? new Vector2(-420f, -210f) : new Vector2(420f, -210f));
                        Projectile.NewProjectile(
                            src, anchor + spawnOff, Vector2.Zero,
                            twinT, dmg, kb * 1.4f, Player.whoAmI,
                            ai0: twinIdx,  // 0 = XS-03 Apollo, 1 = XS-01 Artemis
                            ai1: tgtIdx,
                            ai2: held.type
                        );
                    }

                    ReportBladeRaysBoost(1.18f, 24);
                    ExoChakramAfterglowSystem.EmitSciGridBurst(anchor, 95f, 340f, alertGold01: 0.55f, maxAge: 24);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.16f, Volume = 1.0f }, anchor);
                        CombatText.NewText(Player.Hitbox, SciGreen, "✦ EXO-RECALL: XS-01 ARTEMIS & XS-03 APOLLO ONLINE (9.6s)! ✦", dramatic: true);
                    }
                }
                break;

            case SkillHoloLaser:
                KillActiveComboHoldouts();
                CaptureChannelKeyForSlot(SkillHoloLaser, fromWheel);
                Projectile.NewProjectile(
                    src, Player.MountedCenter, aim,
                    ModContent.ProjectileType<ExoHoloLaserHoldout>(),
                    dmg, kb * 1.4f, Player.whoAmI,
                    ai0: held.type
                );
                break;

            case SkillPrismArray:
                KillActiveComboHoldouts();
                CaptureChannelKeyForSlot(SkillPrismArray, fromWheel);
                Projectile.NewProjectile(
                    src, Player.MountedCenter, aim,
                    ModContent.ProjectileType<ExoPrismArrayHoldout>(),
                    dmg, kb * 1.6f, Player.whoAmI,
                    ai0: held.type
                );
                break;

            case SkillHoloAnchor:
                // Не запускаем КД при установке — КД 25с запустится после возврата (чтобы можно было вернуть повторным нажатием)!
                _otherSkillCds[SkillHoloAnchor] = 0;
                Projectile.NewProjectile(
                    src, Player.MountedCenter, Vector2.Zero,
                    ModContent.ProjectileType<ExoHoloAnchorBeacon>(),
                    0, 0f, Player.whoAmI,
                    ai0: Player.direction,
                    ai1: held.type
                );
                ExoChakramAfterglowSystem.EmitSciGridBurst(Player.MountedCenter, 72f, 220f, alertGold01: 0.25f, maxAge: 20);
                ExoChakramAfterglowSystem.EmitWarpGlitchBurst(Player.MountedCenter, 175f, 0f, 14);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.34f, Volume = 0.94f }, Player.MountedCenter);
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.42f, Volume = 0.80f }, Player.MountedCenter);
                    CombatText.NewText(Player.Hitbox, SciGreen, "✦ HOLO-ANCHOR DEPLOYED (8.0s • RECAST TO RETURN) ✦", dramatic: true);
                }
                break;
        }

        return true;
    }

    private void KillActiveComboHoldouts()
    {
        int comboT = ModContent.ProjectileType<ExoChakramComboHoldout>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == comboT)
                p.Kill();
        }
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_fullImmuneTicks > 0 || _contactImmuneTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (_fullImmuneTicks > 0)
            return false;
        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (_fullImmuneTicks > 0)
            return true;

        if (IsEmergencyWarpArmed && TryTriggerEmergencyWarp700())
            return true;

        return base.FreeDodge(info);
    }

    public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genDust, ref PlayerDeathReason damageSource)
    {
        // Если стоит голограмма Holo-Anchor -> при смертельном уроне срабатывает АВТОМАТИЧЕСКИ, строго БЕЗ ХИЛА!
        if (HasActiveHoloAnchor && TryExecuteHoloAnchorReturn(isLethalSave: true))
        {
            if (Player.statLife < 1)
                Player.statLife = 1; // Только отменяем смерть, никакого восстановления HP!
            playSound = false;
            genDust = false;
            return false;
        }
        return base.PreKill(damage, hitDirection, pvp, ref playSound, ref genDust, ref damageSource);
    }

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (IsWarpDashForm)
        {
            foreach (PlayerDrawLayer layer in PlayerDrawLayerLoader.Layers)
                layer.Hide();
        }
    }

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        if (IsWarpDashForm)
        {
            r = 0f; g = 0f; b = 0f; a = 0f;
        }
    }

    public override void ResetEffects()
    {
        for (int i = 0; i < MaxDeployedChakrams; i++)
            if (_chakramChargeCds[i] > 0) _chakramChargeCds[i]--;

        if (_warpTeleportCdTicks > 0) _warpTeleportCdTicks--;
        if (_repositionDebounceTicks > 0) _repositionDebounceTicks--;

        for (int i = 0; i < 5; i++)
            if (_otherSkillCds[i] > 0) _otherSkillCds[i]--;

        if (_dashActiveWindowTicks > 0) _dashActiveWindowTicks--;

        if (_emergencyWarpTicksLeft > 0) _emergencyWarpTicksLeft--;

        if (_fullImmuneTicks > 0) _fullImmuneTicks--;
        if (_contactImmuneTicks > 0) _contactImmuneTicks--;
        if (_activePoseTicks > 0) _activePoseTicks--;
        if (_warpFormTicks > 0) _warpFormTicks--;
        if (_prismArrayTicks > 0) _prismArrayTicks--;
        if (_holoLaserTicks > 0) _holoLaserTicks--;
        if (_shadowTicks > 0) _shadowTicks--;
        if (LastComboExitTicks > 0) LastComboExitTicks--;
        if (BladeHitFlashTicks > 0)
        {
            BladeHitFlashTicks--;
            if (BladeHitFlashTicks == 0) BladeHitFlashPower = 0f;
        }
        if (_bladeRaysTicks > 0)
        {
            _bladeRaysTicks--;
            if (_bladeRaysTicks == 0) _bladeRaysPower = 0f;
        }

        for (int i = 0; i < AfterimageCap; i++)
        {
            if (!Afterimages[i].Active) continue;
            Afterimages[i].Age++;
            if (Afterimages[i].Age >= Afterimages[i].MaxAge)
                Afterimages[i].Active = false;
        }
    }

    public override void PostUpdateEquips()
    {
        if (Player.HeldItem.type != ModContent.ItemType<PrismHaloChakram>())
            return;


    }

    public override void PostUpdate()
    {
        if (_shadowTicks > 0 && !IsWarpDashForm)
        {
            Player.armorEffectDrawShadow = true;
            Player.armorEffectDrawShadowEOCShield = true;
        }

        int itemType = ModContent.ItemType<PrismHaloChakram>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;
        _swapCdTracker.Update(holding, _otherSkillCds, SkillCooldownTicks, _chakramChargeCds, SingleChakramCooldownTicks);
        if (!holding)
        {
            _wasHoldingChakram = false;
            _orbitalUsageTicks = 0;
            _orbitalActiveGraceTicks = 0;
            SkillWheel.Close();
            _prevKeyState = Main.keyState;
            _prevDashDelay = Player.dashDelay;
            _prevSpeed = Player.velocity.Length();
            return;
        }

        // Пассивка 2 (Мини-Apollo): КД 30с стартует С МОМЕНТА ВЗЯТИЯ ОРУЖИЯ В РУКИ!
        if (!_wasHoldingChakram)
        {
            _wasHoldingChakram = true;
            _apolloDroneCdTicks = ApolloDroneCooldownTicks;
        }
        else if (_apolloDroneCdTicks > 0)
        {
            _apolloDroneCdTicks--;
        }

        if (Player.whoAmI == Main.myPlayer
            && _apolloDroneCdTicks <= 0
            && Player.statLife > 0
            && Player.statLife < Player.statLifeMax2 * 0.5f
            && !IsApolloDroneActive)
        {
            _apolloDroneCdTicks = ApolloDroneCooldownTicks; // 30с КД
            // Появляется ровно в 500px от персонажа в крупном портале и подлетает к нему!
            Vector2 dirOut = Vector2.Normalize(new Vector2(-0.82f * Player.direction, -0.57f));
            Vector2 spawnPos = Player.MountedCenter + dirOut * 500f;
            Projectile.NewProjectile(
                Player.GetSource_ItemUse(Player.HeldItem),
                spawnPos,
                Vector2.Zero,
                ModContent.ProjectileType<ExoMiniApolloDrone>(),
                0, 0f, Player.whoAmI
            );
            ExoChakramAfterglowSystem.EmitWarpGlitchBurst(spawnPos, 220f, 0f, 16);
            ExoChakramAfterglowSystem.EmitSciGridBurst(spawnPos, 110f, 290f, alertGold01: 0.25f, maxAge: 22);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.36f, Volume = 0.94f }, spawnPos);
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.20f, Volume = 0.90f }, spawnPos);
                CombatText.NewText(Player.Hitbox, SciGreen, "✦ XS-03 APOLLO INBOUND (500px PORTAL!) ✦", dramatic: true);
            }
        }

        // Пассивка 1 (Sat-Link Orbital Strike): после >8с использования бьёт СТРОГО по врагу ВНУТРИ области 3 призм!
        if (HasActivePose || IsPrismArrayChanneling || IsHoloLaserChanneling || IsWarpDashForm || (Player.whoAmI == Main.myPlayer && Main.mouseLeft && !Player.mouseInterface))
            NotifyChakramUsed(120);

        if (_orbitalActiveGraceTicks > 0)
        {
            _orbitalActiveGraceTicks--;
            if (_orbitalUsageTicks < OrbitalStrikeChargeTicks)
                _orbitalUsageTicks++;

            if (_orbitalUsageTicks >= OrbitalStrikeChargeTicks
                && Player.ownedProjectileCounts[ModContent.ProjectileType<ExoOrbitalStrikeDirector>()] == 0)
            {
                // Срабатывает ТОЛЬКО если цель поймана внутри треугольника 3 призм!
                if (TryTriggerPassiveOrbitalStrike())
                    _orbitalUsageTicks = 0;
            }
        }
        else if (_orbitalUsageTicks > 0)
        {
            _orbitalUsageTicks = Math.Max(0, _orbitalUsageTicks - 2);
        }

        _orbitAngle = MathHelper.WrapAngle(_orbitAngle + (AllThreeChakramsDeployed ? 0.12f : 0.085f) * Player.direction);
        _spinAngle += (HasActivePose ? 0.44f : (AllThreeChakramsDeployed ? 0.28f : 0.16f)) * Player.direction;

        // Универсальная детекция любого дэша (ванилла / Calamity / двойное нажатие A/D)
        float curSpeed = Player.velocity.Length();
        bool startedVanillaDash = Player.timeSinceLastDashStarted == 1 || (Player.dashDelay > 0 && _prevDashDelay <= 0);
        bool startedCustomDash = !startedVanillaDash && curSpeed >= 15.0f && _prevSpeed < 12.2f && (curSpeed - _prevSpeed) >= 6.8f && _dashActiveWindowTicks <= 0;
        bool doubleTapDash = (Player.doubleTapCardinalTimer[2] > 0 && Player.controlRight && Player.releaseRight)
            || (Player.doubleTapCardinalTimer[3] > 0 && Player.controlLeft && Player.releaseLeft);

        if (startedVanillaDash || startedCustomDash || doubleTapDash)
        {
            _dashActiveWindowTicks = 14;
            // Пункт 11: если нажать рывок на чакрам -> он исчезает и кидается в ближайшую цель!
            TryLaunchChakramOnDash(checkCursorHover: true);


        }
        else if (_dashActiveWindowTicks > 0)
        {
            // Если игрок пролетел телом прямо в чакрам во время рывка -> чакрам тоже исчезает и летит в ближайшую цель!
            TryLaunchChakramOnDash(checkCursorHover: false);
        }

        _prevDashDelay = Player.dashDelay;
        _prevSpeed = curSpeed;

        if (Player.whoAmI == Main.myPlayer && !Player.CCed)
        {
            int pressedHotkey = WeaponSkillKeybindSystem.GetJustPressedSlot(maxSlots: 5);
            if (pressedHotkey >= 0)
            {
                SkillWheel.Close();
                TryCastSkill(pressedHotkey, fromWheel: false);
            }

            bool wheelAllowed = Player.ownedProjectileCounts[ModContent.ProjectileType<ExoChakramWarpCleaveHoldout>()] == 0
                && Player.ownedProjectileCounts[ModContent.ProjectileType<ExoPrismArrayHoldout>()] == 0
                && Player.ownedProjectileCounts[ModContent.ProjectileType<ExoHoloLaserHoldout>()] == 0;
            if (SkillWheel.Update(Player, wheelAllowed, slotCount: 5, out int confirmedSlot))
                TryCastSkill(confirmedSlot, fromWheel: true);
        }

        if (!Main.dedServ)
        {
            if (IsWarpDashForm)
            {
                ExoChakramAfterglowSystem.RecordDashNode(Player.MountedCenter, Player.velocity);
            }
            else if (!IsPrismArrayChanneling && !IsHoloLaserChanneling)
            {
                GetCurrentChakramPose(out Vector2 cw, out _, out _);
                Lighting.AddLight(cw, AllThreeChakramsDeployed ? new Vector3(0.90f, 0.96f, 0.42f) : new Vector3(0.24f, 0.96f, 0.78f));

                if (Main.GameUpdateCount % (AllThreeChakramsDeployed ? 2 : 4) == 0)
                {
                    float a = _spinAngle + Main.rand.NextFloat(0f, MathHelper.TwoPi);
                    Vector2 rimPt = cw + a.ToRotationVector2() * 14f;
                    Vector2 tang = new Vector2(-MathF.Sin(a), MathF.Cos(a)) * (Player.direction * 3.2f);
                    ParticleSystem.Spawn(
                        (Main.GameUpdateCount % 4 == 0) ? EffectDrawing.ExoGoldSparkParticle : EffectDrawing.ExoEmeraldShardParticle,
                        rimPt, tang + Player.velocity * 0.2f, Main.rand.NextFloat(0.38f, 0.72f), 13
                    );
                }
                if (Main.GameUpdateCount % 3 == 0)
                    ExoChakramAfterglowSystem.SpawnPrismBinaryDigit(cw, radiusPx: 38f, isRedAlert: ExoPrismGeometry.GetCachedLocalZoneAlertRed());
            }
        }

        _prevKeyState = Main.keyState;
    }

    public override void UpdateDead()
    {
        _swapCdTracker.ResetToFullCooldowns(_otherSkillCds, SkillCooldownTicks, _chakramChargeCds, SingleChakramCooldownTicks);
        _warpTeleportCdTicks = 0;
        _repositionDebounceTicks = 0;
        _dashActiveWindowTicks = 0;
        _emergencyWarpTicksLeft = 0;
        _orbitalUsageTicks = 0;
        _orbitalActiveGraceTicks = 0;
        _wasHoldingChakram = false;
        _apolloDroneCdTicks = ApolloDroneCooldownTicks;
        _trackedChannelKey = Keys.None;
        _trackedChannelMiddleMouse = false;
        _trackedChannelSlot = -1;
        _fullImmuneTicks = 0;
        _contactImmuneTicks = 0;
        _activePoseTicks = 0;
        _warpFormTicks = 0;
        _prismArrayTicks = 0;
        _holoLaserTicks = 0;
        _shadowTicks = 0;
        LastComboExitTicks = 0;
        BladeHitFlashTicks = 0;
        BladeHitFlashPower = 0f;
        _bladeRaysTicks = 0;
        _bladeRaysPower = 0f;
        SkillWheel.Close();
        Array.Clear(Afterimages, 0, Afterimages.Length);
    }

    public override void OnEnterWorld() => UpdateDead();
}

internal static class PrismHaloChakramDrawHelper
{
    private static readonly Color ExoCyan = new(24, 232, 255);
    private static readonly Color SciGreen = new(32, 255, 136);
    private static readonly Color ExoGold = new(255, 214, 64);

    public static void DrawOrbitingChakram(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var cp = p.GetModPlayer<PrismHaloChakramPlayer>();
        int itemType = ModContent.ItemType<PrismHaloChakram>();

        Texture2D tex = TextureAssets.Item[itemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(PrismHaloChakram.GlowAssetPath).Value;
        Vector2 orig = tex.Size() * 0.5f;

        for (int i = 0; i < PrismHaloChakramPlayer.AfterimageCap; i++)
        {
            ref readonly var ai = ref cp.Afterimages[i];
            if (!ai.Active) continue;
            float fade = 1f - Math.Clamp(ai.Age / (float)ai.MaxAge, 0f, 1f);
            float f2 = fade * fade;
            Vector2 aiPos = ai.CenterWorld - Main.screenPosition;
            drawInfo.DrawDataCache.Add(new DrawData(tex, aiPos, null, ExoCyan * (0.36f * f2), ai.Rot, orig, ai.Scale, SpriteEffects.None, 0));
            drawInfo.DrawDataCache.Add(new DrawData(glowTex, aiPos, null, EffectDrawing.Emission(SciGreen, 1.30f * f2), ai.Rot, orig, ai.Scale, SpriteEffects.None, 0));
        }

        cp.GetCurrentChakramPose(out Vector2 cw, out float drawRot, out float scale);
        Vector2 pos = cw - Main.screenPosition;
        float boost = cp.BladeHitFlash01 * 1.35f + cp.BladeRaysBoost01 * 0.72f + (cp.AllThreeChakramsDeployed ? 0.90f : 0f);
        float pulse = 0.88f + 0.14f * MathF.Sin(Main.GlobalTimeWrappedHourly * 5.2f);

        drawInfo.DrawDataCache.Add(new DrawData(tex, pos, null, drawInfo.colorArmorBody, drawRot, orig, scale, SpriteEffects.None, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(cp.AllThreeChakramsDeployed ? ExoGold : ExoCyan, (1.65f + boost) * pulse), drawRot, orig, scale, SpriteEffects.None, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glowTex, pos, null, EffectDrawing.Emission(SciGreen, (0.65f + boost * 0.45f) * pulse), drawRot, orig, scale, SpriteEffects.None, 0));
    }
}

public sealed class PrismHaloChakramBackDrawLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Torso);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<PrismHaloChakram>())
            return false;
        var cp = p.GetModPlayer<PrismHaloChakramPlayer>();
        return !cp.IsWarpDashForm && !cp.IsPrismArrayChanneling && !cp.IsHoloLaserChanneling && cp.IsOrbitBehindPlayer;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo) =>
        PrismHaloChakramDrawHelper.DrawOrbitingChakram(ref drawInfo);
}

public sealed class PrismHaloChakramDrawLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<PrismHaloChakram>())
            return false;
        var cp = p.GetModPlayer<PrismHaloChakramPlayer>();
        return !cp.IsWarpDashForm && !cp.IsPrismArrayChanneling && !cp.IsHoloLaserChanneling && !cp.IsOrbitBehindPlayer;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo) =>
        PrismHaloChakramDrawHelper.DrawOrbitingChakram(ref drawInfo);
}

public sealed class PrismHaloChakramHudOverlay : ModSystem
{
    private static readonly Color TechDark = new(3, 20, 18);
    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ExoCyan = new(52, 255, 178);
    private static readonly Color ExoGold = new(206, 255, 76);
    private static readonly Color PrismWhite = new(228, 255, 238);
    private static readonly Color MutedTech = new(146, 176, 192);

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
            "helluvia01: Prism-Halo Chakram HUD & Skill Wheel",
            delegate
            {
                DrawHudAndWheel(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawHudAndWheel(SpriteBatch sb)
    {
        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<PrismHaloChakram>())
            return;

        var cp = p.GetModPlayer<PrismHaloChakramPlayer>();
        DynamicSpriteFont font = FontAssets.MouseText.Value;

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

        int dep = cp.DeployedChakramCount;
        int chg = cp.ReadyChakramCharges;
        float nextY = 20f;

        if (cp.IsXsTwinEscortActive)
        {
            string rTxt = $"✦ XS-01 ARTEMIS & XS-03 APOLLO ONLINE ({cp.XsTwinTimeLeftTicks / 60f:0.0}s) ✦";
            Vector2 rOrig = font.MeasureString(rTxt) * 0.5f;
            Vector2 rPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, rTxt, rPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, rOrig, 0.53f, SpriteEffects.None, 0f);
            sb.DrawString(font, rTxt, rPos, SciGreen, 0f, rOrig, 0.53f, SpriteEffects.None, 0f);
            nextY += 16f;
        }

        if (cp.IsEmergencyWarpArmed)
        {
            string eTxt = $"✦ EMERGENCY TECH-WARP ARMED ({cp.EmergencyWarpTicksLeft / 60f:0.0}s • >=700px SAFE) ✦";
            Vector2 eOrig = font.MeasureString(eTxt) * 0.5f;
            Vector2 ePos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, eTxt, ePos + new Vector2(1.2f, 1.2f), Color.Black, 0f, eOrig, 0.52f, SpriteEffects.None, 0f);
            sb.DrawString(font, eTxt, ePos, ExoGold, 0f, eOrig, 0.52f, SpriteEffects.None, 0f);
            nextY += 16f;
        }

        EffectDrawing.DrawMeleeChargeBar(
            sb, p.Bottom + new Vector2(0f, nextY), dep / 3f, widthPx: 108f,
            darkColor: TechDark,
            fillColor: dep >= 3 ? ExoGold : SciGreen,
            coreColor: PrismWhite
        );

        string warpStr = cp.WarpTeleportCooldownLeft > 0 ? $"WARP {cp.WarpTeleportCooldownLeft / 60f:0.0}s" : "WARP RDY";
        string mainTxt = dep >= 3
            ? $"✦ PRISM ZONE LOCKED • HYPER-CHAKRAM (LMB!) • {warpStr} ✦"
            : $"PRISMS {dep}/3 • CHARGES {chg}/3{(chg == 0 && dep > 0 ? " (MOVE OLDEST)" : "")} • {warpStr}";
        Vector2 mOrig = font.MeasureString(mainTxt) * 0.5f;
        Vector2 mPos = p.Bottom + new Vector2(0f, nextY + 14f) - Main.screenPosition;
        sb.DrawString(font, mainTxt, mPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, mOrig, 0.52f, SpriteEffects.None, 0f);
        sb.DrawString(font, mainTxt, mPos, dep >= 3 ? ExoGold : ExoCyan, 0f, mOrig, 0.52f, SpriteEffects.None, 0f);

        // Статус пассивок (SAT-LINK >8s, APOLLO 30s, HOLO-ANCHOR 8s)
        string satStr = cp.OrbitalUsageTicks >= PrismHaloChakramPlayer.OrbitalStrikeChargeTicks ? "SAT-LINK RDY (3-PRISM LOCK)" : $"SAT-LINK {cp.OrbitalUsageTicks / 60f:0.0}/8.0s";
        string apolloStr = cp.IsApolloDroneActive ? "APOLLO HEALING" : (cp.ApolloDroneCooldownLeft > 0 ? $"APOLLO {cp.ApolloDroneCooldownLeft / 60f:0.0}s" : "APOLLO RDY");
        string anchorStr = cp.HasActiveHoloAnchor ? $" • ANCHOR {cp.HoloAnchorTimeLeftTicks / 60f:0.0}s" : "";
        string passLine = $"{satStr} • {apolloStr}{anchorStr}";
        Vector2 pOrig = font.MeasureString(passLine) * 0.5f;
        Vector2 pPos = p.Bottom + new Vector2(0f, nextY + 28f) - Main.screenPosition;
        sb.DrawString(font, passLine, pPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, pOrig, 0.49f, SpriteEffects.None, 0f);
        sb.DrawString(font, passLine, pPos, cp.HasActiveHoloAnchor ? ExoGold : SciGreen, 0f, pOrig, 0.49f, SpriteEffects.None, 0f);

        bool anyCd = cp.ShortestChakramChargeCd > 0 || cp.WarpTeleportCooldownLeft > 0 || cp.HasActiveHoloAnchor;
        for (int i = 1; i < 5 && !anyCd; i++)
            if (cp.GetSkillCooldown(i) > 0) anyCd = true;

        if (anyCd)
        {
            string[] tags = new string[] { "CHAKRAM", "RECALL", "LASER", "ARRAY", "ANCHOR" };
            string cdLine = "";
            for (int i = 0; i < 5; i++)
            {
                int cd = cp.GetSkillCooldown(i);
                string kLbl = WeaponSkillKeybindSystem.GetSlotKeyLabel(i);
                if (i > 0) cdLine += "  ";
                if (i == 0)
                    cdLine += chg > 0 ? $"{kLbl}:CHAKRAM ({chg}/3)" : (dep > 0 ? $"{kLbl}:MOVE ({cp.ShortestChakramChargeCd / 60f:0.0}s)" : $"{kLbl}:CHAKRAM {cp.ShortestChakramChargeCd / 60f:0.0}s");
                else if (i == 4 && cp.HasActiveHoloAnchor)
                    cdLine += $"{kLbl}:RETURN {cp.HoloAnchorTimeLeftTicks / 60f:0.0}s";
                else
                    cdLine += cd > 0 ? $"{kLbl}:{tags[i]} {cd / 60f:0.0}s" : $"{kLbl}:{tags[i]} RDY";
            }
            Vector2 cOrig = font.MeasureString(cdLine) * 0.5f;
            Vector2 cPos = p.Bottom + new Vector2(0f, nextY + 41f) - Main.screenPosition;
            sb.DrawString(font, cdLine, cPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, cOrig, 0.48f, SpriteEffects.None, 0f);
            sb.DrawString(font, cdLine, cPos, MutedTech, 0f, cOrig, 0.48f, SpriteEffects.None, 0f);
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

        if (cp.SkillWheel.IsOpen)
        {
            bool hoveringNode = cp.TryFindDeployedChakramNear(Main.MouseWorld, out _, out _, 120f);
            string s1Title = hoveringNode ? "Warp-Cleave" : (chg > 0 ? $"Deploy Prism ({chg}/3)" : "Reposition Oldest");
            string s1Sub = hoveringNode ? "Destroys Prism • 2s CD" : (chg > 0 ? "15s CD • 8s • <=1000px" : "Move Oldest (+1.35s)");
            int s1Cd = hoveringNode ? cp.WarpTeleportCooldownLeft : (dep > 0 ? 0 : cp.ShortestChakramChargeCd);
            int s1Max = hoveringNode ? PrismHaloChakramPlayer.WarpTeleportCooldownTicks : PrismHaloChakramPlayer.SingleChakramCooldownTicks;

            bool hasAnchor = cp.HasActiveHoloAnchor;
            string s5Title = hasAnchor ? "Return Now!" : "Holo-Anchor";
            string s5Sub = hasAnchor ? $"0.2s Invuln ({cp.HoloAnchorTimeLeftTicks / 60f:0.0}s)" : "8s Recall • Lethal Save";

            ExoChakramWheelSlot[] descriptors = new ExoChakramWheelSlot[]
            {
                new(s1Title, s1Sub, hoveringNode ? 45 : (chg > 0 ? 55 : 0), s1Cd, s1Max, (hoveringNode ? cp.WarpTeleportCooldownLeft <= 0 : (chg > 0 || dep > 0)), ExoCyan),
                new("Exo-Recall (XS)", "9.6s Twins • 1.5s Lasers", 100, cp.GetSkillCooldown(1), PrismHaloChakramPlayer.SkillCooldownTicks[1], p.statMana >= 100, SciGreen),
                new("Holo-Laser", "20s CD • Prism Bounce", 110, cp.GetSkillCooldown(2), PrismHaloChakramPlayer.SkillCooldownTicks[2], p.statMana >= 110, PrismWhite),
                new("Prism Array", "Hold Portals (>3.5s SafeTP)", 150, cp.GetSkillCooldown(3), PrismHaloChakramPlayer.SkillCooldownTicks[3], p.statMana >= 150, ExoGold),
                new(s5Title, s5Sub, hasAnchor ? 0 : 90, cp.GetSkillCooldown(4), PrismHaloChakramPlayer.SkillCooldownTicks[4], hasAnchor || p.statMana >= 90, SciGreen)
            };
            cp.SkillWheel.Draw(sb, descriptors, TechDark, SciGreen, PrismWhite);
        }
    }
}

public sealed class PrismHaloChakram : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/PrismHaloChakram/PrismHaloChakram";
    public const string GlowAssetPath = "helluvia01/Content/Assets/PrismHaloChakram/PrismHaloChakram_Glow";
    public const string ApolloAssetPath = "helluvia01/Content/Assets/PrismHaloChakram/ExoMiniApolloDrone";
    public const string ApolloGlowAssetPath = "helluvia01/Content/Assets/PrismHaloChakram/ExoMiniApolloDrone_Glow";
    public const string ArtemisAssetPath = "helluvia01/Content/Assets/PrismHaloChakram/ExoMiniArtemisDrone";
    public const string ArtemisGlowAssetPath = "helluvia01/Content/Assets/PrismHaloChakram/ExoMiniArtemisDrone_Glow";

    private static readonly Color SciGreen = new(24, 255, 112);
    private static readonly Color ExoCyan = new(52, 255, 178);
    private static readonly Color ExoGold = new(206, 255, 76);
    private static readonly Color PrismWhite = new(228, 255, 238);

    protected override DamageClass DefaultDamageType => DamageClass.Melee;
    protected override int SwingType => ModContent.ProjectileType<ExoChakramComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: ExoCyan,
            SecondaryColor: SciGreen,
            Intensity: 2.85f,
            Spread: 0.42f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.50f,
            CoreOpacity: 1.55f,
            PulseSpeed: 6.2f,
            PulseAmplitude: 0.20f,
            WorldLight: new Vector3(0.24f, 0.96f, 0.78f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Red,
        Value = Item.sellPrice(gold: 74),
        Damage = 665,
        Crit = 28,
        Knockback = 7.2f,
        UseTicks = 13, // -15% скорости атаки (было 11)!
        AutoReuse = true,

        Grip = new Vector2(128f, 128f),
        TipAngle = 0f,
        Length = 128f,
        Scale = 0.20f,
        HitBox = 30f,

        BladeLight = new Vector3(0.24f, 0.96f, 0.78f),
        SheenColor = SciGreen,
        SwingSound = SoundID.Item71 with { Pitch = 0.28f, PitchVariance = 0.14f, Volume = 0.90f },

        IdleStance = null,

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: SciGreen,
            DarkColor: new Color(3, 20, 18),
            HighlightColor: PrismWhite,
            AuraColor: ExoCyan,
            OutlineColor: new Color(2, 10, 12),
            WaveSpeed: 6.0f,
            BobAmplitude: 0.65f,
            EmberCount: 22,
            ShowDivider: true,
            DividerWidth: 640f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Exo Mechs Draedon Tactical Radar War-Ring — Melee • Tier 9 (2/5)", SciGreen),

                TooltipEntry.Ability("LMB — Radar Sweep Combo / Binary Hyper-Ricochet Chakram (At 3/3 Deployed!)", PrismWhite),
                TooltipEntry.Text("Normal (<3 Prisms): Compact orbiting chakram cuts crisp Tactical Radar Sweeps!\n[c/FFD640:All 3 Prisms Deployed:] LMB fires through 2 collimator rings with a green [c/20FF88:010101101 binary trail]—\n   ricocheting across deployed prisms & homing [c/EAFFFA:ONLY onto targets inside the Holographic Prism Zone]!"),

                TooltipEntry.Ability("Passives — Sat-Link Orbital Strike (>8s) & XS-03m Mini-Apollo Drone (30s CD on Equip)", SciGreen),
                TooltipEntry.Bullet("[c/24FF70:Sat-Link Orbital Strike:] After [c/CEFF4C:> 8.0s] of use, trapping an enemy inside the [c/FF3E56:3-Prism Red Zone] unleashes 3 escalating vertical orbital laser strikes!"),
                TooltipEntry.Bullet("[c/34FFB2:XS-03 Apollo Drone (30s CD from equipping):] Dropping below [c/CEFF4C:50% HP] opens a 500px portal deploying Apollo to track you with a 2.5D/3D bio-scan (heals up to [c/24FF70:220 HP / 10s]) before departing via portal!"),

                TooltipEntry.Ability("RMB (Hold -> Release) or Global [Weapon Skill 1–5] Hotkeys", ExoCyan),
                TooltipEntry.Bullet("[c/18E8FF:1. Prism Chakram (3× 15s CD • 8s Life • <=1000px • Warp 2s CD):] Locks chakram at cursor (reposition oldest adds +1.35s!).\n   Recast on a chakram to [c/FFD640:consume & destroy it], blinking with 0.25s invulnerability into a turning cleave (2s Warp CD)!\n   [c/20FF88:Dash onto a chakram:] consumes it & rockets it straight into the nearest foe!"),
                TooltipEntry.Bullet("[c/20FF88:2. Exo-Recall — XS Twins (28s • 100 MP):] Summons [c/24FF70:XS-03 Apollo] & [c/FF9838:XS-01 Artemis] for [c/CEFF4C:9.6s] to orbit the boss face-on and fire paired lasers every 1.5s!"),
                TooltipEntry.Bullet("[c/EAFFFA:3. Holo-Levitation Laser (20s • 110 MP):] 0.6s charge into a +40% wider volumetric distortion laser (+30% WASD flight speed).\n   Shooting through deployed chakrams [c/FFD640:automatically redirects the laser] onto the nearest target!"),
                TooltipEntry.Bullet("[c/FFD640:4. Prism Array (18s • 150 MP):] Hold to unleash escalating waves of homing chakrams from lagging green holo-portals!\n   Holding [c/FFD640:> 3.5s] arms [c/EAFFFA:Emergency Tech-Warp]: taking damage warps safely >=700px away from the Boss!"),
                TooltipEntry.Bullet("[c/24FF70:5. Holo-Anchor (25s CD • 90 MP):] Deploys an 8s recall hologram. Recast, wait 8s, or suffer [c/FFD640:lethal damage] (auto-triggers, NO heal) to warp back safely\n   (dodges projectiles within 60px!) with [c/EAFFFA:0.2s invulnerability]!"),

                TooltipEntry.Quote(
                    "«Lock the perimeter, compile the trajectory—zero wasted photons.»"
                )
            }
        )
    };

    public override void SetStaticDefaults()
    {
        base.SetStaticDefaults();
        ItemID.Sets.ItemsThatAllowRepeatedRightClick[Type] = true;
    }

    public override void SetDefaults()
    {
        base.SetDefaults();
        Item.DamageType = DamageClass.Melee;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        if (player.ownedProjectileCounts[ModContent.ProjectileType<ExoChakramWarpCleaveHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<ExoPrismArrayHoldout>()] > 0
            || player.ownedProjectileCounts[ModContent.ProjectileType<ExoHoloLaserHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
            return false;

        var cp = player.GetModPlayer<PrismHaloChakramPlayer>();
        if (cp.SkillWheel.IsOpen)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<ExoChakramComboHoldout>()] > 0)
            return false;

        return true;
    }

    public override bool Shoot(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback)
    {
        if (player.whoAmI != Main.myPlayer)
            return false;

        var cp = player.GetModPlayer<PrismHaloChakramPlayer>();
        cp.NotifyChakramUsed(120);
        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);

        // ПРИ 3/3 ЧАКРАМАХ -> БРОСОК СВЕРХ-БЫСТРОГО ЧАКРАМА ЧЕРЕЗ 2 3D-КОЛЬЦА ПЕРЕД ПЕРСОНАЖЕМ!
        if (cp.AllThreeChakramsDeployed)
        {
            Projectile.NewProjectile(
                source,
                player.MountedCenter + aim * 24f,
                aim * 29.0f, // -15% скорость прожектайла!
                ModContent.ProjectileType<ExoSuperFastChakram>(),
                damage,
                knockback * 1.4f,
                player.whoAmI,
                ai0: Type
            );
            cp.ReportBladeRaysBoost(1.15f, 14);
            // 2 вращающихся 3D голографических кольца прямо перед персонажем (как в лазере, только 2!)
            ExoChakramAfterglowSystem.EmitHyperMuzzleRings(player.MountedCenter, aim, maxAge: 18);
            ExoChakramAfterglowSystem.EmitTechWave(player.MountedCenter + aim * 28f, aim, 4.8f, 16f, 118f, isGold: true, maxAge: 14);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.52f, Volume = 0.96f }, player.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.34f, Volume = 0.85f }, player.MountedCenter);
            }
            return false;
        }

        var comboPlayer = player.GetModPlayer<MeleeComboPlayer>();
        int baseDur = Math.Max(11, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(Type, comboCount: 4, durationTicks: baseDur, comboWindowTicks: 54);
        float tempo = step switch { 0 => 0.86f, 1 => 0.88f, 2 => 0.98f, _ => 1.24f };
        int dur = Math.Max(8, (int)MathF.Round(baseDur * tempo));

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<ExoChakramComboHoldout>(),
            damage,
            knockback,
            player.whoAmI,
            ai0: step,
            ai1: Type,
            ai2: dur
        );
        return false;
    }

    public override void AddRecipes()
    {
        Recipe r = CreateRecipe()
            .AddIngredient(ItemID.LunarBar, 20)
            .AddIngredient(ItemID.FragmentVortex, 14)
            .AddIngredient(ItemID.FragmentStardust, 14);

        int calExo = MeleeCrossMod.CalamityItem("MiracleMatter", "ExoPrism");
        int thorMat = MeleeCrossMod.ThoriumItem("CelestialFragment", "WhiteDwarfFragment");
        int crossMat = calExo > 0 ? calExo : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 6, ItemID.FragmentNebula, 12);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}
