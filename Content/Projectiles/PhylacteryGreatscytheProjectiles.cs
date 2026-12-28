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
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.ID;
using Terraria.ModLoader;

namespace helluvia01.Content.Projectiles;

/// <summary>
/// ЛКМ Косы Phylactery Greatscythe — 5-шаговое комбо (каждый удар вешает Метку Души до 10):
/// 0, 1: 4 быстрых диагональных удара, образующих двойной крест (по 2 скрещённых удара на шаг!);
/// 2:    горизонтальный 360° в 2.5D-плоскости с повышенным радиусом (~420px);
/// 3:    быстрый диагональный 360° с повышенным радиусом (~420px);
/// 4:    быстрый вертикальный 360° с повышенным радиусом (~435px)!
/// Включает живую симуляцию физического качающегося светильника-филактерии!
/// </summary>
public sealed class PhylacteryScytheComboHoldout : ModProjectile
{
    public override string Texture => PhylacteryGreatscythe.AssetPath;

    private static readonly Color AbyssInk = new(8, 8, 22);
    private static readonly Color SoulCyan = new(56, 238, 224);
    private static readonly Color SoulViolet = new(176, 98, 255);
    private static readonly Color SoulWhite = new(235, 255, 252);
    private static readonly Color ChainIronDark = new(18, 20, 30);
    private static readonly Color ChainIronAccent = new(82, 128, 148);

