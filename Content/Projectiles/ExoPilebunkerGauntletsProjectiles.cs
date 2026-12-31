#nullable enable
using System;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

internal static class ExoGauntletUppercutHelper
{
    /// <summary>
    /// Точный изогнутый хитбокс апперкота по дуге (существенно короче всех ударов по горизонтали ~210px,
    /// но пробивает очень высоко вверх до ~385px над игроком!).
    /// </summary>
    public static bool CheckUppercutArcCollision(Vector2 playerCenter, int facing, Rectangle targetHitbox)
    {
        int dir = facing >= 0 ? 1 : -1;
        Vector2 p0 = playerCenter + new Vector2(dir * 26f, 88f);
        Vector2 p1 = playerCenter + new Vector2(dir * 185f, -8f);
        Vector2 p2 = playerCenter + new Vector2(dir * 145f, -195f);
        Vector2 p3 = playerCenter + new Vector2(dir * 22f, -370f);
        float c = 0f;

        if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), p0, p1, 92f, ref c))
            return true;
        if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), p1, p2, 96f, ref c))
            return true;
        if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), p2, p3, 96f, ref c))
            return true;

        // Внутренняя колонка перед лицом, чтобы враг вплотную над игроком не провалился внутрь дуги
        Vector2 c0 = playerCenter + new Vector2(dir * 22f, 44f);
        Vector2 c1 = playerCenter + new Vector2(dir * 62f, -290f);
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), c0, c1, 92f, ref c);
    }

    public static void DrawUppercutCrescent(
        SpriteBatch sb,
        Vector2 playerCenter,
        int facing,
        float curAng,
        int swingDir,
        float sweptRad,
        float opacity,
        float seed)
    {
        if (opacity <= 0.02f || sweptRad <= 0.08f)
            return;

        Vector2 piv = playerCenter + new Vector2(facing * 16f, -110f);
        EffectDrawing.DrawExoGauntletPunchArc(
            sb, piv, 275f, curAng, swingDir,
            Math.Clamp(sweptRad * 0.95f, 0.35f, 2.75f),
            -MathHelper.PiOver2, 0.72f,
            opacity, 1.0f, seed
        );
    }

    /// <summary>
    /// Общий безопасный телепорт после Апперкота (для Weave Rush и связки Apex Dive -> Апперкот!).
    /// </summary>
    public static void ExecuteSafeEscapeTeleport(
        Player owner,
        ExoPilebunkerGauntletsPlayer gp,
        Vector2 fallbackThreatCenter,
        int threatNpcIdx,
        int facing)
    {
        Vector2 fromWorld = owner.MountedCenter;
        Vector2 threatCenter = fallbackThreatCenter;
        if (threatNpcIdx >= 0 && threatNpcIdx < Main.maxNPCs && Main.npc[threatNpcIdx].active)
            threatCenter = Main.npc[threatNpcIdx].Center;
        else
        {
            NPC? boss = CombatTargetingHelper.FindBossOrHighestHpTarget(fromWorld, 2400f);
            if (boss != null) threatCenter = boss.Center;
        }

        Vector2 away = (fromWorld - threatCenter).SafeNormalize(new Vector2(-facing, -0.45f));
        Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
            owner,
            fromWorld,
            minDist: 520f,
            maxDist: 920f,
            preferredDir: away,
            avoidCenter: threatCenter,
            minDistFromAvoid: 520f,
            requireClearPath: true
        );
        if (Vector2.Distance(safeSpot, threatCenter) < 480f)
        {
            Vector2 pushed = threatCenter + (safeSpot - threatCenter).SafeNormalize(away) * 560f;
            safeSpot = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, fromWorld, pushed)
                ? pushed
                : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, fromWorld, pushed);
        }

        gp.NotifyOwnWarp(6);
        gp.GrantSafeEscapeImmunity(12);
        ProjectileWeavePathfinder.TrySafeBlinkTo(owner, safeSpot, out Vector2 landed);
        ExoGauntletsFxSystem.EmitWarpCorridor(fromWorld, landed, widthPx: 26f, isGoldOverdrive: false, maxAge: 24);
        ExoGauntletsFxSystem.EmitShockRing(landed, 235f, isReverse: false, isOverdrive: true, maxAge: 18);
        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.34f, Volume = 0.96f }, landed);
            EffectDrawing.SpawnExoGauntletBurst(landed, 18, 5f, 18f);
        }
    }
}


/// <summary>
/// ЛКМ — **5-шаговое Гидравлическое Комбо (`ExoGauntletComboHoldout` v94)**:
/// - Шаг 0: Мощный Левый Хук (широкая дуга + конус + ДВОЙНОЙ ОБРАТНЫЙ SHOCKWAVE в персонажа + партиклы!);
/// - Шаг 1: Мощный Правый Хук (встречная дуга + конус + ДВОЙНОЙ ОБРАТНЫЙ SHOCKWAVE в персонажа + партиклы!);
/// - Шаг 2: Мощный Прямой Удар Вперёд (Левый Пайлбункер-Джеб — длинный сверхзвуковой конус + двойной обратный shockwave!);
/// - Шаг 3: Мощный Прямой Удар Вперёд (Правый Пайлбункер-Кросс — ещё шире конус + двойной обратный shockwave!);
/// - Шаг 4: **0.30с (`18` тиков) задержка перегрузки** (сжатие энергии, молнии, кольца) -> **Сокрушительный Апперкот** вверх
///   с гигантским вертикальным конусом, дугой, тройным взрывом, двойным обратным shockwave, Fisheye и мощным ударом камеры!
/// </summary>
public sealed class ExoGauntletComboHoldout : ModProjectile
{
    public override string Texture => ExoPilebunkerGauntlets.AssetPath;

    private const int UppercutWindupTicks = 18; // Ровно 0.30 сек задержки перед апперкотом!

    private static readonly Color ExoDark = new(4, 22, 24);
    private static readonly Color ExoMint = new(28, 255, 178);
    private static readonly Color ExoCyan = new(36, 232, 255);
    private static readonly Color ExoGold = new(255, 198, 56);
    private static readonly Color ExoCore = new(234, 255, 250);

    private int ComboStep => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(10, (int)Projectile.ai[2]);

    private bool IsHookLeft => ComboStep == 0;
    private bool IsHookRight => ComboStep == 1;
    private bool IsStraightJab => ComboStep == 2;
    private bool IsStraightCross => ComboStep == 3;
    private bool IsUppercut => ComboStep == 4;

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _arcStart;
    private float _arcSpan;
    private float _curAng;
    private float _swept;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.44f;
    private bool _didPunchBlast;
    private bool _shouldSafeWarpAfterUppercut;
    private bool _didApexEscapeWarp;
    private Vector2 _apexThreatPos;
    private int _apexThreatNpcIdx = -1;

    private float ReachPx => ComboStep switch
    {
        0 => 320f,
        1 => 330f,
        2 => 390f,
        3 => 430f,
        _ => 480f
    };

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 40;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (IsUppercut)
            return (_age >= UppercutWindupTicks && _age <= DurationTicks - 1) ? null : false;
        float t = _age / (float)DurationTicks;
        return (t >= 0.14f && t <= 0.88f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (IsStraightJab || IsStraightCross)
        {
            Vector2 start = owner.MountedCenter;
            Vector2 end = start + _aimDir * ReachPx;
            float c = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, IsStraightCross ? 148f : 124f, ref c);
        }

        if (IsUppercut)
            return ExoGauntletUppercutHelper.CheckUppercutArcCollision(owner.MountedCenter, _facing, targetHitbox);

