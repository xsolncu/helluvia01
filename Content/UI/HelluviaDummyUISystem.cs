#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.Configs;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items.Tools;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Mechanics.Accessories;
using helluvia01.Content.Mechanics.CombatDummy;
using helluvia01.Content.NPCs;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Graphics;
using ReLogic.OS;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace helluvia01.Content.UI;

public enum DummyMeterMode : byte
{
    CurrentDps = 0,
    NoModifiersDps = 1,
    AverageDps = 2,
    CritImpact = 3,
    TotalShare = 4,
    PeakAndMax = 5,
    DebuffShred = 6,
    RecordBenchmarks = 7,
    PlayerStats = 8
}

/// <summary>
/// Полноценный интерфейс телеметрии Helluvia Dummy (v1.6):
/// - 9 вкладок: DPS / N/M / AVG / CRIT / TOT / PEAK / STK / REC / STAT;
/// - Секция CFG с подвкладками TARGET (DEF, DR%, +1/-1 DUMMY, ALL/1-TGT, 10 босс-пресетов)
///   и SIM (+PEN, +CR%, +CD%, NO CRIT, 100% CRIT, RESET SIM);
/// - Автосброс при смене оружия (A-R), кнопка COPY в REC, живой инспектор скейлов игрока (STAT) и автосохранение раскладки.
/// </summary>
public sealed class HelluviaDummyUISystem : ModSystem
{
    private readonly record struct ModeTabInfo(DummyMeterMode Mode, string ShortCode, string FullTitle, Color Accent);

    private static readonly ModeTabInfo[] ModeTabs =
    {
        new(DummyMeterMode.CurrentDps,       "DPS",  "CURRENT DPS (3s WINDOW)",   new Color(245, 62, 86)),
        new(DummyMeterMode.NoModifiersDps,   "N/M",  "NO MODIFIERS DPS",          new Color(118, 224, 255)),
        new(DummyMeterMode.AverageDps,       "AVG",  "ENCOUNTER AVERAGE DPS",     new Color(214, 152, 255)),
        new(DummyMeterMode.CritImpact,       "CRIT", "CRIT IMPACT & RATE",        new Color(255, 206, 86)),
        new(DummyMeterMode.TotalShare,       "TOT",  "TOTAL DAMAGE & SHARE",      new Color(148, 248, 72)),
        new(DummyMeterMode.PeakAndMax,       "PEAK", "PEAK DPS & MAX HIT",        new Color(255, 132, 58)),
        new(DummyMeterMode.DebuffShred,      "STK",  "DEBUFFS & SHRED MONITOR",   new Color(164, 245, 118)),
        new(DummyMeterMode.RecordBenchmarks, "REC",  "RECORDED BENCHMARKS",       new Color(255, 86, 148)),
        new(DummyMeterMode.PlayerStats,      "STAT", "PLAYER SCALES INSPECTOR",   new Color(138, 218, 255))
    };

    private static readonly int[] RecordDurations = { 5, 10, 15, 30 };

    private const int MinWidth = 396;
    private const int MaxWidth = 820;
    private const int MinHeight = 330;
    private const int MaxHeight = 720;
    private const int TabStripWidth = 54;
    private const int BadgeSize = 44;
    private const int RowHeight = 28;
    private const int RowGap = 3;
    private const int RecRowHeight = 38;

    private static readonly Color BgVoid = new(10, 5, 13, 236);
    private static readonly Color BgHeader = new(24, 10, 22, 245);
    private static readonly Color BgWell = new(15, 8, 19, 225);
    private static readonly Color BgRow = new(22, 13, 28, 210);
    private static readonly Color BgTabIdle = new(18, 10, 22, 225);
    private static readonly Color BgTabHover = new(34, 18, 38, 240);
    private static readonly Color BorderDark = new(78, 28, 46, 235);
    private static readonly Color TextPrimary = new(248, 238, 242);
    private static readonly Color TextMuted = new(176, 162, 184);
    private static readonly Color GoldAccent = new(255, 206, 86);
    private static readonly Color CrimsonAccent = new(242, 52, 78);
    private static readonly Color AcidLime = new(148, 248, 42);
    private static readonly Color FlameOrange = new(255, 132, 36);
    private static readonly Color SummonCyan = new(108, 216, 255);
    private static readonly Color RecRose = new(255, 86, 148);
    private static readonly Color SimAmber = new(255, 168, 64);

    private enum DragKind : byte { None, Window, Resize, Badge }

    private static HelluviaDummyUISystem? _instance;

    private bool _layoutInit;
    private bool _panelOpen;
    private bool _pinned;
    private bool _showConfigSection = true;
    private int _configSubTab; // 0 = TARGET, 1 = SIM
    private DummyMeterMode _mode = DummyMeterMode.CurrentDps;

    private Rectangle _panelRect = new(32, 320, 428, 452);
    private Vector2 _badgePos = new(32f, 264f);
    private int _scrollOffset;

    private DragKind _drag;
    private Point _dragOffset;
    private Point _badgePressStart;
    private bool _badgeMoved;
    private bool _leftWasDown;
    private bool _rightWasDown;
    private int _lastScrollWheel;

    private int _copiedRecordId = -1;
    private int _copiedToastTicks;

    private string? _hoverTooltip;

    public static bool IsPanelOpen => _instance is { _panelOpen: true };

    public static void OpenPanelFromDummy()
    {
        if (_instance == null)
            return;
        _instance._panelOpen = true;
    }

    public static void TogglePanelFromDummy()
    {
        if (_instance == null)
            return;
        _instance._panelOpen = !_instance._panelOpen;
    }

    public override void Load() => _instance = this;
    public override void Unload() => _instance = null;

    public override void OnWorldUnload()
    {
        _panelOpen = false;
        _drag = DragKind.None;
        _scrollOffset = 0;
        _copiedToastTicks = 0;
        _copiedRecordId = -1;
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (Main.dedServ)
            return;

        int index = layers.FindIndex(l => l.Name.Equals("Vanilla: Mouse Text", StringComparison.Ordinal));
        if (index < 0)
            index = layers.Count;

        layers.Insert(index, new LegacyGameInterfaceLayer(
            "helluvia01: Helluvia Dummy Telemetry",
            delegate
            {
                DrawAndUpdate(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.UI));
    }

    private void EnsureLayoutInitialized()
    {
        if (_layoutInit)
            return;
        _layoutInit = true;

        int screenH = Main.screenHeight;
        _panelRect = new Rectangle(32, Math.Max(96, screenH - 496), 428, 452);
        _badgePos = new Vector2(32f, Math.Max(76f, screenH - 552f));

        HelluviaDummyLayoutData? saved = HelluviaDummyLayoutStore.TryLoad();
        if (saved != null)
        {
            if (saved.PanelX >= 0 && saved.PanelY >= 0)
                _panelRect = new Rectangle(saved.PanelX, saved.PanelY, saved.PanelW, saved.PanelH);
            if (saved.BadgeX >= 0f && saved.BadgeY >= 0f)
                _badgePos = new Vector2(saved.BadgeX, saved.BadgeY);

            _pinned = saved.Pinned;
            _showConfigSection = saved.ShowConfigSection;
            _configSubTab = Math.Clamp(saved.ActiveConfigTab, 0, 2);
            if (saved.ActiveMeterMode >= 0 && saved.ActiveMeterMode < ModeTabs.Length)
                _mode = (DummyMeterMode)saved.ActiveMeterMode;

            HelluviaDummySettings.LoadSavedTargetAndAttack(
                saved.Defense, saved.DamageReductionPercent, saved.ActivePresetIndex,
                saved.AttackDamage, saved.AttackIntervalTicks, saved.AttackProjectileSpeed);
            HelluviaDummySettings.AutoResetOnWeaponSwap = saved.AutoResetOnWeaponSwap;
            HelluviaDummySettings.StripAttackSpeedInNoMod = saved.StripAttackSpeedInNoMod;
            HelluviaDummySettings.PerTargetDpsMode = saved.PerTargetDpsMode;
            CombatTelemetryBus.RecordDurationSeconds = Math.Clamp(saved.RecordDurationSeconds, 5, 60);
        }
        else if (ModContent.GetInstance<HelluviaDummyClientConfig>() is { } cfg)
        {
            HelluviaDummySettings.AutoResetOnWeaponSwap = cfg.AutoResetOnWeaponSwap;
            HelluviaDummySettings.StripAttackSpeedInNoMod = cfg.StripAttackSpeedInNoMod;
            CombatTelemetryBus.RecordDurationSeconds = Math.Clamp(cfg.DefaultRecordSeconds, 5, 60);
        }
    }

    private void SaveLayoutNow()
    {
        HelluviaDummyLayoutStore.Save(new HelluviaDummyLayoutData
        {
            PanelX = _panelRect.X,
            PanelY = _panelRect.Y,
            PanelW = _panelRect.Width,
            PanelH = _panelRect.Height,
            BadgeX = _badgePos.X,
            BadgeY = _badgePos.Y,
            Pinned = _pinned,
            ShowConfigSection = _showConfigSection,
            ActiveConfigTab = _configSubTab,
            ActiveMeterMode = (int)_mode,
            Defense = HelluviaDummySettings.Defense,
            DamageReductionPercent = HelluviaDummySettings.DamageReductionPercent,
            ActivePresetIndex = HelluviaDummySettings.ActivePresetIndex,
            AutoResetOnWeaponSwap = HelluviaDummySettings.AutoResetOnWeaponSwap,
            StripAttackSpeedInNoMod = HelluviaDummySettings.StripAttackSpeedInNoMod,
            PerTargetDpsMode = HelluviaDummySettings.PerTargetDpsMode,
            RecordDurationSeconds = CombatTelemetryBus.RecordDurationSeconds,
            AttackDamage = HelluviaDummySettings.AttackDamage,
            AttackIntervalTicks = HelluviaDummySettings.AttackIntervalTicks,
            AttackProjectileSpeed = HelluviaDummySettings.AttackProjectileSpeed
        });
    }

    private static bool IsNearAnyHelluviaDummy(Player player, out int activeDummies)
    {
        activeDummies = 0;
        int dummyType = ModContent.NPCType<HelluviaDummyNPC>();
        if (dummyType <= 0)
            return false;

        bool near = false;
        float rangeSq = HelluviaDummyNPC.InteractRangePx * HelluviaDummyNPC.InteractRangePx;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.type != dummyType)
                continue;
            activeDummies++;
            if (Vector2.DistanceSquared(player.Center, n.Center) <= rangeSq)
                near = true;
        }
        return near;
    }

    private void DrawAndUpdate(SpriteBatch sb)
    {
        if (Main.dedServ || Main.gameMenu || Main.hideUI || Main.mapFullscreen)
            return;

        Player lp = Main.LocalPlayer;
        if (lp == null || !lp.active)
            return;

        EnsureLayoutInitialized();

        if (_copiedToastTicks > 0)
        {
            _copiedToastTicks--;
            if (_copiedToastTicks == 0)
                _copiedRecordId = -1;
        }

        // Во время любого босс-файта интерфейс манекена полностью недоступен и скрывается
        if (HelluviaDummySettings.IsAnyBossAlive())
        {
            _panelOpen = false;
            _drag = DragKind.None;
            if (CombatTelemetryBus.RecordState != BenchmarkRecordState.Idle)
                CombatTelemetryBus.CancelBenchmarkRecord();
            _leftWasDown = Main.mouseLeft;
            _rightWasDown = Main.mouseRight;
            return;
        }

        bool nearDummy = IsNearAnyHelluviaDummy(lp, out int activeDummies);
        bool visible = nearDummy || _pinned || (_panelOpen && activeDummies > 0) || CombatTelemetryBus.RecordState != BenchmarkRecordState.Idle;
        if (!visible)
        {
            _drag = DragKind.None;
            _leftWasDown = Main.mouseLeft;
            _rightWasDown = Main.mouseRight;
            return;
        }

        Point mouse = Main.MouseScreen.ToPoint();
        bool leftDown = Main.mouseLeft;
        bool rightDown = Main.mouseRight;
        bool leftClick = leftDown && !_leftWasDown;
        bool rightClick = rightDown && !_rightWasDown;
        bool leftRelease = !leftDown && _leftWasDown;

        KeyboardState ks = Keyboard.GetState();
        bool shift = ks.IsKeyDown(Keys.LeftShift) || ks.IsKeyDown(Keys.RightShift);

        int wheelNow = PlayerInput.ScrollWheelValue;
        int wheelDelta = (wheelNow - _lastScrollWheel) / 120;
        _lastScrollWheel = wheelNow;

        _hoverTooltip = null;

        DragKind dragBefore = _drag;

        DrawAndHandleBadge(sb, mouse, leftDown, leftClick, leftRelease, rightDown, rightClick);

        if (_panelOpen)
            DrawAndHandlePanel(sb, lp, mouse, leftDown, leftClick, rightClick, shift, wheelDelta);

        if (!leftDown && !rightDown)
        {
            if (dragBefore != DragKind.None)
                SaveLayoutNow();
            _drag = DragKind.None;
        }

        _leftWasDown = leftDown;
        _rightWasDown = rightDown;

        if (!string.IsNullOrEmpty(_hoverTooltip))
            Main.instance.MouseText(_hoverTooltip);
    }