    private int ComboStep => (int)Projectile.ai[0]; // 0..4
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(12, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private float _prevAngle;
    private float _bladeAngle;
    private int _swingDir = 1;
    private bool _secondCrossTriggered;
    private float _firstCrossEndAngle;

    private const float CrossReachPx = 355f;   // Размашистый, эффектный и драйвовый двойной крест!
    private const float Spin360RadiusPx = 435f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1200;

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
        Projectile.timeLeft = 22;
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
        Vector2 pivot = owner.MountedCenter;

        if (ComboStep <= 1)
        {
            Vector2 dir = _aimAngle.ToRotationVector2();
            Vector2 center = pivot + dir * (CrossReachPx * 0.42f);
            float rad = CrossReachPx * 0.72f;
            Vector2 near = Vector2.Clamp(center, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            return Vector2.DistanceSquared(near, center) <= rad * rad;
        }

        if (ComboStep == 2)
        {
            Vector2 near = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
            Vector2 d = near - pivot;
            float rx = Spin360RadiusPx;
            float ry = Spin360RadiusPx * 0.46f;
            return (d.X * d.X) / (rx * rx) + (d.Y * d.Y) / (ry * ry) <= 1f;
        }

        float r = ComboStep == 4 ? 452f : Spin360RadiusPx;
        Vector2 near360 = Vector2.Clamp(pivot, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near360, pivot) <= r * r;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= ComboStep switch
        {
            0 or 1 => 0.80f,
            2 => 1.15f,
            3 => 1.22f,
            _ => 1.32f
        };
        modifiers.ArmorPenetration += 15;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        if (target.TryGetGlobalNPC(out PhylacteryMarkGlobalNPC mark))
            mark.AddMark(Projectile.owner, 1);

        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);

        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 14, 9f, 30f, SoulCyan, SoulViolet, 0.89f, 7, 14, 1.18f);
            ParticleSystem.SpawnBurst(EffectDrawing.PhylacterySoulFlameParticle, target.Center, 6, 3.5f, 12f, 0.70f, 1.30f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 4)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        if (ComboStep <= 1)
        {
            float tiltBase = ComboStep == 0 ? 0.56f : 0.34f;
            PhylacteryTrailAfterglowSystem.Emit(
                Projectile.owner, owner.MountedCenter, CrossReachPx * 1.04f, _bladeAngle,
                -_facing * 0.12f, -_facing, 3.65f, _aimAngle - tiltBase * _facing, 0.64f,
                0.58f, 0.75f, Projectile.identity * 8.7f, maxAge: 12
            );
        }
        else
        {
            float pRot = ComboStep == 3 ? (_aimAngle + 0.64f * _facing) : 0f;
            float sy = ComboStep == 2 ? 0.38f : (ComboStep == 3 ? 0.54f : 1.0f);
            float r = ComboStep == 4 ? 452f : Spin360RadiusPx;
            PhylacteryTrailAfterglowSystem.Emit(
                Projectile.owner, owner.MountedCenter, r, _bladeAngle,
                _swingDir * 0.16f, _swingDir, 5.65f, pRot, sy,
                0.56f, 0.85f, Projectile.identity * 5.3f + ComboStep * 7.1f, maxAge: 13
            );
        }
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -8.5f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = aim.ToRotation();
            _facing = aim.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = ComboStep <= 1 ? 0.16f : -0.18f, Volume = 0.92f }, owner.MountedCenter);
                if (ComboStep <= 1)
                {
                    EffectDrawing.SpawnParallaxNeedleWave(
                        owner.MountedCenter + aim * 64f, 10, 10f, 32f, SoulCyan, SoulWhite,
                        0.89f, 7, 13, 1.15f, coneAngle: _aimAngle, coneSpread: 1.05f
                    );
                }
            }
        }

        if (_age > 0)
            _prevAngle = _bladeAngle;

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        float planeRot = 0f;
        float sy = 1.0f;

        if (ComboStep <= 1)
        {
            // Драйвовый, размашистый двойной крест (4 широкие спектральные дуги по 2 на шаг с после-шлейфом!)
            int half = DurationTicks / 2;
            float tiltBase = ComboStep == 0 ? 0.56f : 0.34f;
            if (_age <= half)
            {
                float st = MathHelper.Clamp(_age / (float)Math.Max(1, half), 0f, 1f);
                _swingDir = _facing;
                planeRot = _aimAngle + tiltBase * _facing;
                sy = 0.64f;
                _bladeAngle = _aimAngle + MathHelper.Lerp(-2.15f, 2.05f, EaseOutExpo(st)) * _facing;
                _firstCrossEndAngle = _bladeAngle;
            }
            else
            {
                if (!_secondCrossTriggered)
                {
                    _secondCrossTriggered = true;
                    Projectile.ResetLocalNPCHitImmunity();

                    // Отправляем 1-ю дугу креста в плавный после-шлейф, чтобы ОБА разреза креста горели в воздухе одновременно!
                    if (!Main.dedServ)
                    {
                        PhylacteryTrailAfterglowSystem.Emit(
                            Projectile.owner, owner.MountedCenter, CrossReachPx, _firstCrossEndAngle,
                            _facing * 0.12f, _facing, 3.65f, _aimAngle + tiltBase * _facing, 0.64f,
                            0.60f, 0.78f, Projectile.identity * 4.1f, maxAge: 12
                        );
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.34f, Volume = 0.92f }, owner.MountedCenter);
                        EffectDrawing.SpawnParallaxNeedleWave(
                            owner.MountedCenter + _aimAngle.ToRotationVector2() * 96f, 14, 11f, 36f,
                            SoulViolet, SoulCyan, 0.89f, 7, 14, 1.22f, coneAngle: _aimAngle, coneSpread: 1.15f
                        );
                    }
                }

                float st = MathHelper.Clamp((_age - half) / (float)Math.Max(1, DurationTicks - half), 0f, 1f);
                _swingDir = -_facing;
                planeRot = _aimAngle - tiltBase * _facing;
                sy = 0.64f;
                _bladeAngle = _aimAngle + MathHelper.Lerp(2.15f, -2.05f, EaseOutExpo(st)) * _facing;
            }
        }
        else if (ComboStep == 2)
        {
            _swingDir = _facing;
            planeRot = 0f;
            sy = 0.38f;
            _bladeAngle = _aimAngle + (-0.65f + MathHelper.TwoPi * 1.06f * EaseOutExpo(t)) * _facing;
        }
        else if (ComboStep == 3)
        {
            _swingDir = -_facing;
            planeRot = _aimAngle + 0.64f * _facing;
            sy = 0.54f;
            _bladeAngle = _aimAngle + (0.65f - MathHelper.TwoPi * 1.08f * EaseOutExpo(t)) * _facing;
        }
        else
        {
            _swingDir = _facing;
            planeRot = 0f;
            sy = 1.0f;
            _bladeAngle = (_facing > 0 ? 0f : MathHelper.Pi) + (-1.90f + MathHelper.TwoPi * 1.12f * EaseOutExpo(t)) * _facing;
        }

        if (_age == 1)
            _prevAngle = _bladeAngle;

        Projectile.Center = owner.MountedCenter;
        Projectile.rotation = _bladeAngle;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, _bladeAngle - MathHelper.PiOver2 - 0.16f * _facing);

        if (!Main.dedServ)
        {
            float leadAng = _bladeAngle - _swingDir * 0.24f;
            Vector2 collarWorld = WeaponPendulumChain.ComputeWorldAnchorOnWeapon(
                owner.MountedCenter,
                PhylacteryGreatscythe.CollarRingOffsetFromGrip,
                leadAng,
                PhylacteryGreatscythe.ScytheShaftAngle,
                flipVertically: _swingDir < 0,
                weaponScale: PhylacteryGreatscythe.ScytheVisualScale,
                planeRotation: planeRot,
                scaleY: sy
            );
            float angVel = _bladeAngle - _prevAngle;
            Vector2 tangentImpulse = new Vector2(-MathF.Sin(_bladeAngle), MathF.Cos(_bladeAngle)) * (angVel * 6.5f);
            owner.GetModPlayer<PhylacteryPlayer>().ReportLiveCollarAnchor(collarWorld, tangentImpulse);

            float r = ComboStep <= 1 ? CrossReachPx : Spin360RadiusPx;
            float la = _bladeAngle - planeRot;
            Vector2 pt = owner.MountedCenter + new Vector2(MathF.Cos(la) * r * 0.90f, MathF.Sin(la) * r * 0.90f * sy).RotatedBy(planeRot);
            for (int k = 0; k < 2; k++)
            {
                ParticleSystem.Spawn(
                    k == 0 ? EffectDrawing.PhylacterySoulFlameParticle : EffectDrawing.PhylacterySoulNeedleParticle,
                    pt + Main.rand.NextVector2Circular(18f, 18f),
                    Main.rand.NextVector2Circular(7f, 7f),
                    scaleMult: Main.rand.NextFloat(0.80f, 1.45f),
                    lifetimeOverride: 16
                );
            }
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        var pp = owner.GetModPlayer<PhylacteryPlayer>();
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(PhylacteryGreatscythe.GlowAssetPath).Value;
        Texture2D lanternTex = EffectDrawing.Texture(PhylacteryGreatscythe.LanternAssetPath).Value;
        Texture2D lanternGlow = EffectDrawing.Texture(PhylacteryGreatscythe.LanternGlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 pivot = owner.MountedCenter;
        float planeRot = 0f;
        float sy = 1.0f;

        if (ComboStep <= 1)
        {
            int half = DurationTicks / 2;
            float tiltBase = ComboStep == 0 ? 0.56f : 0.34f;
            float planeA = _aimAngle + tiltBase * _facing;
            float planeB = _aimAngle - tiltBase * _facing;
            sy = 0.64f;
            planeRot = _age <= half ? planeA : planeB;

            if (_age <= half)
            {
                float subT = MathHelper.Clamp(_age / (float)Math.Max(1, half), 0f, 1f);
                float fadeA = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(subT / 0.18f, 0f, 1f));
                EffectDrawing.DrawPhylacterySoulSweep(
                    Main.spriteBatch, pivot, CrossReachPx, _bladeAngle, _facing,
                    3.75f, planeA, sy, fadeA * 0.82f, 0.80f, Projectile.identity * 4.1f,
                    AbyssInk, SoulCyan, SoulViolet, SoulWhite
                );
            }
            else
            {
                float subT = MathHelper.Clamp((_age - half) / (float)Math.Max(1, DurationTicks - half), 0f, 1f);
                float fadeB = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(subT / 0.16f, 0f, 1f)) * (1f - MathF.Pow(MathHelper.Clamp((subT - 0.65f) / 0.35f, 0f, 1f), 1.6f));
                EffectDrawing.DrawPhylacterySoulSweep(
                    Main.spriteBatch, pivot, CrossReachPx * 1.05f, _bladeAngle, -_facing,
                    3.75f, planeB, sy, fadeB * 0.85f, 0.88f, Projectile.identity * 8.7f,
                    AbyssInk, SoulViolet, SoulCyan, SoulWhite
                );

                // Острый спектральный X-всплеск на пересечении двойного креста!
                Vector2 crossFocus = pivot + _aimAngle.ToRotationVector2() * (CrossReachPx * 0.54f);
                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: crossFocus - Main.screenPosition,
                    forwardRotation: _aimAngle + tiltBase,
                    progress: subT,
                    maxLengthPx: 335f,
                    maxThicknessPx: 22f,
                    darkColor: AbyssInk,
                    glowColor: SoulCyan,
                    coreColor: SoulWhite,
                    opacity: 1f - subT * subT,
                    crossRatio: 0.96f
                );
            }
        }
        else
        {
            planeRot = ComboStep == 3 ? (_aimAngle + 0.64f * _facing) : 0f;
            sy = ComboStep == 2 ? 0.38f : (ComboStep == 3 ? 0.54f : 1.0f);
            float r = ComboStep == 4 ? 452f : Spin360RadiusPx;

            // 3D оккультная печать жнеца вокруг игрока на 360°-ударах!
            EffectDrawing.Draw3DGyroscopeQuad(
                Main.spriteBatch,
                EffectDrawing.GetMagicSeal(ComboStep == 4 ? MagicSealStyle.SeraphicPentagram : MagicSealStyle.CelestialOccult),
                pivot,
                radiusPx: r * 0.58f,
                spinZ: _bladeAngle * 0.7f,
                pitchX: ComboStep == 2 ? 1.22f : 0.85f,
                yawY: ComboStep == 3 ? 0.45f : 0f,
                rollAfterZ: planeRot,
                tint: SoulCyan * (0.58f * env),
                additive: true
            );

            // Мощный двухслойный PhylacterySoulReap.fx вихрь душевного пламени!
            EffectDrawing.DrawPhylacterySoulSweep(
                Main.spriteBatch, pivot, r, _bladeAngle, _swingDir, 5.85f,
                planeRot, sy, env * 0.82f, 0.92f, Projectile.identity * 5.3f + ComboStep * 7.1f,
                AbyssInk, SoulCyan, SoulViolet, SoulWhite
            );
            EffectDrawing.DrawPhylacterySoulSweep(
                Main.spriteBatch, pivot, r * 0.86f, _bladeAngle - _swingDir * 0.35f, _swingDir, 4.95f,
                planeRot, sy, env * 0.44f, 0.72f, Projectile.identity * 11.7f,
                AbyssInk, SoulViolet, SoulCyan, SoulWhite
            );
        }

        // Коса в 2.5D-плоскости шлейфа
        float leadAng = _bladeAngle - _swingDir * 0.24f;
        EffectDrawing.DrawWeaponIn25DPlane(
            Main.spriteBatch,
            tex: tex,
            glowTex: glowTex,
            pivotWorld: pivot,
            bladeAngleInPlane: leadAng,
            tipAngle: PhylacteryGreatscythe.ScytheShaftAngle,
            gripOrigin: PhylacteryGreatscythe.ScytheGrip,
            uniformScale: PhylacteryGreatscythe.ScytheVisualScale,
            flipVertically: _swingDir < 0,
            planeRotation: planeRot,
            scaleY: sy,
            lightColor: lightColor,
            glowPrimaryColor: SoulCyan,
            glowPrimaryIntensity: 1.90f,
            glowCoreColor: SoulWhite,
            glowCoreIntensity: 0.88f * env
        );

        // Живой физический светильник-филактерия на цепи
        pp.LanternChain.Draw(
            Main.spriteBatch,
            lanternTex,
            lanternGlow,
            PhylacteryGreatscythe.LanternTopPivot,
            PhylacteryGreatscythe.LanternVisualScale,
            Color.White,
            SoulCyan,
            pp.IsRevivalPrimed ? 2.45f : 1.80f,
            SoulViolet,
            0.88f,
            ChainIronDark,
            ChainIronAccent
        );

        return false;
    }
}

