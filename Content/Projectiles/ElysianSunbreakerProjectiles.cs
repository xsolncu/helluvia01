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

internal static class ElysianTargetHelper
{
    public static NPC? FindPriorityTarget(Vector2 fromWorld, float maxRange = 1450f)
    {
        float maxSq = maxRange * maxRange;
        NPC? bestBoss = null;
        float bestBossSq = maxSq;
        NPC? bestNormal = null;
        float bestNormalSq = maxSq;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (!n.active || n.friendly || n.dontTakeDamage || n.life <= 0 || n.CountsAsACritter)
                continue;
            if (!n.CanBeChasedBy())
                continue;

            float dSq = Vector2.DistanceSquared(fromWorld, n.Center);
            if (dSq > maxSq)
                continue;

            bool isBoss = n.boss || NPCID.Sets.ShouldBeCountedAsBoss[n.type];
            if (isBoss)
            {
                if (dSq < bestBossSq) { bestBossSq = dSq; bestBoss = n; }
            }
            else if (dSq < bestNormalSq)
            {
                bestNormalSq = dSq; bestNormal = n;
            }
        }

        return bestBoss ?? bestNormal;
    }
}

/// <summary>
/// Скоростной (2x, ~43–46 px/t) живой полумесяц испепеляющего солнечного пламени (ElysianCrescent3D.fx):
/// вылетает залпом по 4 шт. одновременно во все стороны и мягко доводится на ближайшего врага (приоритет босс)!
/// </summary>
public sealed class ElysianCrescent3DProjectile : ModProjectile
{
    public override string Texture => "Terraria/Images/MagicPixel";

    private int _age;

    private static readonly Color DeepCrimson = new(148, 16, 4);
    private static readonly Color SolarOrange = new(255, 118, 12);
    private static readonly Color SolarGold = new(255, 206, 38);
    private static readonly Color HolyCore = new(255, 252, 224);

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 900;

    public override void SetDefaults()
    {
        Projectile.width = 104;
        Projectile.height = 104;
        Projectile.friendly = true;
        Projectile.DamageType = DamageClass.Melee;
        Projectile.penetrate = 4;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1; // 2x скорость полёта!
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = 20;
        Projectile.timeLeft = 140;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Vector2 near = Vector2.Clamp(Projectile.Center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, Projectile.Center) <= 104f * 104f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 0.85f;
        modifiers.ArmorPenetration += 32;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        PrimordialFlameSystem.ApplyPrimordialFlame(target, owner, stacks: 2, durationTicks: 5 * 60, weaponPotency: 1.50f, sourceClass: DamageClass.Melee);
        MeleeHitEffects.OnHit(Projectile, target, hit, ModContent.ItemType<ElysianSunbreaker>());
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 16, 11f, 38f, SolarOrange, HolyCore, 0.89f, 7, 15, 1.32f);
            ParticleSystem.SpawnBurst(EffectDrawing.ElysianSolarFirePlumeParticle, target.Center, 8, 4.5f, 16f, 0.85f, 1.45f);
        }
    }

    public override void AI()
    {
        _age++;

        if (_age >= 12 && _age <= 115)
        {
            NPC? tgt = ElysianTargetHelper.FindPriorityTarget(Projectile.Center, 1550f);
            if (tgt != null)
            {
                float curSpeed = MathF.Max(20.5f, Projectile.velocity.Length());
                float curAng = Projectile.velocity.ToRotation();
                float wantAng = (tgt.Center - Projectile.Center).ToRotation();
                float diff = MathHelper.WrapAngle(wantAng - curAng);
                float newAng = curAng + Math.Clamp(diff, -0.026f, 0.026f);
                Projectile.velocity = newAng.ToRotationVector2() * MathHelper.Lerp(curSpeed, 23.5f, 0.05f);
            }
        }

        if (Projectile.velocity.LengthSquared() > 0.25f)
            Projectile.rotation = Projectile.velocity.ToRotation();

        if (!Main.dedServ)
        {
            Lighting.AddLight(Projectile.Center, new Vector3(1.12f, 0.56f, 0.14f));
            if (_age % 2 == 0)
            {
                Vector2 dir = Projectile.rotation.ToRotationVector2();
                for (int k = 0; k < 3; k++)
                {
                    float arcAng = Main.rand.NextFloat(-1.15f, 1.15f);
                    Vector2 rimPos = Projectile.Center + (Projectile.rotation + arcAng).ToRotationVector2() * Main.rand.NextFloat(64f, 94f) - dir * 22f;
                    Vector2 scatterVel = -dir * Main.rand.NextFloat(4f, 12f)
                        + (Projectile.rotation + arcAng).ToRotationVector2() * Main.rand.NextFloat(3.5f, 9.5f)
                        + Main.rand.NextVector2Circular(2.6f, 2.6f);

                    ParticleSystemStyle st = (k % 3) switch
                    {
                        0 => EffectDrawing.ElysianSolarFirePlumeParticle,
                        1 => EffectDrawing.ElysianEmberFlakeParticle,
                        _ => EffectDrawing.ElysianHolyNeedleParticle
                    };
                    ParticleSystem.Spawn(st, rimPos, scatterVel, scaleMult: Main.rand.NextFloat(0.75f, 1.48f), lifetimeOverride: Main.rand.Next(12, 21));
                }
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float fade = Math.Clamp(_age / 6f, 0f, 1f) * Math.Clamp(Projectile.timeLeft / 16f, 0f, 1f);
        EffectDrawing.DrawElysianCrescent3D(
            Main.spriteBatch,
            worldCenter: Projectile.Center,
            sizePx: 295f,
            rotation: Projectile.rotation,
            opacity: 0.98f * fade,
            seed: Projectile.identity * 4.7f
        );
        return false;
    }
}

/// <summary>
/// ЛКМ Elysian Sunbreaker — 5-шаговое комбо двуручного топора:
/// на 3-м (вертикальном) ударе топор ВОСПЛАМЕНЯЕТСЯ испепеляющим солнечным пламенем!
/// </summary>
public sealed class ElysianSunbreakerComboHoldout : ModProjectile
{
    public override string Texture => ElysianSunbreaker.AssetPath;

    private static readonly Color DeepCrimson = new(148, 16, 4);
    private static readonly Color SolarOrange = new(255, 118, 12);
    private static readonly Color SolarGold = new(255, 206, 38);
    private static readonly Color HolyCore = new(255, 252, 224);

    private int ComboStep => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(10, (int)Projectile.ai[2]);

    private bool IsTripleSomersault => ComboStep == 4;
    private bool IsDashHorizontal => ComboStep == 3;
    private bool IsVerticalRising => ComboStep == 2;

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _startAng;
    private float _bladeAng;
    private float _sweptRad;
    private int _swingDir = 1;
    private float _planeRot;
    private float _scaleY = 0.48f;
    private Vector2 _dashOriginWorld;
    private Vector2 _lastHandWorld;
    private float _lastDrawRot;
    private bool _lastFlip;

    private float ReachPx => ComboStep switch
    {
        0 => 345f,
        1 => 355f,
        2 => 395f,
        3 => 430f,
        _ => 395f
    };

    private Vector2 GetPivot(Player owner) =>
        owner.MountedCenter + _aimDir * (IsTripleSomersault ? 14f : (ReachPx * 0.14f));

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
        Projectile.timeLeft = 40;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        float t = _age / (float)DurationTicks;
        return (t >= 0.08f && t <= 0.90f) ? null : false;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 pivot = GetPivot(owner);
        Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        Vector2 d = near - pivot;
        if (IsTripleSomersault)
            return d.LengthSquared() <= ReachPx * ReachPx;

        Vector2 local = d.RotatedBy(-_planeRot);
        float ry = ReachPx * MathF.Max(0.42f, _scaleY + 0.14f);
        return (local.X * local.X) / (ReachPx * ReachPx) + (local.Y * local.Y) / (ry * ry) <= 1f;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 => 1.00f,
            1 => 1.05f,
            2 => 1.28f,
            3 => 1.24f,
            _ => 0.78f
        };
        modifiers.ArmorPenetration += 32;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        PrimordialFlameSystem.ApplyPrimordialFlame(
            target, owner, stacks: ComboStep >= 2 ? 2 : 1, durationTicks: 6 * 60, weaponPotency: 1.55f, sourceClass: DamageClass.Melee
        );

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 16, 11f, 40f, SolarOrange, HolyCore, 0.89f, 7, 16, 1.32f);
            ParticleSystem.SpawnBurst(EffectDrawing.ElysianSolarFirePlumeParticle, target.Center, 7, 4.5f, 15f, 0.84f, 1.45f);
            ParticleSystem.SpawnBurst(EffectDrawing.ElysianEmberFlakeParticle, target.Center, 5, 4f, 14f, 0.78f, 1.32f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 3)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        ElysianAfterglowSystem.EmitSlash(
            GetPivot(owner), ReachPx, _bladeAng, _swingDir,
            Math.Clamp(_sweptRad * 0.90f, 0.55f, IsTripleSomersault ? 5.65f : 3.40f),
            _planeRot, _scaleY, opacity: 0.80f, surge: ComboStep >= 2 ? 1.0f : 0.85f, maxAge: 15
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

        var ep = owner.GetModPlayer<ElysianSunbreakerPlayer>();

        if (_age >= 3 && Projectile.owner == Main.myPlayer && Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface
            && ep.Branches.TryConsumeActiveBranch(out int branchIdx))
        {
            owner.GetModPlayer<MeleeComboPlayer>().ResetCombo();
            Vector2 rmbAim = (Main.MouseWorld - owner.MountedCenter).SafeNormalize(Vector2.UnitX * owner.direction);
            Projectile.NewProjectile(
                Projectile.GetSource_FromThis(),
                owner.MountedCenter,
                rmbAim,
                ModContent.ProjectileType<ElysianSunbreakerRmbHoldout>(),
                Projectile.damage,
                Projectile.knockBack * 1.35f,
                Projectile.owner,
                ai0: branchIdx,
                ai1: ItemType
            );
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            _dashOriginWorld = owner.MountedCenter;
            Projectile.timeLeft = DurationTicks;

            ep.RegisterLmbStepForBranch(ComboStep);

            // Топор ЗАГОРАЕТСЯ на 3-м (вертикальном) ударе комбо и поддерживает огонь на шагах 4–5!
            if (IsVerticalRising)
            {
                ep.IgniteAxe(6 * 60);
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.10f, Volume = 0.96f }, owner.MountedCenter);
                    SoundEngine.PlaySound(SoundID.Item45 with { Pitch = -0.18f, Volume = 0.85f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + new Vector2(_facing * 32f, 0f), 26, 12f, 48f, SolarOrange, HolyCore, 0.89f, 8, 17, 1.48f);
                    ParticleSystem.SpawnBurst(EffectDrawing.ElysianSolarFirePlumeParticle, owner.MountedCenter + new Vector2(_facing * 24f, 0f), 18, 5f, 19f, 0.90f, 1.62f);
                }
            }
            else if (ComboStep >= 3 && ep.IsAxeIgnited)
            {
                ep.IgniteAxe(6 * 60);
            }

            if (IsTripleSomersault)
            {
                Projectile.localNPCHitCooldown = Math.Max(7, DurationTicks / 3);
                ep.KeepCombatProtection(contactImmuneTicks: DurationTicks);
                owner.velocity = new Vector2(_facing * 6.5f, -7.2f);
                owner.fallStart = (int)(owner.position.Y / 16f);
            }

            switch (ComboStep)
            {
                case 0:
                    _swingDir = _facing; _planeRot = _aimAngle + 0.62f * _facing; _scaleY = 0.50f;
                    _startAng = _aimAngle - 1.75f * _facing;
                    break;
                case 1:
                    _swingDir = -_facing; _planeRot = _aimAngle - 0.62f * _facing; _scaleY = 0.50f;
                    _startAng = _aimAngle + 1.75f * _facing;
                    break;
                case 2:
                    _swingDir = -_facing; _planeRot = 0f; _scaleY = 0.96f;
                    _startAng = (_facing > 0 ? 0f : MathHelper.Pi) + 1.90f * _facing;
                    break;
                case 3:
                    _swingDir = _facing; _planeRot = 0f; _scaleY = 0.28f;
                    _startAng = (_facing > 0 ? 0f : MathHelper.Pi) - 1.92f * _facing;
                    ep.KeepCombatProtection(contactImmuneTicks: 12);
                    break;
                default:
                    _swingDir = _facing; _planeRot = 0f; _scaleY = 0.96f;
                    _startAng = (_facing > 0 ? 0f : MathHelper.Pi) - 1.65f * _facing;
                    break;
            }

            if (!Main.dedServ)
            {
                float pitch = ComboStep switch { 0 => 0.04f, 1 => 0.12f, 2 => -0.26f, 3 => -0.14f, _ => -0.20f };
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = pitch, Volume = 0.96f }, owner.MountedCenter);
                if (ComboStep >= 2 && !IsVerticalRising)
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.15f + ComboStep * 0.06f, Volume = 0.62f }, owner.MountedCenter);

                EffectDrawing.SpawnParallaxNeedleWave(
                    owner.MountedCenter + _aimDir * 48f, ComboStep >= 2 ? 18 : 10, 11f, 40f,
                    SolarOrange, SolarGold, 0.89f, 7, 15, 1.30f, coneAngle: _aimAngle, coneSpread: 1.4f
                );

                if (Projectile.owner == Main.myPlayer && ComboStep >= 2)
                {
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                        owner.MountedCenter, _aimDir, ComboStep == 4 ? 5.2f : 4.2f, 11f, 8, 1100f
                    ));
                }
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (IsDashHorizontal && _age <= 5)
        {
            MeleeMotionHelper.SafeStepMove(owner, new Vector2(_facing * 19f, 0f), fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = new Vector2(_facing * 6.5f, owner.velocity.Y * 0.5f);
        }

        if (IsTripleSomersault)
        {
            float spinProgress = MathHelper.SmoothStep(0f, 1f, t);
            _sweptRad = MathHelper.TwoPi * 3.0f * spinProgress;
            _bladeAng = _startAng + _swingDir * _sweptRad;
            ep.ReportSomersaultRotation(_facing * MathHelper.TwoPi * 3.0f * spinProgress);

            if ((_age == 12 || _age == 23) && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.12f + _age * 0.01f, Volume = 0.96f }, owner.MountedCenter);
                SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.05f, Volume = 0.58f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 18, 12f, 44f, SolarOrange, SolarGold, 0.89f, 7, 16, 1.35f);
                if (Projectile.owner == Main.myPlayer)
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, Main.rand.NextVector2Unit(), 4.2f, 10f, 7, 1000f));
            }
        }
        else
        {
            float span = IsVerticalRising ? 3.85f : (IsDashHorizontal ? 3.85f : 3.55f);
            _sweptRad = span * EaseOutExpo(t);
            _bladeAng = _startAng + _swingDir * _sweptRad;
        }

        float visAng = MathF.Atan2(MathF.Sin(_bladeAng - _planeRot) * _scaleY, MathF.Cos(_bladeAng - _planeRot)) + _planeRot;
        float fArm = visAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, fArm);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, fArm - 0.16f * _facing);

        _lastHandWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, fArm);
        _lastFlip = _swingDir < 0;
        _lastDrawRot = visAng + (_lastFlip ? -0.8380f : 0.8380f);
        ep.ReportActivePose(_lastHandWorld, _lastDrawRot, _lastFlip, scale: IsTripleSomersault ? 0.55f : 0.51f, glow: ComboStep >= 2 ? 2.95f : 2.25f);
        Projectile.Center = owner.MountedCenter;

        // Огонь по кромке шлейфа на каждом взмахе ЛКМ!
        if (!Main.dedServ)
        {
            float la = _bladeAng - _planeRot;
            Vector2 tip = GetPivot(owner) + new Vector2(MathF.Cos(la) * (ReachPx * 0.90f), MathF.Sin(la) * (ReachPx * 0.90f) * _scaleY).RotatedBy(_planeRot);
            Vector2 tangent = (_bladeAng + _swingDir * MathHelper.PiOver2).ToRotationVector2();
            int fireCount = ep.IsAxeIgnited ? 4 : 3;
            for (int k = 0; k < fireCount; k++)
            {
                ParticleSystemStyle pSt = (k % 3) switch
                {
                    0 => EffectDrawing.ElysianSolarFirePlumeParticle,
                    1 => EffectDrawing.ElysianEmberFlakeParticle,
                    _ => EffectDrawing.ElysianHolyNeedleParticle
                };
                ParticleSystem.Spawn(
                    pSt,
                    tip + Main.rand.NextVector2Circular(22f, 22f),
                    tangent * Main.rand.NextFloat(6f, 16f) + Main.rand.NextVector2Circular(3.2f, 3.2f),
                    scaleMult: Main.rand.NextFloat(0.80f, 1.50f), lifetimeOverride: Main.rand.Next(13, 21)
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        var ep = owner.GetModPlayer<ElysianSunbreakerPlayer>();
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float time = Main.GlobalTimeWrappedHourly;
        float sweptVis = Math.Clamp((_sweptRad - 0.16f) / 0.50f, 0f, 1f);
        if (sweptVis <= 0.02f)
            return false;

        Vector2 pivot = GetPivot(owner);
        float dynArc = IsTripleSomersault ? 5.75f : Math.Clamp(_sweptRad * 0.94f, 0.28f, 3.60f);

        if (IsDashHorizontal && _age <= 10)
        {
            float dp = _age / 10f;
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch, EffectDrawing.SoftShockwaveRing, _dashOriginWorld,
                MathHelper.Lerp(28f, 118f, dp), time * 6f, 0f, 1.18f, _facing > 0 ? 0f : MathHelper.Pi,
                SolarGold * (0.85f * (1f - dp)), additive: true
            );
        }

        // Вспышка воспламенения топора на 3-м вертикальном ударе (WeaponGlowRays.fx!) + лучи на 5-м шаге
        if (IsVerticalRising || IsTripleSomersault)
        {
            if (IsTripleSomersault)
            {
                EffectDrawing.Draw3DGyroscopeQuad(
                    Main.spriteBatch, EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation),
                    pivot, ReachPx * 0.62f, time * 7.2f * _facing, 0.35f, 0.88f, 0f, SolarOrange * (0.68f * env), additive: true
                );
            }
            Texture2D glTex = EffectDrawing.Texture(ElysianSunbreaker.GlowAssetPath).Value;
            Vector2 gOrig = new(68f, _lastFlip ? (glTex.Height - 176f) : 176f);
            EffectDrawing.DrawWeaponGlowRays(
                Main.spriteBatch, glTex, _lastHandWorld, _lastDrawRot, gOrig, IsTripleSomersault ? 0.55f : 0.52f,
                _lastFlip ? SpriteEffects.FlipVertically : SpriteEffects.None,
                new Vector2(0.653f, 0.237f), env * (IsVerticalRising ? 0.95f : 0.72f), DeepCrimson, SolarOrange, HolyCore,
                padScale: 2.45f, rayLength: 0.58f, rayDensity: 12f, intensity: IsVerticalRising ? 1.48f : 1.25f
            );
        }

        float surgeVal = (ep.IsAxeIgnited || ComboStep >= 2) ? 1.0f : 0.85f;
        EffectDrawing.DrawElysianGreataxeSlash(
            Main.spriteBatch, pivot, ReachPx, _bladeAng, _swingDir,
            dynArc, _planeRot, _scaleY, env * sweptVis * 0.96f, surgeVal, Projectile.identity * 4.3f + ComboStep * 7.1f
        );
        EffectDrawing.DrawElysianGreataxeSlash(
            Main.spriteBatch, pivot, ReachPx * 0.84f, _bladeAng - _swingDir * 0.16f, _swingDir,
            dynArc * 0.78f, _planeRot, _scaleY, env * sweptVis * 0.56f, 1.0f, Projectile.identity * 11.7f + ComboStep * 3.1f
        );

        float la = _bladeAng - _planeRot;
        Vector2 tip = pivot + new Vector2(MathF.Cos(la) * (ReachPx * 0.93f), MathF.Sin(la) * (ReachPx * 0.93f) * _scaleY).RotatedBy(_planeRot);
        if (ComboStep >= 2)
        {
            float laMid = (_bladeAng - _swingDir * 1.45f) - _planeRot;
            Vector2 midPt = pivot + new Vector2(MathF.Cos(laMid) * (ReachPx * 0.90f), MathF.Sin(laMid) * (ReachPx * 0.90f) * _scaleY).RotatedBy(_planeRot);
            EffectDrawing.DrawUltraHDLightning(
                Main.spriteBatch, midPt - Main.screenPosition, tip - Main.screenPosition,
                seed: MathF.Floor(time * 26f) * 5.9f + Projectile.identity,
                thicknessPx: 2.8f * env, maxDisplacementPx: 22f, opacity: 0.90f * env * sweptVis,
                darkShadowColor: DeepCrimson, primaryGlowColor: ComboStep == 4 ? SolarGold : SolarOrange, coreColor: HolyCore, spawnBranches: true
            );
        }

        EffectDrawing.DrawSharpCrossFlare(
            tip - Main.screenPosition, _bladeAng, 0.18f,
            (IsTripleSomersault ? 275f : 195f) * env * sweptVis, IsTripleSomersault ? 17f : 12f,
            DeepCrimson, SolarOrange, HolyCore, 0.92f * env * sweptVis, 0.64f
        );

        return false;
    }
}

