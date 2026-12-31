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
/// Управляет готическим боевым колоколом-кадилом Bell of the Brimstone Requiem (Post-SCal · Тир 9 #3 · Melee · v93_3):
/// - В покое колокол НЕ проваливается в блоки: на земле он естественно тянется и скользит по тайлам за персонажем с искрами,
///   а в воздухе качается как тяжёлый маятник на багрово-железной цепи в тон корпуса;
/// - ЛКМ: 3-шаговое комбо-кадило на компактной (-30%) багрово-железной цепи;
/// - Навыки (удержание ПКМ -> отпускание или глобальные бинды Weapon Skill 1–4):
///   1. Tolling Bell / Bell Warp (3× 18с КД, 0с между расстановкой, макс. 3 шт., длит. 9с, мин. дистанция 430px):
///      подвешивает соборный фонарь-колокол; повторная активация ПРЯМО НА ФОНАРЕ телепортирует игрока к нему (КД 30с),
///      уничтожая фонарь и запуская ВСЕ его эффекты удара (500px 2D shockwave + PF + цепь + лучи по всем врагам)!
///   2. Censer Whip-Vortex (14с • 100 MP): 2.2с раскрутка цепи вокруг себя (240->440px, свободный WASD), сжигает снаряды;
///   3. Bell of Doom (28с • 130 MP • 9с): мир погружается в черноту (с плавным возвращением за 1.5с) и сильное глушение звуков,
///      колокол широко освещает экран красным светом и каждые 1.5с выпускает густой сигаретный дым (~500px), ×8 shockwave,
///      +20% стаков Primordial Flame и +25% лучи сверху по всем врагам в экране + 300px (+50% MS, 100% ctrl, 10..15 HP/s);
///   4. Requiem Parry (0.20с окно с сильным замедлением • 8с КД неуспех / 30с КД успех): ставит контр-колокол (луч 25 PF по всем)
///      и телепортирует игрока >=700px от нанёсшего урон врага/босса!
/// </summary>
public sealed class BrimstoneRequiemBellPlayer : ModPlayer
{
    public const int SkillHangTollingBell = 0;  // 3× 18с КД, 0с между бросками, >=430px; на фонаре -> Bell Warp (30с КД)!
    public const int SkillCenserVortex = 1;     // 14с • 100 MP
    public const int SkillBellOfDoom = 2;       // 28с • 130 MP (9с домен тьмы!)
    public const int SkillRequiemParry = 3;     // 0.20с парирование (8с КД при неуспехе / 30с КД при успехе!)

    public static readonly int[] SkillCooldownTicks = new int[] { 18 * 60, 14 * 60, 28 * 60, 30 * 60 };
    public static readonly int[] SkillManaCosts = new int[] { 55, 100, 130, 95 };

    public const int MaxHangingBells = 3;
    public const int SingleBellCooldownTicks = 18 * 60;
    public const int BellWarpCooldownTicks = 30 * 60;     // 30 сек КД телепорта на фонарь!
    public const float MinBellSpacingPx = 430f;           // Минимальное расстояние между фонарями = 430px (+80px)!
    public const int ParryWindowDurationTicks = 12;       // 0.20 сек окна парирования
    public const int ParryFailCooldownTicks = 8 * 60;     // 8 сек КД при неуспехе
    public const int ParrySuccessCooldownTicks = 30 * 60; // 30 сек КД при успехе

    private static readonly Color CharBlack = new(14, 4, 8);
    private static readonly Color BrimRed = new(255, 36, 46);
    private static readonly Color EmberOrange = new(255, 138, 42);
    private static readonly Color CoreWhite = new(255, 236, 206);

    public readonly WeaponSkillWheelController SkillWheel = new();

    private WeaponSwapCooldownTracker _swapCdTracker;
    private readonly int[] _bellChargeCds = new int[MaxHangingBells];
    private int _bellWarpCdTicks;
    private readonly int[] _skillCds = new int[4];

    // Bell of Doom бафф (+50% MS, 100% movement control, 10..15 HP/s)
    private int _bellOfDoomBuffTicks;
    private float _bellOfDoomRegenPerSec = 10f;

    // Удержание Vortex (отслеживание хоткея / мыши + скейлинг MS и отзывчивости -50% -> +50% за 5с!)
    private KeyboardState _prevKeyState;
    private Keys _trackedChannelKey = Keys.None;
    private bool _trackedChannelMiddleMouse;
    private int _trackedChannelSlot = -1;
    private bool _launchedFromWheel;
    private int _vortexChannelTicks;
    private float _vortexCharge01;
    private bool _vortexOverdriveReady;

    // Requiem Parry
    private int _parryWindowTicks;
    private int _postParryImmuneTicks;
    private int _shadowTicks;

    // Живая физика маятника + скольжение колокола по тайлам в idle!
    private float _pendulumAngle;
    private float _pendulumAngVel;
    private float _idleGroundTrailX;
    private bool _idleBellSlidingOnFloor;
    private Vector2 _prevPlayerVel;

    public float BellHitFlashTicks { get; private set; }
    public float LastComboExitAngle { get; private set; }
    public int LastComboExitTicks { get; private set; }

    public bool IsBellOfDoomActive => _bellOfDoomBuffTicks > 0;
    public float BellOfDoomRegenPerSec => _bellOfDoomRegenPerSec;
    public bool IsVortexChanneling => _vortexChannelTicks > 0;
    public float VortexCharge01 => _vortexCharge01;
    public bool IsVortexOverdriveReady => _vortexChannelTicks > 0 && _vortexOverdriveReady;
    public bool IsParryWindowActive => _parryWindowTicks > 0;
    public float ParryWindow01 => Math.Clamp(_parryWindowTicks / (float)ParryWindowDurationTicks, 0f, 1f);
    public int BellWarpCooldownLeft => _bellWarpCdTicks;
    public float PendulumAngle => _pendulumAngle;

    public bool HasActiveHoldout =>
        Player.ownedProjectileCounts[ModContent.ProjectileType<BrimstoneBellComboHoldout>()] > 0
        || Player.ownedProjectileCounts[ModContent.ProjectileType<BrimstoneCenserVortexHoldout>()] > 0;

    public int ReadyBellCharges
    {
        get
        {
            int c = 0;
            for (int i = 0; i < MaxHangingBells; i++)
                if (_bellChargeCds[i] <= 0) c++;
            return c;
        }
    }

    public int ShortestBellChargeCd
    {
        get
        {
            int best = int.MaxValue;
            for (int i = 0; i < MaxHangingBells; i++)
                if (_bellChargeCds[i] > 0 && _bellChargeCds[i] < best) best = _bellChargeCds[i];
            return best == int.MaxValue ? 0 : best;
        }
    }

    public int ActiveHangingBellCount
    {
        get
        {
            int t = ModContent.ProjectileType<BrimstoneTollingAnchorBell>();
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

    public int GetSkillCooldown(int slot)
    {
        if (slot == SkillHangTollingBell)
            return ReadyBellCharges > 0 ? 0 : ShortestBellChargeCd;
        return (slot >= 0 && slot < 4) ? _skillCds[slot] : 0;
    }

    public bool TryFindAnchoredTollingBellNear(Vector2 worldPoint, out int projIdx, float maxDistPx = 115f)
    {
        projIdx = -1;
        int t = ModContent.ProjectileType<BrimstoneTollingAnchorBell>();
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
            }
        }
        return projIdx >= 0;
    }