/// <summary>
/// ПКМ Косы Phylactery Greatscythe — Экранная Жатва по ВСЕМ отмеченным врагам (анти-клип MeleeMotionHelper):
/// - Начинает с цели с наибольшим количеством меток, затем рывками пролетает и бьёт ВСЕХ отмеченных врагов на экране!
/// - Каждый удар наносится с безопасной дистанции ~200px от цели (игрок не получает контактный урон!);
/// - Урон по цели: ЛКМ * (1 + 0.25 * кол-во меток);
/// - При <6 метках: полная неуязвимость во время дэша и удара;
/// - При 10 метках: рывок заметно быстрее, +25% скорости атаки и +25% скорости бега на 10 сек + зарядка воскрешения на 60 сек!
/// </summary>
public sealed class PhylacteryScytheHarvestHoldout : ModProjectile
{
    public override string Texture => PhylacteryGreatscythe.AssetPath;

    private const float StandoffDistancePx = 200f; // Удар строго на 200px от цели!
    private const int TrailCap = 14;

    private static readonly Color AbyssInk = new(8, 8, 22);
    private static readonly Color SoulCyan = new(56, 238, 224);
    private static readonly Color SoulViolet = new(176, 98, 255);
    private static readonly Color SoulWhite = new(235, 255, 252);

    private static readonly EffectDrawing.MinaBossPalette SoulHarvestPalette = new(
        ObsidianVoid: AbyssInk,
        DeepViolet: new Color(46, 22, 108),
        ArcaneViolet: SoulViolet,
        AmuletRuby: SoulCyan,
        AmuletGold: SoulWhite,
        EyeAmber: SoulCyan,
        HotCore: SoulWhite
    );

    private enum Phase { Windup = 0, Dash = 1, Slash = 2 }

    private readonly List<int> _targetQueue = new();
    private readonly Vector2[] _dashTrail = new Vector2[TrailCap];
    private int _dashTrailCount;

    private int ItemType => (int)Projectile.ai[0];
    private Phase _phase = Phase.Windup;
    private int _phaseTicks;
    private int _currentNpc = -1;
    private int _currentMarks;
    private int _facing = 1;
    private float _aimAngle;
    private float _bladeAngle;
    private Vector2 _dashStartWorld;
    private Vector2 _dashGoalWorld;
    private Vector2 _lastTargetWorld;
    private int _dashTicksMax = 10;
    private int _slashTicksMax = 12;
    private bool _strikeDone;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1600;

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
        Projectile.timeLeft = 180;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false; // Точный расчёт урона по меткам цели!

    private void PopulateScreenTargets(Player owner)
    {
        _targetQueue.Clear();
        var scored = new List<(int Idx, int Marks, float DistSq)>();

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!npc.TryGetGlobalNPC(out PhylacteryMarkGlobalNPC m) || m.Marks <= 0)
                continue;
            if (!DaggerPlayer.IsWithinPlayerScreen(owner, npc.Center, extraMarginPx: 80f))
                continue;

