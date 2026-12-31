#nullable enable
using System;
using System.Collections.Generic;
using helluvia01.Content.DamageClasses;
using helluvia01.Content.Items.Weapons.Melee;
using helluvia01.Content.Mechanics;
using helluvia01.Content.Particles;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

internal static class BloodstoneBloodSprayHelper
{
    /// <summary>
    /// Разбрасывает капли и сгустки крови строго по касательному направлению удара косы!
    /// </summary>
    public static void EmitDirectionalSpray(Vector2 pivot, float reachPx, float bladeAng, int swingDir, int count)
    {
        if (Main.dedServ || count <= 0)
            return;

        Vector2 radial = bladeAng.ToRotationVector2();
        Vector2 tangent = (bladeAng + swingDir * MathHelper.PiOver2).ToRotationVector2();

        for (int i = 0; i < count; i++)
        {
            float radFrac = Main.rand.NextFloat(0.58f, 0.96f);
            Vector2 spawnPos = pivot + radial * (reachPx * radFrac) + Main.rand.NextVector2Circular(18f, 18f);
            Vector2 vel = tangent * Main.rand.NextFloat(11f, 22f)
                + radial * Main.rand.NextFloat(2.5f, 7.5f)
                + Main.rand.NextVector2Circular(2.4f, 2.4f);

            ParticleSystemStyle style = (i % 3) switch
            {
                0 => EffectDrawing.BloodstoneSplatterDropParticle,
                1 => EffectDrawing.BloodstoneArterialOrbParticle,
                _ => EffectDrawing.BloodstoneMawShardParticle
            };
            ParticleSystem.Spawn(style, spawnPos, vel, scaleMult: Main.rand.NextFloat(0.75f, 1.38f), lifetimeOverride: Main.rand.Next(14, 22));
        }
    }
}

/// <summary>
/// Одна из 5 самонаводящихся кровавых кос, вылетающих из впечатанной пентаграммы при выходе из портала ПКМ (<=50% HP)!
/// </summary>
public sealed class BloodstoneHomingScythe : ModProjectile
{
    public override string Texture => BloodstoneAnathema.AssetPath;

    private const int TrailCap = 14;
    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;
    private int _age;
    private bool _pendingSuperCrit;

    private static readonly Color VoidDark = new(10, 1, 4);
    private static readonly Color ArterialRed = new(214, 18, 30);
    private static readonly Color SuperGold = new(255, 198, 146);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 850;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = 2;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 14;
        Projectile.timeLeft = 105;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, Projectile.Center) <= 68f * 68f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        _pendingSuperCrit = false;
        modifiers.SourceDamage *= 0.80f;
        modifiers.ArmorPenetration += 36;

        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            var bp = owner.GetModPlayer<BloodstoneAnathemaPlayer>();
            _pendingSuperCrit = SuperCritSystem.TryRollSuperCrit(
                owner, owner.HeldItem, bp.BonusCritPercent, ref modifiers,
                superCritExtraMultiplier: bp.GetCurrentSuperCritExtraMultiplier()
            );
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active && _pendingSuperCrit)
        {
            _pendingSuperCrit = false;
            owner.GetModPlayer<BloodstoneAnathemaPlayer>().OnSuperCritTriggered(target);
        }

        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<BloodstoneAnathema>());
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 10, 9f, 32f, ArterialRed, SuperGold, 0.89f, 6, 13, 1.18f);
            ParticleSystem.SpawnBurst(EffectDrawing.BloodstoneArterialOrbParticle, target.Center, 6, 3.5f, 12f, 0.72f, 1.25f);
        }
    }

    private NPC? FindNearestTarget(float maxRange = 1350f)
    {
        NPC? best = null;
        float bestSq = maxRange * maxRange;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || !n.CanBeChasedBy(Projectile)) continue;
            float dSq = Vector2.DistanceSquared(Projectile.Center, n.Center);
            if (dSq < bestSq) { bestSq = dSq; best = n; }
        }
        return best;
    }

    public override void AI()
    {
        _age++;
        if (_age >= 8)
        {
            NPC? t = FindNearestTarget(1350f);
            if (t != null)
            {
                Vector2 want = (t.Center - Projectile.Center).SafeNormalize(Vector2.UnitX) * 24.5f;
                Projectile.velocity = Vector2.Lerp(Projectile.velocity, want, 0.12f);
            }
        }
        else
        {
            Projectile.velocity *= 0.94f;
        }

        Projectile.rotation += 0.46f * (Projectile.velocity.X >= 0f ? 1f : -1f);

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = Projectile.Center;
        _trailCount = keep + 1;

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(0.95f, 0.12f, 0.18f));
            if (_age % 4 == 0)
            {
                ParticleSystem.Spawn(
                    _age % 8 == 0 ? EffectDrawing.BloodstoneSplatterDropParticle : EffectDrawing.BloodstoneArterialOrbParticle,
                    Projectile.Center + Main.rand.NextVector2Circular(14f, 14f),
                    -Projectile.velocity * 0.14f,
                    scaleMult: Main.rand.NextFloat(0.60f, 1.10f),
                    lifetimeOverride: 13
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fade = Math.Clamp(_age / 4f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 10f, 0f, 1f);
        if (_trailCount >= 3)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _trail[0], _trail.AsSpan(1, _trailCount - 1),
                18f * fade, VoidDark, ArterialRed, SuperGold, 0.78f * fade, 0.65f
            );
        }

        EffectDrawing.DrawBloodstoneScytheSlash(
            Main.spriteBatch, Projectile.Center, 78f, Projectile.rotation, 1,
            4.55f, 0f, 0.92f, 0.80f * fade, Projectile.identity * 4.3f, detailScale: 1.05f
        );

        Texture2D tex = EffectDrawing.Texture(BloodstoneAnathema.AssetPath).Value;
        Texture2D glow = EffectDrawing.Texture(BloodstoneAnathema.GlowAssetPath).Value;
        Vector2 pos = Projectile.Center - Main.screenPosition;
        Main.EntitySpriteDraw(tex, pos, null, Color.White * fade, Projectile.rotation, tex.Size() * 0.5f, 0.44f, SpriteEffects.None);
        Main.EntitySpriteDraw(glow, pos, null, EffectDrawing.Emission(ArterialRed, 2.35f * fade), Projectile.rotation, glow.Size() * 0.5f, 0.44f, SpriteEffects.None);
        return false;
    }
}