    public void GrantBellOfDoomBuff(int ticks, float regenPerSec)
    {
        _bellOfDoomBuffTicks = Math.Max(_bellOfDoomBuffTicks, ticks);
        _bellOfDoomRegenPerSec = Math.Clamp(regenPerSec, 10f, 15f);
    }

    public void ReportVortexChannel(float charge01, bool overdriveReady, int ticks = 3)
    {
        _vortexChannelTicks = Math.Max(_vortexChannelTicks, ticks);
        _vortexCharge01 = Math.Clamp(charge01, 0f, 1f);
        _vortexOverdriveReady = overdriveReady;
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

    public void RecordComboExitAngle(float angle)
    {
        LastComboExitAngle = angle;
        LastComboExitTicks = 28;
    }

    public void TriggerBellHitFlash(float ticks = 12f) =>
        BellHitFlashTicks = MathF.Max(BellHitFlashTicks, ticks);

    /// <summary>
    /// Ищет верхнюю границу ближайшего твёрдого тайла или платформы под/вокруг колокола,
    /// чтобы в idle он НЕ проваливался сквозь пол, а красиво ездил/скользил по тайлам!
    /// </summary>
    private static bool TryFindTileFloorY(float worldX, float minSearchY, float maxSearchY, out float floorY)
    {
        floorY = 0f;
        int tx = (int)MathF.Floor(worldX / 16f);
        int tyMin = (int)MathF.Floor(minSearchY / 16f);
        int tyMax = (int)MathF.Floor(maxSearchY / 16f);

        for (int ty = tyMin; ty <= tyMax; ty++)
        {
            if (!WorldGen.InWorld(tx, ty, 2))
                continue;
            Tile tile = Framing.GetTileSafely(tx, ty);
            if (!tile.HasUnactuatedTile)
                continue;
            bool isSolid = Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType];
            if (!isSolid)
                continue;

            float topY = ty * 16f + (tile.IsHalfBlock ? 8f : 0f);
            if (topY >= minSearchY - 6f)
            {
                floorY = topY;
                return true;
            }
        }
        return false;
    }

    public void GetIdleHandleAndBellPose(out Vector2 handleWorld, out Vector2 bellWorld, out float handleRot, out float bellRot)
    {
        int dir = Player.direction;
        float armRot = (-0.58f) * dir;
        handleWorld = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, armRot) + new Vector2(4f * dir, 2f);
        handleRot = (dir >= 0 ? -0.35f : 0.35f);

        const float chainLen = 40f;
        const float bellBottomHalf = 19f;
        Vector2 downDir = new Vector2(MathF.Sin(_pendulumAngle), MathF.Cos(_pendulumAngle));
        Vector2 rawBell = handleWorld + downDir * chainLen;