            scored.Add((i, m.Marks, Vector2.DistanceSquared(owner.MountedCenter, npc.Center)));
        }

        // Сначала цели с БОЛЬШИМ количеством меток, затем ближайшие!
        scored.Sort((a, b) =>
        {
            int cmp = b.Marks.CompareTo(a.Marks);
            return cmp != 0 ? cmp : a.DistSq.CompareTo(b.DistSq);
        });

        foreach (var entry in scored)
            _targetQueue.Add(entry.Idx);
    }

    private bool AdvanceToNextTarget(Player owner)
    {
        while (_targetQueue.Count > 0)
        {
            int idx = _targetQueue[0];
            _targetQueue.RemoveAt(0);
            if (idx < 0 || idx >= Main.maxNPCs)
                continue;
            NPC npc = Main.npc[idx];
            if (!npc.active || npc.friendly || npc.dontTakeDamage || npc.life <= 0)
                continue;
            if (!npc.TryGetGlobalNPC(out PhylacteryMarkGlobalNPC m) || m.Marks <= 0)
                continue;

            _currentNpc = idx;
            _currentMarks = m.Marks;
            _lastTargetWorld = npc.Center;
            _dashStartWorld = owner.MountedCenter;
            _dashTrailCount = 0;
            _strikeDone = false;

            int side = owner.MountedCenter.X <= npc.Center.X ? -1 : 1;
            _dashGoalWorld = MeleeMotionHelper.FindSafeStandoffPosition(owner, npc.Center, side, StandoffDistancePx);
            _aimAngle = (_dashGoalWorld - owner.MountedCenter).SafeNormalize(new Vector2(-side, 0f)).ToRotation();
            _facing = npc.Center.X >= _dashGoalWorld.X ? 1 : -1;

            // При 10 метках рывок заметно быстрее!
            bool isTen = _currentMarks >= PhylacteryMarkGlobalNPC.MaxMarks;
            _dashTicksMax = isTen ? 6 : 10;
            _slashTicksMax = isTen ? 9 : 12;

            _phase = Phase.Dash;
            _phaseTicks = 0;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = isTen ? 0.35f : 0.05f, Volume = 0.94f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(_dashStartWorld, 20, 10f, 36f, SoulCyan, SoulViolet, 0.89f, 8, 16, 1.32f, coneAngle: _aimAngle + MathHelper.Pi, coneSpread: 1.0f);
            }
            return true;
        }
        return false;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            Projectile.Kill();
            return;
        }

        var pp = owner.GetModPlayer<PhylacteryPlayer>();
        Projectile.timeLeft = 10;
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        if (_phase == Phase.Windup)
        {
            if (_phaseTicks == 0)
            {
                PopulateScreenTargets(owner);
                if (_targetQueue.Count == 0)
                {
                    Projectile.Kill();
                    return;
                }
                if (!Main.dedServ)
                    SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.15f, Volume = 0.72f }, owner.MountedCenter);
            }

            _phaseTicks++;
            float fwd = owner.direction > 0 ? 0f : MathHelper.Pi;
            _bladeAngle = fwd + MathHelper.Lerp(-1.15f, -2.45f, _phaseTicks / 8f) * owner.direction;
            Projectile.Center = owner.MountedCenter;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);

            if (_phaseTicks >= 8)
            {
                if (!AdvanceToNextTarget(owner))
                    Projectile.Kill();
            }
            return;
        }

        // Неуязвимость во время дэша и удара, если кол-во меток < 6 (как задано!)
        if (_currentMarks < 6)
            pp.GrantFullInvuln(4);

        if (_phase == Phase.Dash)
        {
            _phaseTicks++;

            if (_currentNpc >= 0 && _currentNpc < Main.maxNPCs && Main.npc[_currentNpc].active)
            {
                NPC tNpc = Main.npc[_currentNpc];
                _lastTargetWorld = tNpc.Center;
                int side = owner.MountedCenter.X <= tNpc.Center.X ? -1 : 1;
                _dashGoalWorld = MeleeMotionHelper.FindSafeStandoffPosition(owner, tNpc.Center, side, StandoffDistancePx);
            }

            Vector2 toGoal = _dashGoalWorld - owner.MountedCenter;
            float dist = toGoal.Length();
            float stepPx = MathF.Max(42f, dist / Math.Max(1, _dashTicksMax - _phaseTicks + 1));
            Vector2 move = toGoal.SafeNormalize(_aimAngle.ToRotationVector2()) * MathF.Min(dist, stepPx);
            var res = MeleeMotionHelper.SafeStepMove(owner, move, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = new Vector2(res.HitWallX ? 0f : move.X * 0.20f, res.HitWallY ? 0f : move.Y * 0.20f);

            _facing = _lastTargetWorld.X >= owner.MountedCenter.X ? 1 : -1;
            owner.ChangeDir(_facing);
            _bladeAngle = (_facing > 0 ? 0f : MathHelper.Pi) - 2.35f * _facing;
            Projectile.Center = owner.MountedCenter;
            owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);

            int keep = Math.Min(_dashTrailCount, TrailCap - 1);
            for (int i = keep; i > 0; i--)
                _dashTrail[i] = _dashTrail[i - 1];
            _dashTrail[0] = owner.MountedCenter;
            _dashTrailCount = keep + 1;

            if (!Main.dedServ)
            {
                ParticleSystem.Spawn(
                    _phaseTicks % 2 == 0 ? EffectDrawing.PhylacterySoulFlameParticle : EffectDrawing.PhylacterySoulNeedleParticle,
                    owner.MountedCenter + Main.rand.NextVector2Circular(14f, 16f),
                    -move * 0.22f,
                    scaleMult: Main.rand.NextFloat(0.85f, 1.40f),
                    lifetimeOverride: 15
                );
            }

            if (dist <= 30f || _phaseTicks >= _dashTicksMax || res.ActualDelta.LengthSquared() < 2f)
            {
                _phase = Phase.Slash;
                _phaseTicks = 0;
            }
            return;
        }

        // ФАЗА 3: СОКРУШИТЕЛЬНЫЙ УДАР ЖАТВЫ С 200PX!
        _phaseTicks++;
        float st = MathHelper.Clamp(_phaseTicks / (float)_slashTicksMax, 0f, 1f);
        float ease = 1f - MathF.Pow(1f - st, 2.8f);
        float forwardAng = _facing > 0 ? 0f : MathHelper.Pi;
        _bladeAngle = forwardAng + MathHelper.Lerp(-2.35f, 1.85f, ease) * _facing;
        owner.ChangeDir(_facing);
        owner.velocity *= 0.82f;
        Projectile.Center = owner.MountedCenter;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _bladeAngle - MathHelper.PiOver2);

        if (!_strikeDone && _phaseTicks == 3)
        {
            _strikeDone = true;
            if (_currentNpc >= 0 && _currentNpc < Main.maxNPCs)
            {
                NPC target = Main.npc[_currentNpc];
                if (target.active && !target.friendly && !target.dontTakeDamage && target.life > 0)
                {
                    int marks = _currentMarks;
                    if (target.TryGetGlobalNPC(out PhylacteryMarkGlobalNPC m))
                        marks = Math.Max(marks, m.ConsumeAllMarks());

                    float dmgMult = 1.0f + 0.25f * marks; // ЛКМ + 25% * кол-во меток!
                    bool isTen = marks >= PhylacteryMarkGlobalNPC.MaxMarks;
                    int finalDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * dmgMult));

                    if (Projectile.owner == Main.myPlayer)
                        owner.ApplyDamageToNPC(target, finalDmg, Projectile.knockBack * 1.4f, _facing, crit: isTen || Main.rand.NextBool(3), ModContent.GetInstance<OccultDamageClass>());

                    if (isTen)
                    {
                        pp.TriggerTenMarkReward();
                        if (!Main.dedServ && Projectile.owner == Main.myPlayer)
                            CombatText.NewText(owner.Hitbox, SoulCyan, "SOUL HARVEST ×10!", dramatic: true);
                    }

                    if (!Main.dedServ)
                    {
                        SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.32f, Volume = 1.0f }, target.Center);
                        SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.15f, Volume = 0.78f }, target.Center);
                        EffectDrawing.SpawnParallaxNeedleWave(target.Center, isTen ? 34 : 22, 11f, 44f, SoulCyan, SoulViolet, 0.89f, 9, 19, isTen ? 1.52f : 1.28f);
                        ParticleSystem.SpawnBurst(EffectDrawing.PhylacterySoulFlameParticle, target.Center, isTen ? 22 : 14, 4f, 16f, 0.80f, 1.55f);
                        ParticleSystem.SpawnBurst(EffectDrawing.PhylacterySoulShardParticle, target.Center, isTen ? 18 : 11, 5f, 18f, 0.75f, 1.45f);

                        if (Projectile.owner == Main.myPlayer)
                        {
                            Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                                target.Center, new Vector2(_facing, 0.35f), isTen ? 7.5f : 5.2f, 10f, 10, 950f
                            ));
                        }
                    }
                }
            }
        }

        if (_phaseTicks >= _slashTicksMax)
        {
            if (!AdvanceToNextTarget(owner))
                Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = TextureAssets.Item[ItemType].Value;
        Texture2D glowTex = EffectDrawing.Texture(PhylacteryGreatscythe.GlowAssetPath).Value;

        if (_phase == Phase.Dash && _phaseTicks <= 14)
        {
            EffectDrawing.DrawMinaDashLaunchPortal(
                Main.spriteBatch, _dashStartWorld, _aimAngle, _phaseTicks / 14f,
                Projectile.identity * 4.3f, isSuddenStrike: _currentMarks >= 10, palette: SoulHarvestPalette
            );
        }

        if (_dashTrailCount >= 2)
        {
            float tf = _phase == Phase.Dash ? 1f : 1f - (_phaseTicks / (float)Math.Max(1, _slashTicksMax));
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _dashTrail[0], _dashTrail.AsSpan(0, _dashTrailCount),
                44f * tf, AbyssInk, SoulCyan, SoulViolet, 0.92f * tf, 0.65f
            );
        }

        if (_phase == Phase.Slash)
        {
            float st = MathHelper.Clamp(_phaseTicks / (float)Math.Max(1, _slashTicksMax), 0f, 1f);
            float fade = 1f - st * st;

            EffectDrawing.DrawPhylacterySoulSweep(
                Main.spriteBatch, owner.MountedCenter, 325f, _bladeAngle, _facing,
                4.10f, 0f, 1.0f, fade, 1.0f, Projectile.identity * 6.1f,
                AbyssInk, SoulCyan, SoulViolet, SoulWhite
            );

            if (_strikeDone)
            {
                EffectDrawing.DrawSapphireRays(
                    Main.spriteBatch,
                    _lastTargetWorld - Main.screenPosition,
                    diameterPx: MathHelper.Lerp(110f, _currentMarks >= 10 ? 340f : 230f, st),
                    rotation: Main.GlobalTimeWrappedHourly * 2.8f,
                    outerColor: AbyssInk,
                    innerColor: SoulCyan,
                    coreColor: SoulWhite,
                    intensity: 1.05f * fade,
                    rayDensity: 1.45f,
                    coreRadius: 0.16f
                );
                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: _lastTargetWorld - Main.screenPosition,
                    forwardRotation: _bladeAngle,
                    progress: st,
                    maxLengthPx: _currentMarks >= 10 ? 360f : 275f,
                    maxThicknessPx: _currentMarks >= 10 ? 28f : 22f,
                    darkColor: AbyssInk,
                    glowColor: SoulCyan,
                    coreColor: SoulWhite,
                    opacity: fade,
                    crossRatio: 0.85f
                );
            }
        }

        bool flip = _facing < 0;
        Vector2 origin = new(PhylacteryGreatscythe.ScytheGrip.X, flip ? (tex.Height - PhylacteryGreatscythe.ScytheGrip.Y) : PhylacteryGreatscythe.ScytheGrip.Y);
        float drawRot = _bladeAngle + (flip ? PhylacteryGreatscythe.ScytheShaftAngle : -PhylacteryGreatscythe.ScytheShaftAngle);
        SpriteEffects fx = flip ? SpriteEffects.FlipVertically : SpriteEffects.None;
        Vector2 screenPos = Projectile.Center - Main.screenPosition;

        Main.EntitySpriteDraw(tex, screenPos, null, Color.White, drawRot, origin, PhylacteryGreatscythe.ScytheVisualScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(SoulCyan, 2.15f), drawRot, origin, PhylacteryGreatscythe.ScytheVisualScale, fx);
        Main.EntitySpriteDraw(glowTex, screenPos, null, EffectDrawing.Emission(SoulViolet, 0.95f), drawRot, origin, PhylacteryGreatscythe.ScytheVisualScale, fx);

        return false;
    }
}

