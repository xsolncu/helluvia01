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

public readonly record struct CalamityScytheWheelSlot(
    string Title,
    string Subtitle,
    int ManaCost,
    int CooldownTicks,
    int MaxCooldownTicks,
    bool CanAfford,
    Color AccentColor
);

/// <summary>
/// Чистое 5-слотовое радиальное колесо для Calamity Twin Scythes (без наложений между карточками!).
/// </summary>
public sealed class CalamityTwinScythesSkillWheel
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
        new(   0f, -142f), // 0: Верх — Crimson Shadow-Dash (4s)
        new( 212f,  -46f), // 1: Право-верх — Abyssal Mist Shift (8s)
        new( 130f,  126f), // 2: Право-низ — Severance Flurry (21s • Hold)
        new(-130f,  126f), // 3: Лево-низ — Phantom Fang Lunge (3× 20s)
        new(-212f,  -46f)  // 4: Лево-верх — Shadow Twin Recall (9s)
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
                    float ang = delta.ToRotation();
                    float rel = ang + MathHelper.PiOver2;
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

    public void Draw(SpriteBatch sb, CalamityScytheWheelSlot[] slots, Color darkCol, Color primaryCol, Color coreCol)
    {
        if (!IsOpen || slots.Length == 0)
            return;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        Texture2D ring = EffectDrawing.SoftShockwaveRing;
        float time = Main.GlobalTimeWrappedHourly;

        sb.Draw(bloom, _centerScreen, null, EffectDrawing.Emission(primaryCol, 0.22f), 0f, bloom.Size() * 0.5f, 340f / bloom.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, _centerScreen, null, EffectDrawing.Emission(primaryCol, 0.48f), time * 1.4f, ring.Size() * 0.5f, 240f / ring.Width, SpriteEffects.None, 0f);
        sb.Draw(ring, _centerScreen, null, EffectDrawing.Emission(coreCol, 0.35f), -time * 2.0f, ring.Size() * 0.5f, 52f / ring.Width, SpriteEffects.None, 0f);

        const int boxW = 196;
        const int boxH = 54;

        for (int i = 0; i < slots.Length && i < SlotOffsets.Length; i++)
        {
            CalamityScytheWheelSlot s = slots[i];
            bool hovered = (i == _hoveredSlot);
            bool ready = s.CooldownTicks <= 0 && s.CanAfford;

            Vector2 cardCenter = _centerScreen + SlotOffsets[i];
            Rectangle rect = new((int)(cardCenter.X - boxW * 0.5f), (int)(cardCenter.Y - boxH * 0.5f), boxW, boxH);

            Color fill = hovered
                ? new Color(42, 8, 14, 242)
                : new Color(darkCol.R, darkCol.G, darkCol.B, 224);
            Color border = hovered
                ? coreCol
                : (ready ? s.AccentColor : new Color(96, 48, 56, 200));

            DrawBorderedRect(sb, rect, fill, border, hovered ? 3 : 2);

            if (s.CooldownTicks > 0 && s.MaxCooldownTicks > 0)
            {
                float frac = Math.Clamp(s.CooldownTicks / (float)s.MaxCooldownTicks, 0f, 1f);
                int barW = (int)((boxW - 4) * frac);
                sb.Draw(TextureAssets.MagicPixel.Value, new Rectangle(rect.X + 2, rect.Bottom - 5, barW, 3), s.AccentColor * 0.85f);
            }

            string keyLbl = WeaponSkillKeybindSystem.GetSlotKeyLabel(i);
            string titleLine = $"[{keyLbl}] {s.Title}";
            string subLine = s.CooldownTicks > 0
                ? $"CD {s.CooldownTicks / 60f:0.0}s"
                : (s.ManaCost > 0 ? $"{s.Subtitle} ({s.ManaCost} MP)" : s.Subtitle);

            Vector2 tOrig = font.MeasureString(titleLine) * 0.5f;
            Vector2 sOrig = font.MeasureString(subLine) * 0.5f;
            Vector2 tPos = new(cardCenter.X, cardCenter.Y - 10f);
            Vector2 sPos = new(cardCenter.X, cardCenter.Y + 12f);

            Color tCol = ready ? (hovered ? coreCol : s.AccentColor) : new Color(175, 118, 124);
            Color sCol = s.CooldownTicks > 0 ? new Color(255, 112, 112) : new Color(235, 206, 204);

            sb.DrawString(font, titleLine, tPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, tOrig, 0.58f, SpriteEffects.None, 0f);
            sb.DrawString(font, titleLine, tPos, tCol, 0f, tOrig, 0.58f, SpriteEffects.None, 0f);
            sb.DrawString(font, subLine, sPos + new Vector2(1.0f, 1.0f), Color.Black, 0f, sOrig, 0.48f, SpriteEffects.None, 0f);
            sb.DrawString(font, subLine, sPos, sCol, 0f, sOrig, 0.48f, SpriteEffects.None, 0f);
        }
    }
}

/// <summary>
/// Управляет парными одноручными косами Calamity Twin Scythes (Post-Supreme Calamitas · Тир 9 #5/5 · Melee · v95):
/// - ГЛОБАЛЬНОЕ ПРАВИЛО КД (`WeaponSwapCooldownTracker`): все 5 навыков и все заряды изначально имеют КД при взятии в руки,
///   и при свапе на другое оружие КД возобновляется заново!
/// - ЛКМ: 3D 360° быстрые одновременные удары сразу двумя косами (`Mycelium Crescent` ×2 дальность) с мега-HD SCal-трейлом
///   и быстрым бордово-красным dissolve;
/// - 5 навыков:
///   1. Crimson Shadow-Dash (4с КД • 45 MP): рывок в теневой форме с 3D объёмной тенью назад -> красная CrossFlare + 2 поперечных удара;
///   2. Abyssal Mist Shift (8с КД • 60 MP • 0.3с каст • 0.2с неуязвимость после ТП • применяется в ЛЮБОМ навыке и атаке!):
///      сгущение 3D-дыма внутрь -> телепорт >=750px от босса с таким же сгущением и разлётом тумана;
///   3. Calamity Severance Flurry (21с КД • 110 MP • удержание до 8.0с): 2 быстрые BLACK+RED -> RED+BLACK PixelSort вспышки ->
///      шквальные диагональные удары с кучей 3D-дыма + отзывчивое движение к курсору + авто-удар в ближайшую цель;
///   4. Phantom Fang Lunge (3× 20с КД • 2с между юзами • 55 MP): теневой рывок (неуязвим) -> 0.3с зависание (уязвим) ->
///      разрез-выпад (неуязвим) -> сейв-ТП >=200px от босса и текущей точки при получении урона сразу после выпада;
///   5. Shadow Twin Recall (9с КД • 70 MP): оставляет тень-двойника -> повторный юз бьёт criss-cross и в тени облетает снаряды назад (уязвим)!
/// </summary>
public sealed class CalamityTwinScythesPlayer : ModPlayer
{
    public const int SkillShadowDash = 0;       // 4с КД • 45 MP
    public const int SkillMistShift = 1;        // 8с КД • 60 MP (0.3с каст, 0.2с неуязвимость, в ЛЮБОЙ атаке/скилле!)
    public const int SkillSeveranceFlurry = 2;  // 21с КД • 110 MP (удержание до 8.0с!)
    public const int SkillPhantomLunge = 3;     // 3 заряда × 20с КД, 2с между юзами • 55 MP
    public const int SkillShadowClone = 4;      // 9с КД • 70 MP