        // Проверяем твёрдые тайлы под колоколом — если колокол упирается в пол, он едет по тайлам, не проваливаясь!
        float probeX = rawBell.X + _idleGroundTrailX * 0.35f;
        if (TryFindTileFloorY(probeX, handleWorld.Y + 4f, rawBell.Y + bellBottomHalf + 8f, out float floorY)
            && rawBell.Y + bellBottomHalf > floorY)
        {
            _idleBellSlidingOnFloor = true;
            float clampedY = MathF.Max(handleWorld.Y + 6f, floorY - bellBottomHalf);
            float dy = MathF.Max(0f, clampedY - handleWorld.Y);
            float maxHoriz = MathF.Sqrt(MathF.Max(0f, chainLen * chainLen - dy * dy));

            // Колокол тянется за персонажем по тайлам и слегка заваливается назад от трения!
            float desiredOffX = Math.Clamp(_idleGroundTrailX, -maxHoriz, maxHoriz);
            if (MathF.Abs(desiredOffX) < 6f)
                desiredOffX = -dir * MathF.Min(maxHoriz, 12f);

            bellWorld = new Vector2(handleWorld.X + desiredOffX, clampedY);

            // Повторная проверка высоты тайла в итоговой X-точке (чтобы плавно заезжать на ступеньки/подъёмы!)
            if (TryFindTileFloorY(bellWorld.X, handleWorld.Y + 2f, bellWorld.Y + bellBottomHalf + 6f, out float exactFloorY)
                && bellWorld.Y + bellBottomHalf > exactFloorY)
            {
                bellWorld.Y = MathF.Max(handleWorld.Y + 4f, exactFloorY - bellBottomHalf);
            }

            Vector2 fromHand = bellWorld - handleWorld;
            float chainAng = MathF.Atan2(fromHand.X, MathF.Max(4f, fromHand.Y));
            bellRot = Math.Clamp(-chainAng * 0.65f - Player.velocity.X * 0.035f, -0.72f, 0.72f);
        }
        else
        {
            _idleBellSlidingOnFloor = false;
            bellWorld = rawBell;
            bellRot = -_pendulumAngle * 0.85f;
        }
    }

    private bool ConsumeOneBellCharge()
    {
        for (int i = 0; i < MaxHangingBells; i++)
        {
            if (_bellChargeCds[i] <= 0)
            {
                _bellChargeCds[i] = SingleBellCooldownTicks; // 18с КД
                return true;
            }
        }
        return false;
    }

    private void EnforceMaxHangingBells()
    {
        int t = ModContent.ProjectileType<BrimstoneTollingAnchorBell>();
        int oldestIdx = -1;
        int minTimeLeft = int.MaxValue;
        int count = 0;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Player.whoAmI || p.type != t)
                continue;
            count++;
            if (p.timeLeft < minTimeLeft)
            {
                minTimeLeft = p.timeLeft;
                oldestIdx = i;
            }
        }

        if (count >= MaxHangingBells && oldestIdx >= 0)
            Main.projectile[oldestIdx].Kill();
    }

    /// <summary>
    /// Гарантирует минимальную дистанцию `>= 430px` между новым и всеми уже стоящими `Tolling Bell`!
    /// </summary>
    private Vector2 EnforceMinBellSpacing(Vector2 rawPos)
    {
        int t = ModContent.ProjectileType<BrimstoneTollingAnchorBell>();
        Span<Vector2> existing = stackalloc Vector2[MaxHangingBells];
        int cnt = 0;
        for (int i = 0; i < Main.maxProjectiles && cnt < MaxHangingBells; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || p.owner != Player.whoAmI || p.type != t)
                continue;
            existing[cnt++] = p.ModProjectile is BrimstoneTollingAnchorBell b ? b.TargetAnchorPos : p.Center;
        }
        if (cnt == 0)
            return rawPos;

        const float minR = MinBellSpacingPx + 4f;
        const float minRSq = minR * minR;
        Vector2 pos = rawPos;

        for (int iter = 0; iter < 10; iter++)
        {
            bool pushed = false;
            for (int k = 0; k < cnt; k++)
            {
                Vector2 diff = pos - existing[k];
                float dSq = diff.LengthSquared();
                if (dSq < minRSq)
                {
                    Vector2 pushDir = dSq > 4f
                        ? Vector2.Normalize(diff)
                        : ((k * 2.1f) + 0.4f).ToRotationVector2();
                    pos = existing[k] + pushDir * minR;
                    pushed = true;
                }
            }
            if (!pushed)
                break;
        }
        return pos;
    }

    private Vector2 ResolveAttackerPosition(Player.HurtInfo info)
    {
        int npcIdx = info.DamageSource.SourceNPCIndex;
        if (npcIdx >= 0 && npcIdx < Main.maxNPCs && Main.npc[npcIdx].active)
            return Main.npc[npcIdx].Center;

        int projIdx = info.DamageSource.SourceProjectileLocalIndex;
        if (projIdx >= 0 && projIdx < Main.maxProjectiles && Main.projectile[projIdx].active)
        {
            NPC? boss = CombatTargetingHelper.FindBossOrHighestHpTarget(Player.MountedCenter, 2800f);
            if (boss != null)
                return boss.Center;
            return Main.projectile[projIdx].Center;
        }

        NPC? fallbackBoss = CombatTargetingHelper.FindBossOrHighestHpTarget(Player.MountedCenter, 2800f);
        return fallbackBoss != null ? fallbackBoss.Center : Player.MountedCenter;
    }

    private bool TryExecuteRequiemParryCounter(Player.HurtInfo info)
    {
        if (_parryWindowTicks <= 0)
            return false;

        _parryWindowTicks = 0;
        _skillCds[SkillRequiemParry] = ParrySuccessCooldownTicks; // Успех -> КД 30 сек!
        _postParryImmuneTicks = 26;
        _shadowTicks = 18;
        Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, 26));

        Vector2 startPos = Player.MountedCenter;
        Vector2 threatCenter = ResolveAttackerPosition(info);
        Vector2 away = (startPos - threatCenter).SafeNormalize(new Vector2(-Player.direction, -0.45f));

        Item held = Player.HeldItem;
        int dmg = held.type == ModContent.ItemType<BrimstoneRequiemBell>()
            ? Player.GetWeaponDamage(held)
            : Math.Max(650, (int)Player.GetTotalDamage(DamageClass.Melee).ApplyTo(720f));
        float kb = held.type == ModContent.ItemType<BrimstoneRequiemBell>() ? Player.GetWeaponKnockback(held) : 9f;

        if (Player.whoAmI == Main.myPlayer)
        {
            Projectile.NewProjectile(
                Player.GetSource_ItemUse(held),
                startPos,
                Vector2.Zero,
                ModContent.ProjectileType<BrimstoneParryCounterBell>(),
                dmg,
                kb * 1.6f,
                Player.whoAmI
            );
        }

        Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
            Player,
            startPos,
            minDist: 700f,
            maxDist: 1120f,
            preferredDir: away,
            avoidCenter: threatCenter,
            minDistFromAvoid: 700f,
            requireClearPath: true
        );
        if (Vector2.Distance(safeSpot, threatCenter) < 700f)
        {
            Vector2 pushed = threatCenter + (safeSpot - threatCenter).SafeNormalize(away) * 750f;
            safeSpot = ProjectileWeavePathfinder.HasUnobstructedRoute(Player, startPos, pushed)
                ? pushed
                : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(Player, startPos, pushed);
        }

        ProjectileWeavePathfinder.TrySafeBlinkTo(Player, safeSpot, out Vector2 landed);
        BrimstoneRequiemAfterglowSystem.EmitCrimsonWarpCorridor(startPos, landed, widthPx: 28f, maxAge: 28);

        if (!Main.dedServ)
        {
            EffectDrawing.PlayCathedralBellTollSound(startPos, pitchShift: -0.18f, volume: 1.0f, isHeavy: true);
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.24f, Volume = 0.96f }, landed);
            EffectDrawing.SpawnParallaxNeedleWave(startPos, 28, 16f, 62f, BrimRed, CoreWhite, 0.87f, 8, 18, 1.44f);
            EffectDrawing.SpawnParallaxNeedleWave(landed, 22, 14f, 52f, EmberOrange, CoreWhite, 0.87f, 7, 16, 1.32f);
            if (Player.whoAmI == Main.myPlayer)
            {
                CombatText.NewText(Player.Hitbox, EmberOrange, "✦ REQUIEM PARRY! (25× PF BEAM • >=700px SAFE!) ✦", dramatic: true);
                WeaponScreenEffectSystem.TriggerFisheye(Player, landed, -0.32f, 0.88f, 0.14f, held, 0.94f);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(startPos, Vector2.UnitY, 11.0f, 12f, 12, 2200f));
            }
        }
        return true;
    }

    public bool TryCastSkill(int slot, bool fromWheel = false)
    {
        if (slot < 0 || slot >= 4 || Player.whoAmI != Main.myPlayer)
            return false;

        Item held = Player.HeldItem;
        int dmg = Player.GetWeaponDamage(held);
        float kb = Player.GetWeaponKnockback(held);
        IEntitySource src = Player.GetSource_ItemUse(held);
        Vector2 aim = (Main.MouseWorld - Player.MountedCenter).SafeNormalize(Vector2.UnitX * Player.direction);

        if (slot == SkillHangTollingBell)
        {
            // Пункт 11: Активация Tolling Bell ПРЯМО НА ФОНАРЕ -> телепорт к фонарю (КД 30с), фонарь исчезает,
            // но срабатывают ВСЕ его эффекты удара (500px shockwave + PF + цепь + лучи по всем врагам)!
            if (TryFindAnchoredTollingBellNear(Main.MouseWorld, out int targetBellIdx, maxDistPx: 115f))
            {
                if (_bellWarpCdTicks > 0)
                {
                    if (!Main.dedServ)
                        CombatText.NewText(Player.Hitbox, BrimRed, $"Bell Warp CD {_bellWarpCdTicks / 60f:0.0}s");
                    return false;
                }

                Projectile bellProj = Main.projectile[targetBellIdx];
                Vector2 startPos = Player.MountedCenter;
                Vector2 destPos = bellProj.Center;

                _bellWarpCdTicks = BellWarpCooldownTicks; // 30 сек КД!
                _postParryImmuneTicks = Math.Max(_postParryImmuneTicks, 15);
                _shadowTicks = Math.Max(_shadowTicks, 14);
                Player.SetImmuneTimeForAllTypes(Math.Max(Player.immuneTime, 15));

                ProjectileWeavePathfinder.TrySafeBlinkTo(Player, destPos, out Vector2 landed);
                BrimstoneRequiemAfterglowSystem.EmitCrimsonWarpCorridor(startPos, landed, widthPx: 26f, maxAge: 26);

                // Происходят ВСЕ эффекты удара фонаря, после чего сам фонарь исчезает!
                if (bellProj.ModProjectile is BrimstoneTollingAnchorBell bell)
                    bell.TriggerChainToll(Player, bypassCd: true);
                bellProj.Kill();

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.28f, Volume = 0.96f }, landed);
                    CombatText.NewText(Player.Hitbox, EmberOrange, "✦ BELL WARP DETONATION! (30s CD) ✦", dramatic: true);
                }
                return true;
            }

            // Обычная установка нового Tolling Bell (3 заряда по 18с, 0с между бросками, мин. дистанция 430px!)
            if (ReadyBellCharges <= 0)
            {
                if (!Main.dedServ)
                    CombatText.NewText(Player.Hitbox, BrimRed, $"Bell CD {ShortestBellChargeCd / 60f:0.0}s");
                return false;
            }

            int manaBell = SkillManaCosts[SkillHangTollingBell];
            if (!Player.CheckMana(manaBell, pay: true))
            {
                if (!Main.dedServ)
                    CombatText.NewText(Player.Hitbox, BrimRed, $"Need {manaBell} Mana!");
                return false;
            }

            ConsumeOneBellCharge();
            Player.manaRegenDelay = (int)Player.maxRegenDelay;

            EnforceMaxHangingBells();
            Vector2 targetPos = Main.MouseWorld;
            Vector2 delta = targetPos - Player.MountedCenter;
            if (delta.Length() > 960f)
                targetPos = Player.MountedCenter + Vector2.Normalize(delta) * 960f;
            targetPos = EnforceMinBellSpacing(targetPos);

            Vector2 throwDir = (targetPos - Player.MountedCenter).SafeNormalize(aim);
            Projectile.NewProjectile(
                src,
                Player.MountedCenter + throwDir * 24f,
                throwDir * 42f,
                ModContent.ProjectileType<BrimstoneTollingAnchorBell>(),
                dmg,
                kb * 1.2f,
                Player.whoAmI,
                ai0: targetPos.X,
                ai1: targetPos.Y,
                ai2: held.type
            );
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.22f, Volume = 0.92f }, Player.MountedCenter);
            return true;
        }

        if (_skillCds[slot] > 0)
            return false;

        if (slot == SkillCenserVortex && Player.ownedProjectileCounts[ModContent.ProjectileType<BrimstoneCenserVortexHoldout>()] > 0)
            return false;

        int manaCost = SkillManaCosts[slot];
        if (!Player.CheckMana(manaCost, pay: true))
        {
            if (!Main.dedServ)
                CombatText.NewText(Player.Hitbox, BrimRed, $"Need {manaCost} Mana!");
            return false;
        }

        Player.manaRegenDelay = (int)Player.maxRegenDelay;

        switch (slot)
        {
            case SkillCenserVortex:
                _skillCds[slot] = SkillCooldownTicks[slot];
                KillActiveComboHoldouts();
                CaptureChannelKeyForSlot(SkillCenserVortex, fromWheel);
                Projectile.NewProjectile(
                    src,
                    Player.MountedCenter,
                    aim,
                    ModContent.ProjectileType<BrimstoneCenserVortexHoldout>(),
                    dmg,
                    kb * 1.3f,
                    Player.whoAmI,
                    ai0: held.type
                );
                break;

            case SkillBellOfDoom:
                {
                    _skillCds[slot] = SkillCooldownTicks[slot];
                    int doomT = ModContent.ProjectileType<BrimstoneBellOfDoom>();
                    for (int i = 0; i < Main.maxProjectiles; i++)
                    {
                        Projectile p = Main.projectile[i];
                        if (p.active && p.owner == Player.whoAmI && p.type == doomT)
                            p.Kill();
                    }

                    Vector2 placePos = Main.MouseWorld;
                    Vector2 d = placePos - Player.MountedCenter;
                    if (d.Length() > 820f)
                        placePos = Player.MountedCenter + Vector2.Normalize(d) * 820f;

                    Projectile.NewProjectile(
                        src,
                        placePos,
                        Vector2.Zero,
                        doomT,
                        dmg,
                        kb * 1.8f,
                        Player.whoAmI,
                        ai0: held.type
                    );
                    if (!Main.dedServ)
                    {
                        EffectDrawing.PlayCathedralBellTollSound(placePos, pitchShift: -0.24f, volume: 1.0f, isHeavy: true);
                        CombatText.NewText(Player.Hitbox, BrimRed, "✦ BELL OF DOOM — THE WORLD FALLS INTO DARKNESS! ✦", dramatic: true);
                    }
                }
                break;

            case SkillRequiemParry:
                _skillCds[SkillRequiemParry] = ParryFailCooldownTicks;
                _parryWindowTicks = ParryWindowDurationTicks;
                Player.velocity *= 0.45f;
                BrimstoneRequiemAfterglowSystem.EmitTollWave(Player.MountedCenter, 130f, isOverdrive: false, maxAge: 14, isTransparent: true);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item35 with { Pitch = -0.35f, Volume = 0.85f }, Player.MountedCenter);
                    CombatText.NewText(Player.Hitbox, CoreWhite, "✦ REQUIEM PARRY (0.20s)! ✦", dramatic: false);
                }
                break;
        }

        return true;
    }

    private void KillActiveComboHoldouts()
    {
        int comboT = ModContent.ProjectileType<BrimstoneBellComboHoldout>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (p.active && p.owner == Player.whoAmI && p.type == comboT)
                p.Kill();
        }
    }

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot)
    {
        if (_postParryImmuneTicks > 0)
            return false;
        return base.CanBeHitByNPC(npc, ref cooldownSlot);
    }

    public override bool CanBeHitByProjectile(Projectile proj)
    {
        if (_postParryImmuneTicks > 0)
            return false;
        return base.CanBeHitByProjectile(proj);
    }

    public override bool FreeDodge(Player.HurtInfo info)
    {
        if (_postParryImmuneTicks > 0)
            return true;

        if (_parryWindowTicks > 0 && TryExecuteRequiemParryCounter(info))
            return true;

        return base.FreeDodge(info);
    }

    public override void ResetEffects()
    {
        // КД тикает только пока оружие в руках (WeaponSwapCooldownTracker в PostUpdate!)

        if (_bellOfDoomBuffTicks > 0) _bellOfDoomBuffTicks--;
        if (_vortexChannelTicks > 0)
        {
            _vortexChannelTicks--;
            if (_vortexChannelTicks == 0) { _vortexCharge01 = 0f; _vortexOverdriveReady = false; }
        }
        if (_parryWindowTicks > 0) _parryWindowTicks--;
        if (_postParryImmuneTicks > 0) _postParryImmuneTicks--;
        if (_shadowTicks > 0) _shadowTicks--;
        if (LastComboExitTicks > 0) LastComboExitTicks--;
        if (BellHitFlashTicks > 0f) BellHitFlashTicks = MathF.Max(0f, BellHitFlashTicks - 1f);
    }

    public override void PostUpdateEquips()
    {
        if (IsBellOfDoomActive)
        {
            Player.moveSpeed += 0.50f;
            Player.maxRunSpeed *= 1.50f;
            Player.accRunSpeed *= 1.50f;
            Player.wingAccRunSpeed *= 1.45f;
            Player.runAcceleration *= 3.2f;
            Player.runSlowdown *= 3.6f;
        }

        if (IsVortexChanneling)
        {
            // Vortex: скорость бега и отзывчивость управления скейлятся от -50% на старте до +50% через 5.0 сек!
            float msMult = MathHelper.Lerp(0.50f, 1.50f, _vortexCharge01);
            float accelMult = MathHelper.Lerp(0.50f, 2.55f, _vortexCharge01);
            float slowMult = MathHelper.Lerp(0.50f, 2.85f, _vortexCharge01);

            Player.moveSpeed *= msMult;
            Player.maxRunSpeed *= msMult;
            Player.accRunSpeed *= msMult;
            Player.wingAccRunSpeed *= msMult;
            Player.runAcceleration *= accelMult;
            Player.runSlowdown *= slowMult;
        }

        if (IsParryWindowActive)
        {
            Player.moveSpeed *= 0.35f;
            Player.maxRunSpeed *= 0.32f;
            Player.accRunSpeed *= 0.32f;
            Player.wingAccRunSpeed *= 0.32f;
        }
    }

    public override void UpdateLifeRegen()
    {
        if (IsBellOfDoomActive)
        {
            Player.lifeRegenTime = Math.Max(Player.lifeRegenTime, 120);
            Player.lifeRegen += (int)MathF.Round(_bellOfDoomRegenPerSec * 2f);
        }
    }

    public override void PostUpdate()
    {
        if (_shadowTicks > 0)
        {
            Player.armorEffectDrawShadow = true;
            Player.armorEffectDrawShadowEOCShield = true;
        }

        if (IsParryWindowActive && Player.active && !Player.dead)
        {
            Player.velocity *= 0.72f;
        }
        else if (IsVortexChanneling && Player.active && !Player.dead && !Player.mount.Active && Player.dashDelay <= 0)
        {
            // Отзывчивость управления (movement) во время удержания Vortex: -50% в начале -> +50% через 5.0 сек!
            float targetMaxX = MathF.Max(Player.accRunSpeed, Player.maxRunSpeed);
            if (_vortexCharge01 > 0.50f)
            {
                float crisp01 = (_vortexCharge01 - 0.50f) * 2f; // 0..1 от 2.5с до 5.0с
                float snapRate = MathHelper.Lerp(0.08f, 0.34f, crisp01);
                float revDamp = MathHelper.Lerp(0.75f, 0.24f, crisp01);
                float stopDamp = MathHelper.Lerp(0.82f, 0.44f, crisp01);

                if (Player.controlLeft && !Player.controlRight)
                {
                    if (Player.velocity.X > 0f) Player.velocity.X *= revDamp;
                    Player.velocity.X = MathHelper.Lerp(Player.velocity.X, -targetMaxX, snapRate);
                }
                else if (Player.controlRight && !Player.controlLeft)
                {
                    if (Player.velocity.X < 0f) Player.velocity.X *= revDamp;
                    Player.velocity.X = MathHelper.Lerp(Player.velocity.X, targetMaxX, snapRate);
                }
                else if (MathF.Abs(Player.velocity.X) <= targetMaxX * 1.15f)
                {
                    Player.velocity.X *= stopDamp;
                    if (MathF.Abs(Player.velocity.X) < 0.15f) Player.velocity.X = 0f;
                }
            }
        }
        else if (IsBellOfDoomActive && Player.active && !Player.dead && !Player.mount.Active && Player.dashDelay <= 0)
        {
            float targetMaxX = MathF.Max(Player.accRunSpeed, Player.maxRunSpeed);
            if (Player.controlLeft && !Player.controlRight)
            {
                if (Player.velocity.X > 0f) Player.velocity.X *= 0.22f;
                Player.velocity.X = MathHelper.Lerp(Player.velocity.X, -targetMaxX, 0.34f);
            }
            else if (Player.controlRight && !Player.controlLeft)
            {
                if (Player.velocity.X < 0f) Player.velocity.X *= 0.22f;
                Player.velocity.X = MathHelper.Lerp(Player.velocity.X, targetMaxX, 0.34f);
            }
            else if (MathF.Abs(Player.velocity.X) <= targetMaxX * 1.15f)
            {
                Player.velocity.X *= 0.42f;
                if (MathF.Abs(Player.velocity.X) < 0.15f) Player.velocity.X = 0f;
            }
        }

        int itemType = ModContent.ItemType<BrimstoneRequiemBell>();
        bool holding = Player.active && !Player.dead && Player.HeldItem.type == itemType;
        if (_swapCdTracker.Update(holding, _skillCds, SkillCooldownTicks, _bellChargeCds, SingleBellCooldownTicks))
            _bellWarpCdTicks = BellWarpCooldownTicks;
        else if (holding && _bellWarpCdTicks > 0)
            _bellWarpCdTicks--;
        if (!holding)
        {
            SkillWheel.Close();
            _prevPlayerVel = Player.velocity;
            _prevKeyState = Main.keyState;
            return;
        }

        Vector2 accel = Player.velocity - _prevPlayerVel;
        _prevPlayerVel = Player.velocity;
        float torque = -0.048f * MathF.Sin(_pendulumAngle) - accel.X * 0.022f - Player.velocity.X * 0.0028f;
        _pendulumAngVel = (_pendulumAngVel + torque) * 0.92f;
        _pendulumAngle = Math.Clamp(_pendulumAngle + _pendulumAngVel, -0.88f, 0.88f);

        // Плавное отставание колокола при скольжении по тайлам за идущим персонажем!
        float targetTrailX = MathF.Abs(Player.velocity.X) > 0.6f
            ? -MathF.Sign(Player.velocity.X) * Math.Clamp(16f + MathF.Abs(Player.velocity.X) * 2.6f, 16f, 34f)
            : -Player.direction * 14f;
        _idleGroundTrailX = MathHelper.Lerp(_idleGroundTrailX, targetTrailX, 0.18f);

        if (Player.whoAmI == Main.myPlayer && !Player.CCed)
        {
            int pressedHotkey = WeaponSkillKeybindSystem.GetJustPressedSlot(maxSlots: 4);
            if (pressedHotkey >= 0)
            {
                SkillWheel.Close();
                TryCastSkill(pressedHotkey, fromWheel: false);
            }

            bool wheelAllowed = Player.ownedProjectileCounts[ModContent.ProjectileType<BrimstoneCenserVortexHoldout>()] == 0;
            if (SkillWheel.Update(Player, wheelAllowed, slotCount: 4, out int confirmedSlot))
                TryCastSkill(confirmedSlot, fromWheel: true);
        }

        if (!HasActiveHoldout)
        {
            float breath = MathF.Sin(Main.GlobalTimeWrappedHourly * 2.4f) * 0.02f;
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (-0.58f + breath) * Player.direction);

            if (!Main.dedServ)
            {
                GetIdleHandleAndBellPose(out _, out Vector2 bellPos, out _, out _);
                Lighting.AddLight(bellPos, new Vector3(0.96f, 0.18f, 0.22f));

                // При скольжении колокола по тайлам на ходу вылетают искры трения!
                if (_idleBellSlidingOnFloor && MathF.Abs(Player.velocity.X) > 1.8f && Main.GameUpdateCount % 3 == 0)
                {
                    Vector2 sparkPos = bellPos + new Vector2(0f, 16f);
                    Vector2 sparkVel = new Vector2(-MathF.Sign(Player.velocity.X) * Main.rand.NextFloat(2.2f, 5.2f), Main.rand.NextFloat(-3.2f, -1.0f));
                    ParticleSystem.Spawn(EffectDrawing.BrimstoneFlameEmberParticle, sparkPos, sparkVel, Main.rand.NextFloat(0.45f, 0.85f), 14);
                }
                else if (Main.GameUpdateCount % 4 == 0)
                {
                    ParticleSystem.Spawn(
                        Main.rand.NextBool(3) ? EffectDrawing.BrimstoneAshParticle : EffectDrawing.BrimstoneFlameEmberParticle,
                        bellPos + Main.rand.NextVector2Circular(12f, 12f),
                        new Vector2(Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-2.6f, -0.8f)),
                        Main.rand.NextFloat(0.45f, 0.88f), 16
                    );
                }
            }
        }

        _prevKeyState = Main.keyState;
    }

    public override void UpdateDead()
    {
        _swapCdTracker.ResetToFullCooldowns(_skillCds, SkillCooldownTicks, _bellChargeCds, SingleBellCooldownTicks);
        _bellWarpCdTicks = BellWarpCooldownTicks;
        _bellOfDoomBuffTicks = 0;
        _bellOfDoomRegenPerSec = 10f;
        _vortexChannelTicks = 0;
        _vortexCharge01 = 0f;
        _vortexOverdriveReady = false;
        _trackedChannelKey = Keys.None;
        _trackedChannelMiddleMouse = false;
        _trackedChannelSlot = -1;
        _parryWindowTicks = 0;
        _postParryImmuneTicks = 0;
        _shadowTicks = 0;
        _pendulumAngle = 0f;
        _pendulumAngVel = 0f;
        _idleGroundTrailX = 0f;
        _idleBellSlidingOnFloor = false;
        BellHitFlashTicks = 0f;
        LastComboExitTicks = 0;
        SkillWheel.Close();
    }

    public override void OnEnterWorld() => UpdateDead();
}