/// <summary>
/// ЛКМ Формы 2 Душевных Серпов:
/// Быстрые одновременные атаки сразу двумя серпами на светящейся душевной цепи — 3D kill aura с большим радиусом (~305px)!
/// </summary>
public sealed class PhylacterySicklesKillAuraHoldout : ModProjectile
{
    public override string Texture => PhylacteryGreatscythe.SickleAssetPath;

    private static readonly Color AbyssInk = new(8, 8, 22);
    private static readonly Color SoulCyan = new(56, 238, 224);
    private static readonly Color SoulViolet = new(176, 98, 255);
    private static readonly Color SoulWhite = new(235, 255, 252);

    private int ComboStep => (int)Projectile.ai[0];
    private int ItemType => (int)Projectile.ai[1];
    private int DurationTicks => Math.Max(15, (int)Projectile.ai[2]);

    private int _age;
    private int _facing = 1;
    private float _aimAngle;
    private float _angleA;
    private float _angleB;
    private float _planeA;
    private float _planeB;
    private float _scaleYA = 0.44f;
    private float _scaleYB = 0.60f;

    private const float KillAuraRadiusPx = 330f;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1100;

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
        Projectile.localNPCHitCooldown = 7; // Весомые, сочные 2-3 удара за полный 3D-оборот!
        Projectile.timeLeft = 22;
    }

    public override bool ShouldUpdatePosition() => false;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        Player owner = Main.player[Projectile.owner];
        Vector2 near = Vector2.Clamp(owner.MountedCenter, targetHitbox.TopLeft(), targetHitbox.BottomRight());
        return Vector2.DistanceSquared(near, owner.MountedCenter) <= KillAuraRadiusPx * KillAuraRadiusPx;
    }

    public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
    {
        modifiers.SourceDamage *= 0.84f;
        modifiers.ArmorPenetration += 18;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (!Main.dedServ)
        {
            EffectDrawing.SpawnParallaxNeedleWave(target.Center, 12, 9f, 30f, SoulCyan, SoulViolet, 0.89f, 7, 14, 1.15f);
            ParticleSystem.SpawnBurst(EffectDrawing.PhylacterySoulShardParticle, target.Center, 6, 3.5f, 12f, 0.70f, 1.28f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || _age < 4)
            return;

        Player owner = Main.player[Projectile.owner];
        if (!owner.active)
            return;

        PhylacteryTrailAfterglowSystem.Emit(
            Projectile.owner, owner.MountedCenter, KillAuraRadiusPx, _angleA,
            _facing * 0.14f, _facing, 5.20f, _planeA, _scaleYA,
            0.48f, 0.82f, Projectile.identity * 4.3f, maxAge: 11
        );
        PhylacteryTrailAfterglowSystem.Emit(
            Projectile.owner, owner.MountedCenter, KillAuraRadiusPx * 0.92f, _angleB,
            -_facing * 0.14f, -_facing, 5.20f, _planeB, _scaleYB,
            0.44f, 0.78f, Projectile.identity * 9.1f, maxAge: 11
        );
    }

    private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - MathF.Pow(2f, -7.2f * x);

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed || owner.HeldItem.type != ItemType)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
        {
            Vector2 aim = Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction);
            _aimAngle = aim.ToRotation();
            _facing = aim.X >= 0f ? 1 : -1;
            Projectile.timeLeft = DurationTicks;

            _planeA = ComboStep == 0 ? 0f : (_aimAngle + 0.56f * _facing);
            _planeB = ComboStep == 1 ? (_aimAngle - 0.56f * _facing) : (_aimAngle + 0.24f * _facing);
            _scaleYA = ComboStep == 0 ? 0.44f : 0.62f;
            _scaleYB = ComboStep == 2 ? 0.92f : 0.48f;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.22f + ComboStep * 0.08f, Volume = 0.88f }, owner.MountedCenter);
                EffectDrawing.SpawnParallaxNeedleWave(owner.MountedCenter, 12, 10f, 32f, SoulCyan, SoulViolet, 0.89f, 7, 14, 1.15f);
            }
        }

        _age++;
        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float ease = EaseOutExpo(t);

        _angleA = _aimAngle + (-1.10f + MathHelper.TwoPi * 1.06f * ease) * _facing;
        _angleB = _aimAngle + (1.10f - MathHelper.TwoPi * 1.06f * ease) * _facing;

        owner.ChangeDir(_facing);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;
        Projectile.Center = owner.MountedCenter;
        owner.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, _angleA - MathHelper.PiOver2);
        owner.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.Full, _angleB - MathHelper.PiOver2);

        if (!Main.dedServ && _age % 2 == 0)
        {
            Vector2 ptA = ComputeSickleWorldPos(owner.MountedCenter, _angleA, _planeA, _scaleYA, KillAuraRadiusPx * 0.86f);
            Vector2 ptB = ComputeSickleWorldPos(owner.MountedCenter, _angleB, _planeB, _scaleYB, KillAuraRadiusPx * 0.80f);
            ParticleSystem.Spawn(EffectDrawing.PhylacterySoulFlameParticle, ptA, Main.rand.NextVector2Circular(6f, 6f), 1.12f, 16);
            ParticleSystem.Spawn(EffectDrawing.PhylacterySoulShardParticle, ptB, Main.rand.NextVector2Circular(6f, 6f), 1.12f, 16);
            ParticleSystem.Spawn(EffectDrawing.PhylacterySoulNeedleParticle, ptA, (_angleA + MathHelper.PiOver2 * _facing).ToRotationVector2() * 11f, 1.05f, 13);
        }
    }

    private static Vector2 ComputeSickleWorldPos(Vector2 pivot, float angle, float planeRot, float scaleY, float radius)
    {
        float la = angle - planeRot;
        return pivot + new Vector2(MathF.Cos(la) * radius, MathF.Sin(la) * radius * scaleY).RotatedBy(planeRot);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || _age == 0)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D sickleTex = EffectDrawing.Texture(PhylacteryGreatscythe.SickleAssetPath).Value;
        Texture2D sickleGlow = EffectDrawing.Texture(PhylacteryGreatscythe.SickleGlowAssetPath).Value;

        float t = MathHelper.Clamp(_age / (float)DurationTicks, 0f, 1f);
        float env = MathF.Sin(t * MathHelper.Pi);
        float time = Main.GlobalTimeWrappedHourly;
        Vector2 pivot = owner.MountedCenter;

        // 1. Вращающееся 3D-поле оккультной пентаграммы душ вокруг игрока!
        EffectDrawing.Draw3DGyroscopeQuad(
            Main.spriteBatch,
            EffectDrawing.GetMagicSeal(MagicSealStyle.SeraphicPentagram),
            pivot,
            radiusPx: KillAuraRadiusPx * 0.56f,
            spinZ: time * 4.2f * _facing,
            pitchX: 1.14f,
            yawY: 0.25f,
            rollAfterZ: _planeA * 0.5f,
            tint: SoulViolet * (0.64f * env),
            additive: true
        );

        // 2. Трёхслойный 3D kill-aura вихрь на выделенном шейдере PhylacterySoulReap.fx!
        EffectDrawing.DrawPhylacterySoulSweep(
            Main.spriteBatch, pivot, KillAuraRadiusPx, _angleA, _facing, 5.45f,
            _planeA, _scaleYA, env * 0.76f, 0.92f, Projectile.identity * 4.3f,
            AbyssInk, SoulCyan, SoulViolet, SoulWhite
        );
        EffectDrawing.DrawPhylacterySoulSweep(
            Main.spriteBatch, pivot, KillAuraRadiusPx * 0.92f, _angleB, -_facing, 5.45f,
            _planeB, _scaleYB, env * 0.68f, 0.88f, Projectile.identity * 9.1f,
            AbyssInk, SoulViolet, SoulCyan, SoulWhite
        );
        EffectDrawing.DrawPhylacterySoulSweep(
            Main.spriteBatch, pivot, KillAuraRadiusPx * 1.05f, _angleA + MathHelper.Pi, _facing, 3.85f,
            _planeB, _scaleYA * 0.90f, env * 0.36f, 0.70f, Projectile.identity * 13.7f,
            AbyssInk, SoulCyan, SoulViolet, SoulWhite
        );

        // 3. Мощные шейдерные душевные цепи (SoulChainBeam.fx — переплетённые светящиеся звенья, 0 тонких нитей!)
        Vector2 posA = ComputeSickleWorldPos(pivot, _angleA, _planeA, _scaleYA, KillAuraRadiusPx * 0.78f);
        Vector2 posB = ComputeSickleWorldPos(pivot, _angleB, _planeB, _scaleYB, KillAuraRadiusPx * 0.74f);

        EffectDrawing.DrawSoulChain(Main.spriteBatch, pivot, posA, AbyssInk, SoulCyan, SoulWhite, env, sagPx: 14f, secondaryViolet: SoulViolet);
        EffectDrawing.DrawSoulChain(Main.spriteBatch, pivot, posB, AbyssInk, SoulViolet, SoulWhite, env, sagPx: -14f, secondaryViolet: SoulCyan);

        // 4. Оба серпа душ крупнее и мощнее + яркие звёздные блики на остриях!
        Vector2 orig = sickleTex.Size() * 0.5f;
        Main.EntitySpriteDraw(sickleTex, posA - Main.screenPosition, null, Color.White, _angleA + 0.65f, orig, 0.42f, SpriteEffects.None);
        Main.EntitySpriteDraw(sickleGlow, posA - Main.screenPosition, null, EffectDrawing.Emission(SoulCyan, 2.20f), _angleA + 0.65f, orig, 0.42f, SpriteEffects.None);

        Main.EntitySpriteDraw(sickleTex, posB - Main.screenPosition, null, Color.White, _angleB - 0.65f, orig, 0.42f, SpriteEffects.FlipVertically);
        Main.EntitySpriteDraw(sickleGlow, posB - Main.screenPosition, null, EffectDrawing.Emission(SoulViolet, 2.20f), _angleB - 0.65f, orig, 0.42f, SpriteEffects.FlipVertically);

        EffectDrawing.DrawSharpCrossFlare(
            screenPos: posA - Main.screenPosition,
            forwardRotation: _angleA,
            progress: 0.22f,
            maxLengthPx: 148f * env,
            maxThicknessPx: 12f,
            darkColor: AbyssInk,
            glowColor: SoulCyan,
            coreColor: SoulWhite,
            opacity: 0.92f * env,
            crossRatio: 0.85f
        );
        EffectDrawing.DrawSharpCrossFlare(
            screenPos: posB - Main.screenPosition,
            forwardRotation: _angleB,
            progress: 0.22f,
            maxLengthPx: 138f * env,
            maxThicknessPx: 12f,
            darkColor: AbyssInk,
            glowColor: SoulViolet,
            coreColor: SoulWhite,
            opacity: 0.90f * env,
            crossRatio: 0.85f
        );

        return false;
    }
}

