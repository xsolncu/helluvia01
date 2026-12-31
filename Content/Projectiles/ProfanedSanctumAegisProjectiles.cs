#nullable enable
using System;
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

/// <summary>
/// ЛКМ Profaned Sanctum Aegis — 6-шаговое комбо мечом + направленный сокрушительный удар щитом на 4-м шаге!
/// </summary>
public sealed class ProfanedSwordComboHoldout : ModProjectile
{
    public override string Texture => ProfanedSanctumAegis.AssetPath;

    private static readonly Color BasaltChar = new(26, 12, 8);
    private static readonly Color AmberFlame = new(246, 134, 24);
    private static readonly Color SanctumGold = new(255, 202, 64);
    private static readonly Color HolyCore = new(255, 248, 214);

    private int ComboStep => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(9, (int)Projectile.ai[2]);

    private bool IsThrustStep => ComboStep == 2;
    private bool IsShieldBashStep => ComboStep == 3;
    private bool Is360Finale => ComboStep == 5;

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _bladeAng;
    private float _sweptRad;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.44f;
    private bool _bashTriggered;
    private int _bashWaveAge;
    private Vector2 _bashImpactWorld;

    private float ReachPx => ComboStep switch
    {
        0 => 325f,
        1 => 345f,
        2 => 525f, // Колющий удар конусом чуть дальше прежнего луча!
        3 => 485f, // Направленный широкий удар щитом!
        4 => 365f,
        _ => 455f
    };

    private Vector2 GetPivot(Player owner) =>
        owner.MountedCenter + _aimDir * (Is360Finale ? 24f : (ReachPx * 0.14f));

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1450;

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
        Projectile.timeLeft = 28;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        if (IsShieldBashStep)
            return (_bashTriggered && _bashWaveAge >= 0 && _bashWaveAge <= 9) ? null : false;
        float t = _age / (float)DurationTicks;
        return (t >= 0.10f && t <= 0.88f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (IsShieldBashStep)
        {
            if (!_bashTriggered)
                return false;
            Vector2 nearB = Vector2.Clamp(_bashImpactWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            Vector2 toT = nearB - _bashImpactWorld;
            float dist = toT.Length();
            if (dist > ReachPx)
                return false;
            // Большая фронтальная область поражения перед щитом (и вплотную вокруг героя)!
            if (dist <= 135f)
                return true;
            return MathF.Abs(MathHelper.WrapAngle(toT.ToRotation() - _aimAngle)) <= 0.78f;
        }

        if (IsThrustStep)
        {
            // Широкий конус по всей ширине (halfAngle = 0.44 рад) + прилегающая зона вокруг клинка!
            Vector2 orig = owner.MountedCenter - _aimDir * 12f;
            Vector2 nearT = Vector2.Clamp(orig, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            Vector2 toT = nearT - orig;
            float dist = toT.Length();
            if (dist > ReachPx + 12f)
                return false;
            if (dist <= 105f)
                return true;
            return MathF.Abs(MathHelper.WrapAngle(toT.ToRotation() - _aimAngle)) <= 0.46f;
        }

        Vector2 pivot = GetPivot(owner);
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;
        if (Is360Finale)
            return d.LengthSquared() <= ReachPx * ReachPx;

        Vector2 local = d.RotatedBy(-_planeRot);
        float ry = ReachPx * MathF.Max(0.46f, _scaleY + 0.14f);
        return (local.X * local.X) / (ReachPx * ReachPx) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 => 1.05f,
            1 => 1.12f,
            2 => 1.25f,
            3 => 1.95f,
            4 => 1.18f,
            _ => 1.80f
        };
        modifiers.ArmorPenetration += IsShieldBashStep ? 42 : 30;
        if (IsShieldBashStep)
        {
            modifiers.Knockback *= 2.2f;
            modifiers.SetCrit();
        }
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active && target.type != NPCID.TargetDummy)
            owner.GetModPlayer<ProfanedSanctumAegisPlayer>().NotifyCombatActivity();

        PrimordialFlameSystem.ApplyPrimordialFlame(
            target, owner, stacks: IsShieldBashStep || Is360Finale ? 3 : 1, durationTicks: 6 * 60, weaponPotency: 1.55f, sourceClass: DamageClass.Melee
        );

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, IsShieldBashStep ? 16 : 10, 10f, 34f, SanctumGold, HolyCore, 0.89f, 7, 14, 1.22f);
            ParticleSystem.SpawnBurst(EffectDrawing.ProfanedEmberShardParticle, target.Center, 5, 4f, 13f, 0.75f, 1.28f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 3 || IsThrustStep || IsShieldBashStep)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        ProfanedAegisAfterglowSystem.EmitSlash(
            GetPivot(owner), ReachPx, _bladeAng, _swingDir,
            Math.Clamp(_sweptRad * 0.92f, 0.55f, Is360Finale ? 5.65f : 3.35f),
            _planeRot, _scaleY, opacity: 0.72f, surge: Is360Finale ? 1.0f : 0.82f, maxAge: 14
        );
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