        // Хуки слева / справа
        Vector2 piv = owner.MountedCenter + _aimDir * 44f;
        Vector2 near = Vector2.Clamp(piv, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, piv) <= ReachPx * ReachPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 => 1.15f,
            1 => 1.22f,
            2 => 1.38f,
            3 => 1.56f,
            _ => 5.00f // Апперкот наносит ровно 500% урона!
        };
        modifiers.ArmorPenetration += IsUppercut ? 100 : 72;
        if (IsUppercut || IsStraightCross)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        float pwr = IsUppercut ? 1.28f : (IsStraightCross ? 0.96f : 0.78f);
        if (owner.active)
        {
            var gpHit = owner.GetModPlayer<ExoPilebunkerGauntletsPlayer>();
            gpHit.TriggerHitFlash(pwr);
            gpHit.TriggerGauntletAura(IsHookLeft || IsStraightJab || IsUppercut, IsHookRight || IsStraightCross || IsUppercut, pwr, 14, isSkillOverdrive: IsUppercut);
        }
        if (IsUppercut)
        {
            _apexThreatNpcIdx = target.whoAmI;
            _apexThreatPos = target.Center;
        }

        if (!Main.dedServ)
        {
            Vector2 dir = IsUppercut ? -Vector2.UnitY : _aimDir;
            ExoGauntletsFxSystem.EmitHitImpact(target.Center, dir, pwr, hit.Crit);
        }
    }

    private void FirePunchEnergyBlast(Player owner, Vector2 fistWorld, Vector2 blastDir, float power01)
    {
        bool isHeavy = IsUppercut || IsStraightCross;
        float coneLen = IsUppercut ? 395f : (IsStraightCross ? 490f : (IsStraightJab ? 430f : 290f));
        float coneW = IsUppercut ? 250f : (IsStraightCross ? 215f : (IsStraightJab ? 175f : 145f));

        if (IsStraightJab || IsStraightCross)
        {
            // Прямые удары вперёд: полноценный сбор энергии сзади -> фокусный взрыв -> shockwave НАЗАД сквозь игрока -> концентрированный поток вперёд!
            ExoGauntletsFxSystem.EmitKineticFunnelPunch(owner, fistWorld, blastDir, coneLen, coneW, power01, isOverdrive: IsStraightCross);
        }
        else
        {
            // Хуки и апперкот: направленный конус + пролетающие назад сквозь персонажа shockwave!
            ExoGauntletsFxSystem.EmitShockCone(fistWorld, blastDir, coneLen, coneW, isOverdrive: isHeavy, maxAge: isHeavy ? 18 : 14);
            ExoGauntletsFxSystem.EmitMach3DWave(fistWorld + blastDir * 16f, blastDir, isHeavy ? 12.5f : 8.5f, 22f, isHeavy ? 165f : 112f, isGold: isHeavy, maxAge: 16);
            ExoGauntletsFxSystem.EmitDoubleReverseShockwaveIntoPlayer(owner, fistWorld, blastDir, power01);

            if (!Main.dedServ)
            {
                EffectDrawing.SpawnExoGauntletBurst(fistWorld, isHeavy ? 26 : 16, 6f, isHeavy ? 26f : 18f);
                EffectDrawing.SpawnParallaxNeedleWave(
                    fistWorld, isHeavy ? 28 : 16,
                    16f, isHeavy ? 68f : 48f,
                    isHeavy ? ExoGold : ExoMint, ExoCore,
                    0.86f, 7, 17, isHeavy ? 1.48f : 1.22f,
                    coneAngle: blastDir.ToRotation(), coneSpread: isHeavy ? 0.86f : 0.68f
                );
            }
        }

        if (!Main.dedServ)
        {
            EffectDrawing.PlayHydraulicPunchSound(fistWorld, pitchShift: ComboStep * 0.06f - (IsUppercut ? 0.30f : 0f), volume: isHeavy ? 1.0f : 0.88f, isHeavy: isHeavy);

            if (Projectile.owner == Main.myPlayer)
            {
                if (IsUppercut)
                {
                    WeaponScreenEffectSystem.TriggerFisheye(owner, fistWorld, -0.30f, 0.88f, 0.14f, owner.HeldItem, 0.92f);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(fistWorld, -Vector2.UnitY, 11.5f, 12f, 12, 2000f));
                }
                else
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(fistWorld, blastDir, IsStraightCross ? 7.2f : 4.5f, 12f, 7, 1400f));
                }
            }
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        var gp = owner.GetModPlayer<ExoPilebunkerGauntletsPlayer>();

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            if (IsHookLeft)
            {
                _swingDir = _facing;
                _planeRot = _aimAngle + 0.14f * _facing;
                _scaleY = 0.44f;
                _arcStart = _aimAngle - 2.05f * _facing;
                _arcSpan = 3.95f;
            }
            else if (IsHookRight)
            {
                _swingDir = -_facing;
                _planeRot = _aimAngle - 0.18f * _facing;
                _scaleY = 0.46f;
                _arcStart = _aimAngle + 2.05f * _facing;
                _arcSpan = 4.05f;
            }
            else if (IsUppercut)
            {
                _swingDir = -_facing;
                _planeRot = -MathHelper.PiOver2;
                _scaleY = 0.72f;
                _arcStart = _facing >= 0 ? 0.85f : (MathHelper.Pi - 0.85f);
                _arcSpan = 2.65f;
                if (gp.TryConsumeApexDiveEscape(out _apexThreatPos, out _apexThreatNpcIdx))
                    _shouldSafeWarpAfterUppercut = true;
                gp.TriggerGauntletAura(true, true, 1.15f, UppercutWindupTicks + 14, isSkillOverdrive: true);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.22f, Volume = 0.92f }, owner.MountedCenter);
            }
        }

        _age++;
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        Projectile.Center = owner.MountedCenter;

        // ШАГ 4 — 0.30с (18 тиков) задержка гидравлической перегрузки -> сокрушительный апперкот!
        if (IsUppercut)
        {
            if (_age < UppercutWindupTicks)
            {
                float w01 = _age / (float)UppercutWindupTicks;
                Vector2 crouchFist = owner.MountedCenter + new Vector2(14f * _facing, MathHelper.Lerp(10f, 20f, w01));
                owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (crouchFist - owner.MountedCenter).ToRotation() - MathHelper.PiOver2);
                gp.ReportGauntletPose(true, crouchFist, 0.9f * _facing, 0.38f + w01 * 0.10f);
                gp.TriggerGauntletAura(false, true, 0.85f + w01 * 0.45f, 4, isSkillOverdrive: true);

                // Втягивание острых частиц parallaxNeedle в кулак во время 0.3с задержки!
                if (!Main.dedServ && _age % 2 == 1)
                {
                    EffectDrawing.SpawnInwardParallaxNeedles(crouchFist, 4, 52f, 145f, isGold: _age % 4 == 1, scaleMult: 1.08f + w01 * 0.25f);
                }
                return;
            }

            float ut = MathHelper.Clamp((_age - UppercutWindupTicks) / (float)Math.Max(1, DurationTicks - UppercutWindupTicks), 0f, 1f);
            float ease = 1f - MathF.Pow(1f - ut, 2.8f);
            _swept = _arcSpan * ease;
            _curAng = _arcStart + _swingDir * _swept;

            Vector2 upDir = Vector2.Normalize(new Vector2(_facing * 0.28f, -0.96f));
            Vector2 upFist = owner.MountedCenter + upDir * MathHelper.Lerp(12f, 54f, ease);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, upDir.ToRotation() - MathHelper.PiOver2);
            gp.ReportGauntletPose(true, upFist, upDir.ToRotation() + MathHelper.PiOver2, 0.46f);

            if (!_didPunchBlast)
            {
                _didPunchBlast = true;
                // Взрывной апперкот вверх + небольшой подскок + двойной обратный shockwave!
                owner.velocity.Y = MathF.Min(owner.velocity.Y, -6.2f);
                gp.TriggerGauntletAura(true, true, 1.35f, 18, isSkillOverdrive: true);
                if (_shouldSafeWarpAfterUppercut)
                    gp.GrantSafeEscapeImmunity(24);
                FirePunchEnergyBlast(owner, upFist, upDir, 1.42f);
                ExoGauntletsFxSystem.EmitShockRing(owner.MountedCenter, 360f, isReverse: false, isOverdrive: true, maxAge: 20);
            }
            // Если Апперкот применён после Apex Dive -> сразу после Апперкота телепортируем в безопасное место!
            if (_shouldSafeWarpAfterUppercut && !_didApexEscapeWarp && _age >= DurationTicks - 4)
            {
                _didApexEscapeWarp = true;
                ExoGauntletUppercutHelper.ExecuteSafeEscapeTeleport(owner, gp, _apexThreatPos, _apexThreatNpcIdx, _facing);
                if (!Main.dedServ && Projectile.owner == Main.myPlayer)
                    CombatText.NewText(owner.Hitbox, ExoMint, "✦ APEX UPPERCUT — SAFE WARP! ✦", dramatic: true);
            }
            return;
        }

        // ШАГИ 2–3: Мощные прямые удары вперёд (Джеб и Кросс)
        if (IsStraightJab || IsStraightCross)
        {
            float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
            float thrust = MathF.Sin(t * MathHelper.Pi);
            bool rightHand = IsStraightCross;
            Vector2 fistPos = owner.MountedCenter + _aimDir * MathHelper.Lerp(8f, 48f, thrust);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _aimAngle - MathHelper.PiOver2);
            gp.ReportGauntletPose(rightHand, fistPos, _aimAngle + MathHelper.PiOver2, IsStraightCross ? 0.43f : 0.39f);

            if (!_didPunchBlast && t >= 0.22f)
            {
                _didPunchBlast = true;
                gp.TriggerGauntletAura(!rightHand, rightHand, IsStraightCross ? 1.20f : 0.98f, 15, isSkillOverdrive: IsStraightCross);
                FirePunchEnergyBlast(owner, fistPos, _aimDir, IsStraightCross ? 1.18f : 0.96f);
            }
            return;
        }

        // ШАГИ 0–1: Мощные левый и правый хуки
        {
            float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - t, 2.6f);
            _swept = _arcSpan * ease;
            _curAng = _arcStart + _swingDir * _swept;

            bool rightHand = IsHookRight;
            Vector2 fistPos = owner.MountedCenter + _curAng.ToRotationVector2() * 38f;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _curAng - MathHelper.PiOver2);
            gp.ReportGauntletPose(rightHand, fistPos, _curAng + MathHelper.PiOver2, 0.40f);

            if (!_didPunchBlast && t >= 0.25f)
            {
                _didPunchBlast = true;
                gp.TriggerGauntletAura(!rightHand, rightHand, 0.95f, 14, isSkillOverdrive: false);
                FirePunchEnergyBlast(owner, fistPos, _aimDir, 0.92f);
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;

        // 0.30с задержка перед апперкотом — без слепящего засвета (энергия втягивается через parallaxNeedle!)
        if (IsUppercut && _age < UppercutWindupTicks)
            return false;

        if (IsStraightJab || IsStraightCross)
        {
            float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
            float env = MathF.Sin(t * MathHelper.Pi);
            Vector2 focal = owner.MountedCenter + _aimDir * 36f;
            Vector2 fScr = focal - Main.screenPosition;
            Color mainC = IsStraightCross ? ExoGold : ExoMint;

            // Концентрированный плазменный стержень потока вперёд + фокусная вспышка без «пучка молний»!
            float streamLen = ReachPx * (0.48f + 0.58f * t);
            Vector2[] jetPts = new Vector2[5];
            for (int k = 0; k < 5; k++)
                jetPts[k] = focal + _aimDir * (streamLen * (k / 4f));

            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, jetPts[0], jetPts.AsSpan(1, 4), (IsStraightCross ? 36f : 26f) * env, ExoDark, mainC, ExoCyan, 0.88f * env, 0.65f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, jetPts[0], jetPts.AsSpan(1, 4), (IsStraightCross ? 14f : 10f) * env, mainC, ExoCore, ExoCore, 0.96f * env, 0.88f);
            EffectDrawing.DrawSharpCrossFlare(fScr, _aimAngle, t * 0.45f, (IsStraightCross ? 240f : 175f) * env, (IsStraightCross ? 15f : 11f) * env, ExoDark, mainC, ExoCore, 0.94f * env, 0.46f);
            return false;
        }

        // Дуга хуков и сокрушительного апперкота (`ExoGauntletPunchArc.fx`)
        float prog = IsUppercut
            ? MathHelper.Clamp((_age - UppercutWindupTicks) / (float)Math.Max(1, DurationTicks - UppercutWindupTicks), 0f, 1f)
            : MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float arcEnv = MathF.Min(1f, prog * 5f) * (1f - Math.Clamp((prog - 0.70f) / 0.30f, 0f, 1f));
        float sweptVis = Math.Clamp((_swept - 0.10f) / 0.32f, 0f, 1f);
        if (arcEnv <= 0.02f || sweptVis <= 0.02f)
            return false;

        if (IsUppercut)
        {
            ExoGauntletUppercutHelper.DrawUppercutCrescent(sb, owner.MountedCenter, _facing, _curAng, _swingDir, _swept, arcEnv * sweptVis * 0.98f, Projectile.identity * 4.7f + 32.4f);
            Vector2 upDir = Vector2.Normalize(new Vector2(_facing * 0.22f, -0.97f));
            EffectDrawing.DrawUltraHDLightning(
                sb, (owner.MountedCenter + new Vector2(_facing * 32f, 24f)) - Main.screenPosition, (owner.MountedCenter + upDir * 365f) - Main.screenPosition,
                seed: MathF.Floor(time * 32f) * 7.1f, thicknessPx: 3.4f * arcEnv, maxDisplacementPx: 24f * arcEnv,
                opacity: 0.94f * arcEnv, darkShadowColor: ExoDark, primaryGlowColor: ExoGold, coreColor: ExoCore, spawnBranches: true
            );
        }
        else
        {
            Vector2 piv = owner.MountedCenter + _aimDir * 44f;
            EffectDrawing.DrawExoGauntletPunchArc(
                sb, piv, ReachPx, _curAng, _swingDir,
                Math.Clamp(_swept * 0.95f, 0.35f, 5.4f), _planeRot, _scaleY,
                arcEnv * sweptVis * 0.98f, 0.78f, Projectile.identity * 4.7f + ComboStep * 8.1f
            );
        }
        return false;
    }
}

/// <summary>
/// НАВЫК 1 — **Hydraulic Weave Rush (`ExoGauntletWeaveRushHoldout` · КД 5с · v94_3)**:
/// - Быстрый bullet-weaving рывок в курсор (игрок уязвим во время рывка!), остаточный shockwave + parallaxNeedle назад;
/// - Удар вперёд по направлению курсора (`EmitKineticFunnelPunch`);
/// - **ПРИ ПОПАДАНИИ ПО ВРАГУ:**
///   1) Персонаж мгновенно получает **неуязвимость** на всю цепочку;
///   2) Идёт кинематографичная **`0.50с` (`30` тиков) задержка**:
///      сначала персонаж **слегка откидывается от босса** (`16` тиков), а затем **ныряет обратно** (`14` тиков);
///   3) Автоматически проводится **500% Апперкот** по высокой изогнутой дуге;
///   4) Через **`0.20с` (`12` тиков)** персонаж **уходит в безопасное место через телепорт**!
/// </summary>
public sealed class ExoGauntletWeaveRushHoldout : ModProjectile
{
    public override string Texture => ExoPilebunkerGauntlets.AssetPath;

    private const int PhaseDash = 0;
    private const int PhaseRushPunch = 1;
    private const int PhaseRecoilAndDive = 2; // Ровно 0.50с (30 тиков): откидывание -> нырок обратно!
    private const int PhaseAutoUppercut = 3;  // 500% Апперкот -> через 0.20с (12т) телепорт в безопасное место!

    private const int DashTicks = 12;
    private const int RushPunchTicks = 9;
    private const int RecoilTicks = 16;       // Откидывание от босса (~0.27с)
    private const int DiveBackTicks = 14;     // Нырок обратно под апперкот (~0.23с) -> итого ровно 30 тиков = 0.50с!
    private const int RecoilAndDiveTotal = RecoilTicks + DiveBackTicks;
    private const int AutoUppercutTicks = 12; // 0.20с до безопасного телепорта
    private const float MaxRushDistPx = 640f;
    private const float MegaPunchReachPx = 490f;

    private static readonly Color ExoDark = new(4, 22, 24);
    private static readonly Color ExoMint = new(28, 255, 178);
    private static readonly Color ExoCyan = new(36, 232, 255);
    private static readonly Color ExoGold = new(255, 198, 56);
    private static readonly Color ExoCore = new(234, 255, 250);

    private int ItemType => (int)Projectile.ai[2];

    private int _phase = PhaseDash;
    private int _phaseAge;
    private int _facing = 1;
    private Vector2 _startWorld;
    private Vector2 _endWorld;
    private Vector2 _dashDir = Vector2.UnitX;
    private Vector2 _punchDir = Vector2.UnitX;
    private Vector2[]? _weavePath;

    private bool _didFinalPunch;
    private bool _hitEnemyDuringRush;
    private int _hitNpcIdx = -1;
    private Vector2 _hitNpcCenter;

    // Точки траектории откидывания и обратного нырка
    private Vector2 _recoilStartWorld;
    private Vector2 _recoilPeakWorld;
    private Vector2 _diveCtrlWorld;