/// <summary>
/// В покое рисует рогатую рукоять, багрово-железную сплетённую цепь (в тон колокола!) и колокол,
/// который скользит по тайлам вместо проваливания в землю!
/// </summary>
public sealed class BrimstoneRequiemBellDrawLayer : PlayerDrawLayer
{
    private static readonly Color BrimRed = new(255, 36, 46);
    private static readonly Color EmberOrange = new(255, 138, 42);

    public override Position GetDefaultPosition() => new Between(PlayerDrawLayers.Torso, PlayerDrawLayers.ArmOverItem);

    public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
    {
        if (drawInfo.shadow != 0f)
            return false;
        Player p = drawInfo.drawPlayer;
        if (!p.active || p.dead || p.invis || p.HeldItem.type != ModContent.ItemType<BrimstoneRequiemBell>())
            return false;
        return !p.GetModPlayer<BrimstoneRequiemBellPlayer>().HasActiveHoldout;
    }

    protected override void Draw(ref PlayerDrawSet drawInfo)
    {
        Player p = drawInfo.drawPlayer;
        var bp = p.GetModPlayer<BrimstoneRequiemBellPlayer>();
        bp.GetIdleHandleAndBellPose(out Vector2 handleWorld, out Vector2 bellWorld, out float handleRot, out float bellRot);

        Texture2D handleTex = EffectDrawing.Texture(BrimstoneRequiemBell.HandleAssetPath).Value;
        Texture2D headTex = EffectDrawing.Texture(BrimstoneRequiemBell.HeadAssetPath).Value;
        Texture2D headGlow = EffectDrawing.Texture(BrimstoneRequiemBell.HeadGlowAssetPath).Value;
        Texture2D flatTex = EffectDrawing.Texture(BrimstoneRequiemBell.ChainAssetPath).Value;
        Texture2D edgeTex = EffectDrawing.Texture(BrimstoneRequiemBell.ChainEdgeAssetPath).Value;

        // 1. Багрово-железная сплетённая цепь (естественно провисает при скольжении колокола по полу!)
        Vector2 ringTop = bellWorld + new Vector2(0f, -19f).RotatedBy(bellRot);
        Vector2 chainStart = handleWorld + new Vector2(0f, 6f);
        float dist = Vector2.Distance(chainStart, ringTop);
        int links = Math.Clamp((int)MathF.Ceiling(dist / 9.5f), 2, 5);
        Vector2 midCtrl = (chainStart + ringTop) * 0.5f + new Vector2(0f, MathF.Max(0f, 36f - dist) * 0.28f);

        for (int pass = 0; pass < 2; pass++)
        {
            bool drawEdge = (pass == 1);
            Texture2D cTex = drawEdge ? edgeTex : flatTex;
            Vector2 cOrig = cTex.Size() * 0.5f;
            for (int i = 1; i <= links; i++)
            {
                bool isEdge = (i & 1) == 0;
                if (isEdge != drawEdge) continue;
                float t0 = (i - 1) / (float)links;
                float t1 = i / (float)links;
                float tm = (t0 + t1) * 0.5f;
                float inv = 1f - tm;
                Vector2 p0 = (1f - t0) * (1f - t0) * chainStart + 2f * (1f - t0) * t0 * midCtrl + t0 * t0 * ringTop;
                Vector2 p1 = (1f - t1) * (1f - t1) * chainStart + 2f * (1f - t1) * t1 * midCtrl + t1 * t1 * ringTop;
                Vector2 lPos = (inv * inv * chainStart + 2f * inv * tm * midCtrl + tm * tm * ringTop) - Main.screenPosition;
                float rot = (p1 - p0).ToRotation();
                drawInfo.DrawDataCache.Add(new DrawData(cTex, lPos, null, drawInfo.colorArmorBody, rot, cOrig, 0.44f, SpriteEffects.None, 0));
            }
        }

        // 2. Рогатая обсидиановая рукоять в ладони
        SpriteEffects hFx = p.direction < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        drawInfo.DrawDataCache.Add(new DrawData(handleTex, handleWorld - Main.screenPosition, null, drawInfo.colorArmorBody, handleRot, handleTex.Size() * 0.5f, 0.36f, hFx, 0));

        // 3. Соборный боевой колокол + раскалённое серное ядро _Head_Glow.png
        float pulse = 0.88f + 0.14f * MathF.Sin(Main.GlobalTimeWrappedHourly * 4.8f);
        float flash = Math.Clamp(bp.BellHitFlashTicks / 12f, 0f, 1f);
        Vector2 bellScr = bellWorld - Main.screenPosition;
        Vector2 hOrig = headTex.Size() * 0.5f;
        const float bellScale = 0.34f;

        drawInfo.DrawDataCache.Add(new DrawData(headTex, bellScr, null, drawInfo.colorArmorBody, bellRot, hOrig, bellScale, SpriteEffects.None, 0));
        drawInfo.DrawDataCache.Add(new DrawData(headGlow, bellScr, null, EffectDrawing.Emission(BrimRed, (1.65f + flash * 1.1f) * pulse), bellRot, hOrig, bellScale, SpriteEffects.None, 0));
        drawInfo.DrawDataCache.Add(new DrawData(headGlow, bellScr, null, EffectDrawing.Emission(EmberOrange, (0.65f + flash * 0.65f) * pulse), bellRot, hOrig, bellScale, SpriteEffects.None, 0));
    }
}