        var pp = owner.GetModPlayer<ProfanedSanctumAegisPlayer>();

        if (_age >= 2 && Projectile.owner == Main.myPlayer && Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface && pp.CanBlockNow)
        {
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                owner.MountedCenter,
                (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction),
                ModContent.ProjectileType<ProfanedAegisBlockHoldout>(),
                Projectile.damage,
                Projectile.knockBack,
                Projectile.owner,
                ai0: ItemType
            );
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            switch (ComboStep)
            {
                case 0:
                    _swingDir = _facing; _planeRot = _aimAngle + 0.52f * _facing; _scaleY = 0.50f;
                    _startAng = _aimAngle - 1.75f * _facing;
                    break;
                case 1:
                    _swingDir = -_facing; _planeRot = _aimAngle - 0.50f * _facing; _scaleY = 0.50f;
                    _startAng = _aimAngle + 1.75f * _facing;
                    break;
                case 2:
                    _swingDir = _facing; _planeRot = _aimAngle; _scaleY = 0.42f;
                    _startAng = _aimAngle;
                    break;
                case 3:
                    _swingDir = _facing; _planeRot = _aimAngle; _scaleY = 0.90f;
                    _startAng = _aimAngle;
                    pp.KeepContactImmune(DurationTicks);
                    break;
                case 4:
                    _swingDir = -_facing; _planeRot = _aimAngle + 0.14f * _facing; _scaleY = 0.38f;
                    _startAng = _aimAngle + 1.82f * _facing;
                    break;
                default:
                    _swingDir = _facing; _planeRot = _aimAngle + 0.14f * _facing; _scaleY = 0.44f;
                    _startAng = _aimAngle - _swingDir * (MathHelper.TwoPi * 0.96f - 0.25f);
                    break;
            }

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => 0.08f, 1 => 0.16f, 2 => 0.26f, 3 => -0.32f, 4 => 0.20f, _ => -0.36f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.92f }, owner.MountedCenter);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // 4-й удар: Направленный сокрушительный удар щитом!
        if (IsShieldBashStep)
        {
            if (_bashTriggered)
                _bashWaveAge++;

            int impactTick = Math.Max(4, DurationTicks / 3);
            if (!_bashTriggered && _age >= impactTick)
            {
                _bashTriggered = true;
                _bashWaveAge = 0;
                MeleeMotionHelper.SafeStepMove(owner, _aimDir * 28f, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
                owner.velocity = Vector2.Lerp(owner.velocity, _aimDir * 4.5f, 0.35f);
                _bashImpactWorld = owner.MountedCenter + _aimDir * 24f;

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.22f, Volume = 0.90f }, _bashImpactWorld);
                    SoundEngine.PlaySound(SoundID.NPCHit4 with { Pitch = -0.15f, Volume = 1.0f }, _bashImpactWorld);
                    EffectDrawing.SpawnParallaxNeedleWave(_bashImpactWorld + _aimDir * 18f, 28, 12f, 52f, SanctumGold, HolyCore, 0.89f, 8, 18, 1.48f, coneAngle: _aimAngle, coneSpread: 1.25f);
                    ParticleSystem.SpawnBurst(EffectDrawing.ProfanedEmberShardParticle, _bashImpactWorld + _aimDir * 28f, 18, 6f, 22f, 0.80f, 1.48f);
                    if (Projectile.owner == Main.myPlayer)
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(_bashImpactWorld, _aimDir, 7.2f, 11f, 11, 1300f));
                }
            }

            float pushCurve = t < 0.34f ? (t / 0.34f) * 0.25f : (0.25f + 0.75f * EaseOutExpo((t - 0.34f) / 0.66f));
            Vector2 shieldPos = owner.MountedCenter + _aimDir * MathHelper.Lerp(12f, 35f, pushCurve) + new Vector2(0f, 6f);
            pp.ReportShieldPose(shieldPos, _aimAngle * 0.20f, scale: MathHelper.Lerp(0.19f, 0.24f, pushCurve), glow: 2.95f);

            float swordBackAng = (_facing > 0 ? MathHelper.Pi - 0.65f : 0.65f);
            float fArmB = swordBackAng - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, fArmB);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, _aimAngle - MathHelper.PiOver2);
            bool flipB = _facing < 0;
            pp.ReportSwordPose(owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, fArmB), swordBackAng + (flipB ? -0.7888f : 0.7888f), flipB, 0.35f, 1.65f);
            Projectile.Center = owner.MountedCenter;
            return;
        }

        if (IsThrustStep)
        {
            if (_age == 2 && !Main.dedServ)
            {
                EffectDrawing.SpawnParallaxNeedleWave(
                    owner.MountedCenter + _aimDir * 44f, 24, 14f, 52f, SanctumGold, HolyCore,
                    0.89f, 8, 17, 1.42f, coneAngle: _aimAngle, coneSpread: 0.90f
                );
            }

            float punch = t < 0.42f ? EaseOutExpo(t / 0.42f) : (1f - (t - 0.42f) / 0.58f);
            float armRot = _aimAngle - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (0.40f) * _facing);
            Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot) + _aimDir * MathHelper.Lerp(-6f, 24f, punch);
            bool flipT = _facing < 0;
            pp.ReportSwordPose(hand, _aimAngle + (flipT ? -0.7888f : 0.7888f), flipT, 0.38f, 2.55f);
            pp.ReportShieldPose(owner.MountedCenter + new Vector2(-_facing * 11f, 8f), -_facing * 0.12f, 0.17f, 1.45f);
            Projectile.Center = owner.MountedCenter;
            return;
        }

        float span = Is360Finale ? MathHelper.TwoPi * 0.96f : 3.55f;
        _sweptRad = span * EaseOutExpo(t);
        _bladeAng = _startAng + _swingDir * _sweptRad;

        float visAng = MathF.Atan2(MathF.Sin(_bladeAng - _planeRot) * _scaleY, MathF.Cos(_bladeAng - _planeRot)) + _planeRot;
        float fArm = visAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, fArm);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, (0.32f) * _facing);

        Vector2 fHand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, fArm);
        bool flip = _swingDir < 0;
        pp.ReportSwordPose(fHand, visAng + (flip ? -0.7888f : 0.7888f), flip, Is360Finale ? 0.41f : 0.37f, Is360Finale ? 2.75f : 2.15f);
        pp.ReportShieldPose(owner.MountedCenter + new Vector2(_facing * 15f, 9f), _facing * 0.08f, 0.17f, Is360Finale ? 2.20f : 1.50f);
        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float time = Main.GlobalTimeWrappedHourly;

        // 1. ПЕРЕРАБОТАННЫЙ ВИЗУАЛ 4-ГО УДАРА (SHIELD BASH): направленная ударная волна-конус + два 3D-кольца разгона!
        //    (БЕЗ гигантского жёлтого сотового шара и слепящего солнца!)
        if (IsShieldBashStep)
        {
            if (!_bashTriggered)
            {
                // Короткая фокусировка изогнутой дуги перед самым ударом щитом
                EffectDrawing.DrawProfanedAegisBarrier(
                    Main.spriteBatch, owner.MountedCenter + _aimDir * 16f, 78f, 94f,
                    _aimAngle, 0.75f, 1f, 1f, 0.55f, 0f, Vector2.Zero
                );
                return false;
            }

            float bp = MathHelper.Clamp(_bashWaveAge / (float)Math.Max(1, DurationTicks - DurationTicks / 3), 0f, 1f);
            float bf = 1f - bp * bp;

            // Широкий направленный ударный конус святого пламени вперёд от щита (485px!)
            EffectDrawing.DrawCelestialArsenalCone(
                Main.spriteBatch, PantheonWeaponForm.SolarGreatsword, _bashImpactWorld, _aimAngle,
                ReachPx, 0.58f, bp, 0.96f * bf, Projectile.identity * 6.3f
            );

            // Два наклонных 3D-кольца ударной волны, летящих вперёд по оси удара щита!
            for (int rIdx = 0; rIdx < 2; rIdx++)
            {
                float rp = Math.Clamp(bp * 1.15f - rIdx * 0.16f, 0f, 1f);
                if (rp <= 0.01f) continue;
                float rf = 1f - rp * rp;
                Vector2 ringPos = _bashImpactWorld + _aimDir * MathHelper.Lerp(26f, ReachPx * (0.78f - rIdx * 0.22f), rp);
                EffectDrawing.Draw3DGyroscopeQuad(
                    Main.spriteBatch, EffectDrawing.SoftShockwaveRing, ringPos,
                    radiusPx: MathHelper.Lerp(38f, 185f - rIdx * 36f, rp),
                    spinZ: time * 5.2f * (rIdx == 0 ? 1 : -1),
                    pitchX: 0f, yawY: 1.16f, rollAfterZ: _aimAngle,
                    tint: (rIdx == 0 ? SanctumGold : HolyCore) * (0.88f * rf), additive: true
                );
            }

            // Изогнутая фронтальная дуга щитового импульса + чёткая искра на острие щита
            EffectDrawing.DrawProfanedAegisBarrier(
                Main.spriteBatch, _bashImpactWorld + _aimDir * MathHelper.Lerp(14f, 145f, bp),
                MathHelper.Lerp(88f, 195f, bp), MathHelper.Lerp(108f, 245f, bp),
                _aimAngle, 0.85f * bf, 1f, 1f, 0.90f, bp, Vector2.Zero
            );
            EffectDrawing.DrawSharpCrossFlare(
                (_bashImpactWorld + _aimDir * 24f) - Main.screenPosition, _aimAngle, bp,
                285f, 16f, BasaltChar, SanctumGold, HolyCore, 0.90f * bf, 0.56f
            );
            return false;
        }

        if (IsThrustStep)
        {
            // ШИРОКИЙ ПРОНЗАЮЩИЙ КОНУС ПО ВСЕЙ ШИРИНЕ (525px, halfAngle = 0.44 рад) + 7 веерных золотых лучей пробития!
            Vector2 orig = owner.MountedCenter + _aimDir * 10f;
            float coneOp = MathF.Max(0.22f, env);

            // 1. Внешний широкий святой конус на всю ширину удара
            EffectDrawing.DrawCelestialArsenalCone(
                Main.spriteBatch, PantheonWeaponForm.SolarGreatsword, orig, _aimAngle,
                ReachPx, 0.44f, t, 0.92f * coneOp, Projectile.identity * 4.7f
            );
            // 2. Внутренний плотный золотой сердечник-конус чуть длиннее
            EffectDrawing.DrawCelestialArsenalCone(
                Main.spriteBatch, PantheonWeaponForm.SolarGreatsword, orig + _aimDir * 16f, _aimAngle,
                ReachPx * 1.04f, 0.20f, t, 0.86f * coneOp, Projectile.identity * 9.1f
            );

            // 3. 7 веерных пронзающих полос света, заполняющих всю ширину конуса от клинка до кромки!
            Texture2D diamond = EffectDrawing.SoftSharpDiamond;
            Vector2 dOrig = diamond.Size() * 0.5f;
            float streakExpand = 1f - MathF.Pow(1f - Math.Min(1f, t * 2.1f), 2.5f);
            float streakFade = 1f - t * t;
            for (int k = 0; k < 7; k++)
            {
                float frac = (k / 6f) * 2f - 1f; // -1 .. +1
                float sAng = _aimAngle + frac * 0.40f;
                Vector2 sDir = sAng.ToRotationVector2();
                float edgeFactor = 1f - MathF.Abs(frac) * 0.14f;
                float sLen = ReachPx * edgeFactor * MathHelper.Lerp(0.45f, 1.00f, streakExpand);
                Vector2 midPos = orig + sDir * (sLen * 0.52f) - Main.screenPosition;
                float thick = (k == 3 ? 13f : (k % 2 == 0 ? 8.5f : 6.5f)) * streakFade;

                Main.spriteBatch.Draw(diamond, midPos, null, EffectDrawing.Emission(SanctumGold, 0.72f * streakFade),
                    sAng, dOrig, new Vector2(sLen / diamond.Width, thick / diamond.Height), SpriteEffects.None, 0f);
                Main.spriteBatch.Draw(diamond, midPos, null, EffectDrawing.Emission(HolyCore, 0.82f * streakFade),
                    sAng, dOrig, new Vector2((sLen * 0.82f) / diamond.Width, (thick * 0.38f) / diamond.Height), SpriteEffects.None, 0f);
            }

            EffectDrawing.DrawSharpCrossFlare(
                (orig + _aimDir * (ReachPx * 0.90f)) - Main.screenPosition, _aimAngle, t,
                250f, 15f, BasaltChar, SanctumGold, HolyCore, 0.90f * env, 0.54f
            );
            return false;
        }

        float sweptVis = Math.Clamp((_sweptRad - 0.18f) / 0.52f, 0f, 1f);
        if (sweptVis <= 0.02f)
            return false;

        Vector2 pivot = GetPivot(owner);
        float dynArc = Math.Clamp(_sweptRad * 0.94f, 0.28f, Is360Finale ? 5.65f : 3.45f);

        if (Is360Finale)
        {
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch, EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
                pivot, ReachPx * 0.56f, time * 5.2f * _facing, 1.12f, 0f, 0f, SanctumGold * (0.62f * env), additive: true
            );
        }

        EffectDrawing.DrawProfanedHolySlash(
            Main.spriteBatch, pivot, ReachPx, _bladeAng, _swingDir,
            dynArc, _planeRot, _scaleY, env * sweptVis * 0.94f, Is360Finale ? 1.0f : 0.82f, Projectile.identity * 4.3f + ComboStep * 7.1f
        );

        float la = _bladeAng - _planeRot;
        Vector2 tip = pivot + new Vector2(MathF.Cos(la) * (ReachPx * 0.93f), MathF.Sin(la) * (ReachPx * 0.93f) * _scaleY).RotatedBy(_planeRot);
        EffectDrawing.DrawSharpCrossFlare(
            tip - Main.screenPosition, _bladeAng, 0.20f,
            (Is360Finale ? 235f : 155f) * env * sweptVis, Is360Finale ? 15f : 10f,
            BasaltChar, SanctumGold, HolyCore, 0.88f * env * sweptVis, 0.60f
        );

        return false;
    }
}