/// <summary>
/// ЛКМ Bloodstone Anathema:
/// 1) Заряд 0.40с (24 тика) 1 раз на оба удара;
/// 2) Удар 1 (прыжок снизу вверх ~40% экрана) с аккуратным подбросом и разбрызгиванием крови по ходу удара;
/// 3) Удар 2 (сверху вниз ~40% экрана) с контролируемым мягким толчком вперёд (без чрезмерного улёта!) и разбрызгиванием крови!
/// </summary>
public sealed class BloodstoneAnathemaSwingHoldout : ModProjectile
{
    public override string Texture => BloodstoneAnathema.AssetPath;

    private const int ChargeTicks = 24;
    private const int RisingStrikeTicks = 15;
    private const int FallingStrikeTicks = 15;
    private const float FortyPercentScreenReachPx = 740f;

    private static readonly Color VoidDark = new(10, 1, 4);
    private static readonly Color ArterialRed = new(214, 18, 30);
    private static readonly Color SuperGold = new(255, 206, 148);

    private enum Phase { Charge = 0, RisingLeap = 1, DownwardPush = 2 }

    private int ItemType => (int)Projectile.ai[0];
    private Phase _phase = Phase.Charge;
    private int _phaseAge;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _bladeAng;
    private float _sweptRad;
    private int _swingDir = -1;
    private bool _pendingSuperCrit;
    private bool _stackedThisStrike;
    private Vector2 _lastHandWorld;
    private float _lastDrawRot;
    private bool _lastFlip;
    private float _lastScale = 0.64f;

    private Vector2 GetSlashPivot(Player owner) =>
        owner.MountedCenter + new Vector2(_facing * 72f, _phase == Phase.RisingLeap ? -16f : 12f);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1900;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = ChargeTicks + RisingStrikeTicks + FallingStrikeTicks + 6;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (_phase == Phase.Charge)
            return false;
        int dur = _phase == Phase.RisingLeap ? RisingStrikeTicks : FallingStrikeTicks;
        return (_phaseAge >= 1 && _phaseAge <= dur - 2) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (_phase == Phase.Charge)
            return false;

        Player owner = Main.player[Projectile.owner];
        Vector2 pivot = GetSlashPivot(owner);
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;
        if (d.LengthSquared() > FortyPercentScreenReachPx * FortyPercentScreenReachPx)
            return false;