/// <summary>
/// HUD и 4-слотовое колесо навыков Bell of the Brimstone Requiem.
/// </summary>
public sealed class BrimstoneRequiemBellHudOverlay : ModSystem
{
    private static readonly Color CharBlack = new(14, 4, 8);
    private static readonly Color BrimRed = new(255, 36, 46);
    private static readonly Color EmberOrange = new(255, 138, 42);
    private static readonly Color CoreWhite = new(255, 236, 206);
    private static readonly Color MutedAsh = new(186, 146, 152);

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
            "helluvia01: Brimstone Requiem Bell HUD & Skill Wheel",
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
        if (p == null || !p.active || p.dead || p.HeldItem.type != ModContent.ItemType<BrimstoneRequiemBell>())
            return;

        var bp = p.GetModPlayer<BrimstoneRequiemBellPlayer>();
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

        int bells = bp.ActiveHangingBellCount;
        int charges = bp.ReadyBellCharges;
        float nextY = 20f;

        if (bp.IsVortexChanneling)
        {
            float vc = bp.VortexCharge01;
            int msPct = (int)MathF.Round(MathHelper.Lerp(-50f, 50f, vc));
            string vTxt = bp.IsVortexOverdriveReady
                ? "✦ VORTEX OVERDRIVE (5.0s+ • PF ON HIT • RELEASE FOR 3× PILLAR 60× PF!) ✦"
                : $"✦ CENSER VORTEX {vc * 5.0f:0.0}/5.0s • MS {(msPct >= 0 ? "+" : "")}{msPct}% • HOLD TO CHARGE! ✦";
            Vector2 vOrig = font.MeasureString(vTxt) * 0.5f;
            Vector2 vPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, vTxt, vPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, vOrig, 0.52f, SpriteEffects.None, 0f);
            sb.DrawString(font, vTxt, vPos, bp.IsVortexOverdriveReady ? EmberOrange : BrimRed, 0f, vOrig, 0.52f, SpriteEffects.None, 0f);
            EffectDrawing.DrawMeleeChargeBar(
                sb, p.Bottom + new Vector2(0f, nextY + 12f), vc, widthPx: 118f,
                darkColor: CharBlack,
                fillColor: bp.IsVortexOverdriveReady ? EmberOrange : BrimRed,
                coreColor: CoreWhite
            );
            nextY += 24f;
        }

        if (bp.IsBellOfDoomActive)
        {
            string dTxt = $"✦ BELL OF DOOM (+50% MS • 100% CTRL • +{bp.BellOfDoomRegenPerSec:0.0} HP/s) ✦";
            Vector2 dOrig = font.MeasureString(dTxt) * 0.5f;
            Vector2 dPos = p.Bottom + new Vector2(0f, nextY) - Main.screenPosition;
            sb.DrawString(font, dTxt, dPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, dOrig, 0.52f, SpriteEffects.None, 0f);
            sb.DrawString(font, dTxt, dPos, BrimRed, 0f, dOrig, 0.52f, SpriteEffects.None, 0f);
            nextY += 16f;
        }

        EffectDrawing.DrawMeleeChargeBar(
            sb, p.Bottom + new Vector2(0f, nextY), bells / 3f, widthPx: 102f,
            darkColor: CharBlack,
            fillColor: bells >= 3 ? EmberOrange : BrimRed,
            coreColor: CoreWhite
        );

        string warpStr = bp.BellWarpCooldownLeft > 0 ? $"WARP {bp.BellWarpCooldownLeft / 60f:0.0}s" : "WARP RDY";
        string bellTxt = bells > 0
            ? $"TOLLING BELLS {bells}/3 • CHARGES {charges}/3 • {warpStr}"
            : $"TOLLING BELLS 0/3 • CHARGES {charges}/3 • >=430px • {warpStr}";
        Vector2 bOrig = font.MeasureString(bellTxt) * 0.5f;
        Vector2 bPos = p.Bottom + new Vector2(0f, nextY + 14f) - Main.screenPosition;
        sb.DrawString(font, bellTxt, bPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, bOrig, 0.50f, SpriteEffects.None, 0f);
        sb.DrawString(font, bellTxt, bPos, bells > 0 ? EmberOrange : BrimRed, 0f, bOrig, 0.50f, SpriteEffects.None, 0f);

        bool anyCd = bp.ShortestBellChargeCd > 0 || bp.BellWarpCooldownLeft > 0;
        for (int i = 1; i < 4 && !anyCd; i++)
            if (bp.GetSkillCooldown(i) > 0) anyCd = true;

        if (anyCd)
        {
            string[] tags = new string[] { "BELL", "VORTEX", "DOOM", "PARRY" };
            string cdLine = "";
            for (int i = 0; i < 4; i++)
            {
                int cd = bp.GetSkillCooldown(i);
                string kLbl = WeaponSkillKeybindSystem.GetSlotKeyLabel(i);
                if (i > 0) cdLine += "  ";
                if (i == 0)
                    cdLine += charges > 0 ? $"{kLbl}:BELL ({charges}/3)" : $"{kLbl}:BELL {bp.ShortestBellChargeCd / 60f:0.0}s";
                else
                    cdLine += cd > 0 ? $"{kLbl}:{tags[i]} {cd / 60f:0.0}s" : $"{kLbl}:{tags[i]} RDY";
            }
            Vector2 cOrig = font.MeasureString(cdLine) * 0.5f;
            Vector2 cPos = p.Bottom + new Vector2(0f, nextY + 28f) - Main.screenPosition;
            sb.DrawString(font, cdLine, cPos + new Vector2(1.2f, 1.2f), Color.Black, 0f, cOrig, 0.48f, SpriteEffects.None, 0f);
            sb.DrawString(font, cdLine, cPos, MutedAsh, 0f, cOrig, 0.48f, SpriteEffects.None, 0f);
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

        if (bp.SkillWheel.IsOpen)
        {
            bool hoveringBell = bp.TryFindAnchoredTollingBellNear(Main.MouseWorld, out _, 115f);
            string s1Title = hoveringBell ? "Bell Warp!" : $"Tolling Bell ({charges}/3)";
            string s1Sub = hoveringBell ? "Warp + Detonate • 30s CD" : "9s • >=430px • 500px Chain";
            int s1Cd = hoveringBell ? bp.BellWarpCooldownLeft : bp.GetSkillCooldown(0);
            int s1Max = hoveringBell ? BrimstoneRequiemBellPlayer.BellWarpCooldownTicks : BrimstoneRequiemBellPlayer.SingleBellCooldownTicks;
            bool s1Ready = hoveringBell ? (bp.BellWarpCooldownLeft <= 0) : (charges > 0 && p.statMana >= 55);

            WeaponSkillSlotDescriptor[] descriptors = new WeaponSkillSlotDescriptor[]
            {
                new(s1Title, s1Sub, hoveringBell ? 0 : 55, s1Cd, s1Max, s1Ready, BrimRed),
                new("Censer Vortex", "Hold 5s (80% Scr • 60 PF)", 100, bp.GetSkillCooldown(1), BrimstoneRequiemBellPlayer.SkillCooldownTicks[1], p.statMana >= 100, EmberOrange),
                new("Bell of Doom", "9s Dark • ×8 Shock + Beam", 130, bp.GetSkillCooldown(2), BrimstoneRequiemBellPlayer.SkillCooldownTicks[2], p.statMana >= 130, CoreWhite),
                new("Requiem Parry", "0.2s Counter • 25 PF • SafeTP", 95, bp.GetSkillCooldown(3), BrimstoneRequiemBellPlayer.ParrySuccessCooldownTicks, p.statMana >= 95, BrimRed)
            };
            bp.SkillWheel.Draw(sb, descriptors, CharBlack, BrimRed, CoreWhite);
        }
    }
}