/// <summary>
/// Исполняет ВСЕ 4 НЕЗАВИСИМЫЕ ПКМ-ВЕТКИ Elysian Sunbreaker:
/// - Branch 0 (CRESC, КД 5с):
///   * Все 4 полумесяца вылетают ОДНОВРЕМЕННО во все стороны (2x скорость!);
///   * Радиус прокрута +100px (275px), в конце КАЖДОГО 360°-оборота небольшой солнечный взрыв (+100px = 375px);
///   * В конце действия — мощный рывок-рассечение к курсору (nocontactdamage) со швом разлома и эффектами!
/// - Branch 1 (UPP, КД 12с):
///   * Телепорт под босса (с оффсетом перед ним) + 2 мощных апперкота (contact immune + 40% proj DR);
///   * Повторный ПКМ -> 360° сальто-рывок вниз со взрывом -> РЫВОК-РАССЕЧЕНИЕ в ближайшую безопасную точку!
/// - Branch 2 (BLITZ, КД 16с):
///   * Авто-аим в ближайшего врага (приоритет босс), contact immune + 70% DR от снарядов;
///   * В конце КАЖДОГО из 8 ударов телепортируется в ближайшую безопасную точку в радиусе удара до босса!
/// - Branch 3 (SPIN, КД 25с):
///   * Быстрее на 0.2с, +20% радиус, сверхбыстрое сальто внутри прокрута, выбросы ParallaxNeedle,
///     эффектнейшие телепорты и финальный разрез до курсора!
/// </summary>
public sealed class ElysianSunbreakerRmbHoldout : ModProjectile
{
    public override string Texture => ElysianSunbreaker.AssetPath;

    // Branch 0 (CRESC)
    private const int CrescentSpinTicks = 76;        // 5 полных 360°-оборотов с 5 периодическими взрывами!
    private const int CrescentEndDashTicks = 14;     // Мощный финальный рывок-рассечение к курсору (итого 90t = 1.50с!)
    private const int CrescentTotalTicks = CrescentSpinTicks + CrescentEndDashTicks;
    private const float CrescentSpinHitRad = 275f;   // +100px к радиусу прокрута (175 -> 275px)!
    private const float CrescentBlastRad = 375f;     // Взрыв на 100px больше прокрута (275 + 100 = 375px)!

    // Branch 1 (UPP)
    private const int TwinUppercutBaseEnd = 38;
    private const int UppercutGraceEnd = 52;
    private const int DiveSlamMaxTicks = 17;
    private const int DiveExplodeBeatTicks = 5;      // Короткий ударный бит взрыва перед рывком-рассечением в безопасную точку
    private const int EscapeSlashDashTicks = 12;     // Рывок-рассечение в ближайшее безопасное место!

    // Branch 2 (BLITZ)
    private const int EightBlitzTotalTicks = 45;