/// <summary>
/// ПКМ Формы 2 Серпов:
/// Брошенный серп на душевной цепи — наносит сильный урон и остаётся воткнутым в моба!
/// </summary>
public sealed class PhylacteryThrownSickle : ModProjectile
{
    public override string Texture => PhylacteryGreatscythe.SickleAssetPath;

    private static readonly Color AbyssInk = new(8, 8, 22);
    private static readonly Color SoulCyan = new(56, 238, 224);
    private static readonly Color SoulViolet = new(176, 98, 255);
    private static readonly Color SoulWhite = new(235, 255, 252);

    private enum SickleState { Flying = 0, Lodged = 1, Returning = 2 }

    private SickleState _state = SickleState.Flying;
    private int _lodgedNpc = -1;
    private Vector2 _lodgedOffset;
    private int _age;

    private int ItemType => (int)Projectile.ai[0];
    private int SlotIdx => (int)Projectile.ai[1];
    public bool IsLodged => _state == SickleState.Lodged;
    public int LodgedNpcIndex => _lodgedNpc;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;

    public override void SetDefaults()
    {
        Projectile.width = 28;
        Projectile.height = 28;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = true;
        Projectile.ignoreWater = true;
        Projectile.extraUpdates = 1;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = 180;
    }

    public override bool? CanDamage() => _state == SickleState.Flying ? null : false;