/// <summary>
/// Bell of the Brimstone Requiem — Тир 9 #3 (Post-Supreme Witch, Calamitas · DamageClass.Melee · v93_3).
/// </summary>
public sealed class BrimstoneRequiemBell : CustomMeleeWeapon
{
    public const string AssetPath = "helluvia01/Content/Assets/BrimstoneRequiemBell/BrimstoneRequiemBell";
    public const string GlowAssetPath = "helluvia01/Content/Assets/BrimstoneRequiemBell/BrimstoneRequiemBell_Glow";
    public const string HeadAssetPath = "helluvia01/Content/Assets/BrimstoneRequiemBell/BrimstoneRequiemBell_Head";
    public const string HeadGlowAssetPath = "helluvia01/Content/Assets/BrimstoneRequiemBell/BrimstoneRequiemBell_Head_Glow";
    public const string HandleAssetPath = "helluvia01/Content/Assets/BrimstoneRequiemBell/BrimstoneRequiemBell_Handle";
    public const string ChainAssetPath = "helluvia01/Content/Assets/BrimstoneRequiemBell/BrimstoneRequiemBell_ChainLink";
    public const string ChainGlowAssetPath = "helluvia01/Content/Assets/BrimstoneRequiemBell/BrimstoneRequiemBell_ChainLink_Glow";
    public const string ChainEdgeAssetPath = "helluvia01/Content/Assets/BrimstoneRequiemBell/BrimstoneRequiemBell_ChainLinkEdge";
    public const string ChainEdgeGlowAssetPath = "helluvia01/Content/Assets/BrimstoneRequiemBell/BrimstoneRequiemBell_ChainLinkEdge_Glow";