    public static readonly int[] SkillCooldownTicks = new int[] { 4 * 60, 8 * 60, 21 * 60, 20 * 60, 9 * 60 };
    public static readonly int[] SkillManaCosts = new int[] { 45, 60, 110, 55, 70 };

    public const int MaxLungeCharges = 3;
    public const int SingleLungeChargeCdTicks = 20 * 60; // 20с КД одного заряда
    public const int LungeBetweenUseCdTicks = 2 * 60;    // 2с между применениями
    public const int MistShiftCastTicks = 18;            // 0.30с каст Навыка 2
    public const int MistShiftPostImmuneTicks = 12;      // 0.20с неуязвимость после телепорта

    private static readonly Color AbyssBlack = new(10, 2, 5);
    private static readonly Color DeepBurgundy = new(118, 8, 22);
    private static readonly Color CrimsonRed = new(246, 26, 40);
    private static readonly Color EmberScarlet = new(255, 92, 38);
    private static readonly Color CoreWhite = new(255, 230, 212);

    public readonly CalamityTwinScythesSkillWheel SkillWheel = new();

    private WeaponSwapCooldownTracker _swapCdTracker;
    private readonly int[] _skillCds = new int[5];
    private readonly int[] _lungeChargeCds = new int[MaxLungeCharges];
    private int _lungeBetweenCdTicks;

    // Отслеживание удержания хоткея / мыши для Навыка 3 (Severance Flurry до 8.0с)
    private KeyboardState _prevKeyState;
    private Keys _trackedChannelKey = Keys.None;
    private bool _trackedChannelMiddleMouse;
    private int _trackedChannelSlot = -1;
    private bool _launchedFromWheel;

    // Навык 2 (Abyssal Mist Shift — работает поверх любой атаки и любого навыка!)
    private int _mistShiftTimer;
    private Vector2 _mistStartWorld;
    private Vector2 _mistDestWorld;

    // Неуязвимость, теневой облик и летящий 3D-конус рывков (ZERO порталов!)
    private int _invulnTicks;
    private int _shadowFormTicks;
    private int _shadowConeTicks;
    private Vector2 _shadowConeDir = Vector2.UnitX;
    private int _postLungeSafetyTicks; // Сейв-окно Навыка 4 (телепорт >=200px от босса и текущей точки при уроне!)
    private int _postLungeThreatNpcIdx = -1;
    private Vector2 _postLungeThreatPos;

    // Визуальные позы обеих одноручных кос
    private int _leftPoseTicks;
    private Vector2 _leftPoseWorld;
    private float _leftPoseRot;
    private float _leftPoseScale = 0.36f;

    private int _rightPoseTicks;
    private Vector2 _rightPoseWorld;
    private float _rightPoseRot;
    private float _rightPoseScale = 0.36f;

    public int HitFlashTicks { get; private set; }
    public bool IsInShadowForm => _shadowFormTicks > 0;
    public bool IsShadowConeDashing => _shadowConeTicks > 0;
    public Vector2 ShadowConeDir => _shadowConeDir;
    public bool IsMistShifting => _mistShiftTimer > 0;
    public float MistShiftProgress01 => _mistShiftTimer > 0 ? 1f - (_mistShiftTimer / (float)MistShiftCastTicks) : 0f;

    public bool HasActiveHoldout =>
        Player.ownedProjectileCounts[ModContent.ProjectileType<CalamityScytheDualSpinHoldout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<CalamityScytheShadowDashHoldout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<CalamityScytheFlurryHoldout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<CalamityScythePhantomLungeHoldout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<CalamityScytheRecallHoldout>()] > 0;

    public bool HasActiveSkillHoldout =>
        Player.ownedProjectileCounts[ModContent.ProjectileType<CalamityScytheShadowDashHoldout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<CalamityScytheFlurryHoldout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<CalamityScythePhantomLungeHoldout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<CalamityScytheRecallHoldout>()] > 0;

    public int ReadyLungeCharges
    {
        get
        {
            int c = 0;
            for (int i = 0; i < MaxLungeCharges; i++)
                if (_lungeChargeCds[i] <= 0) c++;
            return c;
        }
    }

    public int ShortestLungeChargeCd
    {
        get
        {
            int best = int.MaxValue;
            for (int i = 0; i < MaxLungeCharges; i++)
                if (_lungeChargeCds[i] > 0 && _lungeChargeCds[i] < best) best = _lungeChargeCds[i];
            return best == int.MaxValue ? 0 : best;
        }
    }