    private void BeginReturn()
    {
        if (_state == SickleState.Returning)
            return;
        _state = SickleState.Returning;
        _lodgedNpc = -1;
        Projectile.tileCollide = false;
    }

    public override bool OnTileCollide(Vector2 oldVelocity)
    {
        if (_state == SickleState.Flying)
        {
            BeginReturn();
            Projectile.velocity = -oldVelocity * 0.45f;
        }
        return false;
    }

    public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
    {
        MeleeHitEffects.OnHit(Projectile, target, hit, ItemType);
        if (_state == SickleState.Flying && target.active && target.life > 0)
        {
            _state = SickleState.Lodged;
            _lodgedNpc = target.whoAmI;
            Vector2 off = Projectile.Center - target.Center + (SlotIdx == 1 ? new Vector2(14f, -12f) : new Vector2(-10f, 6f));
            _lodgedOffset = Vector2.Clamp(off, new Vector2(-target.width * 0.35f, -target.height * 0.35f), new Vector2(target.width * 0.35f, target.height * 0.35f));
            Projectile.velocity = Vector2.Zero;
            Projectile.tileCollide = false;

            if (!Main.dedServ)
            {
                SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.45f, Volume = 0.85f }, target.Center);
                EffectDrawing.SpawnParallaxNeedleWave(target.Center, 14, 9f, 28f, SoulCyan, SoulViolet, 0.89f, 7, 15, 1.15f);
            }
        }
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || !owner.GetModPlayer<PhylacteryPlayer>().IsDualSicklesActive)
        {
            Projectile.Kill();
            return;
        }

        if (_age == 0)
            Projectile.velocity *= 0.5f;

        _age++;

        if (_state == SickleState.Flying)
        {
            Projectile.timeLeft = 120;
            Projectile.rotation += 0.36f * (Projectile.velocity.X >= 0f ? 1f : -1f);
            if (_age > 55 || Vector2.DistanceSquared(owner.MountedCenter, Projectile.Center) > 850f * 850f)
                BeginReturn();
            return;
        }

        if (_state == SickleState.Lodged)
        {
            Projectile.timeLeft = 120;
            if (_lodgedNpc < 0 || _lodgedNpc >= Main.maxNPCs || !Main.npc[_lodgedNpc].active || Main.npc[_lodgedNpc].life <= 0)
            {
                BeginReturn();
                return;
            }
            Projectile.Center = Main.npc[_lodgedNpc].Center + _lodgedOffset;
            if (!Main.dedServ && _age % 10 == 0)
                ParticleSystem.Spawn(EffectDrawing.PhylacterySoulFlameParticle, Projectile.Center, new Vector2(0f, -2.0f), 0.72f, 14);
            return;
        }

        Projectile.timeLeft = 60;
        Vector2 toOwner = owner.MountedCenter - Projectile.Center;
        float dist = toOwner.Length();
        if (dist <= 32f)
        {
            Projectile.Kill();
            return;
        }
        Projectile.velocity = Vector2.Lerp(Projectile.velocity, (toOwner / dist) * 24f, 0.32f);
        Projectile.rotation += 0.45f;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Player owner = Main.player[Projectile.owner];
        Texture2D tex = EffectDrawing.Texture(PhylacteryGreatscythe.SickleAssetPath).Value;
        Texture2D glow = EffectDrawing.Texture(PhylacteryGreatscythe.SickleGlowAssetPath).Value;
        Color chainCol = SlotIdx == 1 ? SoulViolet : SoulCyan;

        EffectDrawing.DrawSoulChain(Main.spriteBatch, owner.MountedCenter, Projectile.Center, AbyssInk, chainCol, SoulWhite, 0.92f, sagPx: _state == SickleState.Lodged ? 14f : 4f);

        Vector2 screen = Projectile.Center - Main.screenPosition;
        Vector2 orig = tex.Size() * 0.5f;
        Main.EntitySpriteDraw(tex, screen, null, Color.White, Projectile.rotation, orig, 0.34f, SpriteEffects.None);
        Main.EntitySpriteDraw(glow, screen, null, EffectDrawing.Emission(chainCol, 1.95f), Projectile.rotation, orig, 0.34f, SpriteEffects.None);

        return false;
    }
}

/// <summary>
/// ЛКМ Формы 2 Серпов после попадания 2-м серпом:
/// Молниеносный анти-клип рывок к цели (no contact damage!), мощное вырывание обоих серпов
/// и несколько быстрых сальто назад от врага!
/// </summary>
public sealed class PhylacterySickleRipHoldout : ModProjectile
{
    public override string Texture => PhylacteryGreatscythe.SickleAssetPath;

    private const int DashTicks = 8;
    private const int BackflipTicks = 28; // 3 быстрых сальто назад от врага!
    private const int TrailCap = 14;

    private static readonly Color AbyssInk = new(8, 8, 22);
    private static readonly Color SoulCyan = new(56, 238, 224);
    private static readonly Color SoulViolet = new(176, 98, 255);
    private static readonly Color SoulWhite = new(235, 255, 252);

    private readonly Vector2[] _trail = new Vector2[TrailCap];
    private int _trailCount;

    private int ItemType => (int)Projectile.ai[0];
    private int TargetNpcIdx => (int)Projectile.ai[1];

    private int _age;
    private bool _ripped;
    private int _facing = 1;
    private Vector2 _ripPointWorld;

    public override void SetStaticDefaults() => ProjectileID.Sets.DrawScreenCheckFluff[Type] = 1400;