    private static readonly Color BrimRed = new(255, 36, 46);
    private static readonly Color EmberOrange = new(255, 138, 42);
    private static readonly Color CoreWhite = new(255, 236, 206);

    protected override DamageClass DefaultDamageType => DamageClass.Melee;
    protected override int SwingType => ModContent.ProjectileType<BrimstoneBellComboHoldout>();

    public override string Texture => AssetPath;

    public override MeleeWeaponProfile Profile { get; } = new()
    {
        Texture = AssetPath,
        BladeGlowTexture = GlowAssetPath,
        BladeGlowStyle = new EffectDrawing.GlowStyleProfile(
            PrimaryColor: BrimRed,
            SecondaryColor: EmberOrange,
            Intensity: 2.75f,
            Spread: 0.44f,
            BloomOpacity: 0f,
            HaloRadiusMult: 0f,
            CoreWhiteness: 0.45f,
            CoreOpacity: 1.50f,
            PulseSpeed: 5.4f,
            PulseAmplitude: 0.20f,
            WorldLight: new Vector3(0.96f, 0.18f, 0.22f),
            TightContour: true
        ),

        ItemSize = new Point(256, 256),
        Rarity = ItemRarityID.Red,
        Value = Item.sellPrice(gold: 82),
        Damage = 720,
        Crit = 26,
        Knockback = 9.5f,
        UseTicks = 16,
        AutoReuse = true,

        Grip = new Vector2(56f, 200f),
        TipAngle = 0f,
        Length = 152f,
        Scale = 0.36f,
        HitBox = 48f,

        BladeLight = new Vector3(0.96f, 0.18f, 0.22f),
        SheenColor = BrimRed,
        SwingSound = SoundID.Item71 with { Pitch = -0.28f, PitchVariance = 0.12f, Volume = 0.94f },

        IdleStance = null,

        Alternate = new(ContactDamage: false),

        Tooltip = new(
            PrimaryColor: BrimRed,
            DarkColor: new Color(14, 4, 8),
            HighlightColor: CoreWhite,
            AuraColor: EmberOrange,
            OutlineColor: new Color(8, 2, 4),
            WaveSpeed: 5.2f,
            BobAmplitude: 0.65f,
            EmberCount: 22,
            ShowDivider: true,
            DividerWidth: 640f,
            Entries: new TooltipEntry[]
            {
                TooltipEntry.Ability("Post-Supreme Calamitas Cathedral Brimstone Censer War-Bell — Melee • Tier 9 (3/5)", BrimRed),

                TooltipEntry.Ability("LMB — Inertial Pendulum Censer-Whip Combo & Acoustic Brimstone Resonance", CoreWhite),
                TooltipEntry.Text("3-step heavy chained-bell whip (Sweep -> Reverse Backhand + 3 Homing Cinders -> 360° Clapper Slam).\nEvery strike rings an expanding [c/FF242E:Toll Soundwave] that burns incoming hostile projectiles & stacks\n[c/FF8A2A:Brimstone Resonance] (up to 5×: burning DoT & +6% Bell damage per stack)!"),

                TooltipEntry.Ability("RMB (Hold -> Release) or Global [Weapon Skill 1–4] Hotkeys", EmberOrange),
                TooltipEntry.Bullet("[c/FF242E:1. Tolling Bell (3× 18s CD • 0s between • 9s • Max 3 • >=430px):] Suspends a glowing Cathedral Bell from a smoky crimson rift.\n   Striking a bell releases a [c/FFECCE:500px 2D shockwave] applying Primordial Flame, chaining to all bells hit & blasting all foes with overhead beams!\n   [c/FF8A2A:Cast directly on a bell (30s CD):] warps to it, destroying the bell while triggering ALL of its strike effects!"),
                TooltipEntry.Bullet("[c/FF8A2A:2. Censer Whip-Vortex (14s • 100 MP • HOLD):] Hold to escalate size (up to 80% screen in 5s), +50% speed, and MS/responsiveness (-50% -> +50%)!\n   Past [c/FFECCE:5.0s], hits stack Primordial Flame; releasing calls [c/FF242E:3× Giant Overhead Pillars] on ALL foes applying [c/FF8A2A:60× Primordial Flame]!"),
                TooltipEntry.Bullet("[c/FFECCE:3. Bell of Doom (28s • 130 MP • 9s):] Plunges the world into muffled darkness lit across the screen by crimson radiance (highlighting all foes & bullets).\n   Grants [c/FF8A2A:+50% MS, 100% control & 10–15 HP/s]. Every 1.5s erupts with red smoke, [c/FF242E:×8 LMB shockwave], heavy PF stacks & +25% overhead beams!"),
                TooltipEntry.Bullet("[c/FF242E:4. Requiem Parry (0.20s window • 8s fail / 30s success CD • 95 MP):] Heavily slows you during the parry stance.\n   Taking damage summons a Counter Bell blasting all foes from above ([c/FF8A2A:25× Primordial Flame]) & warps you safely >=700px away!"),

                TooltipEntry.Quote(
                    "«Ask not for whom the brimstone tolls—the cathedral remembers every sin.»"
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
        if (player.ownedProjectileCounts[ModContent.ProjectileType<BrimstoneCenserVortexHoldout>()] > 0)
            return false;

        if (player.altFunctionUse == 2)
            return false;

        var bp = player.GetModPlayer<BrimstoneRequiemBellPlayer>();
        if (bp.SkillWheel.IsOpen)
            return false;

        if (player.ownedProjectileCounts[ModContent.ProjectileType<BrimstoneBellComboHoldout>()] > 0)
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
        int baseDur = Math.Max(14, player.itemAnimationMax);
        int step = comboPlayer.AdvanceCustomCombo(Type, comboCount: 3, durationTicks: baseDur, comboWindowTicks: 60);
        float tempo = step switch { 0 => 0.96f, 1 => 0.94f, _ => 1.32f };
        int dur = Math.Max(12, (int)MathF.Round(baseDur * tempo));

        Projectile.NewProjectile(
            source,
            player.MountedCenter,
            aim,
            ModContent.ProjectileType<BrimstoneBellComboHoldout>(),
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
            .AddIngredient(ItemID.LunarBar, 22)
            .AddIngredient(ItemID.FragmentSolar, 14)
            .AddIngredient(ItemID.FragmentNebula, 12);

        int calMat = MeleeCrossMod.CalamityItem("AshesofAnnihilation", "BrimstoneSlag");
        int thorMat = MeleeCrossMod.ThoriumItem("InfernoEssence", "OceanEssence");
        int crossMat = calMat > 0 ? calMat : thorMat;
        MeleeCrossMod.AddCrossModIngredient(r, crossMat, 8, ItemID.HellstoneBar, 18);

        r.AddTile(TileID.LunarCraftingStation).Register();
    }
}