    private float _ucArcStart;
    private float _ucCurAng;
    private float _ucSwept;
    private int _ucSwingDir = -1;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2600;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 90;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (_phase == PhaseRushPunch)
            return null;
        if (_phase == PhaseAutoUppercut && _phaseAge <= 8)
            return null;
        return false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (_phase == PhaseRushPunch)
        {
            Vector2 start = owner.MountedCenter;
            Vector2 end = start + _punchDir * MegaPunchReachPx;
            float c = 0f;
            return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 210f, ref c);
        }
        if (_phase == PhaseAutoUppercut)
            return ExoGauntletUppercutHelper.CheckUppercutArcCollision(owner.MountedCenter, _facing, targetHitbox);
        return false;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        if (_phase == PhaseAutoUppercut)
        {
            modifiers.SourceDamage *= 5.85f; // +40% урона со скиллов (с учётом +20% базы)
            modifiers.ArmorPenetration += 100;
            modifiers.SetCrit();
            return;
        }

        modifiers.SourceDamage *= 4.50f; // +40% урона со скиллов (с учётом +20% базы)
        modifiers.ArmorPenetration += 96;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        var gp = owner.active ? owner.GetModPlayer<ExoPilebunkerGauntletsPlayer>() : null;

        if (_phase == PhaseRushPunch)
        {
            if (!_hitEnemyDuringRush)
            {
                _hitEnemyDuringRush = true;
                _hitNpcIdx = target.whoAmI;
                _hitNpcCenter = target.Center;
                // Персонаж неуязвим на всю 0.50с задержку + апперкот + уход!
                gp?.GrantSafeEscapeImmunity(RecoilAndDiveTotal + AutoUppercutTicks + 12);
            }
            gp?.TriggerHitFlash(1.22f);
            gp?.TriggerGauntletAura(true, true, 1.30f, 36, isSkillOverdrive: true);
            if (!Main.dedServ)
                ExoGauntletsFxSystem.EmitHitImpact(target.Center, _punchDir, 1.24f, isCrit: true);
        }
        else if (_phase == PhaseAutoUppercut)
        {
            gp?.TriggerHitFlash(1.30f);
            gp?.TriggerGauntletAura(true, true, 1.35f, 18, isSkillOverdrive: true);
            if (!Main.dedServ)
                ExoGauntletsFxSystem.EmitHitImpact(target.Center, -Vector2.UnitY, 1.35f, isCrit: true);
        }
    }

    private Vector2 GetLiveTargetCenter()
    {
        if (_hitNpcIdx >= 0 && _hitNpcIdx < Main.maxNPCs && Main.npc[_hitNpcIdx].active)
        {
            _hitNpcCenter = Main.npc[_hitNpcIdx].Center;
            return _hitNpcCenter;
        }
        return _hitNpcCenter;
    }

    private void BeginRecoilAndDive(Player owner, ExoPilebunkerGauntletsPlayer gp)
    {
        _phase = PhaseRecoilAndDive;
        _phaseAge = 0;
        _recoilStartWorld = owner.MountedCenter;
        Vector2 bossPos = GetLiveTargetCenter();
        Vector2 away = (_recoilStartWorld - bossPos).SafeNormalize(-_punchDir);
        Vector2 recoilVec = Vector2.Normalize(new Vector2(away.X != 0f ? MathF.Sign(away.X) : -_facing, -0.34f));

        Vector2 rawPeak = _recoilStartWorld + recoilVec * 135f;
        _recoilPeakWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _recoilStartWorld, rawPeak)
            ? rawPeak
            : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _recoilStartWorld, rawPeak);

        gp.GrantSafeEscapeImmunity(RecoilAndDiveTotal + AutoUppercutTicks + 12);
        gp.TriggerGauntletAura(true, true, 1.28f, RecoilAndDiveTotal + 16, isSkillOverdrive: true);

        ExoGauntletsFxSystem.EmitShockRing(_recoilStartWorld, 185f, isReverse: false, isOverdrive: true, maxAge: 14, velocityWorld: recoilVec * 6f, startScale: 0.45f);
        if (!Main.dedServ)
            SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.26f, Volume = 0.90f }, _recoilStartWorld);
    }

    private void ExecuteAutoUppercut(Player owner, ExoPilebunkerGauntletsPlayer gp)
    {
        _phase = PhaseAutoUppercut;
        _phaseAge = 0;
        Projectile.ResetLocalNPCHitImmunity();

        Vector2 bossPos = GetLiveTargetCenter();
        _facing = bossPos.X >= owner.MountedCenter.X ? 1 : -1;
        owner.ChangeDir(_facing);
        _ucSwingDir = -_facing;
        _ucArcStart = _facing >= 0 ? 0.85f : (MathHelper.Pi - 0.85f);
        _ucSwept = 0f;

        Vector2 upDir = Vector2.Normalize(new Vector2(_facing * 0.22f, -0.97f));
        Vector2 upFist = owner.MountedCenter + upDir * 44f;
        owner.velocity = new Vector2(_facing * 2.5f, -7.8f);
        gp.TriggerGauntletAura(true, true, 1.38f, 20, isSkillOverdrive: true);

        ExoGauntletsFxSystem.EmitShockCone(upFist, upDir, 410f, 235f, isOverdrive: true, maxAge: 18);
        ExoGauntletsFxSystem.EmitShockRing(owner.MountedCenter, 340f, isReverse: false, isOverdrive: true, maxAge: 18, velocityWorld: -upDir * 7f, startScale: 0.45f);
        ExoGauntletsFxSystem.EmitDoubleReverseShockwaveIntoPlayer(owner, upFist, upDir, 1.48f);

        if (!Main.dedServ)
        {
            EffectDrawing.PlayHydraulicPunchSound(upFist, pitchShift: -0.28f, volume: 1.0f, isHeavy: true);
            EffectDrawing.SpawnExoGauntletBurst(upFist, 30, 7f, 28f);
            EffectDrawing.SpawnParallaxNeedleWave(
                upFist, 34, 18f, 76f, ExoGold, ExoCore,
                0.86f, 8, 20, 1.54f, coneAngle: upDir.ToRotation(), coneSpread: 0.78f
            );
            if (Projectile.owner == Main.myPlayer)
            {
                CombatText.NewText(owner.Hitbox, ExoGold, "✦ AUTO-UPPERCUT (500%)! ✦", dramatic: true);
                WeaponScreenEffectSystem.TriggerFisheye(owner, upFist, -0.34f, 0.88f, 0.14f, owner.HeldItem, 0.94f);
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(upFist, -Vector2.UnitY, 13.0f, 12f, 12, 2200f));
            }
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var gp = owner.GetModPlayer<ExoPilebunkerGauntletsPlayer>();

        if (_phase == PhaseDash && _phaseAge == 0)
        {
            _startWorld = owner.MountedCenter;
            Vector2 rawTarget = new(Projectile.ai[0], Projectile.ai[1]);
            Vector2 diff = rawTarget - _startWorld;
            float dist = Math.Clamp(diff.Length(), 160f, MaxRushDistPx);
            _dashDir = diff.SafeNormalize(Vector2.UnitX * owner.direction);
            _punchDir = _dashDir;
            _facing = _dashDir.X >= 0f ? 1 : -1;

            Vector2 desiredEnd = _startWorld + _dashDir * dist;
            _endWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _startWorld, desiredEnd)
                ? desiredEnd
                : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _startWorld, desiredEnd);

            // Огибаем снаряды, НО персонаж остаётся УЯЗВИМ во время рывка!
            _weavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _startWorld, _endWorld, 12, 68f);

            Vector2 backDir = -_dashDir;
            gp.TriggerGauntletAura(true, true, 1.25f, 24, isSkillOverdrive: true);
            ExoGauntletsFxSystem.EmitShockRing(_startWorld, 265f, isReverse: false, isOverdrive: true, maxAge: 20, velocityWorld: backDir * 8.5f, startScale: 0.45f);
            ExoGauntletsFxSystem.EmitMach3DWave(_startWorld, backDir, 10.5f, 26f, 155f, isGold: true, maxAge: 18);
            ExoGauntletsFxSystem.EmitWarpCorridor(_startWorld, _endWorld, widthPx: 20f, isGoldOverdrive: false, maxAge: 22);
            if (!Main.dedServ)
            {
                EffectDrawing.PlayHydraulicPunchSound(_startWorld, pitchShift: 0.22f, volume: 0.96f, isHeavy: false);
                EffectDrawing.SpawnExoGauntletBurst(_startWorld, 22, 6f, 22f);
                EffectDrawing.SpawnParallaxNeedleWave(
                    _startWorld, 34, 18f, 72f, ExoMint, ExoCore,
                    0.86f, 8, 20, 1.46f, coneAngle: backDir.ToRotation(), coneSpread: 0.78f
                );
            }
        }

        _phaseAge++;
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        gp.KeepKineticAfterimages(8);

        if (_phase == PhaseDash)
        {
            float u = MathHelper.Clamp(_phaseAge / (float)DashTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.2f);
            Vector2 want = ProjectileWeavePathfinder.SamplePath(_weavePath!, ease);
            Vector2 delta = want - owner.MountedCenter;
            if (delta.LengthSquared() > 2f)
                _dashDir = Vector2.Normalize(delta);

            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, delta);
            owner.velocity = _dashDir * 12f;
            _facing = _dashDir.X >= 0f ? 1 : -1;
            owner.ChangeDir(_facing);

            float dashAng = _dashDir.ToRotation();
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, dashAng - MathHelper.PiOver2);
            gp.ReportGauntletPose(true, owner.MountedCenter + _dashDir * 24f, dashAng + MathHelper.PiOver2, 0.40f);
            gp.TriggerGauntletAura(true, true, 1.10f, 4, isSkillOverdrive: true);

            if (!Main.dedServ && _phaseAge % 2 == 0)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    owner.MountedCenter - _dashDir * 14f, 6, 12f, 36f, ExoMint, ExoCore,
                    0.87f, 5, 12, 1.15f, coneAngle: (-_dashDir).ToRotation(), coneSpread: 0.50f
                );
            }

            if (_phaseAge >= DashTicks)
            {
                _phase = PhaseRushPunch;
                _phaseAge = 0;
            }
        }
        else if (_phase == PhaseRushPunch)
        {
            if (!_didFinalPunch)
            {
                _didFinalPunch = true;
                if (Projectile.owner == Main.myPlayer)
                    _punchDir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(_dashDir);
                _facing = _punchDir.X >= 0f ? 1 : -1;
                owner.ChangeDir(_facing);
                owner.velocity = _punchDir * 6.5f;
                Projectile.ResetLocalNPCHitImmunity();

                Vector2 fistWorld = owner.MountedCenter + _punchDir * 38f;
                gp.TriggerGauntletAura(true, true, 1.32f, 18, isSkillOverdrive: true);
                ExoGauntletsFxSystem.EmitKineticFunnelPunch(owner, fistWorld, _punchDir, MegaPunchReachPx + 70f, 250f, 1.42f, isOverdrive: true);

                if (!Main.dedServ)
                {
                    EffectDrawing.PlayHydraulicPunchSound(fistWorld, pitchShift: -0.20f, volume: 1.0f, isHeavy: true);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        WeaponScreenEffectSystem.TriggerFisheye(owner, fistWorld, -0.32f, 0.88f, 0.14f, owner.HeldItem, 0.92f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(fistWorld, _punchDir, 12.0f, 12f, 12, 2200f));
                    }
                }
            }

            owner.velocity *= 0.80f;
            float pt = MathHelper.Clamp(_phaseAge / (float)RushPunchTicks, 0f, 1f);
            float pAng = _punchDir.ToRotation();
            Vector2 fistP = owner.MountedCenter + _punchDir * MathHelper.Lerp(48f, 24f, pt);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, pAng - MathHelper.PiOver2);
            gp.ReportGauntletPose(true, fistP, pAng + MathHelper.PiOver2, 0.46f);

            // Как только зафиксировали попадание — сразу начинаем 0.50с откидывание + обратный нырок -> Апперкот!
            if (_hitEnemyDuringRush && _phaseAge >= 2)
            {
                BeginRecoilAndDive(owner, gp);
            }
            else if (!_hitEnemyDuringRush && _phaseAge >= RushPunchTicks)
            {
                Projectile.Kill();
            }
        }
        else if (_phase == PhaseRecoilAndDive)
        {
            Vector2 bossPos = GetLiveTargetCenter();
            _facing = bossPos.X >= owner.MountedCenter.X ? 1 : -1;
            owner.ChangeDir(_facing);
            gp.TriggerGauntletAura(true, true, 1.18f + (_phaseAge / (float)RecoilAndDiveTotal) * 0.25f, 4, isSkillOverdrive: true);

            if (_phaseAge <= RecoilTicks)
            {
                // Первая половина 0.50с (16 тиков): персонаж слегка откидывается от босса с искрами отдачи!
                float r01 = Math.Clamp(_phaseAge / (float)RecoilTicks, 0f, 1f);
                float ease = 1f - MathF.Pow(1f - r01, 2.3f);
                Vector2 want = Vector2.Lerp(_recoilStartWorld, _recoilPeakWorld, ease);
                ProjectileWeavePathfinder.MoveStepUnobstructed(owner, want - owner.MountedCenter);
                owner.velocity = (want - owner.MountedCenter) * 0.8f;

                Vector2 chargeFist = owner.MountedCenter + new Vector2(-10f * _facing, 12f);
                gp.ReportGauntletPose(true, chargeFist, 0.75f * _facing, 0.40f + r01 * 0.08f);

                if (!Main.dedServ && _phaseAge % 2 == 1)
                {
                    EffectDrawing.SpawnInwardParallaxNeedles(chargeFist, 4, 52f, 145f, isGold: true, scaleMult: 1.12f);
                }

                if (_phaseAge == RecoilTicks)
                {
                    _recoilPeakWorld = owner.MountedCenter;
                    _diveCtrlWorld = Vector2.Lerp(_recoilPeakWorld, bossPos, 0.48f) + new Vector2(0f, 68f); // Низкий нырок под апперкот!
                }
            }
            else
            {
                // Вторая половина 0.50с (14 тиков): стремительный нырок обратно под босса для сокрушительного апперкота!
                float d01 = Math.Clamp((_phaseAge - RecoilTicks) / (float)DiveBackTicks, 0f, 1f);
                float ease = d01 * d01 * (2.2f - 1.2f * d01);
                float c = Math.Clamp(ease, 0f, 1f);
                float inv = 1f - c;
                Vector2 diveGoal = bossPos + new Vector2(-_facing * 52f, 36f);
                Vector2 clampedGoal = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _recoilPeakWorld, diveGoal)
                    ? diveGoal
                    : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _recoilPeakWorld, diveGoal);
                Vector2 want = inv * inv * _recoilPeakWorld + 2f * inv * c * _diveCtrlWorld + c * c * clampedGoal;
                Vector2 delta = want - owner.MountedCenter;
                ProjectileWeavePathfinder.MoveStepUnobstructed(owner, delta);
                owner.velocity = delta;

                Vector2 lowFist = owner.MountedCenter + new Vector2(14f * _facing, 16f);
                gp.ReportGauntletPose(true, lowFist, 0.90f * _facing, 0.45f);

                if (!Main.dedServ && _phaseAge % 2 == 0)
                {
                    Vector2 back = delta.LengthSquared() > 2f ? -Vector2.Normalize(delta) : new Vector2(-_facing, 0f);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 6, 12f, 38f, ExoGold, ExoCore, 0.87f, 5, 12, 1.18f, coneAngle: back.ToRotation(), coneSpread: 0.55f);
                }
            }

            if (_phaseAge >= RecoilAndDiveTotal)
                ExecuteAutoUppercut(owner, gp);
        }
        else if (_phase == PhaseAutoUppercut)
        {
            float ut = MathHelper.Clamp(_phaseAge / (float)AutoUppercutTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - ut, 2.6f);
            _ucSwept = 2.65f * ease;
            _ucCurAng = _ucArcStart + _ucSwingDir * _ucSwept;

            owner.velocity *= 0.86f;
            Vector2 upDir = Vector2.Normalize(new Vector2(_facing * 0.22f, -0.97f));
            Vector2 upFist = owner.MountedCenter + upDir * MathHelper.Lerp(48f, 34f, ut);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, upDir.ToRotation() - MathHelper.PiOver2);
            gp.ReportGauntletPose(true, upFist, upDir.ToRotation() + MathHelper.PiOver2, 0.48f);

            if (_phaseAge >= AutoUppercutTicks)
            {
                ExoGauntletUppercutHelper.ExecuteSafeEscapeTeleport(owner, gp, _hitNpcCenter, _hitNpcIdx, _facing);
                Projectile.Kill();
            }
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;

        if (_phase == PhaseRushPunch)
        {
            float pt = MathHelper.Clamp(_phaseAge / (float)RushPunchTicks, 0f, 1f);
            float env = 1f - pt;
            Vector2 focal = owner.MountedCenter + _punchDir * 36f;
            Vector2[] jetPts = new Vector2[5];
            for (int k = 0; k < 5; k++)
                jetPts[k] = focal + _punchDir * (MegaPunchReachPx * (k / 4f));
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, jetPts[0], jetPts.AsSpan(1, 4), 44f * env, ExoDark, ExoGold, ExoMint, 0.90f * env, 0.70f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, jetPts[0], jetPts.AsSpan(1, 4), 16f * env, ExoGold, ExoCore, ExoCore, 0.96f * env, 0.88f);
            EffectDrawing.DrawSharpCrossFlare(focal - Main.screenPosition, _punchDir.ToRotation(), pt * 0.4f, 290f * env, 17f * env, ExoDark, ExoGold, ExoCore, 0.96f * env, 0.48f);
        }
        else if (_phase == PhaseRecoilAndDive)
        {
            // Без засвета — энергия втягивается острыми parallaxNeedle прямо в перчатки!
        }
        else if (_phase == PhaseAutoUppercut)
        {
            float ut = MathHelper.Clamp(_phaseAge / (float)AutoUppercutTicks, 0f, 1f);
            float arcEnv = MathF.Min(1f, ut * 5f) * (1f - Math.Clamp((ut - 0.65f) / 0.35f, 0f, 1f));
            ExoGauntletUppercutHelper.DrawUppercutCrescent(sb, owner.MountedCenter, _facing, _ucCurAng, _ucSwingDir, _ucSwept, arcEnv * 0.98f, Projectile.identity * 6.3f);
        }
        return false;
    }
}