    public int FindShadowCloneProjIdx()
    {
        int t = ModContent.ProjectileType<CalamityScytheShadowClone>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == t)
                return i;
        }
        return -1;
    }

    public bool HasActiveShadowClone => FindShadowCloneProjIdx() >= 0;

    public int GetSkillCooldown(int slot)
    {
        if (slot == SkillPhantomLunge)
        {
            if (ReadyLungeCharges <= 0)
                return ShortestLungeChargeCd;
            return _lungeBetweenCdTicks;
        }
        if (slot == SkillShadowClone && HasActiveShadowClone)
            return 0; // Повторная активация для возврата доступна сразу!
        return (slot >= 0 && slot < 5) ? _skillCds[slot] : 0;
    }

    public void GrantInvulnerability(int ticks)
    {
        _invulnTicks = Math.Max(_invulnTicks, ticks);
        if (ticks > 0)
            Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, ticks));
    }

    public void KeepShadowForm(int ticks = 4, Vector2? coneDashDir = null)
    {
        _shadowFormTicks = Math.Max(_shadowFormTicks, ticks);
        if (coneDashDir.HasValue && coneDashDir.Value.LengthSquared() > 0.01f)
        {
            _shadowConeTicks = Math.Max(_shadowConeTicks, ticks);
            _shadowConeDir = Vector2.Normalize(coneDashDir.Value);
        }
        Player.armorEffectDrawShadow = true;
    }

    public void ArmPostLungeSafetyNet(int ticks, Vector2 threatPos, int threatNpcIdx = -1)
    {
        _postLungeSafetyTicks = Math.Max(_postLungeSafetyTicks, ticks);
        _postLungeThreatPos = threatPos;
        _postLungeThreatNpcIdx = threatNpcIdx;
    }

    public void TriggerHitFlash(int ticks = 10) =>
        HitFlashTicks = Math.Max(HitFlashTicks, ticks);

    public void ReportScythePose(bool isRightHand, Vector2 worldCenter, float rot, float scale = 0.44f, int ticks = 2)
    {
        if (isRightHand)
        {
            _rightPoseTicks = Math.Max(_rightPoseTicks, ticks);
            _rightPoseWorld = worldCenter;
            _rightPoseRot = rot;
            _rightPoseScale = scale;
        }
        else
        {
            _leftPoseTicks = Math.Max(_leftPoseTicks, ticks);
            _leftPoseWorld = worldCenter;
            _leftPoseRot = rot;
            _leftPoseScale = scale;
        }
    }

    public void GetScytheDrawPose(bool isRightHand, out Vector2 worldCenter, out float rot, out float scale)
    {
        if (isRightHand && _rightPoseTicks > 0)
        {
            worldCenter = _rightPoseWorld;
            rot = _rightPoseRot;
            scale = _rightPoseScale;
            return;
        }
        if (!isRightHand && _leftPoseTicks > 0)
        {
            worldCenter = _leftPoseWorld;
            rot = _leftPoseRot;
            scale = _leftPoseScale;
            return;
        }

        // Точная стойка строго по зелёному эскизу:
        // - Передняя (правая) коса: древко горизонтально ВПЕРЁД, загнутое лезвие крюком ВНИЗ!
        // - Задняя (левая) коса: древко горизонтально чуть вниз НАЗАД, загнутое лезвие крюком ВВЕРХ за спиной!
        float time = Main.GlobalTimeWrappedHourly;
        int dir = Player.direction;
        float breath = MathF.Sin(time * 2.8f) * 0.04f;
        float tilt = Math.Clamp(Player.velocity.X * 0.020f, -0.24f, 0.24f);

        if (isRightHand)
        {
            float frontArmRot = (-0.34f + breath) * dir;
            Vector2 hand = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Quarter, frontArmRot);
            worldCenter = hand + new Vector2(3f * dir, 2f);
            rot = (1.62f + breath * 0.7f) * dir + tilt;
            scale = 0.37f;
        }
        else
        {
            float backArmRot = (0.50f - breath) * dir;
            Vector2 hand = Player.GetBackHandPosition(Player.CompositeArmStretchAmount.Quarter, backArmRot);
            worldCenter = hand + new Vector2(-3f * dir, 2f);
            rot = (-1.74f - breath * 0.7f) * dir + tilt;
            scale = 0.37f;
        }
    }

    public void GetScytheBladeTipWorld(bool isRightHand, out Vector2 tipWorld)
    {
        GetScytheDrawPose(isRightHand, out Vector2 handWorld, out float rot, out float scale);
        Vector2 shaftDir = new Vector2(MathF.Sin(rot), -MathF.Cos(rot));
        tipWorld = handWorld + shaftDir * (92f * scale);
    }

    public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
    {
        // Потемнение силуэта игрока в теневой форме (как в ShadowStep!)
        if (IsInShadowForm)
        {
            r *= 0.05f;
            g *= 0.01f;
            b *= 0.02f;
        }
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

    private bool ConsumeOneLungeCharge()
    {
        for (int i = 0; i < MaxLungeCharges; i++)
        {
            if (_lungeChargeCds[i] <= 0)
            {
                _lungeChargeCds[i] = SingleLungeChargeCdTicks;
                _lungeBetweenCdTicks = LungeBetweenUseCdTicks;
                return true;
            }
        }
        return false;
    }

    private void KillAllActiveScytheHoldouts()
    {
        int t0 = ModContent.ProjectileType<CalamityScytheDualSpinHoldout>();
        int t1 = ModContent.ProjectileType<CalamityScytheShadowDashHoldout>();
        int t2 = ModContent.ProjectileType<CalamityScytheFlurryHoldout>();
        int t3 = ModContent.ProjectileType<CalamityScythePhantomLungeHoldout>();
        int t4 = ModContent.ProjectileType<CalamityScytheRecallHoldout>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && (p.type == t0 || p.type == t1 || p.type == t2 || p.type == t3 || p.type == t4))
                p.Kill();
        }
    }

    private void BeginAbyssalMistShift()
    {
        _mistShiftTimer = MistShiftCastTicks; // 0.30с каст!
        _mistStartWorld = Player.MountedCenter;

        NPC? boss = CombatTargetingHelper.FindBossOrHighestHpTarget(_mistStartWorld, 3000f);
        Vector2 threatCenter = boss != null ? boss.Center : _mistStartWorld;
        Vector2 away = (_mistStartWorld - threatCenter).SafeNormalize((Main.MouseWorld - _mistStartWorld).SafeNormalize(new Vector2(-Player.direction, -0.35f)));

        Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
            Player,
            _mistStartWorld,
            minDist: 750f,
            maxDist: 1180f,
            preferredDir: away,
            avoidCenter: threatCenter,
            minDistFromAvoid: 750f,
            requireClearPath: false
        );
        if (Vector2.Distance(safeSpot, threatCenter) < 750f)
        {
            Vector2 pushed = threatCenter + (safeSpot - threatCenter).SafeNormalize(away) * 785f;
            if (!Collision.SolidCollision(pushed - Player.Size * 0.5f, Player.width, Player.height))
                safeSpot = pushed;
        }
        _mistDestWorld = safeSpot;

        // Никаких порталов: густая чёрно-оранжевая тень резко накрывает персонажа и сгущается в точке появления!
        CalamityScythesFxSystem.EmitCondensingMistIntoPoint(_mistStartWorld, count: 20, ringRadiusPx: 205f, durationTicks: MistShiftCastTicks);
        CalamityScythesFxSystem.EmitCondensingMistIntoPoint(_mistDestWorld, count: 20, ringRadiusPx: 205f, durationTicks: MistShiftCastTicks);
        CalamityScythesFxSystem.EmitVolumetricSmokeBurst(_mistStartWorld, 8, 2f, 7f, 78f, 165f, 0.90f, MistShiftCastTicks + 4);
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.32f, Volume = 0.94f }, _mistStartWorld);
            EffectDrawing.SpawnCalamityBlackNeedleWave(_mistStartWorld, 18, 12f, 44f, 1.25f);
        }
    }

    public bool TryCastSkill(int slot, bool fromWheel = false)
    {
        if (slot < 0 || slot >= 5 || Player.whoAmI != Main.myPlayer)
            return false;

        Item held = Player.HeldItem;
        int dmg = Player.GetWeaponDamage(held);
        float kb = Player.GetWeaponKnockback(held);
        IEntitySource src = Player.GetSource_ItemUse(held);
        Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);

        // НАВЫК 2 (Abyssal Mist Shift): МОЖНО ПРИМЕНЯТЬ В ЛЮБОМ НАВЫКЕ И В ЛЮБОЙ АТАКЕ!
        if (slot == SkillMistShift)
        {
            if (_skillCds[SkillMistShift] > 0 || _mistShiftTimer > 0)
                return false;

            int mana2 = SkillManaCosts[SkillMistShift];
            if (!Player.CheckMana(mana2, pay: true))
            {
                if (!Main.dedServ)
                    CombatText.NewText(Player.Hitbox, CrimsonRed, $"Need {mana2} Mana!");
                return false;
            }

            _skillCds[SkillMistShift] = SkillCooldownTicks[SkillMistShift]; // 8с КД
            Player.manaRegenDelay = (int)Player.maxRegenDelay;
            BeginAbyssalMistShift();
            return true;
        }

        // НАВЫК 4 (Phantom Fang Lunge): 3 заряда × 20с КД + 2с между применениями!
        if (slot == SkillPhantomLunge)
        {
            if (HasActiveSkillHoldout || _lungeBetweenCdTicks > 0 || ReadyLungeCharges <= 0)
            {
                if (!Main.dedServ && ReadyLungeCharges <= 0)
                    CombatText.NewText(Player.Hitbox, CrimsonRed, $"Lunge CD {ShortestLungeChargeCd / 60f:0.0}s");
                return false;
            }

            int mana4 = SkillManaCosts[SkillPhantomLunge];
            if (!Player.CheckMana(mana4, pay: true))
            {
                if (!Main.dedServ)
                    CombatText.NewText(Player.Hitbox, CrimsonRed, $"Need {mana4} Mana!");
                return false;
            }

            ConsumeOneLungeCharge();
            Player.manaRegenDelay = (int)Player.maxRegenDelay;
            KillAllActiveScytheHoldouts();

            Projectile.NewProjectile(
                src, Player.MountedCenter, aim,
                ModContent.ProjectileType<CalamityScythePhantomLungeHoldout>(),
                dmg, kb * 1.5f, Player.whoAmI,
                ai0: Main.MouseWorld.X, ai1: Main.MouseWorld.Y, ai2: held.type
            );
            return true;
        }

        // НАВЫК 5 (Shadow Twin Recall): 1-е нажатие ставит двойника, 2-е -> criss-cross + weave-возврат в тени (9с КД)!
        if (slot == SkillShadowClone)
        {
            int cloneIdx = FindShadowCloneProjIdx();
            if (cloneIdx >= 0)
            {
                if (HasActiveSkillHoldout)
                    return false;

                Projectile clone = Main.projectile[cloneIdx];
                Vector2 clonePos = clone.Center;
                clone.Kill();

                _skillCds[SkillShadowClone] = SkillCooldownTicks[SkillShadowClone]; // 9с КД после возврата
                KillAllActiveScytheHoldouts();

                Projectile.NewProjectile(
                    src, Player.MountedCenter, aim,
                    ModContent.ProjectileType<CalamityScytheRecallHoldout>(),
                    dmg, kb * 1.6f, Player.whoAmI,
                    ai0: clonePos.X, ai1: clonePos.Y, ai2: held.type
                );
                return true;
            }

            if (_skillCds[SkillShadowClone] > 0)
                return false;

            int mana5 = SkillManaCosts[SkillShadowClone];
            if (!Player.CheckMana(mana5, pay: true))
            {
                if (!Main.dedServ)
                    CombatText.NewText(Player.Hitbox, CrimsonRed, $"Need {mana5} Mana!");
                return false;
            }

            Player.manaRegenDelay = (int)Player.maxRegenDelay;
            Projectile.NewProjectile(
                src, Player.MountedCenter, Vector2.Zero,
                ModContent.ProjectileType<CalamityScytheShadowClone>(),
                dmg, kb, Player.whoAmI,
                ai0: Player.direction
            );
            CalamityScythesFxSystem.EmitVolumetricSmokeBurst(Player.MountedCenter, 14, 9f, 22f, 70f, 165f, 0.87f, 24);
            EffectDrawing.SpawnCalamityBlackNeedleWave(Player.MountedCenter, 22, 14f, 52f, 1.32f);
            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item8 with { Pitch = -0.18f, Volume = 0.90f }, Player.MountedCenter);
                CombatText.NewText(Player.Hitbox, CrimsonRed, "✦ SHADOW TWIN ANCHORED — RECAST TO RECALL! ✦", dramatic: true);
            }
            return true;
        }

        // Остальные навыки (1 и 3)
        if (_skillCds[slot] > 0 || HasActiveSkillHoldout)
            return false;

        int manaCost = SkillManaCosts[slot];
        if (!Player.CheckMana(manaCost, pay: true))
        {
            if (!Main.dedServ)
                CombatText.NewText(Player.Hitbox, CrimsonRed, $"Need {manaCost} Mana!");
            return false;
        }

        _skillCds[slot] = SkillCooldownTicks[slot];
        Player.manaRegenDelay = (int)Player.maxRegenDelay;
        KillAllActiveScytheHoldouts();

        switch (slot)
        {
            case SkillShadowDash:
                Projectile.NewProjectile(
                    src, Player.MountedCenter, aim,
                    ModContent.ProjectileType<CalamityScytheShadowDashHoldout>(),
                    dmg, kb * 1.5f, Player.whoAmI,
                    ai0: Main.MouseWorld.X, ai1: Main.MouseWorld.Y, ai2: held.type
                );
                break;

            case SkillSeveranceFlurry:
                CaptureChannelKeyForSlot(SkillSeveranceFlurry, fromWheel);
                CalamityScythesFxSystem.TriggerBlackRedPixelSortFlashes(totalTicks: 14);
                Projectile.NewProjectile(
                    src, Player.MountedCenter, aim,
                    ModContent.ProjectileType<CalamityScytheFlurryHoldout>(),
                    dmg, kb * 1.3f, Player.whoAmI,
                    ai0: held.type
                );
                break;
        }

        return true;
    }

    private bool TryTriggerPostLungeEmergencyWarp()
    {
        if (_postLungeSafetyTicks <= 0)
            return false;

        _postLungeSafetyTicks = 0;
        Vector2 curPos = Player.MountedCenter;
        Vector2 threatCenter = _postLungeThreatPos;
        if (_postLungeThreatNpcIdx >= 0 && _postLungeThreatNpcIdx < Main.maxNPCs && Main.npc[_postLungeThreatNpcIdx].active)
            threatCenter = Main.npc[_postLungeThreatNpcIdx].Center;
        else
        {
            NPC? boss = CombatTargetingHelper.FindBossOrHighestHpTarget(curPos, 2600f);
            if (boss != null) threatCenter = boss.Center;
        }

        Vector2 away = (curPos - threatCenter).SafeNormalize(new Vector2(-Player.direction, -0.45f));
        // Минимум 200px И от босса, И от текущего места!
        Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
            Player,
            curPos,
            minDist: 220f,
            maxDist: 560f,
            preferredDir: away,
            avoidCenter: threatCenter,
            minDistFromAvoid: 220f,
            requireClearPath: false
        );
        if (Vector2.Distance(safeSpot, curPos) < 200f || Vector2.Distance(safeSpot, threatCenter) < 200f)
        {
            Vector2 pushed = curPos + away * 260f;
            if (Vector2.Distance(pushed, threatCenter) < 220f)
                pushed = threatCenter + (pushed - threatCenter).SafeNormalize(away) * 260f;
            if (!Collision.SolidCollision(pushed - Player.Size * 0.5f, Player.width, Player.height))
                safeSpot = pushed;
        }

        GrantInvulnerability(16);
        KeepShadowForm(14);
        ProjectileWeavePathfinder.TrySafeBlinkTo(Player, safeSpot, out Vector2 landed);
        CalamityScythesFxSystem.EmitShadowCorridor(curPos, landed, widthPx: 22f, maxAge: 18);
        CalamityScythesFxSystem.EmitVolumetricSmokeBurst(curPos, 10, 9f, 22f, 64f, 148f, 0.87f, 22);
        CalamityScythesFxSystem.EmitVolumetricSmokeBurst(landed, 14, 9f, 24f, 70f, 168f, 0.87f, 24);
        EffectDrawing.SpawnCalamityBlackNeedleWave(curPos, 18, 14f, 50f, 1.28f);
        EffectDrawing.SpawnCalamityBlackNeedleWave(landed, 22, 16f, 58f, 1.34f);
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.24f, Volume = 0.96f }, landed);
            if (Player.whoAmI == Main.myPlayer)
                CombatText.NewText(Player.Hitbox, EmberScarlet, "✦ PHANTOM EVASION (>=200px SAFE)! ✦", dramatic: true);
        }
        return true;
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_invulnTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (_invulnTicks > 0)
            return false;
        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (_invulnTicks > 0)
            return true;

        if (_postLungeSafetyTicks > 0 && TryTriggerPostLungeEmergencyWarp())
            return true;

        return base.FreeDodge(info);
    }

    public override void ResetEffects()
    {
        if (_lungeBetweenCdTicks > 0) _lungeBetweenCdTicks--;
        if (_invulnTicks > 0) _invulnTicks--;
        if (_shadowFormTicks > 0) _shadowFormTicks--;
        if (_shadowConeTicks > 0) _shadowConeTicks--;
        if (_postLungeSafetyTicks > 0) _postLungeSafetyTicks--;
        if (_leftPoseTicks > 0) _leftPoseTicks--;
        if (_rightPoseTicks > 0) _rightPoseTicks--;
        if (HitFlashTicks > 0) HitFlashTicks--;
    }

    public override void PostUpdate()
    {
        int itemType = ModContent.ItemType<CalamityTwinScythes>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;

        // ГЛОБАЛЬНОЕ ПРАВИЛО КД ПРИ СВАПЕ: все навыки изначально на КД, при свапе КД возобновляется!
        if (_swapCdTracker.Update(holding, _skillCds, SkillCooldownTicks, _lungeChargeCds, SingleLungeChargeCdTicks))
            _lungeBetweenCdTicks = 0;

        // Обновляем каст Навыка 2 (Abyssal Mist Shift, 0.30с -> ТП >=750px + 0.20с неуязвимость!)
        if (_mistShiftTimer > 0)
        {
            _mistShiftTimer--;
            KeepShadowForm(4);

            if (_mistShiftTimer == 0 && Player.active && !Player.dead)
            {
                Vector2 oldPos = Player.MountedCenter;
                KillAllActiveScytheHoldouts();
                ProjectileWeavePathfinder.TrySafeBlinkTo(Player, _mistDestWorld, out Vector2 landed);
                GrantInvulnerability(MistShiftPostImmuneTicks); // 0.20с неуязвимости после телепорта!

                // Взрывное рассеивание 3D-дыма и в старой, и в новой точке!
                CalamityScythesFxSystem.EmitVolumetricSmokeBurst(oldPos, 16, 12f, 28f, 76f, 195f, 0.87f, 28);
                CalamityScythesFxSystem.EmitVolumetricSmokeBurst(landed, 18, 13f, 30f, 82f, 210f, 0.87f, 30);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.28f, Volume = 0.98f }, landed);
                    EffectDrawing.SpawnCalamityBlackNeedleWave(oldPos, 24, 14f, 54f, 1.34f);
                    EffectDrawing.SpawnCalamityBlackNeedleWave(landed, 30, 16f, 62f, 1.40f);
                    if (Player.whoAmI == Main.myPlayer)
                        CombatText.NewText(Player.Hitbox, CrimsonRed, "✦ ABYSSAL MIST SHIFT (>=750px)! ✦", dramatic: true);
                }
            }
        }

        if (!holding)
        {
            SkillWheel.Close();
            _prevKeyState = Main.keyState;
            return;
        }

        if (Player.whoAmI == Main.myPlayer && !Player.CCed)
        {
            int pressedHotkey = WeaponSkillKeybindSystem.GetJustPressedSlot(maxSlots: 5);
            if (pressedHotkey >= 0)
            {
                SkillWheel.Close();
                TryCastSkill(pressedHotkey, fromWheel: false);
            }

            // Колесо открывается всегда (даже в атаках, чтобы можно было прожать Навык 2 Mist Shift!)
            if (SkillWheel.Update(Player, allowed: true, slotCount: 5, out int confirmedSlot))
                TryCastSkill(confirmedSlot, fromWheel: true);
        }

        if (!HasActiveHoldout)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.8f) * 0.045f;
            int d = Player.direction;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Quarter, (-0.34f + breath) * d);
            Player.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Quarter, (0.50f - breath) * d);
        }

        if (!Main.dedServ)
        {
            Lighting.AddLight(Player.MountedCenter, new Vector3(0.95f, 0.16f, 0.14f));
            // Как в ShadowStep Awakening: с лезвий кос даже в idle стекают чёрно-бордово-оранжевые клубы дыма и угли!
            if (Main.GameUpdateCount % 5 == 0)
            {
                bool right = (Main.GameUpdateCount % 10 == 0);
                GetScytheBladeTipWorld(right, out Vector2 tipPos);
                Vector2 drift = -Player.velocity * 0.15f + new Vector2(Main.rand.NextFloat(-0.9f, 0.9f), Main.rand.NextFloat(-2.2f, -0.8f));
                CalamityScythesFxSystem.EmitVolumetricSmokeBurst(
                    tipPos, 1, 1.2f, 3.0f, 32f, 74f, 0.92f, 24,
                    coneAngle: drift.ToRotation(), coneSpread: 0.45f
                );
                ParticleSystem.Spawn(
                    Main.rand.NextBool(2) ? EffectDrawing.CalamityVoidSmokeOrb : EffectDrawing.CalamityBloodEmber,
                    tipPos + Main.rand.NextVector2Circular(8f, 8f),
                    new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-3.0f, -0.9f)),
                    Main.rand.NextFloat(0.45f, 0.92f), 17
                );
            }
        }

        _prevKeyState = Main.keyState;
    }

    public override void UpdateDead()
    {
        _swapCdTracker.ResetToFullCooldowns(_skillCds, SkillCooldownTicks, _lungeChargeCds, SingleLungeChargeCdTicks);
        _lungeBetweenCdTicks = 0;
        _mistShiftTimer = 0;
        _invulnTicks = 0;
        _shadowFormTicks = 0;
        _shadowConeTicks = 0;
        _postLungeSafetyTicks = 0;
        _postLungeThreatNpcIdx = -1;
        _leftPoseTicks = 0;
        _rightPoseTicks = 0;
        _trackedChannelKey = Keys.None;
        _trackedChannelMiddleMouse = false;
        _trackedChannelSlot = -1;
        HitFlashTicks = 0;
        SkillWheel.Close();
    }

    public override void OnEnterWorld() => UpdateDead();
}