/// <summary>
/// ПКМ (Удержание) Profaned Sanctum Aegis — укрытие щитом с элегантным направленным изогнутым барьером ProfanedAegisBarrier.fx!
/// </summary>
public sealed class ProfanedAegisBlockHoldout : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private static readonly Color AmberFlame = new(246, 134, 24);
    private static readonly Color SanctumGold = new(255, 202, 64);
    private static readonly Color HolyCore = new(255, 248, 214);

    private int ItemType => (int)Projectile.ai[0];
    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private Vector2 _shieldWorld;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 650;

    public override void SetDefaults()
    {
        Projectile.width = 48;
        Projectile.height = 48;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 10;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        var pp = owner.GetModPlayer<ProfanedSanctumAegisPlayer>();
        if (!pp.CanBlockNow)
        {
            Projectile.Kill();
            return;
        }

        if (Projectile.owner == Main.myPlayer && pp.CanCounterAttack && Main.mouseLeft && !Main.mapFullscreen && !owner.mouseInterface)
        {
            int blockedDmg = pp.ConsumeCounterWindow();
            Vector2 cAim = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                owner.MountedCenter,
                cAim,
                ModContent.ProjectileType<ProfanedCounterStrikeHoldout>(),
                Projectile.damage,
                Projectile.knockBack * 1.8f,
                Projectile.owner,
                ai0: ItemType,
                ai1: blockedDmg
            );
            Projectile.Kill();
            return;
        }

        bool holdingRmb = Projectile.owner == Main.myPlayer
            ? Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface
            : false;

        if (!holdingRmb && _age >= 4)
        {
            Projectile.Kill();
            return;
        }

        _age++;
        Projectile.timeLeft = 6;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (Projectile.owner == Main.myPlayer)
        {
            _aimDir = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
        }
        owner.ChangeDir(_facing);

        pp.KeepBlocking(_aimAngle);
        _shieldWorld = owner.MountedCenter + _aimDir * 24f + new Vector2(0f, 7f);
        Projectile.Center = _shieldWorld;

        float shieldArm = _aimAngle - MathHelper.PiOver2;
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, shieldArm);
        float swordReadyAng = (_facing > 0 ? MathHelper.Pi - 0.85f : 0.85f);
        float swordArm = swordReadyAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.ThreeQuarters, swordArm);

        bool flipS = _facing < 0;
        pp.ReportSwordPose(
            owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.ThreeQuarters, swordArm),
            swordReadyAng + (flipS ? -0.7888f : 0.7888f),
            flipS,
            scale: 0.35f,
            glow: pp.CanCounterAttack ? 3.20f : 1.65f
        );
        pp.ReportShieldPose(_shieldWorld, _aimAngle * 0.14f, scale: 0.21f, glow: pp.CanCounterAttack ? 3.25f : 2.05f);

        if (!Main.dedServ)
        {
            Lighting.AddLight(_shieldWorld, new Vector3(1.05f, 0.72f, 0.22f) * (pp.CanCounterAttack ? 1.30f : 0.82f));
            if (_age == 1)
                SoundEngine.PlaySound(SoundID.Item37 with { Pitch = -0.15f, Volume = 0.75f }, _shieldWorld);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        var pp = owner.GetModPlayer<ProfanedSanctumAegisPlayer>();
        float open01 = Math.Clamp(_age / 5f, 0f, 1f);
        float blockEff01 = 1f - GuardStaminaPool.GetSpeedRatio(owner);
        float counter01 = Math.Clamp(pp.CounterWindowRemaining / (float)ProfanedSanctumAegisPlayer.CounterWindowTicks, 0f, 1f);
        float impProg = pp.ShieldImpactTicks > 0 ? (1f - pp.ShieldImpactTicks / 16f) : 0f;

        // Элегантная направленная изогнутая энергетическая дуга ПЕРЕД щитом (повернута строго по _aimAngle!)
        EffectDrawing.DrawProfanedAegisBarrier(
            Main.spriteBatch,
            worldCenter: _shieldWorld + _aimDir * 12f,
            widthPx: MathHelper.Lerp(72f, 98f, open01),
            heightPx: MathHelper.Lerp(82f, 112f, open01),
            rotation: _aimAngle,
            opacity: 0.92f * open01,
            staminaFrac: pp.Stamina.StaminaFraction,
            blockEff01: blockEff01,
            counterReady01: counter01,
            impactProg01: impProg,
            impactOffsetNorm: pp.ShieldImpactNormOffset
        );

        // В 0.25с окно Контр-Атаки (СТРОГО после реального заблокированного удара!) щит вспыхивает лучами!
        if (counter01 > 0.02f)
        {
            Texture2D shGlow = EffectDrawing.Texture(ProfanedSanctumAegis.ShieldGlowAssetPath).Value;
            SpriteEffects sfx = _facing < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            EffectDrawing.DrawWeaponGlowRays(
                Main.spriteBatch,
                glowTex: shGlow,
                handWorldPos: _shieldWorld,
                drawRotation: _aimAngle * 0.14f,
                gripOrigin: shGlow.Size() * 0.5f,
                weaponScale: 0.21f,
                spriteEffects: sfx,
                rayOriginNormalized: new Vector2(0.50f, 0.50f),
                charge01: counter01,
                outerColor: AmberFlame,
                innerColor: SanctumGold,
                coreColor: HolyCore,
                padScale: 2.50f,
                rayLength: 0.58f,
                rayDensity: 12f,
                intensity: 1.35f
            );
        }

        return false;
    }
}