/// <summary>
/// НАВЫК 2 — **Parabolic Apex Dive (`ExoGauntletParabolicDiveHoldout` · КД 6с)**:
/// - Фаза 1 (14 тиков): резкий параболический нырок/прыжок вверх в направлении курсора с дугой энергии и кольцами;
/// - Фаза 2 (до `1.0с` = 60 тиков): **зависание в верхней точке параболы**, рисуя тактический прицел и лазер наведения на курсор,
///   в ожидании **ЛКМ подтверждения** (нажатие ЛКМ мгновенно запускает рывок; по истечении 1.0с автоматически бьёт в курсор!);
/// - Фаза 3 (11 тиков рывка + 12 тиков выпада): взрывной рывок в подтверждённую точку (с обратным shockwave и `parallaxNeedle` из вершины)
///   и сокрушительный пробивной выпад пайлбункером!
/// </summary>
public sealed class ExoGauntletParabolicDiveHoldout : ModProjectile
{
    public override string Texture => ExoPilebunkerGauntlets.AssetPath;

    private const int PhaseParabola = 0;
    private const int PhaseApexHover = 1;
    private const int PhaseDiveDash = 2;
    private const int PhaseLungeImpact = 3;

    private const int ParabolaTicks = 14;
    private const int MaxApexHoverTicks = 60; // Ровно 1.0 сек зависания в вершине!
    private const int DiveDashTicks = 10;
    private const int LungeImpactTicks = 12;

    private static readonly Color ExoDark = new(4, 22, 24);
    private static readonly Color ExoMint = new(28, 255, 178);
    private static readonly Color ExoCyan = new(36, 232, 255);
    private static readonly Color ExoGold = new(255, 198, 56);
    private static readonly Color ExoCore = new(234, 255, 250);

    private int ItemType => (int)Projectile.ai[2];

    private int _phase = PhaseParabola;
    private int _phaseAge;
    private bool _lmbWasDownAtApexEntry;
    private Vector2 _startWorld;
    private Vector2 _ctrlWorld;
    private Vector2 _apexWorld;
    private Vector2 _diveTargetWorld;
    private Vector2 _diveDir = Vector2.UnitX;
    private int _lastHitNpcIdx = -1;
    private Vector2 _lastHitPos;

    public bool IsHoveringAtApex => _phase == PhaseApexHover;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2600;