    // Branch 3 (SPIN — быстрее ровно на 0.20с = -12 тиков!)
    private const int UltWindupTicks = 14;           // -4t
    private const int UltDash1End = 39;              // 25t (-3t)
    private const int UltCornerEnd = 53;             // 14t (-2t)
    private const int UltReturnEnd = 80;             // 27t (-3t -> итого -12 тиков = ровно -0.20с!)
    private const int UltFinalCutDashEnd = 86;
    private const int UltFinalCutTotalTicks = 102;
    private const int TrailCap = 22;

    private static readonly Color DeepCrimson = new(148, 16, 4);
    private static readonly Color SolarOrange = new(255, 118, 12);
    private static readonly Color SolarGold = new(255, 206, 38);
    private static readonly Color HolyCore = new(255, 252, 224);

    private static readonly EffectDrawing.BurningShockwaveProfile CrescentPulseWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = HolyCore,
            MidColor = SolarOrange,
            TrailColor = DeepCrimson,
            StartRadiusPx = 375f,  // Сжимается вглубь к игроку с +100px глубины, создавая мощный пульс!
            MaxRadiusPx = 145f,
            EdgeThicknessPx = 22f,
            TrailLengthPx = 95f,
            EdgeJaggednessPx = 16f,
            NoiseFrequency = 8.8f,
            TrailTurbulence = 0.72f,
            FlowSpeed = 7.0f,
            ExpandEasePower = 1.85f
        };

    private static readonly EffectDrawing.BurningShockwaveProfile DiveExplosionWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = HolyCore,
            MidColor = SolarOrange,
            TrailColor = DeepCrimson,
            StartRadiusPx = 22f,
            MaxRadiusPx = 290f,
            EdgeThicknessPx = 26f,
            TrailLengthPx = 120f,
            EdgeJaggednessPx = 18f,
            NoiseFrequency = 8.8f,
            TrailTurbulence = 0.72f,
            FlowSpeed = 6.5f,
            ExpandEasePower = 2.06f
        };

    private static readonly EffectDrawing.BurningShockwaveProfile SpinWarpShockwave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = HolyCore,
            MidColor = SolarGold,
            TrailColor = DeepCrimson,
            StartRadiusPx = 20f,
            MaxRadiusPx = 240f,
            EdgeThicknessPx = 22f,
            TrailLengthPx = 96f,
            EdgeJaggednessPx = 16f,
            NoiseFrequency = 9.0f,
            TrailTurbulence = 0.72f,
            FlowSpeed = 7.2f,
            ExpandEasePower = 2.0f
        };

    private static readonly EffectDrawing.BurningShockwaveProfile FinalCutExplosionWave =
        EffectDrawing.BurningShockwaveProfile.CosmicAbyss with
        {
            CoreColor = HolyCore,
            MidColor = SolarGold,
            TrailColor = DeepCrimson,
            StartRadiusPx = 30f,
            MaxRadiusPx = 468f, // +20% радиус (390 -> 468px)!
            EdgeThicknessPx = 34f,
            TrailLengthPx = 165f,
            EdgeJaggednessPx = 22f,
            NoiseFrequency = 9.2f,
            TrailTurbulence = 0.74f,
            FlowSpeed = 7.0f,
            ExpandEasePower = 2.04f
        };

    private readonly Vector2[] _dashTrail = new Vector2[TrailCap];
    private int _dashTrailCount;

    private int BranchIndex => Math.Clamp((int)Projectile.ai[0], 0, 3);
    private int ItemType => (int)Projectile.ai[1];

    private int _age;
    private int _facing = 1;
    private Vector2 _aimDir = Vector2.UnitX;
    private float _aimAngle;
    private float _bladeAng;
    private float _sweptRad;
    private int _swingDir = 1;
    private Vector2 _originStartWorld;
    private Vector2 _warpFromWorld;
    private Vector2 _warpToWorld;
    private bool _warpWasEnhanced;
    private Vector2 _ultBossCenter;
    private Vector2 _ultDashTarget;
    private int _warpFlashAge = 99;
    private int _subBeatIndex;
    private Vector2 _lastHandWorld;
    private float _lastDrawRot;
    private bool _lastFlip;

    // Branch 0 (CRESC): залп 4 одновременно + периодические взрывы на каждом 360° + финальный рывок к курсору!
    private bool _crescentVolleyFired;
    private int _crescentCompletedSpins;
    private int _crescentBlastAge = 99;
    private Vector2 _crescentBlastWorld;
    private bool _crescentEndDashStarted;
    private Vector2 _crescentDashStart;
    private Vector2 _crescentDashEnd;

    // Branch 1 (UPP): Dive Slam + взрыв + финальный рывок-рассечение в ближайшее безопасное место!
    private bool _rmbReleasedAfterStart;
    private bool _diveQueued;
    private bool _diveStarted;
    private bool _diveExploded;
    private bool _escapeDashStarted;
    private int _diveAge;
    private int _diveExplodeAge;
    private int _escapeDashAge;
    private Vector2 _diveDir = Vector2.UnitY;
    private Vector2 _diveExplosionWorld;
    private Vector2 _escapeDashStart;
    private Vector2 _escapeDashEnd;

    // Branch 3 (SPIN): финальный разрез до курсора
    private bool _finalCutStarted;
    private Vector2 _finalCutStartWorld;
    private Vector2 _finalCutEndWorld;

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
        Projectile.timeLeft = 125;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? CanDamage()
    {
        switch (BranchIndex)
        {
            case ElysianSunbreakerPlayer.BranchCrescentFlight:
                return null;
            case ElysianSunbreakerPlayer.BranchTwinUppercuts:
                if (_escapeDashStarted)
                    return (_escapeDashAge >= 0 && _escapeDashAge <= 8) ? null : false;
                if (_diveExploded)
                    return (_diveExplodeAge >= 0 && _diveExplodeAge <= 4) ? null : false;
                if (_diveStarted)
                    return null;
                return (_age >= 9 && _age <= TwinUppercutBaseEnd - 2) ? null : false;
            case ElysianSunbreakerPlayer.BranchEightHoriz:
                return (_age >= 7 && _age <= EightBlitzTotalTicks - 2) ? null : false;
            default:
                if (_finalCutStarted)
                    return (_age >= UltReturnEnd && _age <= UltFinalCutDashEnd + 2) ? null : false;
                return (_age >= UltWindupTicks && _age <= UltDash1End)
                    || (_age >= UltCornerEnd && _age <= UltReturnEnd) ? null : false;
        }
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        if (BranchIndex == ElysianSunbreakerPlayer.BranchCrescentFlight)
        {
            if (_crescentEndDashStarted)
            {
                float c0 = 0f;
                if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _crescentDashStart, _crescentDashEnd, 145f, ref c0))
                    return true;
                Vector2 nearEnd = Vector2.Clamp(_crescentDashEnd, targetHitbox.TopLeft(), targetHitbox.BottomRight());
                return Vector2.DistanceSquared(nearEnd, _crescentDashEnd) <= 220f * 220f;
            }

            Vector2 nearC = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearC, owner.MountedCenter) <= CrescentSpinHitRad * CrescentSpinHitRad;
        }

        if (BranchIndex == ElysianSunbreakerPlayer.BranchTwinUppercuts)
        {
            if (_escapeDashStarted)
            {
                float c1 = 0f;
                return Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _escapeDashStart, _escapeDashEnd, 140f, ref c1);
            }
            if (_diveExploded)
            {
                Vector2 nearE = Vector2.Clamp(_diveExplosionWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
                return Vector2.DistanceSquared(nearE, _diveExplosionWorld) <= 290f * 290f;
            }
        }

        if (BranchIndex == ElysianSunbreakerPlayer.BranchUltimateSpin && _finalCutStarted)
        {
            float c2 = 0f;
            if (Collision.CheckAABBvLineCollision(targetHitbox.TopLeft(), targetHitbox.Size(), _finalCutStartWorld, _finalCutEndWorld, 186f, ref c2))
                return true;
            Vector2 nearEnd = Vector2.Clamp(_finalCutEndWorld, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(nearEnd, _finalCutEndWorld) <= 312f * 312f;
        }

        Vector2 c = owner.MountedCenter;
        Vector2 near = Vector2.Clamp(c, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        float rad = BranchIndex switch
        {
            ElysianSunbreakerPlayer.BranchTwinUppercuts => _diveStarted ? 220f : 445f,
            ElysianSunbreakerPlayer.BranchEightHoriz => 425f,
            _ => 366f // SPIN расширен на +20% (305 -> 366px)!
        };
        return Vector2.DistanceSquared(near, c) <= rad * rad;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        float mult;
        switch (BranchIndex)
        {
            case ElysianSunbreakerPlayer.BranchCrescentFlight:
                mult = _crescentEndDashStarted ? 2.15f : 0.50f;
                if (_crescentEndDashStarted)
                    modifiers.SetCrit();
                break;
            case ElysianSunbreakerPlayer.BranchTwinUppercuts:
                mult = _escapeDashStarted ? 1.85f : (_diveExploded ? 2.25f : (_diveStarted ? 0.85f : 1.65f));
                modifiers.SetCrit();
                break;
            case ElysianSunbreakerPlayer.BranchEightHoriz:
                mult = 0.66f;
                break;
            default:
                mult = _finalCutStarted ? 3.55f : 0.90f;
                modifiers.SetCrit();
                break;
        }
        modifiers.SourceDamage *= mult;
        modifiers.ArmorPenetration += 44;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Player owner = Main.player[Projectile.owner];
        PrimordialFlameSystem.ApplyPrimordialFlame(
            target, owner, stacks: _finalCutStarted || _diveExploded || _crescentEndDashStarted ? 4 : 2,
            durationTicks: 6 * 60, weaponPotency: 1.65f, sourceClass: DamageClass.Melee
        );
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 14, 11f, 38f, SolarOrange, HolyCore, 0.89f, 7, 15, 1.30f);
            ParticleSystem.SpawnBurst(EffectDrawing.ElysianSolarFirePlumeParticle, target.Center, 6, 4.5f, 15f, 0.82f, 1.38f);
        }
    }

    private void PushTrail(Vector2 pt)
    {
        int keep = Math.Min(_dashTrailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _dashTrail[i] = _dashTrail[i - 1];
        _dashTrail[0] = pt;
        _dashTrailCount = keep + 1;
    }

    private void SpawnTeleportVfx(Vector2 from, Vector2 to, bool enhanced = false)
    {
        _warpFromWorld = from;
        _warpToWorld = to;
        _warpWasEnhanced = enhanced;
        _warpFlashAge = 0;
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item8 with { Pitch = enhanced ? 0.35f : 0.25f, Volume = enhanced ? 1.0f : 0.90f }, to);
        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = enhanced ? 0.20f : 0.12f, Volume = enhanced ? 0.95f : 0.78f }, to);
        EffectDrawing.SpawnParallaxNeedleWave(from, enhanced ? 30 : 18, 12f, enhanced ? 54f : 40f, SolarOrange, SolarGold, 0.89f, 8, 17, enhanced ? 1.55f : 1.32f);
        EffectDrawing.SpawnParallaxNeedleWave(to, enhanced ? 40 : 24, 14f, enhanced ? 64f : 48f, SolarOrange, HolyCore, 0.89f, 9, 20, enhanced ? 1.68f : 1.44f);
        ParticleSystem.SpawnBurst(EffectDrawing.ElysianSolarFirePlumeParticle, to, enhanced ? 22 : 12, 5.5f, enhanced ? 24f : 18f, 0.88f, enhanced ? 1.72f : 1.48f);
        if (enhanced && Projectile.owner == Main.myPlayer)
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(to, (to - from).SafeNormalize(Vector2.UnitX), 7.8f, 12f, 10, 1500f));
    }

    private void TriggerCrescent360Burst(Player owner)
    {
        _crescentBlastAge = 0;
        _crescentBlastWorld = owner.MountedCenter;

        // Наносим чёткий небольшой взрывной импульс всем врагам в радиусе +100px больше прокрута (375px)!
        if (Projectile.owner == Main.myPlayer)
        {
            int blastDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 0.68f));
            float rSq = CrescentBlastRad * CrescentBlastRad;
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || !n.CanBeChasedBy(Projectile) || Vector2.DistanceSquared(_crescentBlastWorld, n.Center) > rSq)
                    continue;
                n.SimpleStrikeNPC(blastDmg, owner.direction, crit: Main.rand.NextBool(3), knockBack: 3.5f, damageType: DamageClass.Melee);
                PrimordialFlameSystem.ApplyPrimordialFlame(n, owner, stacks: 1, durationTicks: 5 * 60, weaponPotency: 1.45f, sourceClass: DamageClass.Melee);
            }
        }

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.15f, Volume = 0.68f }, _crescentBlastWorld);
            EffectDrawing.SpawnParallaxNeedleWave(_crescentBlastWorld, 20, 11f, 44f, SolarOrange, HolyCore, 0.89f, 7, 15, 1.35f);
            ParticleSystem.SpawnBurst(EffectDrawing.ElysianSolarFirePlumeParticle, _crescentBlastWorld, 12, 6f, 20f, 0.85f, 1.48f);
        }
    }

    private void DetonateUppercutDive(Player owner)
    {
        _diveExploded = true;
        _diveExplodeAge = 0;
        _diveExplosionWorld = owner.MountedCenter + new Vector2(0f, 18f);
        Projectile.ResetLocalNPCHitImmunity();
        Projectile.localNPCHitCooldown = -1;
        owner.velocity = new Vector2(_facing * 2.5f, -3.5f);
        owner.fallStart = (int)(owner.position.Y / 16f);

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.25f, Volume = 1.0f }, _diveExplosionWorld);
            SoundEngine.PlaySound(SoundID.Item74 with { Pitch = -0.15f, Volume = 0.92f }, _diveExplosionWorld);
            EffectDrawing.SpawnParallaxNeedleWave(_diveExplosionWorld, 36, 13f, 54f, SolarOrange, HolyCore, 0.89f, 9, 20, 1.55f);
            ParticleSystem.SpawnBurst(EffectDrawing.ElysianSolarFirePlumeParticle, _diveExplosionWorld, 22, 5.5f, 22f, 0.88f, 1.65f);
            ParticleSystem.SpawnBurst(EffectDrawing.ElysianEmberFlakeParticle, _diveExplosionWorld, 16, 5f, 18f, 0.85f, 1.50f);
            if (Projectile.owner == Main.myPlayer)
                Main.instance.CameraModifiers.Add(new PunchCameraModifier(_diveExplosionWorld, Vector2.UnitY, 8.8f, 12f, 12, 1500f));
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

        var ep = owner.GetModPlayer<ElysianSunbreakerPlayer>();

        if (_age == 0)
        {
            _aimDir = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = _aimDir.ToRotation();
            _facing = _aimDir.X >= 0f ? 1 : -1;
            _originStartWorld = owner.MountedCenter;
            _dashTrailCount = 0;

            if (ep.IsAxeIgnited)
                ep.IgniteAxe(6 * 60);

            switch (BranchIndex)
            {
                case ElysianSunbreakerPlayer.BranchCrescentFlight:
                    Projectile.timeLeft = CrescentTotalTicks + 4;
                    Projectile.localNPCHitCooldown = 12;
                    ep.KeepCombatProtection(contactImmuneTicks: CrescentTotalTicks + 10);
                    break;
                case ElysianSunbreakerPlayer.BranchTwinUppercuts:
                    Projectile.timeLeft = UppercutGraceEnd + DiveSlamMaxTicks + DiveExplodeBeatTicks + EscapeSlashDashTicks + 10;
                    ep.KeepCombatProtection(contactImmuneTicks: TwinUppercutBaseEnd + 16, projDrTicks: TwinUppercutBaseEnd + 16, projDrRatio: 0.40f);
                    break;
                case ElysianSunbreakerPlayer.BranchEightHoriz:
                    Projectile.timeLeft = EightBlitzTotalTicks + 4;
                    Projectile.localNPCHitCooldown = 4;
                    // Полный contact immune + 70% снижение урона от снарядов на весь BLITZ!
                    ep.KeepCombatProtection(contactImmuneTicks: EightBlitzTotalTicks + 8, projDrTicks: EightBlitzTotalTicks + 8, projDrRatio: 0.70f);
                    break;
                default:
                    Projectile.timeLeft = UltFinalCutTotalTicks + 4;
                    Projectile.localNPCHitCooldown = 4;
                    ep.KeepCombatProtection(contactImmuneTicks: UltFinalCutTotalTicks + 6, fullImmuneTicks: UltFinalCutTotalTicks + 6);
                    break;
            }
        }

        _age++;
        _warpFlashAge++;
        _crescentBlastAge++;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        // =====================================================================
        // ВЕТКА 1 (CRESC, КД 5с):
        // - Все 4 полумесяца вылетают ОДНОВРЕМЕННО во все стороны (2x скорость!)
        // - Радиус прокрута 275px (+100px), периодический взрыв в конце каждого 360° (375px = +100px глубже!)
        // - В конце мощный рывок-рассечение к курсору (nocontactdamage)!
        // =====================================================================
        if (BranchIndex == ElysianSunbreakerPlayer.BranchCrescentFlight)
        {
            Projectile.timeLeft = Math.Max(1, CrescentTotalTicks - _age + 1);
            ep.KeepCombatProtection(contactImmuneTicks: 10);

            // Фаза Б (77..90t): МОЩНЫЙ РЫВОК-РАССЕЧЕНИЕ К КУРСОРУ (nocontactdamage)!
            if (_age > CrescentSpinTicks)
            {
                if (!_crescentEndDashStarted)
                {
                    _crescentEndDashStarted = true;
                    _crescentDashStart = owner.MountedCenter;
                    Vector2 curTarget = Projectile.owner == Main.myPlayer
                        ? Main.MouseWorld
                        : (_crescentDashStart + _aimDir * 380f);
                    Vector2 toC = curTarget - _crescentDashStart;
                    float dist = toC.Length();
                    Vector2 dirC = dist > 12f ? (toC / dist) : _aimDir;
                    Vector2 rawEnd = _crescentDashStart + dirC * Math.Clamp(dist, 200f, 520f);
                    _crescentDashEnd = SafeCombatPositionFinder.FindSafeTileCenter(owner, rawEnd);
                    _aimDir = (_crescentDashEnd - _crescentDashStart).SafeNormalize(dirC);
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                    _dashTrailCount = 0;

                    Projectile.ResetLocalNPCHitImmunity();
                    Projectile.localNPCHitCooldown = -1;

                    ElysianAfterglowSystem.EmitRiftCut(_crescentDashStart, _crescentDashEnd, maxAge: 28);
                    ElysianAfterglowSystem.EmitSlash(_crescentDashEnd, 365f, _aimAngle + _facing * 1.45f, _facing, 4.15f, _aimAngle, 0.38f, 0.94f, 1.0f, 18);

                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.20f, Volume = 0.96f }, _crescentDashEnd);
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.25f, Volume = 1.0f }, _crescentDashEnd);
                        EffectDrawing.SpawnParallaxNeedleWave(_crescentDashStart, 24, 13f, 52f, SolarOrange, HolyCore, 0.89f, 8, 17, 1.48f, coneAngle: _aimAngle, coneSpread: 1.1f);
                        EffectDrawing.SpawnParallaxNeedleWave(_crescentDashEnd, 32, 14f, 58f, SolarOrange, SolarGold, 0.89f, 9, 19, 1.56f);
                        ParticleSystem.SpawnBurst(EffectDrawing.ElysianSolarFirePlumeParticle, _crescentDashEnd, 20, 6f, 22f, 0.90f, 1.65f);
                        if (Projectile.owner == Main.myPlayer)
                            Main.instance.CameraModifiers.Add(new PunchCameraModifier(_crescentDashEnd, _aimDir, 8.2f, 12f, 11, 1500f));
                    }
                }

                int dashAge = _age - CrescentSpinTicks;
                if (dashAge <= 7)
                {
                    int rem = Math.Max(1, 7 - dashAge + 1);
                    Vector2 step = (_crescentDashEnd - owner.MountedCenter) / rem;
                    MeleeMotionHelper.SafeStepMove(owner, step, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
                    owner.velocity = dashAge == 7 ? (_aimDir * 5.5f) : step;
                    PushTrail(owner.MountedCenter);
                    ep.KeepBlitzAfterimages(8);
                }
                else
                {
                    owner.velocity *= 0.82f;
                }

                owner.gravity = 0f;
                owner.fallStart = (int)(owner.position.Y / 16f);
                owner.ChangeDir(_facing);
                owner.fullRotation = 0f;

                float cutFrac = MathHelper.Clamp(dashAge / (float)CrescentEndDashTicks, 0f, 1f);
                _bladeAng = _aimAngle + MathHelper.Lerp(-1.95f, 2.15f, EaseOutExpo(cutFrac)) * _facing;
                float cArm = _bladeAng - MathHelper.PiOver2;
                owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, cArm);
                owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, cArm - 0.14f * _facing);
                _lastHandWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, cArm);
                _lastFlip = _facing < 0;
                _lastDrawRot = _bladeAng + (_lastFlip ? -0.8380f : 0.8380f);
                ep.ReportActivePose(_lastHandWorld, _lastDrawRot, _lastFlip, 0.56f, 3.15f);
                if (dashAge <= 7 && dashAge % 2 == 0)
                    ep.RecordAxeAfterimage(_lastHandWorld, _lastDrawRot, _lastFlip, 0.56f, 13);
                Projectile.Center = owner.MountedCenter;

                if (_age >= CrescentTotalTicks)
                    Projectile.Kill();
                return;
            }

            // Фаза А (1..76t): Сальто-полёт (5 полных 360°-оборотов) + ОДНОВРЕМЕННЫЙ залп 4 полумесяцев + 5 взрывов на каждом 360°!
            float tSpin = MathHelper.Clamp(_age / (float)CrescentSpinTicks, 0f, 1f);
            if (Projectile.owner == Main.myPlayer)
            {
                Vector2 toMouse = Main.MouseWorld - owner.MountedCenter;
                float d = toMouse.Length();
                if (d > 10f)
                {
                    _aimDir = toMouse / d;
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                }
                float speed = Math.Clamp(d * 0.085f, 7.0f, 15.0f);
                owner.velocity = Vector2.Lerp(owner.velocity, d > 20f ? _aimDir * speed : Vector2.Zero, 0.16f);
            }

            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);
            owner.ChangeDir(_facing);

            float totalSpins = 5.0f * tSpin;
            float spinRot = _facing * MathHelper.TwoPi * totalSpins;
            _bladeAng = spinRot;
            ep.ReportSomersaultRotation(spinRot);
            PushTrail(owner.MountedCenter);

            // Периодический небольшой взрыв в конце КАЖДОГО 360°-оборота (+100px к радиусу = 375px)!
            int spinsDone = (int)MathF.Floor(totalSpins + 0.001f);
            if (spinsDone > _crescentCompletedSpins && spinsDone <= 5)
            {
                _crescentCompletedSpins = spinsDone;
                TriggerCrescent360Burst(owner);
            }

            // ОДНОВРЕМЕННЫЙ залп всех 4 быстрых полумесяцев во все 4 стороны!
            if (!_crescentVolleyFired && _age == 10)
            {
                _crescentVolleyFired = true;
                if (Projectile.owner == Main.myPlayer)
                {
                    NPC? prio = ElysianTargetHelper.FindPriorityTarget(owner.MountedCenter, 1550f);
                    float baseAng = prio != null
                        ? (prio.Center - owner.MountedCenter).ToRotation()
                        : _aimAngle;

                    for (int k = 0; k < 4; k++)
                    {
                        float dirAng = baseAng + k * MathHelper.PiOver2 + Main.rand.NextFloat(-0.10f, 0.10f);
                        Vector2 fireDir = dirAng.ToRotationVector2();
                        Projectile.NewProjectile(
                            Projectile.GetSource_FromThis(),
                            owner.MountedCenter + fireDir * 38f,
                            fireDir * 21.5f, // extraUpdates=1 -> 43 px/tick!
                            ModContent.ProjectileType<ElysianCrescent3DProjectile>(),
                            Projectile.damage,
                            5.0f,
                            Projectile.owner
                        );
                    }
                }

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.18f, Volume = 1.0f }, owner.MountedCenter);
                    SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.15f, Volume = 0.85f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 28, 13f, 52f, SolarOrange, HolyCore, 0.89f, 8, 18, 1.48f);
                    ParticleSystem.SpawnBurst(EffectDrawing.ElysianSolarFirePlumeParticle, owner.MountedCenter, 20, 6f, 22f, 0.92f, 1.65f);
                    if (Projectile.owner == Main.myPlayer)
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, -_aimDir, 5.2f, 11f, 8, 1100f));
                }
            }

            // Раскидывающийся огонь по расширенной кромке колеса (285px!)
            if (!Main.dedServ)
            {
                Vector2 rimDir = _bladeAng.ToRotationVector2();
                Vector2 tanDir = (_bladeAng + _facing * MathHelper.PiOver2).ToRotationVector2();
                for (int f = 0; f < 4; f++)
                {
                    ParticleSystemStyle fst = (f % 3) switch
                    {
                        0 => EffectDrawing.ElysianSolarFirePlumeParticle,
                        1 => EffectDrawing.ElysianEmberFlakeParticle,
                        _ => EffectDrawing.ElysianHolyNeedleParticle
                    };
                    ParticleSystem.Spawn(
                        fst,
                        owner.MountedCenter + rimDir * Main.rand.NextFloat(195f, 285f) + Main.rand.NextVector2Circular(22f, 22f),
                        tanDir * Main.rand.NextFloat(8f, 19f) + rimDir * Main.rand.NextFloat(3.5f, 9.5f),
                        scaleMult: Main.rand.NextFloat(0.88f, 1.58f), lifetimeOverride: Main.rand.Next(14, 22)
                    );
                }
            }

            float armR = _bladeAng - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, armR);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, armR - 0.14f * _facing);
            _lastHandWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, armR);
            _lastFlip = _facing < 0;
            _lastDrawRot = _bladeAng + (_lastFlip ? -0.8380f : 0.8380f);
            ep.ReportActivePose(_lastHandWorld, _lastDrawRot, _lastFlip, 0.54f, 2.85f);
            Projectile.Center = owner.MountedCenter;
            return;
        }

        // =====================================================================
        // ВЕТКА 2 (UPP, КД 12с):
        // 2 апперкота -> 2-й ПКМ: 360° Dive Slam со взрывом -> РЫВОК-РАССЕЧЕНИЕ в ближайшую безопасную точку!
        // =====================================================================
        if (BranchIndex == ElysianSunbreakerPlayer.BranchTwinUppercuts)
        {
            ep.KeepCombatProtection(contactImmuneTicks: 8, projDrTicks: 8, projDrRatio: 0.40f);

            if (Projectile.owner == Main.myPlayer && !_diveStarted)
            {
                bool rmbNow = Main.mouseRight && !Main.mapFullscreen && !owner.mouseInterface;
                if (!rmbNow)
                    _rmbReleasedAfterStart = true;
                else if (_rmbReleasedAfterStart && _age >= 12)
                    _diveQueued = true;
            }

            // ФАЗА 3В: РЫВОК-РАССЕЧЕНИЕ В БЛИЖАЙШЕЕ БЕЗОПАСНОЕ МЕСТО!
            if (_escapeDashStarted)
            {
                _escapeDashAge++;
                Projectile.timeLeft = Math.Max(1, EscapeSlashDashTicks - _escapeDashAge + 1);
                ep.KeepBlitzAfterimages(8);

                if (_escapeDashAge <= 6)
                {
                    int rem = Math.Max(1, 6 - _escapeDashAge + 1);
                    Vector2 step = (_escapeDashEnd - owner.MountedCenter) / rem;
                    MeleeMotionHelper.SafeStepMove(owner, step, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
                    owner.velocity = _escapeDashAge == 6 ? (_aimDir * 4.2f) : step;
                    PushTrail(owner.MountedCenter);
                }
                else
                {
                    owner.velocity *= 0.82f;
                }

                owner.gravity = 0f;
                owner.fallStart = (int)(owner.position.Y / 16f);
                owner.ChangeDir(_facing);
                owner.fullRotation = 0f;

                float ef = MathHelper.Clamp(_escapeDashAge / (float)EscapeSlashDashTicks, 0f, 1f);
                _bladeAng = _aimAngle + MathHelper.Lerp(-1.9f, 2.0f, EaseOutExpo(ef)) * _facing;
                float eArm = _bladeAng - MathHelper.PiOver2;
                owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, eArm);
                owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, eArm - 0.14f * _facing);
                _lastHandWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, eArm);
                _lastFlip = _facing < 0;
                _lastDrawRot = _bladeAng + (_lastFlip ? -0.8380f : 0.8380f);
                ep.ReportActivePose(_lastHandWorld, _lastDrawRot, _lastFlip, 0.56f, 3.15f);
                if (_escapeDashAge <= 6 && _escapeDashAge % 2 == 0)
                    ep.RecordAxeAfterimage(_lastHandWorld, _lastDrawRot, _lastFlip, 0.56f, 13);
                Projectile.Center = owner.MountedCenter;

                if (_escapeDashAge >= EscapeSlashDashTicks)
                    Projectile.Kill();
                return;
            }

            // ФАЗА 3Б: ВЗРЫВ DIVE SLAM -> автоматический переход в рывок-рассечение к ближайшей безопасной точке!
            if (_diveExploded)
            {
                _diveExplodeAge++;
                Projectile.timeLeft = EscapeSlashDashTicks + 6;
                Projectile.Center = _diveExplosionWorld;

                if (_diveExplodeAge >= DiveExplodeBeatTicks)
                {
                    _escapeDashStarted = true;
                    _escapeDashAge = 0;
                    _escapeDashStart = owner.MountedCenter;
                    Vector2 prefDir = Projectile.owner == Main.myPlayer
                        ? (Main.MouseWorld - _escapeDashStart).SafeNormalize(new Vector2(-_facing, -0.35f))
                        : new Vector2(-_facing, -0.35f);

                    _escapeDashEnd = SafeCombatPositionFinder.FindNearestSafeEscapePoint(
                        owner, _escapeDashStart, minDist: 195f, maxDist: 365f, preferredDir: prefDir
                    );
                    _aimDir = (_escapeDashEnd - _escapeDashStart).SafeNormalize(prefDir);
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                    _dashTrailCount = 0;

                    Projectile.ResetLocalNPCHitImmunity();
                    Projectile.localNPCHitCooldown = -1;

                    ElysianAfterglowSystem.EmitRiftCut(_escapeDashStart, _escapeDashEnd, maxAge: 26);
                    ElysianAfterglowSystem.EmitSlash(_escapeDashStart, 355f, _aimAngle + _facing * 1.4f, _facing, 4.0f, _aimAngle, 0.36f, 0.90f, 1.0f, 16);

                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.16f, Volume = 0.96f }, _escapeDashEnd);
                        SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.25f, Volume = 0.85f }, _escapeDashEnd);
                        EffectDrawing.SpawnParallaxNeedleWave(_escapeDashStart, 22, 12f, 48f, SolarOrange, HolyCore, 0.89f, 7, 16, 1.44f, coneAngle: _aimAngle, coneSpread: 1.0f);
                        EffectDrawing.SpawnParallaxNeedleWave(_escapeDashEnd, 20, 11f, 44f, SolarOrange, SolarGold, 0.89f, 7, 15, 1.38f);
                        if (Projectile.owner == Main.myPlayer)
                            CombatText.NewText(owner.Hitbox, HolyCore, "SAFE SEVERANCE!", dramatic: false);
                    }
                }
                return;
            }

            // ФАЗА 3А: 360° САЛЬТО-РЫВОК ВНИЗ
            if (_diveStarted)
            {
                _diveAge++;
                Projectile.timeLeft = DiveExplodeBeatTicks + EscapeSlashDashTicks + 6;
                float dt = MathHelper.Clamp(_diveAge / (float)DiveSlamMaxTicks, 0f, 1f);
                var res = MeleeMotionHelper.SafeStepMove(owner, _diveDir * 24f, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
                owner.velocity = _diveDir * 16f;
                owner.gravity = 0f;
                owner.fallStart = (int)(owner.position.Y / 16f);
                owner.ChangeDir(_facing);
                PushTrail(owner.MountedCenter);

                float diveSpin = _facing * MathHelper.TwoPi * 2.25f * dt;
                _bladeAng = diveSpin;
                ep.ReportSomersaultRotation(diveSpin);

                float dArm = _bladeAng - MathHelper.PiOver2;
                owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, dArm);
                owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, dArm - 0.14f * _facing);
                _lastHandWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, dArm);
                _lastFlip = _facing < 0;
                _lastDrawRot = _bladeAng + (_lastFlip ? -0.8380f : 0.8380f);
                ep.ReportActivePose(_lastHandWorld, _lastDrawRot, _lastFlip, 0.56f, 3.15f);
                Projectile.Center = owner.MountedCenter;

                if (_diveAge % 4 == 0 && !Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.05f + dt * 0.25f, Volume = 0.88f }, owner.MountedCenter);

                if (((res.HitWallY || res.HitWallX || res.ActualDelta.LengthSquared() < 4f) && _diveAge >= 4) || _diveAge >= DiveSlamMaxTicks)
                    DetonateUppercutDive(owner);
                return;
            }

            if (_age == 1)
            {
                Vector2 from = owner.MountedCenter;
                NPC? bossOrEnemy = ElysianTargetHelper.FindPriorityTarget(from, 1150f);
                Vector2 desiredSpot;
                if (bossOrEnemy != null)
                {
                    int sideSign = from.X >= bossOrEnemy.Center.X ? 1 : -1;
                    float horizOffset = Math.Clamp(bossOrEnemy.width * 0.55f + 78f, 105f, 185f);
                    float vertOffset = Math.Clamp(bossOrEnemy.height * 0.50f + 92f, 115f, 195f);
                    desiredSpot = bossOrEnemy.Center + new Vector2(sideSign * horizOffset, vertOffset);
                    _facing = -sideSign;
                }
                else
                {
                    desiredSpot = from + new Vector2(_facing * 45f, 210f);
                }

                Vector2 safeSpot = SafeCombatPositionFinder.FindSafeTileCenter(owner, desiredSpot);
                owner.position = MeleeMotionHelper.ClampToWorld(safeSpot - owner.Size * 0.5f, owner.width, owner.height);
                owner.velocity = new Vector2(_facing * 2.5f, -4.5f);
                owner.fallStart = (int)(owner.position.Y / 16f);
                SpawnTeleportVfx(from, safeSpot, enhanced: false);
            }

            owner.ChangeDir(_facing);
            if (_age < 9)
            {
                Projectile.timeLeft = 40;
                float c = _age / 8f;
                float fwd = _facing > 0 ? 0f : MathHelper.Pi;
                float crouch = fwd + MathHelper.Lerp(1.65f, 2.20f, c) * _facing;
                float arm = crouch - MathHelper.PiOver2;
                owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, arm);
                ep.ReportActivePose(owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, arm), crouch + (_facing > 0 ? -0.8380f : 0.8380f), _facing > 0, 0.52f, 2.65f);
                Projectile.Center = owner.MountedCenter;
                return;
            }

            if (_age >= 22)
                ep.NotifyUppercutDiveAvailable(4);

            if (_age <= TwinUppercutBaseEnd)
            {
                Projectile.timeLeft = 24;
                bool second = _age >= 24;
                int localAge = second ? (_age - 24) : (_age - 9);
                if (localAge == 0)
                {
                    Projectile.ResetLocalNPCHitImmunity();
                    owner.velocity = new Vector2(_facing * 5.2f, second ? -10.8f : -9.4f);
                    owner.fallStart = (int)(owner.position.Y / 16f);
                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = second ? -0.34f : -0.22f, Volume = 1.0f }, owner.MountedCenter);
                        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.28f, Volume = 0.74f }, owner.MountedCenter);
                        EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + new Vector2(_facing * 44f, 0f), 26, 13f, 52f, SolarOrange, SolarGold, 0.89f, 8, 18, 1.50f, coneAngle: -MathHelper.PiOver2 + _facing * 0.4f, coneSpread: 1.3f);
                        if (Projectile.owner == Main.myPlayer)
                            Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, -Vector2.UnitY, second ? 8.0f : 6.0f, 11f, 10, 1350f));
                    }
                }

                float ut = MathHelper.Clamp(localAge / 15f, 0f, 1f);
                float fwdU = _facing > 0 ? 0f : MathHelper.Pi;
                _swingDir = -_facing;
                _sweptRad = 4.25f * EaseOutExpo(ut);
                _bladeAng = (fwdU + 2.05f * _facing) + _swingDir * _sweptRad;

                if (localAge == 14 && !Main.dedServ)
                    ElysianAfterglowSystem.EmitSlash(owner.MountedCenter + new Vector2(_facing * 38f, -12f), 445f, _bladeAng, _swingDir, 4.05f, 0f, 0.94f, 0.84f, 1.0f, 16);

                float uArm = _bladeAng - MathHelper.PiOver2;
                owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, uArm);
                owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, uArm - 0.14f * _facing);
                bool uFlip = _swingDir < 0;
                ep.ReportActivePose(owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, uArm), _bladeAng + (uFlip ? -0.8380f : 0.8380f), uFlip, 0.56f, 3.05f);
                Projectile.Center = owner.MountedCenter;
                return;
            }

            owner.velocity *= 0.82f;
            owner.gravity = 0f;
            Projectile.timeLeft = Math.Max(1, UppercutGraceEnd - _age + 1);
            Projectile.Center = owner.MountedCenter;

            if (_diveQueued)
            {
                _diveStarted = true;
                _diveAge = 0;
                _dashTrailCount = 0;
                Projectile.ResetLocalNPCHitImmunity();
                Projectile.localNPCHitCooldown = 6;

                float dxBias = Projectile.owner == Main.myPlayer
                    ? Math.Clamp((Main.MouseWorld.X - owner.MountedCenter.X) / 360f, -0.52f, 0.52f)
                    : _facing * 0.25f;
                _diveDir = Vector2.Normalize(new Vector2(dxBias, 1.0f));
                _facing = dxBias >= 0f ? 1 : -1;

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.22f, Volume = 0.96f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 22, 12f, 46f, SolarOrange, SolarGold, 0.89f, 7, 16, 1.42f);
                }
                return;
            }

            if (_age >= UppercutGraceEnd)
                Projectile.Kill();
            return;
        }

        // =====================================================================
        // ВЕТКА 3 (BLITZ, КД 16с):
        // - АВТО-АИМ в ближайшего врага (приоритет босс)
        // - Контакт-иммун + 70% снижение урона от снарядов
        // - В конце КАЖДОГО из 8 ударов телепортируется в ближайшую БЕЗОПАСНУЮ точку, где достаёт до босса!
        // =====================================================================
        if (BranchIndex == ElysianSunbreakerPlayer.BranchEightHoriz)
        {
            Projectile.timeLeft = Math.Max(1, EightBlitzTotalTicks - _age + 1);
            ep.KeepCombatProtection(contactImmuneTicks: 8, projDrTicks: 8, projDrRatio: 0.70f);
            ep.KeepBlitzAfterimages(8);

            NPC? prioTarget = ElysianTargetHelper.FindPriorityTarget(owner.MountedCenter, 1500f);

            if (_age == 1)
            {
                Vector2 from = owner.MountedCenter;
                Vector2 initSpot = prioTarget != null
                    ? SafeCombatPositionFinder.FindSafeStrikePointAroundTarget(owner, prioTarget, minReachPx: 145f, maxReachPx: 330f, minMoveFromCurrentPx: 40f)
                    : SafeCombatPositionFinder.FindSafeTileCenter(owner, from - _aimDir * 165f);

                owner.position = MeleeMotionHelper.ClampToWorld(initSpot - owner.Size * 0.5f, owner.width, owner.height);
                owner.velocity = Vector2.Zero;
                owner.fallStart = (int)(owner.position.Y / 16f);
                SpawnTeleportVfx(from, initSpot, enhanced: false);
            }

            // Живой авто-аим в босса/врага (или в курсор, если врагов нет)
            if (prioTarget != null)
            {
                Vector2 toT = prioTarget.Center - owner.MountedCenter;
                if (toT.LengthSquared() > 16f)
                {
                    _aimDir = Vector2.Normalize(toT);
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                }
            }
            else if (Projectile.owner == Main.myPlayer)
            {
                Vector2 toCursor = Main.MouseWorld - owner.MountedCenter;
                if (toCursor.LengthSquared() > 24f * 24f)
                {
                    _aimDir = Vector2.Normalize(toCursor);
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                }
            }

            owner.ChangeDir(_facing);
            if (_age < 7)
            {
                owner.velocity *= 0.85f;
                owner.gravity = 0f;
                Projectile.Center = owner.MountedCenter;
                return;
            }

            int blitzAge = _age - 7;
            owner.gravity = 0f;
            owner.fallStart = (int)(owner.position.Y / 16f);

            // Если нет врага — летим вперёд по курсору; если есть цель — переносимся по безопасным точкам вокруг неё!
            if (prioTarget == null)
            {
                MeleeMotionHelper.SafeStepMove(owner, _aimDir * 10.5f, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
                owner.velocity = _aimDir * 9.0f;
            }
            else
            {
                owner.velocity *= 0.72f;
            }
            PushTrail(owner.MountedCenter);

            // Выброс испепеляющего солнечного пламени на каждом тике BLITZ!
            if (!Main.dedServ)
            {
                for (int f = 0; f < 4; f++)
                {
                    Vector2 flamePos = owner.MountedCenter + _aimDir * Main.rand.NextFloat(16f, 150f) + Main.rand.NextVector2Circular(34f, 34f);
                    Vector2 flameVel = _aimDir.RotatedBy(Main.rand.NextFloat(-0.60f, 0.60f)) * Main.rand.NextFloat(11f, 24f) + new Vector2(0f, Main.rand.NextFloat(-3.5f, 1.5f));
                    ParticleSystemStyle fst = (f % 3) switch
                    {
                        0 => EffectDrawing.ElysianSolarFirePlumeParticle,
                        1 => EffectDrawing.ElysianEmberFlakeParticle,
                        _ => EffectDrawing.ElysianHolyNeedleParticle
                    };
                    ParticleSystem.Spawn(fst, flamePos, flameVel, scaleMult: Main.rand.NextFloat(0.85f, 1.62f), lifetimeOverride: Main.rand.Next(13, 21));
                }
            }

            int beat = Math.Clamp((blitzAge * 8) / 37, 0, 7);
            float beatFrac = ((blitzAge * 8f) / 37f) - beat;
            if (beat != _subBeatIndex || blitzAge == 0)
            {
                // В конце каждого предыдущего удара (beat >= 1) телепортируемся в БЛИЖАЙШУЮ безопасную точку в радиусе удара до босса!
                if (beat > 0 && prioTarget != null)
                {
                    Vector2 prevPos = owner.MountedCenter;
                    Vector2 nextSafe = SafeCombatPositionFinder.FindSafeStrikePointAroundTarget(
                        owner, prioTarget, minReachPx: 145f, maxReachPx: 335f, minMoveFromCurrentPx: 76f
                    );
                    owner.position = MeleeMotionHelper.ClampToWorld(nextSafe - owner.Size * 0.5f, owner.width, owner.height);
                    owner.velocity = Vector2.Zero;
                    PushTrail(owner.MountedCenter);

                    // Мгновенно перенаводим аим строго на босса с новой безопасной позиции!
                    Vector2 reAim = (prioTarget.Center - owner.MountedCenter).SafeNormalize(_aimDir);
                    _aimDir = reAim;
                    _aimAngle = _aimDir.ToRotation();
                    _facing = _aimDir.X >= 0f ? 1 : -1;
                    owner.ChangeDir(_facing);

                    SpawnTeleportVfx(prevPos, nextSafe, enhanced: false);
                }

                _subBeatIndex = beat;
                Projectile.ResetLocalNPCHitImmunity();
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.18f + beat * 0.055f, Volume = 0.96f }, owner.MountedCenter);
                    if (beat % 2 == 0)
                        SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.05f + beat * 0.04f, Volume = 0.56f }, owner.MountedCenter);

                    int sDir = (beat % 2 == 0) ? _facing : -_facing;
                    float tilt = (beat % 2 == 0 ? 0.10f : -0.10f) * _facing;
                    ElysianAfterglowSystem.EmitSlash(owner.MountedCenter + _aimDir * 48f, 425f, _aimAngle + sDir * 1.45f, sDir, 3.70f, _aimAngle + tilt, 0.30f, 0.86f, 1.0f, 15);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter + _aimDir * 68f, 14, 13f, 48f, SolarOrange, SolarGold, 0.89f, 6, 14, 1.38f, coneAngle: _aimAngle, coneSpread: 1.0f);
                    if (Projectile.owner == Main.myPlayer && beat % 2 == 0)
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(owner.MountedCenter, _aimDir, 5.2f, 11f, 7, 1150f));
                }
            }

            _swingDir = (beat % 2 == 0) ? _facing : -_facing;
            _sweptRad = 3.85f * EaseOutExpo(beatFrac);
            _bladeAng = (_aimAngle - 1.92f * _swingDir) + _swingDir * _sweptRad;

            float visA = MathF.Atan2(MathF.Sin(_bladeAng - _aimAngle) * 0.30f, MathF.Cos(_bladeAng - _aimAngle)) + _aimAngle;
            float bArm = visA - MathHelper.PiOver2;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, bArm);
            owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, bArm - 0.14f * _facing);
            bool bFlip = _swingDir < 0;
            Vector2 bHandPos = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, bArm);
            float bDrawRot = visA + (bFlip ? -0.8380f : 0.8380f);
            ep.ReportActivePose(bHandPos, bDrawRot, bFlip, 0.55f, 3.05f);
            if (blitzAge % 2 == 0)
                ep.RecordAxeAfterimage(bHandPos, bDrawRot, bFlip, 0.55f, maxAge: 14);
            Projectile.Center = owner.MountedCenter;

            if (_age >= EightBlitzTotalTicks)
            {
                Vector2 markedArea = prioTarget != null ? prioTarget.Center : (owner.MountedCenter + _aimDir * 44f);
                Vector2 retreatDest = SafeCombatPositionFinder.FindNearestSafeEscapePoint(owner, owner.MountedCenter, 145f, 240f, -_aimDir);
                owner.position = MeleeMotionHelper.ClampToWorld(retreatDest - owner.Size * 0.5f, owner.width, owner.height);
                owner.velocity = -_aimDir * 3.5f + new Vector2(0f, -1.8f);
                owner.fallStart = (int)(owner.position.Y / 16f);

                ElysianAfterglowSystem.EmitAreaMark(markedArea, radiusPx: 195f, maxAge: 110);
                SpawnTeleportVfx(markedArea, retreatDest, enhanced: false);
                if (!Main.dedServ && Projectile.owner == Main.myPlayer)
                    Main.instance.CameraModifiers.Add(new PunchCameraModifier(markedArea, -_aimDir, 6.2f, 11f, 9, 1300f));

                Projectile.Kill();
            }
            return;
        }

        // =====================================================================
        // ВЕТКА 4 (SPIN, КД 25с):
        // - Быстрее на 0.2с (-12 тиков), +20% радиус (366px!),
        // - Сверхбыстрое сальто внутри прокрута, выбросы ParallaxNeedle, эффектнейшая телепортация!
        // =====================================================================
        Projectile.timeLeft = Math.Max(1, UltFinalCutTotalTicks - _age + 1);
        ep.KeepCombatProtection(contactImmuneTicks: 10, fullImmuneTicks: 10);
        owner.gravity = 0f;
        owner.fallStart = (int)(owner.position.Y / 16f);

        // Фаза 1 (1..14t): сверхбыстрая раскрутка сальто на месте с лучами WeaponGlowRays
        if (_age <= UltWindupTicks)
        {
            float w01 = _age / (float)UltWindupTicks;
            owner.velocity *= 0.78f;
            float spinW = _facing * MathHelper.TwoPi * 4.5f * w01;
            _bladeAng = spinW;
            ep.ReportSomersaultRotation(spinW);

            if (_age == 1 && !Main.dedServ)
                SoundEngine.PlaySound(SoundID.Item15 with { Pitch = -0.10f, Volume = 0.94f }, owner.MountedCenter);

            if (_age == UltWindupTicks)
            {
                NPC? boss = ElysianTargetHelper.FindPriorityTarget(owner.MountedCenter, 1650f);
                _ultBossCenter = boss != null ? boss.Center : (owner.MountedCenter + _aimDir * 380f);
                Vector2 dirThrough = (_ultBossCenter - owner.MountedCenter).SafeNormalize(_aimDir);
                _ultDashTarget = SafeCombatPositionFinder.FindSafeTileCenter(owner, _ultBossCenter + dirThrough * 260f);
                _facing = dirThrough.X >= 0f ? 1 : -1;
                _dashTrailCount = 0;

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.18f, Volume = 1.0f }, owner.MountedCenter);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.30f, Volume = 1.0f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 34, 14f, 62f, SolarOrange, HolyCore, 0.89f, 9, 20, 1.58f);
                    if (Projectile.owner == Main.myPlayer)
                        WeaponScreenEffectSystem.TriggerFisheye(owner, owner.MountedCenter, -0.32f, 0.84f, 0.14f, owner.HeldItem, 0.92f);
                }
            }
        }
        // Фаза 2 (15..39t): резкий дэш через босса в сверхбыстром сальто + выбросы ParallaxNeedle!
        else if (_age <= UltDash1End)
        {
            int rem = Math.Max(1, UltDash1End - _age + 1);
            Vector2 step = (_ultDashTarget - owner.MountedCenter) / rem;
            MeleeMotionHelper.SafeStepMove(owner, step, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = step;
            PushTrail(owner.MountedCenter);

            // Очень быстрое сальто внутри SPIN!
            float spinD1 = _facing * MathHelper.TwoPi * (4.5f + (_age - UltWindupTicks) * 0.58f);
            _bladeAng = spinD1;
            ep.ReportSomersaultRotation(spinD1);

            if ((_age - UltWindupTicks) % 6 == 0 && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.08f, Volume = 0.90f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 22, 13f, 54f, SolarOrange, SolarGold, 0.89f, 8, 17, 1.46f);
            }

            if (_age == UltDash1End)
            {
                NPC? boss = ElysianTargetHelper.FindPriorityTarget(owner.MountedCenter, 1650f);
                if (boss != null)
                    _ultBossCenter = boss.Center;

                Vector2 fromNow = owner.MountedCenter;
                Vector2 cornerDir = (fromNow - _ultBossCenter).SafeNormalize(Vector2.UnitX).RotatedBy(_facing * 2.02f);
                Vector2 cornerDest = SafeCombatPositionFinder.FindSafeTileCenter(owner, _ultBossCenter + cornerDir * 355f);
                owner.position = MeleeMotionHelper.ClampToWorld(cornerDest - owner.Size * 0.5f, owner.width, owner.height);
                owner.velocity = Vector2.Zero;
                _dashTrailCount = 0;
                SpawnTeleportVfx(fromNow, cornerDest, enhanced: true); // Эффектнейшая телепортация!
            }
        }
        // Фаза 3 (40..53t): зарядка сверхбыстрым сальто в другом углу!
        else if (_age <= UltCornerEnd)
        {
            owner.velocity *= 0.72f;
            float spinC = -_facing * MathHelper.TwoPi * ((_age - UltDash1End) * 0.52f);
            _bladeAng = spinC;
            ep.ReportSomersaultRotation(spinC);
            if (_age == UltCornerEnd)
            {
                _facing = _originStartWorld.X >= owner.MountedCenter.X ? 1 : -1;
                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item119 with { Pitch = 0.28f, Volume = 1.0f }, owner.MountedCenter);
                    EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 32, 14f, 60f, SolarGold, HolyCore, 0.89f, 9, 19, 1.56f);
                }
            }
        }
        // Фаза 4 (54..79t): возвратный прокрут в сверхбыстром сальто + выбросы ParallaxNeedle!
        else if (_age < UltReturnEnd)
        {
            int rem = Math.Max(1, UltReturnEnd - _age);
            Vector2 step = (_originStartWorld - owner.MountedCenter) / rem;
            MeleeMotionHelper.SafeStepMove(owner, step, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = step;
            PushTrail(owner.MountedCenter);

            float spinD2 = -_facing * MathHelper.TwoPi * ((_age - UltCornerEnd) * 0.62f);
            _bladeAng = spinD2;
            ep.ReportSomersaultRotation(spinD2);

            if ((_age - UltCornerEnd) % 6 == 0 && !Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.16f, Volume = 0.90f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 22, 13f, 54f, SolarOrange, HolyCore, 0.89f, 8, 17, 1.46f);
            }
        }
        // Фаза 5 (80..102t): ФИНАЛЬНЫЙ РАЗРЕЗ ДО КУРСОРА ИГРОКА!
        else
        {
            if (!_finalCutStarted)
            {
                _finalCutStarted = true;
                Vector2 safeOrigin = SafeCombatPositionFinder.FindSafeTileCenter(owner, _originStartWorld);
                owner.position = MeleeMotionHelper.ClampToWorld(safeOrigin - owner.Size * 0.5f, owner.width, owner.height);
                _finalCutStartWorld = owner.MountedCenter;

                Vector2 cursorTarget = Projectile.owner == Main.myPlayer
                    ? Main.MouseWorld
                    : (_finalCutStartWorld + _aimDir * 440f);
                Vector2 toCur = cursorTarget - _finalCutStartWorld;
                float cDist = toCur.Length();
                Vector2 dirCut = cDist > 12f ? (toCur / cDist) : _aimDir;
                Vector2 clampedEnd = _finalCutStartWorld + dirCut * Math.Clamp(cDist, 160f, 680f);
                _finalCutEndWorld = SafeCombatPositionFinder.FindSafeTileCenter(owner, clampedEnd);

                _aimDir = (_finalCutEndWorld - _finalCutStartWorld).SafeNormalize(dirCut);
                _aimAngle = _aimDir.ToRotation();
                _facing = _aimDir.X >= 0f ? 1 : -1;
                _dashTrailCount = 0;

                Projectile.ResetLocalNPCHitImmunity();
                Projectile.localNPCHitCooldown = -1;

                ElysianAfterglowSystem.EmitRiftCut(_finalCutStartWorld, _finalCutEndWorld, maxAge: 36);
                ElysianAfterglowSystem.EmitSlash(_finalCutEndWorld, 480f, _aimAngle + _facing * 1.55f, _facing, 4.45f, _aimAngle, 0.42f, 0.96f, 1.0f, 20);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item122 with { Pitch = 0.12f, Volume = 1.0f }, _finalCutEndWorld);
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.35f, Volume = 1.0f }, _finalCutEndWorld);
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = -0.20f, Volume = 0.95f }, _finalCutEndWorld);
                    EffectDrawing.SpawnParallaxNeedleWave(_finalCutEndWorld, 52, 15f, 68f, SolarOrange, HolyCore, 0.89f, 10, 22, 1.72f);
                    ParticleSystem.SpawnBurst(EffectDrawing.ElysianSolarFirePlumeParticle, _finalCutEndWorld, 28, 6f, 26f, 0.92f, 1.78f);
                    ParticleSystem.SpawnBurst(EffectDrawing.ElysianEmberFlakeParticle, _finalCutEndWorld, 20, 5.5f, 22f, 0.88f, 1.58f);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        CombatText.NewText(owner.Hitbox, HolyCore, "✦ ELYSIAN SEVERANCE! ✦", dramatic: true);
                        WeaponScreenEffectSystem.TriggerFisheye(owner, _finalCutEndWorld, -0.36f, 0.86f, 0.16f, owner.HeldItem, 0.96f);
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(_finalCutEndWorld, _aimDir, 11.2f, 12f, 15, 1900f));
                    }
                }
            }

            if (_age <= UltFinalCutDashEnd)
            {
                int rem = Math.Max(1, UltFinalCutDashEnd - _age + 1);
                Vector2 step = (_finalCutEndWorld - owner.MountedCenter) / rem;
                MeleeMotionHelper.SafeStepMove(owner, step, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
                owner.velocity = _age == UltFinalCutDashEnd ? (_aimDir * 4.5f) : step;
                PushTrail(owner.MountedCenter);
            }
            else
            {
                owner.velocity *= 0.80f;
            }

            float cutFrac = MathHelper.Clamp((_age - UltReturnEnd) / (float)(UltFinalCutTotalTicks - UltReturnEnd), 0f, 1f);
            _bladeAng = _aimAngle + MathHelper.Lerp(-2.0f, 2.2f, EaseOutExpo(cutFrac)) * _facing;
            owner.fullRotation = 0f;

            if (_age >= UltFinalCutTotalTicks)
                Projectile.Kill();
        }

        owner.ChangeDir(_facing);
        float ultArm = _bladeAng - MathHelper.PiOver2;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, ultArm);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, ultArm - 0.14f * _facing);
        _lastHandWorld = owner.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, ultArm);
        _lastFlip = _facing < 0;
        _lastDrawRot = _bladeAng + (_lastFlip ? -0.8380f : 0.8380f);
        ep.ReportActivePose(_lastHandWorld, _lastDrawRot, _lastFlip, scale: 0.57f, glow: 3.25f);
        if (_age > UltWindupTicks)
        {
            ep.KeepBlitzAfterimages(6);
            if (_age % 2 == 0)
                ep.RecordAxeAfterimage(_lastHandWorld, _lastDrawRot, _lastFlip, 0.57f, maxAge: 12);
        }
        Projectile.Center = owner.MountedCenter;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Vector2 center = owner.MountedCenter;
        float time = Main.GlobalTimeWrappedHourly;

        // Эффектная телепортация (усиленный режим для SPIN с шоквейвом, SapphireRays и двойной солнечной дугой!)
        int maxWarpAge = _warpWasEnhanced ? 20 : 14;
        if (_warpFlashAge <= maxWarpAge)
        {
            float wp = _warpFlashAge / (float)maxWarpAge;
            float wf = 1f - wp * wp;
            EffectDrawing.Draw3DGyroscopeQuad(Main.spriteBatch, EffectDrawing.GetMagicSeal(MagicSealStyle.AlchemicalTransmutation), _warpFromWorld, MathHelper.Lerp(_warpWasEnhanced ? 155f : 105f, 34f, wp), time * 7f, 0f, 0f, 0f, SolarOrange * (0.85f * wf), additive: true);
            EffectDrawing.Draw3DGyroscopeQuad(Main.spriteBatch, EffectDrawing.GetMagicSeal(MagicSealStyle.CelestialOccult), _warpToWorld, MathHelper.Lerp(52f, _warpWasEnhanced ? 220f : 148f, wp), -time * 8f, 0f, 0f, 0f, SolarGold * (0.94f * wf), additive: true);
            EffectDrawing.DrawUltraHDLightning(Main.spriteBatch, _warpFromWorld - Main.screenPosition, _warpToWorld - Main.screenPosition, seed: MathF.Floor(time * 26f) * 5.3f + Projectile.identity, thicknessPx: (_warpWasEnhanced ? 4.6f : 3.4f) * wf, maxDisplacementPx: _warpWasEnhanced ? 32f : 22f, opacity: 0.94f * wf, darkShadowColor: DeepCrimson, primaryGlowColor: SolarOrange, coreColor: HolyCore, spawnBranches: true);
            if (_warpWasEnhanced)
            {
                EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _warpToWorld, wp, in SpinWarpShockwave, opacity: 1.05f);
                EffectDrawing.DrawSapphireRays(Main.spriteBatch, _warpToWorld - Main.screenPosition, MathHelper.Lerp(110f, 320f, wp), time * 4.5f, DeepCrimson, SolarOrange, HolyCore, 1.05f * wf, 1.60f, 0.16f);
                EffectDrawing.DrawSharpCrossFlare(_warpToWorld - Main.screenPosition, (_warpToWorld - _warpFromWorld).ToRotation(), wp, 340f, 20f, DeepCrimson, SolarGold, HolyCore, 0.92f * wf, 0.72f);
            }
        }

        if (_dashTrailCount >= 3)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _dashTrail[0], _dashTrail.AsSpan(1, _dashTrailCount - 1),
                BranchIndex == ElysianSunbreakerPlayer.BranchUltimateSpin ? 72f : 44f,
                DeepCrimson, SolarOrange, SolarGold, 0.88f, 0.65f
            );
        }

        // 1. Ветка 0 (CRESC): расширенный прокрут 285px (+100px!) + периодические 375px взрывы на каждом 360° + финальный рывок к курсору!
        if (BranchIndex == ElysianSunbreakerPlayer.BranchCrescentFlight)
        {
            if (_crescentBlastAge <= 14)
            {
                float bp = _crescentBlastAge / 14f;
                float bf = 1f - bp * bp;
                EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _crescentBlastWorld, bp, in CrescentPulseWave, opacity: 0.92f);
                EffectDrawing.DrawSharpCrossFlare(_crescentBlastWorld - Main.screenPosition, time * 2.5f, bp, 290f, 16f, DeepCrimson, SolarGold, HolyCore, 0.82f * bf, 0.62f);
            }

            if (_crescentEndDashStarted)
            {
                float dp = MathHelper.Clamp((_age - CrescentSpinTicks) / (float)CrescentEndDashTicks, 0f, 1f);
                float df = 1f - dp * dp;
                EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _crescentDashEnd, dp, in DiveExplosionWave, opacity: 0.96f);
                EffectDrawing.DrawSharpCrossFlare(_crescentDashEnd - Main.screenPosition, _aimAngle, dp, 380f, 22f, DeepCrimson, SolarOrange, HolyCore, 0.94f * df, 0.68f);
                return false;
            }

            float env = MathF.Sin(MathHelper.Clamp(_age / (float)CrescentSpinTicks, 0f, 1f) * MathHelper.Pi);
            EffectDrawing.DrawElysianGreataxeSlash(Main.spriteBatch, center, 285f, _bladeAng, _facing, 5.5f, 0f, 0.94f, MathF.Max(0.40f, env) * 0.92f, 1.0f, Projectile.identity * 4.3f);
            EffectDrawing.DrawElysianGreataxeSlash(Main.spriteBatch, center, 240f, -_bladeAng * 1.15f, -_facing, 4.9f, 0.35f, 0.72f, MathF.Max(0.32f, env) * 0.66f, 1.0f, Projectile.identity * 9.7f);
            Texture2D glTex = EffectDrawing.Texture(ElysianSunbreaker.GlowAssetPath).Value;
            Vector2 gOrig = new(68f, _lastFlip ? (glTex.Height - 176f) : 176f);
            EffectDrawing.DrawWeaponGlowRays(
                Main.spriteBatch, glTex, _lastHandWorld, _lastDrawRot, gOrig, 0.54f,
                _lastFlip ? SpriteEffects.FlipVertically : SpriteEffects.None,
                new Vector2(0.653f, 0.237f), 0.60f, DeepCrimson, SolarOrange, HolyCore,
                padScale: 2.40f, rayLength: 0.54f, rayDensity: 12f, intensity: 1.25f
            );
            return false;
        }

        // 2. Ветка 1 (UPP + Dive Slam + Взрыв + Безопасный рывок-рассечение!)
        if (BranchIndex == ElysianSunbreakerPlayer.BranchTwinUppercuts)
        {
            if (_diveExploded)
            {
                float ep01 = MathHelper.Clamp((_diveExplodeAge + _escapeDashAge) / 16f, 0f, 1f);
                if (ep01 < 1f)
                {
                    float ef = 1f - ep01 * ep01;
                    EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _diveExplosionWorld, ep01, in DiveExplosionWave, opacity: 1.12f);
                    EffectDrawing.DrawSapphireRays(Main.spriteBatch, _diveExplosionWorld - Main.screenPosition, MathHelper.Lerp(120f, 360f, ep01), time * 3.8f, DeepCrimson, SolarOrange, HolyCore, 1.08f * ef, 1.60f, 0.16f);
                }
            }

            if (_escapeDashStarted)
            {
                float fp = MathHelper.Clamp(_escapeDashAge / (float)EscapeSlashDashTicks, 0f, 1f);
                float ff = 1f - fp * fp;
                EffectDrawing.DrawSharpCrossFlare(_escapeDashEnd - Main.screenPosition, _aimAngle, fp, 320f, 18f, DeepCrimson, SolarGold, HolyCore, 0.90f * ff, 0.64f);
                return false;
            }

            if (_diveExploded)
                return false;

            if (_diveStarted)
            {
                EffectDrawing.DrawElysianGreataxeSlash(Main.spriteBatch, center, 230f, _bladeAng, _facing, 5.75f, 0f, 0.94f, 0.96f, 1.0f, Projectile.identity * 7.1f);
                EffectDrawing.DrawElysianGreataxeSlash(Main.spriteBatch, center, 195f, -_bladeAng, -_facing, 5.10f, 0.45f, 0.72f, 0.74f, 1.0f, Projectile.identity * 13.3f);
                return false;
            }

            if (_age < 9 || _age > TwinUppercutBaseEnd)
                return false;

            int localAge = _age >= 24 ? (_age - 24) : (_age - 9);
            float ut = MathHelper.Clamp(localAge / 15f, 0f, 1f);
            float env = MathF.Sin(ut * MathHelper.Pi);
            Vector2 pivot = center + new Vector2(_facing * 38f, -12f);

            EffectDrawing.DrawElysianGreataxeSlash(Main.spriteBatch, pivot, 445f, _bladeAng, _swingDir, Math.Clamp(_sweptRad * 0.94f, 0.35f, 4.15f), 0f, 0.94f, env * 0.98f, 1.0f, Projectile.identity * 5.9f + (_age >= 24 ? 11f : 0f));
            EffectDrawing.DrawElysianGreataxeSlash(Main.spriteBatch, pivot, 385f, _bladeAng - _swingDir * 0.14f, _swingDir, Math.Clamp(_sweptRad * 0.80f, 0.30f, 3.60f), 0f, 0.94f, env * 0.65f, 1.0f, Projectile.identity * 14.1f);

            Vector2 tip = pivot + _bladeAng.ToRotationVector2() * 415f;
            Vector2 mid = pivot + (_bladeAng - _swingDir * 1.35f).ToRotationVector2() * 395f;
            EffectDrawing.DrawUltraHDLightning(Main.spriteBatch, mid - Main.screenPosition, tip - Main.screenPosition, seed: MathF.Floor(time * 26f) * 6.3f + Projectile.identity, thicknessPx: 3.2f * env, maxDisplacementPx: 24f, opacity: 0.94f * env, darkShadowColor: DeepCrimson, primaryGlowColor: SolarGold, coreColor: HolyCore, spawnBranches: true);
            EffectDrawing.DrawSharpCrossFlare(tip - Main.screenPosition, _bladeAng, 0.18f, 290f * env, 18f, DeepCrimson, SolarOrange, HolyCore, 0.94f * env, 0.64f);
            return false;
        }

        // 3. Ветка 2 (BLITZ)
        if (BranchIndex == ElysianSunbreakerPlayer.BranchEightHoriz)
        {
            if (_age < 7)
                return false;
            Vector2 pivot = center + _aimDir * 48f;
            float tilt = (_subBeatIndex % 2 == 0 ? 0.10f : -0.10f) * _facing;
            EffectDrawing.DrawElysianGreataxeSlash(Main.spriteBatch, pivot, 425f, _bladeAng, _swingDir, 3.90f, _aimAngle + tilt, 0.30f, 0.96f, 1.0f, Projectile.identity * 6.3f + _subBeatIndex * 5.7f);
            EffectDrawing.DrawUltraHDLightning(Main.spriteBatch, (pivot - _aimDir * 40f) - Main.screenPosition, (pivot + _aimDir * 370f) - Main.screenPosition, seed: MathF.Floor(time * 28f) * 5.1f + _subBeatIndex * 9.3f, thicknessPx: 2.8f, maxDisplacementPx: 24f, opacity: 0.90f, darkShadowColor: DeepCrimson, primaryGlowColor: _subBeatIndex % 2 == 0 ? SolarOrange : SolarGold, coreColor: HolyCore, spawnBranches: false);
            EffectDrawing.DrawSharpCrossFlare((pivot + _aimDir * 245f) - Main.screenPosition, _aimAngle, 0.22f, 275f, 16f, DeepCrimson, SolarOrange, HolyCore, 0.88f, 0.54f);
            return false;
        }

        // 4. Ветка 3 (SPIN — расширенный на +20% 3D-вихрь!)
        if (_age <= UltWindupTicks)
        {
            float w01 = _age / (float)UltWindupTicks;
            Texture2D glowTex = EffectDrawing.Texture(ElysianSunbreaker.GlowAssetPath).Value;
            Vector2 gripOrig = new(68f, _lastFlip ? (glowTex.Height - 176f) : 176f);
            EffectDrawing.DrawWeaponGlowRays(
                Main.spriteBatch, glowTex, _lastHandWorld, _lastDrawRot, gripOrig, 0.57f,
                _lastFlip ? SpriteEffects.FlipVertically : SpriteEffects.None,
                new Vector2(0.653f, 0.237f), w01,
                DeepCrimson, SolarOrange, HolyCore,
                padScale: 2.75f, rayLength: 0.70f, rayDensity: 14f, intensity: 1.62f
            );
            EffectDrawing.Draw3DGyroscopeQuad(Main.spriteBatch, EffectDrawing.GetMagicSeal(MagicSealStyle.CelestialOccult), center, MathHelper.Lerp(205f, 60f, w01), time * 9f, 0f, 0f, 0f, SolarGold * (0.88f * w01), additive: true);
            EffectDrawing.DrawElysianGreataxeSlash(Main.spriteBatch, center, 270f, _bladeAng, _facing, 5.5f, 0f, 0.94f, 0.84f * w01, 1.0f, Projectile.identity * 3.1f);
            return false;
        }

        if (_finalCutStarted)
        {
            float fp = MathHelper.Clamp((_age - UltReturnEnd) / (float)(UltFinalCutTotalTicks - UltReturnEnd), 0f, 1f);
            float ff = 1f - fp * fp;
            EffectDrawing.DrawBurningShockwave(Main.spriteBatch, _finalCutEndWorld, fp, in FinalCutExplosionWave, opacity: 1.15f);
            EffectDrawing.DrawSapphireRays(Main.spriteBatch, _finalCutEndWorld - Main.screenPosition, MathHelper.Lerp(170f, 540f, fp), time * 4.2f, DeepCrimson, SolarOrange, HolyCore, 1.18f * ff, 1.65f, 0.16f);
            EffectDrawing.DrawSharpCrossFlare(_finalCutEndWorld - Main.screenPosition, _aimAngle, fp, 520f, 28f, DeepCrimson, SolarGold, HolyCore, 0.96f * ff, 0.72f);
            return false;
        }

        // Тройной +20% 3D-вихрь испепеляющего пламени!
        EffectDrawing.DrawElysianGreataxeSlash(Main.spriteBatch, center, 378f, _bladeAng, _facing, 5.95f, 0.20f * _facing, 0.48f, 0.96f, 1.0f, Projectile.identity * 4.7f);
        EffectDrawing.DrawElysianGreataxeSlash(Main.spriteBatch, center, 342f, -_bladeAng * 1.15f, -_facing, 5.75f, -0.56f * _facing, 0.74f, 0.86f, 1.0f, Projectile.identity * 11.3f);
        EffectDrawing.DrawElysianGreataxeSlash(Main.spriteBatch, center, 294f, _bladeAng * 1.30f + 1.4f, _facing, 5.40f, 0.85f * _facing, 0.92f, 0.72f, 1.0f, Projectile.identity * 17.9f);
        EffectDrawing.DrawSharpCrossFlare(center - Main.screenPosition, _bladeAng, 0.22f, 395f, 20f, DeepCrimson, SolarGold, HolyCore, 0.90f, 0.68f);
        return false;
    }
}