/// <summary>
/// Мощная Контр-Атака Profaned Sanctum Aegis (при нажатии ЛКМ в 0.25с окно после реального заблокированного удара!).
/// </summary>
public sealed class ProfanedCounterStrikeHoldout : ModProjectile
{
    public override string Texture => ProfanedSanctumAegis.AssetPath;

    private const int TotalTicks = 22;
    private const float CounterRadiusPx = 680f;

    private static readonly Color BasaltChar = new(26, 12, 8);
    private static readonly Color SanctumGold = new(255, 202, 64);
    private static readonly Color HolyCore = new(255, 248, 214);

    private static readonly EffectDrawing.BurningShockwaveProfile CounterWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = HolyCore,
            MidColor = SanctumGold,
            TrailColor = BasaltChar,
            StartRadiusPx = 30f,
            MaxRadiusPx = 680f,
            EdgeThicknessPx = 32f,
            TrailLengthPx = 155f,
            EdgeJaggednessPx = 20f,
            NoiseFrequency = 8.8f,
            TrailTurbulence = 0.72f,
            FlowSpeed = 6.6f,
            ExpandEasePower = 2.04f
        };

    private int ItemType => (int)Projectile.ai[0];
    private int BlockedDamage => Math.Max(0, (int)Projectile.ai[1]);

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _bladeAng;
    private float _sweptRad;
    private int _swingDir = 1;
    private Vector2 _originWorld;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1950;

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
        Projectile.timeLeft = TotalTicks + 4;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => (_age >= 1 && _age <= 14) ? null : false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 near = Vector2.Clamp(_originWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, _originWorld) <= CounterRadiusPx * CounterRadiusPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float absorbedBonus = Math.Clamp(BlockedDamage / 160f, 0f, 1.80f);
        modifiers.SourceDamage *= (4.40f + absorbedBonus);
        modifiers.ArmorPenetration += 55;
        modifiers.Knockback *= 2.0f;
        modifiers.SetCrit();
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active && target.type != NPCID.TargetDummy)
            owner.GetModPlayer<ProfanedSanctumAegisPlayer>().NotifyCombatActivity();

        PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: 4, durationTicks: 8 * 60, weaponPotency: 1.85f, sourceClass: DamageClass.Melee);
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 16, 12f, 42f, SanctumGold, HolyCore, 0.89f, 8, 16, 1.38f);
            ParticleSystem.SpawnBurst(EffectDrawing.ProfanedHolySparkParticle, target.Center, 8, 5f, 16f, 0.82f, 1.42f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ)
            return;
        ProfanedAegisAfterglowSystem.EmitSlash(
            _originWorld, CounterRadiusPx, _bladeAng, _swingDir,
            5.85f, _aimAngle * 0.25f, 0.65f, opacity: 0.78f, surge: 1.0f, maxAge: 18
        );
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

        var pp = owner.GetModPlayer<ProfanedSanctumAegisPlayer>();

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            _swingDir = _facing;
            _startAng = _aimAngle - _swingDir * (MathHelper.TwoPi * 0.96f - 0.20f);
            _originWorld = owner.MountedCenter;

            pp.Stamina.RestoreFraction(0.25f);
            pp.KeepContactImmune(TotalTicks);
            owner.SetImmuneTimeForAllTypes(Math.Max(owner.immuneTime, 18));
            MeleeMotionHelper.SafeStepMove(owner, _aimDir * 36f, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = _aimDir * 7.0f;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.15f, Volume = 1.0f }, _originWorld);
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.35f, Volume = 1.0f }, _originWorld);
                SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.22f, Volume = 0.90f }, _originWorld);
                EffectDrawing.SpawnParallaxNeedleWave(_originWorld, 38, 14f, 58f, SanctumGold, HolyCore, 0.89f, 9, 20, 1.58f);
                ParticleSystem.SpawnBurst(EffectDrawing.ProfanedEmberShardParticle, _originWorld, 22, 6f, 20f, 0.85f, 1.65f);
                if (Projectile.owner == Main.myPlayer)
                {
                    CombatText.NewText(owner.Hitbox, HolyCore, "✦ SANCTUM COUNTER-STRIKE! ✦", dramatic: true);
                    WeaponScreenEffectSystem.TriggerFisheye(owner, _originWorld, -0.28f, 0.84f, 0.14f, owner.HeldItem, 0.88f);
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(_originWorld, _aimDir, 9.5f, 12f, 13, 1600f));
                }
            }
        }

        _age++;
        Projectile.timeLeft = Math.Max(1, TotalTicks - _age + 1);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        _originWorld = owner.MountedCenter;

        float t = MathHelper.Clamp(_age / (float)TotalTicks, 0f, 1f);
        _sweptRad = (MathHelper.TwoPi * 1.02f) * EaseOutExpo(t);
        _bladeAng = _startAng + _swingDir * _sweptRad;

        float armRot = _bladeAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armRot);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, _aimAngle - MathHelper.PiOver2);
        Vector2 hand = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armRot);
        bool flip = _swingDir < 0;

        pp.ReportSwordPose(hand, _bladeAng + (flip ? -0.7888f : 0.7888f), flip, scale: 0.41f, glow: 3.15f);
        pp.ReportShieldPose(owner.MountedCenter + _aimDir * 28f + new Vector2(0f, 6f), _aimAngle * 0.15f, scale: 0.23f, glow: 3.15f);
        Projectile.Center = owner.MountedCenter;

        if (_age >= TotalTicks)
            Projectile.Kill();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        float t = MathHelper.Clamp(_age / (float)TotalTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float fade = 1f - t * t;
        float time = Main.GlobalTimeWrappedHourly;

        EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _originWorld, t, in CounterWave, opacity: 1.02f);
        EffectDrawing.DrawProfanedHolySlash(
            Main.spriteBatch, _originWorld, CounterRadiusPx, _bladeAng, _swingDir,
            Math.Clamp(_sweptRad * 0.94f, 0.45f, 5.95f), _aimAngle * 0.25f, 0.64f, env * 0.92f, 1.0f, Projectile.identity * 4.3f
        );
        EffectDrawing.DrawProfanedHolySlash(
            Main.spriteBatch, _originWorld, CounterRadiusPx * 0.82f, -_bladeAng, -_swingDir,
            Math.Clamp(_sweptRad * 0.85f, 0.40f, 5.55f), -_aimAngle * 0.25f, 0.64f, env * 0.72f, 1.0f, Projectile.identity * 9.7f
        );
        EffectDrawing.DrawCelestialArsenalCone(
            Main.spriteBatch, PantheonWeaponForm.SolarGreatsword, _originWorld, _aimAngle, CounterRadiusPx * 1.10f, 0.52f, t, 0.80f * fade, Projectile.identity * 6.3f
        );
        EffectDrawing.DrawSharpCrossFlare(
            _originWorld - Main.screenPosition, _aimAngle, t,
            640f, 24f, BasaltChar, SanctumGold, HolyCore, 0.92f * fade, 0.68f
        );

        return false;
    }
}