    public override void SetDefaults()
    {
        Projectile.width = 72;
        Projectile.height = 72;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = ParabolaTicks + MaxApexHoverTicks + DiveDashTicks + LungeImpactTicks + 20;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_phase == PhaseDiveDash || _phase == PhaseLungeImpact) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_phase < PhaseDiveDash)
            return false;
        Player owner = Main.player[Projectile.owner];
        if (_phase == PhaseDiveDash)
        {
            Vector2 near = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near, owner.MountedCenter) <= 135f * 135f;
        }
        Vector2 start = owner.MountedCenter;
        Vector2 end = start + _diveDir * 520f;
        float c = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 225f, ref c);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= _phase == PhaseLungeImpact ? 6.60f : 2.63f; // +40% урона со скиллов
        modifiers.ArmorPenetration += 100;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        _lastHitNpcIdx = target.whoAmI;
        _lastHitPos = target.Center;
        if (owner.active)
        {
            var gpHit = owner.GetModPlayer<ExoPilebunkerGauntletsPlayer>();
            gpHit.TriggerHitFlash(1.26f);
            gpHit.TriggerGauntletAura(true, true, 1.32f, 18, isSkillOverdrive: true);
        }
        if (!Main.dedServ)
            ExoGauntletsFxSystem.EmitHitImpact(target.Center, _diveDir, _phase == PhaseLungeImpact ? 1.32f : 0.90f, isCrit: true);
    }

    private void BeginDiveToTarget(Player owner)
    {
        _phase = PhaseDiveDash;
        _phaseAge = 0;
        _apexWorld = owner.MountedCenter;

        Vector2 rawTarget = Projectile.owner == Main.myPlayer ? Main.MouseWorld : (_apexWorld + _diveDir * 420f);
        Vector2 d = rawTarget - _apexWorld;
        float len = Math.Clamp(d.Length(), 160f, 820f);
        _diveDir = d.SafeNormalize(Vector2.UnitX * owner.direction);
        Vector2 desiredEnd = _apexWorld + _diveDir * len;
        _diveTargetWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _apexWorld, desiredEnd)
            ? desiredEnd
            : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _apexWorld, desiredEnd);

        Projectile.ResetLocalNPCHitImmunity();
        ExoGauntletsFxSystem.EmitShockRing(_apexWorld, 260f, isReverse: false, isOverdrive: true, maxAge: 18);
        ExoGauntletsFxSystem.EmitWarpCorridor(_apexWorld, _diveTargetWorld, widthPx: 24f, isGoldOverdrive: true, maxAge: 22);
        if (!Main.dedServ)
        {
            EffectDrawing.PlayHydraulicPunchSound(_apexWorld, pitchShift: 0.28f, volume: 0.96f, isHeavy: false);
            EffectDrawing.SpawnParallaxNeedleWave(
                _apexWorld, 32, 18f, 72f, ExoCyan, ExoCore,
                0.86f, 8, 18, 1.44f, coneAngle: (-_diveDir).ToRotation(), coneSpread: 0.80f
            );
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var gp = owner.GetModPlayer<ExoPilebunkerGauntletsPlayer>();

        if (_phase == PhaseParabola && _phaseAge == 0)
        {
            _startWorld = owner.MountedCenter;
            Vector2 cursor = new(Projectile.ai[0], Projectile.ai[1]);
            float xSign = cursor.X >= _startWorld.X ? 1f : -1f;
            float horiz = Math.Clamp(MathF.Abs(cursor.X - _startWorld.X) * 0.55f, 150f, 340f);
            Vector2 rawApex = _startWorld + new Vector2(xSign * horiz, -255f);
            _apexWorld = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _startWorld, rawApex)
                ? rawApex
                : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _startWorld, rawApex);
            _ctrlWorld = new Vector2(_startWorld.X + xSign * horiz * 0.25f, MathF.Min(_startWorld.Y, _apexWorld.Y) - 125f);
            _diveDir = (cursor - _apexWorld).SafeNormalize(Vector2.UnitX * xSign);

            ExoGauntletsFxSystem.EmitShockRing(_startWorld, 220f, isReverse: false, isOverdrive: false, maxAge: 16);
            ExoGauntletsFxSystem.EmitMach3DWave(_startWorld, Vector2.UnitY, 5f, 22f, 130f, isGold: false, maxAge: 16);
            if (!Main.dedServ)
            {
                EffectDrawing.PlayHydraulicPunchSound(_startWorld, pitchShift: 0.30f, volume: 0.90f, isHeavy: false);
                EffectDrawing.SpawnParallaxNeedleWave(_startWorld, 22, 14f, 52f, ExoMint, ExoCore, 0.87f, 7, 16, 1.30f, coneAngle: MathHelper.PiOver2, coneSpread: 1.0f);
            }
        }

        _phaseAge++;
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        gp.KeepKineticAfterimages(8);

        if (_phase == PhaseParabola)
        {
            float u = Math.Clamp(_phaseAge / (float)ParabolaTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.0f);
            float inv = 1f - ease;
            Vector2 want = inv * inv * _startWorld + 2f * inv * ease * _ctrlWorld + ease * ease * _apexWorld;
            Vector2 delta = want - owner.MountedCenter;
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, delta);
            owner.velocity = delta;
            owner.ChangeDir((_apexWorld.X >= _startWorld.X) ? 1 : -1);

            if (!Main.dedServ && _phaseAge % 2 == 0)
                EffectDrawing.SpawnExoGauntletBurst(owner.MountedCenter, 5, 3f, 10f);

            if (_phaseAge >= ParabolaTicks)
            {
                _phase = PhaseApexHover;
                _phaseAge = 0;
                _lmbWasDownAtApexEntry = Projectile.owner == Main.myPlayer && Main.mouseLeft;
                owner.velocity = Vector2.Zero;
                ExoGauntletsFxSystem.EmitShockRing(owner.MountedCenter, 195f, isReverse: true, isOverdrive: true, maxAge: 14);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.32f, Volume = 0.86f }, owner.MountedCenter);
            }
        }
        else if (_phase == PhaseApexHover)
        {
            // Зависание ровно в верхней точке параболы на 1.0с в ожидании ЛКМ подтверждения!
            owner.velocity *= 0.65f;
            if (Projectile.owner == Main.myPlayer)
            {
                _diveDir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(_diveDir);
                owner.ChangeDir(_diveDir.X >= 0f ? 1 : -1);

                bool lmbDown = Main.mouseLeft && !owner.mouseInterface;
                if (!lmbDown)
                    _lmbWasDownAtApexEntry = false;

                bool confirmedByLmb = lmbDown && (!_lmbWasDownAtApexEntry || _phaseAge >= 12);
                if (confirmedByLmb || _phaseAge >= MaxApexHoverTicks)
                    BeginDiveToTarget(owner);
            }

            float aimAng = _diveDir.ToRotation();
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, aimAng - MathHelper.PiOver2);
            gp.ReportGauntletPose(true, owner.MountedCenter + _diveDir * 22f, aimAng + MathHelper.PiOver2, 0.40f);
            gp.ReportGauntletPose(false, owner.MountedCenter - _diveDir * 10f, aimAng + MathHelper.PiOver2, 0.36f);
            gp.TriggerGauntletAura(true, true, 1.05f, 4, isSkillOverdrive: true);

            if (!Main.dedServ && _phaseAge % 12 == 1)
                ExoGauntletsFxSystem.EmitShockRing(owner.MountedCenter, 145f, isReverse: true, isOverdrive: false, maxAge: 12);
        }
        else if (_phase == PhaseDiveDash)
        {
            float u = Math.Clamp(_phaseAge / (float)DiveDashTicks, 0f, 1f);
            float ease = u * u * (2.2f - 1.2f * u);
            Vector2 want = Vector2.Lerp(_apexWorld, _diveTargetWorld, Math.Clamp(ease, 0f, 1f));
            Vector2 delta = want - owner.MountedCenter;
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, delta);
            owner.velocity = _diveDir * 14f;
            owner.ChangeDir(_diveDir.X >= 0f ? 1 : -1);

            float dAng = _diveDir.ToRotation();
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, dAng - MathHelper.PiOver2);
            gp.ReportGauntletPose(true, owner.MountedCenter + _diveDir * 30f, dAng + MathHelper.PiOver2, 0.44f);

            if (!Main.dedServ && _phaseAge % 2 == 0)
            {
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter - _diveDir * 16f, 7, 14f, 40f, ExoGold, ExoCore, 0.87f, 5, 12, 1.22f, coneAngle: (-_diveDir).ToRotation(), coneSpread: 0.48f);
            }

            if (_phaseAge >= DiveDashTicks)
            {
                _phase = PhaseLungeImpact;
                _phaseAge = 0;
                Projectile.ResetLocalNPCHitImmunity();

                // МОЩНЫЙ КИНЕТИЧЕСКИЙ ВЫПАД В ТОЧКУ!
                Vector2 fistWorld = owner.MountedCenter + _diveDir * 38f;
                gp.TriggerGauntletAura(true, true, 1.35f, 22, isSkillOverdrive: true);
                // Окно ровно 0.70с (42 тика) откроется ровно в момент окончания Apex Dive!
                ExoGauntletsFxSystem.EmitKineticFunnelPunch(owner, fistWorld, _diveDir, 600f, 275f, 1.52f, isOverdrive: true);

                if (!Main.dedServ)
                {
                    EffectDrawing.PlayHydraulicPunchSound(fistWorld, pitchShift: -0.24f, volume: 1.0f, isHeavy: true);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        WeaponScreenEffectSystem.TriggerFisheye(owner, fistWorld, -0.34f, 0.88f, 0.14f, owner.HeldItem, 0.94f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(fistWorld, _diveDir, 13.0f, 12f, 13, 2400f));
                    }
                }
            }
        }
        else
        {
            owner.velocity *= 0.78f;
            float lt = Math.Clamp(_phaseAge / (float)LungeImpactTicks, 0f, 1f);
            float dAng = _diveDir.ToRotation();
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, dAng - MathHelper.PiOver2);
            gp.ReportGauntletPose(true, owner.MountedCenter + _diveDir * MathHelper.Lerp(52f, 24f, lt), dAng + MathHelper.PiOver2, 0.48f);

            if (_phaseAge >= LungeImpactTicks)
            {
                Vector2 threat = _lastHitNpcIdx >= 0 ? _lastHitPos : (owner.MountedCenter + _diveDir * 140f);
                gp.NotifyApexDiveCompleted(threat, _lastHitNpcIdx, windowTicks: 42); // Ровно 0.70 сек!
                Projectile.Kill();
            }
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;

        if (_phase == PhaseApexHover)
        {
            // Прицельный лазер от вершины параболы к курсору + вращающийся ореол зарядки + полоса 1.0с!
            float rem01 = 1f - Math.Clamp(_phaseAge / (float)MaxApexHoverTicks, 0f, 1f);
            Vector2 pWorld = owner.MountedCenter;
            Vector2 pScr = pWorld - Main.screenPosition;
            Vector2 mWorld = Projectile.owner == Main.myPlayer ? Main.MouseWorld : (pWorld + _diveDir * 360f);
            float len = Math.Clamp(Vector2.Distance(pWorld, mWorld), 60f, 820f);

            Texture2D pix = TextureAssets.MagicPixel.Value;
            sb.Draw(pix, pScr, new Rectangle(0, 0, 1, 1), EffectDrawing.Emission(ExoGold, 0.65f), _diveDir.ToRotation(), new Vector2(0f, 0.5f), new Vector2(len, 2.6f), SpriteEffects.None, 0f);
            EffectDrawing.DrawSharpCrossFlare(mWorld - Main.screenPosition, time * 4f, 0.16f, 115f, 8f, ExoDark, ExoGold, ExoCore, 0.88f, 0.78f);
            EffectDrawing.DrawMeleeChargeBar(sb, owner.Top + new Vector2(0f, -24f), rem01, widthPx: 72f, darkColor: ExoDark, fillColor: ExoGold, coreColor: ExoCore);
            return false;
        }

        if (_phase == PhaseLungeImpact)
        {
            float p = Math.Clamp(_phaseAge / (float)LungeImpactTicks, 0f, 1f);
            float env = 1f - p;
            Vector2 focal = owner.MountedCenter + _diveDir * 36f;
            Vector2[] jetPts = new Vector2[5];
            for (int k = 0; k < 5; k++)
                jetPts[k] = focal + _diveDir * (540f * (k / 4f));
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, jetPts[0], jetPts.AsSpan(1, 4), 48f * env, ExoDark, ExoGold, ExoCyan, 0.92f * env, 0.72f);
            EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, jetPts[0], jetPts.AsSpan(1, 4), 18f * env, ExoGold, ExoCore, ExoCore, 0.98f * env, 0.88f);
            EffectDrawing.DrawSharpCrossFlare(focal - Main.screenPosition, _diveDir.ToRotation(), p * 0.4f, 320f * env, 18f * env, ExoDark, ExoGold, ExoCore, 0.96f * env, 0.48f);
        }

        return false;
    }
}

/// <summary>
/// НАВЫК 3 — **Skybreaker Warp-Uppercut (`ExoGauntletSkybreakerHoldout` · КД 18с · v94_4)**:
/// - Фаза 1 (**0.30с = 18 тиков**): подготовка и замах (втягивание острых `parallaxNeedle` без засвета!);
/// - Фаза 2 (**10 тиков**): взлёт вверх с партиклами;
/// - Фаза 3 (**Телепорт прямо ПОД цель + точный трекинговый полёт `0.20с` = 12 тиков прямо В цель**):
///   безопасно учитывает пол (не выкидывает над боссом!) и точно доводит кулак под центр цели без перелёта;
/// - Фаза 4 (**Удар + 6 тиков импакта**): гарантированный титанический апперкот (`×8.5` крит!) с фонтаном энергии и партиклов вверх
///   из цели и из точки удара игрока;
/// - Фаза 5 (**Безопасный weave-телепорт >= 700px от босса** с огибанием снарядов).
/// </summary>
public sealed class ExoGauntletSkybreakerHoldout : ModProjectile
{
    public override string Texture => ExoPilebunkerGauntlets.AssetPath;

    private const int PhaseWindup = 0;       // 0.30с (18 тиков) замах
    private const int PhaseLaunchUp = 1;     // 10 тиков первичного взлёта вверх
    private const int PhaseUnderAscent = 2;  // Телепорт под цель + ровно 0.20с (12 тиков) точного взлёта прямо в цель!
    private const int PhaseImpactFreeze = 3; // Удар + 6 тиков взрывного фонтана
    private const int PhaseSafeWeave = 4;    // 8 тиков безопасного weave-ухода >= 700px от босса!

    private const int WindupTicks = 18;
    private const int LaunchUpTicks = 10;
    private const int UnderAscentTicks = 12;
    private const int ImpactFreezeTicks = 6;
    private const int SafeWeaveTicks = 8;

    private static readonly Color ExoDark = new(4, 22, 24);
    private static readonly Color ExoMint = new(28, 255, 178);
    private static readonly Color ExoCyan = new(36, 232, 255);
    private static readonly Color ExoGold = new(255, 198, 56);
    private static readonly Color ExoCore = new(234, 255, 250);

    private int ItemType => (int)Projectile.ai[0];

    private int _phase = PhaseWindup;
    private int _phaseAge;
    private int _targetNpcIdx = -1;
    private Vector2 _bossRefPos;
    private Vector2 _ascentStartWorld;
    private Vector2 _strikeOriginWorld;
    private Vector2 _escapeStartWorld;
    private Vector2 _escapeEndWorld;
    private Vector2[]? _escapeWeavePath;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3200;