        return d.X * _facing >= -165f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        _pendingSuperCrit = false;
        modifiers.SourceDamage *= _phase == Phase.DownwardPush ? 1.85f : 1.55f;
        modifiers.ArmorPenetration += 42;

        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            var bp = owner.GetModPlayer<BloodstoneAnathemaPlayer>();
            _pendingSuperCrit = SuperCritSystem.TryRollSuperCrit(
                owner, owner.HeldItem, bp.BonusCritPercent, ref modifiers,
                superCritExtraMultiplier: bp.GetCurrentSuperCritExtraMultiplier()
            );
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
        {
            var bp = owner.GetModPlayer<BloodstoneAnathemaPlayer>();
            if (_pendingSuperCrit)
            {
                _pendingSuperCrit = false;
                bp.OnSuperCritTriggered(target);
            }
            else if (!_stackedThisStrike)
            {
                _stackedThisStrike = true;
                bp.AddCritStack();
            }
        }

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 14, 11f, 38f, ArterialRed, SuperGold, 0.89f, 7, 15, 1.28f);
            ParticleSystem.SpawnBurst(EffectDrawing.BloodstoneSplatterDropParticle, target.Center, 8, 5f, 16f, 0.80f, 1.40f);
        }
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -8.8f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        var bp = owner.GetModPlayer<BloodstoneAnathemaPlayer>();

        // Мгновенный срыв в ПКМ (360° Reap при >50% HP ИЛИ Кровавый Блинк при <=50% HP)!
        if (_phaseAge >= 2 && Projectile.owner == Main.myPlayer && Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface)
        {
            Vector2 rmbAim = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
            if (!bp.IsBlinkThresholdActive && bp.CanUseFullScreenReap)
            {
                bp.StartFullScreenReapCooldown();
                Projectile.NewProjectile(
                    Projectile.GetSource_FromThis(),
                    owner.MountedCenter,
                    rmbAim,
                    ModContent.ProjectileType<BloodstoneFullScreenReapHoldout>(),
                    Projectile.damage,
                    Projectile.knockBack * 1.15f,
                    Projectile.owner,
                    ai0: ItemType
                );
                Projectile.Kill();
                return;
            }
            else if (bp.IsBlinkThresholdActive && ModContent.GetModItem(ItemType) is BloodstoneAnathema scythe && scythe.Profile.Charges is { } charges)
            {
                var cp = owner.GetModPlayer<ItemChargePlayer>();
                if (cp.CanUse(owner.HeldItem, charges) && cp.TryConsume(owner.HeldItem, charges))
                {
                    Projectile.NewProjectile(
                        Projectile.GetSource_FromThis(),
                        owner.MountedCenter,
                        rmbAim,
                        ModContent.ProjectileType<BloodstoneVortexBlinkHoldout>(),
                        Projectile.damage,
                        Projectile.knockBack * 1.2f,
                        Projectile.owner,
                        ai0: ItemType
                    );
                    Projectile.Kill();
                    return;
                }
            }
        }

        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // =====================================================================
        // ФАЗА 0: ЗАРЯД КОСЫ 0.40 СЕК (24 тика)
        // =====================================================================
        if (_phase == Phase.Charge)
        {
            if (_phaseAge == 0 && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.35f, Volume = 0.78f }, owner.MountedCenter);

            _phaseAge++;
            if (Projectile.owner == Main.myPlayer)
            {
                _aimDir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
                _aimAngle = _aimDir.ToRotation();
                _facing = _aimDir.X >= 0f ? 1 : -1;
            }
            owner.ChangeDir(_facing);

            float c01 = MathHelper.Clamp(_phaseAge / (float)ChargeTicks, 0f, 1f);
            float fwd = _facing > 0 ? 0f : MathHelper.Pi;
            float crouchBlade = fwd + MathHelper.Lerp(1.65f, 2.25f, c01) * _facing;
            float armRot = crouchBlade - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * _facing);

            Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
            bool flip = _facing > 0;
            _lastHandWorld = hand;
            _lastDrawRot = crouchBlade + (flip ? -0.8818f : 0.8818f);
            _lastFlip = flip;
            _lastScale = 0.64f + c01 * 0.06f;
            bp.ReportActivePose(_lastHandWorld, _lastDrawRot, _lastFlip, scale: _lastScale, glow: 2.10f + c01 * 1.35f);
            Projectile.Center = owner.MountedCenter;

            if (!Main.dedServ && _phaseAge % 2 == 0)
            {
                Vector2 off = Main.rand.NextVector2CircularEdge(92f, 92f);
                ParticleSystem.Spawn(
                    _phaseAge % 4 == 0 ? EffectDrawing.BloodstoneMawShardParticle : EffectDrawing.BloodstoneArterialOrbParticle,
                    hand + off, -off * 0.14f, scaleMult: Main.rand.NextFloat(0.70f, 1.25f), lifetimeOverride: 13
                );
            }

            if (_phaseAge >= ChargeTicks)
            {
                _phase = Phase.RisingLeap;
                _phaseAge = 0;
                _stackedThisStrike = false;
                _swingDir = -_facing;
                _startAng = fwd + 2.10f * _facing;
                _sweptRad = 0f;
                Projectile.ResetLocalNPCHitImmunity();

                // Аккуратный контролируемый прыжок вперёд-вверх (не уносит игрока далеко в пули!)
                bp.KeepLeapContactImmune(RisingStrikeTicks + 4);
                owner.velocity = new Vector2(_facing * 5.2f, -8.5f);
                owner.fallStart = (int)(owner.position.Y / 16f);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.22f, Volume = 1.0f }, owner.MountedCenter);
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.15f, Volume = 0.86f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + new Vector2(_facing * 56f, 10f), 22, 12f, 46f, ArterialRed, SuperGold, 0.89f, 8, 17, 1.42f, coneAngle: -MathHelper.PiOver2 + _facing * 0.45f, coneSpread: 1.5f);
                    if (Projectile.owner == Main.myPlayer)
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, new Vector2(_facing * 0.35f, -1f), 6.2f, 11f, 10, 1400f));
                }
            }
            return;
        }

        // =====================================================================
        // ФАЗА 1: УДАР 1 — ПРЫЖОК СНИЗУ ВВЕРХ (~40% экрана) + РАЗБРЫЗГИВАНИЕ КРОВИ
        // =====================================================================
        if (_phase == Phase.RisingLeap)
        {
            _phaseAge++;
            bp.KeepLeapContactImmune(6);
            owner.ChangeDir(_facing);

            float t = MathHelper.Clamp(_phaseAge / (float)RisingStrikeTicks, 0f, 1f);
            _sweptRad = 4.25f * EaseOutExpo(t);
            _bladeAng = _startAng + _swingDir * _sweptRad;

            // Разбрасываем кровь строго по направлению взмаха косы!
            if (_phaseAge <= 11)
                BloodstoneBloodSprayHelper.EmitDirectionalSpray(GetSlashPivot(owner), FortyPercentScreenReachPx, _bladeAng, _swingDir, 4);

            float armRot = _bladeAng - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.14f * _facing);
            Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
            bool flip = _swingDir < 0;
            _lastHandWorld = hand;
            _lastDrawRot = _bladeAng + (flip ? -0.8818f : 0.8818f);
            _lastFlip = flip;
            _lastScale = 0.70f;
            bp.ReportActivePose(_lastHandWorld, _lastDrawRot, _lastFlip, scale: _lastScale, glow: 2.95f);
            Projectile.Center = owner.MountedCenter;

            if (_phaseAge >= RisingStrikeTicks)
            {
                if (!Main.dedServ)
                {
                    BloodstoneSlashAfterglowSystem.EmitSlash(
                        GetSlashPivot(owner), FortyPercentScreenReachPx, _bladeAng, _swingDir,
                        4.10f, 0f, 0.94f, opacity: 0.78f, detailScale: 1.35f, maxAge: 14
                    );
                }

                _phase = Phase.DownwardPush;
                _phaseAge = 0;
                _stackedThisStrike = false;
                if (Projectile.owner == Main.myPlayer)
                    _facing = Main.MouseWorld.X >= owner.MountedCenter.X ? 1 : -1;

                float fwd = _facing > 0 ? 0f : MathHelper.Pi;
                _swingDir = _facing;
                _startAng = fwd - 2.15f * _facing;
                _sweptRad = 0f;
                Projectile.ResetLocalNPCHitImmunity();

                // Мягкий контролируемый боевой толчок вперёд (в ~3.5x слабее прежнего!)
                bp.KeepLeapContactImmune(FallingStrikeTicks + 2);
                MeleeMotionHelper.SafeStepMove(owner, new Vector2(_facing * 18f, 2f), fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
                owner.velocity = new Vector2(_facing * 6.0f, 1.8f);
                owner.fallStart = (int)(owner.position.Y / 16f);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.36f, Volume = 1.0f }, owner.MountedCenter);
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.30f, Volume = 0.68f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + new Vector2(_facing * 80f, 0f), 26, 13f, 50f, ArterialRed, SuperGold, 0.89f, 8, 18, 1.48f, coneAngle: _facing > 0 ? 0f : MathHelper.Pi, coneSpread: 1.4f);
                    if (Projectile.owner == Main.myPlayer)
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, new Vector2(_facing, 0.45f), 7.4f, 11f, 11, 1500f));
                }
            }
            return;
        }

        // =====================================================================
        // ФАЗА 2: УДАР 2 — СВЕРХУ ВНИЗ + МЯГКИЙ ТОЛЧОК + РАЗБРЫЗГИВАНИЕ КРОВИ
        // =====================================================================
        _phaseAge++;
        owner.ChangeDir(_facing);

        float dt = MathHelper.Clamp(_phaseAge / (float)FallingStrikeTicks, 0f, 1f);
        _sweptRad = 4.30f * EaseOutExpo(dt);
        _bladeAng = _startAng + _swingDir * _sweptRad;

        if (_phaseAge <= 11)
            BloodstoneBloodSprayHelper.EmitDirectionalSpray(GetSlashPivot(owner), FortyPercentScreenReachPx, _bladeAng, _swingDir, 4);

        float armRotD = _bladeAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRotD);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRotD - 0.14f * _facing);
        Vector2 handD = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRotD);
        bool flipD = _swingDir < 0;
        bp.ReportActivePose(handD, _bladeAng + (flipD ? -0.8818f : 0.8818f), flipD, scale: 0.72f, glow: 3.10f);
        Projectile.Center = owner.MountedCenter;

        if (_phaseAge >= FallingStrikeTicks)
        {
            if (!Main.dedServ)
            {
                BloodstoneSlashAfterglowSystem.EmitSlash(
                    GetSlashPivot(owner), FortyPercentScreenReachPx, _bladeAng, _swingDir,
                    4.15f, 0f, 0.94f, opacity: 0.82f, detailScale: 1.35f, maxAge: 16
                );
            }
            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        float time = Main.GlobalTimeWrappedHourly;

        if (_phase == Phase.Charge)
        {
            float c01 = MathHelper.Clamp(_phaseAge / (float)ChargeTicks, 0f, 1f);
            float surge = MathF.Pow(c01, 0.78f);
            Vector2 cPos = owner.MountedCenter + new Vector2(-_facing * 18f, 12f);

            // 1. Стягивающаяся оккультная кровавая пентаграмма замаха
            EffectDrawing.DrawBloodstonePentagram(
                Main.spriteBatch, cPos, MathHelper.Lerp(155f, 56f, c01),
                burn01: 0f, rotation: time * 2.8f * _facing, opacity: 0.42f + 0.48f * c01, seed: Projectile.identity * 3.7f
            );

            // 2. МОЩНЫЕ ОБЪЁМНЫЕ ЛУЧИ В СТИЛЕ s_rays ПРЯМО ИЗ _Glow.png МАСКИ КОСЫ (пентаграмма, руны, зубастое лезвие)!
            Texture2D glowTex = EffectDrawing.Texture(BloodstoneAnathema.GlowAssetPath).Value;
            Vector2 gripOrig = new(66f, _lastFlip ? (glowTex.Height - 179f) : 179f);
            SpriteEffects sfx = _lastFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            EffectDrawing.DrawWeaponGlowRays(
                Main.spriteBatch,
                glowTex: glowTex,
                handWorldPos: _lastHandWorld,
                drawRotation: _lastDrawRot,
                gripOrigin: gripOrig,
                weaponScale: _lastScale,
                spriteEffects: sfx,
                rayOriginNormalized: new Vector2(0.566f, 0.339f), // Точно центр алой пентаграммы в гарде!
                charge01: surge,
                outerColor: new Color(108, 6, 14),
                innerColor: ArterialRed,
                coreColor: SuperGold,
                padScale: 2.55f,
                rayLength: 0.66f,
                rayDensity: 14f,
                intensity: 1.48f
            );
            return false;
        }

        int dur = _phase == Phase.RisingLeap ? RisingStrikeTicks : FallingStrikeTicks;
        float t = MathHelper.Clamp(_phaseAge / (float)dur, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float sweptVis = Math.Clamp((_sweptRad - 0.16f) / 0.50f, 0f, 1f);
        if (sweptVis <= 0.02f)
            return false;

        Vector2 pivot = GetSlashPivot(owner);
        float dynArc = Math.Clamp(_sweptRad * 0.94f, 0.35f, 4.25f);

        // Короткий остаточный импульс лучей s_rays от _Glow.png в самом начале 1-го удара после заряда!
        if (_phase == Phase.RisingLeap && _phaseAge <= 5)
        {
            float releaseFade = 1f - (_phaseAge / 5.5f);
            Texture2D glowTex = EffectDrawing.Texture(BloodstoneAnathema.GlowAssetPath).Value;
            Vector2 gripOrig = new(66f, _lastFlip ? (glowTex.Height - 179f) : 179f);
            SpriteEffects sfx = _lastFlip ? SpriteEffects.FlipVertically : SpriteEffects.None;
            EffectDrawing.DrawWeaponGlowRays(
                Main.spriteBatch, glowTex, _lastHandWorld, _lastDrawRot, gripOrig, _lastScale, sfx,
                new Vector2(0.566f, 0.339f), releaseFade,
                new Color(108, 6, 14), ArterialRed, SuperGold,
                padScale: 2.55f, rayLength: 0.66f, rayDensity: 14f, intensity: 1.45f
            );
        }

        // Кровавый шлейф (+15% менее прозрачный) + деликатный алый трейл по кромке!
        EffectDrawing.DrawBloodstoneScytheSlash(
            Main.spriteBatch, pivot, FortyPercentScreenReachPx, _bladeAng, _swingDir,
            dynArc, 0f, 0.94f, env * sweptVis * 0.96f, Projectile.identity * 4.7f + (int)_phase * 9.3f, detailScale: 1.30f
        );

        Vector2 tip = pivot + _bladeAng.ToRotationVector2() * (FortyPercentScreenReachPx * 0.94f);
        EffectDrawing.DrawSharpCrossFlare(
            tip - Main.screenPosition, _bladeAng, 0.18f, 240f * env * sweptVis, 14f,
            VoidDark, ArterialRed, new Color(236, 72, 78), 0.78f * env * sweptVis, 0.58f
        );

        return false;
    }
}