internal static class CalamityTwinScythesDrawHelper
{
    private static readonly Color AbyssBlack = new(4, 1, 3);
    private static readonly Color CrimsonRed = new(226, 22, 30);
    private static readonly Color EmberOrange = new(255, 108, 22);

    public static void DrawHandScythe(ref PlayerDrawSet drawInfo, bool isRightHand)
    {
        Player p = drawInfo.drawPlayer;
        var sp = p.GetModPlayer<CalamityTwinScythesPlayer>();
        // Во время активных атак обе косы рисуются напрямую поверх шлейфа в PreDraw прожектайла (без исчезновения и дубликатов!)
        if (sp.HasActiveHoldout || sp.IsInShadowForm)
            return;

        sp.GetScytheDrawPose(isRightHand, out Vector2 handWorld, out float rot, out float scale);
        string basePath = isRightHand ? CalamityTwinScythes.RightAssetPath : CalamityTwinScythes.LeftAssetPath;
        string glowPath = isRightHand ? CalamityTwinScythes.RightGlowAssetPath : CalamityTwinScythes.LeftGlowAssetPath;

        Texture2D tex = EffectDrawing.Texture(basePath).Value;
        Texture2D glow = EffectDrawing.Texture(glowPath).Value;
        // Front (Right.png): flip when facing left (dir < 0) -> blade hooks DOWN in front!
        // Back  (Left.png):  flip when facing right (dir > 0) -> blade hooks UP behind!
        bool flip = isRightHand ? (p.direction < 0) : (p.direction > 0);
        float gripX = isRightHand ? 65f : 94f;
        if (flip)
            gripX = tex.Width - gripX;
        Vector2 orig = new(gripX, 126f);
        Vector2 scr = handWorld - Main.screenPosition;
        SpriteEffects fx = flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

        float pulse = 0.88f + 0.16f * MathF.Sin(Main.GlobalTimeWrappedHourly * 5.8f + (isRightHand ? 0f : 2.1f));
        float flash = Math.Clamp(sp.HitFlashTicks / 10f, 0f, 1f);

        // 1. Тёмная тень и мягкий красно-оранжевый ореол в покое (ShadowStep + SCal!)
        Vector2 tipOff = new Vector2(MathF.Sin(rot), -MathF.Cos(rot)) * (78f * scale);
        Texture2D bloom = EffectDrawing.SoftBloomCircle;
        drawInfo.DrawDataCache.Add(new DrawData(bloom, scr + tipOff, null, EffectDrawing.Surface(AbyssBlack, 0.56f), 0f, bloom.Size() * 0.5f, 64f / bloom.Width, SpriteEffects.None, 0));
        drawInfo.DrawDataCache.Add(new DrawData(bloom, scr + tipOff, null, EffectDrawing.Emission(CrimsonRed, 0.24f * pulse), 0f, bloom.Size() * 0.5f, 48f / bloom.Width, SpriteEffects.None, 0));

        // 4-направленная чёрная тень-обводка вокруг самой косы
        Color sh = EffectDrawing.Surface(AbyssBlack, 0.82f);
        drawInfo.DrawDataCache.Add(new DrawData(tex, scr + new Vector2(2.0f, 0f), null, sh, rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(tex, scr + new Vector2(-2.0f, 0f), null, sh, rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(tex, scr + new Vector2(0f, 2.0f), null, sh, rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(tex, scr + new Vector2(0f, -2.0f), null, sh, rot, orig, scale, fx, 0));

        // 2. Основной спрайт косы + насыщенное багрово-оранжевое свечение _Glow!
        drawInfo.DrawDataCache.Add(new DrawData(tex, scr, null, drawInfo.colorArmorBody * (isRightHand ? 1.0f : 0.92f), rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glow, scr, null, EffectDrawing.Emission(CrimsonRed, (1.85f + flash * 1.1f) * pulse), rot, orig, scale, fx, 0));
        drawInfo.DrawDataCache.Add(new DrawData(glow, scr, null, EffectDrawing.Emission(EmberOrange, (0.95f + flash * 0.7f) * pulse), rot, orig, scale, fx, 0));
    }
}

public sealed class CalamityTwinScythesBackDrawLayer : PlayerDrawLayer
{
    public override Position GetDefaultPosition() => new BeforeParent(PlayerDrawLayers.Torso);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f) return false;
        Player p = drawInfo.drawPlayer;
        return p.active && !p.dead && !p.invis && p.HeldItem.type == ModContent.ItemType<CalamityTwinScythes>();
    }

    // Задняя (левая) коса за торсом (как у ShadowStep и Mycelium Crescent!)
    protected override void Draw(ref PlayerDrawSet drawInfo) =>
        CalamityTwinScythesDrawHelper.DrawHandScythe(ref drawInfo, isRightHand: false);
}

public sealed class CalamityTwinScythesFrontDrawLayer : PlayerDrawLayer
{
    // Передняя (правая) коса между Torso и ArmOverItem — рука естественно ложится поверх рукояти!
    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f) return false;
        Player p = drawInfo.drawPlayer;
        return p.active && !p.dead && !p.invis && p.HeldItem.type == ModContent.ItemType<CalamityTwinScythes>();
    }

    protected override void Draw(ref PlayerDrawSet drawInfo) =>
        CalamityTwinScythesDrawHelper.DrawHandScythe(ref drawInfo, isRightHand: true);
}