    public override void SetDefaults()
    {
        Projectile.width = 110;
        Projectile.height = 110;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = WindupTicks + LaunchUpTicks + UnderAscentTicks + ImpactFreezeTicks + SafeWeaveTicks + 24;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_phase == PhaseImpactFreeze) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_phase != PhaseImpactFreeze)
            return false;

        // 1. Широкая вертикальная колонна апперкота (захватывает и немного ниже игрока, и высоко вверх!)
        Vector2 start = _strikeOriginWorld + new Vector2(0f, 160f);
        Vector2 end = _strikeOriginWorld + new Vector2(0f, -640f);
        float c = 0f;
        if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 320f, ref c))
            return true;

        // 2. Плотное ударное ядро вокруг точки апперкота (220px) — не промахивается по низким и подвижным целям!
        Vector2 nearStrike = Vector2.Clamp(_strikeOriginWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        if (Vector2.DistanceSquared(nearStrike, _strikeOriginWorld) <= 220f * 220f)
            return true;

        // 3. Дополнительный захват самой цели при быстром рывке босса в кадр импакта
        Vector2 nearBoss = Vector2.Clamp(_bossRefPos, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(nearBoss, _bossRefPos) <= 130f * 130f
            && Vector2.DistanceSquared(_bossRefPos, _strikeOriginWorld) <= 380f * 380f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 9.95f; // +40% урона со скиллов
        modifiers.ArmorPenetration += 100;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<ExoPilebunkerGauntletsPlayer>().TriggerHitFlash(1.30f);

        // Выбрасываем из цели кучу партиклов и энергии вверх!
        ExoGauntletsFxSystem.EmitShockCone(target.Center, -Vector2.UnitY, 640f, 260f, isOverdrive: true, maxAge: 22);
        ExoGauntletsFxSystem.EmitShockRing(target.Center, 380f, isReverse: false, isOverdrive: true, maxAge: 22);
        ExoGauntletsFxSystem.EmitMach3DWave(target.Center, -Vector2.UnitY, 14f, 34f, 215f, isGold: true, maxAge: 20);
        if (!Main.dedServ)
        {
            ExoGauntletsFxSystem.EmitHitImpact(target.Center, -Vector2.UnitY, 1.38f, isCrit: true);
            EffectDrawing.SpawnExoGauntletBurst(target.Center, 34, 8f, 32f);
            EffectDrawing.SpawnParallaxNeedleWave(
                target.Center, 46, 22f, 92f, ExoGold, ExoCore,
                0.86f, 10, 24, 1.65f, coneAngle: -MathHelper.PiOver2, coneSpread: 0.72f
            );
        }
    }

    private static bool IsValidSkybreakerTarget(NPC n) =>
        n.active && !n.friendly && !n.dontTakeDamage && n.life > 0 && !n.CountsAsACritter
        && (n.CanBeChasedBy() || n.type == NPCID.TargetDummy);

    private NPC? ResolveTarget(Player owner)
    {
        if (_targetNpcIdx >= 0 && _targetNpcIdx < Main.maxNPCs && IsValidSkybreakerTarget(Main.npc[_targetNpcIdx]))
            return Main.npc[_targetNpcIdx];

        // 1. Сначала ищем ближайшую валидную цель рядом с курсором (до 650px — удобно фокусить босса или манекен!)
        if (Projectile.owner == Main.myPlayer)
        {
            NPC? nearCursor = null;
            float bestSq = 650f * 650f;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!IsValidSkybreakerTarget(n)) continue;
                float dSq = Vector2.DistanceSquared(Main.MouseWorld, n.Center);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    nearCursor = n;
                }
            }
            if (nearCursor != null)
            {
                _targetNpcIdx = nearCursor.whoAmI;
                return nearCursor;
            }
        }

        // 2. Затем босс или цель с наибольшим ХП в радиусе 2800px
        NPC? boss = CombatTargetingHelper.FindBossOrHighestHpTarget(owner.MountedCenter, 2800f);
        if (boss != null && IsValidSkybreakerTarget(boss))
        {
            _targetNpcIdx = boss.whoAmI;
            return boss;
        }

        // 3. Фоллбек — ближайшая валидная цель / TargetDummy к игроку
        NPC? nearest = null;
        float bestPlayerSq = 2000f * 2000f;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!IsValidSkybreakerTarget(n)) continue;
            float dSq = Vector2.DistanceSquared(owner.MountedCenter, n.Center);
            if (dSq < bestPlayerSq)
            {
                bestPlayerSq = dSq;
                nearest = n;
            }
        }
        if (nearest != null)
        {
            _targetNpcIdx = nearest.whoAmI;
            return nearest;
        }
        return null;
    }

    /// <summary>
    /// Находит чистую точку прямо ПОД целью (или у самых ног, если цель стоит на твёрдом полу —
    /// никогда не улетает на 220px в сторону или выше босса!).
    /// </summary>
    private static Vector2 FindUnderTargetWarpSpot(Player owner, NPC? tgt, Vector2 refPos)
    {
        float baseBottomY = tgt != null ? tgt.Bottom.Y : (refPos.Y + 24f);
        float centerX = tgt != null ? tgt.Center.X : refPos.X;

        // Пробуем строго под целью (от 115px вниз до самого нижнего края цели)
        float[] belowOffsets = new float[] { 115f, 84f, 54f, 26f, 0f };
        for (int i = 0; i < belowOffsets.Length; i++)
        {
            Vector2 cand = new(centerX, baseBottomY + belowOffsets[i]);
            if (!Collision.SolidCollision(cand - owner.Size * 0.5f, owner.width, owner.height))
                return cand;
        }

        // Если цель стоит на твёрдых блоках -> ставим игрока вплотную у её ног (сбоку на полу, чтобы апперкот пробил ровно вверх!)
        int side = owner.MountedCenter.X <= centerX ? -1 : 1;
        float[] sideX = new float[] { side * 34f, -side * 34f, 0f, side * 62f, -side * 62f };
        for (int i = 0; i < sideX.Length; i++)
        {
            Vector2 cand = new(centerX + sideX[i], baseBottomY - owner.height * 0.5f - 2f);
            if (!Collision.SolidCollision(cand - owner.Size * 0.5f, owner.width, owner.height))
                return cand;
        }

        return refPos;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var gp = owner.GetModPlayer<ExoPilebunkerGauntletsPlayer>();

        if (_phase == PhaseWindup && _phaseAge == 0)
        {
            ResolveTarget(owner);
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.14f, Volume = 0.96f }, owner.MountedCenter);
        }

        _phaseAge++;
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);
        gp.KeepKineticAfterimages(10);
        gp.TriggerGauntletAura(true, true, 1.15f, 5, isSkillOverdrive: true);

        if (_phase == PhaseWindup)
        {
            // ФАЗА 1: 0.30с (18 тиков) замах — втягиваем parallaxNeedle вокруг перчаток без засвета!
            float w01 = _phaseAge / (float)WindupTicks;
            owner.velocity *= 0.72f;
            Vector2 crouchFist = owner.MountedCenter + new Vector2(14f * owner.direction, MathHelper.Lerp(8f, 22f, w01));
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, (crouchFist - owner.MountedCenter).ToRotation() - MathHelper.PiOver2);
            gp.ReportGauntletPose(true, crouchFist, 0.95f * owner.direction, 0.40f + w01 * 0.10f);

            if (!Main.dedServ && _phaseAge % 2 == 1)
                EffectDrawing.SpawnInwardParallaxNeedles(crouchFist, 5, 56f, 155f, isGold: _phaseAge % 4 == 1, scaleMult: 1.14f);

            if (_phaseAge >= WindupTicks)
            {
                _phase = PhaseLaunchUp;
                _phaseAge = 0;
                ExoGauntletsFxSystem.EmitShockRing(owner.Bottom, 260f, isReverse: false, isOverdrive: true, maxAge: 18);
                ExoGauntletsFxSystem.EmitShockCone(owner.MountedCenter, -Vector2.UnitY, 340f, 185f, isOverdrive: true, maxAge: 15);
                if (!Main.dedServ)
                {
                    EffectDrawing.PlayHydraulicPunchSound(owner.MountedCenter, pitchShift: 0.18f, volume: 0.98f, isHeavy: true);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 28, 16f, 64f, ExoMint, ExoCore, 0.86f, 8, 18, 1.44f, coneAngle: -MathHelper.PiOver2, coneSpread: 0.85f);
                }
            }
        }
        else if (_phase == PhaseLaunchUp)
        {
            // ФАЗА 2: Взлёт вверх с кучей партиклов и выбросом энергии
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, new Vector2(owner.direction * 3.2f, -20.5f));
            owner.velocity = new Vector2(owner.direction * 3.2f, -20.5f);
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, -MathHelper.PiOver2 - MathHelper.PiOver2);
            gp.ReportGauntletPose(true, owner.MountedCenter + new Vector2(10f * owner.direction, -26f), 0f, 0.44f);

            if (!Main.dedServ)
            {
                EffectDrawing.SpawnExoGauntletBurst(owner.MountedCenter, 8, 5f, 18f);
                if (_phaseAge % 2 == 0)
                    EffectDrawing.SpawnParallaxNeedleWave(owner.Bottom, 8, 14f, 44f, ExoCyan, ExoCore, 0.87f, 6, 14, 1.24f, coneAngle: MathHelper.PiOver2, coneSpread: 0.65f);
            }

            if (_phaseAge >= LaunchUpTicks)
            {
                // РЕЗКИЙ ТЕЛЕПОРТ ПРЯМО ПОД ЦЕЛЬ (с безопасной проверкой пола!)
                Vector2 preWarp = owner.MountedCenter;
                NPC? tgt = ResolveTarget(owner);
                _bossRefPos = tgt != null ? tgt.Center : Main.MouseWorld;
                Vector2 underSpot = FindUnderTargetWarpSpot(owner, tgt, _bossRefPos);

                gp.NotifyOwnWarp(6);
                ProjectileWeavePathfinder.TrySafeBlinkTo(owner, underSpot, out Vector2 landed);
                _ascentStartWorld = landed;
                gp.GrantSafeEscapeImmunity(UnderAscentTicks + ImpactFreezeTicks + SafeWeaveTicks + 14);
                ExoGauntletsFxSystem.EmitWarpCorridor(preWarp, landed, widthPx: 28f, isGoldOverdrive: true, maxAge: 24);
                ExoGauntletsFxSystem.EmitShockRing(landed, 260f, isReverse: false, isOverdrive: true, maxAge: 18);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.24f, Volume = 0.98f }, landed);
                    EffectDrawing.SpawnParallaxNeedleWave(landed, 26, 16f, 62f, ExoGold, ExoCore, 0.86f, 8, 18, 1.42f, coneAngle: MathHelper.PiOver2, coneSpread: 0.95f);
                }

                _phase = PhaseUnderAscent;
                _phaseAge = 0;
            }
        }
        else if (_phase == PhaseUnderAscent)
        {
            // ФАЗА 3: Ровно 0.20с (12 тиков) точного трекингового взлёта ПРЯМО ПОД ЦЕНТР ЦЕЛИ (без перелёта вверх!)
            NPC? tgt = ResolveTarget(owner);
            if (tgt != null)
                _bossRefPos = tgt.Center;

            float u = Math.Clamp(_phaseAge / (float)UnderAscentTicks, 0f, 1f);
            float ease = u * u * (2.2f - 1.2f * u);
            Vector2 strikeGoal = _bossRefPos + new Vector2(0f, 14f);
            Vector2 want = Vector2.Lerp(_ascentStartWorld, strikeGoal, Math.Clamp(ease, 0f, 1f));
            Vector2 delta = want - owner.MountedCenter;

            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, delta);
            owner.velocity = new Vector2(delta.X, MathF.Min(delta.Y, -6f));
            owner.ChangeDir(_bossRefPos.X >= owner.MountedCenter.X ? 1 : -1);
            gp.ReportGauntletPose(true, owner.MountedCenter + new Vector2(8f * owner.direction, -30f), 0f, 0.48f);

            if (!Main.dedServ)
            {
                EffectDrawing.SpawnExoGauntletBurst(owner.MountedCenter, 8, 5f, 18f);
                if (_phaseAge % 2 == 0)
                {
                    ExoGauntletsFxSystem.EmitMach3DWave(owner.Bottom, Vector2.UnitY, 5f, 22f, 118f, isGold: _phaseAge % 4 == 0, maxAge: 13);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 10, 16f, 52f, ExoMint, ExoCore, 0.86f, 6, 15, 1.32f, coneAngle: -MathHelper.PiOver2, coneSpread: 0.70f);
                }
            }

            if (_phaseAge >= UnderAscentTicks)
            {
                // ФАЗА 4: СОКРУШИТЕЛЬНЫЙ АППЕРКОТ ПРЯМО ПО ЦЕЛИ + ФОНТАН ЭНЕРГИИ ВВЕРХ!
                _phase = PhaseImpactFreeze;
                _phaseAge = 0;
                if (tgt != null)
                    _bossRefPos = tgt.Center;
                _strikeOriginWorld = owner.MountedCenter;
                Projectile.Center = _strikeOriginWorld;
                Projectile.ResetLocalNPCHitImmunity();

                ExoGauntletsFxSystem.EmitShockCone(_strikeOriginWorld + new Vector2(0f, 24f), -Vector2.UnitY, 680f, 300f, isOverdrive: true, maxAge: 24);
                ExoGauntletsFxSystem.EmitShockRing(_strikeOriginWorld, 420f, isReverse: false, isOverdrive: true, maxAge: 22);
                ExoGauntletsFxSystem.EmitDoubleReverseShockwaveIntoPlayer(owner, _strikeOriginWorld, -Vector2.UnitY, 1.60f);

                if (!Main.dedServ)
                {
                    EffectDrawing.PlayHydraulicPunchSound(_strikeOriginWorld, pitchShift: -0.32f, volume: 1.0f, isHeavy: true);
                    EffectDrawing.SpawnExoGauntletBurst(_strikeOriginWorld, 36, 8f, 34f);
                    EffectDrawing.SpawnParallaxNeedleWave(
                        _strikeOriginWorld, 48, 22f, 92f, ExoMint, ExoCore,
                        0.86f, 10, 24, 1.65f, coneAngle: -MathHelper.PiOver2, coneSpread: 0.82f
                    );
                    if (Projectile.owner == Main.myPlayer)
                    {
                        CombatText.NewText(owner.Hitbox, ExoGold, "✦ SKYBREAKER WARP-UPPERCUT! ✦", dramatic: true);
                        WeaponScreenEffectSystem.TriggerFisheye(owner, _strikeOriginWorld, -0.38f, 0.90f, 0.15f, owner.HeldItem, 0.96f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(_strikeOriginWorld, -Vector2.UnitY, 14.5f, 12f, 14, 2600f));
                    }
                }
            }
        }
        else if (_phase == PhaseImpactFreeze)
        {
            NPC? tgt = ResolveTarget(owner);
            if (tgt != null)
                _bossRefPos = tgt.Center;
            owner.velocity *= 0.65f;
            gp.ReportGauntletPose(true, owner.MountedCenter + new Vector2(8f * owner.direction, -38f), 0f, 0.50f);

            if (_phaseAge >= ImpactFreezeTicks)
            {
                // ФАЗА 5: БЕЗОПАСНЫЙ WEAVE-УХОД НА ДИСТАНЦИЮ >= 700px ОТ БОССА, ОГИБАЯ ВСЕ СНАРЯДЫ!
                _phase = PhaseSafeWeave;
                _phaseAge = 0;
                _escapeStartWorld = owner.MountedCenter;
                Vector2 threatCenter = _bossRefPos;
                Vector2 away = (_escapeStartWorld - threatCenter).SafeNormalize(new Vector2(-owner.direction, -0.45f));

                Vector2 safeSpot = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
                    owner,
                    _escapeStartWorld,
                    minDist: 700f,
                    maxDist: 1120f,
                    preferredDir: away,
                    avoidCenter: threatCenter,
                    minDistFromAvoid: 700f,
                    requireClearPath: true
                );
                if (Vector2.Distance(safeSpot, threatCenter) < 700f)
                {
                    Vector2 pushed = threatCenter + (safeSpot - threatCenter).SafeNormalize(away) * 760f;
                    safeSpot = ProjectileWeavePathfinder.HasUnobstructedRoute(owner, _escapeStartWorld, pushed)
                        ? pushed
                        : ProjectileWeavePathfinder.TraceMaxUnobstructedCenter(owner, _escapeStartWorld, pushed);
                }

                _escapeEndWorld = safeSpot;
                _escapeWeavePath = ProjectileWeavePathfinder.BuildWeavePath(owner, _escapeStartWorld, _escapeEndWorld, 12, 72f);
                ExoGauntletsFxSystem.EmitWarpCorridor(_escapeStartWorld, _escapeEndWorld, widthPx: 24f, isGoldOverdrive: false, maxAge: 24);
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item8 with { Pitch = 0.36f, Volume = 0.94f }, _escapeStartWorld);
            }
        }
        else
        {
            float u = Math.Clamp(_phaseAge / (float)SafeWeaveTicks, 0f, 1f);
            float ease = 1f - MathF.Pow(1f - u, 2.2f);
            Vector2 want = u >= 0.99f ? _escapeEndWorld : ProjectileWeavePathfinder.SamplePath(_escapeWeavePath!, ease);
            ProjectileWeavePathfinder.MoveStepUnobstructed(owner, want - owner.MountedCenter);
            owner.velocity *= 0.65f;

            if (_phaseAge >= SafeWeaveTicks)
            {
                gp.NotifyOwnWarp(6);
                ProjectileWeavePathfinder.TrySafeBlinkTo(owner, _escapeEndWorld, out Vector2 landed);
                ExoGauntletsFxSystem.EmitShockRing(landed, 230f, isReverse: false, isOverdrive: false, maxAge: 16);
                if (!Main.dedServ)
                    EffectDrawing.SpawnExoGauntletBurst(landed, 16, 5f, 18f);
                Projectile.Kill();
            }
        }

        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;

        if (_phase == PhaseUnderAscent || _phase == PhaseImpactFreeze)
        {
            Vector2 p = owner.MountedCenter;
            EffectDrawing.DrawExoGauntletPunchArc(sb, p, 420f, -MathHelper.PiOver2, -owner.direction, 4.6f, -MathHelper.PiOver2, 0.44f, 0.96f, 1.0f, Projectile.identity * 5.1f);
            EffectDrawing.DrawUltraHDLightning(
                sb, (p + new Vector2(0f, 40f)) - Main.screenPosition, (p + new Vector2(0f, -580f)) - Main.screenPosition,
                seed: MathF.Floor(time * 32f) * 7.5f, thicknessPx: 4.0f, maxDisplacementPx: 30f,
                opacity: 0.96f, darkShadowColor: ExoDark, primaryGlowColor: ExoGold, coreColor: ExoCore, spawnBranches: true
            );
        }

        return false;
    }
}