/// <summary>
/// ПКМ Bloodstone Anathema при HP > 50% (КД 6 сек):
/// Коса буквально бьёт на 360° НА ВЕСЬ ЭКРАН (радиус 1080px!), разбрасывая кровь по кругу:
/// - За каждого уникального задетого врага добавляет +10% крит-урона к следующему Супер-Криту (+35%, если это босс!);
/// - Деления червей строго НЕ считаются повторно (дедупликация по target.realLife)!
/// </summary>
public sealed class BloodstoneFullScreenReapHoldout : ModProjectile
{
    public override string Texture => BloodstoneAnathema.AssetPath;

    private const int TotalTicks = 22;
    private const float FullScreenRadiusPx = 1080f;

    private static readonly Color VoidDark = new(10, 1, 4);
    private static readonly Color ArterialRed = new(214, 18, 30);
    private static readonly Color SuperGold = new(255, 206, 148);

    private readonly HashSet<int> _countedRoots = new();

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private int _facing = 1;
    private int _swingDir = 1;
    private float _startAng;
    private float _bladeAng;
    private float _sweptRad;
    private int _reapedUniqueCount;
    private float _bonusAddedThisSweep;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 2500;

    public override void SetDefaults()
    {
        Projectile.width = 64;
        Projectile.height = 64;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = TotalTicks + 4;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= 2 && _age <= TotalTicks - 3) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 near = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, owner.MountedCenter) <= FullScreenRadiusPx * FullScreenRadiusPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 1.65f;
        modifiers.ArmorPenetration += 44;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active && !target.CountsAsACritter)
        {
            // Строгая дедупликация сегментов червей: все звенья червя разделяют единый rootId = realLife!
            int rootId = target.realLife >= 0 ? target.realLife : target.whoAmI;
            if (_countedRoots.Add(rootId))
            {
                NPC rootNpc = (target.realLife >= 0 && target.realLife < Main.maxNPCs) ? Main.npc[target.realLife] : target;
                bool isBoss = target.boss
                    || rootNpc.boss
                    || NPCID.Sets.ShouldBeCountedAsBoss[target.type]
                    || NPCID.Sets.ShouldBeCountedAsBoss[rootNpc.type];

                float bonus = isBoss ? 0.35f : 0.10f; // +35% за босса, +10% за каждого обычного врага!
                owner.GetModPlayer<BloodstoneAnathemaPlayer>().AddNextSuperCritDamageBonus(bonus);
                _reapedUniqueCount++;
                _bonusAddedThisSweep += bonus;
            }
        }

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
            ParticleSystem.SpawnBurst(EffectDrawing.BloodstoneSplatterDropParticle, target.Center, 6, 4.5f, 15f, 0.78f, 1.35f);
    }

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (!Main.dedServ && owner.active)
        {
            BloodstoneSlashAfterglowSystem.EmitSlash(
                owner.MountedCenter, FullScreenRadiusPx, _bladeAng, _swingDir,
                5.90f, 0f, 0.96f, opacity: 0.75f, detailScale: 1.65f, maxAge: 18
            );

            if (Projectile.owner == Main.myPlayer && _reapedUniqueCount > 0)
            {
                int pct = (int)MathF.Round(_bonusAddedThisSweep * 100f);
                CombatText.NewText(owner.Hitbox, SuperGold, $"REAP 360° (×{_reapedUniqueCount}) -> +{pct}% SUPER CRIT DMG!", dramatic: true);
            }
        }
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -8.2f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        var bp = owner.GetModPlayer<BloodstoneAnathemaPlayer>();

        if (_age == 0)
        {
            Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _facing = aim.X >= 0f ? 1 : -1;
            _swingDir = _facing;
            _startAng = aim.ToRotation() - _swingDir * (MathHelper.TwoPi * 0.98f - 0.20f);
            bp.KeepLeapContactImmune(14);

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.38f, Volume = 1.0f }, owner.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = -0.20f, Volume = 0.90f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 36, 14f, 58f, ArterialRed, SuperGold, 0.89f, 9, 20, 1.58f);
                if (Projectile.owner == Main.myPlayer)
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, Vector2.UnitY, 8.2f, 12f, 13, 1800f));
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, TotalTicks - _age + 1);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float t = MathHelper.Clamp(_age / (float)TotalTicks, 0f, 1f);
        _sweptRad = (MathHelper.TwoPi * 1.02f) * EaseOutExpo(t);
        _bladeAng = _startAng + _swingDir * _sweptRad;

        // Щедро разбрасываем капли и сгустки крови по ходу 360°-разреза!
        if (_age <= TotalTicks - 4)
            BloodstoneBloodSprayHelper.EmitDirectionalSpray(owner.MountedCenter, FullScreenRadiusPx, _bladeAng, _swingDir, 6);

        float armRot = _bladeAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armRot - 0.16f * _facing);
        Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
        bool flip = _swingDir < 0;
        bp.ReportActivePose(hand, _bladeAng + (flip ? -0.8818f : 0.8818f), flip, scale: 0.72f, glow: 3.15f);
        Projectile.Center = owner.MountedCenter;

        if (_age >= TotalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Vector2 center = owner.MountedCenter;
        float t = MathHelper.Clamp(_age / (float)TotalTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float sweptVis = Math.Clamp((_sweptRad - 0.18f) / 0.50f, 0f, 1f);
        if (sweptVis <= 0.02f)
            return false;

        float dynArc = Math.Clamp(_sweptRad * 0.94f, 0.40f, 5.95f);

        // Полноэкранный воздушный 360°-шлейф BloodstoneScytheSlash.fx (1080px!) + тонкая пентаграмма в центре!
        EffectDrawing.DrawBloodstoneScytheSlash(
            Main.spriteBatch, center, FullScreenRadiusPx, _bladeAng, _swingDir,
            dynArc, 0f, 0.96f, env * sweptVis * 0.94f, Projectile.identity * 5.1f, detailScale: 1.65f
        );
        EffectDrawing.DrawBloodstonePentagram(
            Main.spriteBatch, center, MathHelper.Lerp(160f, 420f, t),
            burn01: t * 0.75f, rotation: _bladeAng * 0.25f, opacity: 0.48f * env, seed: Projectile.identity * 8.3f
        );

        Vector2 tip = center + _bladeAng.ToRotationVector2() * (FullScreenRadiusPx * 0.94f);
        EffectDrawing.DrawSharpCrossFlare(
            tip - Main.screenPosition, _bladeAng, 0.18f, 280f * env * sweptVis, 15f,
            VoidDark, ArterialRed, new Color(236, 72, 78), 0.78f * env * sweptVis, 0.60f
        );

        return false;
    }
}