    public override void SetDefaults()
    {
        Projectile.width = 56;
        Projectile.height = 56;
        Projectile.friendly = true;
        Projectile.DamageType = ModContent.GetInstance<OccultDamageClass>();
        Projectile.penetrate = -1;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.ownerHitCheck = false;
        Projectile.usesLocalNPCImmunity = true;
        Projectile.localNPCHitCooldown = -1;
        Projectile.timeLeft = DashTicks + BackflipTicks;
    }

    public override bool ShouldUpdatePosition() => false;
    public override bool? CanDamage() => false;

    public override void OnKill(int timeLeft)
    {
        Player owner = Main.player[Projectile.owner];
        if (owner.active)
            owner.fullRotation = 0f;
    }

    public override void AI()
    {
        Player owner = Main.player[Projectile.owner];
        if (!owner.active || owner.dead || owner.CCed)
        {
            owner.fullRotation = 0f;
            Projectile.Kill();
            return;
        }

        var pp = owner.GetModPlayer<PhylacteryPlayer>();
        pp.GrantNoContact(6); // Гарантированный no contact damage на всём рывке и сальто!

        _age++;
        Projectile.timeLeft = Math.Max(1, (DashTicks + BackflipTicks) - _age + 1);
        owner.heldProj = Projectile.whoAmI;
        owner.itemTime = 2;
        owner.itemAnimation = 2;

        int keep = Math.Min(_trailCount, TrailCap - 1);
        for (int i = keep; i > 0; i--)
            _trail[i] = _trail[i - 1];
        _trail[0] = owner.MountedCenter;
        _trailCount = keep + 1;

        if (!_ripped)
        {
            Vector2 goal = (TargetNpcIdx >= 0 && TargetNpcIdx < Main.maxNPCs && Main.npc[TargetNpcIdx].active)
                ? Main.npc[TargetNpcIdx].Center
                : owner.MountedCenter + Projectile.velocity.SafeNormalize(Vector2.UnitX * owner.direction) * 240f;

            _ripPointWorld = goal;
            Vector2 toGoal = goal - owner.MountedCenter;
            float dist = toGoal.Length();
            _facing = toGoal.X >= 0f ? 1 : -1;
            owner.ChangeDir(_facing);

            float step = MathF.Max(46f, dist / Math.Max(1, DashTicks - _age + 1));
            Vector2 move = toGoal.SafeNormalize(new Vector2(_facing, 0f)) * MathF.Min(dist, step);
            var res = MeleeMotionHelper.SafeStepMove(owner, move, fallThroughPlatforms: true, stopOnFirstCollision: false, zeroBlockedVelocity: true);
            owner.velocity = new Vector2(res.HitWallX ? 0f : move.X * 0.25f, res.HitWallY ? 0f : move.Y * 0.25f);

            if (dist <= 44f || _age >= DashTicks || res.ActualDelta.LengthSquared() < 2f)
            {
                _ripped = true;
                _age = DashTicks;
                pp.KillAllThrownSickles();

                // Мощный взрывной урон от вырывания 2 серпов из цели!
                if (Projectile.owner == Main.myPlayer && TargetNpcIdx >= 0 && TargetNpcIdx < Main.maxNPCs)
                {
                    NPC target = Main.npc[TargetNpcIdx];
                    if (target.active && !target.friendly && !target.dontTakeDamage && target.life > 0)
                    {
                        int ripDmg = Math.Max(1, (int)MathF.Round(Projectile.damage * 4.40f));
                        owner.ApplyDamageToNPC(target, ripDmg, Projectile.knockBack * 1.5f, _facing, crit: true, ModContent.GetInstance<OccultDamageClass>());
                    }
                }

                // Несколько стремительных сальто НАЗАД от врага!
                owner.velocity = new Vector2(-_facing * 13.5f, -8.5f);
                owner.fallStart = (int)(owner.position.Y / 16f);

                if (!Main.dedServ)
                {
                    SoundEngine.PlaySound(SoundID.Item71 with { Pitch = 0.55f, Volume = 1.0f }, _ripPointWorld);
                    SoundEngine.PlaySound(SoundID.Item14 with { Pitch = 0.12f, Volume = 0.85f }, _ripPointWorld);
                    EffectDrawing.SpawnParallaxNeedleWave(_ripPointWorld, 30, 12f, 44f, SoulCyan, SoulViolet, 0.89f, 9, 19, 1.48f);
                    ParticleSystem.SpawnBurst(EffectDrawing.PhylacterySoulFlameParticle, _ripPointWorld, 20, 4.5f, 16f, 0.85f, 1.65f);
                    ParticleSystem.SpawnBurst(EffectDrawing.PhylacterySoulShardParticle, _ripPointWorld, 18, 5f, 18f, 0.80f, 1.55f);
                    if (Projectile.owner == Main.myPlayer)
                    {
                        Main.instance.CameraModifiers.Add(new PunchCameraModifier(
                            _ripPointWorld, new Vector2(-_facing, -0.35f), 7.2f, 10f, 11, 950f
                        ));
                    }
                }
            }
        }
        else
        {
            // 3 быстрых акробатических сальто назад от врага!
            float bt = MathHelper.Clamp((_age - DashTicks) / (float)BackflipTicks, 0f, 1f);
            owner.ChangeDir(_facing);
            owner.fullRotationOrigin = owner.Size * 0.5f;
            owner.fullRotation = -_facing * MathHelper.TwoPi * 3f * bt;
            owner.velocity.X = MathHelper.Lerp(owner.velocity.X, -_facing * 10.5f, 0.14f);
            owner.fallStart = (int)(owner.position.Y / 16f);

            if (!Main.dedServ && _age % 2 == 0)
            {
                ParticleSystem.Spawn(EffectDrawing.PhylacterySoulShardParticle, owner.MountedCenter + Main.rand.NextVector2Circular(14f, 14f), -owner.velocity * 0.25f, 0.90f, 13);
            }
        }

        Projectile.Center = owner.MountedCenter;
        if (_age >= DashTicks + BackflipTicks)
        {
            owner.fullRotation = 0f;
            Projectile.Kill();
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        if (_trailCount >= 2)
        {
            EffectDrawing.DrawSeamlessTaperedTrailMesh(
                Main.spriteBatch, _trail[0], _trail.AsSpan(0, _trailCount),
                38f, AbyssInk, SoulCyan, SoulViolet, 0.90f, 0.62f
            );
        }

        if (_ripped)
        {
            float bt = MathHelper.Clamp((_age - DashTicks) / (float)BackflipTicks, 0f, 1f);
            float fade = 1f - bt * bt;
            if (fade > 0.02f)
            {
                EffectDrawing.DrawSharpCrossFlare(
                    screenPos: _ripPointWorld - Main.screenPosition,
                    forwardRotation: 0.65f,
                    progress: bt,
                    maxLengthPx: 340f,
                    maxThicknessPx: 26f,
                    darkColor: AbyssInk,
                    glowColor: SoulCyan,
                    coreColor: SoulWhite,
                    opacity: fade,
                    crossRatio: 0.94f
                );
            }
        }

        return false;
    }
}