/// <summary>
/// НАВЫК 4 — **Брошенная Перчатка с Суперлазером (`ExoThrownLaserGauntlet` · КД 40с)**:
/// - `ai[0] = 0` (Левая перчатка #1) или `1` (Правая перчатка #2), `ai[1] = targetX`, `ai[2] = targetY`;
/// - После броска 2-й перчатки запускается синхронная **`0.7с` (`42` тика) зарядка** (молния между двумя перчатками +
///   3D-кольца коллиматора + тонкие лазеры наведения к курсору);
/// - Затем до **`5.0с` (`300` тиков)** ОБЕ перчатки стреляют мощнейшими **`ExoGauntletTwinBeam.fx`** лазерами,
///   которые плавно **ведутся строго по курсору игрока**, а сам игрок получает **`+50%` movement и `+25%` MS**!
/// </summary>
public sealed class ExoThrownLaserGauntlet : ModProjectile
{
    public override string Texture => ExoPilebunkerGauntlets.LeftAssetPath;

    private const int StateFlyOut = 0;
    private const int StateWaitPartner = 1;
    private const int StateSyncCharge = 2; // 0.70с (42 тика) синхронной зарядки!
    private const int StateFireLaser = 3;  // 5.00с (300 тиков) двойных суперлазеров по курсору!
    private const int StateReturn = 4;     // 16 тиков возврата в руки игрока

    private const int SyncChargeTicks = 42; // Ровно 0.70 сек!
    private const int LaserFireTicks = 300; // Ровно 5.00 сек!
    private const int ReturnTicks = 16;
    private const float BeamLengthPx = 1650f;
    private const float BeamWidthPx = 118f;

    private static readonly Color ExoDark = new(4, 22, 24);
    private static readonly Color ExoMint = new(28, 255, 178);
    private static readonly Color ExoCyan = new(36, 232, 255);
    private static readonly Color ExoGold = new(255, 198, 56);
    private static readonly Color ExoCore = new(234, 255, 250);

    private bool IsRightHand => Projectile.ai[0] >= 0.5f;
    public bool IsFiringLaser => _state == StateFireLaser;