/// <summary>
/// ПКМ Bloodstone Anathema при HP <= 50% (2 заряда • 5с КД между блинками • 20с откат заряда):
/// Всасывающий кровавый портал-завихрение -> выплёвывающий обратный портал у курсора -> пентаграмма + 5 кос с homing!
/// </summary>
public sealed class BloodstoneVortexBlinkHoldout : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private const int SuctionTicks = 11;
    private const int SpitOutTicks = 14;
    private const float MaxBlinkRangePx = 920f;

    private static readonly Color VoidDark = new(10, 1, 4);
    private static readonly Color ArterialRed = new(214, 18, 30);
    private static readonly Color SuperGold = new(255, 198, 146);

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private bool _warped;
    private Vector2 _entryPortalWorld;
    private Vector2 _exitPortalWorld;
    private Vector2 _blinkDir = Vector2.UnitX;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1900;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = false;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.timeLeft = SuctionTicks + SpitOutTicks + 4;
    }

    public override bool ShouldUpdatePosition() => false;

    private static Vector2 FindSafeExitSpot(Player owner, Vector2 desiredCenter)
    {
        Vector2 delta = desiredCenter - owner.MountedCenter;
        float dist = delta.Length();
        if (dist > MaxBlinkRangePx)
            desiredCenter = owner.MountedCenter + (delta / dist) * MaxBlinkRangePx;

        int pw = owner.width;
        int ph = owner.height;
        Vector2 clampedTL = MeleeMotionHelper.ClampToWorld(desiredCenter - new Vector2(pw * 0.5f, ph * 0.5f), pw, ph);
        if (!Collision.SolidCollision(clampedTL, pw, ph))
            return clampedTL + new Vector2(pw * 0.5f, ph * 0.5f);

        for (float r = 24f; r <= 180f; r += 24f)
        {
            for (int i = 0; i < 16; i++)
            {
                float a = (i / 16f) * MathHelper.TwoPi;
                Vector2 candTL = MeleeMotionHelper.ClampToWorld(desiredCenter + a.ToRotationVector2() * r - new Vector2(pw * 0.5f, ph * 0.5f), pw, ph);
                if (!Collision.SolidCollision(candTL, pw, ph))
                    return candTL + new Vector2(pw * 0.5f, ph * 0.5f);
            }
        }

        Vector2 cur = owner.position;
        Vector2 stepDelta = desiredCenter - owner.MountedCenter;
        int steps = Math.Max(1, (int)MathF.Ceiling(stepDelta.Length() / 8f));
        Vector2 step = stepDelta / steps;
        for (int i = 0; i < steps; i++)
        {
            Vector2 res = Collision.TileCollision(cur, step, pw, ph, fallThrough: true, fall2: true, gravDir: (int)owner.gravDir);
            Vector2 next = MeleeMotionHelper.ClampToWorld(cur + res, pw, ph);
            if (MeleeMotionHelper.HasFullSolidTileOverlap(next, pw, ph))
                break;
            cur = next;
            if ((res - step).LengthSquared() > 0.25f)
                break;
        }
        return cur + new Vector2(pw * 0.5f, ph * 0.5f);
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var bp = owner.GetModPlayer<BloodstoneAnathemaPlayer>();
        bp.GrantVortexImmunity(10);

        if (_age == 0)
        {
            _entryPortalWorld = owner.MountedCenter;
            if (!Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item103 with { Pitch = -0.35f, Volume = 0.95f }, _entryPortalWorld);
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, SuctionTicks + SpitOutTicks - _age + 2);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (!_warped)
        {
            float s01 = MathHelper.Clamp(_age / (float)SuctionTicks, 0f, 1f);
            owner.velocity = (_entryPortalWorld - owner.MountedCenter) * 0.35f;
            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);
            bp.SetVortexVisibility(1f - MathF.Pow(s01, 1.35f), holdTicks: 4);
            Projectile.Center = _entryPortalWorld;

            if (!Main.dedServ)
            {
                for (int k = 0; k < 2; k++)
                {
                    Vector2 off = Main.rand.NextVector2CircularEdge(135f * (1f - 0.35f * s01), 135f * (1f - 0.35f * s01));
                    Vector2 inwardSpiral = (-off).RotatedBy(0.55f) * 0.14f;
                    ParticleSystem.Spawn(
                        k == 0 ? EffectDrawing.BloodstoneArterialOrbParticle : EffectDrawing.BloodstoneMawShardParticle,
                        _entryPortalWorld + off, inwardSpiral, scaleMult: Main.rand.NextFloat(0.75f, 1.35f), lifetimeOverride: 13
                    );
                }
            }

            if (_age >= SuctionTicks)
            {
                _warped = true;
                Vector2 desiredCursor = Projectile.owner == Main.myPlayer
                    ? Main.MouseWorld
                    : (_entryPortalWorld + Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction) * 420f);
                _exitPortalWorld = FindSafeExitSpot(owner, desiredCursor);
                _blinkDir = (_exitPortalWorld - _entryPortalWorld).SafeNormalize(new Vector2(owner.direction, 0f));

                Vector2 warpDelta = _exitPortalWorld - owner.MountedCenter;
                owner.position = MeleeMotionHelper.ClampToWorld(owner.position + warpDelta, owner.width, owner.height);
                owner.ChangeDir(_blinkDir.X >= 0f ? 1 : -1);
                owner.velocity = _blinkDir * 11.5f + new Vector2(0f, -2.2f);
                owner.fallStart = (int)(owner.position.Y / 16f);
                bp.GrantVortexImmunity(24);
                bp.SetVortexVisibility(0.15f, holdTicks: 4);

                Vector2 pentagramPos = _exitPortalWorld - _blinkDir * 24f;
                BloodstonePentagramAfterglowSystem.ImprintPentagram(pentagramPos, diameterPx: 235f, maxAge: 195);

                if (Projectile.owner == Main.myPlayer)
                {
                    int scytheType = ModContent.ProjectileType<BloodstoneHomingScythe>();
                    float baseAng = _blinkDir.ToRotation();
                    for (int k = 0; k < 5; k++)
                    {
                        float spread = MathHelper.Lerp(-1.18f, 1.18f, k / 4f);
                        Vector2 vel = (baseAng + spread).ToRotationVector2() * Main.rand.NextFloat(16f, 21f);
                        Projectile.NewProjectile(
                            Projectile.GetSource_FromThis(),
                            pentagramPos,
                            vel,
                            scytheType,
                            Projectile.damage,
                            4.5f,
                            Projectile.owner
                        );
                    }
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item104 with { Pitch = 0.15f, Volume = 0.96f }, _exitPortalWorld);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.18f, Volume = 0.94f }, _exitPortalWorld);
                    EffectDrawing.SpawnParallaxNeedleWave(_exitPortalWorld, 32, 12f, 50f, ArterialRed, SuperGold, 0.89f, 9, 19, 1.52f);
                    ParticleSystem.SpawnBurst(EffectDrawing.BloodstoneSplatterDropParticle, _exitPortalWorld, 20, 5f, 20f, 0.85f, 1.55f);
                    ParticleSystem.SpawnBurst(EffectDrawing.BloodstoneArterialOrbParticle, _exitPortalWorld, 16, 4.5f, 18f, 0.82f, 1.50f);
                    if (Projectile.owner == Main.myPlayer)
                        WeaponScreenEffectSystem.TriggerFisheye(owner, _exitPortalWorld, -0.30f, 0.78f, 0.14f, owner.HeldItem, 0.90f);
                }
            }
            return;
        }

        int spitAge = _age - SuctionTicks;
        float e01 = MathHelper.Clamp(spitAge / (float)SpitOutTicks, 0f, 1f);
        bp.SetVortexVisibility(Math.Clamp(e01 * 2.2f, 0.15f, 1f), holdTicks: 2);
        Projectile.Center = _exitPortalWorld;

        if (!Main.dedServ && spitAge <= 8)
        {
            Vector2 outVel = Main.rand.NextVector2CircularEdge(14f, 14f).RotatedBy(-0.45f);
            ParticleSystem.Spawn(EffectDrawing.BloodstoneSplatterDropParticle, _exitPortalWorld, outVel, Main.rand.NextFloat(0.75f, 1.35f), 14);
        }

        if (spitAge >= SpitOutTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        if (!_warped)
        {
            float s01 = MathHelper.Clamp(_age / (float)SuctionTicks, 0f, 1f);
            float open = s01 < 0.72f ? Math.Clamp(s01 / 0.35f, 0f, 1f) : Math.Clamp((1f - s01) / 0.28f, 0.15f, 1f);
            EffectDrawing.DrawBloodstoneVortexPortal(
                Main.spriteBatch, _entryPortalWorld,
                diameterPx: MathHelper.Lerp(170f, 275f, MathF.Sin(s01 * MathHelper.Pi)),
                open01: open,
                flowDir: +1.0f,
                opacity: 0.96f,
                seed: Projectile.identity * 4.3f
            );
            return false;
        }

        int spitAge = _age - SuctionTicks;
        float e01 = MathHelper.Clamp(spitAge / (float)SpitOutTicks, 0f, 1f);
        float fade = 1f - e01 * e01;

        if (spitAge <= 6)
        {
            float close01 = 1f - spitAge / 6f;
            EffectDrawing.DrawBloodstoneVortexPortal(
                Main.spriteBatch, _entryPortalWorld, 165f * close01, close01, +1.0f, 0.75f * close01, Projectile.identity * 4.3f
            );
        }

        EffectDrawing.DrawBloodstoneVortexPortal(
            Main.spriteBatch, _exitPortalWorld,
            diameterPx: MathHelper.Lerp(155f, 310f, MathF.Pow(e01, 0.55f)),
            open01: Math.Clamp((1f - e01) * 1.35f, 0f, 1f),
            flowDir: -1.0f,
            opacity: 0.98f * fade,
            seed: Projectile.identity * 9.1f
        );

        EffectDrawing.DrawSharpCrossFlare(
            _exitPortalWorld - Main.screenPosition, _blinkDir.ToRotation(), e01,
            300f, 20f, VoidDark, ArterialRed, SuperGold, 0.84f * fade, 0.65f
        );

        return false;
    }
}