/// <summary>
/// Отрисовка теневого облика игрока (`CalamityScytheShadowVeil.fx`) и 5-слотового HUD/колеса.
/// </summary>
public sealed class CalamityTwinScythesHudAndShadowOverlay : ModSystem
{
    private static readonly Color AbyssBlack = new(10, 2, 5);
    private static readonly Color CrimsonRed = new(246, 26, 40);
    private static readonly Color EmberScarlet = new(255, 92, 38);
    private static readonly Color CoreWhite = new(255, 230, 212);
    private static readonly Color MutedBlood = new(196, 138, 144);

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
            "helluvia01: Calamity Twin Scythes Shadow Form, HUD & 5-Slot Wheel",
            delegate
            {
                DrawOverlay(Main.spriteBatch);
                return true;
            },
            InterfaceScaleType.None
        ));
    }

    private static void DrawOverlay(SpriteBatch sb)
    {
        Player p = Main.LocalPlayer;
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<CalamityTwinScythes>())
            return;

        var sp = p.GetModPlayer<CalamityTwinScythesPlayer>();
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

        // 1. Никаких порталов:
        //    - При телепорте (Mist Shift) персонажа полностью накрывает густая чёрно-багрово-оранжевая тень!
        //    - При теневых рывках/скиллах вокруг игрока летит 3D теневой конус!
        if (sp.IsMistShifting)
        {
            float mp = sp.MistShiftProgress01;
            float envSz = MathHelper.Lerp(95f, 185f, mp);
            float t = Main.GlobalTimeWrappedHourly;
            EffectDrawing.DrawCalamityScytheVolumetricSmoke(sb, p.MountedCenter, envSz * 1.15f, envSz, t * 1.6f, 0.16f, 0.98f, 11.7f, new Vector2(0f, -1f));
            EffectDrawing.DrawCalamityScytheVolumetricSmoke(sb, p.MountedCenter, envSz * 0.92f, envSz * 1.12f, -t * 2.0f, 0.22f, 0.95f, 27.3f, new Vector2(0f, 1f));
            EffectDrawing.DrawCalamityScytheVolumetricSmoke(sb, p.MountedCenter, envSz * 0.72f, envSz * 0.78f, t * 2.6f, 0.12f, 0.96f, 41.9f, new Vector2(1f, 0f));
        }
        else if (sp.IsShadowConeDashing)
        {
            EffectDrawing.DrawCalamityScytheShadowCone(sb, p.MountedCenter, sp.ShadowConeDir, lengthPx: 205f, widthPx: 112f, opacity: 0.96f, seed: 11.7f);
            Vector2 back = -sp.ShadowConeDir;
            EffectDrawing.DrawCalamityScytheVolumetricSmoke(sb, p.MountedCenter + back * 36f, 138f, 88f, back.ToRotation(), 0.22f, 0.88f, 23.4f, back);
        }
        else if (sp.IsInShadowForm)
        {
            Vector2 flow = p.velocity.LengthSquared() > 1f ? Vector2.Normalize(p.velocity) : new Vector2(0f, -1f);
            EffectDrawing.DrawCalamityScytheVolumetricSmoke(sb, p.MountedCenter, 138f, 112f, flow.ToRotation(), 0.20f, 0.94f, 23.4f, flow);
        }

        // 2. Компактная строка статусов и КД всех 5 навыков под игроком
        float nextY = 20f;
        int charges = sp.ReadyLungeCharges;
        bool hasClone = sp.HasActiveShadowClone;

        string[] tags = new string[] { "DASH", "MIST", "FLURRY", "LUNGE", "CLONE" };
        string cdLine = "";
        for (int i = 0; i < 5; i++)
        {
            int cd = sp.GetSkillCooldown(i);
            string kLbl = WeaponSkillKeybindSystem.GetSlotKeyLabel(i);
            if (i > 0) cdLine += "  ";
            if (i == 3)
                cdLine += charges > 0
                    ? (cd > 0 ? $"{kLbl}:LUNGE({charges}) {cd / 60f:0.0}s" : $"{kLbl}:LUNGE({charges}/3)")
                    : $"{kLbl}:LUNGE {sp.ShortestLungeChargeCd / 60f:0.0}s";
            else if (i == 4 && hasClone)
                cdLine += $"{kLbl}:RECALL!";
            else
                cdLine += cd > 0 ? $"{kLbl}:{tags[i]} {cd / 60f:0.0}s" : $"{kLbl}:{tags[i]} RDY";
        }
        Vector2 cOrig = font.MeasureString(cdLine) * 0.5f;
        Vector2 cPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
        sb.DrawString(font, cdLine, cPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, cOrig, 0.48f, SpriteEffects.None, 0f);
        sb.DrawString(font, cdLine, cPos, MutedBlood, 0f, cOrig, 0.48f, SpriteEffects.None, 0f);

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

        if (sp.SkillWheel.IsOpen)
        {
            CalamityScytheWheelSlot[] slots = new CalamityScytheWheelSlot[]
            {
                new("Shadow-Dash", "4s • Shadow + Dual Cross", 45, sp.GetSkillCooldown(0), CalamityTwinScythesPlayer.SkillCooldownTicks[0], p.statMana >= 45, CrimsonRed),
                new("Mist Shift", "8s • Anytime >=750px Safe", 60, sp.GetSkillCooldown(1), CalamityTwinScythesPlayer.SkillCooldownTicks[1], p.statMana >= 60, CoreWhite),
                new("Severance Flurry", "21s • Hold 8s • PixelSort", 110, sp.GetSkillCooldown(2), CalamityTwinScythesPlayer.SkillCooldownTicks[2], p.statMana >= 110, EmberScarlet),
                new($"Phantom Lunge ({charges}/3)", "3× 20s • Invuln Dash/Lunge", 55, sp.GetSkillCooldown(3), charges > 0 ? CalamityTwinScythesPlayer.LungeBetweenUseCdTicks : CalamityTwinScythesPlayer.SingleLungeChargeCdTicks, charges > 0 && p.statMana >= 55, CrimsonRed),
                new(hasClone ? "Recall Now!" : "Shadow Twin", hasClone ? "Criss-Cross + Weave Back" : "9s • Drop Clone -> Recall", hasClone ? 0 : 70, sp.GetSkillCooldown(4), CalamityTwinScythesPlayer.SkillCooldownTicks[4], hasClone || p.statMana >= 70, EmberScarlet)
            };
            sp.SkillWheel.Draw(sb, slots, AbyssBlack, CrimsonRed, CoreWhite);
        }
    }
}