    private int _state = StateFlyOut;
    private int _stateAge;
    private bool _inited;
    private Vector2 _anchorPos;
    private Vector2 _returnStartPos;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private int _partnerProjIdx = -1;
    private bool _syncPending;
    private float _seed;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 3600;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 7;
        Projectile.timeLeft = 600;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_state == StateFireLaser) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_state != StateFireLaser)
            return false;
        Vector2 start = Projectile.Center + _aimDir * 24f;
        Vector2 end = start + _aimDir * BeamLengthPx;
        float c = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, BeamWidthPx * 0.78f, ref c);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.45f; // +40% урона со скиллов (от 1.24f с учётом +20% базы)
        modifiers.ArmorPenetration += 100;
        if (_stateAge % 12 < 6)
            modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<ExoPilebunkerGauntlets>());
        if (!Main.dedServ)
            ExoGauntletsFxSystem.EmitHitImpact(target.Center, _aimDir, 0.88f, hit.Crit);
    }

    public void BeginSynchronizedLaserSequence(int partnerIdx)
    {
        _partnerProjIdx = partnerIdx;
        _syncPending = true;
        if (_state == StateWaitPartner)
        {
            _state = StateSyncCharge;
            _stateAge = 0;
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.24f, Volume = 0.94f }, Projectile.Center);
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead)
        {
            Projectile.Kill();
            return;
        }

        if (!_inited)
        {
            _inited = true;
            _anchorPos = new Vector2(Projectile.ai[1], Projectile.ai[2]);
            _seed = Main.rand.NextFloat(0f, 100f);
            _aimDir = (_anchorPos - owner.MountedCenter).SafeNormalize(Vector2.UnitX);
            _aimAngle = _aimDir.ToRotation();
        }

        _stateAge++;
        Projectile.timeLeft = 12;

        // Наведение перчатки и луча на курсор игрока!
        if (Projectile.owner == Main.myPlayer && _state >= StateWaitPartner && _state <= StateFireLaser)
        {
            Vector2 want = (Main.MouseWorld - Projectile.Center).SafeNormalize(_aimDir);
            float turn = _state == StateFireLaser ? 0.22f : 0.30f;
            _aimDir = Vector2.Lerp(_aimDir, want, turn).SafeNormalize(want);
            _aimAngle = _aimDir.ToRotation();
        }

        if (_state == StateFlyOut)
        {
            Vector2 toAnchor = _anchorPos - Projectile.Center;
            float dist = toAnchor.Length();
            const float speed = 48f;
            if (dist <= speed)
            {
                Projectile.Center = _anchorPos;
                ExoGauntletsFxSystem.EmitShockRing(_anchorPos, 170f, isReverse: false, isOverdrive: false, maxAge: 15);
                if (!Main.dedServ)
                    EffectDrawing.PlayHydraulicPunchSound(_anchorPos, pitchShift: 0.32f, volume: 0.85f, isHeavy: false);

                if (_syncPending)
                {
                    _state = StateSyncCharge;
                    _stateAge = 0;
                    if (!Main.dedServ)
                        SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.24f, Volume = 0.94f }, _anchorPos);
                }
                else
                {
                    _state = StateWaitPartner;
                    _stateAge = 0;
                }
            }
            else
            {
                Vector2 d = toAnchor / dist;
                Projectile.Center += d * speed;
                _aimDir = d;
                _aimAngle = d.ToRotation();
                if (!Main.dedServ && _stateAge % 2 == 0)
                    EffectDrawing.SpawnExoGauntletBurst(Projectile.Center, 4, 3f, 9f);
            }
        }
        else if (_state == StateWaitPartner)
        {
            float bob = MathF.Sin(Main.GlobalTimeWrappedHourly * 4.5f + _seed) * 4f;
            Projectile.Center = _anchorPos + new Vector2(0f, bob);
            if (_stateAge >= ExoPilebunkerGauntletsPlayer.SecondThrowWindowTicks)
            {
                _state = StateReturn;
                _stateAge = 0;
                _returnStartPos = Projectile.Center;
            }
        }
        else if (_state == StateSyncCharge)
        {
            // 0.70с (42 тика) синхронной зарядки обеих перчаток!
            float bob = MathF.Sin(Main.GlobalTimeWrappedHourly * 8f + _seed) * 3f;
            Projectile.Center = _anchorPos + new Vector2(0f, bob);

            if (!Main.dedServ && _stateAge % 10 == 1)
                ExoGauntletsFxSystem.EmitShockRing(Projectile.Center, 160f, isReverse: true, isOverdrive: true, maxAge: 11);

            if (_stateAge >= SyncChargeTicks)
            {
                _state = StateFireLaser;
                _stateAge = 0;
                Projectile.ResetLocalNPCHitImmunity();
                ExoGauntletsFxSystem.EmitShockRing(Projectile.Center, 290f, isReverse: false, isOverdrive: true, maxAge: 18);
                ExoGauntletsFxSystem.EmitMach3DWave(Projectile.Center + _aimDir * 24f, _aimDir, 9f, 28f, 180f, isGold: true, maxAge: 18);
                if (!Main.dedServ)
                {
                    EffectDrawing.PlayHydraulicPunchSound(Projectile.Center, pitchShift: -0.22f, volume: 1.0f, isHeavy: true);
                    if (Projectile.owner == Main.myPlayer && !IsRightHand)
                    {
                        WeaponScreenEffectSystem.TriggerFisheye(owner, Projectile.Center, -0.30f, 0.88f, 0.14f, owner.HeldItem, 0.90f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(Projectile.Center, _aimDir, 10.0f, 12f, 12, 2400f));
                    }
                }
            }
        }
        else if (_state == StateFireLaser)
        {
            // 5.00с (300 тиков) двойных суперлазеров по курсору + бафф игрока (+50% movement & +25% MS)!
            int rem = Math.Max(0, LaserFireTicks - _stateAge);
            owner.GetModPlayer<ExoPilebunkerGauntletsPlayer>().ReportTwinLaserBuff(rem, buffTicks: 5);

            Vector2 jitter = Main.rand.NextVector2Circular(2.5f, 2.5f);
            Projectile.Center = _anchorPos - _aimDir * 6f + jitter;

            if (!Main.dedServ)
            {
                Lighting.AddLight(Projectile.Center, new Vector3(0.32f, 1.0f, 0.86f));
                if (_stateAge % 14 == 0)
                {
                    SoundEngine.PlaySound(SoundID.Item15 with { Pitch = 0.36f, Volume = 0.56f }, Projectile.Center);
                    ExoGauntletsFxSystem.EmitMach3DWave(Projectile.Center + _aimDir * 30f, _aimDir, 9.5f, 24f, 145f, isGold: _stateAge % 28 == 0, maxAge: 14);
                }
                if (_stateAge % 2 == 0)
                {
                    Vector2 muzzle = Projectile.Center + _aimDir * 24f;
                    Vector2 perp = new(-_aimDir.Y, _aimDir.X);
                    Vector2 sp = muzzle + _aimDir * Main.rand.NextFloat(20f, 760f) + perp * Main.rand.NextFloat(-34f, 34f);
                    ParticleSystem.Spawn(
                        _stateAge % 4 == 0 ? EffectDrawing.ExoGauntletGoldSpark : EffectDrawing.ExoGauntletMachNeedle,
                        sp, _aimDir * Main.rand.NextFloat(16f, 30f), Main.rand.NextFloat(0.72f, 1.35f), 13
                    );
                }
                // Взрывные искры в точке схождения двух лазеров (на курсоре!)
                if (!IsRightHand && Projectile.owner == Main.myPlayer && _stateAge % 4 == 0)
                {
                    EffectDrawing.SpawnExoGauntletBurst(Main.MouseWorld, 5, 4f, 14f);
                }
            }

            if (_stateAge >= LaserFireTicks)
            {
                _state = StateReturn;
                _stateAge = 0;
                _returnStartPos = Projectile.Center;
                ExoGauntletsFxSystem.EmitShockRing(Projectile.Center, 220f, isReverse: false, isOverdrive: true, maxAge: 16);
            }
        }
        else
        {
            float u = Math.Clamp(_stateAge / (float)ReturnTicks, 0f, 1f);
            float ease = u * u;
            Projectile.Center = Vector2.Lerp(_returnStartPos, owner.MountedCenter, ease);
            _aimAngle = (owner.MountedCenter - Projectile.Center).ToRotation();
            if (_stateAge >= ReturnTicks)
            {
                ExoGauntletsFxSystem.EmitShockRing(owner.MountedCenter, 130f, isReverse: true, isOverdrive: false, maxAge: 12);
                Projectile.Kill();
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || !_inited)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 muzzle = Projectile.Center + _aimDir * 24f;
        Vector2 muzScr = muzzle - Main.screenPosition;

        // 1. Во время 0.7с зарядки: дуга синхронизации между двумя перчатками + 3D-кольца коллиматора + лазер наведения!
        if (_state == StateSyncCharge)
        {
            float c01 = Math.Clamp(_stateAge / (float)SyncChargeTicks, 0f, 1f);
            Texture2D pix = TextureAssets.MagicPixel.Value;
            sb.Draw(pix, muzScr, new Rectangle(0, 0, 1, 1), EffectDrawing.Emission(ExoGold, 0.70f * c01), _aimAngle, new Vector2(0f, 0.5f), new Vector2(BeamLengthPx * c01, 2.8f), SpriteEffects.None, 0f);

            for (int k = 0; k < 3; k++)
            {
                Vector2 rPos = Projectile.Center + _aimDir * (18f + k * 24f);
                float rad = MathHelper.Lerp(78f, 34f + k * 16f, c01 * c01);
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, rPos, rad, time * (k % 2 == 0 ? 14f : -14f), 0f, 1.22f, _aimAngle, (k == 2 ? ExoGold : ExoMint) * (0.92f * c01), additive: true);
            }

            // Молния-связь между левой и правой перчатками!
            if (!IsRightHand && _partnerProjIdx >= 0 && _partnerProjIdx < Main.maxProjectiles && Main.projectile[_partnerProjIdx].active)
            {
                EffectDrawing.DrawUltraHDLightning(
                    sb, Projectile.Center - Main.screenPosition, Main.projectile[_partnerProjIdx].Center - Main.screenPosition,
                    seed: MathF.Floor(time * 28f) * 6.1f, thicknessPx: 2.6f * c01, maxDisplacementPx: 22f,
                    opacity: 0.90f * c01, darkShadowColor: ExoDark, primaryGlowColor: ExoCyan, coreColor: ExoCore, spawnBranches: true
                );
            }

            EffectDrawing.DrawSapphireRays(sb, muzScr, 130f * c01, time * 9f, ExoDark, ExoGold, ExoCore, 0.95f * c01, 1.62f, 0.18f);
        }

        // 2. Во время 5.0с залпа: МОЩНЕЙШИЙ ДВОЙНОЙ СУПЕРЛАЗЕР (`ExoGauntletTwinBeam.fx` + молния + 3D-кольца + вспышка)!
        if (_state == StateFireLaser)
        {
            float bIn = Math.Clamp(_stateAge / 5f, 0f, 1f);
            float bOut = Math.Clamp((LaserFireTicks - _stateAge) / 10f, 0f, 1f);
            float env = bIn * bOut;
            float w = BeamWidthPx * (0.52f + 0.48f * env);

            EffectDrawing.DrawExoGauntletTwinBeam(sb, muzzle, _aimDir, BeamLengthPx, w, 0.45f + 0.55f * env, 0.98f * env, _seed);
            EffectDrawing.DrawUltraHDLightning(
                sb, muzScr, (muzzle + _aimDir * BeamLengthPx) - Main.screenPosition,
                seed: MathF.Floor(time * 32f) * 7.3f + _seed, thicknessPx: 3.0f * env, maxDisplacementPx: 26f * env,
                opacity: 0.90f * env, darkShadowColor: ExoDark, primaryGlowColor: IsRightHand ? ExoGold : ExoMint, coreColor: ExoCore, spawnBranches: true
            );

            for (int rIdx = 0; rIdx < 3; rIdx++)
            {
                float ru = (time * 2.6f + rIdx * 0.33f) % 1f;
                Vector2 rPos = muzzle + _aimDir * (ru * BeamLengthPx * 0.85f);
                float rFade = MathF.Sin(ru * MathHelper.Pi) * env;
                EffectDrawing.Draw3DGyroscopeQuad(sb, EffectDrawing.SoftShockwaveRing, rPos, w * 0.65f, time * 14f + rIdx, 0f, 1.22f, _aimAngle, (IsRightHand ? ExoGold : ExoCyan) * (0.86f * rFade), additive: true);
            }

            EffectDrawing.DrawSapphireRays(sb, muzScr, 175f * env, time * 9.5f + _seed, ExoDark, ExoMint, ExoCore, 0.96f * env, 1.66f, 0.18f);
            EffectDrawing.DrawSharpCrossFlare(muzScr, _aimAngle, 0.16f, 290f * env, 16f * env, ExoDark, ExoGold, ExoCore, 0.96f * env, 0.45f);

            // Точка схождения обоих лазеров прямо на курсоре!
            if (!IsRightHand && Projectile.owner == Main.myPlayer)
            {
                Vector2 convScr = Main.MouseWorld - Main.screenPosition;
                EffectDrawing.DrawSapphireRays(sb, convScr, 145f * env, -time * 10f, ExoDark, ExoGold, ExoCore, 0.92f * env, 1.66f, 0.19f);
                EffectDrawing.DrawSharpCrossFlare(convScr, time * 5f, 0.16f, 235f * env, 14f * env, ExoDark, ExoMint, ExoCore, 0.94f * env, 0.78f);
            }
        }

        // 3. Сам спрайт парящей экзо-перчатки (144×144) + мощное _Glow.png!
        string basePath = IsRightHand ? ExoPilebunkerGauntlets.RightAssetPath : ExoPilebunkerGauntlets.LeftAssetPath;
        string glowPath = IsRightHand ? ExoPilebunkerGauntlets.RightGlowAssetPath : ExoPilebunkerGauntlets.LeftGlowAssetPath;
        Texture2D tex = EffectDrawing.Texture(basePath).Value;
        Texture2D glTex = EffectDrawing.Texture(glowPath).Value;
        Vector2 orig = tex.Size() * 0.5f;
        Vector2 scr = Projectile.Center - Main.screenPosition;
        float sc = _state == StateFireLaser ? 0.54f : 0.48f;
        float drawRot = _aimAngle + MathHelper.PiOver2;

        sb.Draw(tex, scr, null, Color.White, drawRot, orig, sc, SpriteEffects.None, 0f);
        sb.Draw(glTex, scr, null, EffectDrawing.Emission(ExoMint, _state == StateFireLaser ? 2.6f : 1.9f), drawRot, orig, sc, SpriteEffects.None, 0f);
        sb.Draw(glTex, scr, null, EffectDrawing.Emission(_state == StateFireLaser ? ExoGold : ExoCyan, 1.25f), drawRot, orig, sc, SpriteEffects.None, 0f);
        return false;
    }
}


/// <summary>
/// ПАССИВКА ДЭША — **Kinetic Dash Punch (`ExoGauntletDashPunchHoldout` v94_1)**:
/// При любом дэше (ванильном или модовом) игрок автоматически совершает мощный прямой удар вперёд
/// по направлению рывка с полным сбором энергии сзади -> фокусным взрывом -> пролетающими назад сквозь
/// персонажа shockwave -> концентрированным потоком энергии вперёд!
/// </summary>
public sealed class ExoGauntletDashPunchHoldout : ModProjectile
{
    public override string Texture => ExoPilebunkerGauntlets.AssetPath;

    private const int DurationTicks = 14;
    private const float DashPunchReachPx = 460f;

    private static readonly Color ExoDark = new(4, 22, 24);
    private static readonly Color ExoMint = new(28, 255, 178);
    private static readonly Color ExoCyan = new(36, 232, 255);
    private static readonly Color ExoGold = new(255, 198, 56);
    private static readonly Color ExoCore = new(234, 255, 250);

    private int ItemType => (int)Projectile.ai[0];

    private int _age;
    private Vector2 _dir = Vector2.UnitX;
    private bool _didBlast;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2000;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = DurationTicks + 2;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= 1 && _age <= DurationTicks - 1) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 start = owner.MountedCenter;
        Vector2 end = start + _dir * DashPunchReachPx;
        float c = 0f;
        return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), start, end, 175f, ref c);
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.95f;
        modifiers.ArmorPenetration += 84;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.GetModPlayer<ExoPilebunkerGauntletsPlayer>().TriggerHitFlash(1.08f);
        if (!Main.dedServ)
            ExoGauntletsFxSystem.EmitHitImpact(target.Center, _dir, 1.08f, isCrit: true);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
            _dir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);

        _age++;
        Projectile.timeLeft = Math.Max(1, DurationTicks - _age + 1);
        Projectile.Center = owner.MountedCenter;

        float t = Math.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float thrust = MathF.Sin(t * MathHelper.Pi);
        float ang = _dir.ToRotation();
        Vector2 fistPos = owner.MountedCenter + _dir * MathHelper.Lerp(14f, 52f, thrust);

        var gp = owner.GetModPlayer<ExoPilebunkerGauntletsPlayer>();
        gp.ReportGauntletPose(true, fistPos, ang + MathHelper.PiOver2, 0.44f);
        gp.KeepKineticAfterimages(4);
        gp.TriggerGauntletAura(true, true, 1.22f, 6, isSkillOverdrive: true);

        if (!_didBlast && _age >= 1)
        {
            _didBlast = true;
            ExoGauntletsFxSystem.EmitKineticFunnelPunch(owner, fistPos, _dir, DashPunchReachPx + 45f, 210f, 1.18f, isOverdrive: true);
            if (!Main.dedServ)
            {
                EffectDrawing.PlayHydraulicPunchSound(fistPos, pitchShift: 0.10f, volume: 0.96f, isHeavy: true);
                if (Projectile.owner == Main.myPlayer)
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(fistPos, _dir, 6.8f, 12f, 8, 1600f));
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age < 1)
            return false;

        Player owner = Main.player[Projectile.owner];
        SpriteBatch sb = Main.spriteBatch;
        float t = Math.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        Vector2 focal = owner.MountedCenter + _dir * 38f;
        float len = DashPunchReachPx * (0.50f + 0.54f * t);

        Vector2[] jetPts = new Vector2[5];
        for (int k = 0; k < 5; k++)
            jetPts[k] = focal + _dir * (len * (k / 4f));

        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, jetPts[0], jetPts.AsSpan(1, 4), 38f * env, ExoDark, ExoMint, ExoCyan, 0.90f * env, 0.68f);
        EffectDrawing.DrawSeamlessTaperedTrailMesh(sb, jetPts[0], jetPts.AsSpan(1, 4), 14f * env, ExoGold, ExoCore, ExoCore, 0.96f * env, 0.88f);
        EffectDrawing.DrawSharpCrossFlare(focal - Main.screenPosition, _dir.ToRotation(), t * 0.4f, 255f * env, 15f * env, ExoDark, ExoMint, ExoCore, 0.95f * env, 0.48f);
        return false;
    }
}