    private void DrawAndHandleBadge(
        SpriteBatch sb,
        Point mouse,
        bool leftDown,
        bool leftClick,
        bool leftRelease,
        bool rightDown,
        bool rightClick)
    {
        _badgePos.X = Math.Clamp(_badgePos.X, 6f, Math.Max(8f, Main.screenWidth - BadgeSize - 6f));
        _badgePos.Y = Math.Clamp(_badgePos.Y, 6f, Math.Max(8f, Main.screenHeight - BadgeSize - 20f));

        Rectangle badgeRect = new((int)_badgePos.X, (int)_badgePos.Y, BadgeSize, BadgeSize);
        bool hover = badgeRect.Contains(mouse);

        if (hover || _drag == DragKind.Badge)
            Main.LocalPlayer.mouseInterface = true;

        if (hover && leftClick && _drag == DragKind.None)
        {
            _drag = DragKind.Badge;
            _dragOffset = new Point(mouse.X - badgeRect.X, mouse.Y - badgeRect.Y);
            _badgePressStart = mouse;
            _badgeMoved = false;
        }
        else if (hover && rightClick && _drag == DragKind.None)
        {
            _drag = DragKind.Badge;
            _dragOffset = new Point(mouse.X - badgeRect.X, mouse.Y - badgeRect.Y);
            _badgePressStart = mouse;
            _badgeMoved = true;
        }

        if (_drag == DragKind.Badge)
        {
            if (leftDown || rightDown)
            {
                if (Math.Abs(mouse.X - _badgePressStart.X) > 4 || Math.Abs(mouse.Y - _badgePressStart.Y) > 4)
                    _badgeMoved = true;

                if (_badgeMoved)
                {
                    _badgePos = new Vector2(
                        Math.Clamp(mouse.X - _dragOffset.X, 6, Math.Max(8, Main.screenWidth - BadgeSize - 6)),
                        Math.Clamp(mouse.Y - _dragOffset.Y, 6, Math.Max(8, Main.screenHeight - BadgeSize - 20)));
                    badgeRect = new Rectangle((int)_badgePos.X, (int)_badgePos.Y, BadgeSize, BadgeSize);
                }
            }
            else if (leftRelease)
            {
                if (!_badgeMoved)
                {
                    _panelOpen = !_panelOpen;
                    float pitch = _panelOpen ? 0.15f : -0.10f;
                    SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = pitch, Volume = 0.72f });
                }
                else
                {
                    SaveLayoutNow();
                }
                _drag = DragKind.None;
            }
        }

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        bool isRecActive = CombatTelemetryBus.RecordState != BenchmarkRecordState.Idle;
        Color activeAccent = isRecActive ? RecRose : (HelluviaDummySettings.HasActiveSimModifiers ? SimAmber : GetModeInfo(_mode).Accent);
        Color borderCol = _panelOpen || isRecActive ? activeAccent : (hover ? GoldAccent : BorderDark);

        sb.Draw(pixel, badgeRect, _panelOpen ? new Color(24, 10, 22, 240) : BgVoid);
        DrawBorder(sb, pixel, badgeRect, borderCol, _panelOpen || hover || isRecActive ? 2 : 1);

        int itemType = ModContent.ItemType<HelluviaDummyItem>();
        if (itemType > 0)
        {
            Main.instance.LoadItem(itemType);
            Main.GetItemDrawFrame(itemType, out Texture2D tex, out Rectangle frame);
            float scale = Math.Min(30f / Math.Max(1, frame.Width), 30f / Math.Max(1, frame.Height));
            sb.Draw(tex, badgeRect.Center.ToVector2(), frame, Color.White, 0f, frame.Size() * 0.5f, scale, SpriteEffects.None, 0f);
        }

        double div = CombatTelemetryBus.DisplayTargetDivisor;
        if (isRecActive && FontAssets.MouseText.IsLoaded)
        {
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            string recLabel = CombatTelemetryBus.RecordState == BenchmarkRecordState.Armed
                ? "ARM"
                : $"{CombatTelemetryBus.RecordRemainingSeconds:0.0}s";
            Vector2 sz = font.MeasureString(recLabel) * 0.64f;
            Rectangle pill = new(badgeRect.Center.X - (int)(sz.X * 0.5f) - 4, badgeRect.Bottom + 2, (int)sz.X + 8, 15);
            sb.Draw(pixel, pill, new Color(36, 8, 22, 235));
            DrawBorder(sb, pixel, pill, RecRose, 1);
            Utils.DrawBorderStringFourWay(sb, font, recLabel, pill.X + 4, pill.Y - 1, RecRose, Color.Black, Vector2.Zero, 0.64f);
        }
        else if (CombatTelemetryBus.HasCombatData && FontAssets.MouseText.IsLoaded)
        {
            DynamicSpriteFont font = FontAssets.MouseText.Value;
            string mini = FormatCompactNumber(CombatTelemetryBus.TotalCurrentDps / div);
            Vector2 sz = font.MeasureString(mini) * 0.64f;
            Rectangle pill = new(badgeRect.Center.X - (int)(sz.X * 0.5f) - 4, badgeRect.Bottom + 2, (int)sz.X + 8, 15);
            sb.Draw(pixel, pill, new Color(10, 5, 13, 220));
            DrawBorder(sb, pixel, pill, Color.Lerp(BorderDark, activeAccent, 0.5f), 1);
            Utils.DrawBorderStringFourWay(sb, font, mini, pill.X + 4, pill.Y - 1, activeAccent, Color.Black, Vector2.Zero, 0.64f);
        }

        if (hover && !_badgeMoved)
        {
            string simNote = HelluviaDummySettings.HasActiveSimModifiers ? $"\nSIM ACTIVE: {HelluviaDummySettings.FormatSimSummaryShort()}" : "";
            _hoverTooltip =
                $"Helluvia Dummy Telemetry ({GetModeInfo(_mode).ShortCode})\n" +
                $"LMB: {(_panelOpen ? "Minimize" : "Open")} Meter · Drag: Move Badge\n" +
                $"Current DPS: {FormatNumber(CombatTelemetryBus.TotalCurrentDps / div)} | N/M DPS: {FormatNumber(CombatTelemetryBus.TotalNoModDps / div)}" +
                simNote;
        }
    }

    private void DrawAndHandlePanel(
        SpriteBatch sb,
        Player lp,
        Point mouse,
        bool leftDown,
        bool leftClick,
        bool rightClick,
        bool shift,
        int wheelDelta)
    {
        _panelRect.Width = Math.Clamp(_panelRect.Width, MinWidth, Math.Min(MaxWidth, Main.screenWidth - TabStripWidth - 16));
        _panelRect.Height = Math.Clamp(_panelRect.Height, MinHeight, Math.Min(MaxHeight, Main.screenHeight - 24));
        _panelRect.X = Math.Clamp(_panelRect.X, 8, Math.Max(8, Main.screenWidth - _panelRect.Width - TabStripWidth - 8));
        _panelRect.Y = Math.Clamp(_panelRect.Y, 8, Math.Max(8, Main.screenHeight - _panelRect.Height - 8));

        ModeTabInfo modeInfo = GetModeInfo(_mode);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        DynamicSpriteFont titleFont = CustomFontLoader.GetDiabolicalFont() ?? font;

        Rectangle fullBounds = new(_panelRect.X, _panelRect.Y, _panelRect.Width + TabStripWidth, _panelRect.Height);
        if (fullBounds.Contains(mouse) || _drag is DragKind.Window or DragKind.Resize)
            Main.LocalPlayer.mouseInterface = true;

        const int headerH = 34;
        bool hasSim = HelluviaDummySettings.HasActiveSimModifiers;
        bool hasAtk = HelluviaDummySettings.AttackEnabled;

        void ComputeHeaderRects(out Rectangle hdr, out Rectangle bClose, out Rectangle bCfg, out Rectangle bPin, out Rectangle bAr, out Rectangle bRst, out Rectangle bSimBadge, out Rectangle bAtkBadge, out Rectangle rDrag, out Rectangle rResize)
        {
            hdr = new Rectangle(_panelRect.X, _panelRect.Y, _panelRect.Width, headerH);
            bClose = new Rectangle(hdr.Right - 22, hdr.Y + 6, 18, 22);
            bCfg = new Rectangle(bClose.X - 31, hdr.Y + 6, 28, 22);
            bPin = new Rectangle(bCfg.X - 31, hdr.Y + 6, 28, 22);
            bAr = new Rectangle(bPin.X - 31, hdr.Y + 6, 28, 22);
            bRst = new Rectangle(bAr.X - 31, hdr.Y + 6, 28, 22);
            int curLeft = bRst.X;
            if (hasSim)
            {
                bSimBadge = new Rectangle(curLeft - 31, hdr.Y + 6, 28, 22);
                curLeft = bSimBadge.X;
            }
            else
            {
                bSimBadge = Rectangle.Empty;
            }
            if (hasAtk)
            {
                bAtkBadge = new Rectangle(curLeft - 31, hdr.Y + 6, 28, 22);
                curLeft = bAtkBadge.X;
            }
            else
            {
                bAtkBadge = Rectangle.Empty;
            }
            rDrag = new Rectangle(hdr.X, hdr.Y, Math.Max(24, curLeft - hdr.X - 4), headerH);
            rResize = new Rectangle(_panelRect.Right - 14, _panelRect.Bottom - 14, 14, 14);
        }

        ComputeHeaderRects(out Rectangle headerRect, out Rectangle closeBtn, out Rectangle cfgBtn, out Rectangle pinBtn, out Rectangle arBtn, out Rectangle rstBtn, out Rectangle simBadgeBtn, out Rectangle atkBadgeBtn, out Rectangle dragZone, out Rectangle resizeHandle);

        if (leftClick && _drag == DragKind.None)
        {
            if (resizeHandle.Contains(mouse))
            {
                _drag = DragKind.Resize;
                _dragOffset = new Point(_panelRect.Right - mouse.X, _panelRect.Bottom - mouse.Y);
            }
            else if (dragZone.Contains(mouse))
            {
                _drag = DragKind.Window;
                _dragOffset = new Point(mouse.X - _panelRect.X, mouse.Y - _panelRect.Y);
            }
        }

        if (_drag == DragKind.Window && leftDown)
        {
            _panelRect.X = Math.Clamp(mouse.X - _dragOffset.X, 8, Math.Max(8, Main.screenWidth - _panelRect.Width - TabStripWidth - 8));
            _panelRect.Y = Math.Clamp(mouse.Y - _dragOffset.Y, 8, Math.Max(8, Main.screenHeight - _panelRect.Height - 8));
            ComputeHeaderRects(out headerRect, out closeBtn, out cfgBtn, out pinBtn, out arBtn, out rstBtn, out simBadgeBtn, out atkBadgeBtn, out dragZone, out resizeHandle);
        }
        else if (_drag == DragKind.Resize && leftDown)
        {
            int newW = mouse.X + _dragOffset.X - _panelRect.X;
            int newH = mouse.Y + _dragOffset.Y - _panelRect.Y;
            _panelRect.Width = Math.Clamp(newW, MinWidth, Math.Min(MaxWidth, Main.screenWidth - _panelRect.X - TabStripWidth - 8));
            _panelRect.Height = Math.Clamp(newH, MinHeight, Math.Min(MaxHeight, Main.screenHeight - _panelRect.Y - 8));
            ComputeHeaderRects(out headerRect, out closeBtn, out cfgBtn, out pinBtn, out arBtn, out rstBtn, out simBadgeBtn, out atkBadgeBtn, out dragZone, out resizeHandle);
        }

        sb.Draw(pixel, _panelRect, BgVoid);
        sb.Draw(pixel, headerRect, BgHeader);
        sb.Draw(pixel, new Rectangle(headerRect.X, headerRect.Y, 3, headerRect.Height), modeInfo.Accent);
        sb.Draw(pixel, new Rectangle(headerRect.X + 1, headerRect.Bottom - 1, headerRect.Width - 2, 1), Color.Lerp(BorderDark, modeInfo.Accent, 0.55f));
        DrawBorder(sb, pixel, _panelRect, Color.Lerp(BorderDark, modeInfo.Accent, 0.42f), 2);

        float availTitleW = Math.Max(48f, dragZone.Width - 14f);
        string headerTitle = modeInfo.FullTitle;
        float tScale = titleFont == font ? 0.78f : 0.76f;
        Vector2 titleSize = titleFont.MeasureString(headerTitle) * tScale;
        if (titleSize.X > availTitleW)
        {
            tScale *= availTitleW / Math.Max(1f, titleSize.X);
            titleSize = titleFont.MeasureString(headerTitle) * tScale;
        }

        float titleY = headerRect.Y + MathF.Max(4f, (headerRect.Height - titleSize.Y) * 0.5f + 1f);
        Utils.DrawBorderStringFourWay(
            sb, titleFont, headerTitle,
            headerRect.X + 10f, titleY,
            modeInfo.Accent, Color.Black, Vector2.Zero, tScale);

        // Активный бейдж SIM в шапке (напоминает, что включена симуляция PEN/CR/CD)
        if (hasSim && DrawMiniButton(sb, pixel, font, simBadgeBtn, "SIM", mouse, leftClick, true, SimAmber,
            $"SIM modifiers active: {HelluviaDummySettings.FormatSimSummaryShort()}\nLMB: Open SIM tab in CFG"))
        {
            _showConfigSection = true;
            _configSubTab = 1;
            SaveLayoutNow();
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.14f, Volume = 0.7f });
        }

        if (hasAtk && DrawMiniButton(sb, pixel, font, atkBadgeBtn, "ATK", mouse, leftClick, true, CrimsonAccent,
            $"Dummy Attack ON ({HelluviaDummySettings.AttackDamage} DMG / {HelluviaDummySettings.AttackIntervalTicks / 60f:0.00}s)\nLMB: Open ATK tab in CFG"))
        {
            _showConfigSection = true;
            _configSubTab = 2;
            SaveLayoutNow();
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.14f, Volume = 0.7f });
        }

        if (DrawMiniButton(sb, pixel, font, rstBtn, "RST", mouse, leftClick, false, CrimsonAccent,
            "Reset telemetry AND clear all active debuffs on dummies"))
        {
            CombatTelemetryBus.Reset();
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.15f, Volume = 0.7f });
        }

        if (DrawMiniButton(sb, pixel, font, arBtn, "A-R", mouse, leftClick, HelluviaDummySettings.AutoResetOnWeaponSwap, AcidLime,
            "Auto-Reset live meter & dummy debuffs on first hit after switching weapons"))
        {
            HelluviaDummySettings.AutoResetOnWeaponSwap = !HelluviaDummySettings.AutoResetOnWeaponSwap;
            SaveLayoutNow();
            float arPitch = HelluviaDummySettings.AutoResetOnWeaponSwap ? 0.18f : -0.12f;
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = arPitch, Volume = 0.68f });
        }

        if (DrawMiniButton(sb, pixel, font, pinBtn, "PIN", mouse, leftClick, _pinned, GoldAccent,
            "Pin HUD: keep visible beyond 500px from dummy"))
        {
            _pinned = !_pinned;
            SaveLayoutNow();
            float pinPitch = _pinned ? 0.2f : -0.1f;
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = pinPitch, Volume = 0.7f });
        }

        if (DrawMiniButton(sb, pixel, font, cfgBtn, "CFG", mouse, leftClick, _showConfigSection, new Color(118, 224, 255),
            "Toggle Dummy TARGET / SIM configuration panel"))
        {
            _showConfigSection = !_showConfigSection;
            SaveLayoutNow();
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.05f, Volume = 0.7f });
        }

        if (DrawMiniButton(sb, pixel, font, closeBtn, "X", mouse, leftClick, false, CrimsonAccent,
            "Minimize to floating badge"))
        {
            _panelOpen = false;
            SoundEngine.PlaySound(SoundID.MenuClose with { Volume = 0.65f });
        }

        int curY = headerRect.Bottom + 6;
        int innerX = _panelRect.X + 8;
        int innerW = _panelRect.Width - 16;

        DrawSummaryHeader(sb, pixel, font, innerX, curY, innerW, modeInfo);
        curY += 54;

        int configH = _showConfigSection ? 108 : 0;
        bool hideSpark = _mode is DummyMeterMode.RecordBenchmarks or DummyMeterMode.PlayerStats;
        int sparkH = (!hideSpark && (_panelRect.Height - (curY - _panelRect.Y) - configH) >= 134) ? 28 : 0;
        int bottomReserve = configH + sparkH + (configH > 0 ? 8 : 0) + (sparkH > 0 ? 6 : 0) + 10;

        int listH = Math.Max(64, _panelRect.Bottom - curY - bottomReserve);
        Rectangle listRect = new(innerX, curY, innerW, listH);

        if (_mode == DummyMeterMode.DebuffShred)
            DrawDebuffShredMonitor(sb, pixel, font, listRect);
        else if (_mode == DummyMeterMode.RecordBenchmarks)
            DrawRecordBenchmarksPanel(sb, pixel, font, listRect, mouse, leftClick, wheelDelta);
        else if (_mode == DummyMeterMode.PlayerStats)
            DrawPlayerStatsInspector(sb, pixel, font, lp, listRect, mouse, wheelDelta);
        else
            DrawSourceList(sb, pixel, font, listRect, mouse, wheelDelta, modeInfo);

        int footY = listRect.Bottom + 6;

        if (sparkH > 0)
        {
            Rectangle sparkRect = new(innerX, footY, innerW, sparkH);
            DrawSparkline(sb, pixel, font, sparkRect);
            footY = sparkRect.Bottom + 6;
        }

        if (_showConfigSection)
        {
            Rectangle cfgRect = new(innerX, footY, innerW, configH);
            DrawConfigSection(sb, pixel, font, lp, cfgRect, mouse, leftClick, rightClick, shift);
        }

        Color gripCol = resizeHandle.Contains(mouse) || _drag == DragKind.Resize ? GoldAccent : BorderDark;
        for (int g = 0; g < 3; g++)
        {
            int off = 3 + g * 4;
            sb.Draw(pixel, new Rectangle(_panelRect.Right - off - 2, _panelRect.Bottom - 3, 2, 2), gripCol);
            sb.Draw(pixel, new Rectangle(_panelRect.Right - 3, _panelRect.Bottom - off - 2, 2, 2), gripCol);
        }

        DrawModeTabColumn(sb, pixel, font, mouse, leftClick);
    }

    private void DrawSummaryHeader(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, int x, int y, int w, ModeTabInfo modeInfo)
    {
        double div = CombatTelemetryBus.DisplayTargetDivisor;
        string tgtSuffix = HelluviaDummySettings.PerTargetDpsMode && CombatTelemetryBus.DebuffSnapshot.ActiveDummies > 1
            ? "/t"
            : "";

        Rectangle totalRect = new(x, y, w, 26);
        sb.Draw(pixel, totalRect, new Color(28, 12, 24, 232));
        DrawBorder(sb, pixel, totalRect, Color.Lerp(BorderDark, modeInfo.Accent, 0.55f), 1);

        string totalValueText = _mode switch
        {
            DummyMeterMode.CurrentDps       => $"{FormatNumber(CombatTelemetryBus.TotalCurrentDps / div)} DPS{tgtSuffix}",
            DummyMeterMode.NoModifiersDps   => $"{FormatNumber(CombatTelemetryBus.TotalNoModDps / div)} N/M{tgtSuffix} (×{CombatTelemetryBus.TotalScaleRatio:0.00})",
            DummyMeterMode.AverageDps       => $"{FormatNumber(CombatTelemetryBus.TotalAvgDps / div)} AVG{tgtSuffix}",
            DummyMeterMode.CritImpact       => $"+{FormatNumber(CombatTelemetryBus.TotalCritBonusDps / div)} DPS{tgtSuffix} ({CombatTelemetryBus.TotalCritSharePercent:0.0}%)",
            DummyMeterMode.TotalShare       => $"{FormatNumber(CombatTelemetryBus.TotalDamage / div)} DMG{tgtSuffix}",
            DummyMeterMode.PeakAndMax       => $"PK {FormatCompactNumber(CombatTelemetryBus.TotalPeakDps / div)} / MAX {FormatCompactNumber(CombatTelemetryBus.TotalMaxHit)}",
            DummyMeterMode.DebuffShred      => $"TOXYN×{CombatTelemetryBus.DebuffSnapshot.ToxynStacks} · PF×{CombatTelemetryBus.DebuffSnapshot.PrimordialStacks}",
            DummyMeterMode.RecordBenchmarks => CombatTelemetryBus.RecordState == BenchmarkRecordState.Recording
                ? $"REC {CombatTelemetryBus.RecordRemainingSeconds:0.0}s"
                : CombatTelemetryBus.RecordState == BenchmarkRecordState.Armed
                    ? "WAITING FOR HIT..."
                    : $"{CombatTelemetryBus.SavedBenchmarks.Count} SAVED",
            DummyMeterMode.PlayerStats      => $"CRIT ×{HelluviaDummySettings.EffectiveCritMultiplier:0.00} · {CombatTelemetryBus.DebuffSnapshot.ActiveDummies} DUMMY",
            _                               => FormatNumber(CombatTelemetryBus.TotalCurrentDps / div)
        };

        Utils.DrawBorderStringFourWay(sb, font, "TOTAL", x + 8f, y + 4f, TextPrimary, Color.Black, Vector2.Zero, 0.80f);

        bool recRunning = CombatTelemetryBus.RecordState != BenchmarkRecordState.Idle;
        string timerStr = recRunning
            ? (CombatTelemetryBus.RecordState == BenchmarkRecordState.Armed ? "ARMED" : $"REC {CombatTelemetryBus.RecordRemainingSeconds:0.0}s")
            : (CombatTelemetryBus.HasCombatData ? FormatTimer(CombatTelemetryBus.ElapsedSeconds) : "00:00.0");

        const float timerScale = 0.78f;
        Vector2 timerSz = font.MeasureString(timerStr) * timerScale;
        int timerPillX = x + 68;
        int timerPillW = (int)MathF.Ceiling(timerSz.X) + 20;
        Rectangle timerPill = new(timerPillX, y + 3, timerPillW, 20);
        Color timerColor = recRunning ? RecRose : (CombatTelemetryBus.IsCombatActive ? GoldAccent : TextMuted);
        sb.Draw(pixel, timerPill, recRunning ? new Color(34, 8, 22, 240) : new Color(14, 7, 18, 235));
        DrawBorder(sb, pixel, timerPill, Color.Lerp(BorderDark, timerColor, 0.65f), 1);

        float dotPulse = (recRunning || CombatTelemetryBus.IsCombatActive)
            ? (0.55f + 0.45f * MathF.Sin(Main.GlobalTimeWrappedHourly * (recRunning ? 12f : 8f)))
            : 0.45f;
        Color dotCol = recRunning ? RecRose : (CombatTelemetryBus.IsCombatActive ? CrimsonAccent : TextMuted);
        sb.Draw(pixel, new Rectangle(timerPill.X + 5, timerPill.Center.Y - 2, 4, 4), dotCol * dotPulse);
        Utils.DrawBorderStringFourWay(
            sb, font, timerStr,
            timerPill.X + 13f, timerPill.Y + 1f,
            timerColor, Color.Black, Vector2.Zero, timerScale);

        float maxValW = Math.Max(64f, totalRect.Right - 8f - (timerPill.Right + 8f));
        Vector2 valSz = font.MeasureString(totalValueText) * 0.82f;
        float valScale = valSz.X > maxValW ? 0.82f * (maxValW / Math.Max(1f, valSz.X)) : 0.82f;
        Vector2 finalValSz = font.MeasureString(totalValueText) * valScale;
        Utils.DrawBorderStringFourWay(
            sb, font, totalValueText,
            totalRect.Right - 8f - finalValSz.X, y + 4f,
            modeInfo.Accent, Color.Black, Vector2.Zero, valScale);

        // Вторая закреплённая строка: CRIT IMPACT
        Rectangle critRect = new(x, y + 28, w, 20);
        sb.Draw(pixel, critRect, new Color(26, 18, 12, 224));
        DrawBorder(sb, pixel, critRect, Color.Lerp(BorderDark, GoldAccent, 0.45f), 1);

        double maxTheoreticalCritShare = (HelluviaDummySettings.EffectiveCritMultiplier - 1.0) / HelluviaDummySettings.EffectiveCritMultiplier * 100.0;
        float critBarFrac = (float)Math.Clamp(CombatTelemetryBus.TotalCritSharePercent / Math.Max(10.0, maxTheoreticalCritShare), 0.0, 1.0);
        int critFillW = (int)((critRect.Width - 2) * critBarFrac);
        if (critFillW > 0)
            sb.Draw(pixel, new Rectangle(critRect.X + 1, critRect.Y + 1, critFillW, critRect.Height - 2), GoldAccent * 0.18f);

        string critLeft = HelluviaDummySettings.BonusCritDamagePercent != 0
            ? $"CRIT ×{HelluviaDummySettings.EffectiveCritMultiplier:0.00}"
            : "CRIT IMPACT";
        string critRight =
            $"+{FormatCompactNumber(CombatTelemetryBus.TotalCritBonusDps / div)} DPS{tgtSuffix} · " +
            $"{CombatTelemetryBus.TotalCritSharePercent:0.0}% dmg · " +
            $"{CombatTelemetryBus.TotalCritRatePercent:0.0}% CR";

        Utils.DrawBorderStringFourWay(sb, font, critLeft, critRect.X + 7f, critRect.Y + 2f, GoldAccent, Color.Black, Vector2.Zero, 0.66f);
        float cScale = 0.66f;
        float cW = font.MeasureString(critRight).X * cScale;
        float maxRightW = Math.Max(80f, critRect.Width - 96f);
        if (cW > maxRightW)
            cScale *= maxRightW / Math.Max(1f, cW);
        float finalCW = font.MeasureString(critRight).X * cScale;
        Utils.DrawBorderStringFourWay(sb, font, critRight, critRect.Right - 7f - finalCW, critRect.Y + 2f, new Color(255, 236, 178), Color.Black, Vector2.Zero, cScale);
    }

    // =========================================================================
    // ВКЛАДКА STAT: ЖИВОЙ ИНСПЕКТОР СКЕЙЛОВ ИГРОКА
    // =========================================================================
    private void DrawPlayerStatsInspector(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Player lp,
        Rectangle rect,
        Point mouse,
        int wheelDelta)
    {
        sb.Draw(pixel, rect, BgWell);
        DrawBorder(sb, pixel, rect, BorderDark, 1);

        DamageClass heldCls = !lp.HeldItem.IsAir ? lp.HeldItem.DamageType : DamageClass.Generic;
        DamageClass occultCls = ModContent.GetInstance<OccultDamageClass>();
        DamageClass daggerCls = ModContent.GetInstance<DaggerDamageClass>();

        var rows = new List<(string Left, string Right, Color Accent, bool Highlight)>(10);

        void AddClassRow(string name, DamageClass cls, Color col)
        {
            float dmgM = CombatTelemetryBus.EvaluatePlayerDamageMult(lp, cls);
            float spdM = CombatTelemetryBus.EvaluatePlayerSpeedMult(lp, cls);
            float crit = lp.GetTotalCritChance(cls);
            int pen = (int)lp.GetTotalArmorPenetration(cls);
            bool isHeld = !lp.HeldItem.IsAir && (heldCls == cls || heldCls.CountsAsClass(cls));
            string right = $"×{dmgM:0.00} · {crit:0}% CR · ×{spdM:0.00} SPD · +{pen} PEN";
            rows.Add((name, right, col, isHeld));
        }

        AddClassRow("Melee", DamageClass.Melee, new Color(245, 92, 92));
        AddClassRow("Ranged", DamageClass.Ranged, new Color(118, 224, 152));
        AddClassRow("Magic", DamageClass.Magic, new Color(168, 128, 255));
        AddClassRow("Summon", DamageClass.Summon, SummonCyan);
        AddClassRow("Occult", occultCls, new Color(255, 62, 118));
        AddClassRow("Dagger", daggerCls, new Color(255, 198, 96));

        var tp = lp.GetModPlayer<ToxynPlayer>();
        string toxCrit = tp.CanCrit ? $"CRIT {12 + tp.BonusCritChance * 100f:0}%" : "NO CRIT";
        rows.Add(("TOXYN Scales", $"×{tp.EffectiveDamageMultiplier:0.00} · Dur ×{tp.DurationMultiplier:0.00} · +{tp.BonusDefenseShred} Shred · {toxCrit}", AcidLime, tp.EffectiveDamageMultiplier > 1.001f || tp.BonusDefenseShred > 0));

        var pf = lp.GetModPlayer<PrimordialFlamePlayer>();
        rows.Add(("Primordial Flame", $"×{pf.DamageMultiplier:0.00} · Str ×{pf.PrimordialFlameStrength:0.00} · Dur ×{pf.DurationMultiplier:0.00}", FlameOrange, pf.DamageMultiplier > 1.001f || pf.PrimordialFlameStrength > 1.001f));

        var simP = lp.GetModPlayer<HelluviaDummySimPlayer>();
        string simStateTag = !HelluviaDummySettings.HasActivePlayerSimBuffs
            ? ""
            : (simP.SimBlockedByBoss ? " [BOSS OFF]"
                : simP.SimBlockedByEvent ? " [EVENT OFF]"
                : simP.SimBlockedByHostileNearby ? " [MOB NEAR]"
                : simP.SimAttackSpeedActive ? " [SPD ON]" : " [FAR]");
        string simStr = HelluviaDummySettings.HasActiveSimModifiers
            ? HelluviaDummySettings.FormatSimSummaryShort() + simStateTag
            : "OFF (0% DMG · 0% SPD · 0 PEN · 0% CR · 0% CD)";
        var accMods = lp.GetModPlayer<AccessoryCombatModifiersPlayer>();
        var wb = lp.GetModPlayer<WitchbloodPlayer>();
        if (accMods.CritDamageBonus != 0f || accMods.MovementHandlingBonus != 0f || accMods.EffectiveWeaponSkillCdr > 0f)
        {
            rows.Add((
                "Accessory Mods",
                $"CD {accMods.CritDamageBonus * 100f:+0.0;-0.0;0.0}% · SkillCDR {accMods.EffectiveWeaponSkillCdr * 100f:0.0}% · Move +{accMods.MovementHandlingBonus * 100f:0.0}%",
                new Color(200, 104, 255),
                true));
        }
        if (accMods.AttackRangeBonus > 0f || accMods.ProjectileSpeedBonus > 0f || accMods.ProjectileSizeBonus > 0f)
        {
            rows.Add((
                "Reach & Proj",
                $"Range +{accMods.AttackRangeBonus * 100f:0.0}% · ProjSpd +{accMods.ProjectileSpeedBonus * 100f:0.0}% · Size +{accMods.ProjectileSizeBonus * 100f:0.0}%",
                new Color(56, 232, 200),
                true));
        }
        if (accMods.PotionEfficiencyBonus > 0f || accMods.PotionCooldownReduction > 0f)
        {
            rows.Add((
                "Potion Mods",
                $"Eff +{accMods.PotionEfficiencyBonus * 100f:0.0}% · PotionCD -{accMods.PotionCooldownReduction * 100f:0.0}%",
                new Color(255, 138, 212),
                true));
        }
        if (wb.HasEquippedBelt)
            rows.Add(("Witchblood", wb.FormatCompactSummary(), new Color(242, 68, 96), true));

        rows.Add(("Dummy SIM", simStr, SimAmber, HelluviaDummySettings.HasActiveSimModifiers));

        const int statRowH = 22;
        const int statGap = 3;
        int capacity = Math.Max(1, (rect.Height - 8) / (statRowH + statGap));
        if (rect.Contains(mouse) && wheelDelta != 0)
            _scrollOffset = CodexLayout.Scroll(_scrollOffset, wheelDelta, rows.Count, capacity);
        else
            _scrollOffset = Math.Clamp(_scrollOffset, 0, Math.Max(0, rows.Count - capacity));

        int visible = Math.Min(capacity, rows.Count - _scrollOffset);
        for (int i = 0; i < visible; i++)
        {
            var r = rows[_scrollOffset + i];
            Rectangle rr = new(rect.X + 6, rect.Y + 5 + i * (statRowH + statGap), rect.Width - 12, statRowH);
            sb.Draw(pixel, rr, r.Highlight ? Color.Lerp(BgRow, r.Accent, 0.16f) : BgRow);
            sb.Draw(pixel, new Rectangle(rr.X, rr.Y, 3, rr.Height), r.Accent);
            if (r.Highlight)
                DrawBorder(sb, pixel, rr, Color.Lerp(BorderDark, r.Accent, 0.55f), 1);

            Utils.DrawBorderStringFourWay(sb, font, r.Left, rr.X + 7, rr.Y + 2, r.Highlight ? Color.White : TextPrimary, Color.Black, Vector2.Zero, 0.66f);

            float maxRightW = Math.Max(60f, rr.Width - 108f);
            float rs = 0.64f;
            float rw = font.MeasureString(r.Right).X * rs;
            if (rw > maxRightW)
                rs *= maxRightW / Math.Max(1f, rw);
            float finalRw = font.MeasureString(r.Right).X * rs;
            Utils.DrawBorderStringFourWay(sb, font, r.Right, rr.Right - 6 - finalRw, rr.Y + 3, r.Accent, Color.Black, Vector2.Zero, rs);
        }

        if (rows.Count > capacity)
        {
            float frac = capacity / (float)rows.Count;
            int thumbH = Math.Max(14, (int)((rect.Height - 8) * frac));
            float posFrac = _scrollOffset / (float)Math.Max(1, rows.Count - capacity);
            int thumbY = rect.Y + 4 + (int)((rect.Height - 8 - thumbH) * posFrac);
            sb.Draw(pixel, new Rectangle(rect.Right - 3, thumbY, 2, thumbH), SummonCyan * 0.85f);
        }
    }

    // =========================================================================
    // ВКЛАДКА REC: ЗАПИСЬ ЗАМЕРОВ, СРАВНЕНИЕ И КНОПКА COPY
    // =========================================================================
    private void DrawRecordBenchmarksPanel(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Rectangle rect,
        Point mouse,
        bool leftClick,
        int wheelDelta)
    {
        sb.Draw(pixel, rect, BgWell);
        DrawBorder(sb, pixel, rect, BorderDark, 1);

        int ctrlY = rect.Y + 5;
        int ctrlX = rect.X + 6;
        int ctrlW = rect.Width - 12;

        bool isIdle = CombatTelemetryBus.RecordState == BenchmarkRecordState.Idle;
        int clearW = 42;
        int durW = 36;
        int startW = Math.Max(90, ctrlW - clearW - durW - 8);

        Rectangle startBtn = new(ctrlX, ctrlY, startW, 24);
        Rectangle durBtn = new(startBtn.Right + 4, ctrlY, durW, 24);
        Rectangle clearBtn = new(durBtn.Right + 4, ctrlY, clearW, 24);

        string startText = CombatTelemetryBus.RecordState switch
        {
            BenchmarkRecordState.Armed     => "CANCEL (HIT DUMMY TO START)",
            BenchmarkRecordState.Recording => $"STOP ({CombatTelemetryBus.RecordRemainingSeconds:0.0}s LEFT)",
            _                              => $"START {CombatTelemetryBus.RecordDurationSeconds}s RECORD"
        };

        bool startHover = startBtn.Contains(mouse);
        sb.Draw(pixel, startBtn, isIdle
            ? (startHover ? new Color(68, 18, 40, 240) : new Color(46, 12, 28, 232))
            : new Color(64, 14, 34, 240));
        if (CombatTelemetryBus.RecordState == BenchmarkRecordState.Recording)
        {
            int fillW = (int)((startBtn.Width - 2) * CombatTelemetryBus.RecordProgress01);
            if (fillW > 0)
                sb.Draw(pixel, new Rectangle(startBtn.X + 1, startBtn.Y + 1, fillW, startBtn.Height - 2), RecRose * 0.42f);
        }
        DrawBorder(sb, pixel, startBtn, isIdle ? (startHover ? RecRose : Color.Lerp(BorderDark, RecRose, 0.65f)) : RecRose, 1);

        float stScale = 0.68f;
        float stW = font.MeasureString(startText).X * stScale;
        if (stW > startBtn.Width - 10)
            stScale *= (startBtn.Width - 10f) / Math.Max(1f, stW);
        Vector2 stSz = font.MeasureString(startText) * stScale;
        Utils.DrawBorderStringFourWay(
            sb, font, startText,
            startBtn.Center.X - stSz.X * 0.5f, startBtn.Center.Y - stSz.Y * 0.5f + 1f,
            Color.White, Color.Black, Vector2.Zero, stScale);

        if (startHover)
        {
            _hoverTooltip = isIdle
                ? $"Clear dummy debuffs and arm a {CombatTelemetryBus.RecordDurationSeconds}s DPS benchmark.\nTimer starts automatically on your first hit."
                : "Cancel active benchmark recording.";
            if (leftClick)
            {
                if (isIdle)
                {
                    CombatTelemetryBus.ArmBenchmarkRecord(CombatTelemetryBus.RecordDurationSeconds);
                    SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.22f, Volume = 0.75f });
                }
                else
                {
                    CombatTelemetryBus.CancelBenchmarkRecord();
                    SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.22f, Volume = 0.72f });
                }
            }
        }

        if (DrawMiniButton(sb, pixel, font, durBtn, $"{CombatTelemetryBus.RecordDurationSeconds}s", mouse, leftClick, false, GoldAccent,
            "Cycle benchmark recording duration (5s / 10s / 15s / 30s)"))
        {
            int nextIdx = 0;
            for (int d = 0; d < RecordDurations.Length; d++)
            {
                if (RecordDurations[d] == CombatTelemetryBus.RecordDurationSeconds)
                {
                    nextIdx = (d + 1) % RecordDurations.Length;
                    break;
                }
            }
            CombatTelemetryBus.RecordDurationSeconds = RecordDurations[nextIdx];
            SaveLayoutNow();
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.08f, Volume = 0.65f });
        }

        if (DrawMiniButton(sb, pixel, font, clearBtn, "CLR", mouse, leftClick, false, CrimsonAccent,
            "Clear all saved benchmark recordings"))
        {
            CombatTelemetryBus.ClearAllSavedBenchmarks();
            _scrollOffset = 0;
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.25f, Volume = 0.72f });
        }

        Rectangle listArea = new(rect.X + 4, startBtn.Bottom + 6, rect.Width - 8, Math.Max(20, rect.Bottom - startBtn.Bottom - 10));
        IReadOnlyList<BenchmarkRecord> records = CombatTelemetryBus.SavedBenchmarks;

        if (records.Count == 0)
        {
            string hint = CombatTelemetryBus.RecordState == BenchmarkRecordState.Armed
                ? "Armed! Strike the dummy to begin recording..."
                : "No saved runs yet. Click START 10s RECORD to benchmark.";
            float hScale = 0.68f;
            float hw = font.MeasureString(hint).X * hScale;
            if (hw > listArea.Width - 12)
                hScale *= (listArea.Width - 12f) / Math.Max(1f, hw);
            Vector2 hsz = font.MeasureString(hint) * hScale;
            Utils.DrawBorderStringFourWay(
                sb, font, hint,
                listArea.Center.X - hsz.X * 0.5f, listArea.Center.Y - hsz.Y * 0.5f,
                CombatTelemetryBus.RecordState == BenchmarkRecordState.Armed ? RecRose : TextMuted,
                Color.Black, Vector2.Zero, hScale);
            return;
        }

        double maxAvgDps = 1.0;
        BenchmarkRecord? baseline = null;
        for (int i = 0; i < records.Count; i++)
        {
            if (records[i].AvgDps > maxAvgDps)
                maxAvgDps = records[i].AvgDps;
            if (records[i].Id == CombatTelemetryBus.BaselineBenchmarkId)
                baseline = records[i];
        }
        baseline ??= records[records.Count - 1];

        int capacity = Math.Max(1, listArea.Height / (RecRowHeight + RowGap));
        if (listArea.Contains(mouse) && wheelDelta != 0)
            _scrollOffset = CodexLayout.Scroll(_scrollOffset, wheelDelta, records.Count, capacity);
        else
            _scrollOffset = Math.Clamp(_scrollOffset, 0, Math.Max(0, records.Count - capacity));

        int visible = Math.Min(capacity, records.Count - _scrollOffset);
        int deleteId = -1;

        for (int i = 0; i < visible; i++)
        {
            BenchmarkRecord r = records[_scrollOffset + i];
            bool isBase = r.Id == baseline.Id;
            Rectangle rr = new(listArea.X, listArea.Y + i * (RecRowHeight + RowGap), listArea.Width, RecRowHeight);
            Rectangle delBtn = new(rr.Right - 19, rr.Y + 4, 15, 15);
            Rectangle copyBtn = new(delBtn.X - 30, rr.Y + 4, 27, 15);
            bool hoverDel = delBtn.Contains(mouse);
            bool hoverCopy = copyBtn.Contains(mouse);
            bool hoverRow = rr.Contains(mouse) && !hoverDel && !hoverCopy;

            sb.Draw(pixel, rr, isBase ? new Color(30, 18, 36, 232) : (hoverRow ? new Color(34, 18, 42, 230) : BgRow));

            float barFrac = (float)Math.Clamp(r.AvgDps / maxAvgDps, 0.03, 1.0);
            int barW = (int)((rr.Width - 2) * barFrac);
            Color barCol = isBase ? GoldAccent : r.PrimarySource.AccentColor;
            sb.Draw(pixel, new Rectangle(rr.X + 1, rr.Y + 1, barW, rr.Height - 2), barCol * (hoverRow ? 0.28f : 0.18f));
            sb.Draw(pixel, new Rectangle(rr.X + 1, rr.Y + 1, 3, rr.Height - 2), barCol);
            DrawBorder(sb, pixel, rr, isBase ? Color.Lerp(BorderDark, GoldAccent, 0.65f) : BorderDark, 1);

            Rectangle iconBox = new(rr.X + 6, rr.Y + 8, 22, 22);
            DrawSourceIcon(sb, r.PrimarySource, iconBox);

            string diffStr;
            Color diffCol;
            if (isBase)
            {
                diffStr = "BASE";
                diffCol = GoldAccent;
            }
            else if (baseline.AvgDps > 0.01)
            {
                double pct = (r.AvgDps - baseline.AvgDps) * 100.0 / baseline.AvgDps;
                diffStr = $"{pct:+0.0;-0.0;0.0}%";
                diffCol = pct >= 0.05 ? AcidLime : (pct <= -0.05 ? CrimsonAccent : TextMuted);
            }
            else
            {
                diffStr = "";
                diffCol = TextMuted;
            }

            string dpsTxt = $"{FormatNumber(r.AvgDps)} DPS";
            float dpsW = font.MeasureString(dpsTxt).X * 0.70f;
            float diffW = string.IsNullOrEmpty(diffStr) ? 0f : (font.MeasureString(diffStr).X * 0.64f + 5f);
            float rightEdge = copyBtn.X - 5f;

            if (!string.IsNullOrEmpty(diffStr))
                Utils.DrawBorderStringFourWay(sb, font, diffStr, rightEdge - diffW + 5f, rr.Y + 3f, diffCol, Color.Black, Vector2.Zero, 0.64f);

            Utils.DrawBorderStringFourWay(sb, font, dpsTxt, rightEdge - diffW - dpsW, rr.Y + 2f, new Color(255, 132, 144), Color.Black, Vector2.Zero, 0.70f);

            float maxLabelW = Math.Max(42f, (rightEdge - diffW - dpsW) - (iconBox.Right + 10f));
            string topLabel = TruncateToWidth(font, r.Label, maxLabelW, 0.68f);
            Utils.DrawBorderStringFourWay(sb, font, topLabel, iconBox.Right + 6f, rr.Y + 2f, TextPrimary, Color.Black, Vector2.Zero, 0.68f);

            string simTag = string.IsNullOrEmpty(r.SimSummary) ? "" : $" · SIM({r.SimSummary})";
            string subLine = $"N/M {FormatCompactNumber(r.NoModDps)} · CR {r.CritRatePercent:0}% (+{FormatCompactNumber(r.CritBonusDps)}) · {r.TargetPresetShort}{simTag}";
            float subScale = 0.56f;
            float subW = font.MeasureString(subLine).X * subScale;
            float maxSubW = rr.Right - (iconBox.Right + 10f);
            if (subW > maxSubW)
                subScale *= maxSubW / Math.Max(1f, subW);
            Utils.DrawBorderStringFourWay(sb, font, subLine, iconBox.Right + 6f, rr.Y + 20f, string.IsNullOrEmpty(r.SimSummary) ? TextMuted : Color.Lerp(TextMuted, SimAmber, 0.45f), Color.Black, Vector2.Zero, subScale);

            // Кнопка COPY
            bool isCopied = _copiedRecordId == r.Id && _copiedToastTicks > 0;
            sb.Draw(pixel, copyBtn, isCopied ? new Color(22, 68, 28, 240) : (hoverCopy ? new Color(36, 56, 78, 240) : new Color(22, 12, 26, 215)));
            DrawBorder(sb, pixel, copyBtn, isCopied ? AcidLime : (hoverCopy ? SummonCyan : BorderDark), 1);
            string cpyLbl = isCopied ? "OK" : "CPY";
            Vector2 cpySz = font.MeasureString(cpyLbl) * 0.54f;
            Utils.DrawBorderStringFourWay(sb, font, cpyLbl, copyBtn.Center.X - cpySz.X * 0.5f, copyBtn.Y + 1f, isCopied ? AcidLime : (hoverCopy ? Color.White : TextMuted), Color.Black, Vector2.Zero, 0.54f);

            // Кнопка удаления
            sb.Draw(pixel, delBtn, hoverDel ? new Color(96, 18, 36, 240) : new Color(24, 10, 20, 210));
            DrawBorder(sb, pixel, delBtn, hoverDel ? CrimsonAccent : BorderDark, 1);
            Utils.DrawBorderStringFourWay(sb, font, "x", delBtn.X + 4f, delBtn.Y - 2f, hoverDel ? Color.White : TextMuted, Color.Black, Vector2.Zero, 0.60f);

            if (hoverCopy)
            {
                _hoverTooltip = $"Copy benchmark summary to clipboard:\n{r.FormatClipboardLine()}";
                if (leftClick)
                {
                    try
                    {
                        Platform.Get<IClipboard>().Value = r.FormatClipboardLine();
                    }
                    catch { }
                    _copiedRecordId = r.Id;
                    _copiedToastTicks = 90;
                    SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.28f, Volume = 0.7f });
                }
            }
            else if (hoverDel)
            {
                _hoverTooltip = $"Delete benchmark {r.Label}";
                if (leftClick)
                    deleteId = r.Id;
            }
            else if (hoverRow)
            {
                string simHover = string.IsNullOrEmpty(r.SimSummary) ? "" : $"\nSIM Modifiers: {r.SimSummary}";
                string tip =
                    $"{r.Label} ({r.DurationSeconds:0}s · Target {r.TargetDefense} DEF / {r.TargetDrPercent}% DR · {r.DummyCount}x){simHover}\n" +
                    $"Avg DPS: {FormatNumber(r.AvgDps)} | No-Mod: {FormatNumber(r.NoModDps)} | Peak: {FormatNumber(r.PeakDps)}\n" +
                    $"Crit Impact: +{FormatNumber(r.CritBonusDps)} DPS ({r.CritSharePercent:0.0}% dmg · {r.CritRatePercent:0.0}% CR)\n" +
                    $"Total: {FormatNumber(r.TotalDamage)} · Debuff Share: {r.DebuffSharePercent:0.0}% · Max Hit: {FormatNumber(r.MaxHit)}";

                if (r.TopSources.Length > 0)
                {
                    tip += "\n--- Sources ---";
                    for (int s = 0; s < r.TopSources.Length; s++)
                    {
                        BenchmarkSourceBreakdown bs = r.TopSources[s];
                        tip += $"\n{s + 1}. {bs.Key.DisplayName}: {FormatNumber(bs.AvgDps)} DPS ({bs.SharePercent:0.0}%) | N/M {FormatNumber(bs.NoModDps)}";
                    }
                }
                tip += "\nLMB: Set as comparison BASE";
                _hoverTooltip = tip;

                if (leftClick)
                {
                    CombatTelemetryBus.BaselineBenchmarkId = r.Id;
                    SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.16f, Volume = 0.68f });
                }
            }
        }

        if (deleteId >= 0)
        {
            CombatTelemetryBus.DeleteBenchmarkRecord(deleteId);
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.2f, Volume = 0.65f });
        }

        if (records.Count > capacity)
        {
            float frac = capacity / (float)records.Count;
            int thumbH = Math.Max(14, (int)((listArea.Height - 4) * frac));
            float posFrac = _scrollOffset / (float)Math.Max(1, records.Count - capacity);
            int thumbY = listArea.Y + 2 + (int)((listArea.Height - 4 - thumbH) * posFrac);
            sb.Draw(pixel, new Rectangle(listArea.Right - 2, thumbY, 2, thumbH), RecRose * 0.85f);
        }
    }

    private void DrawSourceList(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Rectangle listRect,
        Point mouse,
        int wheelDelta,
        ModeTabInfo modeInfo)
    {
        sb.Draw(pixel, listRect, BgWell);
        DrawBorder(sb, pixel, listRect, BorderDark, 1);

        IReadOnlyList<TelemetrySourceMetrics> sorted = CombatTelemetryBus.GetSortedSources((a, b) =>
            GetMetricSortValue(b, _mode).CompareTo(GetMetricSortValue(a, _mode)));

        int capacity = Math.Max(1, (listRect.Height - 6) / (RowHeight + RowGap));
        if (listRect.Contains(mouse) && wheelDelta != 0)
            _scrollOffset = CodexLayout.Scroll(_scrollOffset, wheelDelta, sorted.Count, capacity);
        else
            _scrollOffset = Math.Clamp(_scrollOffset, 0, Math.Max(0, sorted.Count - capacity));

        if (sorted.Count == 0)
        {
            string empty = "Strike the Helluvia Dummy to record DPS";
            Vector2 esz = font.MeasureString(empty) * 0.72f;
            Utils.DrawBorderStringFourWay(
                sb, font, empty,
                listRect.Center.X - esz.X * 0.5f, listRect.Center.Y - esz.Y * 0.5f,
                TextMuted, Color.Black, Vector2.Zero, 0.72f);
            return;
        }

        double div = CombatTelemetryBus.DisplayTargetDivisor;
        double topVal = Math.Max(0.001, GetMetricSortValue(sorted[0], _mode));
        int visibleCount = Math.Min(capacity, sorted.Count - _scrollOffset);

        for (int i = 0; i < visibleCount; i++)
        {
            TelemetrySourceMetrics m = sorted[_scrollOffset + i];
            Rectangle rowRect = new(
                listRect.X + 4,
                listRect.Y + 4 + i * (RowHeight + RowGap),
                listRect.Width - 8,
                RowHeight);

            bool rowHover = rowRect.Contains(mouse);
            sb.Draw(pixel, rowRect, rowHover ? new Color(36, 20, 44, 232) : BgRow);

            double val = GetMetricSortValue(m, _mode);
            float barFrac = (float)Math.Clamp(val / topVal, 0.02, 1.0);
            int barW = (int)((rowRect.Width - 2) * barFrac);

            bool isZeroWindow = (_mode == DummyMeterMode.CurrentDps && m.CurrentDps <= 0.01)
                || (_mode == DummyMeterMode.NoModifiersDps && m.NoModDps <= 0.01)
                || (_mode == DummyMeterMode.CritImpact && m.CritBonusDps <= 0.01);

            Color barColor = _mode == DummyMeterMode.CritImpact ? GoldAccent : m.Key.AccentColor;
            float barAlpha = isZeroWindow ? 0.08f : (rowHover ? 0.34f : 0.24f);
            sb.Draw(pixel, new Rectangle(rowRect.X + 1, rowRect.Y + 1, isZeroWindow ? 0 : barW, rowRect.Height - 2), barColor * barAlpha);
            sb.Draw(pixel, new Rectangle(rowRect.X + 1, rowRect.Y + 1, 3, rowRect.Height - 2), isZeroWindow ? barColor * 0.35f : barColor);

            Rectangle iconBox = new(rowRect.X + 6, rowRect.Y + 3, 22, 22);
            DrawSourceIcon(sb, m.Key, iconBox);

            string rightText = FormatRowMetric(m, _mode, div);
            float rightScale = 0.74f;
            float rightW = font.MeasureString(rightText).X * rightScale;
            Color numColor = isZeroWindow
                ? TextMuted * 0.72f
                : (_mode == DummyMeterMode.CritImpact ? GoldAccent : (m.Key.IsSummon ? SummonCyan : new Color(255, 118, 128)));
            Utils.DrawBorderStringFourWay(
                sb, font, rightText,
                rowRect.Right - 7f - rightW, rowRect.Y + 5f,
                numColor,
                Color.Black, Vector2.Zero, rightScale);

            float maxNameW = Math.Max(40f, rowRect.Width - 36f - rightW - 14f);
            string label = TruncateToWidth(font, m.Key.DisplayName, maxNameW, 0.72f);
            Utils.DrawBorderStringFourWay(
                sb, font, label,
                iconBox.Right + 6f, rowRect.Y + 5f,
                isZeroWindow ? TextMuted : TextPrimary, Color.Black, Vector2.Zero, 0.72f);

            if (rowHover)
            {
                double shareAll = CombatTelemetryBus.TotalDamage > 0.001 ? (m.TotalDamage * 100.0 / CombatTelemetryBus.TotalDamage) : 0.0;
                _hoverTooltip =
                    $"{m.Key.DisplayName}\n" +
                    $"Current DPS: {FormatNumber(m.CurrentDps / div)} | Avg DPS: {FormatNumber(m.AvgDps / div)}\n" +
                    $"No-Mod DPS: {FormatNumber(m.NoModDps / div)} (Scale ×{m.ScaleRatio:0.00})\n" +
                    $"Crit Impact: +{FormatNumber(m.CritBonusDps / div)} DPS ({m.CritShareOfSourcePercent:0.0}% of source · {m.CritRatePercent:0.0}% CR)\n" +
                    $"Total: {FormatNumber(m.TotalDamage / div)} ({shareAll:0.0}%) · Hits: {m.TotalHits} · Max: {FormatNumber(m.MaxHit)}";
            }
        }

        if (sorted.Count > capacity)
        {
            float frac = capacity / (float)sorted.Count;
            int thumbH = Math.Max(14, (int)((listRect.Height - 8) * frac));
            float posFrac = _scrollOffset / (float)Math.Max(1, sorted.Count - capacity);
            int thumbY = listRect.Y + 4 + (int)((listRect.Height - 8 - thumbH) * posFrac);
            sb.Draw(pixel, new Rectangle(listRect.Right - 3, thumbY, 2, thumbH), modeInfo.Accent * 0.85f);
        }
    }

    private void DrawDebuffShredMonitor(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, Rectangle rect)
    {
        sb.Draw(pixel, rect, BgWell);
        DrawBorder(sb, pixel, rect, BorderDark, 1);

        var snap = CombatTelemetryBus.DebuffSnapshot;
        int x = rect.X + 8;
        int y = rect.Y + 8;
        int w = rect.Width - 16;

        void DrawInfoRow(string left, string right, Color col)
        {
            if (y + 22 > rect.Bottom - 4)
                return;
            Rectangle r = new(x, y, w, 22);
            sb.Draw(pixel, r, BgRow);
            sb.Draw(pixel, new Rectangle(r.X, r.Y, 3, r.Height), col);
            Utils.DrawBorderStringFourWay(sb, font, left, r.X + 8, r.Y + 2, TextPrimary, Color.Black, Vector2.Zero, 0.70f);
            float rw = font.MeasureString(right).X * 0.72f;
            Utils.DrawBorderStringFourWay(sb, font, right, r.Right - 7 - rw, r.Y + 2, col, Color.Black, Vector2.Zero, 0.72f);
            y += 26;
        }

        DrawInfoRow("TOXYN Stacks / Shred", $"×{snap.ToxynStacks}  (-{snap.ToxynDefenseShred} DEF)", AcidLime);
        DrawInfoRow("Primordial Flame / Shred", $"×{snap.PrimordialStacks}  (-{snap.PrimordialPercentShred * 100f:0.0}% DEF/DR)", FlameOrange);
        DrawInfoRow("Brimstone Resonance", $"×{snap.BrimstoneResonanceStacks}  (+{snap.BrimstoneResonanceStacks * 6}% Bell)", CrimsonAccent);
        DrawInfoRow("Effective Target Armor", $"{snap.EffectiveDefense} / {HelluviaDummySettings.Defense} DEF", new Color(118, 224, 255));
        DrawInfoRow("Effective Target DR", $"{snap.EffectiveDrPercent:0.0}% / {HelluviaDummySettings.DamageReductionPercent}% DR", GoldAccent);
    }

    private void DrawSparkline(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, Rectangle rect)
    {
        sb.Draw(pixel, rect, new Color(8, 4, 11, 232));
        DrawBorder(sb, pixel, rect, BorderDark, 1);

        float maxVal = 10f;
        for (int i = 0; i < CombatTelemetryBus.SparklineCount; i++)
        {
            if (CombatTelemetryBus.SparkTotalDps[i] > maxVal)
                maxVal = CombatTelemetryBus.SparkTotalDps[i];
        }

        int n = CombatTelemetryBus.SparklineCount;
        float stepX = (rect.Width - 4f) / Math.Max(1, n - 1);
        int cursor = CombatTelemetryBus.SparkCursor;

        for (int i = 0; i < n; i++)
        {
            int idx = (cursor + i) % n;
            int px = rect.X + 2 + (int)(i * stepX);
            int colW = Math.Max(1, (int)MathF.Ceiling(stepX));

            float tot = CombatTelemetryBus.SparkTotalDps[idx];
            float deb = CombatTelemetryBus.SparkDebuffDps[idx];
            float crt = CombatTelemetryBus.SparkCritDps[idx];

            if (tot > 0.1f)
            {
                int hTot = Math.Max(1, (int)((rect.Height - 4) * Math.Clamp(tot / maxVal, 0f, 1f)));
                sb.Draw(pixel, new Rectangle(px, rect.Bottom - 2 - hTot, colW, hTot), CrimsonAccent * 0.42f);
                sb.Draw(pixel, new Rectangle(px, rect.Bottom - 2 - hTot, colW, 1), CrimsonAccent);
            }
            if (crt > 0.1f)
            {
                int hCrt = Math.Max(1, (int)((rect.Height - 4) * Math.Clamp(crt / maxVal, 0f, 1f)));
                sb.Draw(pixel, new Rectangle(px, rect.Bottom - 2 - hCrt, colW, 1), GoldAccent * 0.90f);
            }
            if (deb > 0.1f)
            {
                int hDeb = Math.Max(1, (int)((rect.Height - 4) * Math.Clamp(deb / maxVal, 0f, 1f)));
                sb.Draw(pixel, new Rectangle(px, rect.Bottom - 2 - hDeb, colW, 1), AcidLime * 0.92f);
            }
        }

        Utils.DrawBorderStringFourWay(sb, font, "15s", rect.X + 4, rect.Y + 1, TextMuted * 0.8f, Color.Black, Vector2.Zero, 0.54f);
    }

    // =========================================================================
    // НИЖНЯЯ СЕКЦИЯ CFG: ПОДВКЛАДКИ [TARGET] И [SIM]
    // =========================================================================
    private void DrawConfigSection(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Player lp,
        Rectangle rect,
        Point mouse,
        bool leftClick,
        bool rightClick,
        bool shift)
    {
        sb.Draw(pixel, rect, new Color(16, 9, 21, 232));
        DrawBorder(sb, pixel, rect, BorderDark, 1);

        int x = rect.X + 6;
        int y = rect.Y + 4;
        int w = rect.Width - 12;

        // Верхняя полоска подвкладок: TARGET | SIM | ATK  +  [- Nx +] [ALL/1T] [SPD]
        Rectangle tabTarget = new(x, y, 54, 18);
        Rectangle tabSim = new(tabTarget.Right + 3, y, 42, 18);
        Rectangle tabAtk = new(tabSim.Right + 3, y, 42, 18);
        bool simActive = HelluviaDummySettings.HasActiveSimModifiers;
        bool atkActive = HelluviaDummySettings.AttackEnabled;

        if (DrawMiniButton(sb, pixel, font, tabTarget, "TARGET", mouse, leftClick, _configSubTab == 0, SummonCyan,
            "Configure Dummy Defense, DR%, Boss Presets & Dummy Count"))
        {
            _configSubTab = 0;
            SaveLayoutNow();
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.05f, Volume = 0.65f });
        }

        if (DrawMiniButton(sb, pixel, font, tabSim, simActive ? "SIM*" : "SIM", mouse, leftClick, _configSubTab == 1 || simActive, SimAmber,
            "Simulate +DMG% (0..90), +ATK SPD% (0..90), +PEN, +CR%, +CD%"))
        {
            _configSubTab = 1;
            SaveLayoutNow();
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.10f, Volume = 0.65f });
        }

        if (DrawMiniButton(sb, pixel, font, tabAtk, atkActive ? "ATK*" : "ATK", mouse, leftClick, _configSubTab == 2 || atkActive, CrimsonAccent,
            "Configure Dummy projectile attacks against player & Dormant toggle"))
        {
            _configSubTab = 2;
            SaveLayoutNow();
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.12f, Volume = 0.65f });
        }

        Rectangle spdBtn = new(rect.Right - 6 - 34, y, 34, 18);
        Rectangle tgtModeBtn = new(spdBtn.X - 40, y, 37, 18);
        Rectangle dmyPlus = new(tgtModeBtn.X - 22, y, 18, 18);
        Rectangle dmyCountBox = new(dmyPlus.X - 22, y, 20, 18);
        Rectangle dmyMinus = new(dmyCountBox.X - 20, y, 18, 18);

        if (DrawMiniButton(sb, pixel, font, spdBtn, "SPD", mouse, leftClick, HelluviaDummySettings.StripAttackSpeedInNoMod, SummonCyan,
            "In N/M DPS mode: also strip player Attack Speed bonuses"))
        {
            HelluviaDummySettings.StripAttackSpeedInNoMod = !HelluviaDummySettings.StripAttackSpeedInNoMod;
            SaveLayoutNow();
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.65f });
        }

        string tgtLbl = HelluviaDummySettings.PerTargetDpsMode ? "1-TGT" : "ALL";
        if (DrawMiniButton(sb, pixel, font, tgtModeBtn, tgtLbl, mouse, leftClick, HelluviaDummySettings.PerTargetDpsMode, GoldAccent,
            "Toggle AoE DPS display: ALL (sum across all dummies) vs 1-TGT (divided by dummy count)"))
        {
            HelluviaDummySettings.PerTargetDpsMode = !HelluviaDummySettings.PerTargetDpsMode;
            SaveLayoutNow();
            SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.65f });
        }

        if (dmyMinus.X > tabAtk.Right + 5)
        {
            int curDummies = CombatTelemetryBus.DebuffSnapshot.ActiveDummies;
            if (DrawStepButton(sb, pixel, font, dmyMinus, "-", mouse, leftClick, false, "Remove one active Helluvia Dummy"))
            {
                if (HelluviaDummySettings.RemoveLastDummy())
                    SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.15f, Volume = 0.65f });
            }

            sb.Draw(pixel, dmyCountBox, BgVoid);
            DrawBorder(sb, pixel, dmyCountBox, BorderDark, 1);
            string dTxt = $"{curDummies}x";
            Vector2 dSz = font.MeasureString(dTxt) * 0.60f;
            Utils.DrawBorderStringFourWay(sb, font, dTxt, dmyCountBox.Center.X - dSz.X * 0.5f, dmyCountBox.Y + 2, TextPrimary, Color.Black, Vector2.Zero, 0.60f);
            if (dmyCountBox.Contains(mouse))
                _hoverTooltip = $"Active Helluvia Dummies: {curDummies}/{HelluviaDummySettings.MaxActiveDummies}";

            if (DrawStepButton(sb, pixel, font, dmyPlus, "+", mouse, leftClick, false, "Spawn +1 Helluvia Dummy in a row (up to 5 for AoE testing)"))
            {
                if (HelluviaDummySettings.SpawnExtraDummyInRow(lp))
                    SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.18f, Volume = 0.65f });
            }
        }

        int bodyY = y + 23;
        if (_configSubTab == 0)
            DrawTargetConfigTab(sb, pixel, font, x, bodyY, w, mouse, leftClick, rightClick, shift);
        else if (_configSubTab == 1)
            DrawSimConfigTab(sb, pixel, font, lp, x, bodyY, w, mouse, leftClick, rightClick, shift);
        else
            DrawAttackConfigTab(sb, pixel, font, lp, x, bodyY, w, mouse, leftClick, rightClick, shift);
    }

    private void DrawTargetConfigTab(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        int x,
        int y,
        int w,
        Point mouse,
        bool leftClick,
        bool rightClick,
        bool shift)
    {
        int stepDef = rightClick ? 1 : (shift ? 25 : 5);
        int stepDr = rightClick ? 1 : (shift ? 15 : 5);

        Utils.DrawBorderStringFourWay(sb, font, "DEF", x, y + 2, new Color(162, 214, 255), Color.Black, Vector2.Zero, 0.68f);
        Rectangle defMinus = new(x + 30, y, 20, 20);
        Rectangle defValBox = new(defMinus.Right + 2, y, 40, 20);
        Rectangle defPlus = new(defValBox.Right + 2, y, 20, 20);

        if (DrawStepButton(sb, pixel, font, defMinus, "-", mouse, leftClick, rightClick, "Decrease Dummy Defense (LMB -5 | RMB -1 | Shift -25)"))
        {
            HelluviaDummySettings.AdjustDefense(-stepDef);
            SaveLayoutNow();
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.15f, Volume = 0.6f });
        }
        sb.Draw(pixel, defValBox, BgVoid);
        DrawBorder(sb, pixel, defValBox, BorderDark, 1);
        string defTxt = HelluviaDummySettings.Defense.ToString();
        Vector2 defSz = font.MeasureString(defTxt) * 0.70f;
        Utils.DrawBorderStringFourWay(sb, font, defTxt, defValBox.Center.X - defSz.X * 0.5f, defValBox.Y + 2, TextPrimary, Color.Black, Vector2.Zero, 0.70f);
        if (DrawStepButton(sb, pixel, font, defPlus, "+", mouse, leftClick, rightClick, "Increase Dummy Defense (LMB +5 | RMB +1 | Shift +25)"))
        {
            HelluviaDummySettings.AdjustDefense(stepDef);
            SaveLayoutNow();
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.15f, Volume = 0.6f });
        }

        int drStart = defPlus.Right + 14;
        Utils.DrawBorderStringFourWay(sb, font, "DR", drStart, y + 2, GoldAccent, Color.Black, Vector2.Zero, 0.68f);
        Rectangle drMinus = new(drStart + 22, y, 20, 20);
        Rectangle drValBox = new(drMinus.Right + 2, y, 42, 20);
        Rectangle drPlus = new(drValBox.Right + 2, y, 20, 20);

        if (DrawStepButton(sb, pixel, font, drMinus, "-", mouse, leftClick, rightClick, "Decrease Dummy DR% (LMB -5% | RMB -1% | Shift -15%)"))
        {
            HelluviaDummySettings.AdjustDrPercent(-stepDr);
            SaveLayoutNow();
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.15f, Volume = 0.6f });
        }
        sb.Draw(pixel, drValBox, BgVoid);
        DrawBorder(sb, pixel, drValBox, BorderDark, 1);
        string drTxt = $"{HelluviaDummySettings.DamageReductionPercent}%";
        Vector2 drSz = font.MeasureString(drTxt) * 0.68f;
        Utils.DrawBorderStringFourWay(sb, font, drTxt, drValBox.Center.X - drSz.X * 0.5f, drValBox.Y + 2, TextPrimary, Color.Black, Vector2.Zero, 0.68f);
        if (DrawStepButton(sb, pixel, font, drPlus, "+", mouse, leftClick, rightClick, "Increase Dummy DR% (LMB +5% | RMB +1% | Shift +15%)"))
        {
            HelluviaDummySettings.AdjustDrPercent(stepDr);
            SaveLayoutNow();
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.15f, Volume = 0.6f });
        }

        float rightInfoX = drPlus.Right + 10f;
        float rightAvail = (x + w) - rightInfoX;
        if (rightAvail >= 52f)
        {
            string pName = TruncateToWidth(font, HelluviaDummySettings.ActivePresetDisplayName, rightAvail, 0.60f);
            Utils.DrawBorderStringFourWay(sb, font, pName, rightInfoX, y + 3, TextMuted, Color.Black, Vector2.Zero, 0.60f);
        }

        int presetTop = y + 25;
        const int cols = 5;
        const int btnH = 22;
        const int gap = 4;
        int btnW = (w - gap * (cols - 1)) / cols;

        for (int i = 0; i < HelluviaDummySettings.Presets.Length; i++)
        {
            DummyBossPreset preset = HelluviaDummySettings.Presets[i];
            int row = i / cols;
            int col = i % cols;
            Rectangle pr = new(x + col * (btnW + gap), presetTop + row * (btnH + gap), btnW, btnH);
            bool active = HelluviaDummySettings.ActivePresetIndex == i;
            bool hover = pr.Contains(mouse);

            Color accent = preset.ShortLabel == "ML"
                ? new Color(102, 232, 212)
                : (row == 1 ? CrimsonAccent : new Color(172, 148, 214));

            sb.Draw(pixel, pr, active ? Color.Lerp(BgVoid, accent, 0.28f) : (hover ? BgTabHover : BgTabIdle));
            DrawBorder(sb, pixel, pr, active ? accent : (hover ? GoldAccent : BorderDark), 1);

            Vector2 lblSz = font.MeasureString(preset.ShortLabel) * 0.66f;
            Utils.DrawBorderStringFourWay(
                sb, font, preset.ShortLabel,
                pr.Center.X - lblSz.X * 0.5f, pr.Y + 3f,
                active ? Color.White : (hover ? GoldAccent : TextPrimary),
                Color.Black, Vector2.Zero, 0.66f);

            if (hover)
            {
                _hoverTooltip = $"Preset: {preset.FullName}\nSets Dummy to {preset.Defense} DEF & {preset.DamageReductionPercent}% DR";
                if (leftClick)
                {
                    HelluviaDummySettings.ApplyPreset(i);
                    SaveLayoutNow();
                    SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.18f, Volume = 0.72f });
                }
            }
        }
    }

    private void DrawCompactSpinner(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        int gx,
        int gy,
        int groupW,
        string lbl,
        string valTxt,
        Color lblCol,
        Point mouse,
        bool leftClick,
        bool rightClick,
        string tipMinus,
        string tipPlus,
        Action onMinus,
        Action onPlus)
    {
        const int lblW = 28;
        const int btnW = 18;
        int valW = Math.Max(30, groupW - lblW - btnW * 2 - 4);
        Utils.DrawBorderStringFourWay(sb, font, lbl, gx, gy + 3, lblCol, Color.Black, Vector2.Zero, 0.62f);

        Rectangle bMin = new(gx + lblW, gy, btnW, 20);
        Rectangle vBox = new(bMin.Right + 2, gy, valW, 20);
        Rectangle bPls = new(vBox.Right + 2, gy, btnW, 20);

        if (DrawStepButton(sb, pixel, font, bMin, "-", mouse, leftClick, rightClick, tipMinus))
        {
            onMinus();
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.15f, Volume = 0.6f });
        }
        sb.Draw(pixel, vBox, BgVoid);
        DrawBorder(sb, pixel, vBox, BorderDark, 1);
        float vs = 0.62f;
        float vw = font.MeasureString(valTxt).X * vs;
        if (vw > vBox.Width - 4)
            vs *= (vBox.Width - 4f) / Math.Max(1f, vw);
        Vector2 sz = font.MeasureString(valTxt) * vs;
        Utils.DrawBorderStringFourWay(sb, font, valTxt, vBox.Center.X - sz.X * 0.5f, vBox.Center.Y - sz.Y * 0.5f + 1f, TextPrimary, Color.Black, Vector2.Zero, vs);
        if (DrawStepButton(sb, pixel, font, bPls, "+", mouse, leftClick, rightClick, tipPlus))
        {
            onPlus();
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.15f, Volume = 0.6f });
        }
    }

    private void DrawSimConfigTab(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Player lp,
        int x,
        int y,
        int w,
        Point mouse,
        bool leftClick,
        bool rightClick,
        bool shift)
    {
        int stepDmgSpd = rightClick ? 1 : (shift ? 15 : 5);
        int stepPen = rightClick ? 1 : (shift ? 25 : 5);
        int stepCr = rightClick ? 1 : (shift ? 25 : 5);
        int stepCd = rightClick ? 5 : (shift ? 50 : 10);

        int groupGap = 6;
        int groupW = (w - groupGap * 2) / 3;

        // Строка 1: +DMG% (0..90) | +SPD% (0..90) | +PEN (0..200)
        DrawCompactSpinner(
            sb, pixel, font, x, y, groupW,
            "DMG", $"+{HelluviaDummySettings.BonusDamagePercent}%", CrimsonAccent,
            mouse, leftClick, rightClick,
            "Decrease simulated Damage% vs Dummy (LMB -5% | RMB -1% | Shift -15%)",
            "Increase simulated Damage% up to +90% STRICTLY vs Dummy (LMB +5% | RMB +1% | Shift +15%)",
            () => HelluviaDummySettings.AdjustBonusDamagePercent(-stepDmgSpd),
            () => HelluviaDummySettings.AdjustBonusDamagePercent(stepDmgSpd));

        DrawCompactSpinner(
            sb, pixel, font, x + groupW + groupGap, y, groupW,
            "SPD", $"+{HelluviaDummySettings.BonusAttackSpeedPercent}%", AcidLime,
            mouse, leftClick, rightClick,
            "Decrease simulated Attack Speed% (LMB -5% | RMB -1% | Shift -15%)",
            "Increase simulated Attack Speed% up to +90% in safe Dummy zone only (LMB +5% | RMB +1% | Shift +15%)",
            () => HelluviaDummySettings.AdjustBonusAttackSpeedPercent(-stepDmgSpd),
            () => HelluviaDummySettings.AdjustBonusAttackSpeedPercent(stepDmgSpd));

        DrawCompactSpinner(
            sb, pixel, font, x + (groupW + groupGap) * 2, y, groupW,
            "PEN", $"+{HelluviaDummySettings.BonusArmorPen}", SummonCyan,
            mouse, leftClick, rightClick,
            "Decrease simulated Armor Penetration (LMB -5 | RMB -1 | Shift -25)",
            "Increase simulated Armor Penetration against Dummy (LMB +5 | RMB +1 | Shift +25)",
            () => HelluviaDummySettings.AdjustBonusArmorPen(-stepPen),
            () => HelluviaDummySettings.AdjustBonusArmorPen(stepPen));

        // Строка 2: +CR% | +CD% | [RESET SIM]
        int row2Y = y + 25;
        string crStr = HelluviaDummySettings.CritForceMode == DummyCritForceMode.NeverCrit
            ? "0%"
            : (HelluviaDummySettings.CritForceMode == DummyCritForceMode.AlwaysCrit
                ? "100%"
                : $"{HelluviaDummySettings.BonusCritChancePercent:+0;-0;0}%");
        string cdStr = $"{HelluviaDummySettings.BonusCritDamagePercent:+0;-0;0}%";

        DrawCompactSpinner(
            sb, pixel, font, x, row2Y, groupW,
            "CR%", crStr, GoldAccent,
            mouse, leftClick, rightClick,
            "Decrease simulated Crit Chance against Dummy (LMB -5% | RMB -1% | Shift -25%)",
            "Increase simulated Crit Chance against Dummy (LMB +5% | RMB +1% | Shift +25%)",
            () => HelluviaDummySettings.AdjustBonusCritChance(-stepCr),
            () => HelluviaDummySettings.AdjustBonusCritChance(stepCr));

        DrawCompactSpinner(
            sb, pixel, font, x + groupW + groupGap, row2Y, groupW,
            "CD%", cdStr, SimAmber,
            mouse, leftClick, rightClick,
            "Decrease simulated Crit Damage against Dummy (LMB -10% | RMB -5% | Shift -50%)",
            "Increase simulated Crit Damage against Dummy (LMB +10% | RMB +5% | Shift +50%)",
            () => HelluviaDummySettings.AdjustBonusCritDamage(-stepCd),
            () => HelluviaDummySettings.AdjustBonusCritDamage(stepCd));

        Rectangle resetSimBtn = new(x + (groupW + groupGap) * 2, row2Y, w - (groupW + groupGap) * 2, 20);
        if (DrawMiniButton(sb, pixel, font, resetSimBtn, "RESET SIM", mouse, leftClick, false, CrimsonAccent,
            "Reset all simulated DMG%, SPD%, PEN, CR%, CD% and Crit Force to 0"))
        {
            HelluviaDummySettings.ResetSimModifiers();
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.22f, Volume = 0.70f });
        }

        // Строка 3: [NO CRIT (0%)] | [100% CRIT] | Статус SIM-ауры
        int row3Y = row2Y + 25;
        Rectangle noCritBtn = new(x, row3Y, groupW, 20);
        Rectangle allCritBtn = new(x + groupW + groupGap, row3Y, groupW, 20);
        Rectangle statusBox = new(x + (groupW + groupGap) * 2, row3Y, w - (groupW + groupGap) * 2, 20);

        if (DrawMiniButton(sb, pixel, font, noCritBtn, "NO CRIT (0%)", mouse, leftClick,
            HelluviaDummySettings.CritForceMode == DummyCritForceMode.NeverCrit, new Color(168, 178, 214),
            "Force 0% crits on Dummy to measure exact non-crit base DPS"))
        {
            HelluviaDummySettings.ToggleCritForceMode(DummyCritForceMode.NeverCrit);
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = -0.10f, Volume = 0.68f });
        }

        if (DrawMiniButton(sb, pixel, font, allCritBtn, "100% CRIT", mouse, leftClick,
            HelluviaDummySettings.CritForceMode == DummyCritForceMode.AlwaysCrit, GoldAccent,
            "Force 100% crits on Dummy to test Crit Damage scaling"))
        {
            HelluviaDummySettings.ToggleCritForceMode(DummyCritForceMode.AlwaysCrit);
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.16f, Volume = 0.68f });
        }

        var simPlayer = lp.GetModPlayer<HelluviaDummySimPlayer>();
        string stText;
        Color stCol;
        if (simPlayer.SimBlockedByBoss)
        {
            stText = "BOSS LOCKED";
            stCol = CrimsonAccent;
        }
        else if (simPlayer.SimBlockedByEvent)
        {
            stText = "EVENT PAUSED";
            stCol = CrimsonAccent;
        }
        else if (simPlayer.SimBlockedByHostileNearby)
        {
            stText = "MOB NEARBY";
            stCol = CrimsonAccent;
        }
        else if (HelluviaDummySettings.HasActivePlayerSimBuffs && !simPlayer.SimAttackSpeedActive)
        {
            stText = "MOVE CLOSER";
            stCol = TextMuted;
        }
        else if (HelluviaDummySettings.HasActiveSimModifiers)
        {
            stText = $"DUMMY SIM · ×{HelluviaDummySettings.EffectiveCritMultiplier:0.00}";
            stCol = SimAmber;
        }
        else
        {
            stText = "SIM IDLE";
            stCol = TextMuted;
        }

        sb.Draw(pixel, statusBox, BgVoid);
        DrawBorder(sb, pixel, statusBox, Color.Lerp(BorderDark, stCol, 0.5f), 1);
        float ss = 0.58f;
        float sw = font.MeasureString(stText).X * ss;
        if (sw > statusBox.Width - 6)
            ss *= (statusBox.Width - 6f) / Math.Max(1f, sw);
        Vector2 ssz = font.MeasureString(stText) * ss;
        Utils.DrawBorderStringFourWay(sb, font, stText, statusBox.Center.X - ssz.X * 0.5f, statusBox.Center.Y - ssz.Y * 0.5f + 1f, stCol, Color.Black, Vector2.Zero, ss);
    }

    private void DrawAttackConfigTab(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Player lp,
        int x,
        int y,
        int w,
        Point mouse,
        bool leftClick,
        bool rightClick,
        bool shift)
    {
        int groupGap = 6;
        int groupW = (w - groupGap * 2) / 3;

        // Строка 1: [ATTACK: ON/OFF] | [FIRE NOW] | [SLEEP ALL / WAKE ALL]
        Rectangle atkToggle = new(x, y, groupW, 21);
        Rectangle fireBtn = new(x + groupW + groupGap, y, groupW, 21);
        Rectangle sleepBtn = new(x + (groupW + groupGap) * 2, y, w - (groupW + groupGap) * 2, 21);

        bool atkOn = HelluviaDummySettings.AttackEnabled;
        if (DrawMiniButton(sb, pixel, font, atkToggle, atkOn ? "ATTACK: ON" : "ATTACK: OFF", mouse, leftClick, atkOn, CrimsonAccent,
            "Toggle active dummies firing hostile test projectiles at you (auto-pauses during bosses)"))
        {
            HelluviaDummySettings.AttackEnabled = !HelluviaDummySettings.AttackEnabled;
            float p = HelluviaDummySettings.AttackEnabled ? 0.18f : -0.18f;
            SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = p, Volume = 0.72f });
        }

        if (DrawMiniButton(sb, pixel, font, fireBtn, "FIRE NOW", mouse, leftClick, false, SimAmber,
            "Immediately fire one test projectile from every awake Helluvia Dummy"))
        {
            HelluviaDummyNPC.FireImmediateTestShotFromAllActive(lp);
        }

        bool allDormant = HelluviaDummyNPC.AreAllDummiesDormant();
        if (DrawMiniButton(sb, pixel, font, sleepBtn, allDormant ? "WAKE ALL" : "DORMANT ALL", mouse, leftClick, allDormant, new Color(156, 168, 212),
            "Toggle Dormant (invulnerable standby) mode on all placed dummies (or Shift+RMB a dummy)"))
        {
            HelluviaDummyNPC.SetAllDummiesDormant(!allDormant);
        }

        // Строка 2: DMG (10..1500) | RATE (0.25s..5.0s) | VEL (6..28)
        int row2Y = y + 25;
        int stepDmg = rightClick ? 1 : (shift ? 50 : 10);
        int stepInt = rightClick ? 5 : (shift ? 60 : 15);
        int stepVel = rightClick ? 1 : (shift ? 4 : 2);

        DrawCompactSpinner(
            sb, pixel, font, x, row2Y, groupW,
            "DMG", HelluviaDummySettings.AttackDamage.ToString(), CrimsonAccent,
            mouse, leftClick, rightClick,
            "Decrease projectile base damage (LMB -10 | RMB -1 | Shift -50)",
            "Increase projectile base damage (LMB +10 | RMB +1 | Shift +50)",
            () => { HelluviaDummySettings.AdjustAttackDamage(-stepDmg); SaveLayoutNow(); },
            () => { HelluviaDummySettings.AdjustAttackDamage(stepDmg); SaveLayoutNow(); });

        DrawCompactSpinner(
            sb, pixel, font, x + groupW + groupGap, row2Y, groupW,
            "CD", $"{HelluviaDummySettings.AttackIntervalTicks / 60f:0.00}s", GoldAccent,
            mouse, leftClick, rightClick,
            "Faster fire rate (LMB -0.25s | RMB -5t | Shift -1.0s)",
            "Slower fire rate (LMB +0.25s | RMB +5t | Shift +1.0s)",
            () => { HelluviaDummySettings.AdjustAttackIntervalTicks(-stepInt); SaveLayoutNow(); },
            () => { HelluviaDummySettings.AdjustAttackIntervalTicks(stepInt); SaveLayoutNow(); });

        DrawCompactSpinner(
            sb, pixel, font, x + (groupW + groupGap) * 2, row2Y, groupW,
            "VEL", HelluviaDummySettings.AttackProjectileSpeed.ToString(), SummonCyan,
            mouse, leftClick, rightClick,
            "Decrease projectile speed (LMB -2 | RMB -1 | Shift -4)",
            "Increase projectile speed (LMB +2 | RMB +1 | Shift +4)",
            () => { HelluviaDummySettings.AdjustAttackProjectileSpeed(-stepVel); SaveLayoutNow(); },
            () => { HelluviaDummySettings.AdjustAttackProjectileSpeed(stepVel); SaveLayoutNow(); });

        // Строка 3: Быстрые пресеты урона снаряда (50 / 100 / 250 / 500 / 1000)
        int row3Y = row2Y + 25;
        const int pCols = 5;
        const int pGap = 4;
        int pW = (w - pGap * (pCols - 1)) / pCols;
        for (int i = 0; i < HelluviaDummySettings.AttackDamagePresets.Length; i++)
        {
            int dmgVal = HelluviaDummySettings.AttackDamagePresets[i];
            Rectangle pr = new(x + i * (pW + pGap), row3Y, pW, 20);
            bool active = HelluviaDummySettings.AttackDamage == dmgVal;
            if (DrawMiniButton(sb, pixel, font, pr, $"{dmgVal} DMG", mouse, leftClick, active, CrimsonAccent,
                $"Set Dummy projectile base damage to {dmgVal}"))
            {
                HelluviaDummySettings.SetAttackDamage(dmgVal);
                SaveLayoutNow();
                SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.12f, Volume = 0.65f });
            }
        }
    }

    private void DrawModeTabColumn(SpriteBatch sb, Texture2D pixel, DynamicSpriteFont font, Point mouse, bool leftClick)
    {
        int x = _panelRect.Right - 1;
        int y = _panelRect.Y + 4;
        int availH = _panelRect.Height - 8;
        int tabH = Math.Clamp((availH - (ModeTabs.Length - 1) * 3) / ModeTabs.Length, 22, 34);

        for (int i = 0; i < ModeTabs.Length; i++)
        {
            ModeTabInfo tab = ModeTabs[i];
            Rectangle tr = new(x, y + i * (tabH + 3), TabStripWidth, tabH);
            bool active = tab.Mode == _mode;
            bool hover = tr.Contains(mouse);
            bool recLive = tab.Mode == DummyMeterMode.RecordBenchmarks && CombatTelemetryBus.RecordState != BenchmarkRecordState.Idle;

            Color fill = active ? Color.Lerp(BgHeader, tab.Accent, 0.24f) : (recLive ? new Color(54, 12, 30, 235) : (hover ? BgTabHover : BgTabIdle));
            Color border = active || recLive ? tab.Accent : (hover ? GoldAccent : BorderDark);

            sb.Draw(pixel, tr, fill);
            DrawBorder(sb, pixel, tr, border, active || recLive ? 2 : 1);

            if (active)
                sb.Draw(pixel, new Rectangle(tr.X, tr.Y + 2, 3, tr.Height - 4), tab.Accent);

            Vector2 sz = font.MeasureString(tab.ShortCode) * 0.68f;
            Utils.DrawBorderStringFourWay(
                sb, font, tab.ShortCode,
                tr.Center.X - sz.X * 0.5f + 1f, tr.Center.Y - sz.Y * 0.5f + 1f,
                active || recLive ? Color.White : (hover ? tab.Accent : TextMuted),
                Color.Black, Vector2.Zero, 0.68f);

            if (hover)
            {
                _hoverTooltip = tab.FullTitle;
                if (leftClick)
                {
                    _mode = tab.Mode;
                    _scrollOffset = 0;
                    SaveLayoutNow();
                    SoundEngine.PlaySound(SoundID.MenuTick with { Pitch = 0.08f, Volume = 0.72f });
                }
            }
        }
    }

    private static ModeTabInfo GetModeInfo(DummyMeterMode mode)
    {
        for (int i = 0; i < ModeTabs.Length; i++)
        {
            if (ModeTabs[i].Mode == mode)
                return ModeTabs[i];
        }
        return ModeTabs[0];
    }

    private static double GetMetricSortValue(TelemetrySourceMetrics m, DummyMeterMode mode) => mode switch
    {
        DummyMeterMode.CurrentDps     => m.CurrentDps > 0.001 ? m.CurrentDps : m.TotalDamage * 0.00001,
        DummyMeterMode.NoModifiersDps => m.NoModDps > 0.001 ? m.NoModDps : m.TotalUnscaledDamage * 0.00001,
        DummyMeterMode.AverageDps     => m.AvgDps,
        DummyMeterMode.CritImpact     => m.CritBonusDps > 0.001 ? m.CritBonusDps : m.TotalCritBonusDamage * 0.00001,
        DummyMeterMode.TotalShare     => m.TotalDamage,
        DummyMeterMode.PeakAndMax     => m.PeakDps,
        _                             => m.CurrentDps
    };

    private static string FormatRowMetric(TelemetrySourceMetrics m, DummyMeterMode mode, double targetDiv)
    {
        double totalShare = CombatTelemetryBus.TotalDamage > 0.001
            ? (m.TotalDamage * 100.0 / CombatTelemetryBus.TotalDamage)
            : 0.0;
        double windowShare = CombatTelemetryBus.TotalCurrentDps > 0.001
            ? (m.CurrentDps * 100.0 / CombatTelemetryBus.TotalCurrentDps)
            : 0.0;
        return mode switch
        {
            DummyMeterMode.CurrentDps     => $"{FormatNumber(m.CurrentDps / targetDiv)}  ({windowShare:0.0}%)",
            DummyMeterMode.NoModifiersDps => $"{FormatNumber(m.NoModDps / targetDiv)}  (×{m.ScaleRatio:0.00})",
            DummyMeterMode.AverageDps     => $"{FormatNumber(m.AvgDps / targetDiv)}  ({totalShare:0.0}%)",
            DummyMeterMode.CritImpact     => $"+{FormatCompactNumber(m.CritBonusDps / targetDiv)} · {m.CritRatePercent:0}% CR",
            DummyMeterMode.TotalShare     => $"{FormatCompactNumber(m.TotalDamage / targetDiv)}  ({totalShare:0.0}%)",
            DummyMeterMode.PeakAndMax     => $"{FormatCompactNumber(m.PeakDps / targetDiv)} / {FormatCompactNumber(m.MaxHit)}",
            _                             => FormatNumber(m.CurrentDps / targetDiv)
        };
    }

    private static void DrawSourceIcon(SpriteBatch sb, DamageSourceKey key, Rectangle box)
    {
        if (key.Kind is DamageSourceKind.WeaponItem or DamageSourceKind.SummonItem && key.AssetId > 0)
        {
            Main.instance.LoadItem(key.AssetId);
            Main.GetItemDrawFrame(key.AssetId, out Texture2D tex, out Rectangle frame);
            float scale = Math.Min((box.Width - 2f) / Math.Max(1, frame.Width), (box.Height - 2f) / Math.Max(1, frame.Height));
            sb.Draw(tex, box.Center.ToVector2(), frame, Color.White, 0f, frame.Size() * 0.5f, scale, SpriteEffects.None, 0f);
            return;
        }

        if (key.Kind is DamageSourceKind.SummonProjectile or DamageSourceKind.ProjectileFallback
            && key.AssetId > 0 && key.AssetId < TextureAssets.Projectile.Length)
        {
            Main.instance.LoadProjectile(key.AssetId);
            Texture2D ptex = TextureAssets.Projectile[key.AssetId].Value;
            int frames = Math.Max(1, Main.projFrames[key.AssetId]);
            int fh = Math.Max(1, ptex.Height / frames);
            Rectangle frame = new(0, 0, ptex.Width, fh);
            float scale = Math.Min((box.Width - 2f) / Math.Max(1, frame.Width), (box.Height - 2f) / Math.Max(1, frame.Height));
            sb.Draw(ptex, box.Center.ToVector2(), frame, Color.White, 0f, frame.Size() * 0.5f, scale, SpriteEffects.None, 0f);
            return;
        }

        if (key.IsDebuff && key.AssetId > 0 && key.AssetId < TextureAssets.Buff.Length && TextureAssets.Buff[key.AssetId] is { } buffAsset)
        {
            Texture2D btex = buffAsset.Value;
            float scale = Math.Min((box.Width - 2f) / Math.Max(1, btex.Width), (box.Height - 2f) / Math.Max(1, btex.Height));
            sb.Draw(btex, box.Center.ToVector2(), null, Color.White, 0f, btex.Size() * 0.5f, scale, SpriteEffects.None, 0f);
            return;
        }

        Texture2D diamond = EffectDrawing.SoftSharpDiamond;
        sb.Draw(diamond, box.Center.ToVector2(), null, EffectDrawing.Emission(key.AccentColor, 0.95f), 0f, diamond.Size() * 0.5f, 16f / diamond.Width, SpriteEffects.None, 0f);
    }

    private bool DrawMiniButton(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Rectangle rect,
        string label,
        Point mouse,
        bool leftClick,
        bool active,
        Color accent,
        string tooltip)
    {
        bool hover = rect.Contains(mouse);
        sb.Draw(pixel, rect, active ? Color.Lerp(BgVoid, accent, 0.30f) : (hover ? BgTabHover : BgTabIdle));
        DrawBorder(sb, pixel, rect, active ? accent : (hover ? accent : BorderDark), 1);

        float scale = 0.60f;
        float w = font.MeasureString(label).X * scale;
        if (w > rect.Width - 4f)
            scale *= (rect.Width - 4f) / Math.Max(1f, w);
        Vector2 sz = font.MeasureString(label) * scale;
        Utils.DrawBorderStringFourWay(
            sb, font, label,
            rect.Center.X - sz.X * 0.5f, rect.Center.Y - sz.Y * 0.5f + 1f,
            active || hover ? Color.White : TextMuted,
            Color.Black, Vector2.Zero, scale);

        if (hover)
        {
            _hoverTooltip = tooltip;
            return leftClick;
        }
        return false;
    }

    private bool DrawStepButton(
        SpriteBatch sb,
        Texture2D pixel,
        DynamicSpriteFont font,
        Rectangle rect,
        string label,
        Point mouse,
        bool leftClick,
        bool rightClick,
        string tooltip)
    {
        bool hover = rect.Contains(mouse);
        sb.Draw(pixel, rect, hover ? BgTabHover : BgTabIdle);
        DrawBorder(sb, pixel, rect, hover ? GoldAccent : BorderDark, 1);

        Vector2 sz = font.MeasureString(label) * 0.76f;
        Utils.DrawBorderStringFourWay(
            sb, font, label,
            rect.Center.X - sz.X * 0.5f, rect.Center.Y - sz.Y * 0.5f,
            hover ? GoldAccent : TextPrimary,
            Color.Black, Vector2.Zero, 0.76f);

        if (hover)
        {
            _hoverTooltip = tooltip;
            return leftClick || rightClick;
        }
        return false;
    }

    private static string TruncateToWidth(DynamicSpriteFont font, string text, float maxWidth, float scale)
    {
        if (string.IsNullOrEmpty(text) || font.MeasureString(text).X * scale <= maxWidth)
            return text;

        int len = text.Length;
        while (len > 3 && font.MeasureString(text.AsSpan(0, len).ToString() + "...").X * scale > maxWidth)
            len--;
        return text[..Math.Max(1, len)] + "...";
    }

    private static string FormatNumber(double value)
    {
        if (value >= 1000.0) return $"{Math.Round(value):N0}";
        if (value >= 10.0 || value <= 0.005) return $"{Math.Round(value):0}";
        return $"{value:0.0}";
    }

    private static string FormatCompactNumber(double value)
    {
        if (value >= 1_000_000.0) return $"{value / 1_000_000.0:0.00}M";
        if (value >= 10_000.0) return $"{value / 1_000.0:0.0}k";
        if (value >= 10.0 || value <= 0.005) return $"{Math.Round(value):N0}";
        return $"{value:0.0}";
    }

    private static string FormatTimer(double seconds)
    {
        int mins = (int)(seconds / 60.0);
        double rem = seconds - mins * 60.0;
        return $"{mins:00}:{rem:00.0}";
    }

    private static void DrawBorder(SpriteBatch sb, Texture2D pixel, Rectangle r, Color color, int thickness)
    {
        sb.Draw(pixel, new Rectangle(r.X, r.Y, r.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(r.X, r.Bottom - thickness, r.Width, thickness), color);
        sb.Draw(pixel, new Rectangle(r.X, r.Y, thickness, r.Height), color);
        sb.Draw(pixel, new Rectangle(r.Right - thickness, r.Y, thickness, r.Height), color);
    }
}