/// <summary>
/// Calamity Twin Scythes — Тир 9 #5/5 (Post-Supreme Witch, Calamitas · DamageClass.Melee · v95).
/// </summary>
public sealed class CalamityTwinScythes : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/CalamityTwinScythes/CalamityTwinScythes";
    public const string GlowAssetPath = "helluvia01/Content/Assets/CalamityTwinScythes/CalamityTwinScythes_Glow";
    public const string LeftAssetPath = "helluvia01/Content/Assets/CalamityTwinScythes/CalamityTwinScythes_Left";
    public const string LeftGlowAssetPath = "helluvia01/Content/Assets/CalamityTwinScythes/CalamityTwinScythes_Left_Glow";
    public const string RightAssetPath = "helluvia01/Content/Assets/CalamityTwinScythes/CalamityTwinScythes_Right";
    public const string RightGlowAssetPath = "helluvia01/Content/Assets/CalamityTwinScythes/CalamityTwinScythes_Right_Glow";

    private static readonly Color CrimsonRed = new(246, 26, 40);
    private static readonly Color EmberScarlet = new(255, 92, 38);
    private static readonly Color CoreWhite = new(255, 230, 212);

    protected override DamageClass DefaultDamageType => DamageClass.Melee;
    protected override int SwingType => ModContent.ProjectileType<CalamityScytheDualSpinHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: CrimsonRed,
            SecondaryColor: EmberScarlet,
            Intensity: 2.85f,
            Spread: 0.44f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.46f,
            CoreOpacity: 1.50f,
            PulseSpeed: 6.2f,
            PulseAmplitude: 0.22f,
            WorldLight: new Vector3(1.05f, 0.16f, 0.22f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Red,
        Value = Item.sellPrice(gold: 88),
        Damage = 780,
        Crit = 32,
        Knockback = 8.5f,
        UseTicks = 8, // +15% скорости атаки!
        AutoReuse = true,

        Grip = new Vector2(128f, 128f),
        TipAngle = 0f,
        Length = 148f,
        Scale = 0.34f,
        HitBox = 48f,

        BladeLight = new Vector3(1.05f, 0.16f, 0.22f),
        SheenColor = CrimsonRed,
        SwingSound = SoundID.Item71 with { Pitch = -0.16f, PitchVariance = 0.14f, Volume = 0.92f },

        IdleStance = null,

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: CrimsonRed,
            DarkColor: new Color(10, 2, 5),
            HighlightColor: CoreWhite,
            AuraColor: EmberScarlet,
            OutlineColor: new Color(6, 1, 3),
            WaveSpeed: 6.0f,
            BobAmplitude: 0.65f,
            EmberCount: 24,
            ShowDivider: true,
            DividerWidth: 660f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Supreme Calamitas Twin Brimstone Reaper Scythes — Melee • Tier 9 (5/5)", CrimsonRed),

                TooltipEntry.Ability("LMB — High-Speed Dual 3D 360° Brimstone Crescents (2× Reach & Fast Dissolve)", CoreWhite),
                TooltipEntry.Text("Simultaneously whips BOTH one-handed scythes in tilted 3D 360° crimson crescents with 2× reach,\nleaving rapidly dissolving burgundy-scarlet trails and stacking [c/FF5C26:Primordial Flame]!"),

                TooltipEntry.Ability("RMB (Hold -> Release) or Global [Weapon Skill 1–5] Hotkeys (Full CD on Swap)", EmberScarlet),
                TooltipEntry.Bullet("[c/F61A28:1. Crimson Shadow-Dash (4s • 45 MP):] Shadow-form rush scattering dissolving 3D shadow-smoke backward -> red CrossFlare & dual simultaneous cross-slashes!"),
                TooltipEntry.Bullet("[c/FFE6D4:2. Abyssal Mist Shift (8s • 60 MP • Usable ANYTIME):] 0.3s condensing 3D mist warp to safety >=750px from boss + 0.2s invulnerability!"),
                TooltipEntry.Bullet("[c/FF5C26:3. Severance Flurry (21s • 110 MP • HOLD up to 8s):] Dual BLACK+RED / RED+BLACK PixelSort flashes -> relentless diagonal slashes with 3D mist, cursor movement & auto-targeting!"),
                TooltipEntry.Bullet("[c/F61A28:4. Phantom Fang Lunge (3× 20s • 2s gap • 55 MP):] Invuln shadow dash -> 0.3s vulnerable hover -> invuln lunge; taking damage right after warps safely >=200px away!"),
                TooltipEntry.Bullet("[c/FF5C26:5. Shadow Twin Recall (9s • 70 MP):] Drops a shadow clone; recast unleashes a criss-cross cleave & bullet-weaves back to it in shadow form (vulnerable)!"),

                TooltipEntry.Quote(
                    "«Two crescent shadows carved from the witch's last ember.»"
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
        var sp = player.GetModPlayer<CalamityTwinScythesPlayer>();
        if (sp.HasActiveSkillHoldout || sp.IsMistShifting)
            return false;

        if (player.altFunctionUse == 2)
            return false;

        if (sp.SkillWheel.IsOpen)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<CalamityScytheDualSpinHoldout>()] > 0)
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

        Vector2 aim = (Main.MouseWorld - player.MountedCenter).SafeNormalize(Vector2.UnitX * player.direction);
        var comboPlayer = player.GetModPlayer<MeleeComboPlayer>();
        int baseDur = Math.Max(8, player.itemAnimationMax);
        // 6-шаговый 3D-танец Mycelium Crescent (+15% скорости и +15% радиуса!)
        int step = comboPlayer.AdvanceCustomCombo(Type, comboCount: 6, durationTicks: baseDur, comboWindowTicks: 56);
        int dur = step == 5 ? Math.Max(10, baseDur + 2) : Math.Max(8, baseDur);

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<CalamityScytheDualSpinHoldout>(),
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
            .AddIngredient(ItemID.LunarBar, 24)
            .AddIngredient(ItemID.FragmentSolar, 14)
            .AddIngredient(ItemID.FragmentNebula, 14);

        int calMat = MeleeCrossMod.CalamityItem("AshesofAnnihilation", "BrimstoneSlag");
        int thorMat = MeleeCrossMod.ThoriumItem("InfernoEssence", "DeathEssence");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 8, ItemID.HellstoneBar, 18);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}
